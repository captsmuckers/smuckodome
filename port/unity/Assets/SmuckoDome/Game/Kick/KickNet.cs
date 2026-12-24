using System;
using System.Collections.Generic;
using System.Diagnostics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Net;

namespace SmuckoDome.Game.Kick
{
    /// <summary>kick.gd ask_kick / ask_votekick / ask_vote (client -&gt; server, MessageIds.KickAsk). Kind 0 = kick Target,
    /// 1 = start a vote kick on Target, 2 = vote (Yes).</summary>
    public sealed class KickAskMsg : INetMessage
    {
        public int Kind, Target;
        public bool Yes;
        public void Write(NetWriter w) { w.VarInt(Kind); w.VarInt(Target); w.Bool(Yes); }
        public void Read(NetReader r) { Kind = (int)r.VarInt(); Target = (int)r.VarInt(); Yes = r.Bool(); }
    }

    /// <summary>kick.gd _c_state (server -&gt; everyone, MessageIds.KickState): the running vote as plain data ({} = none).</summary>
    public sealed class KickStateMsg : INetMessage
    {
        public GdDict<string, object?> State = new GdDict<string, object?>();
        public void Write(NetWriter w) => w.Var(State);
        public void Read(NetReader r) => State = r.Var() as GdDict<string, object?> ?? new GdDict<string, object?>();
    }

    /// <summary>
    /// scripts/kick.gd on every peer (GameSession.Kick): kicking players.
    /// - The host (Roster.IsHost: Host Here = you; a dedicated room = the first one in) can kick anyone from the pause
    ///   menu's player list (not the listen-server host itself).
    /// - Anyone on the server can start a VOTE KICK on someone else. It passes when more than half of the other humans
    ///   (everyone but the target; bots don't vote) say yes within VOTE_TIME; it fails as soon as it can't pass, or when
    ///   the time runs out. One vote at a time; each starter waits COOLDOWN before another; it needs MIN_VOTERS.
    /// - A kicked player is told why, dropped, and can't come back for BAN_TIME: not under that name, not from that home
    ///   (<see cref="Home"/>; <see cref="HomeBanTime"/> only), not with that wallet. (A connection's number says nothing: it's new each time.)
    ///   What they share with somebody who is still here isn't held against them: that would shut out the other when their connection drops.
    ///   Nor is a home two players had in common at any time this evening (<see cref="Shared"/>). Somebody whose game crashed isn't banned at all.
    /// Everything is decided on the server; clients only ask and draw the state it sends (twice a second while a vote runs).
    /// </summary>
    public sealed class KickNet : IDisposable
    {
        public const double BanTime = 300.0, Cooldown = 90.0;
        /// <summary>A home is shut for less long than a name or a wallet: long enough for an angry reconnect, and others may live there.</summary>
        public const double HomeBanTime = 90.0;
        public const int MinVoters = 2;
        /// <summary>kick.gd vote_time (tests shorten it).</summary>
        public double VoteTime = 30.0;

        readonly GameSession _s;
        readonly INetFacade _net;
        readonly Roster _ro;
        readonly List<IDisposable> _subs = new List<IDisposable>();
        static readonly Stopwatch _sw = Stopwatch.StartNew();
        /// <summary>Seconds (kick.gd _now: unix time; tests move it).</summary>
        public Func<double> Clock = () => _sw.Elapsed.TotalSeconds;

        // server
        /// <summary>"name:&lt;lower name&gt;" / "home:&lt;address&gt;" / "wallet:&lt;key&gt;" -&gt; the time the ban ends.</summary>
        public readonly Dictionary<string, double> Bans = new Dictionary<string, double>();
        /// <summary>Server: a peer's home ("" = can't be told; tests set it).</summary>
        public Func<int, string> HomeOf;
        /// <summary>Server: homes that two players had at the same time since the start: brothers and sisters, a hostel, a tunnel. Never shut.</summary>
        public readonly HashSet<string> Shared = new HashSet<string>();
        /// <summary>Names turned away by a ban (tests).</summary>
        public readonly List<string> Refused = new List<string>();
        readonly Dictionary<int, double> _cool = new Dictionary<int, double>();
        Vote? _vote;
        double _sendT;
        /// <summary>Vote-kick requests handled so far.</summary>
        public int Handled;

        sealed class Vote
        {
            public int Target, Starter;
            public string Name = "";
            public readonly HashSet<int> Yes = new HashSet<int>(), No = new HashSet<int>();
            public double T;
        }

        // client
        /// <summary>The vote as the server last sent it (empty = no vote).</summary>
        public GdDict<string, object?> State { get; private set; } = new GdDict<string, object?>();
        public event Action? Changed;

        public static void RegisterMessages(INetFacade net)
        {
            net.Register<KickAskMsg>(MessageIds.KickAsk);
            net.Register<KickStateMsg>(MessageIds.KickState);
        }

