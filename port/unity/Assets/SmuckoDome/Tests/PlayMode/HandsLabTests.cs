using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using UnityEngine;
using UnityEngine.TestTools;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// scripts/modes/lab.gd as a test mode: the 60 x 1 x 60 ground, spawn_center (1.95, 1.3, 0) so peer 1 lands at x = 0,
    /// the scenario's objects on the host's spawn, and the scenario ticked in ServerTick (inputs written before the
    /// bodies step, as lab.gd's server_tick does). Two kinds: lab.gd's timelines (slap, grab_tap, throw_tap) and
    /// lab_hands.gd's scripted scenarios (grab_lag_60, carry_class).
    /// </summary>
    public sealed class HandsLabMode : ModeBase
    {
        public static string Scenario = "";
        public readonly Dictionary<string, object> M = new Dictionary<string, object>();
        public readonly Dictionary<string, int> Hooks = new Dictionary<string, int> { ["grab"] = 0, ["release"] = 0, ["thrown"] = 0, ["catch"] = 0 };
        public bool Done;
        public bool Pass;
        PlayerBody? _me;
        EntityBase? _obj;
        PlayerBody? _dummy;
        const int G = 2, S = 4, Sprint = 16;
        const double Dt = 1.0 / 60.0;

        public override void Configure()
        {
            Title = "LAB";
            SpawnCenter = new Vec3(1.95f, 1.3f, 0);
            AllowTape = true;
        }

        public override void BuildStatic()
        {
            var g = new GameObject("ground");
            g.transform.SetParent(transform, false);
            g.transform.localPosition = new Vector3(0, -0.5f, 0);
            g.AddComponent<BoxCollider>().size = new Vector3(60, 1, 60);   // (the project default material: friction 1)
        }

        GdDict<string, object?> Box(double size, double mass, double fragility = 1.0)
            => new GdDict<string, object?> { ["size"] = size, ["mass"] = mass, ["value"] = 40L, ["fragility"] = fragility };

        EntityBase SpawnProp(Vec3 at, GdDict<string, object?> d) => (EntityBase)((GameSession)Game).SpawnAt("prop", at, Quat.Identity, d);

        public override void OnPlayerSpawned(IPlayer p)
        {
            if (p.PeerId != 1)
                return;
            _me = (PlayerBody)p;
            switch (Scenario)
            {
                case "slap":
                    _dummy = (PlayerBody)((GameSession)Game).SpawnAt("player", new Vec3(0, 1.3f, -1.0f), Quat.Identity,
                        new GdDict<string, object?> { ["peer"] = 999L, ["name"] = "Dummy" });
                    break;
                case "grab_tap":
                case "throw_tap":
                case "grab_lag_60":
                case "throw_lag":
                    _obj = SpawnProp(new Vec3(0, 0.26f, -1.1f), Box(0.5, 8.0, Scenario == "grab_lag_60" || Scenario == "throw_lag" ? 0.0 : 1.0));
                    break;
                case "aim_reach":
                    // lab_hands.gd:49 BALL (r 0.19, 0.6 kg, bounce 0.3, damp 0.05) as a 0.38 m cube: PropBody has no sphere yet
                    _obj = SpawnProp(new Vec3(0, 1.0f, -0.9f), new GdDict<string, object?> { ["size"] = 0.38, ["mass"] = 0.6, ["bounce"] = 0.3,
                        ["friction"] = 0.8, ["damp"] = 0.05, ["fragility"] = 0.0, ["value"] = 0L });
                    break;
            }
            if (Scenario == "grab_lag_60" || Scenario == "throw_lag" || Scenario == "aim_reach")
                HandsInit();
            if (Scenario == "carry_class")
            {
                PlayerBody.PartyStrength = true;
                HandsInit();
            }
        }

        public override void OnGrab(IPlayer p, IEntity t) => Hooks["grab"]++;
        public override void OnRelease(IPlayer p, IEntity t, bool thrown)
        {
            Hooks["release"]++;
            if (thrown)
                Hooks["thrown"]++;
        }
        public override void OnCatch(IPlayer p, IEntity t) => Hooks["catch"]++;
        public override bool IsOver() => false;

        public override void ServerTick(double dt)
        {
            if (_me == null || Done)
                return;
            if (Scenario == "grab_lag_60" || Scenario == "carry_class" || Scenario == "throw_lag" || Scenario == "aim_reach")
                HandsTick(dt);
            else
                TimelineTick(dt);
        }

        // ================================================================== lab.gd timelines

        sealed class Step
        {
            public double Secs;
            public Vec2 Move;
            public int B;
            public string Phase = "";
        }

        List<Step>? _tl;
        bool _real;
        int _step;
        double _stepT, _t;
        Vec3 _pred = GdVec.Inf;
        bool _wasHeld;
        double _lastVy;
        double _lagSum, _sagSum;
        int _frames, _heldFrames;
        static readonly Vec3 DefaultAim = Vec3.Normalize(new Vec3(0, -0.35f, -1));

        void BuildTimeline()
        {
            var z = Vec2.Zero;
            var up = new Vec2(0, -1);
            _tl = new List<Step>();
            void Add(double s, Vec2 m, int b, string ph) => _tl.Add(new Step { Secs = s, Move = m, B = b, Phase = ph });
            switch (Scenario)
            {
                case "slap":
                    Add(0.5, z, 0, "idle"); Add(0.1, z, S, "slap"); Add(1.5, z, 0, "after");
                    break;
                case "grab_tap":
                    _real = true;
                    Add(0.5, z, 0, "idle"); Add(0.12, z, G, "tap"); Add(1.5, up, 0, "carry_up"); Add(0.6, z, 0, "stop"); Add(0.12, z, G, "place"); Add(1.2, z, 0, "settle");
                    break;
                case "throw_tap":
                    _real = true;
                    Add(0.5, z, 0, "idle"); Add(0.12, z, G, "tap"); Add(0.5, z, 0, "hold"); Add(0.05, z, S, "wind"); Add(2.5, z, 0, "fly");
                    break;
            }
        }

        /// <summary>lab.gd:189-205 _aim_for.</summary>
        Vec3 AimFor(string phase)
        {
            switch (Scenario)
            {
                case "grab_tap":
                    if (phase == "carry_right") return Vec3.Normalize(new Vec3(1, -0.35f, 0));
                    if (phase == "carry_down") return Vec3.Normalize(new Vec3(0, -0.35f, 1));
                    if (phase == "stop" || phase == "place" || phase == "settle") return Vec3.Normalize(new Vec3(0, -0.6f, -1));
                    break;
                case "throw_tap":
                    return Vec3.Normalize(new Vec3(0, -0.15f, -1));
            }
            return DefaultAim;
        }

        void Mx(string k, double v) => M[k] = Math.Max(M.TryGetValue(k, out var o) ? Convert.ToDouble(o) : -1e9, v);

        static double TiltDeg(Quat q) => Math.Acos(GdMath.Clamp(Vec3.Transform(Vec3.UnitY, q).Y, -1.0, 1.0)) * 180.0 / Math.PI;

        /// <summary>lab.gd:164-187 server_tick (timeline part).</summary>
        void TimelineTick(double dt)
        {
            if (_tl == null)
                BuildTimeline();
            if (_step >= _tl!.Count)
            {
                Report();
                return;
            }
            var st = _tl[_step];
            var inp = _real
                ? new InputFrame { Move = st.Move, Raw = st.Move, Aim = AimFor(st.Phase), Held = (Buttons)st.B, CamOrigin = GdVec.Inf, Human = true }
                : new InputFrame { Move = st.Move, Held = (Buttons)st.B, CamOrigin = GdVec.Inf };
            Game.Inputs[1] = inp;
            Measure(st, dt);
            _t += dt;
            _stepT += dt;
            if (_stepT >= st.Secs)
            {
                _step += 1;
                _stepT = 0.0;
            }
        }

        /// <summary>lab.gd:224-339 _measure (the slap, grab_tap and throw_tap parts).</summary>
        void Measure(Step st, double dt)
        {
            var me = _me!;
            string phase = st.Phase;
            var v = me.Velocity;
            var hv = new Vec3(v.X, 0, v.Z);
            Mx("max_tilt_player", TiltDeg(me.Rotation));
            switch (Scenario)
            {
                case "slap":
                    Mx("dummy_knocked", _dummy!.Knocked > 0 ? 1.0 : 0.0);
                    M["dummy_pushed_m"] = Vec3.Distance(_dummy.Position, new Vec3(0, 1.3f, -1.0f));
                    break;
                case "grab_tap":
                {
                    var obj = _obj!;
                    if (phase.StartsWith("carry", StringComparison.Ordinal))
                    {
                        _frames++;
                        if (ReferenceEquals(me.GrabTarget, obj))
                        {
                            _heldFrames++;
                            Mx("obj_max_tilt", TiltDeg(obj.Rotation));
                            var gp = PlayerBody.ToGlobal(obj, me.GrabLocal);
                            var hold = me.HoldPoint(obj, gp);
                            _lagSum += Vec3.Distance(gp, hold);
                            _sagSum += hold.Y - gp.Y;
                        }
                        Mx("speed_carrying", hv.Length());
                    }
                    if (phase == "stop" && _stepT + dt >= st.Secs)
                    {
                        var pl = me.PlacePlan();
                        M["ghost_ok"] = pl != null && pl.Ok;
                        if (pl != null && !pl.Ok)
                            M["ghost_why"] = pl.Why;
                        if (ReferenceEquals(me.GrabTarget, obj))
                        {
                            var gp = PlayerBody.ToGlobal(obj, me.GrabLocal);
                            M["grip_m"] = Vec3.Distance(gp, me.HoldPoint(obj, gp));
                        }
                        if (pl != null)
                            _pred = pl.Pos;
                    }
                    if (phase == "place" && !M.ContainsKey("kept_after_tap"))
                        M["kept_after_tap"] = true;
                    if (phase == "settle" && _stepT >= 0.1 && !M.ContainsKey("placed"))
                        M["placed"] = me.GrabTarget == null;
                    if (phase == "settle" && _stepT + dt >= st.Secs)
                    {
                        M["place_err_m"] = float.IsFinite(_pred.X) ? Vec3.Distance(obj.Position, _pred) : -1.0;
                        M["obj_tilt_after"] = TiltDeg(obj.Rotation);
                    }
                    break;
                }
                case "throw_tap":
                {
                    var obj = _obj!;
                    if (phase == "hold")
                        M["kept_after_tap"] = ReferenceEquals(me.GrabTarget, obj);
                    if (ReferenceEquals(me.GrabTarget, obj))
                        _wasHeld = true;
                    else if (_wasHeld && !float.IsFinite(_pred.X))
                    {
                        _pred = me.ThrowLanding(obj.Position, obj.Velocity, obj);
                        M["thrown_at_s"] = _t;
                    }
                    double vy = obj.Velocity.Y;
                    bool hitGround = float.IsFinite(_pred.X) && _t > Convert.ToDouble(M["thrown_at_s"]) + 0.1 && _lastVy < -1.0 && vy - _lastVy > 1.0;
                    _lastVy = vy;
                    if (hitGround && !M.ContainsKey("land_err_m"))
                    {
                        M["land_err_m"] = new Vec2(obj.Position.X - _pred.X, obj.Position.Z - _pred.Z).Length();
                        M["throw_dist_m"] = Vec2.Distance(new Vec2(obj.Position.X, obj.Position.Z), new Vec2(0, -1.1f));
                    }
                    break;
                }
            }
        }

        void Report()
        {
            Done = true;
            if (_frames > 0)
            {
                M["held_pct"] = (int)(100.0 * _heldFrames / Math.Max(1.0, _frames));
                M["avg_lag_m"] = _lagSum / Math.Max(1.0, _heldFrames);
                M["avg_sag_m"] = _sagSum / Math.Max(1.0, _heldFrames);
            }
        }

        // ================================================================== lab_hands.gd (grab_lag_60, carry_class)

        sealed class Boxed<T>
        {
            public T V;
            public Boxed(T v) { V = v; }
        }

        FakeLagLine<Boxed<InputFrame>>? _line;
        readonly PressTrack _press = new PressTrack();
        bool _legacyClient;
        readonly GodotRng _rng = new GodotRng(7);
        InputFrame _lastIn;
        string _ph = "start";
        double _phT;
        int _phN;
        int _trial, _set, _want;
        double _mark, _vLast;
        Vec3 _obj2;
        readonly List<double> _list = new List<double>();
        readonly int[] _kept = new int[3];

        /// <summary>lab_hands.gd:84-100 _init.</summary>
        void HandsInit()
        {
            _rng.Seed = 7;
            string preset = Scenario.EndsWith("_60", StringComparison.Ordinal) ? "60,10,1"
                : Scenario.EndsWith("_120", StringComparison.Ordinal) || Scenario == "throw_lag" ? "120,25,2" : "";
            if (preset != "")
            {
                var lag = FakeLagSpec.Parse(preset, new GodotRng(0))!;
                lag.Rng.Seed = 11;
                _line = new FakeLagLine<Boxed<InputFrame>>(lag, 2);
            }
            M["preset"] = preset != "" ? preset : "0,0,0";
        }

        Vec3 Eye() => _me!.Position + Vec3.UnitY * 0.5f;
        Vec3 AimAt(Vec3 p) => Vec3.Normalize(p - Eye());

        /// <summary>lab_hands.gd:215-232 _send: the human path (r, pc/gd/td unless an old client), through the lag line.</summary>
        void Send(Vec2 mv, Vec3 a, int b, Vec3? o = null)
        {
            _press.Step(b);
            var d = new InputFrame { Move = mv, Raw = mv, Aim = a, Held = (Buttons)b, CamOrigin = GdVec.Inf, Human = true };
            if (!_legacyClient)
            {
                if (o != null)
                    d.CamOrigin = o.Value;
                d.PressCounters = _press.PackedPc();
                d.GrabFrames = _press.Gd;
                d.ThrowFrames = _press.Td;
            }
            if (_line != null)
            {
                _line.Push(new Boxed<InputFrame>(d), _t);
                var got = _line.Pop(_t);
                if (got != null)
                    _lastIn = got.V;
            }
            else
                _lastIn = d;
            Game.Inputs[1] = _lastIn;
        }

        static void ResetBody(EntityBase b, Vec3 pos)
        {
            b.Position = pos;
            b.Rotation = Quat.Identity;
            b.Velocity = Vec3.Zero;
            b.AngularVelocity = Vec3.Zero;
            b.LastV = Vec3.Zero;
        }

        void ResetMe()
        {
            if (_me!.GrabTarget != null)
                _me.Release();
            ResetBody(_me, new Vec3(0, 1.3f, 0));
            _me.Facing = new Vec3(0, 0, -1);
        }

        void Phase(string p)
        {
            _ph = p;
            _phT = 0.0;
            _phN = -1;
        }

        void HandsTick(double dt)
        {
            if (Scenario == "grab_lag_60")
                GrabLag(dt);
            else if (Scenario == "throw_lag")
                ThrowLag(dt);
            else if (Scenario == "aim_reach")
                AimReach(dt);
            else
                CarryClassTick(dt);
            _t += dt;
            _phT += dt;
            _phN += 1;
        }

        void HandsReport(bool ok)
        {
            Done = true;
            Pass = ok;
        }

        /// <summary>lab_hands.gd:262-306 _grab_lag.</summary>
        void GrabLag(double dt)
        {
            int[][] sets = { new[] { 200, 0, 0 }, new[] { 40, 1, 0 }, new[] { 40, 1, 1 } };   // [trials, micro taps, old client]
            if (_set >= sets.Length)
            {
                M["kept"] = _kept[0] + "/200";
                M["micro_kept"] = _kept[1] + "/40";
                M["old_client_micro_kept"] = _kept[2] + "/40";
                HandsReport(_kept[0] == 200 && _kept[1] == 40);
                return;
            }
            var cur = sets[_set];
            _legacyClient = cur[2] == 1;
            var obj = _obj!;
            var a = AimAt(obj.Position);
            switch (_ph)
            {
                case "start":
                    ResetMe();
                    ResetBody(obj, new Vec3(0, 0.26f, -1.1f));
                    _want = cur[1] == 1 ? _rng.RandiRange(1, 3) : (int)GdMath.Round(_rng.RandfRange(0.08f, 0.25f) * 60.0);
                    Phase("settle");
                    Send(Vec2.Zero, a, 0);
                    break;
                case "settle":
                    Send(Vec2.Zero, a, 0);
                    if (_phT >= 0.15)
                        Phase("press");
                    break;
                case "press":
                    Send(Vec2.Zero, a, G);
                    if (_phN + 1 >= _want)
                        Phase("wait");
                    break;
                case "wait":
                    Send(Vec2.Zero, a, 0);
                    if (_phT >= 0.4)
                    {
                        if (ReferenceEquals(_me!.GrabTarget, obj) && _me.GrabMode == 3)
                            _kept[_set]++;
                        _trial += 1;
                        if (_trial >= cur[0])
                        {
                            _trial = 0;
                            _set += 1;
                        }
                        Phase("start");
                    }
                    break;
            }
        }

        /// <summary>lab_hands.gd:340-380 _throw_lag: 20 thrown boxes (24-tick wind-up) through 120 ms of lag, then 20 as an
        /// old client (no press counters): where they come down must not spread (spread_m &lt; 0.15).</summary>
        void ThrowLag(double dt)
        {
            var obj = _obj!;
            var a = Vec3.Normalize(new Vec3(0, -0.15f, -1));
            switch (_ph)
            {
                case "start":
                    _legacyClient = _set == 1;
                    ResetMe();
                    ResetBody(obj, new Vec3(0, 1.0f, -0.9f));
                    _me!.Grab(obj);
                    Phase("settle");
                    Send(Vec2.Zero, a, 0);
                    break;
                case "settle":
                    Send(Vec2.Zero, a, 0);
                    if (_phT >= 0.9)
                        Phase("wind");
                    break;
                case "wind":
                    Send(Vec2.Zero, a, S);
                    if (_phN + 1 >= 24)
                    {
                        Phase("fly");
                        _was = false;
                        _vLast = 0.0;
                    }
                    break;
                case "fly":
                    Send(Vec2.Zero, a, 0);
                    double vy = obj.Velocity.Y;
                    if (_me!.GrabTarget == null)
                        _was = true;
                    if ((_was && _phT > 0.2 && _vLast < -1.0 && vy - _vLast > 1.0) || _phT > 3.0)
                    {
                        _list.Add(new Vec2(obj.Position.X, obj.Position.Z).Length());
                        _trial += 1;
                        if (_trial >= 20)
                        {
                            double lo = double.MaxValue, hi = double.MinValue;
                            foreach (var x in _list) { lo = Math.Min(lo, x); hi = Math.Max(hi, x); }
                            M[_set == 0 ? "spread_m" : "old_client_spread_m"] = Math.Round(hi - lo, 3);
                            M[_set == 0 ? "dist_m" : "old_client_dist_m"] = Math.Round((lo + hi) * 0.5, 3);
                            _list.Clear();
                            _trial = 0;
                            _set += 1;
                            if (_set >= 2)
                            {
                                HandsReport((double)M["spread_m"] < 0.15);
                                return;
                            }
                        }
                        Phase("start");
                    }
                    _vLast = vy;
                    break;
            }
        }

        bool _was;
        Vec3 _prevP;
        GameObject? _tgt;
        Dictionary<string, object>? _rel;

        /// <summary>lab_hands.gd:37-46 REACH: [name, distance, height, wind-up ticks, hoop].</summary>
        static readonly (string Name, double D, double H, int Wind, bool Hoop)[] Reach =
        {
            ("hoop_3.05m_at_5m", 5.0, 3.05, 40, true), ("hoop_3.05m_at_5m_half_windup", 5.0, 3.05, 22, true), ("hoop_3.05m_at_7m", 7.0, 3.05, 40, true),
            ("box_5m_high_at_8m", 8.0, 5.0, 40, false), ("box_7m_high_at_6m", 6.0, 7.0, 40, false), ("box_2m_high_at_12m", 12.0, 2.0, 40, false),
            ("box_3m_high_at_15m", 15.0, 3.0, 40, false), ("ground_at_10m", 10.0, 0.0, 40, false),
        };
        const double HoopOk = 0.3, BoxOk = 0.6;

        /// <summary>lab_hands.gd:697-708 _cam_on: the orbit-camera pitch (yaw 0) whose centre ray passes closest to tp.</summary>
        (Vec3 O, Vec3 A, double Pitch, double Off) CamOn(Vec3 tp)
        {
            (Vec3, Vec3, double, double) best = (Vec3.Zero, new Vec3(0, 0, -1), 0.0, 1e9);
            for (double p = Core.Feel.CameraMath.PitchMin; p <= Core.Feel.CameraMath.PitchMax + 0.001; p += 0.25)
            {
                var v = Core.Feel.CameraMath.View(_me!.Position, 0.0, p);
                var w = tp - v.Pos;
                float along = Vec3.Dot(w, v.Aim);
                double off = along > 0f ? (w - v.Aim * along).Length() : 1e9;
                if (off < best.Item4)
                    best = (v.Pos, v.Aim, p, off);
            }
            return best;
        }

        /// <summary>lab_hands.gd:736-799 _aim_reach: from the camera pose aimed at each target, a full (or half) wind-up
        /// throw of the ball with the crosshair: hoops must drop through within 0.3 m of the rim's centre, boxes and the
        /// ground within 0.6 m.</summary>
        void AimReach(double dt)
        {
            if (_set >= Reach.Length)
            {
                bool ok = true;
                foreach (var r in Reach)
                    ok = ok && (bool)((Dictionary<string, object>)M[r.Name])["hit"];
                HandsReport(ok);
                return;
            }
            var cfg = Reach[_set];
            var tp = new Vec3(0, (float)cfg.H, -(float)cfg.D);
            var cam = CamOn(tp);
            var obj = _obj!;
            var z = Vec2.Zero;
            switch (_ph)
            {
                case "start":
                    ResetMe();
                    ResetBody(obj, new Vec3(0, 1.0f, -0.9f));
                    _me!.Grab(obj);
                    if (cfg.Hoop)
                        _tgt = AimPoint.AddTarget(transform, tp + new Vec3(0, 0.2f, 0), 0.8f, true).gameObject;
                    else if (tp.Y > 0.1f)
                    {
                        _tgt = new GameObject("aim_box");
                        _tgt.transform.SetParent(transform, false);
                        _tgt.transform.position = SmuckoDome.Game.Space.GdSpace.ToUnity(tp);
                        _tgt.AddComponent<BoxCollider>().size = new Vector3(0.5f, 0.5f, 0.5f);
                    }
                    _rel = new Dictionary<string, object> { ["pitch"] = cam.Pitch, ["ray_off"] = Math.Round(cam.Off, 2), ["miss"] = 1e9, ["rim_off"] = -1.0, ["apex"] = 0.0 };
                    Phase("settle");
                    Send(z, cam.A, 0, cam.O);
                    break;
                case "settle":
                    Send(z, cam.A, 0, cam.O);
                    if (_phT >= 0.9)
                        Phase("wind");
                    break;
                case "wind":
                    Send(z, cam.A, S, cam.O);
                    if (_phN + 1 >= cfg.Wind)
                    {
                        Phase("fly");
                        _was = false;
                    }
                    break;
                case "fly":
                    Send(z, cam.A, 0, cam.O);
                    var p = obj.Position;
                    var rel = _rel!;
                    if (_me!.GrabTarget == null && !_was)
                    {
                        _was = true;
                        var v0 = obj.Velocity;
                        rel["speed"] = Math.Round(v0.Length(), 2);
                        rel["launch_deg"] = Math.Round(Math.Asin(GdMath.Clamp(v0.Y / Math.Max(v0.Length(), 0.01), -1.0, 1.0)) * 180.0 / Math.PI, 2);
                        _prevP = p;
                    }
                    if (_was)
                    {
                        rel["miss"] = Math.Min((double)rel["miss"], Vec3.Distance(p, tp));
                        rel["apex"] = Math.Max((double)rel["apex"], p.Y);
                        if (cfg.Hoop && (double)rel["rim_off"] < 0.0 && _prevP.Y >= tp.Y && p.Y < tp.Y && obj.Velocity.Y < 0f)
                            rel["rim_off"] = (double)new Vec2(p.X - tp.X, p.Z - tp.Z).Length();
                        _prevP = p;
                    }
                    if ((_was && _phT > 0.4 && p.Y < 0.3f) || _phT > 5.0)
                    {
                        rel["hit"] = cfg.Hoop ? (double)rel["rim_off"] >= 0.0 && (double)rel["rim_off"] <= HoopOk : (double)rel["miss"] <= BoxOk;
                        rel["miss"] = Math.Round((double)rel["miss"], 2);
                        rel["apex"] = Math.Round((double)rel["apex"], 2);
                        rel["rim_off"] = Math.Round((double)rel["rim_off"], 2);
                        M[cfg.Name] = rel;
                        if (_tgt != null)
                            Destroy(_tgt);
                        _tgt = null;
                        _set += 1;
                        Phase("start");
                    }
                    break;
            }
        }

        /// <summary>lab_hands.gd:429 CLASS_RUNS.</summary>
        static readonly (string Key, double Mass, int B)[] ClassRuns =
        {
            ("light", 2.0, 0), ("medium", 15.0, 0), ("heavy", 35.0, 0), ("over", 60.0, 0), ("light_sprint", 2.0, Sprint), ("medium_sprint", 15.0, Sprint),
        };

        double D(string k) => Convert.ToDouble(M[k]);

        /// <summary>lab_hands.gd:431-487 _carry_class.</summary>
        void CarryClassTick(double dt)
        {
            if (_set >= ClassRuns.Length)
            {
                bool ok = D("light_speed") > D("medium_speed") + 0.2 && D("medium_speed") > D("heavy_speed") + 0.2 && D("heavy_speed") > D("over_speed") + 0.2;
                ok = ok && (M.ContainsKey("light_settle_s") ? D("light_settle_s") : 9.0) < 0.4;
                ok = ok && D("heavy_low_m") >= 0.3 && (bool)M["heavy_held"] && D("heavy_speed") < 3.6;
                ok = ok && D("over_low_m") < 0.15 && D("over_moved_m") > 1.0 && (bool)M["over_held"];
                ok = ok && (bool)M["light_held"] && (bool)M["medium_held"];
                ok = ok && D("light_sprint_speed") > D("light_speed") * 1.25 && Math.Abs(D("medium_sprint_speed") - D("medium_speed")) < 0.2;
                HandsReport(ok);
                return;
            }
            var r = ClassRuns[_set];
            var me = _me!;
            var fwd = Vec3.Normalize(new Vec3(0, -0.35f, -1));
            var side = Vec3.Normalize(new Vec3(1, -0.35f, 0));
            switch (_ph)
            {
                case "start":
                    ResetMe();
                    if (_obj != null && _obj.Valid)
                        Game.Despawn(_obj.Eid);
                    _obj = SpawnProp(new Vec3(0, 0.26f, -1.05f), Box(0.5, r.Mass, 0.0));
                    Phase("grab");
                    Send(Vec2.Zero, fwd, 0);
                    break;
                case "grab":
                    Send(Vec2.Zero, fwd, 0);
                    if (_phN == 1)
                        me.DoGrab(_obj!);
                    if (_phT >= 1.0)
                    {
                        _list.Clear();
                        _mark = 9.0;
                        Phase("turn");
                    }
                    break;
                case "turn":
                {
                    Send(Vec2.Zero, side, 0);
                    var gp = PlayerBody.ToGlobal(_obj!, me.GrabLocal);
                    double err = Vec3.Distance(gp, me.HoldPoint(_obj!, gp));
                    if (err > 0.05)
                        _mark = 9.0;
                    else if (_mark > 8.0)
                        _mark = _phT;
                    if (_phT >= 1.0)
                    {
                        M[r.Key + "_settle_s"] = _mark;
                        _vLast = 1e9;
                        Phase("walk");
                    }
                    break;
                }
                case "walk":
                {
                    Send(new Vec2(1, 0), side, r.B);
                    var obj = _obj!;
                    if (_phN == 0)
                        _obj2 = obj.Position;
                    if (_phT >= 0.3)
                        _vLast = Math.Min(_vLast, obj.Position.Y - 0.25);
                    if (_phT >= 1.0)
                        _list.Add(new Vec2(me.Velocity.X, me.Velocity.Z).Length());
                    if (_phT >= 2.5)
                    {
                        double s = 0.0;
                        foreach (var v in _list)
                            s += v;
                        M[r.Key + "_speed"] = s / Math.Max(1.0, _list.Count);
                        M[r.Key + "_low_m"] = _vLast;
                        M[r.Key + "_moved_m"] = Vec2.Distance(new Vec2(obj.Position.X, obj.Position.Z), new Vec2(_obj2.X, _obj2.Z));
                        M[r.Key + "_held"] = ReferenceEquals(me.GrabTarget, obj);
                        M[r.Key + "_fb"] = me.FbLog.Count > 0 ? me.FbLog[me.FbLog.Count - 1] : "";
                        _set += 1;
                        Phase("start");
                    }
                    break;
                }
            }
        }
    }

    public sealed class HandsModes : IModeRegistry
    {
        public bool Has(string id) => id == "lab";
        public ModeBase Create(string id, GameObject host) => host.AddComponent<HandsLabMode>();
        public ModeMeta? MetaOf(string id) => null;
        public IReadOnlyList<string> Ids => new[] { "lab" };
    }

    /// <summary>port/PHASE2.md 4.3 step 5: lab.gd slap / grab_tap / throw_tap and lab_hands.gd grab_lag_60 / carry_class on the
    /// dynamic body, each compared with the Godot run on this PC (master 2a65f56, numbers in the asserts).</summary>
    public class HandsLabTests
    {
        static IEnumerator RunLab(string scenario, ushort port, Action<HandsLabMode, PlayerBody> check, double maxSecs)
        {
            HandsLabMode.Scenario = scenario;
            PlayerBody.PartyStrength = false;
            using var srv = SessionPeer.Server(port, dedicated: false, modes: new HandsModes());
            srv.Manual = true;
            srv.Session.ServerLoadMode("lab");
            var mode = (HandsLabMode)srv.Session.Mode!;
            int ticks = 0;
            while (!mode.Done && ticks < maxSecs * 60)
            {
                for (int i = 0; i < 120 && !mode.Done; i++, ticks++)
                    srv.Session.Tick();
                yield return null;
            }
            var me = (PlayerBody)srv.Session.PlayersByPeer[1];
            var parts = new List<string>();
            foreach (var kv in mode.M)
                parts.Add(kv.Key + "=" + (kv.Value is double d ? d.ToString("F3") : kv.Value is Dictionary<string, object> sub
                    ? "{" + string.Join(",", System.Linq.Enumerable.Select(sub, x => x.Key + ":" + Convert.ToString(x.Value, System.Globalization.CultureInfo.InvariantCulture))) + "}"
                    : kv.Value.ToString()));
            parts.Add("hooks=" + string.Join("/", mode.Hooks.Values));
            Debug.Log("PCLAB " + scenario + ": " + string.Join(" ", parts));
            Assert.IsTrue(mode.Done, scenario + " finished");
            check(mode, me);
            PlayerBody.PartyStrength = false;
        }

        static double D(HandsLabMode m, string k) => Convert.ToDouble(m.M[k]);

        [UnityTest]
        public IEnumerator Slap() => RunLab("slap", LabPort.At(1), (m, me) =>
        {
            // Godot: {"dummy_knocked":1.0,"dummy_pushed_m":3.98,"max_tilt_player":0.0}
            Assert.AreEqual(1.0, D(m, "dummy_knocked"), "the dummy goes down");
            Assert.AreEqual(3.98, D(m, "dummy_pushed_m"), 0.4, "pushed about as far as in Godot (3.98 m)");
            Assert.Less(D(m, "max_tilt_player"), 1.0, "the slapper stays upright");
        }, 10);

        [UnityTest]
        public IEnumerator GrabTap() => RunLab("grab_tap", LabPort.At(2), (m, me) =>
        {
            // Godot: held_pct 100, avg_lag_m 0.05, avg_sag_m 0.02, ghost_ok true, grip_m 0.03, kept_after_tap true, placed true,
            // place_err_m 0.0, obj_max_tilt 24.45, obj_tilt_after 0.0, speed_carrying 4.06, max_tilt_player 0.0
            Assert.AreEqual(100, (int)m.M["held_pct"], "kept in the hands for the whole carry");
            Assert.Less(D(m, "avg_lag_m"), 0.1, "carried close to the hold point (Godot 0.05)");
            Assert.Less(Math.Abs(D(m, "avg_sag_m")), 0.06, "no sag (Godot 0.02)");
            Assert.IsTrue((bool)m.M["ghost_ok"], "the ghost is green when it stops: " + (m.M.TryGetValue("ghost_why", out var w) ? w : ""));
            Assert.Less(D(m, "grip_m"), 0.1, "grip at the hands (Godot 0.03)");
            Assert.IsTrue((bool)m.M["placed"], "a tap places it");
            Assert.Less(D(m, "place_err_m"), 0.05, "where the ghost was (Godot 0.0)");
            Assert.Less(D(m, "obj_tilt_after"), 2.0, "upright after placing");
            Assert.AreEqual(4.06, D(m, "speed_carrying"), 0.3, "walk speed carrying an 8 kg box (medium class x0.85; Godot 4.06)");
            Assert.Less(D(m, "obj_max_tilt"), 45.0, "carried roughly level (Godot 24.45)");
            Assert.Less(D(m, "max_tilt_player"), 1.0);
        }, 15);

        [UnityTest]
        public IEnumerator ThrowTap() => RunLab("throw_tap", LabPort.At(3), (m, me) =>
        {
            // Godot: kept_after_tap true, land_err_m 0.08, throw_dist_m 2.01, thrown_at_s 1.23, max_tilt_player 0.0
            Assert.IsTrue((bool)m.M["kept_after_tap"], "kept after the tap");
            Assert.AreEqual(1.23, D(m, "thrown_at_s"), 0.05, "thrown when the wind-up is let go");
            Assert.AreEqual(2.01, D(m, "throw_dist_m"), 0.3, "a tap throw lands about 2 m out (Godot 2.01)");
            Assert.Less(D(m, "land_err_m"), 0.2, "the landing preview is right (Godot 0.08)");
            Assert.AreEqual(1, m.Hooks["thrown"]);
        }, 15);

        [UnityTest]
        public IEnumerator GrabLag60() => RunLab("grab_lag_60", LabPort.At(4), (m, me) =>
        {
            // Godot: kept 200/200, micro_kept 40/40, old_client_micro_kept 39/40, pass true
            Assert.AreEqual("200/200", m.M["kept"], "every 80-250 ms tap through 60,10,1 lag is kept");
            Assert.AreEqual("40/40", m.M["micro_kept"], "every 1-3 frame tap is kept (press counters)");
            Assert.IsTrue(m.Pass);
        }, 400);

        [UnityTest]
        public IEnumerator CarryClass() => RunLab("carry_class", LabPort.At(5), (m, me) =>
        {
            // Godot: light 4.895 (settle 0.267, low 1.054), medium 4.011 (settle 0.667), heavy 2.558 (low 0.761),
            // over 1.361 (low 0.03, moved 3.675), light_sprint 7.352, medium_sprint 4.011; pass true
            Assert.IsTrue(m.Pass, "lab_hands carry_class verdict");
            Assert.AreEqual(4.895, D(m, "light_speed"), 0.15);
            Assert.AreEqual(4.011, D(m, "medium_speed"), 0.15);
            Assert.AreEqual(2.558, D(m, "heavy_speed"), 0.2);
            Assert.AreEqual(1.361, D(m, "over_speed"), 0.3);
            Assert.AreEqual(7.352, D(m, "light_sprint_speed"), 0.2);
        }, 60);

        /// <summary>lab_hands.gd throw_lag. Godot (PC): spread_m 0.0, dist_m 8.86; old client spread 1.25, dist 8.87.</summary>
        [UnityTest]
        public IEnumerator ThrowLag() => RunLab("throw_lag", LabPort.At(8), (m, me) =>
        {
            Assert.IsTrue(m.Pass, "spread under 0.15 m through 120 ms of lag");
            Assert.Less(D(m, "spread_m"), 0.15);
            Assert.AreEqual(8.86, D(m, "dist_m"), 1.5, "about as far as Godot (8.86 m)");
        }, 120);

        /// <summary>lab_hands.gd aim_reach. Godot (PC): every target hit; hoops rim_off 0.00-0.01, boxes miss 0.37-0.46,
        /// ground 0.48.</summary>
        [UnityTest]
        public IEnumerator AimReach() => RunLab("aim_reach", LabPort.At(9), (m, me) =>
        {
            foreach (var r in new[] { "hoop_3.05m_at_5m", "hoop_3.05m_at_5m_half_windup", "hoop_3.05m_at_7m", "box_5m_high_at_8m",
                "box_7m_high_at_6m", "box_2m_high_at_12m", "box_3m_high_at_15m", "ground_at_10m" })
                Assert.IsTrue((bool)((Dictionary<string, object>)m.M[r])["hit"], r + " hit");
        }, 120);
    }
}
