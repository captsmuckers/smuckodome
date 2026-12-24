using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Net;

namespace SmuckoDome.Game.Chat
{
    /// <summary>chat.gd:73 _s_say (client -&gt; server, MessageIds.ChatSay): what I typed, team only or all.</summary>
    public sealed class ChatSayMsg : INetMessage
    {
        public string Text = "";
        public bool Team;
        public void Write(NetWriter w) { w.String(Text); w.Bool(Team); }
        public void Read(NetReader r) { Text = r.String(); Team = r.Bool(); }
    }

    /// <summary>chat.gd:158 _c_line (server -&gt; client, MessageIds.ChatLine): one line [kind, peer, name, colour, text].</summary>
    public sealed class ChatLineMsg : INetMessage
    {
        public int Kind, Pid;
        public string Name = "", Text = "";
        public Rgba Color = Rgba.White;
        public void Write(NetWriter w) { w.VarInt(Kind); w.VarInt(Pid); w.String(Name); w.Color(Color); w.String(Text); }
        public void Read(NetReader r)
        {
            Kind = (int)r.VarInt();
            Pid = (int)r.VarInt();
            Name = r.String();
            Color = r.Color();
            Text = r.String();
        }
    }

    /// <summary>One chat line as the client keeps it (chat.gd log_lines rows).</summary>
    public readonly struct ChatLine
    {
        public readonly int Kind, Pid;
        public readonly string Name, Text;
        public readonly Rgba Color;
        public ChatLine(int kind, int pid, string name, Rgba color, string text)
        {
            Kind = kind;
            Pid = pid;
            Name = name;
            Color = color;
            Text = text;
        }
    }

    /// <summary>
    /// scripts/chat.gd on every peer (GameSession.Chat): text chat. A client sends what it typed to the server; the server
    /// cleans it (<see cref="Clean"/>: no control characters or bidi tricks, squashed spaces, MAX_LEN), rate-limits it
    /// (RATE_N in RATE_T s, else a "Slow down" line to the sender only), stamps the real name and colour (the team's in a
    /// team match) and relays it: All to everyone, Team only to the sender's team. Join / leave lines are system lines.
    /// The client re-cleans what arrives and keeps the last 100 (<see cref="Log"/>); the box (Game/UI/ChatBox) shows them
    /// when Settings &gt; Voice &gt; Text chat is on.
    /// </summary>
    public sealed class ChatNet : IDisposable
    {
        public const int MaxLen = 120, RateN = 5, Keep = 100;
        public const double RateT = 4.0;
        public const int System = 0, All = 1, Team = 2;

        readonly GameSession _s;
        readonly INetFacade _net;
        readonly Roster _ro;
        readonly List<IDisposable> _subs = new List<IDisposable>();
        readonly Dictionary<int, string> _names = new Dictionary<int, string>();
        readonly Dictionary<int, List<double>> _sent = new Dictionary<int, List<double>>();
        static readonly Stopwatch _sw = Stopwatch.StartNew();

        /// <summary>Seconds (tests can move it).</summary>
        public Func<double> Clock = () => _sw.Elapsed.TotalSeconds;
        /// <summary>Client: what arrived (oldest first), at most <see cref="Keep"/>.</summary>
        public readonly List<ChatLine> Log = new List<ChatLine>();
        /// <summary>Client: a line arrived (the box adds it).</summary>
        public event Action<ChatLine>? LineAdded;
        /// <summary>Server: lines relayed so far (labs / tests).</summary>
        public int Relayed;

        public static void RegisterMessages(INetFacade net)
        {
            net.Register<ChatSayMsg>(MessageIds.ChatSay);
            net.Register<ChatLineMsg>(MessageIds.ChatLine);
        }

        public ChatNet(GameSession s, INetFacade net, Roster roster)
        {
            _s = s;
            _net = net;
            _ro = roster;
            if (net.IsServer)
            {
                _subs.Add(net.OnServer<ChatSayMsg>((pid, m) => Say(pid, m.Text, m.Team)));
                roster.PlayerJoined += OnJoined;
                roster.PlayerLeft += OnLeft;
            }
            else
                _subs.Add(net.OnClient<ChatLineMsg>(m => Add(new ChatLine(m.Kind, m.Pid, m.Name, m.Color, Clean(m.Text)))));
        }

        public void Dispose()
        {
            foreach (var x in _subs) x.Dispose();
            _subs.Clear();
            _ro.PlayerJoined -= OnJoined;
            _ro.PlayerLeft -= OnLeft;
        }

        void OnJoined(int pid)
        {
            string nm = _ro.Players.TryGetValue(pid, out var e) ? e.Name : "?";
            _names[pid] = nm;
            SystemLine(nm + " joined");
        }

        void OnLeft(int pid)
        {
            SystemLine((_names.TryGetValue(pid, out var nm) ? nm : "Someone") + " left");
            _names.Remove(pid);
            _sent.Remove(pid);
        }

        /// <summary>At most n characters, and no half of an emoji at the end.</summary>
        public static string Cut(string s, int n) => s.Length <= n ? s : s.Substring(0, char.IsHighSurrogate(s[n - 1]) ? n - 1 : n);