        public KickNet(GameSession s, INetFacade net, Roster roster)
        {
            _s = s;
            _net = net;
            _ro = roster;
            HomeOf = pid => Home(net is FishNetFacade f ? f.AddressOf(pid) : "");
            if (net.IsServer)
            {
                _subs.Add(net.OnServer<KickAskMsg>((pid, m) =>
                {
                    if (m.Kind == 0) KickBy(pid, m.Target);
                    else if (m.Kind == 1) VotekickBy(pid, m.Target);
                    else VoteBy(pid, m.Yes);
                }));
                roster.BanReason = BanReason;
                s.Wallets.Turned = WalletTurned;
                roster.PlayerJoined += OnJoined;
                roster.PlayerLeft += OnLeft;
            }
            else
                _subs.Add(net.OnClient<KickStateMsg>(m => SetState(m.State)));
        }

        public void Dispose()
        {
            foreach (var x in _subs) x.Dispose();
            _subs.Clear();
            _ro.PlayerJoined -= OnJoined;
            _ro.PlayerLeft -= OnLeft;
            if (_ro.BanReason == BanReason)
                _ro.BanReason = null;
        }

        void OnLeft(int pid) => Check();

        void OnJoined(int pid)
        {
            string home = HomeOf(pid);
            if (home == "")
                return;
            foreach (var kv in _ro.Players)
                if (kv.Key != pid && HomeOf(kv.Key) == home)
                    Shared.Add(home);
        }

        // ------------------------------------------------------------------ bans

        /// <summary>kick.gd:50-61 ban_reason (server): why this name / peer may not join now ("" = they may).</summary>
        public string BanReason(string pname, int pid)
        {
            double now = Clock();
            foreach (var k in new List<string>(Bans.Keys))
                if (Bans[k] <= now)
                    Bans.Remove(k);
            if (Bans.TryGetValue("name:" + pname.Trim().ToLowerInvariant(), out var a))
                return Turn(pname, a, now);
            string home = Bans.Count > 0 ? HomeOf(pid) : "";
            if (home == "" || !Bans.TryGetValue("home:" + home, out var b))
                return "";
            Turned(pname);   // (perhaps somebody else from there: no blame, and not long)
            long secs = (long)Math.Ceiling(b - now);
            return GdFormat.F("Somebody on your network was removed a moment ago. You can join in %d second%s.", secs, secs == 1 ? "" : "s");
        }

        /// <summary>The wallet a player opened is a kicked one's: they are back under another name.</summary>
        string WalletTurned(int pid, string key) =>
            Bans.TryGetValue("wallet:" + key, out var until) ? Turn(_ro.Players[pid].Name, until, Clock()) : "";

        string Turn(string pname, double until, double now)
        {
            if (until <= now)
                return "";
            Turned(pname);
            long mins = (long)Math.Ceiling((until - now) / 60.0);
            return GdFormat.F("You were removed from this server. You can rejoin in %d minute%s.", mins, mins == 1 ? "" : "s");
        }

        void Turned(string pname)
        {
            if (Refused.Count >= 100)
                Refused.RemoveAt(0);
            Refused.Add(pname);
        }

        void Ban(int pid)
        {
            double until = Clock() + BanTime;
            Bans["name:" + _ro.Players[pid].Name.ToLowerInvariant()] = until;
            string home = HomeOf(pid), key = WalletKey(pid);
            foreach (var kv in _ro.Players)
            {
                if (kv.Key == pid)
                    continue;
                if (home != "" && HomeOf(kv.Key) == home)
                    home = "";
                if (key != "" && WalletKey(kv.Key) == key)
                    key = "";
            }
            if (home != "" && !Shared.Contains(home))
                Bans["home:" + home] = Clock() + HomeBanTime;
            if (key != "")
                Bans["wallet:" + key] = until;
        }

        string WalletKey(int pid) => _s.Wallets.Wallets.TryGetValue(pid, out var w) ? w.Key : "";

        /// <summary>The home an address belongs to: an IPv4 address, or the first half of an IPv6 one (the rest changes from day to day). "" for this very
        /// computer or one in our own network: friends who come through a tunnel or a proxy there all seem to be it.</summary>
        public static string Home(string address)
        {
            if (!System.Net.IPAddress.TryParse(address, out var a))
                return "";
            if (a.IsIPv4MappedToIPv6)
                a = a.MapToIPv4();
            if (System.Net.IPAddress.IsLoopback(a))
                return "";
            var b = a.GetAddressBytes();
            if (b.Length == 4 ? b[0] == 10 || b[0] == 172 && (b[1] & 0xF0) == 16 || b[0] == 192 && b[1] == 168
                : (b[0] & 0xFE) == 0xFC || b[0] == 0xFE && (b[1] & 0xC0) == 0x80)
                return "";
            return b.Length == 4 ? a.ToString() : BitConverter.ToString(b, 0, 8);
        }

