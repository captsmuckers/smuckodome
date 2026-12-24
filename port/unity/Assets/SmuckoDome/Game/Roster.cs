using System;
using System.Collections.Generic;
using System.Globalization;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Net;

namespace SmuckoDome.Game
{
    /// <summary>
    /// The Net autoload's roster (scripts/net.gd:20-31, :244-373, :472-500): register with the version / password
    /// checks, name clean-up and duplicates, PALETTE colours in join order, the host pick, the roster pushed to every
    /// registered peer, and the client's copy. Spectators, kick bans, wallets, looks and the room-manager heartbeat
    /// are not in the slice (port/PHASE2.md 4.1) and are left out here.
    /// </summary>
    public sealed class Roster : IRoster
    {
        /// <summary>net.gd:21-25 PALETTE.</summary>
        public static readonly Rgba[] Palette =
        {
            Hex(0xe6194b), Hex(0x3cb44b), Hex(0xffe119), Hex(0x4363d8),
            Hex(0xf58231), Hex(0x911eb4), Hex(0x46f0f0), Hex(0xf032e6),
            Hex(0xbcf60c), Hex(0xfabebe), Hex(0x008080), Hex(0x9a6324),
        };

        /// <summary>Godot <c>Color("rrggbb")</c>: each byte / 255.</summary>
        public static Rgba Hex(int rgb) => new Rgba(((rgb >> 16) & 0xff) / 255f, ((rgb >> 8) & 0xff) / 255f, (rgb & 0xff) / 255f);

        /// <summary>net.gd:255-258 / :262-265: seconds between the refusal and the disconnect.</summary>
        public const double RejectDelay = 0.5;

        readonly INetFacade _net;
        readonly List<IDisposable> _subs = new List<IDisposable>();
        readonly List<int> _audience = new List<int>();
        readonly Dictionary<int, int> _seq = new Dictionary<int, int>();
        readonly List<(int Pid, double T)> _kicks = new List<(int, double)>();
        readonly PlayersMsg _out = new PlayersMsg();
        readonly BotsModeMsg _botsOut = new BotsModeMsg();
        int _colorI;
        int _joinSeq;
        int _hostId;

        /// <summary>net.gd:28 <c>players</c>: peer -&gt; entry, in join order.</summary>
        public GdDict<int, RosterEntry> Players { get; } = new GdDict<int, RosterEntry>();
        /// <summary>Client: the host flag of each row as the server sent it (net.gd:323-324).</summary>
        readonly Dictionary<int, bool> _hostFlag = new Dictionary<int, bool>();

        /// <summary>Boot.content_version() on this build ("dev" matches anything, net.gd:250).</summary>
        public string Version = "dev";
        /// <summary>net.gd:42 room_pass (server).</summary>
        public string RoomPass = "";
        /// <summary>net.gd:41 room_name (server).</summary>
        public string RoomName = "";
        /// <summary>net.gd:38 local_name / local_pass (client).</summary>
        public string LocalName = "Player";
        /// <summary>--bot: register as a bot client (net.gd:245 register(..., bot)).</summary>
        public bool LocalBot;
        public string LocalPass = "";
        /// <summary>net.gd:48 local_look: my character ("" = from my name). A client sends it right after register
        /// (main.gd:331); the host's own entry starts with it (net.gd:294).</summary>
        public string LocalLook = "";
        /// <summary>Server: believe a client that says it's a --bot (the game then plays for it, it has no vote): only a test server does (AppEntry,
        /// tests); anywhere else it is a player like any other.</summary>
        public bool AllowBots;
        /// <summary>BotsS.setting (bots.gd:38).</summary>
        public string BotsMode = "on";
        /// <summary>Client: the refusal text the server sent (net.gd:478-480 _rejected).</summary>
        public string Rejected { get; private set; } = "";

        public string Lab { get; set; } = "";
        public bool Dedicated { get; private set; }

        /// <summary>net.gd:506-586 ledger / rounds_played / played: the party's points, wins, titles and shames by name for
        /// this server session (Core PartyLedger; recorded at every match end, ResultsFlow.Finish). The yard's Hall of
        /// Fame board and the crown / dunce cap read it.</summary>
        public readonly SmuckoDome.Core.Economy.PartyLedger Party = new SmuckoDome.Core.Economy.PartyLedger();

        /// <summary>net.gd "seq" of a roster row (join order; 0 when unknown, as players[pid].get("seq", 0)).</summary>
        public int SeqOf(int pid) => _seq.TryGetValue(pid, out int s) ? s : 0;
        /// <summary>Labs: a lab player's "seq" (lobby.gd:485 seq 100 + k).</summary>
        public void LabSeq(int pid, int seq) => _seq[pid] = seq;

