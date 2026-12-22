using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.World;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.Kart
{
    /// <summary>
    /// P4-KART-33: scripts/modes/kart/feel_lab.gd (kart_feel): the host's kart on a flat test field off to the side of the
    /// track, driven by scripted stick / button input through the normal human path, measuring how the driving feels in
    /// numbers (accel_t90, top, turn radii and response, drift tiers and boosts, walls, curbs, a ramp landing, a side bump,
    /// flips, the rocket start). The numbers were Godot's until 2026-12-21, when the owner drove it and found it
    /// slow and stiff: the targets below are the new handling's (Core KartTune.Fast; its own tests: port/tests/Kart/KartFeelTests.cs).
    /// </summary>
    public sealed class KartFeelLab
    {
        static readonly Vec3 F = new Vec3(1500, 0, 0);    // the field's centre (floor top at y = 0)
        const float WallX = 1560.0f;                     // a long wall along z at this x (faces -X)
        static readonly string[] Phases = { "accel", "turn_top", "turn_half", "drift1", "drift2", "drift3", "wall30", "wall60", "curb", "ramp", "bump", "done" };

        readonly KartRaceMode _m;
        KartRaceMode.Racer _me = null!;
        KartRaceMode.Racer? _other;
        double _t;
        int _phase = -1;
        public readonly GdDict<string, object?> Out = new GdDict<string, object?>();
        GdDict<string, object?> _tmp = new GdDict<string, object?>();
        readonly List<(double T, double S)> _accel = new List<(double, double)>();
        readonly List<(double T, double W, double S)> _ws = new List<(double, double, double)>();
        readonly List<object?> _tiers = new List<object?>();
        double _maxTilt;
        long _flips;
        bool _built;

        public KartFeelLab(KartRaceMode m) { _m = m; }

        /// <summary>feel_lab.gd:42-53 build_field.</summary>
        void BuildField()
        {
            if (_built)
                return;
            _built = true;
            var p = _m.transform;
            Build.Box(p, new Vec3(400, 1, 400), F + new Vec3(0, -0.5f, 0), new Rgba(0.3f, 0.3f, 0.32f));
            Build.Box(p, new Vec3(1, 3, 300), new Vec3(WallX, 1.5f, 0), new Rgba(0.8f, 0.8f, 0.8f));
            // a row of curbs (15 cm) across lane x = 1440, z = -40..-50
            for (int k = 0; k < 6; k++)
                Build.Box(p, new Vec3(8, 0.15f, 0.35f), new Vec3(1440, 0.075f, (float)(-40.0 - k * 2.2)), new Rgba(0.9f, 0.9f, 0.9f));
            // a ramp (lane x = 1420): 6 m long, 1.4 m rise, up toward -Z
            Build.Ramp(p, 5.0, 6.0, 1.4, new Vec3(1420, 0.6f, -40), 0.0, new Rgba(0.7f, 0.6f, 0.4f));
            Build.Box(p, new Vec3(5, 1.3f, 0.6f), new Vec3(1420, 0.65f, -43.0f), new Rgba(0.5f, 0.4f, 0.3f));
            UnityEngine.Physics.SyncTransforms();
        }

        /// <summary>feel_lab.gd:56-68 _place.</summary>
        static void Place(KartRaceMode.Racer r, Vec3 pos, double yaw, double speed = 0.0)
        {
            var v = r.Kart;
            var q = Quat.CreateFromAxisAngle(GdVec.Up, (float)yaw);
            v.Position = pos;
            v.Rotation = q;
            v.Velocity = -Vec3.Transform(GdVec.Back, q) * (float)speed;
            v.AngularVelocity = Vec3.Zero;
            v.BoostT = 0.0;
            var b = r.R.C;
            b.BoostT = 0.0;
            b.Drift = false;
            b.Charge = 0.0;
            b.Lvl = 0;
            r.D.Steer = 0.0;
            r.D.WallT = 0.0;
            r.D.SpinT = 0.0;
            r.D.Wob = 0.0;
        }

        void Ctl(double steer, double gas, bool drift = false)
        {
            var f = InputFrame.Of(Vec2.Zero, drift ? Buttons.Sprint : Buttons.None);
            f.Raw = new Vec2((float)steer, (float)-gas);
            f.Aim = new Vec3(0, 0, -1);
            _m.Game.Inputs[1] = f;
        }

        void Next()
        {
            _phase += 1;
            _t = 0.0;
            _tmp = new GdDict<string, object?>();
        }

        static double HSpeed(VehicleBody v) => new Vec2(v.Velocity.X, v.Velocity.Z).LengthGd();
        double TD(string k, double d = 0.0) => _tmp.TryGetValue(k, out var v) && v != null ? Convert.ToDouble(v) : d;
        double OD(string k, double d = 0.0) => Out.TryGetValue(k, out var v) && v != null ? Convert.ToDouble(v) : d;

        static double TiltOf(VehicleBody v) => GdMath.RadToDeg(Vec3.Transform(GdVec.Up, v.Rotation).AngleTo(GdVec.Up));

        /// <summary>feel_lab.gd:87-306 tick: every server tick while racing; the results when finished, else null.</summary>
        public GdDict<string, object?>? Tick(double dt)
        {
            if (_m.Race!.State != "race")
                return null;
            if (!_m.ByPid.TryGetValue(1, out var me))
                return null;
            _me = me;
            me.LabRoad = true;
            me.StuckT = 0.0;
            if (_other == null)
                foreach (var r in _m.Racers)
                    if (r.R.Cpu)
                    {
                        _other = r;
                        r.LabRoad = true;
                        r.LabHold = true;
                        break;
                    }
            if (_other != null)
                _other.StuckT = 0.0;
            BuildField();
            var v = me.Kart;
            double tilt = TiltOf(v);
            if (_phase >= 0)
            {
                _maxTilt = Math.Max(_maxTilt, tilt);
                if (tilt > 70.0)
                    _flips += 1;
            }
            _t += dt;
            if (_phase < 0)
            {
                Next();
                Place(me, F + new Vec3(-100, 0.6f, 150), 0.0);
                if (_other != null)
                    Place(_other, F + new Vec3(-150, 0.6f, 150), 0.0);
                return null;
            }
            string name = Phases[_phase];
            double spd = HSpeed(v);
            double top = OD("top", 10.0);
            switch (name)
            {
                case "accel":
                {
                    Ctl(0.0, _t > 0.25 ? 1.0 : 0.0);
                    if (_t > 0.25)   // (settled on the floor first)
                    {
                        double t0 = TD("t0", _t - dt);
                        _tmp["t0"] = t0;
                        _accel.Add((_t - t0, spd));
                    }
                    if (_t > 6.0)
                    {
                        double tp = 0.0;
                        foreach (var e in _accel)
                            tp = Math.Max(tp, e.S);
                        Out["top"] = GdMath.Snapped(tp, 0.01);
                        foreach (var e in _accel)
                        {
                            if (!Out.Has("accel_t90") && e.S >= tp * 0.9)
                                Out["accel_t90"] = GdMath.Snapped(e.T, 0.01);
                            if (!Out.Has("accel_t95") && e.S >= tp * 0.95)
                                Out["accel_t95"] = GdMath.Snapped(e.T, 0.01);
                        }
                        Next();
                    }
                    break;
                }
                case "turn_top":
                case "turn_half":
                {
                    double gas = name == "turn_top" ? 1.0 : 0.5;
                    if (_t < 0.05)
                    {
                        Place(me, F + new Vec3(-60, 0.6f, 60), 0.0, top * (gas > 0.9 ? 1.0 : 0.5));
                        _ws.Clear();
                    }
                    if (_t < 2.0)
                    {
                        Ctl(0.0, gas);
                        _tmp["v0"] = spd;
                    }
                    else
                    {
                        Ctl(1.0, gas);
                        double tt = _t - 2.0;
                        double w = Math.Abs(v.AngularVelocity.Y);
                        _ws.Add((tt, w, spd));
                        if (tt > 3.0)
                        {
                            int n = 0;
                            double wsum = 0.0, vsum = 0.0;
                            foreach (var e in _ws)
                                if (e.T > 2.0)
                                {
                                    wsum += e.W;
                                    vsum += e.S;
                                    n += 1;
                                }
                            double wss = wsum / Math.Max(n, 1);
                            double vss = vsum / Math.Max(n, 1);
                            string sfx = name.Substring(5);
                            Out["turn_r_" + sfx] = GdMath.Snapped(vss / Math.Max(wss, 0.01), 0.1);
                            Out["turn_v_" + sfx] = GdMath.Snapped(vss, 0.1);
                            if (name == "turn_top")
                                foreach (var e in _ws)
                                    if (e.W >= 0.63 * wss)
                                    {
                                        Out["turn_resp"] = GdMath.Snapped(e.T, 0.017);
                                        break;
                                    }
                            Next();
                        }
                    }
                    break;
                }
                case "drift1":
                case "drift2":
                case "drift3":
                {
                    int k = name[5] - '0';
                    if (_t < 0.05)
                    {
                        Place(me, F + new Vec3((float)(-150 + k * 30), 0.6f, 140), 0.0, top);
                        if (k == 1)
                            _tiers.Clear();
                    }
                    double hold = new[] { 0.0, 0.7, 1.25, 2.2 }[k];
                    if (Out.TryGetValue("tier_t", out var tto) && tto is List<object?> ttl && ttl.Count >= 3)
                        hold = Convert.ToDouble(ttl[k - 1]) + 0.25;
                    if (_t < 1.0)
                        Ctl(0.0, 1.0);
                    else if (_t < 1.0 + hold)
                    {
                        Ctl(1.0, 1.0, true);
                        int lv = me.R.C.Lvl;
                        var tiers = _tmp.TryGetValue("tiers", out var tl) && tl is List<object?> tll ? tll : new List<object?>();
                        if (lv > tiers.Count)
                            tiers.Add(GdMath.Snapped(_t - 1.0, 0.02));
                        _tmp["tiers"] = tiers;
                        _tmp["lvl"] = (long)lv;
                    }
                    else
                    {
                        Ctl(0.0, 1.0);
                        double after = _t - 1.0 - hold;
                        _tmp["peak"] = Math.Max(TD("peak"), spd);
                        if (spd > top * 1.03)
                            _tmp["over"] = TD("over") + dt;
                        if (after > 3.0)
                        {
                            if (k == 3)
                                Out["tier_t"] = _tmp.TryGetValue("tiers", out var t3) ? t3 : new List<object?>();
                            var bl = Out.TryGetValue("boost_len", out var o1) && o1 is List<object?> l1 ? l1 : new List<object?>();
                            var bg = Out.TryGetValue("boost_gain", out var o2) && o2 is List<object?> l2 ? l2 : new List<object?>();
                            var lvl = Out.TryGetValue("tier_hit", out var o3) && o3 is List<object?> l3 ? l3 : new List<object?>();
                            bl.Add(GdMath.Snapped(TD("over"), 0.02));
                            bg.Add(GdMath.Snapped(TD("peak") - top, 0.1));
                            lvl.Add(_tmp.TryGetValue("lvl", out var lo) && lo != null ? Convert.ToInt64(lo) : 0L);
                            Out["boost_len"] = bl;
                            Out["boost_gain"] = bg;
                            Out["tier_hit"] = lvl;
                            Next();
                        }
                    }
                    break;
                }
                case "wall30":
                case "wall60":
                {
                    double ang = GdMath.DegToRad(name == "wall30" ? 30.0 : 60.0);
                    if (_t < 0.05)
                    {
                        // heading: mostly -Z, turned toward +X by `ang` (0 = along the wall)
                        var hd = new Vec3((float)Math.Sin(ang), 0, (float)-Math.Cos(ang));
                        var back = hd * (float)top * 1.0f;
                        var start = new Vec3(WallX - 1.5f, 0.6f, name == "wall30" ? -60 : 60) - back;
                        Place(me, start, Math.Atan2(-hd.X, -hd.Z), top);
                    }
                    Ctl(0.0, 1.0);
                    bool hit = v.Position.X > WallX - 2.2f;
                    if (_t > 0.1 && _t < 0.3)
                        _tmp["v0"] = spd;
                    else if (hit && !_tmp.Has("hit_t"))
                        _tmp["hit_t"] = _t;
                    if (_tmp.Has("hit_t") && !_tmp.Has("done"))
                        _tmp["vmin"] = Math.Min(TD("vmin", 99.0), spd);
                    if (_tmp.Has("hit_t") && _t - TD("hit_t") >= 0.5 && !_tmp.Has("done"))
                    {
                        _tmp["done"] = true;
                        Out[name] = GdMath.Snapped(spd / Math.Max(TD("v0"), 0.1), 0.01);
                        Out[name + "_min"] = GdMath.Snapped(TD("vmin") / Math.Max(TD("v0"), 0.1), 0.01);
                        Out[name + "_stopped"] = TD("vmin") < 2.0;
                    }
                    if (_t > 4.0)
                    {
                        if (!Out.Has(name))
                            Out[name] = -1.0;
                        Next();
                    }
                    break;
                }
                case "curb":
                {
                    if (_t < 0.05)
                    {
                        Place(me, new Vec3(1440, 0.6f, -20), 0.0, top);
                        _tmp["vy"] = 0.0;
                        _tmp["tilt"] = 0.0;
                    }
                    Ctl(0.0, 1.0);
                    if (v.Position.Z < -36.0f && v.Position.Z > -56.0f)
                    {
                        _tmp["vy"] = Math.Max(TD("vy"), Math.Abs(v.Velocity.Y));
                        _tmp["tilt"] = Math.Max(TD("tilt"), tilt);
                        _tmp["vmin"] = Math.Min(TD("vmin", 99.0), spd);
                    }
                    if (_t > 3.0)
                    {
                        Out["curb_vy"] = GdMath.Snapped(TD("vy"), 0.01);
                        Out["curb_tilt"] = GdMath.Snapped(TD("tilt"), 0.1);
                        Out["curb_kept"] = GdMath.Snapped(TD("vmin") / top, 0.01);
                        Next();
                    }
                    break;
                }
                case "ramp":
                {
                    if (_t < 0.05)
                    {
                        Place(me, new Vec3(1420, 0.6f, -20), 0.0, top);
                        _tmp["air"] = false;
                    }
                    Ctl(0.0, 1.0);
                    bool gnd = _m.KartGrounded(v);
                    if (!gnd && v.Position.Z < -40.0f)
                    {
                        _tmp["air"] = true;
                        _tmp["air_t"] = TD("air_t") + dt;
                        _tmp["v_air"] = spd;
                    }
                    if ((bool)_tmp["air"]! && gnd && !_tmp.Has("land_t"))
                        _tmp["land_t"] = _t;
                    if (_tmp.Has("land_t"))
                    {
                        double lt = _t - TD("land_t");
                        // bounces: going up again after touching down
                        bool up = _tmp.TryGetValue("up", out var uo) && uo is bool ub && ub;
                        if (v.Velocity.Y > 1.0f && !up)
                        {
                            _tmp["up"] = true;
                            _tmp["bounces"] = (long)TD("bounces") + 1;
                        }
                        else if (v.Velocity.Y < 0.0f)
                            _tmp["up"] = false;
                        _tmp["ltilt"] = Math.Max(TD("ltilt"), tilt);
                        if (lt >= 0.3 && !_tmp.Has("kept"))
                            _tmp["kept"] = spd / Math.Max(TD("v_air", top), 0.1);
                    }
                    if (_t > 4.0)
                    {
                        Out["air_t"] = GdMath.Snapped(TD("air_t"), 0.02);
                        Out["land_bounce"] = (long)TD("bounces");
                        Out["land_kept"] = GdMath.Snapped(TD("kept", -1.0), 0.01);
                        Out["land_tilt"] = GdMath.Snapped(TD("ltilt"), 0.1);
                        Next();
                    }
                    break;
                }
                case "bump":
                {
                    if (_other == null)
                    {
                        Next();
                        return null;
                    }
                    if (_t < 0.05)
                    {
                        Place(me, F + new Vec3(-80, 0.6f, 0), 0.0, top * 0.8);
                        Place(_other, F + new Vec3(-86, 0.6f, -1), -GdMath.DegToRad(40.0), top);
                        _tmp["tilt"] = 0.0;
                    }
                    Ctl(0.0, 1.0);
                    _other.LabCtl = (0.0, 1.0);
                    if (_t > 0.2)
                    {
                        _tmp["tilt"] = Math.Max(TD("tilt"), tilt);
                        _tmp["tilt_o"] = Math.Max(TD("tilt_o"), TiltOf(_other.Kart));
                        double d = _other.Kart.Position.DistanceTo(v.Position);
                        _tmp["dmin"] = Math.Min(TD("dmin", 99.0), d);
                    }
                    if (_t > 2.5)
                    {
                        Out["bump_tilt"] = GdMath.Snapped(Math.Max(TD("tilt"), TD("tilt_o")), 0.1);
                        Out["bump_dmin"] = GdMath.Snapped(TD("dmin", 99.0), 0.01);
                        Out["bump_kept"] = GdMath.Snapped(spd / (top * 0.8), 0.01);
                        _other.LabCtl = null;
                        Next();
                    }
                    break;
                }
                case "done":
                    Out["max_tilt"] = GdMath.Snapped(_maxTilt, 0.1);
                    Out["flips"] = _flips;
                    return Out;
            }
            return null;
        }

        static double D(GdDict<string, object?> o, string k, double d) => o.TryGetValue(k, out var v) && v != null && !(v is bool) && !(v is System.Collections.IList) ? Convert.ToDouble(v) : d;

        static double At(GdDict<string, object?> o, string k, int i)
            => o.TryGetValue(k, out var v) && v is List<object?> l && l.Count > i ? Convert.ToDouble(l[i]) : 0.0;

        /// <summary>feel_lab.gd:309-333 passed: the arcade targets (DESIGN.md, the kart race, Handling); "failed" lists the misses.</summary>
        public static bool Passed(GdDict<string, object?> o)
        {
            var tiers = o.TryGetValue("tier_hit", out var tv) && tv is List<object?> tl ? tl : new List<object?>();
            bool tiersOk = tiers.Count == 3 && Convert.ToInt64(tiers[0]) == 1 && Convert.ToInt64(tiers[1]) == 2 && Convert.ToInt64(tiers[2]) == 3;
            var checks = new GdDict<string, bool>
            {
                ["accel"] = D(o, "accel_t90", 0) > 0.8 && D(o, "accel_t90", 9) < 1.4 && D(o, "top", 0) > 18.0,
                ["turn"] = D(o, "turn_r_top", 0) > 7.0 && D(o, "turn_r_top", 99) < 13.0 && D(o, "turn_resp", 9) <= 0.15,
                ["tiers"] = tiersOk && At(o, "boost_gain", 0) > 4.0 && At(o, "boost_len", 2) > At(o, "boost_len", 0),
                ["walls"] = D(o, "wall30_min", 0) > 0.8 && D(o, "wall60_min", 0) > 0.6 && !(o.TryGetValue("wall60_stopped", out var ws) && ws is bool wb ? wb : true),
                ["curbs"] = D(o, "curb_kept", 0) > 0.9 && D(o, "curb_vy", 9) < 1.5,
                ["landing"] = D(o, "land_bounce", 9) == 0 && D(o, "land_kept", 0) > 0.9,
                ["upright"] = D(o, "flips", 9) == 0 && D(o, "bump_tilt", 99) < 20.0,
                ["rocket"] = o.TryGetValue("rocket", out var rk) && rk is bool rb && rb,
            };
            var bad = new List<object?>();
            foreach (var kv in checks)
                if (!kv.Value)
                    bad.Add(kv.Key);
            o["failed"] = bad;
            return bad.Count == 0;
        }
    }
}
