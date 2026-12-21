using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Entities;
using C = SmuckoDome.Core.Feel.ClimbTable;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.FloorIsLava
{
    /// <summary>
    /// Card P4-FIL-26 (pk_lab.gd half): lava_pk_feel as written (pk_lab.gd:84-489): the host runs each climbing test on
    /// the pk rig while every tick is traced; each test's numbers come from its trace (_analyse), the same FAIL ranges
    /// (_report). The catch window is swept with the mover's own AirLedge (player.gd _air_ledge).
    /// </summary>
    public sealed partial class FloorIsLavaMode
    {
        const double PkDt = 1.0 / 60.0;

        sealed class PkRow
        {
            public double T, X, Y, Z, Vx, Vy, Vz, Hs, Kn;
            public bool G, Mant, Can;
            public int Clb = -1;
        }

        delegate (Vec2 M, int B) PkScript(double t, Dictionary<string, double> s, PlayerBody h);

        sealed class PkTest
        {
            public string Name = "";
            public Vec3 Start;
            public double Secs;
            public PkScript In = null!;
        }

        int _pkI = -1;
        double _pkT;
        Dictionary<string, double> _pkS = new Dictionary<string, double>();
        readonly List<PkRow> _pkTr = new List<PkRow>();
        readonly GdDict<string, object?> _pkRes = new GdDict<string, object?>();

        List<PkTest> PkTests()
        {
            var fwd = new Vec2(1, 0);
            var back = new Vec2(-1, 0);
            var side = new Vec2(0, 1);
            const int J = 1, S = 16;
            PkTest T(string n, Vec3 at, double secs, PkScript f) => new PkTest { Name = n, Start = at, Secs = secs, In = f };
            PkScript RunJump(float atX, bool sprint, double hold) => (t, s, h) =>
            {
                double x = h.Position.X - Rig.X;
                if (!s.ContainsKey("jt") && x > atX)
                    s["jt"] = t;
                int jb = s.ContainsKey("jt") && t < s["jt"] + hold ? J : 0;
                return (fwd, (sprint ? S : 0) | jb);
            };
            return new List<PkTest>
            {
                T("vault_walk", new Vec3(-5, 0.95f, ZVault), 2.2, (t, s, h) => (fwd, 0)),
                T("vault_sprint", new Vec3(-6, 0.95f, ZVault), 2.2, (t, s, h) => (fwd, S)),
                T("knee_walk", new Vec3(-5, 0.95f, ZKnee), 2.0, (t, s, h) => (fwd, 0)),
                T("step7_walk", new Vec3(-5, 0.95f, ZStep7), 2.0, (t, s, h) => (fwd, 0)),
                T("step7_push", new Vec3(-0.42f, 0.95f, ZStep7), 1.5, (t, s, h) =>
                {
                    if (t > 0.3 && !s.ContainsKey("jt"))
                        s["jt"] = 0.3;
                    return (t > 0.3 ? fwd * 0.5f : Vec2.Zero, 0);
                }),
                T("head_stand", new Vec3(-0.5f, 0.95f, ZHead), 1.6, (t, s, h) =>
                {
                    if (t > 0.3 && !s.ContainsKey("jt"))
                        s["jt"] = t;
                    return (t > 0.2 ? fwd : Vec2.Zero, t > 0.3 && t < 0.9 ? J : 0);
                }),
                T("head_run", new Vec3(-6, 0.95f, ZHead), 2.4, RunJump(-1.7f, false, 0.5)),
                T("l26_stand", new Vec3(-0.5f, 0.95f, ZL26), 1.8, (t, s, h) =>
                {
                    if (t > 0.3 && !s.ContainsKey("jt"))
                        s["jt"] = t;
                    return (t > 0.2 ? fwd : Vec2.Zero, t > 0.3 && t < 0.9 ? J : 0);
                }),
                T("l26_run", new Vec3(-7, 0.95f, ZL26), 2.6, RunJump(-1.8f, false, 0.6)),
                T("l26_sprint", new Vec3(-8, 0.95f, ZL26), 2.6, RunJump(-2.3f, true, 0.6)),
                T("l26_far", new Vec3(-8, 0.95f, ZL26), 2.6, RunJump(-3.15f, false, 0.6)),
                T("drop_land", new Vec3(-3, 3.95f, ZDrop), 2.0, (t, s, h) => (fwd, 0)),
                T("drop_turn", new Vec3(-3, 3.95f, ZDrop), 2.0, (t, s, h) =>
                {
                    bool g = OnGround(h);
                    if (!s.ContainsKey("air") && !g && h.Position.Y < 3.5f)
                        s["air"] = t;
                    if (s.ContainsKey("air") && !s.ContainsKey("touch") && g)
                        s["touch"] = t;
                    return (s.ContainsKey("touch") ? back : fwd, 0);
                }),
                T("climb", new Vec3(-1.2f, 0.95f, ZWall), 2.6, (t, s, h) => (fwd, 0)),
                T("climb_sprint", new Vec3(-1.2f, 0.95f, ZWall), 2.6, (t, s, h) => (fwd, S)),
                T("side", new Vec3(-1.2f, 0.95f, ZWall - 2.0f), 2.4, (t, s, h) => (t < 0.9 ? fwd : side, 0)),
                T("side_sprint", new Vec3(-1.2f, 0.95f, ZWall - 2.0f), 2.4, (t, s, h) => (t < 0.9 ? fwd : side, t >= 0.9 ? S : 0)),
                T("cj_up", new Vec3(-1.2f, 0.95f, ZWall), 3.2, (t, s, h) =>
                {
                    if (t >= 1.6 && !s.ContainsKey("jt"))
                        s["jt"] = t;
                    return (t < 1.0 || t >= 1.55 ? fwd : Vec2.Zero, t >= 1.6 && t < 1.9 ? J : 0);
                }),
                T("cj_away", new Vec3(-1.2f, 0.95f, ZWall), 3.2, (t, s, h) =>
                {
                    if (t >= 1.6 && !s.ContainsKey("jt"))
                        s["jt"] = t;
                    var mv = t < 1.0 ? fwd : (t < 1.55 ? Vec2.Zero : (t < 1.85 ? back : side));
                    return (mv, t >= 1.6 && t < 1.9 ? J : 0);
                }),
                T("cj_side", new Vec3(-1.2f, 0.95f, 55.5f), 3.2, (t, s, h) =>
                {
                    if (t >= 1.6 && !s.ContainsKey("jt"))
                        s["jt"] = t;
                    var mv = t < 1.0 ? fwd : (t < 1.55 ? Vec2.Zero : (t < 1.7 ? side : new Vec2(0.45f, 0.9f)));
                    return (mv, t >= 1.6 && t < 1.9 ? J : 0);
                }),
                T("no_34_sprint", new Vec3(10, 0.95f, 5), 2.6, (t, s, h) =>
                {
                    if (!s.ContainsKey("jt") && h.Position.Z - Rig.Z < -0.6f)
                        s["jt"] = t;
                    return (new Vec2(0, -1), S | (s.ContainsKey("jt") && t < s["jt"] + 0.6 ? J : 0));
                }),
                T("course", NetStart, 4.5, (t, s, h) =>
                {
                    double z = h.Position.Z - Rig.Z;
                    if (!s.ContainsKey("jt") && z < NetRope.Z + 1.5)
                        s["jt"] = t;
                    if (h.Position.Y - 0.85 > 4.3)
                        s["top"] = 1;
                    int bb = (z < NetRope.Z + 2.3 ? S : 0) | (s.ContainsKey("jt") && t < s["jt"] + 0.5 ? J : 0);
                    return (s.ContainsKey("top") ? Vec2.Zero : new Vec2(0, -1), s.ContainsKey("top") ? 0 : bb);
                }),
                T("catch_fall", new Vec3(-0.55f, 4.0f, ZL26), 1.2, (t, s, h) => (Vec2.Zero, 0)),
                T("catch_jump", new Vec3(-0.55f, 0.95f, ZL26), 1.2, (t, s, h) =>
                {
                    if (t > 0.3 && !s.ContainsKey("jt"))
                        s["jt"] = t;
                    return (Vec2.Zero, t > 0.3 && t < 0.9 ? J : 0);
                }),
                T("catch_late", new Vec3(-0.55f, 0.95f, ZL26), 1.2, (t, s, h) =>
                    (t > 0.2 && t < (s.TryGetValue("rel", out var r) ? r : 0.0) ? fwd : Vec2.Zero, t > 0.3 && t < 0.9 ? J : 0)),
            };
        }

        List<PkTest>? _pkTests;

        void PkFeelTick(double dt)
        {
            var host = Host;
            if (host == null || host.Mover == null)
                return;
            R.LabSafe[1] = true;
            R.LavaY = -20.0;
            var tests = _pkTests ??= PkTests();
            if (_pkI < 0 || _pkT > tests[_pkI].Secs)
            {
                if (_pkI >= 0)
                    _pkRes[tests[_pkI].Name] = PkAnalyse(tests[_pkI].Name, host);
                _pkI++;
                _pkT = 0.0;
                if (_pkI >= tests.Count)
                {
                    PkReport();
                    return;
                }
                var T0 = tests[_pkI];
                host.Parkour = true;
                host.Mover.S.Parkour = true;
                LabRespawn(host, Rig + T0.Start);
                host.Facing = new Vec3(1, 0, 0);
                host.Mover.Facing = host.Facing;
                _pkTr.Clear();
                _pkS = new Dictionary<string, double> { ["m0"] = host.PkStats.Mantles, ["j0"] = host.PkStats.Jumps, ["s0"] = host.PkStats.Steps };
                if (T0.Name == "catch_fall")
                    _pkRes["catch_reach"] = CatchSweep(host, Rig + T0.Start);
                if (T0.Name == "catch_late")
                {
                    var cj = _pkRes.Get("catch_jump", null) as GdDict<string, object?>;
                    _pkS["rel"] = (cj != null && cj.TryGetValue("open_t", out var ot) ? GdVar.Float(ot) : 0.5) - 0.06;
                }
                Inp(1, Vec2.Zero, 0);
                return;
            }
            var T = tests[_pkI];
            var io = T.In(_pkT, _pkS, host);
            Inp(1, io.M, io.B);
            _pkT += dt;
            var p = host.Position;
            var v = host.Velocity;
            var row = new PkRow
            {
                T = _pkT, X = p.X - Rig.X, Y = p.Y, Z = p.Z - Rig.Z, Vx = v.X, Vy = v.Y, Vz = v.Z, Hs = new Vec2(v.X, v.Z).Length(),
                G = OnGround(host), Mant = host.Mover.Mantling, Clb = host.Mover.S.Climb, Kn = host.Knocked,
            };
            if (T.Name.StartsWith("catch", StringComparison.Ordinal))
                row.Can = host.Mover.AirLedge(new Vec3(1, 0, 0)) != null;
            _pkTr.Add(row);
            if (Environment.GetEnvironmentVariable("PK_TRACE") == T.Name)
                UnityEngine.Debug.Log(GdFormat.F("PKTRACE %s t%.3f x%.3f y%.3f v(%.2f,%.2f) g%s mant%s push%.3f in(%.2f b%d)", T.Name, _pkT, row.X, row.Y, row.Vx, row.Vy,
                    row.G ? "Y" : "n", row.Mant ? "Y" : "n", host.Mover.S.PushT, (double)io.M.X, (long)io.B));
        }

        /// <summary>pk_lab.gd:236-260 _catch_sweep: the body put at (dx from the face, dy under the lip) beside the 2.6 m ledge.</summary>
        GdDict<string, object?> CatchSweep(PlayerBody host, Vec3 back)
        {
            var mv = host.Mover!;
            var keep = mv.S;
            double top = 2.6;
            float faceX = Rig.X;
            var dir = new Vec3(1, 0, 0);
            bool At(double dx, double dy)
            {
                mv.S.Pos = new Vec3((float)(faceX - dx), (float)(top - dy), Rig.Z + ZL26);
                return mv.AirLedge(dir) != null;
            }
            double fwdM = 0.0;
            for (double dx = 0.38; dx <= 1.6; dx += 0.05)
                if (At(dx, 0.4))
                    fwdM = dx;
            double up = -9.0, low = 9.0;
            for (double dy = -1.2; dy <= 1.6; dy += 0.05)
                if (At(0.45, dy))
                {
                    up = Math.Max(up, dy);
                    low = Math.Min(low, dy);
                }
            mv.S = keep;
            mv.S.Pos = back;
            return new GdDict<string, object?> { ["fwd_m"] = R2(fwdM), ["over_centre_max"] = R2(up), ["over_centre_min"] = R2(low) };
        }

        GdDict<string, object?> PkAnalyse(string name, PlayerBody host)
        {
            var r = new GdDict<string, object?>();
            var tr = _pkTr;
            if (tr.Count == 0)
                return r;
            int ms = -1, me = -1;
            for (int k = 0; k < tr.Count; k++)
            {
                if (ms < 0 && tr[k].Mant)
                    ms = k;
                else if (ms >= 0 && me < 0 && !tr[k].Mant)
                {
                    me = k;
                    break;
                }
            }
            var st = host.PkStats;
            r["mantles"] = (long)(st.Mantles - (int)_pkS["m0"]);
            r["steps"] = (long)(st.Steps - (int)_pkS["s0"]);
            bool hasJt = _pkS.TryGetValue("jt", out double jt);
            if (ms >= 0)
            {
                int e = me >= 0 ? me : tr.Count - 1;
                r["mantle_s"] = R2((e - ms) * PkDt);
                r["hs_in"] = R2(tr[Math.Max(ms - 1, 0)].Hs);
                double mn = 99.0;
                for (int k = ms; k <= e; k++)
                    mn = Math.Min(mn, tr[k].Hs);
                r["hs_min_in_mantle"] = R2(mn);
                r["hs_out"] = R2(tr[e].Hs);
                int a = Math.Min(e + 15, tr.Count - 1);
                r["hs_after"] = R2(tr[a].Hs);
                r["vx_after"] = R2(tr[a].Vx);
                r["rise"] = R2(tr[e].Y - tr[ms].Y);
                if (hasJt)
                    r["press_to_mantle_s"] = R2(tr[ms].T - jt);
            }
            var tops = new (string K, double H)[] { ("vault", 1.0), ("knee", 0.4), ("step7", 0.7), ("head", 1.8), ("l26", 2.6) };
            foreach (var (key, h) in tops)
            {
                if (!name.StartsWith(key, StringComparison.Ordinal))
                    continue;
                foreach (var row in tr)
                    if (row.G && row.Y - 0.85 > h - 0.1 && row.X > -0.1)
                    {
                        r["on_top_t"] = R2(row.T);
                        if (hasJt)
                            r["press_to_top_s"] = R2(row.T - jt);
                        break;
                    }
                r["on_top"] = r.Has("on_top_t");
                double t0 = -1.0, t1 = -1.0, v0 = 0.0;
                foreach (var row in tr)
                {
                    if (t0 < 0.0 && row.X >= -2.0)
                    {
                        t0 = row.T;
                        v0 = row.Hs;
                    }
                    if (t1 < 0.0 && row.X >= 1.5)
                        t1 = row.T;
                }
                if (t0 >= 0.0 && t1 >= 0.0 && v0 > 1.0 && !hasJt)
                {
                    r["lost_s"] = R2((t1 - t0) - 3.5 / v0);
                    double mn2 = 99.0;
                    foreach (var row in tr)
                        if (row.T >= t0 && row.T <= t1)
                            mn2 = Math.Min(mn2, row.Hs);
                    r["hs_min_crossing"] = R2(mn2);
                }
            }
            switch (name)
            {
                case "step7_push":
                    if (ms >= 0)
                        r["push_delay_s"] = R2(tr[ms].T - 0.3);
                    break;
                case "drop_land":
                case "drop_turn":
                {
                    bool air = false;
                    int tk = -1;
                    for (int k = 0; k < tr.Count; k++)
                    {
                        if (!tr[k].G && tr[k].Y < 3.7)
                            air = true;
                        else if (air && tr[k].G)
                        {
                            tk = k;
                            break;
                        }
                    }
                    if (tk >= 0)
                    {
                        r["hs_touch"] = R2(tr[tk].Hs);
                        double mn = 99.0, kn = 0.0;
                        for (int k = tk; k < Math.Min(tk + 12, tr.Count); k++)
                        {
                            mn = Math.Min(mn, tr[k].Hs);
                            kn = Math.Max(kn, tr[k].Kn);
                        }
                        r["hs_min_0_2s"] = R2(mn);
                        r["knocked"] = kn > 0.0;
                        if (name == "drop_turn")
                        {
                            double resp = -1.0, bk = -1.0;
                            for (int k = tk; k < tr.Count; k++)
                            {
                                if (resp < 0.0 && k > tk && tr[k].Vx < tr[k - 1].Vx - 0.05)
                                    resp = (k - tk) * PkDt;
                                if (bk < 0.0 && tr[k].Vx < -4.0)
                                    bk = (k - tk) * PkDt;
                            }
                            r["first_response_s"] = R2(resp);
                            r["to_back_4_s"] = R2(bk);
                        }
                    }
                    break;
                }
                case "climb":
                case "climb_sprint":
                {
                    var vs = new List<double>();
                    foreach (var row in tr)
                        if (row.Clb >= 0 && row.Y > 2.0 && row.Y < 6.5)
                            vs.Add(row.Vy);
                    vs.Sort();
                    r["climb_vy"] = R2(vs.Count > 0 ? vs[vs.Count / 2] : 0.0);
                    break;
                }
                case "side":
                case "side_sprint":
                {
                    var vs = new List<double>();
                    foreach (var row in tr)
                        if (row.Clb >= 0 && row.T > 1.1)
                            vs.Add(row.Vz);
                    vs.Sort();
                    r["side_vz"] = R2(vs.Count > 0 ? vs[vs.Count / 2] : 0.0);
                    break;
                }
                case "cj_up":
                case "cj_away":
                case "cj_side":
                {
                    int kj = -1;
                    double jtt = hasJt ? jt : 99.0;
                    for (int k = 0; k < tr.Count; k++)
                        if (tr[k].T >= jtt)
                        {
                            kj = k;
                            break;
                        }
                    if (kj < 0)
                        break;
                    double y0 = tr[kj].Y, x0 = tr[kj].X, z0 = tr[kj].Z;
                    int c0 = tr[kj].Clb;
                    double ymax = y0, xmin = x0, regrab = -1.0, land = -1.0, vzAir = 0.0;
                    bool other = false;
                    for (int k = kj + 1; k < tr.Count; k++)
                    {
                        var row = tr[k];
                        if (regrab < 0.0)
                            ymax = Math.Max(ymax, row.Y);
                        xmin = Math.Min(xmin, row.X);
                        if (regrab < 0.0 && row.Clb >= 0 && k > kj + 2)
                        {
                            regrab = row.T - tr[kj].T;
                            other = row.Clb != c0;
                            r["dz_at_grab"] = R2(row.Z - z0);
                            r["dy_at_grab"] = R2(row.Y - y0);
                        }
                        if (land < 0.0 && row.G && k > kj + 5)
                        {
                            land = row.T - tr[kj].T;
                            r["out_at_land"] = R2(x0 - row.X);
                        }
                        if (regrab < 0.0 && land < 0.0)
                            vzAir = Math.Max(vzAir, row.Vz);
                    }
                    r["rise"] = R2(ymax - y0);
                    r["regrab_s"] = R2(regrab);
                    r["grabbed_other"] = other;
                    r["max_out"] = R2(x0 - xmin);
                    r["land_s"] = R2(land);
                    r["air_vz"] = R2(vzAir);
                    break;
                }
                case "catch_fall":
                case "catch_jump":
                {
                    int n = 0;
                    double open = -1.0;
                    foreach (var row in tr)
                        if (row.Can)
                        {
                            n++;
                            if (open < 0.0)
                            {
                                open = row.T;
                                r["vy_open"] = R2(row.Vy);
                            }
                        }
                    r["window_s"] = R2(n * PkDt);
                    r["open_t"] = R2(open);
                    break;
                }
                case "course":
                    r["top"] = _pkS.ContainsKey("top");
                    r["climbs"] = (long)st.Climbs;
                    break;
                case "catch_late":
                    r["released_at"] = R2(_pkS.TryGetValue("rel", out var rel) ? rel : 0.0);
                    r["caught"] = GdVar.Int(r["mantles"]) > 0;
                    break;
            }
            return r;
        }

        void PkReport()
        {
            LabM.Clear();
            foreach (var kv in _pkRes)
                LabM[kv.Key] = kv.Value;
            var Rs = _pkRes;
            var f = new List<string>();
            double V(string k, string key, double d = -99.0) =>
                Rs.Get(k, null) is GdDict<string, object?> t && t.TryGetValue(key, out var v) && v != null ? GdVar.Float(v) : d;
            bool Bo(string k, string key) => Rs.Get(k, null) is GdDict<string, object?> t && t.TryGetValue(key, out var v) && v is bool b && b;
            void Want(string k, string key, double lo, double hi, string what)
            {
                if (!Rs.Has(k))
                    return;
                double v = V(k, key);
                if (v < lo || v > hi)
                    f.Add(GdFormat.F("%s: %s %.2f (want %.2f-%.2f)", k, what, v, lo, hi));
            }
            Want("vault_walk", "mantle_s", 0.05, 0.27, "waist-high vault takes");
            Want("vault_sprint", "mantle_s", 0.05, 0.27, "waist-high sprint vault takes");
            Want("vault_walk", "lost_s", -1.0, 0.15, "a walking vault costs (s)");
            Want("vault_sprint", "lost_s", -1.0, 0.15, "a sprint vault costs (s)");
            Want("vault_sprint", "hs_out", 6.5, 99.0, "out of a sprint vault at (m/s)");
            Want("knee_walk", "lost_s", -1.0, 0.08, "a knee-high step costs (s)");
            Want("knee_walk", "hs_min_crossing", 3.5, 99.0, "a knee-high step slows you to (m/s)");
            Want("step7_push", "push_delay_s", 0.0, 0.14, "push before a waist-high climb (s)");
            Want("head_stand", "mantle_s", 0.33, 0.47, "head-high pull-up takes");
            Want("head_run", "mantle_s", 0.15, 0.47, "running head-high mantle takes");
            Want("l26_stand", "mantle_s", 0.15, 0.47, "2.6 m pull-up takes");
            Want("l26_run", "hs_after", 4.5, 99.0, "out of a running 2.6 m mantle at (m/s)");
            Want("l26_sprint", "hs_after", 6.0, 99.0, "out of a sprinting 2.6 m mantle at (m/s)");
            Want("head_run", "hs_after", 4.5, 99.0, "out of a running head-high mantle at (m/s)");
            foreach (var k in new[] { "vault_walk", "vault_sprint", "head_run", "l26_run", "l26_sprint", "knee_walk", "step7_walk" })
                if (Rs.Has(k) && !Bo(k, "on_top"))
                    f.Add(k + ": never got on top");
            if (Rs.Has("no_34_sprint") && V("no_34_sprint", "mantles") > 0)
                f.Add("a sprint jump caught the 3.4 m wall (too high)");
            if (Rs.Has("course") && !Bo("course", "top"))
                f.Add("the net course (vault, rope, pull-up) doesn't get to the top on the host");
            if (Rs.Has("l26_far") && V("l26_far", "mantles") < 1)
                f.Add("a jump that reaches the 2.6 m wall coming down (lip at the chest) doesn't catch");
            if (Rs.Has("catch_late") && !Bo("catch_late", "caught"))
                f.Add(GdFormat.F("letting go of the stick %.2f s before the lip came into reach lost the catch (grace)", V("catch_jump", "open_t") - V("catch_late", "released_at")));
            double fwdM = V("catch_reach", "fwd_m", 0.0);
            if (fwdM < 0.9)
                f.Add(GdFormat.F("hands reach only %.2f m out", fwdM));
            if (V("catch_reach", "over_centre_max", 0.0) > 1.12)
                f.Add(GdFormat.F("hands reach %.2f m over the centre (a 3.4 m wall would be climbable)", V("catch_reach", "over_centre_max", 0.0)));
            Want("climb", "climb_vy", 3.2, 3.8, "climb speed (m/s)");
            Want("climb_sprint", "climb_vy", 4.6, 5.4, "sprint-climb speed (m/s)");
            Want("cj_up", "rise", 1.3, 1.8, "climb lunge rise (m)");
            if (Rs.Has("cj_up") && V("cj_up", "regrab_s") < 0.0)
                f.Add("a lunge up doesn't catch the climb again");
            Want("cj_away", "max_out", 1.0, 99.0, "wall leap out (m)");
            Want("cj_away", "air_vz", 2.0, 99.0, "air control after a wall leap (m/s sideways)");
            if (Rs.Has("cj_side") && !Bo("cj_side", "grabbed_other"))
                f.Add("a side leap doesn't cross the 2 m gap to the next wall");
            Want("drop_land", "hs_min_0_2s", 4.5, 99.0, "speed right after a 3 m drop landing (m/s)");
            Want("drop_turn", "first_response_s", 0.0, 0.034, "first response to the stick after landing (s)");
            foreach (var k in new[] { "drop_land", "drop_turn" })
                if (Rs.Has(k) && Bo(k, "knocked"))
                    f.Add(k + ": knocked down by the landing");
            if (f.Count > 0) LabM["FAIL"] = string.Join("; ", f);
            Report();
        }
    }
}