        /// <summary>Peer -&gt; name of every roster row (net.gd record_round's `players`).</summary>
        public GdDict<int, string> Names()
        {
            var d = new GdDict<int, string>();
            foreach (var kv in Players)
                d[kv.Key] = kv.Value.Name;
            return d;
        }
        public bool ShortRounds { get; set; }

        public event Action<int>? PlayerJoined;
        public event Action<int>? PlayerLeft;
        public event Action? PlayersUpdated;
        public event Action<string>? Logged;

        public Roster(INetFacade net)
        {
            _net = net;
            SilentFor = id => _net is FishNetFacade f ? f.SilentFor(id) : 0.0;
        }

        /// <summary>The roster's messages; call on every process before connecting (with every other Register).</summary>
        public static void RegisterMessages(INetFacade net)
        {
            net.Register<RegisterMsg>(MessageIds.Register);
            net.Register<PlayersMsg>(MessageIds.Players);
            net.Register<RejectedMsg>(MessageIds.Rejected);
            net.Register<BotsModeMsg>(MessageIds.BotsMode);
            net.Register<SetLookMsg>(MessageIds.SetLook);
        }

        /// <summary>Server side (net.gd:74-84 host): handlers, then the host's own player when not dedicated.
        /// <paramref name="audienceSink"/> receives the audience provider (FishNetFacade.AudienceSource).</summary>
        public void StartServer(bool dedicated, Action<Func<IReadOnlyList<int>>>? audienceSink = null)
        {
            Dedicated = dedicated;
            audienceSink?.Invoke(() => _audience);
            if (_net is FishNetFacade fn)
                fn.Joined = id => Players.ContainsKey(id) && !(_kicks.Count > 0 && _kicks.Exists(k => k.Pid == id));   // (not in their last second after a kick)
            _subs.Add(_net.OnServer<RegisterMsg>(OnRegister));
            _subs.Add(_net.OnServer<SetLookMsg>((pid, m) => ChangeLook(pid, m.Look)));
            _net.PeerDisconnected += OnPeerDisconnected;
            if (!dedicated)
                AddPlayer(1, LocalName);
        }

        /// <summary>Client side: register once FishNet gave us an id (net.gd's main.gd calls register on connected).</summary>
        public void StartClient()
        {
            _subs.Add(_net.OnClient<PlayersMsg>(OnPlayers));
            _subs.Add(_net.OnClient<RejectedMsg>(m => Rejected = m.Text));
            _subs.Add(_net.OnClient<BotsModeMsg>(m => BotsMode = m.Mode));
        }

        /// <summary>Client: send <c>register(name, pass, version)</c> (call when the facade says Ready).</summary>
        public void SendRegister()
        {
            _net.ToServer(new RegisterMsg { Name = LocalName, Pass = LocalPass, Version = Version, Bot = LocalBot }, Delivery.Reliable);
            _net.ToServer(new SetLookMsg { Look = LocalLook }, Delivery.Reliable);
        }

        public void Stop()
        {
            for (int i = 0; i < _subs.Count; i++)
                _subs[i].Dispose();
            _subs.Clear();
            _net.PeerDisconnected -= OnPeerDisconnected;
        }

        /// <summary>Server, every tick: the delayed disconnects after a refusal (net.gd:255 create_timer(0.5)).</summary>
        public void ServerTick(double dt)
        {
            for (int i = _kicks.Count - 1; i >= 0; i--)
            {
                var k = _kicks[i];
                k.T -= dt;
                if (k.T <= 0.0)
                {
                    _kicks.RemoveAt(i);
                    _net.Disconnect(k.Pid);
                }
                else
                    _kicks[i] = k;
            }
        }

        // ------------------------------------------------------------------ server

        /// <summary>net.gd:244-282 register.</summary>
        void OnRegister(int id, RegisterMsg m)
        {
            if (Players.ContainsKey(id) || _kicks.Exists(k => k.Pid == id))
                return;   // (in already, or refused and about to be dropped: one answer is enough)
            string pname = CleanName(m.Name, 16);
            string ver = CleanName(m.Version, 64);
            string mine = Version;
            if (ver != mine && ver != "dev" && mine != "dev")
            {
                LogLine(GdFormat.F("Version mismatch from %s: %s (server %s)", pname, ver, mine));
                Refuse(id, GdFormat.F("Your game is version %s but this server runs %s. Restart the game to update.", ver, mine));
                return;
            }
            if (RoomPass != "" && m.Pass != RoomPass)
            {
                LogLine(GdFormat.F("Wrong password from peer %d (%s)", id, pname));
                Refuse(id, GdFormat.F("Wrong password for '%s'.", RoomName));
                return;
            }
            string banned = BanReason?.Invoke(pname, id) ?? "";   // (kick.gd ban_reason)
            if (banned != "")
            {
                LogLine(GdFormat.F("Refused %s: kicked a little while ago.", pname));
                Refuse(id, banned);
                return;
            }
            if (pname == "")
                pname = GdFormat.F("Player%d", Players.Count + 1);
            string bas = pname;
            int n = 2;
            while (NameTaken(pname))
            {
                pname = GdFormat.F("%s %d", Chat.ChatNet.Cut(bas, 13), n);
                n += 1;
            }
            AddPlayer(id, pname, m.Bot && AllowBots);
        }

