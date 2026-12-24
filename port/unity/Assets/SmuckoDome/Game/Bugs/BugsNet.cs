using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Text;
using SmuckoDome.Core.Bugs;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Entities;
using SmuckoDome.Net;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Game.Bugs
{
    /// <summary>bugs.gd:272 _s_report (client -&gt; server, MessageIds.BugReport): a report or a note on an auto one.</summary>
    public sealed class BugReportMsg : INetMessage
    {
        public string Cat = "", Text = "", Ctx = "{}";
        public long Re;
        public void Write(NetWriter w) { w.String(Cat); w.String(Text); w.String(Ctx); w.VarInt(Re); }
        public void Read(NetReader r) { Cat = r.String(); Text = r.String(); Ctx = r.String(); Re = r.VarInt(); }
    }

    /// <summary>bugs.gd:231 _c_report (server -&gt; client): the answer.</summary>
    public sealed class BugAnswerMsg : INetMessage
    {
        public bool Ok;
        public long N;
        public string Msg = "";
        public void Write(NetWriter w) { w.Bool(Ok); w.VarInt(N); w.String(Msg); }
        public void Read(NetReader r) { Ok = r.Bool(); N = r.VarInt(); Msg = r.String(); }
    }

    /// <summary>bugs.gd:278 _s_unstuck (client -&gt; server) with the client's situation (JSON).</summary>
    public sealed class UnstuckAskMsg : INetMessage
    {
        public string Ctx = "{}";
        public void Write(NetWriter w) => w.String(Ctx);
        public void Read(NetReader r) => Ctx = r.String();
    }

    /// <summary>bugs.gd:244 _c_unstuck (server -&gt; client): {"ok", "why"} or {"ok", "n", "to", "where", "ctx"} (JSON).</summary>
    public sealed class UnstuckAnswerMsg : INetMessage
    {
        public string Json = "{}";
        public void Write(NetWriter w) => w.String(Json);
        public void Read(NetReader r) => Json = r.String();
    }

    /// <summary>
    /// scripts/bugs.gd on every peer (GameSession.Bugs): bug reports and UNSTUCK.
    /// Report (pause menu &gt; Report a bug, or F8): a category, the player's text and the attached info the client
    /// collects. The server checks it (BugRules.Check), adds its own view and appends ONE JSON line to bug_reports.jsonl
    /// in its own data folder (<see cref="RootFactory"/>: Unity's persistent data; tests a temp folder), or, as a room
    /// the manager started (--dir-port), forwards it to the manager on loopback UDP ({"op":"bug"} -&gt; {"op":"bug_ok"}),
    /// writing it itself when the manager doesn't answer in 4 s. The client keeps its own copy (my_bug_reports.jsonl).
    /// Nothing goes to any outside service: there is no webhook or web request here.
    /// Unstuck (pause menu): the server asks the mode (UnstuckPoint / UnstuckAllowed / Unstuck), frees you (drops
    /// what you hold, out of anyone's hands, awake) and files a "Stuck (auto)" report from before the teleport; the
    /// client's camera goes back to normal and a toast offers a note.
    /// </summary>
    public sealed class BugsNet : IDisposable
    {
        public const string FileName = "bug_reports.jsonl";
        public const string MyFileName = "my_bug_reports.jsonl";
        /// <summary>A peer's data folder by its name ("srv", "cl_Ann"); tests point it at a temp folder.</summary>
        public static Func<string, string> RootFactory = _ => UnityEngine.Application.persistentDataPath;

        readonly GameSession _s;
        readonly Roster _ro;
        readonly INetFacade _net;
        readonly List<IDisposable> _subs = new List<IDisposable>();
        public readonly string Root;
        public string FilePath => Path.Combine(Root, FileName);
        public string MyPath => Path.Combine(Root, MyFileName);
        /// <summary>The build's version (AppEntry: BuildInfo.Version).</summary>
        public string Version = "";
        /// <summary>The manager's port (--dir-port on a dedicated room), 0 = write it ourselves; ServerPort: ours.</summary>
        public int ForwardPort, ServerPort;
        /// <summary>The client's "where I am" in the yard (the casino adds its table; App sets it), else null.</summary>
        public Func<string?>? YardWhere;
        /// <summary>Seconds (tests can move it).</summary>
        public Func<double> Clock = () => _sw.Elapsed.TotalSeconds;
        static readonly Stopwatch _sw = Stopwatch.StartNew();

        // server
        readonly Dictionary<int, double> _lastReport = new Dictionary<int, double>(), _lastUnstuck = new Dictionary<int, double>();
        readonly Dictionary<int, int> _count = new Dictionary<int, int>();
        int _n = -1;
        UdpClient? _udp;
        readonly Dictionary<string, (Action<long> Done, double At, GdDict<string, object?> Rep)> _pending = new Dictionary<string, (Action<long>, double, GdDict<string, object?>)>();
        int _tag;
        public int Written, Forwarded;
        public readonly Dictionary<string, int> Rejected = new Dictionary<string, int>();

        // client
        /// <summary>The last auto report: {"n", "cat", "ctx"} until FollowUntil (the "add a note?" toast).</summary>
        public GdDict<string, object?> FollowUp = new GdDict<string, object?>();
        double _followUntil;
        public event Action<bool, long, string>? ReportResult;
        public event Action<GdDict<string, object?>>? UnstuckResult;
        /// <summary>hud.gd bug_toast(text, offer_note).</summary>
        public Action<string, bool> Toast = (_, __) => { };

        public static void RegisterMessages(INetFacade net)
        {
            net.Register<BugReportMsg>(MessageIds.BugReport);
            net.Register<BugAnswerMsg>(MessageIds.BugAnswer);
            net.Register<UnstuckAskMsg>(MessageIds.UnstuckAsk);
            net.Register<UnstuckAnswerMsg>(MessageIds.UnstuckAnswer);
        }

        public BugsNet(GameSession s, INetFacade net, Roster roster, string peerName)
        {
            _s = s;
            _net = net;
            _ro = roster;
            Root = RootFactory(peerName);
            if (net.IsServer)
            {
                _subs.Add(net.OnServer<BugReportMsg>((pid, m) => Receive(pid, m)));
                _subs.Add(net.OnServer<UnstuckAskMsg>((pid, m) => DoUnstuck(pid, ParseDict(m.Ctx))));
            }
            else
            {
                _subs.Add(net.OnClient<BugAnswerMsg>(m => ReportDone(m.Ok, m.N, m.Msg)));
                _subs.Add(net.OnClient<UnstuckAnswerMsg>(m => UnstuckDone(ParseDict(m.Json) ?? new GdDict<string, object?>())));
            }
        }

        public void Dispose()
        {
            foreach (var x in _subs) x.Dispose();
            _subs.Clear();
            _udp?.Dispose();
            _udp = null;
        }

        static GdDict<string, object?>? ParseDict(string json)
        {
            try { return GdJson.Parse(json) as GdDict<string, object?>; }
            catch (Exception) { return null; }
        }

        // ------------------------------------------------------------------ categories

        /// <summary>bugs.gd:99-103 game_names: mode id -&gt; its name (the yard isn't a game).</summary>
        public Dictionary<string, string> GameNames()
        {
            var o = new Dictionary<string, string>();
            foreach (var id in _s.Modes.Ids)
                if (id != "lobby" && _s.Modes.MetaOf(id) is { } m && m.Name != "")
                    o[id] = m.Name;
            return o;
        }

        public List<string> Categories() => BugRules.Categories(GameNames());

        /// <summary>bugs.gd:144-153 where_category.</summary>
        public string WhereCategory()
        {
            if (_s.ModeId == "lobby")
                return YardWhere?.Invoke() ?? "The yard";
            return BugRules.GameLabel(_s.ModeId, GameNames());
        }

        // ------------------------------------------------------------------ client

        /// <summary>bugs.gd:169-196 client_context: what this client knows about its situation.</summary>
        public GdDict<string, object?> ClientContext()
        {
            var d = new GdDict<string, object?>
            {
                ["version"] = Version, ["mode"] = _s.ModeId, ["where"] = WhereCategory(),
                ["os"] = UnityEngine.SystemInfo.operatingSystem,
                ["window"] = new List<object?> { (long)UnityEngine.Screen.width, (long)UnityEngine.Screen.height },
                ["ping_ms"] = 0L, ["fps"] = (long)Math.Round(1.0 / Math.Max(1e-3, UnityEngine.Time.smoothDeltaTime)),
                ["host"] = _net.IsServer, ["spectating"] = false, ["room"] = _ro.RoomName,
            };
            if (_s.Mode != null)
                d["mode_title"] = _s.Mode.Title;
            if (_s.PlayersByPeer.TryGetValue(_net.MyId, out var me) && me != null && me.Valid)
            {
                int fl = me.NetFlags;
                var p = me.Position;
                d["pos"] = BugRules.V(p.X, p.Y, p.Z);
                d["holding"] = (fl & 1) != 0;
                d["held_eid"] = (fl & 1) != 0 ? (long)(fl >> 8) : 0L;
                d["knocked"] = (fl & 2) != 0;
                d["eliminated"] = (fl & 8) != 0;
                d["in_vehicle"] = (fl & 16) != 0;
            }
            else
                d["pos"] = null;
            if (_s.RigImpl != null)
                d["camera"] = new GdDict<string, object?> { ["yaw"] = GdMath.Snapped(_s.RigImpl.Yaw, 0.01), ["override"] = _s.RigImpl.Override != null, ["watch_peer"] = (long)_s.RigImpl.WatchPeer };
            d["log"] = BugLog.Recent(BugRules.LogLines);
            d["errors"] = BugLog.Errors(10);
            return d;
        }

        /// <summary>bugs.gd:202-208 send_report (follow_n &gt; 0: a note on that auto report).</summary>
        public void SendReport(string cat, string text, GdDict<string, object?> ctx, long followN = 0)
        {
            if (text.Length > BugRules.MaxText)
                text = text.Substring(0, BugRules.MaxText);
            var m = new BugReportMsg { Cat = cat, Text = text, Ctx = BugRules.FitContext(ctx, cat, text), Re = followN };
            KeepMine(m, 0);
            if (_net.IsServer)
                Receive(_net.MyId, m);
            else
                _net.ToServer(m, Delivery.Reliable);
        }

        /// <summary>bugs.gd:212-217 request_unstuck.</summary>
        public void RequestUnstuck()
        {
            var ctx = ClientContext();
            if (_net.IsServer)
                DoUnstuck(_net.MyId, ctx);
            else
                _net.ToServer(new UnstuckAskMsg { Ctx = BugRules.FitContext(ctx) }, Delivery.Reliable);
        }

        void KeepMine(BugReportMsg m, long n)
        {
            var row = new GdDict<string, object?>
            {
                ["time"] = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss"), ["n"] = n, ["cat"] = m.Cat, ["text"] = m.Text, ["re"] = m.Re,
                ["ctx"] = ParseDict(m.Ctx) ?? new GdDict<string, object?>(),
            };
            BugLog.AppendLine(MyPath, GdJson.Stringify(row));
        }

        void ReportDone(bool ok, long n, string msg)
        {
            if (ok)
                FollowUp = new GdDict<string, object?>();
            ReportResult?.Invoke(ok, n, msg);
            Toast(ok ? GdFormat.F("Thanks! Report #%d sent.", n) : msg, false);
        }

        void UnstuckDone(GdDict<string, object?> d)
        {
            bool ok = GdVar.Truthy(d.Get("ok", false));
            if (ok)
            {
                if (_s.RigImpl != null)
                    _s.RigImpl.Override = null;   // (back to the normal camera)
                FollowUp = new GdDict<string, object?> { ["n"] = GdVar.Int(d.Get("n", 0L)), ["cat"] = GdVar.Str(d.Get("where", "")), ["ctx"] = d.Get("ctx", new GdDict<string, object?>()) };
                _followUntil = Clock() + 60.0;
            }
            UnstuckResult?.Invoke(d);
            if (ok)
                Toast(GdFormat.F("Unstuck! Report #%d was sent. Add a note?", GdVar.Int(d.Get("n", 0L))), true);
            else
                Toast(GdVar.Str(d.Get("why", "Can't unstuck right now.")), false);
        }

        /// <summary>bugs.gd:264-267 pending_follow_up: the "add a note?" for the last unstuck (empty when too old).</summary>
        public GdDict<string, object?> PendingFollowUp() =>
            FollowUp.Count == 0 || Clock() > _followUntil ? new GdDict<string, object?>() : FollowUp;

        // ------------------------------------------------------------------ server: receive + check

        void Answer(int pid, bool ok, long n, string msg)
        {
            if (pid == _net.MyId)
                ReportDone(ok, n, msg);
            else
                _net.ToPeer(pid, new BugAnswerMsg { Ok = ok, N = n, Msg = msg }, Delivery.Reliable);
        }

        /// <summary>bugs.gd:298-328 _receive: "" or why it was refused.</summary>
        public string Receive(int pid, BugReportMsg m)
        {
            var ctx = ParseDict(m.Ctx);
            double now = Clock();
            var (why, msg) = BugRules.Check(_ro.Players.ContainsKey(pid), ctx != null && m.Re >= 0,
                Encoding.UTF8.GetByteCount(m.Cat) + Encoding.UTF8.GetByteCount(m.Text) + Encoding.UTF8.GetByteCount(m.Ctx),
                m.Cat, BugRules.ValidCategory(m.Cat, GameNames()), _lastReport.TryGetValue(pid, out var lr) ? now - lr : (double?)null,
                _count.TryGetValue(pid, out var c) ? c : 0);
            if (why == "unknown")
                return why;
            if (why != "")
            {
                Rejected[why] = (Rejected.TryGetValue(why, out var k) ? k : 0) + 1;
                _ro.LogLine(GdFormat.F("Bug report from peer %d refused (%s)", pid, why));
                Answer(pid, false, 0, msg);
                return why;
            }
            _lastReport[pid] = now;
            _count[pid] = (_count.TryGetValue(pid, out var c2) ? c2 : 0) + 1;
            var rep = Report(pid, m.Re <= 0 ? "manual" : "note", m.Cat, BugRules.CleanText(m.Text, BugRules.MaxText), BugRules.CleanValue(ctx, 0));
            if (m.Re > 0)
                rep["re"] = m.Re;
            Deliver(rep, n => Answer(pid, true, n, ""));
            return "";
        }

        /// <summary>bugs.gd:370-409 server_view: the server's own view of a player now.</summary>
        public GdDict<string, object?> ServerView(int pid)
        {
            var d = new GdDict<string, object?> { ["state"] = _s.State, ["mode"] = _s.ModeId, ["players"] = (long)_ro.Players.Count };
            var md = _s.Mode;
            if (md != null)
            {
                d["mode_title"] = md.Title;
                d["time_left"] = GdMath.Snapped(md.TimeLeft, 0.1);
            }
            if (_s.PlayersByPeer.TryGetValue(pid, out var p) && p != null && p.Valid)
            {
                var pos = p.Position;
                var v = p.Velocity;
                d["pos"] = BugRules.V(pos.X, pos.Y, pos.Z);
                d["vel"] = BugRules.V(v.X, v.Y, v.Z);
                d["speed"] = GdMath.Snapped(v.Length(), 0.01);
                d["knocked"] = GdMath.Snapped(p.Knocked, 0.01);
                d["eliminated"] = p.Eliminated;
                d["team"] = (long)p.Team;
                d["frozen"] = p.Freeze;
                d["holding"] = Thing(p.GrabTarget);
                var by = new List<object?>();
                foreach (var o in _s.PlayersByPeer.Values())
                    if (o != null && o.Valid && o != p && o.GrabTarget == p)
                        by.Add(o.PName);
                d["held_by"] = by;
                d["vehicle"] = p.Vehicle != null && p.Vehicle.Valid ? p.Vehicle.VehicleKind : "";
                if (md != null)
                {
                    string sm = md.DebugSummary(p);
                    d["summary"] = sm.Length > 600 ? sm.Substring(0, 600) : sm;
                    if (md.Scoring?.Scores != null && md.Scoring.Scores.Has(pid))
                        d["score"] = md.Scoring.Scores[pid];
                }
            }
            else
                d["pos"] = null;
            return d;
        }

        /// <summary>bugs.gd:412-418 _thing.</summary>
        static string Thing(IEntity? t)
        {
            if (t == null || !t.Valid)
                return "";
            if (t is IPlayer pl)
                return "player " + pl.PName;
            string nm = t is IProp pr ? pr.PName : "";
            return GdFormat.F("%s #%d", nm != "" ? nm : t.Kind, (long)t.Eid);
        }

        /// <summary>bugs.gd:421-427 _report.</summary>
        GdDict<string, object?> Report(int pid, string kind, string cat, string text, object? ctx)
        {
            string name = _ro.Players.TryGetValue(pid, out var e) ? e.Name : "?";
            return new GdDict<string, object?>
            {
                ["time"] = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss"), ["unix"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                ["room"] = _ro.RoomName != "" ? _ro.RoomName : (!_ro.Dedicated ? "host" : "server"),
                ["version"] = Version, ["player"] = name, ["peer"] = (long)pid, ["kind"] = kind, ["category"] = cat, ["details"] = text,
                ["client"] = ctx as GdDict<string, object?> ?? new GdDict<string, object?>(), ["server"] = ServerView(pid),
                ["server_log"] = BugLog.Recent(BugRules.LogLines),
            };
        }

        /// <summary>bugs.gd:448-462 deliver: write it (or forward it to the room manager) and call done(n).</summary>
        public void Deliver(GdDict<string, object?> rep, Action<long> done)
        {
            if (ForwardPort > 0)
            {
                _udp ??= new UdpClient(new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, 0));
                _tag += 1;
                string tag = ServerPort + "-" + _tag;
                string line = BugRules.ToLine(rep);
                _pending[tag] = (done, Clock(), rep);
                var pkt = Encoding.UTF8.GetBytes(GdJson.Stringify(new GdDict<string, object?> { ["op"] = "bug", ["port"] = (long)ServerPort, ["tag"] = tag, ["line"] = line }));
                _udp.Send(pkt, pkt.Length, new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, ForwardPort));
                _ro.LogLine(GdFormat.F("Bug report from %s (%s): forwarded to the server app", GdVar.Str(rep.Get("player", "?")), GdVar.Str(rep.Get("category", ""))));
                return;
            }
            done(WriteLocal(rep));
        }

        long WriteLocal(GdDict<string, object?> rep)
        {
            if (_n < 0)
                _n = BugLog.CountLines(FilePath);
            _n += 1;
            rep["n"] = (long)_n;
            BugLog.AppendLine(FilePath, BugRules.ToLine(rep));
            Written += 1;
            string details = GdStrings.GetSlice(GdVar.Str(rep.Get("details", "")), "\n", 0);
            _ro.LogLine(GdFormat.F("Bug report #%d from %s: %s  %s", (long)_n, GdVar.Str(rep.Get("player", "?")), GdVar.Str(rep.Get("category", "")),
                details.Length > 80 ? details.Substring(0, 80) : details));
            return _n;
        }

        /// <summary>bugs.gd:63-78 _process: the manager's bug_ok answers; no answer in 4 s: write it ourselves.</summary>
        public void Tick()
        {
            if (_udp == null)
                return;
            while (_udp.Available > 0)
            {
                var from = new System.Net.IPEndPoint(System.Net.IPAddress.Any, 0);
                byte[] b;
                try { b = _udp.Receive(ref from); }
                catch (SocketException) { break; }
                if (ParseDict(Encoding.UTF8.GetString(b)) is { } msg && GdVar.Str(msg.Get("op", "")) == "bug_ok"
                    && _pending.TryGetValue(GdVar.Str(msg.Get("tag", "")), out var e))
                {
                    _pending.Remove(GdVar.Str(msg.Get("tag", "")));
                    Forwarded += 1;
                    e.Done(GdVar.Int(msg.Get("n", 0L)));
                }
            }
            foreach (var tag in new List<string>(_pending.Keys))
                if (Clock() - _pending[tag].At > 4.0)
                {
                    var e = _pending[tag];
                    _pending.Remove(tag);
                    e.Done(WriteLocal(e.Rep));
                }
        }

        // ------------------------------------------------------------------ server: unstuck

        void UnstuckAnswer(int pid, GdDict<string, object?> d)
        {
            if (pid == _net.MyId)
                UnstuckDone(d);
            else
                _net.ToPeer(pid, new UnstuckAnswerMsg { Json = GdJson.Stringify(d) }, Delivery.Reliable);
        }

        /// <summary>bugs.gd:516-526 unstuck_refusal.</summary>
        public string UnstuckRefusal(int pid)
        {
            _s.PlayersByPeer.TryGetValue(pid, out var p);
            bool body = p != null && p.Valid && _s.Mode != null;
            return BugRules.UnstuckRefusal(body, _lastUnstuck.TryGetValue(pid, out var lu) ? Clock() - lu : (double?)null,
                _s.State == "results", () => _s.Mode!.UnstuckAllowed(p!));
        }

        /// <summary>bugs.gd:486-513 _unstuck: "" or why not.</summary>
        public string DoUnstuck(int pid, GdDict<string, object?>? ctx)
        {
            string why = UnstuckRefusal(pid);
            if (why != "")
            {
                UnstuckAnswer(pid, new GdDict<string, object?> { ["ok"] = false, ["why"] = why });
                return why;
            }
            var p = _s.PlayersByPeer[pid];
            _lastUnstuck[pid] = Clock();
            var before = ServerView(pid);
            Vec3 to = _s.Mode!.UnstuckPoint(p);
            FreePlayer(p);
            _s.Mode.Unstuck(p, to);
            // where you really are now (a kart reset works out its own spot on the track)
            if (p.Vehicle != null && p.Vehicle.Valid)
                to = p.Vehicle.Position;
            else if (Vec3.Distance(p.Position, to) > 0.5f)
                to = p.Position;
            _ro.LogLine(GdFormat.F("UNSTUCK %s in %s: %s -> %s", p.PName, _s.ModeId, GdJson.Stringify(before.Get("pos", null)), GdJson.Stringify(BugRules.V(to.X, to.Y, to.Z))));
            var c = BugRules.CleanValue(ctx, 0) as GdDict<string, object?> ?? new GdDict<string, object?>();
            string where = GdVar.Str(c.Get("where", ""));
            var names = GameNames();
            if (!BugRules.ValidCategory(where, names) || where == BugRules.AutoCat)
                where = _s.ModeId != "lobby" ? BugRules.GameLabel(_s.ModeId, names) : "The yard";
            var rep = Report(pid, "auto", BugRules.AutoCat, "", c);
            rep["server"] = before;
            rep["where"] = where;
            var tov = BugRules.V(to.X, to.Y, to.Z);
            rep["unstuck"] = new GdDict<string, object?> { ["from"] = before.Get("pos", null), ["to"] = tov, ["mode"] = _s.ModeId };
            Deliver(rep, n => UnstuckAnswer(pid, new GdDict<string, object?> { ["ok"] = true, ["n"] = n, ["to"] = tov, ["where"] = where, ["ctx"] = c }));
            return "";
        }

        /// <summary>bugs.gd:529-536 free_player: drop what you hold, out of anyone's hands, awake.</summary>
        public void FreePlayer(IPlayer p)
        {
            if (p.GrabTarget != null)
                p.Release();
            foreach (var o in _s.PlayersByPeer.Values())
                if (o != null && o.Valid && o != p && o.GrabTarget == p)
                    o.Release();
            p.Knocked = 0.0;
            if (p is PlayerBody pb)
                pb.Charge = -1.0;
        }
    }
}
