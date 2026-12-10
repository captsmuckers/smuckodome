using System;
using System.Collections.Generic;
using SmuckoDome.Core.FloorIsLava;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Entities;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.FloorIsLava
{
    /// <summary>
    /// Card P4-FIL-25: labs lava_moves (game.gd:3995-4167) and lava_jump_feel (4175-4337) as written: the host runs
    /// one scripted test after another on the moves rig (x = 60), every number from the body each tick, the same FAIL
    /// rules. lava_jump_net (4342-4430) is in FloorIsLavaMode.Net.cs.
    /// </summary>
    public sealed partial class FloorIsLavaMode
    {
        delegate (Vec2 M, int B) Script(double t);

        sealed class MoveTest
        {
            public string Name = "";
            public bool Parkour;
            public Vec3 Start;
            public double Secs;
            public Script In = null!;
        }

        int _mvI = -1;
        double _mvT;
        GdDict<string, double> _mv = new GdDict<string, double>();
        readonly GdDict<string, object?> _mvRes = new GdDict<string, object?>();
        bool Mv(string k) => _mv.Has(k);
        double MvG(string k, double d) => _mv.Get(k, d);

        List<MoveTest> MovesTests()
        {
            var up = new Vec2(0, -1);
            MoveTest T(string n, bool pk, Vec3 at, double s, Script f) => new MoveTest { Name = n, Parkour = pk, Start = Rig + at, Secs = s, In = f };
            (Vec2, int) Up(double t, bool stopOk = true) => (t > 0.2 && !(stopOk && Mv("stop")) ? up : Vec2.Zero, 0);
            return new List<MoveTest>
            {
                T("jump_h", false, new Vec3(0, 0.95f, 2), 1.6, t => (Vec2.Zero, t > 0.3 && t < 0.36 ? 1 : 0)),
                T("jump_h_pk", true, new Vec3(0, 0.95f, 2), 1.6, t => (Vec2.Zero, t > 0.3 && t < 0.9 ? 1 : 0)),
                T("mantle_22", true, new Vec3(0, 0.95f, -1.6f), 2.0, t => (Up(t).Item1, t > 0.3 && t < 0.9 ? 1 : 0)),
                T("mantle_26", true, new Vec3(5, 0.95f, -1.6f), 2.0, t => (Up(t).Item1, t > 0.3 && t < 0.9 ? 1 : 0)),
                T("mantle_26_run", true, new Vec3(5, 0.95f, 2.5f), 2.5, t => (Up(t).Item1, t > 0.95 && t < 1.6 ? 1 : 0)),
                T("mantle_34", true, new Vec3(10, 0.95f, -1.6f), 2.0, t => (Up(t).Item1, t > 0.3 && t < 0.9 ? 1 : 0)),
                T("no_mantle_off", false, new Vec3(0, 0.95f, -1.6f), 2.0, t => (Up(t).Item1, t > 0.3 && t < 0.36 ? 1 : 0)),
                T("step_10", true, new Vec3(15, 0.95f, 0.2f), 2.0, t => (Up(t).Item1, 0)),
                T("coyote", false, new Vec3(20.4f, 1.95f, 0), 1.6, t => (t > 0.2 ? new Vec2(1, 0) : Vec2.Zero,
                    16 | (MvG("left_t", 99.0) + 0.08 < t && t < MvG("left_t", 99.0) + 0.14 ? 1 : 0))),
                T("coyote_late", false, new Vec3(20.4f, 1.95f, 0), 1.6, t => (t > 0.2 ? new Vec2(1, 0) : Vec2.Zero,
                    16 | (MvG("left_t", 99.0) + 0.3 < t && t < MvG("left_t", 99.0) + 0.36 ? 1 : 0))),
                T("buffer", false, new Vec3(0, 0.95f, 2), 2.0, t => (Vec2.Zero, (t > 0.3 && t < 0.36) || (MvG("fall_t", 99.0) < t && t < MvG("fall_t", 99.0) + 0.06) ? 1 : 0)),
                T("edge_jump", false, new Vec3(21.12f, 1.9f, 0), 1.2, t => (Vec2.Zero, t > 0.25 && t < 0.31 ? 1 : 0)),
                T("ladder", true, new Vec3(25, 0.95f, -1.4f), 5.0, t => (Up(t).Item1, 0)),
                T("rope", true, new Vec3(30, 0.95f, 0.6f), 5.0, t => (Up(t).Item1, t > 0.3 && t < 0.9 ? 1 : 0)),
                T("rope_leap", true, new Vec3(30, 0.95f, 0.6f), 3.0, t => (t > 0.2 && t < 1.2 ? up : (t >= 1.2 ? new Vec2(0, 1) : Vec2.Zero),
                    (t > 0.3 && t < 0.9) || (t > 1.2 && t < 1.26) ? 1 : 0)),
                T("air_off", false, new Vec3(45, 0.95f, 2), 1.3, t => (t > 0.55 && t < 0.85 ? new Vec2(1, 0) : Vec2.Zero, t > 0.3 && t < 0.36 ? 1 : 0)),
                T("air_pk", true, new Vec3(45, 0.95f, 2), 1.3, t => (t > 0.55 && t < 0.85 ? new Vec2(1, 0) : Vec2.Zero, t > 0.3 && t < 0.9 ? 1 : 0)),
                T("wall_off", false, new Vec3(35, 0.95f, -1.7f), 2.5, t => (Up(t).Item1, t > 0.3 && t < 0.36 ? 1 : 0)),
                T("wall_pk", true, new Vec3(35, 0.95f, -1.7f), 2.5, t => (Up(t).Item1, t > 0.3 && t < 0.9 ? 1 : 0)),
                T("perch_land", true, new Vec3(40, 0.95f, 0.6f), 2.0, t => (t > 0.2 && t < 0.75 ? up : Vec2.Zero, t > 0.3 && t < 0.9 ? 1 : 0)),
            };
        }

        List<MoveTest>? _moveTests;

        void LabMovesTick(double dt)
        {
            var host = Host;
            if (host == null || host.Mover == null)
                return;
            R.LabSafe[1] = true;
            R.LavaY = -20.0;
            var tests = _moveTests ??= MovesTests();
            var st = host.PkStats;
            if (_mvI < 0 || _mvT > tests[_mvI].Secs)
            {
                if (_mvI >= 0)
                    MovesFinish(tests[_mvI].Name, host);
                _mvI++;
                _mvT = 0.0;
                _mv = new GdDict<string, double> { ["y0"] = 0.0, ["max_y"] = -99.0, ["jumps0"] = st.Jumps, ["mant0"] = st.Mantles };
                if (_mvI >= tests.Count)
                {
                    MovesReport();
                    return;
                }
                host.Parkour = tests[_mvI].Parkour;
                host.Mover.S.Parkour = host.Parkour;
                LabRespawn(host, tests[_mvI].Start);
                _mv["y0"] = tests[_mvI].Start.Y;
                Inp(1, Vec2.Zero, 0);
                return;
            }
            _mvT += dt;
            var T = tests[_mvI];
            var io = T.In(_mvT);
            Inp(1, io.M, io.B);
            var pos = host.Position;
            _mv["max_y"] = Math.Max(_mv["max_y"], pos.Y);
            bool g = OnGround(host);
            var v = host.Velocity;
            string n = T.Name;
            if (n.StartsWith("coyote", StringComparison.Ordinal) && !Mv("left_t") && pos.X > Rig.X + 21.0 + 0.4 && !g)
                _mv["left_t"] = _mvT;
            if (n == "buffer" && _mvT > 0.5 && !Mv("fall_t") && v.Y < -1.0f && pos.Y < _mv["y0"] + 0.5)
                _mv["fall_t"] = _mvT;
            if (n == "ladder" && !Mv("top_t") && pos.Y - 0.85 > 5.9 && g)
            {
                _mv["top_t"] = _mvT;
                _mv["stop"] = 1;
            }
            if (n.StartsWith("rope", StringComparison.Ordinal) && !Mv("top_t") && pos.Y - 0.85 > 4.4 && g)
            {
                _mv["top_t"] = _mvT;
                _mv["stop"] = 1;
            }
            if (n.StartsWith("coyote", StringComparison.Ordinal) && Mv("left_t") && st.Jumps > (int)_mv["jumps0"] && !Mv("jump_y"))
            {
                _mv["jump_y"] = pos.Y;
                if (pos.Y > 1.4)
                    _mv["air_jump"] = 1;
            }
            if (_mvT < 0.29)
                _mv["y0"] = pos.Y;
            if (n.StartsWith("air", StringComparison.Ordinal) && _mvT > 0.84 && !Mv("vx"))
                _mv["vx"] = v.X;
            if (n.StartsWith("wall", StringComparison.Ordinal) && _mvT > 0.4 && g && !Mv("down_t"))
                _mv["down_t"] = _mvT;
            if (n == "rope_leap" && _mvT > 1.3 && _mvT < 1.6)
                _mv["leap_v"] = Math.Max(MvG("leap_v", 0.0), v.Z);
            if (n.StartsWith("mantle", StringComparison.Ordinal) || n == "step_10" || n == "no_mantle_off")
                if (!Mv("on_t") && g && pos.Y - 0.85 > 0.8)
                {
                    _mv["on_t"] = _mvT;
                    _mv["stop"] = 1;
                }
        }

        static double R2(double x) => Math.Round(x, 2);

        void MovesFinish(string name, PlayerBody host)
        {
            double feet = host.Position.Y - 0.85;
            double rise = _mv["max_y"] - _mv["y0"];
            int jumps = host.PkStats.Jumps - (int)_mv["jumps0"];
            var r = new GdDict<string, object?>();
            switch (name)
            {
                case "jump_h": case "jump_h_pk":
                    r["rise_m"] = R2(rise); break;
                case "mantle_22": case "mantle_26": case "mantle_26_run": case "mantle_34": case "no_mantle_off": case "step_10":
                    r["on_top"] = Mv("on_t"); r["feet"] = R2(feet); r["t"] = R2(MvG("on_t", -1.0)); r["mantles"] = (long)(host.PkStats.Mantles - (int)_mv["mant0"]); break;
                case "coyote": case "coyote_late":
                    r["jumped"] = Mv("air_jump"); r["rise_after_edge"] = R2(rise); break;
                case "buffer":
                    r["jumps"] = (long)jumps; break;
                case "edge_jump":
                    r["jumped"] = jumps > 0; r["rise"] = R2(rise); break;
                case "ladder": case "rope": case "rope_leap":
                    r["top_t"] = R2(MvG("top_t", -1.0)); r["feet"] = R2(feet);
                    if (name == "rope_leap") r["leap_vz"] = R2(MvG("leap_v", 0.0));
                    break;
                case "air_off": case "air_pk":
                    r["vx"] = R2(MvG("vx", 0.0)); break;
                case "wall_off": case "wall_pk":
                    r["down_t"] = R2(MvG("down_t", 9.0)); r["rise"] = R2(rise); break;
                case "perch_land":
                    r["on_perch"] = feet > 1.3 && feet < 1.6; r["feet"] = R2(feet); break;
            }
            _mvRes[name] = r;
        }

        static double F(GdDict<string, object?> R, string t, string k) => GdVar.Float(((GdDict<string, object?>)R[t]!)[k]);
        static bool B(GdDict<string, object?> R, string t, string k) => ((GdDict<string, object?>)R[t]!)[k] is bool b && b;

        void MovesReport()
        {
            LabM.Clear();
            foreach (var kv in _mvRes)
                LabM[kv.Key] = kv.Value;
            var f = new List<string>();
            var Rs = _mvRes;
            double jh = F(Rs, "jump_h", "rise_m");
            if (jh < 1.2 || jh > 1.6) f.Add(GdFormat.F("jump height %.2f m", jh));
            double jp = F(Rs, "jump_h_pk", "rise_m");
            if (jp < 1.3 || jp > 1.65) f.Add(GdFormat.F("parkour jump height %.2f m (held)", jp));
            if (!B(Rs, "mantle_22", "on_top")) f.Add("no mantle onto a 2.2 m ledge");
            if (!B(Rs, "mantle_26", "on_top")) f.Add("no mantle onto a 2.6 m ledge");
            if (!B(Rs, "mantle_26_run", "on_top")) f.Add("no running mantle onto 2.6 m");
            if (B(Rs, "mantle_34", "on_top")) f.Add("mantled a 3.4 m wall (too high)");
            if (B(Rs, "no_mantle_off", "on_top")) f.Add("mantle without parkour");
            if (!B(Rs, "step_10", "on_top") || F(Rs, "step_10", "t") > 1.4) f.Add("walking into a 1 m box doesn't climb it within 1.4 s");
            if (!B(Rs, "coyote", "jumped")) f.Add("no coyote jump 0.08 s after the edge");
            if (B(Rs, "coyote_late", "jumped")) f.Add("a jump 0.3 s after the edge (coyote too long)");
            if (F(Rs, "buffer", "jumps") < 2) f.Add("a jump pressed just before landing was lost (buffer)");
            if (!B(Rs, "edge_jump", "jumped")) f.Add("can't jump standing on an edge");
            double lt = F(Rs, "ladder", "top_t");
            if (lt < 0.0 || lt > 4.0) f.Add(GdFormat.F("6 m ladder: top at %.2f s", lt));
            double rt = F(Rs, "rope", "top_t");
            if (rt < 0.0 || rt > 4.0) f.Add(GdFormat.F("rope: top at %.2f s", rt));
            if (F(Rs, "rope_leap", "leap_vz") < 2.5) f.Add("no leap off the rope");
            if (F(Rs, "air_off", "vx") < 4.5 || F(Rs, "air_pk", "vx") < 4.5)
                f.Add(GdFormat.F("weak air control (%.2f / %.2f m/s)", F(Rs, "air_off", "vx"), F(Rs, "air_pk", "vx")));
            foreach (var w in new[] { "wall_off", "wall_pk" })
            {
                if (F(Rs, w, "down_t") > 1.6) f.Add(w + ": sticks to the wall");
                if (F(Rs, w, "rise") < 0.9 * (w == "wall_pk" ? jp : jh)) f.Add(GdFormat.F("%s: a jump against a wall loses height (%.2f m)", w, F(Rs, w, "rise")));
            }
            if (!B(Rs, "perch_land", "on_perch")) f.Add("couldn't land on a 0.6 m perch");
            if (f.Count > 0) LabM["FAIL"] = string.Join("; ", f);
            Report();
        }

        // ------------------------------------------------------------------ lava_jump_feel (game.gd:4175-4337)

        int _jfI = -1;
        double _jfT;
        GdDict<string, double> _jf = new GdDict<string, double>();
        readonly GdDict<string, object?> _jfRes = new GdDict<string, object?>();
        const double SpeedWalk = 5.5;

        List<MoveTest> FeelTests()
        {
            var fwd = new Vec2(1, 0);
            const int J = 1, S = 16;
            MoveTest T(string n, double x, double s, Script f) => new MoveTest { Name = n, Parkour = true, Start = Rig + new Vec3((float)x, 0.95f, 10.0f), Secs = s, In = f };
            return new List<MoveTest>
            {
                T("stand_hold", -20.0, 2.0, t => (Vec2.Zero, t > 0.3 && t < 1.0 ? J : 0)),
                T("stand_tap", -20.0, 2.0, t => (Vec2.Zero, t > 0.3 && t < 0.35 ? J : 0)),
                T("walk_jump", -24.0, 3.0, t => (t < 2.2 ? fwd : Vec2.Zero, t > 1.2 && t < 1.8 ? J : 0)),
                T("sprint_jump", -24.0, 3.0, t => (t < 2.2 ? fwd : Vec2.Zero, S | (t > 1.2 && t < 1.8 ? J : 0))),
                T("sprint_let_go", -24.0, 3.5, t => (t < 1.2 ? fwd : Vec2.Zero, (t < 1.2 ? S : 0) | (t > 1.2 && t < 1.8 ? J : 0))),
                T("sprint_brake", -24.0, 3.0, t => (t < 1.25 ? fwd : -fwd, (t < 1.25 ? S : 0) | (t > 1.2 && t < 1.8 ? J : 0))),
                T("turnaround", -24.0, 2.5, t => (t < 1.2 ? fwd : -fwd, S)),
            };
        }

        List<MoveTest>? _feelTests;

        void LabFeelTick(double dt)
        {
            var host = Host;
            if (host == null || host.Mover == null)
                return;
            R.LabSafe[1] = true;
            R.LavaY = -20.0;
            var tests = _feelTests ??= FeelTests();
            if (_jfI < 0 || _jfT > tests[_jfI].Secs)
            {
                if (_jfI >= 0)
                    FeelFinish(tests[_jfI].Name);
                _jfI++;
                _jfT = 0.0;
                if (_jfI >= tests.Count)
                {
                    FeelReport();
                    return;
                }
                host.Parkour = true;
                host.Mover.S.Parkour = true;
                LabRespawn(host, tests[_jfI].Start);
                _jf = new GdDict<string, double> { ["jumps0"] = host.PkStats.Jumps, ["y0"] = tests[_jfI].Start.Y, ["max_y"] = -99.0 };
                Inp(1, Vec2.Zero, 0);
                return;
            }
            _jfT += dt;
            var T = tests[_jfI];
            var io = T.In(_jfT);
            Inp(1, io.M, io.B);
            var pos = host.Position;
            var v = host.Velocity;
            double hs = new Vec2(v.X, v.Z).Length();
            bool g = OnGround(host);
            _jf["tilt"] = 0.0;   // (a kinematic body never tilts)
            bool jumped = host.PkStats.Jumps > (int)_jf["jumps0"];
            if (!jumped)
            {
                _jf["y0"] = pos.Y;
                _jf["pre_hs"] = hs;
            }
            else if (!_jf.Has("off_t"))
            {
                _jf["off_t"] = _jfT;
                _jf["off_x"] = pos.X;
                _jf["off_hs"] = _jf.Get("pre_hs", hs);
            }
            if (jumped && !_jf.Has("land_t"))
            {
                _jf["max_y"] = Math.Max(_jf["max_y"], pos.Y);
                if (_jfT - _jf["off_t"] > 0.15)
                    _jf["min_air_hs"] = Math.Min(_jf.Get("min_air_hs", 99.0), hs);
                if (g && v.Y <= 0.1f && _jfT - _jf["off_t"] > 0.15)
                {
                    _jf["land_t"] = _jfT;
                    _jf["land_x"] = pos.X;
                    _jf["land_hs"] = hs;
                    _jf["land_vx"] = v.X;
                }
            }
            if (_jf.Has("land_t") && !_jf.Has("stop_x") && hs < 0.3)
            {
                _jf["stop_x"] = pos.X;
                _jf["stop_t"] = _jfT;
            }
            if (T.Name == "turnaround")
            {
                if (_jfT < 1.2)
                    _jf["top_vx"] = v.X;
                else if (!_jf.Has("back_t") && v.X < -SpeedWalk * 0.9)
                    _jf["back_t"] = _jfT - 1.2;
            }
        }

        void FeelFinish(string name)
        {
            var r = new GdDict<string, object?>();
            if (name == "turnaround")
            {
                r["top_vx"] = R2(_jf.Get("top_vx", 0.0));
                r["back_t"] = R2(_jf.Get("back_t", 9.0));
            }
            else
            {
                r["rise"] = R2(_jf["max_y"] - _jf["y0"]);
                r["air_t"] = R2(_jf.Get("land_t", 9.0) - _jf.Get("off_t", 0.0));
                r["off_hs"] = R2(_jf.Get("off_hs", 0.0));
                r["min_air_hs"] = R2(_jf.Get("min_air_hs", 0.0));
                r["land_hs"] = R2(_jf.Get("land_hs", 0.0));
                r["dist"] = R2(_jf.Get("land_x", 0.0) - _jf.Get("off_x", 0.0));
                r["slide"] = R2(_jf.Get("stop_x", 99.0) - _jf.Get("land_x", 0.0));
            }
            r["tilt_deg"] = 0.0;
            _jfRes[name] = r;
        }

        void FeelReport()
        {
            LabM.Clear();
            foreach (var kv in _jfRes)
                LabM[kv.Key] = kv.Value;
            var Rs = _jfRes;
            var f = new List<string>();
            double h = F(Rs, "stand_hold", "rise");
            if (h < 1.35 || h > 1.65) f.Add(GdFormat.F("full jump %.2f m (want 1.35-1.65: the tower's steps are built for ~1.4)", h));
            if (F(Rs, "stand_tap", "rise") > 0.6 * h) f.Add(GdFormat.F("a tap isn't a short hop (%.2f m vs %.2f m)", F(Rs, "stand_tap", "rise"), h));
            if (F(Rs, "stand_tap", "rise") < 0.25) f.Add(GdFormat.F("a tap barely leaves the ground (%.2f m)", F(Rs, "stand_tap", "rise")));
            if (F(Rs, "stand_hold", "air_t") > 1.0) f.Add(GdFormat.F("floaty: %.2f s in the air for a standing jump", F(Rs, "stand_hold", "air_t")));
            if (F(Rs, "sprint_jump", "land_hs") < 0.9 * F(Rs, "sprint_jump", "off_hs"))
                f.Add(GdFormat.F("sprint speed lost in the air (%.2f -> %.2f m/s)", F(Rs, "sprint_jump", "off_hs"), F(Rs, "sprint_jump", "land_hs")));
            if (F(Rs, "sprint_jump", "dist") < 1.25 * F(Rs, "walk_jump", "dist"))
                f.Add(GdFormat.F("a sprint jump doesn't go much further than a walking one (%.2f vs %.2f m)", F(Rs, "sprint_jump", "dist"), F(Rs, "walk_jump", "dist")));
            if (F(Rs, "sprint_jump", "rise") < h - 0.02) f.Add("a sprint jump is lower than a standing one");
            if (F(Rs, "sprint_let_go", "land_hs") < 0.75 * F(Rs, "sprint_let_go", "off_hs"))
                f.Add(GdFormat.F("no stick in the air brakes you hard (%.2f -> %.2f m/s)", F(Rs, "sprint_let_go", "off_hs"), F(Rs, "sprint_let_go", "land_hs")));
            if (F(Rs, "sprint_let_go", "slide") > 1.0) f.Add(GdFormat.F("slides %.2f m after landing", F(Rs, "sprint_let_go", "slide")));
            if (F(Rs, "sprint_brake", "dist") > 0.7 * F(Rs, "sprint_jump", "dist"))
                f.Add(GdFormat.F("pulling back in the air doesn't slow you (%.2f vs %.2f m)", F(Rs, "sprint_brake", "dist"), F(Rs, "sprint_jump", "dist")));
            if (F(Rs, "turnaround", "back_t") > 0.45) f.Add(GdFormat.F("slow turnaround on the ground (%.2f s)", F(Rs, "turnaround", "back_t")));
            if (f.Count > 0) LabM["FAIL"] = string.Join("; ", f);
            Report();
        }
    }
}