        /// <summary>Server: how long nothing has come from a player (seconds; tests set it).</summary>
        public Func<int, double> SilentFor;
        /// <summary>Server: nothing has come from them for a while: their game crashed or their line is down, and only their body still stands here.</summary>
        public bool OutOfTouch(int id) => SilentFor(id) > 3.0;

        /// <summary>Server: kick.gd's ban check at register (name, peer -&gt; why not, "" = they may join).</summary>
        public Func<string, int, string>? BanReason;

        /// <summary>Server: kick.gd remove's drop: tell a player why, then disconnect them (a roster row with no
        /// connection, a filler, just leaves).</summary>
        public void Remove(int id, string text)
        {
            if (!_net.IsServer || !Players.ContainsKey(id))
                return;
            if (IsPeer(id))
                Refuse(id, text, 1.0);
            else
                OnPeerDisconnected(id);
        }

        void Refuse(int id, string text, double delay = RejectDelay)
        {
            _net.ToPeer(id, new RejectedMsg { Text = text }, Delivery.Reliable);
            _kicks.Add((id, delay));
        }

        /// <summary>A name as everyone gets to see it: chat's clean-up (one line, no hidden marks) and no angle brackets, which the screens read as
        /// markup; at most this long. Before anything is logged or answered with it.</summary>
        static string CleanName(string s, int most) =>
            GdStrings.StripEdges(Chat.ChatNet.Cut(GdStrings.StripEdges(Chat.ChatNet.Clean(s.Replace("<", "").Replace(">", ""))), most));

        /// <summary>net.gd:285-289 _name_taken (case-insensitive).</summary>
        bool NameTaken(string pname)
        {
            string low = pname.ToLowerInvariant();
            foreach (var kv in Players)
                if (kv.Value.Name.ToLowerInvariant() == low)
                    return true;
            return false;
        }

        /// <summary>net.gd:292-304 _add_player.</summary>
        void AddPlayer(int id, string pname, bool bot = false)
        {
            _joinSeq += 1;
            Players[id] = new RosterEntry { Name = pname, Color = Palette[_colorI % Palette.Length], Look = id == 1 && !Dedicated ? LocalLook : "", Bot = bot };
            _seq[id] = _joinSeq;
            _audience.Add(id);
            PickHost();
            _colorI += 1;
            LogLine(GdFormat.F("%s joined (peer %d). %d player(s) online.", pname, id, Players.Count));
            Sync();
            if (!Each(PlayerJoined, id) && id != 1)
                _net.ToPeer(id, new AnnounceMsg { Text = "Something went wrong while you were joining. If you can't play, please leave and join again." }, Delivery.Reliable);
        }

        /// <summary>net.gd:313-324 _pick_host.</summary>
        void PickHost()
        {
            if (!Players.ContainsKey(_hostId))
            {
                _hostId = 0;
                int best = 1 << 30;
                foreach (var kv in Players)
                {
                    int s = _seq.TryGetValue(kv.Key, out int v) ? v : 0;
                    if (s < best)
                    {
                        best = s;
                        _hostId = kv.Key;
                    }
                }
                if (_hostId != 0 && Players.Count > 1)
                    LogLine(GdFormat.F("%s is the server host now.", Players[_hostId].Name));
            }
        }

        /// <summary>
        /// net.gd:450-461 set_bots_mode_by (server): pid asks for BOTS "on" / "off". Only the host, or the listen
        /// server's own player. Returns "" when done, else why not ("value" / "host"). Logged on a change; everyone
        /// gets the setting (_bcast_bots_mode).
        /// </summary>
        public string SetBotsModeBy(int pid, string m)
        {
            if (m != "on" && m != "off")
                return "value";
            if (!(IsHost(pid) || (pid == 1 && !Dedicated)))
                return "host";
            string was = BotsMode;
            BotsMode = m;
            if (was != BotsMode)
                LogLine(GdFormat.F("Bots %s (%s)", BotsMode, Players.TryGetValue(pid, out var e) ? e.Name : "?"));
            _botsOut.Mode = BotsMode;
            foreach (int p in _audience)
                if (p != 1)
                    _net.ToPeer(p, _botsOut, Delivery.Reliable);
            return "";
        }