        /// <summary>chat.gd:80-90 clean: control characters, zero-width and bidi marks become spaces, runs of spaces
        /// squash to one, trimmed, at most <see cref="MaxLen"/> characters.</summary>
        public static string Clean(string text)
        {
            var sb = new StringBuilder();
            int n = Math.Min(text.Length, MaxLen * 4);
            for (int i = 0; i < n; i++)
            {
                char c = text[i];
                if (c < 32 || c == 127 || (c >= 0x200B && c <= 0x200F) || (c >= 0x202A && c <= 0x202E) || (c >= 0x2066 && c <= 0x2069))
                    c = ' ';
                if (c == ' ' && sb.Length > 0 && sb[sb.Length - 1] == ' ')
                    continue;
                sb.Append(c);
            }
            string s = sb.ToString().Trim();
            return Cut(s, MaxLen);
        }

        /// <summary>chat.gd:93-100 team_of_peer: the body's team, else the mode's team table, else -1.</summary>
        public int TeamOfPeer(int pid)
        {
            if (_s.PlayersByPeer.TryGetValue(pid, out var p) && p != null && p.Team >= 0)
                return p.Team;
            if (_s.Mode != null && _s.Mode.Teams.TryGetValue(pid, out int t))
                return t;
            return -1;
        }

        /// <summary>Am I on a team right now? (-1 = not a team match; chat.gd:62 my_team)</summary>
        public int MyTeam() => _s.PlayersByPeer.TryGetValue(_net.MyId, out var p) && p != null ? p.Team : -1;

        /// <summary>chat.gd:103-107 color_of: the team's colour in a team match, else the player's own.</summary>
        public Rgba ColorOf(int pid)
        {
            int t = TeamOfPeer(pid);
            if (t >= 0 && t < Core.Modes.TeamRules.TeamColors.Length)
                return Core.Modes.TeamRules.TeamColors[t];
            return _ro.Players.TryGetValue(pid, out var e) ? e.Color : Rgba.White;
        }

        /// <summary>chat.gd:66-71 send (client): a line (team = only my team).</summary>
        public void Send(string text, bool team = false)
        {
            text = Clean(text);
            if (text == "")
                return;
            if (_net.IsServer)
                Say(_net.MyId, text, team);
            else
                _net.ToServer(new ChatSayMsg { Text = text, Team = team }, Delivery.Reliable);
        }

        /// <summary>chat.gd:110-131 _say (server).</summary>
        public void Say(int pid, string text, bool team)
        {
            if (!_net.IsServer || !_ro.Players.TryGetValue(pid, out var who))
                return;
            text = Clean(text);
            if (text == "")
                return;
            double now = Clock();
            if (!_sent.TryGetValue(pid, out var times))
                _sent[pid] = times = new List<double>();
            times.RemoveAll(t => now - t >= RateT);
            if (times.Count >= RateN)
            {
                Deliver(pid, new ChatLineMsg { Kind = System, Text = "Slow down: too many messages." });
                return;
            }
            times.Add(now);
            int tm = TeamOfPeer(pid);
            int kind = team && tm >= 0 ? Team : All;
            var line = new ChatLineMsg { Kind = kind, Pid = pid, Name = who.Name, Color = ColorOf(pid), Text = text };
            _ro.LogLine(GdFormat.F("[%s] %s: %s", kind == Team ? "team " + tm : "all", who.Name, text));
            Relayed++;
            foreach (int to in new List<int>(_net.Audience))
            {
                if (kind == Team && TeamOfPeer(to) != tm)
                    continue;
                Deliver(to, line);
            }
            Said?.Invoke(pid, text, kind == Team);
        }

        /// <summary>Server: a player's chat line went out (pid, cleaned text, team only?): the casino's bartender listens.</summary>
        public event Action<int, string, bool>? Said;

        /// <summary>Server: a line from a character that isn't a player (the bartender) to these peers only.</summary>
        public void NpcLine(string name, Rgba color, string text, IEnumerable<int> to)
        {
            if (!_net.IsServer)
                return;
            text = Clean(text);
            if (text == "")
                return;
            var line = new ChatLineMsg { Kind = All, Pid = -1, Name = name, Color = color, Text = text };
            var aud = new HashSet<int>(_net.Audience);
            foreach (int pid in to)
                if (aud.Contains(pid))
                    Deliver(pid, line);
        }

        /// <summary>chat.gd:135-140 system (server): a grey line for everyone ("X joined").</summary>
        public void SystemLine(string text)
        {
            if (!_net.IsServer)
                return;
            var line = new ChatLineMsg { Kind = System, Text = text };
            foreach (int to in new List<int>(_net.Audience))
                Deliver(to, line);
        }

        void Deliver(int to, ChatLineMsg line)
        {
            if (to == _net.MyId)
            {
                if (!_ro.Dedicated)
                    Add(new ChatLine(line.Kind, line.Pid, line.Name, line.Color, line.Text));
            }
            else
                _net.ToPeer(to, line, Delivery.Reliable);
        }

        void Add(ChatLine l)
        {
            Log.Add(l);
            if (Log.Count > Keep)
                Log.RemoveAt(0);
            LineAdded?.Invoke(l);
        }
    }
}
