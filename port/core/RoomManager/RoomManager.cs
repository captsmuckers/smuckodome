using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.RoomManager
{
    /// <summary>
    /// The room manager ("directory", scripts/directory.gd), engine-free. Friends' games talk to it over plain UDP (one
    /// JSON object per packet) to list rooms and create new ones; each room is its own dedicated server process on its
    /// own port; rooms send a heartbeat every 2 s and rooms that die or go quiet are dropped.
    ///
    /// Protocol (directory.gd:16-20; every answer also carries "proto": 1):
    ///   client -> {"op":"list"}                               &lt;- {"op":"rooms","rooms":[...],"full":bool,"content":{...}}
    ///   client -> {"op":"create","name":s,"pass":s,"nonce":s} &lt;- {"op":"starting"} ... then {"op":"created","port":n,"name":s}
    ///                                                          &lt;- {"op":"error","msg":s}
    ///   room   -> {"op":"beat","port","name","players","names","max","mode","locked","version"}  (from 127.0.0.1 only)
    ///                                                          &lt;- {"op":"close"} when the admin closed it
    ///   room   -> {"op":"log","port":n,"line":s}               (shown in the manager's log)
    ///   room   -> {"op":"bug","port":n,"tag":s,"line":json}   &lt;- {"op":"bug_ok","tag":s,"n":n}
    ///
    /// The console program (port/roommanager) owns the sockets and the clock: it feeds every packet to
    /// <see cref="HandlePacket"/> and calls <see cref="Tick"/> each frame, like Godot's _process.
    /// </summary>
    public sealed partial class RoomManager
    {
        /// <summary>directory.gd:26-30.</summary>
        public const int Proto = 1;
        public const int LogKeep = 3000;
        public const double BeatTimeout = 15.0;
        public const double StartTimeout = 30.0;
        public const double PeerTimeout = 30.0;
        /// <summary>directory.gd:51: seconds between GitHub release checks (the unauthenticated limit is 60 an hour).</summary>
        public const double UpdateEvery = 600.0;

        readonly IRoomProcesses _os;
        readonly IManagerHost _host;
        readonly IManagerFiles _files;
        readonly IHttpFetch? _http;

        public int Port = 9960;
        public int PortLo = 9961;
        public int PortHi = 9979;
        public int MaxRooms = 19;
        public long IdleExit = 300;
        /// <summary>port -> room, in insertion order (directory.gd:39 rooms).</summary>
        public readonly GdDict<int, RoomEntry> Rooms = new GdDict<int, RoomEntry>();
        double _clock;
        double _reapT;
        /// <summary>directory.gd:45 content_info: {"version", ...} sent with every room list.</summary>
        public GdDict<string, object?> ContentInfo = new GdDict<string, object?> { ["version"] = "dev" };
        /// <summary>Boot.content_version(): the version of the room build ("dev" when unknown).</summary>
        public string ContentVersion = "dev";
        /// <summary>The Unity dedicated server executable rooms run ("" = rooms can't start).</summary>
        public string RoomExe = "";
        /// <summary>Folder for the rooms' Unity logs ("" = Unity's default).</summary>
        public string RoomLogDir = "";
        public string WatchPath = "";
        public string UpdateRepo = "";
        public string UpdateAsset = "";
        double _updateT = 1.0;
        long _watchMtime;
        double _watchT;
        /// <summary>The manager's log (directory.gd:56).</summary>
        public readonly List<LogEntry> Logs = new List<LogEntry>();
        public string LogFile = "";
        public string UpdateStatus = "";
        public double StartedAt;
        /// <summary>directory.gd:63 bug_file (--bug-file) and bug_log.gd file_path (always written).</summary>
        public string BugFile = "";
        public string DefaultBugFile = "user://bug_reports.jsonl";
        public int BugCount = -1;

        readonly List<CloseTimer> _timers = new List<CloseTimer>();

        /// <summary>directory.gd:22-24 signals.</summary>
        public event Action? Changed;
        public event Action<string, string>? LogAdded;
        public event Action<GdDict<string, object?>>? BugAdded;
        /// <summary>A Net.log_line from the manager itself (also printed and added to <see cref="Logs"/> as "manager").</summary>
        public event Action<string>? ManagerLine;
        /// <summary>directory.gd:514-518 restart(): the watched file changed. The program exits with code 3 (the start
        /// script relaunches it); rooms keep running and the next manager adopts them.</summary>
        public event Action? RestartRequested;

        sealed class CloseTimer
        {
            public double Left;
            public int Port;
            public RoomEntry Room = null!;
        }

        public RoomManager(IRoomProcesses processes, IManagerHost host, IManagerFiles files, IHttpFetch? http = null)
        {
            _os = processes;
            _host = host;
            _files = files;
            _http = http;
        }

        /// <summary>The manager's own clock (seconds since start, advanced by <see cref="Tick"/>).</summary>
        public double Clock => _clock;

        // ------------------------------------------------------------------ logs

        /// <summary>directory.gd:68-76 add_log: every manager line (and every lobby's "log") lands here and in the file.</summary>
        public void AddLog(string source, string line)
        {
            string t = _host.TimeOfDay();
            Logs.Add(new LogEntry(t, source, line));
            if (Logs.Count > LogKeep)
                Logs.RemoveRange(0, Logs.Count - LogKeep);
            if (LogFile != "")
                _files.AppendLine(LogFile, GdFormat.F("[%s] %-14s %s", t, source, line));
            LogAdded?.Invoke(source, line);
        }

        /// <summary>Net.log_line (net.gd:589-593) as the manager uses it: print "[time] line", then directory.gd:79-80
        /// _on_net_log adds it as source "manager".</summary>
        public void Log(string s)
        {
            _host.Print("[" + _host.TimeOfDay() + "] " + s);
            ManagerLine?.Invoke(s);
            AddLog("manager", s);
        }

        void Warn(string s) => _host.PrintError("WARNING: " + s);
        void Error(string s) => _host.PrintError("ERROR: " + s);

        void EmitChanged() => Changed?.Invoke();

        // ------------------------------------------------------------------ setup

        /// <summary>Error codes of <see cref="Setup"/> (Godot Error values).</summary>
        public const int Ok = 0, ErrCantOpen = 19, ErrFileNotFound = 7, ErrInUse = 22;

        /// <summary>
        /// directory.gd:83-136 setup. <paramref name="listenUdp"/> / <paramref name="listenHttp"/> open the sockets (false =
        /// failed). <paramref name="build"/> is what the program found at --content (null when there is no --content).
        /// Godot read content.pck into memory here and served it; Unity rooms run the build at <see cref="RoomExe"/>.
        /// </summary>
        public int Setup(ManagerConfig c, Func<int, bool> listenUdp, Func<int, bool> listenHttp, ServerBuild? build)
        {
            StartedAt = _host.UnixTime();
            if (c.LogFile != "")
            {
                string lf = c.LogFile;
                if (_files.Exists(lf) && _files.Length(lf) > 5_000_000)
                    _files.Rename(lf, lf + ".old");
                LogFile = lf;
            }
            BugFile = c.BugFile;
            Port = c.Port;
            PortLo = c.PortLo;
            PortHi = c.PortHi;
            MaxRooms = c.MaxRooms;
            IdleExit = c.IdleExit;
            if (!listenUdp(Port))
                return ErrInUse;
            Log(GdFormat.F("Room manager on UDP %d. Rooms use UDP %d-%d (max %d).", Port, PortLo, PortHi, MaxRooms));
            WatchPath = c.Watch;
            UpdateRepo = c.UpdateFrom;
            UpdateAsset = c.UpdateAsset;
            if (UpdateRepo != "" && WatchPath == "")
            {
                Warn("--update-from needs --watch=<server build zip> to know where to save updates; updates are off.");
                UpdateRepo = "";
            }
            if (UpdateRepo != "")
                Log(GdFormat.F("Checking github.com/%s for updates", UpdateRepo));
            if (WatchPath != "")
                _watchMtime = _files.ModifiedTime(WatchPath);
            RoomLogDir = c.RoomLogs;
            if (build != null && build.Error == "")
            {
                ContentVersion = build.Version;
                RoomExe = build.Exe;
            }
            else if (build == null)
                RoomExe = c.RoomExe;
            string ver = ContentVersion;
            ContentInfo = new GdDict<string, object?> { ["version"] = ver };
            if (c.HasContent)
            {
                if (build == null || build.Error != "")
                {
                    string why = build == null ? "no build" : build.Error;
                    if (UpdateRepo == "")
                    {
                        Error(GdFormat.F("Can't use the server build %s (%s)", c.Content, why));
                        return ErrFileNotFound;
                    }
                    // NEW (no Godot twin): the first install can come from the update check itself.
                    Warn(GdFormat.F("No usable server build at %s (%s): rooms can't start until the update check installs one.", c.Content, why));
                }
                ContentInfo = new GdDict<string, object?> { ["version"] = ver, ["url"] = c.ContentUrl, ["http_port"] = (long)c.HttpPort };
            }
            if (c.HttpOn)
            {
                if (!listenHttp(c.HttpPort))
                {
                    Error(GdFormat.F("Can't open HTTP port %d for the status page", c.HttpPort));
                    return ErrCantOpen;
                }
                StatusMode = c.Status;
                Log(GdFormat.F("Rooms run version %s; status page and /version on TCP %d%s", ver, c.HttpPort,
                    c.ContentUrl != "" ? " (clients are told " + c.ContentUrl + ")" : ""));
            }
            if (c.HasContent && ver == "dev")
                Warn("The server build has no version.txt, so the manager reports version 'dev'.");
            if (RoomExe == "")
                Warn("No room executable (--room-exe or --content): creating rooms will fail.");
            return Ok;
        }

        // ------------------------------------------------------------------ the frame

        /// <summary>directory.gd:139-172 _process minus the socket polling (the program delivers packets through
        /// <see cref="HandlePacket"/> before calling this) and the HTTP server (<see cref="HandleHttp"/>), then the
        /// close_room timers (Godot SceneTreeTimers: time_left -= dt, fire at &lt;= 0) and the finished HTTP requests.</summary>
        public void Tick(double dt)
        {
            _clock += dt;
            if (UpdateRepo != "" && _upd == null)
            {
                _updateT -= dt;
                if (_updateT <= 0.0)
                {
                    _updateT = UpdateEvery;   // check again later: a new release installs itself without anyone restarting the server
                    CheckUpdate();
                }
            }
            if (WatchPath != "")
            {
                _watchT -= dt;
                if (_watchT <= 0.0)
                {
                    _watchT = 5.0;
                    long mt = _files.ModifiedTime(WatchPath);
                    if (mt != 0 && mt != _watchMtime)
                    {
                        Log(GdFormat.F("%s changed: restarting the manager on the new build. Running lobbies keep going.", WatchPath));
                        Restart();
                    }
                }
            }
            _reapT -= dt;
            if (_reapT <= 0.0)
            {
                _reapT = 1.0;
                Reap();
            }
            FireTimers(dt);
            PollUpdate();
        }

        void FireTimers(double dt)
        {
            if (_timers.Count == 0)
                return;
            var due = new List<CloseTimer>();
            for (int i = 0; i < _timers.Count; i++)
            {
                _timers[i].Left -= dt;
                if (_timers[i].Left <= 0.0)
                {
                    due.Add(_timers[i]);
                    _timers.RemoveAt(i);
                    i--;
                }
            }
            foreach (var t in due)
                if (Rooms.Has(t.Port) && t.Room.Pid > 0 && _os.IsRunning(t.Room.Pid))
                    _os.Kill(t.Room.Pid);
        }

        bool _restarting;

        /// <summary>directory.gd:514-518.</summary>
        public void Restart()
        {
            if (_restarting)
                return;
            _restarting = true;
            RestartRequested?.Invoke();
        }

        // ------------------------------------------------------------------ UDP protocol

        /// <summary>directory.gd:175-177 _send.</summary>
        void Send(IUdpPeer p, GdDict<string, object?> d)
        {
            d["proto"] = (long)Proto;
            p.Send(GdJson.Stringify(d));
        }

        /// <summary>directory.gd:147-151: one packet (UTF-8 text); anything that isn't a JSON object is ignored.
        /// A malformed field that would stop the GDScript handler with a script error stops this one too (and is logged
        /// to stderr), keeping what it had already done.</summary>
        public void HandlePacket(IUdpPeer p, string text)
        {
            if (!(GdJson.Parse(text) is GdDict<string, object?> msg))
                return;
            try
            {
                Handle(p, msg);
            }
            catch (InvalidCastException e)
            {
                _host.PrintError("SCRIPT ERROR (packet from " + p.Ip + "): " + e.Message);
            }
        }

        static object? Get(GdDict<string, object?> d, string k, object? fallback) => d.TryGetValue(k, out var v) ? v : fallback;

        /// <summary>GDScript bool(x) for the JSON values a heartbeat carries.</summary>
        static bool ToBool(object? v)
        {
            switch (v)
            {
                case bool b: return b;
                case double d: return d != 0.0;
                case long l: return l != 0;
                default: return GdVar.Truthy(v);
            }
        }

        /// <summary>directory.gd:180-216 _handle.</summary>
        void Handle(IUdpPeer p, GdDict<string, object?> msg)
        {
            switch (GdVar.Str(Get(msg, "op", "")))
            {
                case "list":
                    Send(p, new GdDict<string, object?> { ["op"] = "rooms", ["rooms"] = RoomList(), ["full"] = LiveCount() >= MaxRooms, ["content"] = ContentInfo });
                    break;
                case "create":
                    Create(p, msg);
                    break;
                case "beat":
                {
                    int rp = (int)GdVar.Int(Get(msg, "port", 0L));
                    bool local = RoomText.IsLocal(p.Ip);
                    if (local && !Rooms.Has(rp) && rp >= PortLo && rp <= PortHi)
                    {
                        // A room that outlived a manager restart: adopt it so its port isn't handed out twice.
                        Rooms[rp] = new RoomEntry
                        {
                            Name = GdVar.Str(Get(msg, "name", "Room")), Pid = -1, Locked = ToBool(Get(msg, "locked", false)), Players = 0,
                            Max = 12, Mode = "", LastBeat = _clock, Started = _clock, Ready = false, Nonce = "", Names = new List<object?>(),
                        };
                        Log(GdFormat.F("Adopted running room '%s' on port %d", Rooms[rp].Name, rp));
                    }
                    if (Rooms.Has(rp) && local)
                    {
                        var r = Rooms[rp];
                        if (!r.Ready)
                            Log(GdFormat.F("Room '%s' is up on port %d", r.Name, rp));
                        r.Ready = true;
                        r.LastBeat = _clock;
                        r.Players = GdVar.Int(Get(msg, "players", 0L));
                        r.Max = GdVar.Int(Get(msg, "max", 12L));
                        r.Mode = GdVar.Str(Get(msg, "mode", ""));
                        r.Names = Get(msg, "names", new List<object?>());
                        r.Version = GdVar.Str(Get(msg, "version", ""));
                        if (r.Closing)
                            Send(p, new GdDict<string, object?> { ["op"] = "close" });
                        EmitChanged();
                    }
                    break;
                }
                case "log":
                {
                    int lp = (int)GdVar.Int(Get(msg, "port", 0L));
                    if (Rooms.Has(lp) && RoomText.IsLocal(p.Ip))
                        AddLog(Rooms[lp].Name, GdVar.Str(Get(msg, "line", "")));
                    break;
                }
                case "bug":
                {
                    int bp = (int)GdVar.Int(Get(msg, "port", 0L));
                    if (Rooms.Has(bp) && RoomText.IsLocal(p.Ip))
                    {
                        int n = AddBug(Rooms[bp].Name, GdVar.Str(Get(msg, "line", "")));
                        Send(p, new GdDict<string, object?> { ["op"] = "bug_ok", ["tag"] = GdVar.Str(Get(msg, "tag", "")), ["n"] = (long)n });
                    }
                    break;
                }
            }
        }

        /// <summary>directory.gd:219-237 add_bug: a lobby's bug report (one JSON line), numbered, written to the default
        /// bug file and to --bug-file when that is another file.</summary>
        public int AddBug(string room, string line)
        {
            if (!(GdJson.Parse(line) is GdDict<string, object?> rep))
                return 0;
            if (BugCount < 0)
                BugCount = _files.CountLines(BugFile != "" ? BugFile : DefaultBugFile);
            BugCount += 1;
            rep["n"] = (long)BugCount;
            rep["room"] = room;
            string o = GdJson.Stringify(rep);
            if (!_files.AppendLine(DefaultBugFile, o))
                Warn("Can't write bug report to " + DefaultBugFile);
            if (BugFile != "" && BugFile != DefaultBugFile)
                if (!_files.AppendLine(BugFile, o))
                    Warn("Can't write bug report to " + BugFile);
            string details = GdStrings.GetSlice(GdVar.Str(Get(rep, "details", "")), "\n", 0);
            AddLog(room, GdFormat.F("Bug report #%d from %s: %s  %s", BugCount, GdVar.Str(Get(rep, "player", "?")), GdVar.Str(Get(rep, "category", "")),
                SubstrCp(details, 80)));
            BugAdded?.Invoke(rep);
            return BugCount;
        }

        /// <summary>String.substr(0, n) counting code points.</summary>
        static string SubstrCp(string s, int n)
        {
            int i = 0, cps = 0;
            while (i < s.Length && cps < n)
            {
                i += char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]) ? 2 : 1;
                cps++;
            }
            return s.Substring(0, i);
        }

        /// <summary>directory.gd:240-248 _room_list: ready rooms, sorted by name (natural order, ignoring case).</summary>
        public List<object?> RoomList()
        {
            var o = new List<GdDict<string, object?>>();
            foreach (var kv in Rooms)
            {
                var r = kv.Value;
                if (r.Ready)
                    o.Add(new GdDict<string, object?>
                    {
                        ["name"] = r.Name, ["port"] = (long)kv.Key, ["players"] = r.Players, ["max"] = r.Max, ["mode"] = r.Mode,
                        ["locked"] = r.Locked, ["version"] = r.Version,
                    });
            }
            GdSort.Custom(o, (a, b) => RoomText.NaturalNoCaseCmp((string)a["name"]!, (string)b["name"]!) < 0);
            var list = new List<object?>(o.Count);
            foreach (var d in o)
                list.Add(d);
            return list;
        }

        /// <summary>directory.gd:251-252.</summary>
        public int LiveCount() => Rooms.Count;

        /// <summary>The room's command line: the Unity engine flags, then "--" and the same user flags directory.gd:293-295
        /// gave the Godot room (Unity's LaunchArgs reads what follows "--"; --no-patch is accepted and ignored there).</summary>
        public List<string> RoomArgs(int rp, string rname, string pw)
        {
            var args = new List<string> { "-batchmode", "-nographics" };
            if (RoomLogDir != "")
            {
                args.Add("-logFile");
                args.Add(System.IO.Path.Combine(RoomLogDir, GdFormat.F("room-%d.log", rp)));
            }
            args.Add("--");
            args.AddRange(RoomUserArgs(rp, rname, IdleExit, Port, pw));
            return args;
        }

        /// <summary>directory.gd:293-295: the flags after "--". Unity has no content packs, so always --no-patch.</summary>
        public static List<string> RoomUserArgs(int rp, string rname, long idleExit, int dirPort, string pw)
        {
            var a = new List<string> { "--no-patch", "--server", GdFormat.F("--port=%d", rp), "--room=" + rname, GdFormat.F("--idle-exit=%d", idleExit), GdFormat.F("--dir-port=%d", dirPort) };
            if (pw != "")
                a.Add("--pass=" + pw);
            return a;
        }

        /// <summary>directory.gd:263-304 _create.</summary>
        void Create(IUdpPeer p, GdDict<string, object?> msg)
        {
            string nonce = GdVar.Str(Get(msg, "nonce", ""));
            // Clients retry every half second until the room is ready: answer retries for the same request.
            foreach (var kv in Rooms)
            {
                if (kv.Value.Nonce == nonce && nonce != "")
                {
                    Send(p, kv.Value.Ready
                        ? new GdDict<string, object?> { ["op"] = "created", ["port"] = (long)kv.Key, ["name"] = kv.Value.Name }
                        : new GdDict<string, object?> { ["op"] = "starting" });
                    return;
                }
            }
            string rname = RoomText.CleanName(GdVar.Str(Get(msg, "name", "")));
            if (rname == "")
                rname = GdFormat.F("Room %d", Rooms.Count + 1);
            foreach (var kv in Rooms)
            {
                if (kv.Value.Name.ToLowerInvariant() == rname.ToLowerInvariant())
                {
                    Send(p, new GdDict<string, object?> { ["op"] = "error", ["msg"] = GdFormat.F("There's already a server called '%s'.", rname) });
                    return;
                }
            }
            if (LiveCount() >= MaxRooms)
            {
                Send(p, new GdDict<string, object?> { ["op"] = "error", ["msg"] = GdFormat.F("No room for another server right now (%d running). Join one instead.", MaxRooms) });
                return;
            }
            int rp = -1;
            for (int i = PortLo; i <= PortHi; i++)
            {
                if (!Rooms.Has(i))
                {
                    rp = i;
                    break;
                }
            }
            if (rp < 0)
            {
                Send(p, new GdDict<string, object?> { ["op"] = "error", ["msg"] = "No room for another server right now (no free ports). Join one instead." });
                return;
            }
            string pw = SubstrCp(GdVar.Str(Get(msg, "pass", "")), 32);
            int pid = RoomExe == "" ? -1 : _os.Start(RoomExe, RoomArgs(rp, rname, pw));
            if (pid <= 0)
            {
                Send(p, new GdDict<string, object?> { ["op"] = "error", ["msg"] = "Could not start the server." });
                return;
            }
            Rooms[rp] = new RoomEntry
            {
                Name = rname, Pid = pid, Locked = pw != "", Players = 0, Max = 12, Mode = "starting", LastBeat = _clock, Started = _clock,
                Ready = false, Nonce = nonce, Names = new List<object?>(),
            };
            Log(GdFormat.F("Starting room '%s' on port %d (pid %d)%s", rname, rp, pid, pw != "" ? " [password]" : ""));
            EmitChanged();
            Send(p, new GdDict<string, object?> { ["op"] = "starting" });
        }

        // ------------------------------------------------------------------ reaping and closing

        /// <summary>directory.gd:469-484 _reap: drop rooms whose process ended, that stopped sending heartbeats for 15 s,
        /// or that never sent one within 30 s (killing the process when it is still there).</summary>
        public void Reap()
        {
            foreach (int rp in Rooms.Keys())
            {
                var r = Rooms[rp];
                string why = "";
                if (r.Pid > 0 && !_os.IsRunning(r.Pid))
                    why = "closed";
                else if (r.Ready && _clock - r.LastBeat > BeatTimeout)
                    why = "stopped responding";
                else if (!r.Ready && _clock - r.Started > StartTimeout)
                    why = "never started";
                if (why != "")
                {
                    if (r.Pid > 0 && _os.IsRunning(r.Pid))
                        _os.Kill(r.Pid);
                    Log(GdFormat.F("Room '%s' (port %d) %s", r.Name, rp, why));
                    Rooms.Remove(rp);
                    EmitChanged();
                }
            }
        }

        /// <summary>directory.gd:487-497 close_room: ask a lobby to shut down (works for adopted lobbies too: the request
        /// rides on the heartbeat reply); a room this manager started is killed 4 s later if it is still running.</summary>
        public void CloseRoom(int rp)
        {
            if (!Rooms.Has(rp))
                return;
            var r = Rooms[rp];
            r.Closing = true;
            Log(GdFormat.F("Closing lobby '%s' (port %d)", r.Name, rp));
            if (r.Pid > 0)
                _timers.Add(new CloseTimer { Left = 4.0, Port = rp, Room = r });
        }

        /// <summary>directory.gd:500-504 stop_all.</summary>
        public void StopAll()
        {
            foreach (int rp in Rooms.Keys())
            {
                CloseRoom(rp);
                if (Rooms[rp].Pid > 0 && _os.IsRunning(Rooms[rp].Pid))
                    _os.Kill(Rooms[rp].Pid);
            }
        }

        /// <summary>directory.gd:507-511.</summary>
        public long PlayerCount()
        {
            long n = 0;
            foreach (var kv in Rooms)
                n += kv.Value.Players;
            return n;
        }

        /// <summary>directory.gd:521-526 _exit_tree: on a normal exit, kill the rooms this manager started; when restarting
        /// for an update (--watch set), leave them running for the next manager to adopt.</summary>
        public void Shutdown()
        {
            if (WatchPath != "")
                return;
            foreach (var kv in Rooms)
                if (kv.Value.Pid > 0 && _os.IsRunning(kv.Value.Pid))
                    _os.Kill(kv.Value.Pid);
        }
    }
}
