using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.WorldButtons;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// casino_area.gd:552-800 (P4-CAS-10): the client half of the area, run every rendered frame (LobbyMode.ClientFrame) on
    /// a client and on the host (never a dedicated server).
    /// - A client builds its own copy of the casino while the player it draws (mine, or the one the camera watches) is in
    ///   the casino zone, behind a black fade: the fade goes on, two frames later the casino is built, and the fade lifts
    ///   once the body is down there and the casino is in. Then "my casino is built" (CasinoReadyMsg) goes to the server,
    ///   again every READY_RESEND s until it answers (CasinoReadyOkMsg); only then do the casino's messages come.
    /// - Back up the stairs, the copy leaves the screen at once and is freed UNLOAD_GRACE s later.
    /// - The host has the server's casino: it is only hidden while the host is in the yard (renderers and lights off;
    ///   the colliders stay, the server needs them).
    /// - Down there the yard isn't drawn; bodies in the other zone are hidden (they get no snapshots there).
    /// - The marquee over the cellar doors chases; the doors' LED reads OPEN, or 86'D and how long (CasinoBanMsg).
    /// Hiding is by Renderer / Light (enabled), like DeadlineMode.Watch: Godot's `visible` never touches collision.
    /// The build itself is a part at a time (S-SUBLVL, casino_area.gd:244-311: Casino.Throttle.cs, CAS-18).
    /// Not here yet: the model preload poll (:556-588), spectators (Unity has none yet), the casino's music (S-AUD).
    /// </summary>
    public sealed partial class CasinoArea
    {
        public const double UnloadGrace = 1.5, FadeMax = 4.0, ReadyResend = 1.0;

        /// <summary>The black fade's opacity (ClientUi draws it over everything); 1 while it holds.</summary>
        public double FadeAlpha;
        double _holdT = -1.0;
        int _loadIn = -1;
        Casino? _dying;
        double _dyingT, _readyT, _visT, _chaseT;
        bool _yardOff;
        /// <summary>Client: casinos built / freed on this peer, the last build's time (labs).</summary>
        public int Loads, Unloads, ReadySends;
        public double LoadMs;
        /// <summary>My 86'd seconds left (the doors' LED).</summary>
        public double MyBan;
        public readonly List<GameObject> Chasers = new List<GameObject>();
        public GameObject? Arrow;
        readonly HideSet _yard = new HideSet(), _hostCasino = new HideSet();
        readonly Dictionary<int, HideSet> _bodies = new Dictionary<int, HideSet>();
        readonly Dictionary<int, bool> _shown = new Dictionary<int, bool>();

        GameSession? Gs => G as GameSession;

        /// <summary>casino_area.gd:597-601 _viewer: whose view this peer draws (mine, or the body my camera watches).</summary>
        public int Viewer()
        {
            int pid = G.Net.MyId;
            var rig = Gs?.RigImpl;
            if (rig != null && rig.WatchPeer != 0)
                pid = rig.WatchPeer;
            return pid;
        }

        public bool ViewerIn() => Zones.ContainsKey(Viewer());

        /// <summary>Is this body drawn here (false: hidden as the other zone's)? Labs.</summary>
        public bool Shown(int eid) => !_shown.TryGetValue(eid, out var v) || v;

        /// <summary>Is the yard hidden here (I'm down in the casino)? Labs.</summary>
        public bool YardHidden => _yardOff;

        /// <summary>casino_area.gd:612-674 _process.</summary>
        public void ClientFrame(double dt)
        {
            if (G.Roster.Dedicated)
                return;
            Marquee(dt);
            if (MyBan > 0.0)
                MyBan = Math.Max(0.0, MyBan - dt);   // (casino_area.gd:780-784, its _physics_process)
            bool host = G.Net.IsServer;
            bool want = ViewerIn();
            var c = Casino;
            if (Keep)
            {
                // (the older labs: every peer built it with the yard and keeps it)
            }
            else if (host)
            {
                // one Casino serves the server and the host's view: hidden while the host is in the yard
                if (c != null)
                    _hostCasino.Set(c.Root, !want);
            }
            else
            {
                if (want && c == null && _loadIn < 0 && _building == null)
                {
                    StartFade();
                    _loadIn = 2;   // (two frames: the black is on screen before the build starts)
                    _readyT = 0.0;
                    ReadyOk = false;
                }
                else if (!want && c != null)
                    LeaveLocal(c);
                else if (!want && _building != null)
                    DropBuilding();
                if (_loadIn >= 0)
                {
                    _loadIn -= 1;
                    if (_loadIn < 0 && ViewerIn())
                    {
                        if (LabDirect)
                        {
                            var t0 = System.Diagnostics.Stopwatch.StartNew();
                            Make();   // (labs: the whole build in this frame, to compare with the budgeted one)
                            LoadMs = t0.Elapsed.TotalMilliseconds;
                            Loads++;
                        }
                        else
                            MakeAsync();   // (CAS-18: a part at a time, BuildBudgetMs a frame; Casino.Throttle.cs)
                        _readyT = 0.0;
                        ReadyOk = false;
                    }
                }
                if (_building != null)
                {
                    BuildSome();
                    _holdT = Math.Max(_holdT, 0.5);   // (the fade stays black until it's built)
                }
                // "my casino is built": again every READY_RESEND s until the server says it took it (one dropped or
                // early s_ready left you in a casino that never got a table: v0.25.2 review)
                if (want && Casino != null && !ReadyOk && Zones.ContainsKey(G.Net.MyId))
                {
                    _readyT -= dt;
                    if (_readyT <= 0.0)
                    {
                        _readyT = ReadyResend;
                        ReadySends++;
                        G.Net.ToServer(new CasinoReadyMsg { Up = false }, Delivery.Reliable);
                    }
                }
            }
            var cb = Casino;
            if (cb != null && (!host || want || Keep))
            {
                cb.Btn.ClientStep(dt);
                cb.ClientTick(dt);
                if (!cb.Btn.LabDrive)
                {
                    // (buttons.gd _process: my aim and my clicks; the host's sampler too)
                    var cam = _m.LocalCam();
                    var ctl = Gs?.Sampler?.Controls;
                    G.PlayersByPeer.TryGetValue(G.Net.MyId, out var me);
                    bool focus = Application.isFocused || (Gs?.Sampler?.IgnoreFocus ?? false);   // (labs with devices of their own)
                    cb.Btn.LocalTick(me != null && me.Valid ? me : null, cam?.O, cam?.Dir, focus && ctl != null && ctl.Grab.IsPressed(),
                        focus && ctl != null && ctl.Use.IsPressed(), me != null && (me.NetFlags & 1) != 0);
                    if (want && Viewer() == G.Net.MyId)
                        cb.CamTick(focus && ctl != null && ctl.Jump.WasPressedThisFrame());   // (casino.gd _cam_tick: the machine camera)
                }
            }
            Casino?.HudTick(want && Viewer() == G.Net.MyId, dt);   // (casino.gd _process: the wallet card's chips, the indoor look; off on the way up)
            if (_dying != null)
            {
                _dyingT -= dt;
                if (_dyingT <= 0.0)
                {
                    FreeCopy(_dying);
                    _dying = null;
                }
            }
            _visT -= dt;
            if (_visT <= 0.0)
            {
                _visT = 0.2;
                ShowZone(want);
            }
            if (_exitDoor != null)
                _exitHidden.Set(_exitDoor, !want && !Keep);   // (from the yard its button was a dark speck in the sky, 150 m north)
            if (want != _yardOff && (!want || Casino != null))
                HideYard(want);
            FadeTick(dt, want);
        }

        /// <summary>casino_area.gd:678-690 _leave_local: back up the stairs. The casino goes from the screen and from
        /// processing now, from memory a moment later (messages on the way still find it).</summary>
        void LeaveLocal(Casino c)
        {
            Casino = null;
            ReadyOk = false;
            c.ClientLeave();
            c.Root.gameObject.SetActive(false);
            if (_dying != null)
                FreeCopy(_dying);
            _dying = c;
            _dyingT = UnloadGrace;
            Unloads++;
            StartFade();
        }

        /// <summary>A client's copy of the casino goes (never the server's: that is FreeCasino, with the refunds).</summary>
        static void FreeCopy(Casino c)
        {
            foreach (var t in c.Tables.Values())
                t.Teardown();
            if (c.Root != null)
                UnityEngine.Object.Destroy(c.Root.gameObject);
        }

        /// <summary>casino_area.gd:698-716 _hide_yard: down in the casino the yard isn't drawn (160 m away behind the
        /// casino's walls, but in the camera's view toward the north). Not the casino, not the bodies (ShowZone's), not
        /// the push bar on the landing ("ExitDoor").</summary>
        void HideYard(bool off)
        {
            _yardOff = off;
            if (!off)
            {
                _yard.Restore();
                return;
            }
            var keep = new HashSet<Transform>();
            if (Casino != null)
                keep.Add(Casino.Root);
            if (_dying != null && _dying.Root != null)
                keep.Add(_dying.Root);
            _yard.HideUnder(_m.transform, tr => keep.Contains(tr) || tr.name == "ExitDoor" || tr.GetComponent<EntityBase>() != null);
        }

        /// <summary>casino_area.gd:720-730 _show_zone: bodies in the other place are hidden (they stop getting updates
        /// there: they'd stand still where they left).</summary>
        void ShowZone(bool mineIn)
        {
            foreach (var kv in G.PlayersByPeer)
                if (kv.Value is EntityBase p && p.Valid)
                    SetShown(p, Zones.ContainsKey(kv.Key) == mineIn);
            foreach (var kv in G.Entities)
                if (kv.Value is EntityBase e && e.Valid && e.Kind != "player" && ZoneOfEntity(e) == "casino")
                    SetShown(e, mineIn);
            foreach (var eid in new List<int>(_bodies.Keys))
                if (!G.Entities.ContainsKey(eid))
                {
                    _bodies.Remove(eid);
                    _shown.Remove(eid);
                }
        }

        void SetShown(EntityBase e, bool vis)
        {
            if (_shown.TryGetValue(e.Eid, out var was) && was == vis)
                return;
            _shown[e.Eid] = vis;
            if (!_bodies.TryGetValue(e.Eid, out var hs))
                _bodies[e.Eid] = hs = new HideSet();
            hs.Set(e.transform, !vis);
        }

        /// <summary>casino_area.gd:577-593 _c_fade: black now; it holds until I'm where I'm going and it's built.</summary>
        public void StartFade()
        {
            FadeAlpha = 1.0;
            _holdT = FadeMax;
        }

        /// <summary>casino_area.gd:733-745 _fade_tick.</summary>
        void FadeTick(double dt, bool want)
        {
            if (_holdT > 0.0)
            {
                _holdT -= dt;
                bool there = G.PlayersByPeer.TryGetValue(Viewer(), out var me) && me != null && me.Valid && CasinoRoom.InCasino(me.Position) == want;
                bool built = (Casino != null) == want || G.Net.IsServer;
                if (there && built && _loadIn < 0)
                    _holdT = 0.0;
                else
                {
                    FadeAlpha = 1.0;
                    return;
                }
            }
            if (FadeAlpha > 0.0)
                FadeAlpha = Math.Max(0.0, FadeAlpha - dt * (SmuckoDome.Game.Feel.Flashing.Reduced ? 1.4 : 2.5));
        }

        /// <summary>casino_area.gd:748-755 _marquee: the bulbs round the sign chase, 8 steps a second (Reduce flashing: all steadily lit).</summary>
        void Marquee(double dt)
        {
            _chaseT += dt;
            int k = (int)(_chaseT * 8.0);
            for (int i = 0; i < Chasers.Count; i++)
                if (Chasers[i] != null)
                    Chasers[i].SetActive(SmuckoDome.Game.Feel.Flashing.Reduced || (i + k) % 3 != 0);
        }

        /// <summary>casino_area.gd:759-766 led_text: the doors' LED for me: OPEN, or 86'D and how long (the server's
        /// flash covers a refused click).</summary>
        public LedText? LedTextFor(string lid)
        {
            if (lid != "door")
                return null;
            if (MyBan > 0.0)
                return new LedText { Text = "86'D  " + (int)Math.Ceiling(MyBan), Color = new Rgba(1f, 0.35f, 0.3f) };
            return new LedText { Text = "OPEN", Color = ExitCol };
        }

        /// <summary>casino_area.gd:776-777 button_lit: the handle is dark while I'm 86'd.</summary>
        public bool ButtonLit(string bid) => bid != "enter" || MyBan <= 0.0;

        /// <summary>casino_area.gd:787-793 send_ban (server): tell a player their 86'd time (Uncle Rick's throw_out calls
        /// this; casino.gd:1016).</summary>
        public void SendBan(int pid)
        {
            double s = Store.Banned.Get(pid, 0.0);
            if (pid == G.Net.MyId && !G.Roster.Dedicated)
                MyBan = s;
            else
                G.Net.ToPeer(pid, new CasinoBanMsg { Secs = (float)s }, Delivery.Reliable);
        }

        /// <summary>Renderers and lights a hide turned off, so a show turns back on only those (never one that was off
        /// for its own reasons).</summary>
        /// <summary>The landing's door, drawn only for who is down there.</summary>
        Transform? _exitDoor;
        readonly HideSet _exitHidden = new HideSet();

        sealed class HideSet
        {
            readonly List<Behaviour> _lights = new List<Behaviour>();
            readonly List<Renderer> _rends = new List<Renderer>();
            bool _on;

            public void Set(Transform root, bool hide)
            {
                if (hide == _on)
                    return;
                if (hide)
                    HideUnder(root, null, true);
                else
                    Restore();
            }

            /// <summary>Hide everything under root except the subtrees skip says to keep (root itself is never skipped
            /// when self is true).</summary>
            public void HideUnder(Transform root, Func<Transform, bool>? skip, bool self = false)
            {
                _on = true;
                if (self)
                {
                    Take(root, skip);
                    return;
                }
                foreach (Transform ch in root)
                    if (skip == null || !skip(ch))
                        Take(ch, skip);
            }

            void Take(Transform t, Func<Transform, bool>? skip)
            {
                foreach (var r in t.GetComponents<Renderer>())
                    if (r.enabled)
                    {
                        r.enabled = false;
                        _rends.Add(r);
                    }
                foreach (var l in t.GetComponents<Light>())
                    if (l.enabled)
                    {
                        l.enabled = false;
                        _lights.Add(l);
                    }
                foreach (Transform ch in t)
                    if (skip == null || !skip(ch))
                        Take(ch, skip);
            }

            public void Restore()
            {
                _on = false;
                foreach (var r in _rends)
                    if (r != null)
                        r.enabled = true;
                foreach (var l in _lights)
                    if (l != null)
                        l.enabled = true;
                _rends.Clear();
                _lights.Clear();
            }
        }
    }
}