        /// <summary>net.gd _sync from outside (the wallet's _dress: a new outfit goes to every peer).</summary>
        public void Resync() => Sync();

        /// <summary>A look changed (net.gd look_changed): the yard re-dresses you where you stand (with the rig).</summary>
        public event Action<int>? LookChanged;

        /// <summary>net.gd:359-368 change_look (server): an unknown look becomes "" (a surprise); logged; everyone gets it.</summary>
        public void ChangeLook(int id, string look)
        {
            if (!Players.TryGetValue(id, out var e))
                return;
            look = SmuckoDome.Core.Players.Looks.Valid(look) ? look : "";
            if (e.Look == look)
                return;
            e.Look = look;
            LogLine(GdFormat.F("%s is now %s", e.Name, look != "" ? SmuckoDome.Core.Players.Looks.Nice(look) : "a surprise"));
            Sync();
            LookChanged?.Invoke(id);
        }

        /// <summary>net.gd:344-349 _sync: the roster and BOTS mode to every registered peer but 1.</summary>
        void Sync()
        {
            _out.Rows.Clear();
            foreach (var kv in Players)
                _out.Rows.Add(new PlayerRow
                {
                    Pid = kv.Key,
                    Name = kv.Value.Name,
                    Color = kv.Value.Color,
                    Look = kv.Value.Look,
                    Seq = _seq.TryGetValue(kv.Key, out int s) ? s : 0,
                    Host = kv.Key == _hostId,
                    Outfit = kv.Value.Outfit,
                });
            _botsOut.Mode = BotsMode;
            for (int i = 0; i < _audience.Count; i++)
            {
                int pid = _audience[i];
                if (pid != 1)
                {
                    _net.ToPeer(pid, _out, Delivery.Reliable);
                    _net.ToPeer(pid, _botsOut, Delivery.Reliable);
                }
            }
            PlayersUpdated?.Invoke();
        }

        /// <summary>net.gd:488-500 _on_peer_disconnected.</summary>
        void OnPeerDisconnected(int id)
        {
            if (!_net.IsServer)
                return;
            _kicks.RemoveAll(k => k.Pid == id);
            if (!Players.ContainsKey(id))
                return;
            LogLine(GdFormat.F("%s left.", Players[id].Name));
            Players.Remove(id);
            _seq.Remove(id);
            _audience.Remove(id);
            PickHost();
            Sync();
            Each(PlayerLeft, id);
        }

        /// <summary>Everybody who wants to know hears of it, also when one of them has a fault: or the player would be in the room without a body, or
        /// gone and their body still there. False: one had.</summary>
        static bool Each(Action<int>? all, int id)
        {
            bool ok = true;
            if (all != null)
                foreach (Action<int> one in all.GetInvocationList())
                    try
                    {
                        one(id);
                    }
                    catch (Exception e)
                    {
                        ok = false;
                        UnityEngine.Debug.LogException(e);
                    }
            return ok;
        }

        // ------------------------------------------------------------------ client

        /// <summary>net.gd:483-485 _c_players.</summary>
        void OnPlayers(PlayersMsg m)
        {
            Players.Clear();
            _hostFlag.Clear();
            for (int i = 0; i < m.Rows.Count; i++)
            {
                var r = m.Rows[i];
                var o = new GdDict<string, string>();   // (a copy: the facade reuses the message)
                if (r.Outfit != null)
                    foreach (var kv in r.Outfit) o[kv.Key] = kv.Value;
                Players[r.Pid] = new RosterEntry { Name = r.Name, Color = r.Color, Look = r.Look, Outfit = o };
                _hostFlag[r.Pid] = r.Host;
                if (r.Host)
                    _hostId = r.Pid;
            }
            PlayersUpdated?.Invoke();
        }

        // ------------------------------------------------------------------ IRoster

        /// <summary>net.gd:204-212 is_peer: a real endpoint (1 = the host's own player unless dedicated).</summary>
        public bool IsPeer(int pid)
        {
            if (pid == 1)
                return !Dedicated && _net.IsServer;
            if (_net is FishNetFacade f && _net.IsServer)
                return f.IsConnected(pid);
            return Players.ContainsKey(pid);
        }

        public bool IsBot(int pid) => !IsPeer(pid);
        public bool IsHost(int pid) => pid != 0 && pid == _hostId;
        public bool IAmHost => _hostFlag.TryGetValue(_net.MyId, out bool h) ? h : (_net.IsServer && IsHost(_net.MyId));
        public int HostId => _hostId;
        public IReadOnlyList<int> Audience => _audience;

        /// <summary>net.gd:588-593 log_line (the room-manager forward is phase 3).</summary>
        public void LogLine(string s)
        {
            string line = "[" + DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + "] " + s;
            UnityEngine.Debug.Log(line);
            Logged?.Invoke(line);
        }
    }
}
