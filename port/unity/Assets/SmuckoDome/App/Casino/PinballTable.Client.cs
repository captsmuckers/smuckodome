using System;
using System.Collections;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Audio;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Input;
using SmuckoDome.Game.Space;
using UnityEngine;
using PS = SmuckoDome.Core.Casino.PinballSim;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// pinball.gd:957-1497 (P4-CAS-42, the client side; every peer with the casino): my input bits, my predicted game (a
    /// remote player: started from the server's state, stepped at once with my bits, rewound and replayed when a server sync
    /// differs, kept just ahead of the server's clock), the spectators' view (the view packets, ball positions interpolated),
    /// what the cabinet shows now (<see cref="Src"/>, <see cref="LampLit"/>, <see cref="Dmd"/>, <see cref="BallAt"/>, the
    /// flippers, the plunger, the drop targets, the flasher, the chaser bulbs, the GRILLMASTERS card), the sounds, and the
    /// machine camera (in a game: fixed over the lockdown bar, my body hidden; between games: a vantage over the bar).
    /// The real look (cabinet, playfield art, wireform ramp, inserts, backglass, DMD) is the PC's view card; a placeholder
    /// cabinet with moving balls and flippers is drawn here.
    /// </summary>
    public sealed partial class PinballTable
    {
        public const int LeadMax = 24;
        /// <summary>pinball.gd:1145 LAB_DRAIN_TICK: after this tick the net lab's client bot only plunges (the game ends).</summary>
        public const long LabDrainTick = 5400;
        const double Frame = 1.0 / 60.0;

        // ---- client: the machine's state for everyone (own, nm, on, price, gid, hs, last)
        public GdDict<string, object?> Cs = new GdDict<string, object?>();
        /// <summary>My predicted game (a remote player).</summary>
        public PS? Psim;
        long _pgid;
        readonly Dictionary<long, List<object?>> _phist = new Dictionary<long, List<object?>>();
        readonly Dictionary<long, int> _pins = new Dictionary<long, int>();
        readonly PS _scratch = new PS();
        /// <summary>(labs) rewinds after a server sync, and the ticks replayed.</summary>
        public int Corrections, Resims;
        readonly List<(long Due, List<object?> Args)> _outq = new List<(long, List<object?>)>();
        readonly List<(long Due, long G, List<object?> State, long F)> _inq = new List<(long, long, List<object?>, long)>();
        PS? _view;
        long _vgid;
        long _vlamps;
        readonly Dictionary<int, (double X, double Y, double T)> _vprev = new Dictionary<int, (double, double, double)>();
        double _vt;
        string _vtext = "";
        /// <summary>(labs) the last view: tick, score, phase, balls; and how many arrived.</summary>
        public GdDict<string, object?> ViewSeen = new GdDict<string, object?>();
        public int ViewsN;
        long _frames;
        double _acc, _clk;
        long _srvF, _srvAt;
        double _reenterT = -100.0;
        (long Gid, long Score, long Pay, long Price, double T)? _lastOver;
        double _attractT;
        /// <summary>(labs) the client's game is played by a bot (casino_pinball_client: bot 0.85 seed 5, 6 ticks of extra lag
        /// each way, set at _c_start when <see cref="LabNetClient"/>); <see cref="LabWatch"/>: report the final view.</summary>
        public Bot? LabClientBot;
        public bool LabNetClient, LabWatch;
        public int LabLag;
        /// <summary>(labs) frames my game waited for the server's clock; ticks with a bit pressed.</summary>
        public int HeldFrames, LabBitsN;
        bool _labSent;
        /// <summary>(labs) my input bits instead of the controls.</summary>
        public Func<int>? LabBits;

        // ---- what the cabinet shows now (the PC's view card draws from these)
        /// <summary>The game shown (null: the attract mode).</summary>
        public PS? Src;
        public readonly bool[] LampLit = new bool[PS.Lamps.Length];
        /// <summary>The dot-matrix display's two lines ("\n").</summary>
        public string Dmd = "";
        /// <summary>Per ball: shown, and where (world, Godot; on the ramp's wireform when stt 3).</summary>
        public readonly bool[] BallOn = new bool[PS.MaxBalls];
        public readonly Vec3[] BallAt = new Vec3[PS.MaxBalls];
        /// <summary>The flipper angles (sim space; the right one mirrored as PI - a in field space).</summary>
        public readonly double[] FlipA = { PS.FlRest, PS.FlRest };
        public double PullShown;
        public int DropsDown;
        /// <summary>The flasher's energy (6 on a jackpot, multiball, skill shot ...; 1.5 on a bumper; decays).</summary>
        public double FlashLight;
        /// <summary>The 26 chaser bulbs round the backglass: lit or not.</summary>
        public readonly bool[] Bulbs = new bool[26];
        /// <summary>The GRILLMASTERS card on the backbox's side.</summary>
        public string HsText = "";

        int MeId => Casino.Game.Net.MyId;
        bool IsServer => Casino.Game.Net.IsServer;

        // ------------------------------------------------------------------ input

        /// <summary>pinball.gd:960-963 read_bits: my flipper / plunger / nudge bits right now (only with focus, no menu or chat).</summary>
        public int ReadBits()
        {
            if (LabBits != null)
                return LabBits();
            if (Casino.Game.Roster.Dedicated || !Application.isFocused || (Casino.Session.UiBlocking?.Invoke() ?? false))
                return 0;
            var c = Casino.Session.Sampler?.Controls;
            return c != null ? BitsFrom(c) : 0;
        }

        /// <summary>pinball.gd:972-986 bits_from_input: the keys and pad buttons -&gt; bits, through the actions (any device):
        /// left flipper  LMB, A / Left, Left Shift / pad LB (sprint), Q / pad LT (rotate, brake), Z;
        /// right flipper RMB / pad RB (slap), D / Right, pad RT (grab, when it isn't the mouse), Right Shift, /;
        /// plunger S / Down / L-stick down, C / Ctrl / pad B (crouch); nudge W / Up / L-stick up.</summary>
        public static int BitsFrom(GameControls c)
        {
            var mv = c.Move.ReadValue<Vector2>();   // (Input System: +y = up)
            bool lmb = c.Extra("pb_lmb", "<Mouse>/leftButton", null).IsPressed();
            bool rt = c.Extra("pb_rt", null, "<Gamepad>/rightTrigger").IsPressed();
            bool z = c.Extra("pb_z", "<Keyboard>/z", null).IsPressed();
            bool slash = c.Extra("pb_slash", "<Keyboard>/slash", null).IsPressed();
            bool lshift = c.Extra("pb_lshift", "<Keyboard>/leftShift", null).IsPressed();
            bool rshift = c.Extra("pb_rshift", "<Keyboard>/rightShift", null).IsPressed();
            bool sprint = c.Sprint.IsPressed() && !(rshift && !lshift);
            int b = 0;
            if (lmb || mv.x < -0.5f || sprint || c.Rotate.IsPressed() || c.Brake.IsPressed() || z)
                b |= 1;
            if (c.Slap.IsPressed() || mv.x > 0.5f || rt || (c.Grab.IsPressed() && !lmb) || rshift || slash)
                b |= 2;
            if (mv.y < -0.5f || c.Crouch.IsPressed())
                b |= 4;
            if (mv.y > 0.5f)
                b |= 8;
            return b;
        }

        /// <summary>pinball.gd:999-1000 my_game: am I the one playing this machine right now?</summary>
        public bool MyGame() => MeId != 0 && I(Cs.Get("own", 0L)) == MeId && Cs.Get("on", false) is bool on && on;

        /// <summary>pinball.gd:1004-1006 seated_here: seated at this machine (my game or between games).</summary>
        public bool SeatedHere() => Casino.Me.SeatTid == Id || (IsServer && Casino.Seats.TryGetValue(MeId, out var s) && s.Tid == Id);

        void SendReq(string op, Delivery d, params object?[] args) =>
            Casino.Game.Net.ToServer(new PinballReq { Op = op, Args = new List<object?>(args) }, d);

        // ------------------------------------------------------------------ the server's word

        public override void OnMsg(string op, List<object?> a)
        {
            switch (op)
            {
                case "_c_start":
                    if (a.Count >= 3 && a[1] is IList st)
                        CStart(I(a[0]), ToList(st), I(a[2]));
                    break;
                case "_c_sync":
                    if (a.Count >= 3 && a[1] is IList ss)
                    {
                        if (LabLag > 0)
                            _inq.Add((_frames + LabLag, I(a[0]), ToList(ss), I(a[2])));
                        else
                            ApplySync(I(a[0]), ToList(ss), I(a[2]));
                    }
                    break;
                case "_c_st":
                    if (a.Count >= 1 && a[0] is GdDict<string, object?> d)
                        CSt(d);
                    break;
                case "_c_over":
                    if (a.Count >= 4)
                        COver(I(a[0]), I(a[1]), I(a[2]), I(a[3]));
                    break;
                case "_c_view":
                    if (a.Count >= 2 && a[1] is IList pk)
                        CView(I(a[0]), ToList(pk));
                    break;
            }
        }

        static List<object?> ToList(IList l)
        {
            var o = new List<object?>(l.Count);
            foreach (var x in l)
                o.Add(x);
            return o;
        }

        /// <summary>pinball.gd:1012-1027 _c_start: my game starts from the server's state (the host plays the server's sim).</summary>
        void CStart(long g, List<object?> state, long f)
        {
            if (IsServer)
                return;
            Clock(f);
            Psim = new PS();
            Psim.FromArray(state);
            Psim.Prizes = Levels();
            _pgid = g;
            if (LabNetClient)
            {
                LabClientBot = new Bot(0.85, 5);   // (the net lab: a bot plays, with 100 ms of extra lag each way)
                LabLag = 6;
            }
            _phist.Clear();
            _pins.Clear();
            _phist[Psim.Tick] = Psim.ToArray();
            Corrections = 0;
            Resims = 0;
        }

        /// <summary>pinball.gd:1044-1050: the server's clock (its ticks since the game started) as it was when it sent this.</summary>
        void Clock(long f)
        {
            _srvF = f;
            _srvAt = _frames;
        }

        public long ServerClock() => _srvF + _frames - _srvAt;

        /// <summary>pinball.gd:1053-1073 _apply_sync: where the server saw something else at tick t, rewind there and replay
        /// my inputs since.</summary>
        void ApplySync(long g, List<object?> state, long f)
        {
            if (Psim == null || g != _pgid || state.Count == 0)
                return;
            if (f >= _srvF)
                Clock(f);
            long t = I(state[0]);
            _scratch.FromArray(state);
            if (_phist.TryGetValue(t, out var h) && Same(h, _scratch.ToArray()))
                return;
            Corrections++;
            long now = Psim.Tick;
            Psim.FromArray(state);
            Psim.Quiet = true;
            _phist[t] = Psim.ToArray();
            while (Psim.Tick < now)
            {
                int b = _pins.TryGetValue(Psim.Tick + 1, out var v) ? v : 0;
                Psim.Step(b);
                Resims++;
                _phist[Psim.Tick] = Psim.ToArray();
            }
            Psim.Quiet = false;
            Psim.Ev.Clear();
        }

        /// <summary>pinball_sim.gd:220-226 same: two states equal (values, arrays element by element).</summary>
        public static bool Same(List<object?> a, List<object?> b)
        {
            if (a.Count != b.Count)
                return false;
            for (int i = 0; i < a.Count; i++)
            {
                if (a[i] is IList la && b[i] is IList lb)
                {
                    if (la.Count != lb.Count)
                        return false;
                    for (int k = 0; k < la.Count; k++)
                        if (!Equals(la[k], lb[k]))
                            return false;
                }
                else if (!Equals(a[i], b[i]))
                    return false;
            }
            return true;
        }

        /// <summary>pinball.gd:1187-1196 _c_st.</summary>
        void CSt(GdDict<string, object?> s)
        {
            Cs = new GdDict<string, object?>(s);
            var t = "GRILLMASTERS";
            if (Cs.Get("hs", null) is IList rows)
                foreach (var r in rows)
                    if (r is IList row && row.Count >= 2)
                        t += "\n" + row[0] + "  " + PS.Fmt(I(row[1]));
            HsText = t;
        }

        /// <summary>pinball.gd:1200-1210 _c_over.</summary>
        void COver(long g, long score, long pay, long pr)
        {
            if (Casino.Game.Roster.Dedicated)
                return;
            if (Psim != null && g == _pgid)
            {
                Psim.Score = score;
                Psim.Phase = PS.P_OVER;
            }
            _lastOver = (g, score, pay, pr, _clk);
            var at = W(new Vec3(0, 1.6f, -1.3f));
            AudioSystem.At("pb_gameover", at, 0.9, 1.0);
            if (pay > pr)
                AudioSystem.At("pb_knock", at, 1.0, 1.0);
        }

        /// <summary>pinball.gd:1218-1269 _c_view: a spectator's view packet into a display sim (see SendView's layout).</summary>
        void CView(long g, List<object?> p)
        {
            if (Casino.Game.Roster.Dedicated || p.Count < 12)
                return;
            if (_view == null || g != _vgid)
            {
                _view = new PS();
                _vgid = g;
                _vprev.Clear();
            }
            var v = _view;
            long tk = I(p[0]);
            if (tk < v.Tick)
                return;   // (an old packet)
            _vprev.Clear();
            for (int i = 0; i < PS.MaxBalls; i++)
                if (v.Bst[i] != 0)
                    _vprev[i] = (v.Bx[i], v.By[i], v.Bt[i]);
            v.Tick = tk;
            v.Phase = (int)I(p[1]);
            v.BallN = (int)I(p[2]);
            v.Score = I(p[3]);
            v.DropsBits = (int)I(p[4]);
            v.Pull = I(p[5]) / 255.0;
            v.Fa[0] = I(p[6]) / 10000.0;
            v.Fa[1] = I(p[7]) / 10000.0;
            for (int i = 0; i < PS.MaxBalls; i++)
                v.Bst[i] = 0;
            int nb = 0;
            if (p[8] is IList bl)
                for (int k = 0; k + 2 < bl.Count && nb < PS.MaxBalls; k += 3, nb++)
                {
                    v.Bst[nb] = (int)I(bl[k]);
                    v.Bx[nb] = (I(bl[k + 1]) + 10000) / 20000.0;
                    double y = (I(bl[k + 2]) + 10000) / 20000.0;
                    if (v.Bst[nb] == 3)
                        v.Bt[nb] = y;
                    else
                        v.By[nb] = y;
                }
            _vlamps = I(p[9]);
            _vtext = p[11] as string ?? "";
            _vt = 0.0;
            var evs = new List<(int, int)>();
            if (p[10] is IList el)
                for (int k = 0; k + 1 < el.Count; k += 2)
                    evs.Add(((int)I(el[k]), (int)I(el[k + 1])));
            PlayEvents(evs);
            ViewSeen = new GdDict<string, object?> { ["tick"] = tk, ["score"] = v.Score, ["phase"] = (long)v.Phase, ["balls"] = (long)nb };
            ViewsN++;
            if (LabWatch && v.Phase == PS.P_OVER && !_labSent)
            {
                _labSent = true;
                SendReq("s_lab", Delivery.Reliable, "Watcher", new GdDict<string, object?> { ["seen"] = v.Score, ["views"] = (long)ViewsN });
            }
        }

        // ------------------------------------------------------------------ every frame (client)

        /// <summary>pinball.gd _physics_process (at 60 Hz, from the frame's dt) and _process.</summary>
        public override void ClientTick(double dt)
        {
            if (Casino.Game.Roster.Dedicated)
                return;
            _clk += dt;
            _acc += dt;
            int k = 0;
            while (_acc >= Frame && k < 8)
            {
                _acc -= Frame;
                PhysicsFrame();
                k++;
            }
            if (k == 8)
                _acc = 0.0;   // (a long hitch: don't spiral)
            ProcessFrame(dt);
        }

        /// <summary>pinball.gd:1076-1111 _physics_process: delayed syncs (labs), then my predicted game, kept just ahead of the
        /// server's clock (hold a frame when far ahead, step twice when behind).</summary>
        void PhysicsFrame()
        {
            _frames++;
            while (_inq.Count > 0 && _inq[0].Due <= _frames)
            {
                var q = _inq[0];
                _inq.RemoveAt(0);
                ApplySync(q.G, q.State, q.F);
            }
            if (Psim == null || IsServer)
                return;
            if (Psim.Phase == PS.P_OVER)
            {
                if (LabClientBot != null && !_labSent)
                {
                    _labSent = true;
                    SendReq("s_lab", Delivery.Reliable, "Flipper", new GdDict<string, object?>
                    {
                        ["pred"] = Psim.Score, ["corrections"] = (long)Corrections, ["resims"] = (long)Resims, ["tick"] = Psim.Tick,
                        ["bits"] = (long)LabBitsN, ["held"] = (long)HeldFrames,
                    });
                }
                return;
            }
            bool mine = MyGame() && I(Cs.Get("gid", 0L)) == _pgid;
            if (!mine && LabClientBot == null)
                return;
            long lead = Psim.Tick - ServerClock();
            int n = 1;
            if (lead > LeadMax)
            {
                n = 0;
                HeldFrames++;
            }
            else if (lead < -8)
                n = 2;
            for (int i = 0; i < n; i++)
                PStep();
            while (_outq.Count > 0 && _outq[0].Due <= _frames)
            {
                var q = _outq[0];
                _outq.RemoveAt(0);
                SendReq("s_in", Delivery.UnreliableOrdered, q.Args.ToArray());
            }
        }

        /// <summary>pinball.gd:1118-1137 _pstep: one predicted tick with my bits; the last 8 ticks' bits to the server.</summary>
        void PStep()
        {
            var ps = Psim!;
            int b = LabClientBot == null ? ReadBits() : LabClientBot.Bits(ps);
            if (LabClientBot != null && ps.Tick > LabDrainTick)
                b &= 4;   // (net lab: after 90 s the bot stops flipping, so the game ends inside the lab's window)
            if (b != 0)
                LabBitsN++;
            ps.Step(b);
            _pins[ps.Tick] = b;
            _phist[ps.Tick] = ps.ToArray();
            _phist.Remove(ps.Tick - Hist);
            _pins.Remove(ps.Tick - Hist);
            PlayEvents(ps.Ev);
            ps.Ev.Clear();
            var hist = new List<object?>(8);
            for (int k = 7; k >= 0; k--)
                hist.Add((long)(_pins.TryGetValue(ps.Tick - k, out var v) ? v : 0));
            var args = new List<object?> { _pgid, ps.Tick, hist };
            if (LabLag > 0)
                _outq.Add((_frames + LabLag, args));
            else
                SendReq("s_in", Delivery.UnreliableOrdered, args.ToArray());
        }

        /// <summary>pinball.gd:1175-1181 _leave: {jump} at the machine: let go of it (and its camera); the server stands me up.</summary>
        public void Leave()
        {
            _reenterT = _clk + 1.5;   // (no taking it back while the server stands me up)
            Casino.LeaveMachine();
            if (IsServer)
                Quit(MeId);
            else
                SendReq("s_quit", Delivery.Reliable);
        }

        /// <summary>pinball.gd:1083-1085 + 1275-1312 _process: take the machine back when seated here but not in it (sitting
        /// down is a jump in position, which lets go of a machine); {jump} leaves; then what the cabinet shows.</summary>
        void ProcessFrame(double dt)
        {
            bool seated = SeatedHere();
            if (seated)
            {
                var c = Casino.Session.Sampler?.Controls;
                bool blocking = Casino.Session.UiBlocking?.Invoke() ?? false;
                if (c != null && !blocking && Application.isFocused && c.Jump.WasPressedThisFrame())
                    Leave();
                else if (Btn.At == null && _clk - _reenterT > 0.6)
                {
                    _reenterT = _clk;
                    Btn.AskEnter("@" + Id + "|");
                }
            }
            _attractT += dt;
            _vt += dt;
            PS? src = null;
            if (IsServer && Playing)
            {
                src = Sim;
                if (Player == MeId && LabBot == null)
                {
                    PlayEvents(Sim.Ev);
                    Sim.Ev.Clear();
                }
            }
            else if (MyGame() && Psim != null)
                src = Psim;
            else if (_view != null && Cs.Get("on", false) is bool on && on && I(Cs.Get("gid", 0L)) == _vgid)
                src = _view;
            Src = src;
            if (src == null)
                DrawIdle();
            else
                Draw(src);
            ShowLooks();
        }

        /// <summary>pinball.gd:1315-1342 _draw_idle: the attract mode (a lamp wave, the chasers, the display's pages).</summary>
        void DrawIdle()
        {
            for (int i = 0; i < PS.MaxBalls; i++)
                BallOn[i] = false;
            FlipA[0] = PS.FlRest;
            FlipA[1] = PS.FlRest;
            PullShown = 0.0;
            DropsDown = 0;
            long tick = (long)(_attractT * 60.0);
            for (int i = 0; i < LampLit.Length; i++)
            {
                long wave = (long)(PS.Lamps[i].Y * 20.0);
                LampLit[i] = (tick / 3 + 60 - wave) % 12 < 4;
            }
            BulbsTick(tick, true);
            var pages = new List<string> { "COSMIC COOKOUT\nPLAY 10 - 25 - 50", GdFormat.F("PAYS UP TO X%d\n%s", Pay[Pay.Length - 1].Mult, PS.Fmt(Pay[Pay.Length - 1].Score)) };
            if (Cs.Get("hs", null) is IList hs && hs.Count > 0 && hs[0] is IList top && top.Count >= 2)
                pages.Add("GRILLMASTER\n" + top[0] + " " + PS.Fmt(I(top[1])));
            long last = I(Cs.Get("last", 0L));
            if (last > 0)
                pages.Add("LAST GAME\n" + PS.Fmt(last));
            Dmd = pages[(int)(_attractT / 3.0) % pages.Count];
            if (_lastOver is var lo && lo != null && _clk - lo.Value.T < 7.0)
                Dmd = "GAME OVER " + PS.Fmt(lo.Value.Score) + "\n" + (lo.Value.Pay > 0 ? "WIN " + PS.Fmt(lo.Value.Pay) + " CHIPS" : "NO PRIZE");
            FlashLight = Math.Max(0.0, FlashLight - 0.05);
        }

        /// <summary>pinball.gd:1345-1385 _draw: the game shown (the spectators' balls interpolated between view packets).</summary>
        void Draw(PS src)
        {
            bool view = src == _view;
            double k = view ? Math.Clamp(_vt / (ViewEvery / 60.0), 0.0, 1.0) : 1.0;
            for (int i = 0; i < PS.MaxBalls; i++)
            {
                int stt = src.Bst[i];
                BallOn[i] = stt != 0;
                if (stt == 0)
                    continue;
                double x = src.Bx[i], y = src.By[i], pr = src.Bt[i];
                if (view && _vprev.TryGetValue(i, out var pv))
                {
                    x = pv.X + (x - pv.X) * k;
                    y = pv.Y + (y - pv.Y) * k;
                    if (stt == 3)
                        pr = pv.T + (pr - pv.T) * k;
                }
                if (stt == 3)
                    BallAt[i] = W(FieldToCab(RampAt(Math.Clamp(pr, 0.0, 1.0)) + new Vec3(0, (float)(PS.R + 0.004), 0)));
                else
                    BallAt[i] = OnField(x, y, stt == 2 ? PS.R - 0.006 : PS.R);
            }
            FlipA[0] = src.Fa[0];
            FlipA[1] = src.Fa[1];
            PullShown = src.Pull;
            DropsDown = src.DropsBits;
            for (int i = 0; i < LampLit.Length; i++)
                LampLit[i] = view ? (_vlamps & (1L << i)) != 0 : src.LampOn(i);
            BulbsTick(src.Tick, src.Phase == PS.P_OVER);
            Dmd = view ? _vtext : src.DisplayText();
            FlashLight = Math.Max(0.0, FlashLight - 0.08);
        }

        /// <summary>pinball.gd:1400-1404 _bulbs_tick: the chasers round the backglass.</summary>
        void BulbsTick(long tick, bool attract)
        {
            for (int k = 0; k < Bulbs.Length; k++)
                Bulbs[k] = attract ? (k + tick / 5) % 4 == 0 : (k + tick / 3) % 2 == 0;
        }

        /// <summary>pinball.gd:413-417: the SKY RAMP's wireform (field space u, v, h), from its mouth over the top and down to
        /// the left inlane. Curve3D without handles is a polyline: sampled here by length.</summary>
        static readonly double[][] RampPts =
        {
            new[] { 0.395, 0.62, 0.0 }, new[] { 0.395, 0.72, 0.035 }, new[] { 0.39, 0.86, 0.085 }, new[] { 0.3, 0.96, 0.12 }, new[] { 0.18, 0.97, 0.12 },
            new[] { 0.09, 0.9, 0.105 }, new[] { 0.045, 0.78, 0.085 }, new[] { 0.05, 0.6, 0.06 }, new[] { 0.0625, 0.45, 0.03 }, new[] { 0.0625, 0.34, 0.004 },
        };

        /// <summary>A point on the ramp at fraction f of its length (field space).</summary>
        public static Vec3 RampAt(double f)
        {
            var pts = new Vec3[RampPts.Length];
            for (int i = 0; i < pts.Length; i++)
                pts[i] = Fp(RampPts[i][0], RampPts[i][1], RampPts[i][2]);
            double total = 0.0;
            for (int i = 1; i < pts.Length; i++)
                total += Vec3.Distance(pts[i - 1], pts[i]);
            double want = f * total;
            for (int i = 1; i < pts.Length; i++)
            {
                double seg = Vec3.Distance(pts[i - 1], pts[i]);
                if (want <= seg || i == pts.Length - 1)
                    return Vec3.Lerp(pts[i - 1], pts[i], (float)(seg > 0 ? Math.Min(1.0, want / seg) : 0.0));
                want -= seg;
            }
            return pts[pts.Length - 1];
        }

        /// <summary>pinball.gd:1408-1448 _play_events: sounds (and the flasher) for sim events, at the cabinet.</summary>
        void PlayEvents(List<(int Kind, int Arg)> evs)
        {
            if (Casino.Game.Roster.Dedicated || Root == null || evs.Count == 0)
                return;
            var at = W(new Vec3(0, 1.0f, -0.6f));
            foreach (var (k, a) in evs)
            {
                switch (k)
                {
                    case PS.E_FLIP: AudioSystem.At("pb_flip", at, 0.8, 1.0); break;
                    case PS.E_FLIP_DOWN: AudioSystem.At("pb_flip_down", at, 0.4, 1.0); break;
                    case PS.E_BUMP: AudioSystem.At("pb_bump", at, 0.9, 0.95 + 0.05 * a); break;
                    case PS.E_SLING: AudioSystem.At("pb_sling", at, 0.8, 1.0); break;
                    case PS.E_DROP: AudioSystem.At("pb_drop", at, 0.8, 1.0); break;
                    case PS.E_DROP_BANK: AudioSystem.At("pb_bank", at, 0.9, 1.0); break;
                    case PS.E_LANE:
                    case PS.E_INLANE: AudioSystem.At("pb_lane", at, 0.6, 1.0 + 0.1 * a); break;
                    case PS.E_LANES: AudioSystem.At("pb_bonusx", at, 0.9, 1.0); break;
                    case PS.E_SKILL: AudioSystem.At("pb_skill", at, 1.0, 1.0); break;
                    case PS.E_ORBIT: AudioSystem.At("pb_orbit", at, 0.8, 1.0); break;
                    case PS.E_RAMP_IN: AudioSystem.At("pb_ramp", at, 0.8, 1.0); break;
                    case PS.E_RAMP_OUT: AudioSystem.At("pb_lane", at, 0.5, 0.8); break;
                    case PS.E_SAUCER:
                    case PS.E_LOCK: AudioSystem.At("pb_saucer", at, 0.9, 1.0); break;
                    case PS.E_EJECT: AudioSystem.At("pb_kick", at, 0.8, 1.0); break;
                    case PS.E_MULTIBALL: AudioSystem.At("pb_multiball", at, 1.1, 1.0); break;
                    case PS.E_JACKPOT: AudioSystem.At("pb_jackpot", at, 1.2, 1.0); break;
                    case PS.E_KICKBACK: AudioSystem.At("pb_kick", at, 1.0, 0.8); break;
                    case PS.E_DRAIN: AudioSystem.At("pb_drain", at, 0.9, 1.0); break;
                    case PS.E_SAVE: AudioSystem.At("pb_save", at, 0.9, 1.0); break;
                    case PS.E_EXTRA:
                    case PS.E_SHOOT_AGAIN: AudioSystem.At("pb_extra", at, 1.0, 1.0); break;
                    case PS.E_MISSION: AudioSystem.At("pb_mission", at, 0.9, 1.0); break;
                    case PS.E_MISSION_DONE:
                    case PS.E_RANK: AudioSystem.At("pb_rank", at, 1.1, 1.0); break;
                    case PS.E_TILT: AudioSystem.At("pb_tilt", at, 1.0, 1.0); break;
                    case PS.E_DANGER: AudioSystem.At("pb_danger", at, 1.0, 1.0); break;
                    case PS.E_NUDGE: AudioSystem.At("clunk", at, 0.5, 0.8); break;
                    case PS.E_LAUNCH: AudioSystem.At("pb_launch", at, 0.9, 1.0); break;
                    case PS.E_PRIZE: AudioSystem.At("pb_knock", at, 1.2, 1.0); break;
                    case PS.E_BONUS_TICK: AudioSystem.At("pb_tick", at, 0.6, 1.0); break;
                    case PS.E_START: AudioSystem.At("pb_start", at, 1.0, 1.0); break;
                    case PS.E_WALL: AudioSystem.At("pb_wall", at, Math.Clamp(a / 100.0, 0.15, 0.6), 1.0); break;
                }
                if (k == PS.E_JACKPOT || k == PS.E_MULTIBALL || k == PS.E_SKILL || k == PS.E_MISSION_DONE || k == PS.E_PRIZE || k == PS.E_EXTRA)
                    FlashLight = 6.0;
                else if (k == PS.E_BUMP || k == PS.E_SLING || k == PS.E_DROP_BANK || k == PS.E_KICKBACK)
                    FlashLight = Math.Max(FlashLight, 1.5);
            }
        }

        // ------------------------------------------------------------------ the camera and the buttons

        /// <summary>pinball.gd:1455-1462 focus_xf: in a game, a fixed camera over the lockdown bar looking down the playfield
        /// (at my head: my body hidden); between games (seated, or just entered), a vantage over the bar to aim at PLAY.</summary>
        public override CasinoFocus? FocusXf(IPlayer me)
        {
            if (!Btn.Engaged(Id, 1.5) && !SeatedHere())
                return null;
            if (MyGame() || (IsServer && Playing && Player == MeId))
            {
                int ph = Psim != null && !IsServer ? Psim.Phase : Sim.Phase;
                if (ph != PS.P_OVER)
                {
                    var at = W(new Vec3(0, 1.52f, 0.42f));
                    return new CasinoFocus { Pos = at, Fw = Vec3.Normalize(W(FieldO + new Vec3(0, 0.07f, -0.56f)) - at), HideMe = true, Key = "game" };
                }
            }
            var pos = W(new Vec3(0, 1.62f, 0.55f));
            return new CasinoFocus { Pos = pos, Fw = Vec3.Normalize(W(new Vec3(0, 1.0f, -0.35f)) - pos), Look = true, Key = Id };
        }

        /// <summary>pinball.gd:1471-1476 seat_prompt: no screen line (the owner's rule): the controls are on the apron card,
        /// <see cref="HintText"/>.</summary>
        public override string SeatPrompt(IPlayer me) => "-";

        public override string Prompt(IPlayer me) => "";

        /// <summary>pinball.gd:1474-1476's text, for the machine itself (the apron's instruction card / the DMD while seated):
        /// between games "{grab} PRESS  {jump} LEAVE"; in my game the flipper / plunger / nudge keys.</summary>
        public string HintText(bool pad)
        {
            if (!(MyGame() || (IsServer && Playing && Player == MeId)))
                return "{grab} PRESS   {jump} LEAVE";
            return pad ? "[LB] [RB] FLIPPERS   [L-STICK DOWN] PLUNGER   [L-STICK UP] NUDGE   {jump} LEAVE"
                : "[LMB] [RMB] FLIPPERS   [S] PLUNGER   [W] NUDGE   {jump} LEAVE";
        }

        /// <summary>pinball.gd:1487-1491 button_lit: someone else's machine is dark; PLAY only between games.</summary>
        public override bool ButtonLit(string bid)
        {
            long own = I(Cs.Get("own", 0L));
            if (own != 0 && own != MeId)
                return false;
            return !(Cs.Get("on", false) is bool on && on);
        }

        // ------------------------------------------------------------------ the placeholder look (where something draws)

        GameObject?[] _ballGo = new GameObject?[PS.MaxBalls];
        GameObject?[] _flipGo = new GameObject?[2];
        SmuckoDome.Game.World.WorldText? _dmdText;

        /// <summary>A placeholder cabinet (pinball.gd:259-296 body, legs, lockdown bar; :537-543 the backbox; :324 the
        /// playfield), the balls and the flippers. The PC's view card replaces it.</summary>
        void BuildLooks()
        {
            var wood = new Rgba(0.13f, 0.08f, 0.22f);
            var chrome = new Rgba(0.85f, 0.86f, 0.9f);
            float tilt = (float)TiltDeg;
            CasinoRoom.VBox(Root, new Vec3(0.74f, 0.34f, 1.42f), W(new Vec3(0, 0.74f, -0.72f)), wood, new Vec3(tilt, (float)Yaw, 0));
            foreach (float s in new[] { -1f, 1f })
                foreach (float z in new[] { -0.05f, -1.36f })
                    CasinoRoom.VBox(Root, new Vec3(0.06f, 0.6f, 0.06f), W(new Vec3(s * 0.33f, 0.3f, z)), chrome);
            CasinoRoom.VBox(Root, new Vec3(0.78f, 0.05f, 0.14f), W(new Vec3(0, 0.955f, -0.01f)), chrome);
            CasinoRoom.VBox(Root, new Vec3(0.62f, 0.02f, (float)PS.H + 0.08f), W(FieldToCab(Fp(PS.W * 0.5, PS.H * 0.5 - 0.02, -0.01))),
                new Rgba(0.04f, 0.05f, 0.2f), new Vec3(tilt, (float)Yaw, 0));
            for (int i = 0; i < PS.MaxBalls; i++)
            {
                _ballGo[i] = CasinoRoom.Ball(Root, (float)PS.R, W(new Vec3(0, 1, 0)), new Rgba(0.92f, 0.93f, 0.97f));
                _ballGo[i]?.SetActive(false);
            }
            for (int s = 0; s < 2; s++)
                _flipGo[s] = CasinoRoom.VBox(Root, new Vec3((float)PS.FlRp * 2f, 0.02f, (float)PS.FlLen), W(new Vec3(0, 1, 0)), new Rgba(0.97f, 0.97f, 0.97f));
            BuildBackglass();
        }

        /// <summary>pinball.gd:537-597 the backbox's face: the backglass, the title and the orange dot-matrix display.</summary>
        void BuildBackglass()
        {
            if (!Bld.Draws)
                return;
            var bb = new GameObject("Backbox").transform;
            bb.SetParent(Root, false);
            bb.localPosition = W(new Vec3(0, 1.06f, -1.32f)).ToUnity();
            bb.localRotation = GdSpace.EulerDegToUnity(new Vec3(-8f, (float)Yaw, 0));   // (leans back a little, toward the wall)
            CasinoRoom.VBox(bb, new Vec3(0.76f, 0.8f, 0.24f), new Vec3(0, 0.4f, -0.1f), new Rgba(0.13f, 0.08f, 0.22f));
            Bld.Box(bb, new Vec3(0.68f, 0.72f, 0.01f), new Vec3(0, 0.42f, 0.025f), new Rgba(0.06f, 0.03f, 0.18f), default, false);
            var t = Bld.LabelText(bb, "COSMIC\nCOOKOUT", new Vec3(-0.06f, 0.63f, 0.045f), 96, new Rgba(1.6f, 1.2f, 0.32f), false, 0.0011, 18,
                new Rgba(0.7f, 0.1f, 0.05f), 0.0, false);
            if (t != null)
            {
                t.transform.localRotation = Quaternion.Euler(0, 0, 0.06f * Mathf.Rad2Deg);
                t.LineSpacing = -18f / 96f * 100f;
            }
            Bld.Box(bb, new Vec3(0.6f, 0.14f, 0.01f), new Vec3(0, 0.1f, 0.03f), new Rgba(0.02f, 0.01f, 0.0f), default, false);
            _dmdText = Bld.LabelText(bb, Dmd, new Vec3(0, 0.1f, 0.037f), 64, new Rgba(1.5f, 0.75f, 0.12f), false, 0.0008, 0, null, 0.0, false);
            if (_dmdText != null)
                _dmdText.LineSpacing = -6f / 64f * 100f;
        }

        void ShowLooks()
        {
            if (_dmdText != null)
                _dmdText.Text = Dmd;
            for (int i = 0; i < PS.MaxBalls; i++)
            {
                var g = _ballGo[i];
                if (g == null)
                    continue;
                if (g.activeSelf != BallOn[i])
                    g.SetActive(BallOn[i]);
                if (BallOn[i])
                    g.transform.position = BallAt[i].ToUnity();
            }
            var up = W(FieldToCab(new Vec3(0, 1, 0))) - W(FieldToCab(Vec3.Zero));
            for (int s = 0; s < 2; s++)
            {
                var g = _flipGo[s];
                if (g == null)
                    continue;
                var pv = PS.Pivots[s];
                double a = FlipA[s];
                double du = Math.Cos(a) * PS.FlLen * (s == 0 ? 1 : -1), dv = Math.Sin(a) * PS.FlLen;
                var p0 = OnField(pv.X, pv.Y, 0.012);
                var p1 = OnField(pv.X + du, pv.Y + dv, 0.012);
                g.transform.position = ((p0 + p1) * 0.5f).ToUnity();
                g.transform.rotation = Quaternion.LookRotation((p1 - p0).ToUnity(), up.ToUnity());
            }
        }
    }
}