        /// <summary>kick.gd:72-92 remove (server): drop a player with a reason they will see, and ban them (not somebody who isn't there any more).</summary>
        public void Remove(int pid, string msg, string why)
        {
            if (!_net.IsServer || !_ro.Players.TryGetValue(pid, out var e))
                return;
            string nm = e.Name;
            if (_ro.OutOfTouch(pid))
            {
                // (their game crashed, and what's cleared away is the body it left: they'll be back in a minute, and welcome)
                why = "removed: lost the connection";
                msg = "You lost the connection to the host. You can join again right away.";
            }
            else
                Ban(pid);
            _ro.LogLine(GdFormat.F("%s was removed (%s).", nm, why));
            _s.Announce(GdFormat.F("%s was %s", nm, why));
            if (_vote != null && _vote.Target == pid)
                EndVote();
            _ro.Remove(pid, msg);
        }

        bool ListenHost(int pid) => pid == _net.MyId && _net.HasLocalPlayer && !_ro.Dedicated;

        void Tell(int pid, string text) => _s.AnnounceTo(pid, text, false);

        // ------------------------------------------------------------------ host kick

        /// <summary>kick.gd:150-159 kick_by (server): the host kicks someone. True if they were kicked.</summary>
        public bool KickBy(int pid, int target)
        {
            if (!_net.IsServer || !_ro.IsHost(pid) || !_ro.Players.ContainsKey(target) || target == pid)
                return false;
            if (ListenHost(target))
                return false;   // (the listen-server host can't be disconnected from their own game)
            Remove(target, "You were kicked by the host.", "kicked by the host");
            return true;
        }

        // ------------------------------------------------------------------ vote kick

        bool IsBot(int pid) => _ro.IsBot(pid) || (_ro.Players.TryGetValue(pid, out var e) && e.Bot);

        /// <summary>kick.gd:177-183 voters: everyone else on the server but bots.</summary>
        public List<int> Voters(int target)
        {
            var o = new List<int>();
            foreach (var kv in _ro.Players)
                if (kv.Key != target && !IsBot(kv.Key))
                    o.Add(kv.Key);
            return o;
        }

        /// <summary>kick.gd:187-215 votekick_by (server): "" or why not (the starter is told).</summary>
        public string VotekickBy(int pid, int target)
        {
            Handled++;
            if (!_net.IsServer)
                return "not the server";
            string why = "";
            double now = Clock();
            if (!_ro.Players.ContainsKey(pid) || IsBot(pid))
                why = "Only players on the server can start a vote kick.";
            else if (!_ro.Players.ContainsKey(target) || target == pid)
                why = "Pick someone else to kick.";
            else if (ListenHost(target))
                why = "The host of this game can't be vote kicked (they're running it).";
            else if (_vote != null)
                why = "A vote kick is already running.";
            else if (_cool.TryGetValue(pid, out double c) && c > now)
                why = GdFormat.F("Wait %d s before starting another vote kick.", (long)Math.Ceiling(c - now));
            else if (Voters(target).Count < MinVoters)
                why = GdFormat.F("A vote kick needs at least %d players besides the target.", (long)MinVoters);
            if (why != "")
            {
                Tell(pid, why);
                return why;
            }
            _cool[pid] = now + Cooldown;
            _vote = new Vote { Target = target, Name = _ro.Players[target].Name, Starter = pid, T = VoteTime };
            _vote.Yes.Add(pid);
            _ro.LogLine(GdFormat.F("%s started a vote to kick %s.", _ro.Players[pid].Name, _vote.Name));
            _s.Announce(GdFormat.F("%s wants to KICK %s: vote in the pause menu (%d s)", _ro.Players[pid].Name, _vote.Name, (long)VoteTime));
            Check();
            Send();
            return "";
        }

        /// <summary>kick.gd:219-230 vote_by (server): the target, bots and spectators don't count.</summary>
        public void VoteBy(int pid, bool yes)
        {
            Handled++;
            if (_vote == null || !Voters(_vote.Target).Contains(pid))
                return;
            _vote.Yes.Remove(pid);
            _vote.No.Remove(pid);
            (yes ? _vote.Yes : _vote.No).Add(pid);
            Check();
            Send();
        }

        (int Y, int N, int Of) Counts()
        {
            var v = Voters(_vote!.Target);
            int y = 0, n = 0;
            foreach (int pid in v)
            {
                if (_vote.Yes.Contains(pid)) y++;
                else if (_vote.No.Contains(pid)) n++;
            }
            return (y, n, v.Count);
        }

        /// <summary>kick.gd:248 need_of: more than half of the other humans.</summary>
        public static int NeedOf(int voterCount) => voterCount / 2 + 1;

