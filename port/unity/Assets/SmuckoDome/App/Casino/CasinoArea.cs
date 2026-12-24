using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.World;
using SmuckoDome.Game.WorldButtons;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec2 = System.Numerics.Vector2;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// scripts/lobby/casino_area.gd (P4-CAS-09, the server half; the client's fade and build are CAS-10): SMUCKO'S as its own
    /// area of THE YARD. Always present and light: the cellar doors and their buttons, who is where, and when the casino
    /// (<see cref="Casino"/>) exists.
    /// - The way in and out: aim at the cellar doors' handle and LEFT-CLICK (a world button), a fade, and you're at the
    ///   foot of the stairs; the way out is the push bar on the door at the top of the stairs. No pads. 86'd: the doors'
    ///   LED says so and for how long.
    /// - Zones: a player is in "casino" while inside its walls (or in one of its seats), else "yard". Snapshots go by zone
    ///   (LobbyMode.NetZone / PeerZone); every client is told the zones when they change.
    /// - The server builds the casino on the first way in and frees it IDLE_FREE s after the last player left, once no
    ///   table holds anyone's chips (IDLE_MAX at the latest: the teardown pays back whatever is still held). What outlives
    ///   it is Core <see cref="Store"/>.
    /// - A client's casino messages start once it says it has the casino built (s_ready: PeerOk); until then it gets only
    ///   the zones and the fade.
    /// </summary>
    public sealed partial class CasinoArea : IButtonHandler
    {
        public const double IdleFreeDefault = 45.0, IdleMaxDefault = 180.0;
        public const string HandlerId = "casino_door";
        static readonly Rgba DoorCol = new Rgba(0.85f, 0.65f, 0.25f), ExitCol = new Rgba(0.3f, 0.85f, 0.4f);

        readonly LobbyMode _m;
        IGame G => _m.Game;
        public Casino? Casino { get; private set; }
        /// <summary>pid -&gt; in the casino (server: from the bodies; clients: from _c_zones).</summary>
        public GdDict<int, bool> Zones = new GdDict<int, bool>();
        /// <summary>Server: pid -&gt; their client has the casino built (s_ready).</summary>
        public readonly GdDict<int, bool> Loaded = new GdDict<int, bool>();
        /// <summary>Never free it (labs that stand the host in the casino from the start).</summary>
        public bool Keep;
        public double IdleFree = IdleFreeDefault, IdleMax = IdleMaxDefault;
        public int Builds, Frees, In, Out, RefusedN, ReadyN;
        double _emptyT;
        bool _live;
        readonly GdDict<int, bool> _told = new GdDict<int, bool>();
        readonly List<IDisposable> _subs = new List<IDisposable>();
        /// <summary>Client: the fades this peer was told to show (labs; the fade itself is CAS-10).</summary>
        public int Fades;
        public bool ReadyOk;

        public CasinoArea(LobbyMode m) { _m = m; }

        string IButtonHandler.HandlerId => HandlerId;

        /// <summary>casino_area.gd:160-183 build (every peer): the doors, their buttons, the messages.</summary>
        public void Build()
        {
            BuildDoor();
            var n = G.Net;
            CasinoMsgs.Register(n);
            _subs.Add(n.OnClient<CasinoZonesMsg>(m => { if (!n.IsServer) { Zones = new GdDict<int, bool>(); foreach (var i in m.Ids) Zones[i] = true; } }));
            _subs.Add(n.OnClient<CasinoFadeMsg>(_ => { Fades++; StartFade(); }));
            _subs.Add(n.OnClient<CasinoBanMsg>(m => MyBan = m.Secs));
            _subs.Add(n.OnClient<CasinoReadyOkMsg>(_ => ReadyOk = true));
            _subs.Add(n.OnClient<CasinoMeMsg>(m => Casino?.OnMe(m)));
            _subs.Add(n.OnClient<CasinoResultMsg>(m => Casino?.OnResult(m)));
            _subs.Add(n.OnClient<CasinoPopMsg>(m => Casino?.OnPop(m)));
            _subs.Add(n.OnClient<CasinoBoardMsg>(m => Casino?.OnBoard(m)));
            _subs.Add(n.OnClient<CasinoStageMsg>(m => Casino?.Stage?.OnState(m)));
            // (the facade decodes into one reused instance per message type: keep copies, never m)
            _subs.Add(n.OnClient<CbtnNopeMsg>(m => { Casino?.Nopes.Add(new CbtnNopeMsg { Tid = m.Tid, Bid = m.Bid, Why = m.Why }); Casino?.Btn.OnNopeMsg(m); }));
            _subs.Add(n.OnClient<CbtnPressedMsg>(m => Casino?.Btn.OnPressedMsg(m)));
            _subs.Add(n.OnClient<CbtnEnteredMsg>(m => Casino?.Btn.OnEnteredMsg(m)));
            _subs.Add(n.OnClient<CbtnOutMsg>(_ => Casino?.Btn.OnOutMsg()));
            _subs.Add(n.OnClient<CbtnPendMsg>(m => Casino?.Btn.OnPendMsg(m)));
            _subs.Add(n.OnClient<CbtnFlashMsg>(m => Casino?.Btn.OnFlashMsg(m)));
            _subs.Add(n.OnClient<BjStateWire>(m => Casino?.Blackjack?.OnState(m.S)));
            _subs.Add(n.OnClient<PkStateWire>(m => Casino?.Poker?.OnState(m.A)));
            _subs.Add(n.OnClient<PkHoleMsg>(m => Casino?.Poker?.OnHole(m.H, m.I, m.C)));
            _subs.Add(n.OnClient<CasinoLetGoMsg>(_ => Casino?.OnLetGo()));
            _subs.Add(n.OnClient<CasinoTableMsg>(m => Casino?.OnTableMsg(m)));
            _subs.Add(n.OnClient<LilithAudioMsg>(m => Casino?.Bar?.Talk.OnAudio(m)));
            _subs.Add(n.OnServer<CasinoReadyMsg>(OnReady));
            _subs.Add(n.OnServer<CbtnPressReq>((pid, m) => Casino?.Btn.OnPressReq(pid, m)));
            _subs.Add(n.OnServer<CbtnEnterReq>((pid, m) => Casino?.Btn.OnEnterReq(pid, m)));
            _subs.Add(n.OnServer<CbtnLeaveReq>((pid, m) => Casino?.Btn.OnLeaveReq(pid)));
            _subs.Add(n.OnServer<CbtnHoverReq>((pid, m) => Casino?.Btn.OnHoverReq(pid, m)));
            _subs.Add(n.OnServer<PinballReq>((pid, m) => Casino?.Pinball?.OnReq(pid, m)));
            _subs.Add(n.OnServer<DuelReq>((pid, m) => (Casino != null && Casino.Tables.TryGetValue(m.Tid, out var dt) ? dt as DuelTable : null)?.OnReq(pid, m)));
        }

        public void Dispose()
        {
            foreach (var s in _subs)
                s.Dispose();
            _subs.Clear();
        }

        /// <summary>Where a body stands to click the doors' handle (yard side) and the push bar (on the landing).</summary>
        public static Vec3 DoorSpot() => L.Door + new Vec3(0, 1.0f, 1.9f);
        public static Vec3 ExitSpot() => L.At(new Vec3(0, (float)L.LandingY + 1.0f, L.Half.Y - 1.3f));

        /// <summary>layout.gd:282-303 build_door (the colliders and the plain shapes; the marquee's neon is the art pass) and
        /// casino_area.gd:186-205 _buttons.</summary>
        void BuildDoor()
        {
            var root = new GameObject("CasinoDoors").transform;
            root.SetParent(_m.transform, false);
            var d = L.Door;
            var ds = L.DoorSize;
            var slab = Bld.Box(root, new Vec3(ds.X + 0.4f, 0.35f, ds.Y + 0.3f), d + new Vec3(0, 0.17f, 0), new Rgba(0.62f, 0.62f, 0.6f), default, false);
            var flaps = new List<GameObject>();
            foreach (float sx in new[] { -1f, 1f })
                flaps.Add(Bld.Box(root, new Vec3(ds.X * 0.5f - 0.05f, 0.08f, ds.Y), d + new Vec3(sx * ds.X * 0.25f, 0.55f, 0), new Rgba(0.75f, 0.2f, 0.18f), new Vec3(-14, 0, 0), false));
            if (Bld.Draws)
                SmuckoDome.App.Yard.YardBoards.CellarDoors(root, d, ds.X, ds.Y, slab, flaps);
            Bld.Collider(root, new Vec3(ds.X + 0.4f, 0.3f, ds.Y + 0.3f), d + new Vec3(0, 0.15f, 0));
            var mq = d + new Vec3(0, 0, -1.3f);
            foreach (float sx in new[] { -1.6f, 1.6f })
                Bld.Box(root, new Vec3(0.12f, 3.4f, 0.12f), mq + new Vec3(sx, 1.7f, 0), new Rgba(0.15f, 0.15f, 0.17f), default, false);
            Bld.Box(root, new Vec3(3.6f, 1.0f, 0.2f), mq + new Vec3(0, 3.0f, 0), new Rgba(0.12f, 0.08f, 0.1f), default, false);
            CasinoSigns.Pic(root, "smuckos", mq + new Vec3(0, 3.03f, 0.1f), 0.74f, 0f, false);
            for (int i = 0; i < 14; i++)   // chaser bulbs round the frame (the marquee animates them: CasinoArea.Client)
            {
                float u = i / 14f;
                var p = i % 2 == 0 ? new Vec3(-1.75f + u * 3.5f, 3.48f, 0.12f) : new Vec3(-1.75f + u * 3.5f, 2.52f, 0.12f);
                var b = CasinoRoom.Glow(root, new Vec3(0.1f, 0.1f, 0.05f), mq + p, new Rgba(1f, 0.85f, 0.4f), 3.0f);
                if (b != null)
                {
                    b.name = "Chaser" + i;
                    Chasers.Add(b);
                }
            }
            Bld.Box(root, new Vec3(0.78f, 0.8f, 0.08f), mq + new Vec3(0, 2.1f, 0), new Rgba(0.12f, 0.08f, 0.1f), default, false);
            CasinoSigns.Pic(root, "down", mq + new Vec3(0, 2.1f, 0.0f), 0.64f, 0f, false);   // (down here: three chevrons that chase)
            // the handle on the slanted doors (yard side) and its LED on the frame: OPEN, or 86'D and how long
            float a = -14f * MathF.PI / 180f;
            var n = new Vec3(0, MathF.Cos(a), MathF.Sin(a));    // Basis(RIGHT, -14 deg) * UP
            var up = new Vec3(0, MathF.Sin(a), -MathF.Cos(a));  // ... * FORWARD
            var B = _m.WorldBtns;
            B.Add(this, "enter", root, WorldButtonPose.Face(d + new Vec3(0, 0.6f, 0.25f) + n * 0.05f, n, up), new ButtonOptions
            {
                Label = "SMUCKO'S (the casino, down the stairs)", Glyph = "SMUCKO'S", Color = DoorCol, Size = new Vec3(1.1f, 0.07f, 0.3f), GlyphH = 0.12, LedId = "door",
            });
            B.Led(this, "door", root, WorldButtonPose.Face(d + new Vec3(0, 0.18f, 1.07f), new Vec3(0, 0, 1), Vec3.UnitY),
                new LedOptions { Size = new Vec2(0.9f, 0.2f), Text = "OPEN", Ink = ExitCol });
            var ex = L.At(new Vec3(0, (float)L.LandingY + 1.05f, L.Half.Y - 0.115f));
            var exitRoot = new GameObject("ExitDoor").transform;   // (stays drawn while the yard is hidden)
            exitRoot.SetParent(root, false);
            _exitDoor = exitRoot;
            B.Add(this, "exit", exitRoot, WorldButtonPose.Face(ex, new Vec3(0, 0, -1), Vec3.UnitY), new ButtonOptions
            {
                Label = "BACK UP TO THE YARD", Glyph = "EXIT", Color = ExitCol, Size = new Vec3(1.0f, 0.07f, 0.16f), GlyphH = 0.1,
            });
        }

        // ------------------------------------------------------------------ the casino (server)

        /// <summary>casino_area.gd:207-245 _make: build the casino under the lobby.</summary>
        public Casino Make()
        {
            if (Casino != null)
                return Casino;
            var t0 = System.Diagnostics.Stopwatch.StartNew();
            var c = new Casino(_m, this);
            c.Build();
            Casino = c;
            if (G.Net.IsServer)
            {
                if (_live)
                    c.ServerStart();
                Store.Builds++;
                Builds++;
                Debug.Log("casino: open (" + t0.Elapsed.TotalMilliseconds.ToString("F0") + " ms)");
            }
            return c;
        }

        public void ServerStart()
        {
            _live = true;
            Casino?.ServerStart();
        }

        /// <summary>casino_area.gd:323-372 tick (server).</summary>
        public void Tick(double dt)
        {
            foreach (var pid in Store.Banned.Keys())
            {
                Store.Banned[pid] = Store.Banned[pid] - dt;
                if (Store.Banned[pid] <= 0.0)
                    Store.Banned.Remove(pid);
            }
            var c = Casino;
            var now = new GdDict<int, bool>();
            foreach (var p in _m.Players())
                if (InCasino(p, c))
                    now[p.PeerId] = true;
            if (!SameSet(now, Zones))
            {
                var gone = new List<int>();
                foreach (var pid in Zones.Keys())
                    if (!now.ContainsKey(pid))
                        gone.Add(pid);
                Zones = now;
                foreach (var pid in gone)
                    Unloaded(pid);
                (G as GameSession)?.Snaps.Refresh();
                TellAll();
            }
            if (SmuckoDome.App.Lobby.Casino.Smoke || LilithDemo.On)
                SmokeIn();   // (--lilith-demo: the host's own player, the demo's customer, goes down too)
            var aud = G.Net.Audience;
            foreach (var pid in aud)
                if (!_told.ContainsKey(pid) && pid != G.Net.MyId)
                {
                    _told[pid] = true;
                    G.Net.ToPeer(pid, ZonesMsg(), Delivery.Reliable);
                }
            foreach (var pid in _told.Keys())
                if (!Contains(aud, pid))
                    _told.Remove(pid);
            foreach (var pid in Loaded.Keys())
                if (!Zones.ContainsKey(pid) || !G.Roster.Players.Has(pid))
                    Unloaded(pid);
            if (Zones.Count > 0 && c == null)
                c = Make();
            if (c == null)
                return;
            c.Tick(dt);
            if (Zones.Count > 0 || Keep)
            {
                _emptyT = 0.0;
                return;
            }
            _emptyT += dt;
            if (_emptyT >= IdleFree && (c.HeldAll() == 0 || _emptyT >= IdleMax))
                FreeCasino();
        }

        static bool Contains(IReadOnlyList<int> l, int v)
        {
            for (int i = 0; i < l.Count; i++)
                if (l[i] == v)
                    return true;
            return false;
        }

        static bool SameSet(GdDict<int, bool> a, GdDict<int, bool> b)
        {
            if (a.Count != b.Count)
                return false;
            foreach (var k in a.Keys())
                if (!b.ContainsKey(k))
                    return false;
            return true;
        }

        /// <summary>casino_area.gd:376-379 _in: inside its walls, or in one of its seats.</summary>
        bool InCasino(IPlayer p, Casino? c) => CasinoRoom.InCasino(p.Position) || (c != null && c.Seats.ContainsKey(p.PeerId));

        /// <summary>casino_area.gd:383-395 _free: every bet paid back or settled first (casino teardown).</summary>
        void FreeCasino()
        {
            var c = Casino;
            if (c == null)
                return;
            Casino = null;
            Store.Teardowns++;
            Frees++;
            Debug.Log("casino: closed (empty " + _emptyT.ToString("F0") + " s)");
            _emptyT = 0.0;
            Loaded.Clear();
            c.Teardown();
        }

        /// <summary>The lobby is going away (a match loads): the casino's teardown pays every bet back.</summary>
        public void Shutdown()
        {
            // (a match that starts while this window is down in SMUCKO'S: put back the yard's ambient and sun, the orbit
            // camera, the vision; LeaveLocal does it on the stairs. Without it the next mode stayed dark: playtest 2026-12-17)
            if (Casino != null && SmuckoDome.Game.World.Build.Draws)
                Casino.ClientLeave();
            if (Casino != null && G.Net.IsServer)
            {
                var c = Casino;
                Casino = null;
                c.Teardown();
            }
            Dispose();
        }

        void Unloaded(int pid)
        {
            Loaded.Remove(pid);
            Casino?.ForgetPeer(pid);
        }

        CasinoZonesMsg ZonesMsg()
        {
            var m = new CasinoZonesMsg();
            foreach (var pid in Zones.Keys())
                m.Ids.Add(pid);
            return m;
        }

        void TellAll()
        {
            foreach (var pid in G.Net.Audience)
                if (pid != G.Net.MyId)
                {
                    _told[pid] = true;
                    G.Net.ToPeer(pid, ZonesMsg(), Delivery.Reliable);
                }
        }

        /// <summary>casino_area.gd:420-422 peer_ok: does this peer get the casino's messages?</summary>
        public bool PeerOk(int pid) => Keep || Loaded.ContainsKey(pid);

        void Fade(int pid)
        {
            if (pid == G.Net.MyId)
            {
                if (!G.Roster.Dedicated)
                {
                    Fades++;
                    StartFade();
                }
            }
            else
                G.Net.ToPeer(pid, new CasinoFadeMsg(), Delivery.Reliable);
        }

        /// <summary>casino_area.gd:429-437 _smoke_in (--casino-smoke, server): every --bot client goes down the stairs
        /// (Casino.SmokeTick moves them round the tables from there), and so does a --host run's own player, so a smoke
        /// run's screenshots show the casino floor. A --bot client named Late* waits until it asks
        /// (tools/perf_mode.sh --perf-enter).</summary>
        void SmokeIn()
        {
            var ro = G.Roster as Roster;
            foreach (var p in _m.Players())
            {
                int pid = p.PeerId;
                if (Zones.ContainsKey(pid))
                    continue;
                bool host = pid == G.Net.MyId && !G.Roster.Dedicated;   // (a --host run's own player: the shots' camera)
                if (!host && !(ro != null && ro.Players.TryGetValue(pid, out var re) && re.Bot && !re.Name.StartsWith("Late", StringComparison.Ordinal)))
                    continue;
                if (p.Vehicle != null || (p is PlayerBody pb && pb.Knocked > 0.0))
                    continue;   // (GoIn would refuse: try again next tick)
                GoIn(p);
            }
        }

        /// <summary>casino_area.gd:446-462 go_in: the way down (the door button; bots and labs). "" = gone down; else why not.</summary>
        public string GoIn(IPlayer p)
        {
            int pid = p.PeerId;
            if (Store.Banned.ContainsKey(pid))
            {
                RefusedN++;
                return "86'd";
            }
            if (p.Vehicle != null || (p is PlayerBody pb && pb.Knocked > 0.0))
            {
                RefusedN++;
                return "busy";
            }
            var c = Casino ?? Make();
            In++;
            Fade(pid);
            c.Enter(p);
            Zones[pid] = true;
            (G as GameSession)?.Snaps.Refresh();
            TellAll();
            return "";
        }

        /// <summary>casino_area.gd:466-484 go_out: the way up (the push bar).</summary>
        public void GoOut(IPlayer p)
        {
            var c = Casino;
            Out++;
            Fade(p.PeerId);
            if (c != null)
            {
                if (c.Seats.ContainsKey(p.PeerId))
                    c.Stand(p, true);
                c.Leave(p);
            }
            else
            {
                if (p is PlayerBody pb && pb.GrabTarget != null)
                    pb.Release();
                _m.Respawn(p, Casino.Outside);
            }
            Zones.Remove(p.PeerId);
            Unloaded(p.PeerId);
            (G as GameSession)?.Snaps.Refresh();
            TellAll();
        }

        /// <summary>casino_area.gd:487-500 s_ready: a client has its casino built: send it the tables.</summary>
        void OnReady(int pid, CasinoReadyMsg m)
        {
            if (m.Up)
            {
                if (!G.Roster.Players.Has(pid))
                    Unloaded(pid);   // (s_unready: a spectator's casino is gone)
                return;
            }
            bool watcher = !G.Roster.Players.Has(pid) && Zones.Count > 0;
            if (!watcher && (!Zones.ContainsKey(pid) || !G.Roster.Players.Has(pid)))
                return;
            var c = Casino ?? Make();
            Loaded[pid] = true;
            ReadyN++;
            c.ForgetPeer(pid);   // (its next sync sends everything)
            G.Net.ToPeer(pid, new CasinoReadyOkMsg(), Delivery.Reliable);
        }

        // ------------------------------------------------------------------ world buttons (server)

        public bool ButtonEnabled(int pid, string bid) => bid != "enter" || !Store.Banned.ContainsKey(pid);

        public void ButtonRefused(int pid, string bid, string why)
        {
            if (bid == "enter" && why == "disabled")
                _m.WorldBtns.Flash(pid, HandlerId, "door", "86'D  " + (int)Math.Ceiling(Store.Banned.Get(pid, 0.0)), 1.4);
        }

        public void OnButton(int pid, string bid)
        {
            if (!G.PlayersByPeer.TryGetValue(pid, out var p) || p == null || !p.Valid)
                return;
            if (bid == "enter" && !Zones.ContainsKey(pid))
            {
                if (GoIn(p) == "86'd")
                    ButtonRefused(pid, bid, "disabled");
            }
            else if (bid == "exit" && Zones.ContainsKey(pid))
                GoOut(p);
        }

        public void OnHold(int pid, string bid, double dt) { }
        public string ButtonLabel(string bid) => "";
        public string ButtonChip(string bid, bool lit) => "";

        // ------------------------------------------------------------------ the lobby's hooks

        /// <summary>casino_area.gd:528-538 zone_of_entity: "casino" or "yard" for snapshots.</summary>
        public string ZoneOfEntity(IEntity e)
        {
            if (e is IPlayer p)
                return Zones.ContainsKey(p.PeerId) ? "casino" : "yard";
            if (e.Meta.TryGetValue("zone", out var z) && z is string zs)
                return zs;
            if (e is PropBody pb && pb.Data.TryGetValue("zone", out var dz) && dz as string == "casino")
                return "casino";
            return "yard";
        }

        /// <summary>casino_area.gd:542-545 zone_of_peer: "" = a spectator (everything).</summary>
        public string ZoneOfPeer(int pid)
        {
            if (!G.PlayersByPeer.ContainsKey(pid))
                return "";
            return Zones.ContainsKey(pid) ? "casino" : "yard";
        }
    }
}