        void Check()
        {
            if (_vote == null)
                return;
            if (!_ro.Players.ContainsKey(_vote.Target))
            {
                _s.Announce(GdFormat.F("%s left: vote kick cancelled", _vote.Name));
                EndVote();
                return;
            }
            var c = Counts();
            if (c.Y >= NeedOf(c.Of))
            {
                int target = _vote.Target;
                string line = GdFormat.F("vote kicked (%d of %d)", (long)c.Y, (long)c.Of);
                EndVote();
                Remove(target, "You were vote kicked from the server.", line);
            }
            else if (c.Of - c.N < NeedOf(c.Of) || _vote.T <= 0.0)
            {
                _s.Announce(GdFormat.F("Vote kick on %s failed (%d of %d, needed %d)", _vote.Name, (long)c.Y, (long)c.Of, (long)NeedOf(c.Of)));
                _ro.LogLine(GdFormat.F("Vote kick on %s failed.", _vote.Name));
                EndVote();
            }
        }

        void EndVote()
        {
            _vote = null;
            Send();
        }

        /// <summary>kick.gd _process (server, every tick): the vote's clock and the state twice a second.</summary>
        public void ServerTick(double dt)
        {
            if (_vote == null || !_net.IsServer)
                return;
            _vote.T -= dt;
            Check();
            _sendT -= dt;
            if (_sendT <= 0.0)
                Send();
        }

        void Send()
        {
            _sendT = 0.5;
            var s = new GdDict<string, object?>();
            if (_vote != null)
            {
                var c = Counts();
                var voters = new List<object?>();
                foreach (int v in Voters(_vote.Target)) voters.Add((long)v);
                var yes = new List<object?>();
                foreach (int v in _vote.Yes) yes.Add((long)v);
                var no = new List<object?>();
                foreach (int v in _vote.No) no.Add((long)v);
                s["target"] = (long)_vote.Target;
                s["name"] = _vote.Name;
                s["starter"] = _ro.Players.TryGetValue(_vote.Starter, out var st) ? st.Name : "?";
                s["yes"] = (long)c.Y;
                s["no"] = (long)c.N;
                s["voters"] = voters;
                s["need"] = (long)NeedOf(c.Of);
                s["t"] = (long)Math.Ceiling(Math.Max(_vote.T, 0.0));
                s["yes_ids"] = yes;
                s["no_ids"] = no;
            }
            if (_net.HasLocalPlayer)
                SetState(s);
            foreach (int pid in new List<int>(_net.Audience))
                if (pid != _net.MyId)
                    _net.ToPeer(pid, new KickStateMsg { State = s }, Delivery.Reliable);
        }

        void SetState(GdDict<string, object?> s)
        {
            State = s;
            Changed?.Invoke();
        }

        // ------------------------------------------------------------------ client helpers (the UI calls these)

        void Ask(int kind, int target, bool yes)
        {
            if (_net.IsServer)
            {
                if (kind == 0) KickBy(_net.MyId, target);
                else if (kind == 1) VotekickBy(_net.MyId, target);
                else VoteBy(_net.MyId, yes);
            }
            else
                _net.ToServer(new KickAskMsg { Kind = kind, Target = target, Yes = yes }, Delivery.Reliable);
        }

        public void RequestKick(int target) => Ask(0, target, false);
        public void RequestVotekick(int target) => Ask(1, target, false);
        public void RequestVote(bool yes) => Ask(2, 0, yes);

        static bool Has(object? list, int pid)
        {
            if (list is System.Collections.IList l)
                foreach (var x in l)
                    if (GdVar.Int(x) == pid)
                        return true;
            return false;
        }

        /// <summary>kick.gd my_vote: 1 yes, -1 no, 0 none / can't vote.</summary>
        public int MyVote()
        {
            int me = _net.MyId;
            if (Has(State.Get("yes_ids", null), me)) return 1;
            if (Has(State.Get("no_ids", null), me)) return -1;
            return 0;
        }

        public bool Running => State.Count > 0;
        public bool CanVote() => Running && Has(State.Get("voters", null), _net.MyId);

        /// <summary>kick.gd hud_line: one line while a vote kick runs ("" = none).</summary>
        public string HudLine()
        {
            if (!Running)
                return "";
            int nv = State.Get("voters", null) is System.Collections.IList l ? l.Count : 0;
            string s = GdFormat.F("KICK %s?  %d / %d yes (need %d)  ·  %d s", (string)State["name"]!, GdVar.Int(State["yes"]), (long)nv, GdVar.Int(State["need"]), GdVar.Int(State["t"]));
            if (CanVote())
            {
                int mv = MyVote();
                s += "  ·  " + (mv > 0 ? "you voted YES" : mv < 0 ? "you voted NO" : "vote in the pause menu");
            }
            return s;
        }
    }
}
