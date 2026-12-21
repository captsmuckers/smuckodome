using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Modes.GrandmasNap;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Entities;
using R = SmuckoDome.Core.Modes.GrandmasNap.NapRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.GrandmasNap
{
    /// <summary>
    /// game.gd:1718-1978, 2298-2369 the labs (cards P4-GN-12..14): _lab_drive (scripted inputs, after the bots and before
    /// Grandma's inputs are read), _lab_measure, _lab_round_end, and gn_rules. Core NapRules has no lab hooks, so what
    /// GDScript counted inside _bust / _noise / _crash / _startle is read here from the rules' calls and state: busts from
    /// the Busted counts (who, when), pings from the _c_ping sends (the kid nearest the noise, its kind from the ping text),
    /// crashes from the noisy props' crash times, startles from the _c_startle sends.
    /// </summary>
    public sealed partial class GrandmasNapMode
    {
        public readonly GdDict<string, object?> LabM = new GdDict<string, object?>();
        public bool LabDone;
        readonly List<(int Pid, double T)> _busts = new List<(int, double)>();
        readonly GdDict<int, int> _bustSeen = new GdDict<int, int>();
        readonly GdDict<int, double> _crashSeen = new GdDict<int, double>();
        readonly List<double> _deliv = new List<double>();
        int _delivSeen;
        double _lastYaw = double.NaN;

        double Ts => RoundTime - RoundLeft;
        static InputFrame Fr(Vec2 m, int b, Vec3 a) => new InputFrame { Move = m, Raw = m, Held = (Buttons)b, Aim = a, CamOrigin = GdVec.Inf };
        static readonly InputFrame Still = Fr(Vec2.Zero, 0, new Vec3(0, 0, -1));
        PlayerBody? Bot(int k) => PlayerOf(900 + k);
        void Place(int k, Vec3 pos) { if (Bot(k) is PlayerBody b) Respawn(b, pos); }
        static Vec3 CatchU() => Vec3.Normalize(new Vec3(-2.6f, 0, -2.7f));   // from Grandma's seat through the grandfather clock
        void Report() => LabDone = true;

        /// <summary>game.gd:1732-1823 _lab_drive</summary>
        void LabDrive(double dt)
        {
            if (!Lab.StartsWith("gn_", StringComparison.Ordinal))
                return;
            double ts = Phase == RoundPhase.Play ? Ts : -1.0;
            var inp = Game.Inputs;
            switch (Lab)
            {
                case "gn_rules":
                    inp[1] = Still;
                    for (int k = 0; k < 2; k++) inp[900 + k] = Still;
                    break;
                case "gn_seat":
                {
                    double yaw = ts > 0.5 ? GdMath.Clamp(ts - 0.5, 0.0, 1.0) * Math.PI : 0.0;
                    int b = ts > 2.0 && ts < 3.0 ? 2 : 0;
                    foreach (var (at, bit) in new[] { (4.5, 8), (5.5, 4), (7.5, 1), (8.2, 8) })
                        if (ts >= at && ts < at + 0.05)
                            b |= bit;
                    inp[1] = Fr(new Vec2(1, 0), b | 16, R.Fwd(yaw));
                    break;
                }
                case "gn_catch":
                {
                    int b = ts >= 4.5 && ts < 4.55 ? 8 : 0;
                    inp[1] = Fr(Vec2.Zero, b, R.Fwd(GdMath.DegToRad(30.0)));
                    for (int k = 0; k < 4; k++) inp[900 + k] = Still;
                    if (ts < 0.0)
                        return;
                    if (!LabM.Has("_placed"))
                    {
                        LabM["_placed"] = true;
                        Place(0, new Vec3(-1.3f, 1.0f, -3.7f));
                        Place(1, new Vec3(-1.3f, 1.0f, -5.0f));
                        Place(2, new Vec3(0, 0, -1.5f) + CatchU() * 4.6f + Vec3.UnitY);
                        Place(3, new Vec3(-1.3f, 1.0f, -5.8f));
                    }
                    if (ts >= 4.6 && ts < 6.0)
                        inp[900] = Fr(new Vec2(0.3f, 0), 0, Vec3.UnitX);
                    if (ts >= 4.3 && ts < 7.5)
                    {
                        var c = Bot(2);
                        var d = c != null ? c.Position - new Vec3(0, 0, -1.5f) : Vec3.Zero;
                        double dist = new Vec2(d.X, d.Z).Length();
                        float outv = GdVar.Int(LabM.Get("_c_dir", 1L)) == 1 ? 1f : -1f;
                        if (dist > 4.95) LabM["_c_dir"] = -1L;
                        else if (dist < 4.6) LabM["_c_dir"] = 1L;
                        var u = CatchU();
                        inp[902] = Fr(new Vec2(u.X, u.Z) * 0.25f * outv, 0, u);
                    }
                    inp[903] = Fr(Vec2.Zero, ts >= 6.5 && ts < 6.55 ? 4 : 0, Vec3.UnitZ);
                    break;
                }
                case "gn_noise":
                {
                    inp[1] = Fr(Vec2.Zero, 0, new Vec3(0, 0, -1));
                    for (int k = 0; k < 3; k++) inp[900 + k] = Still;
                    if (ts < 0.0)
                        return;
                    if (!LabM.Has("_placed"))
                    {
                        LabM["_placed"] = true;
                        Place(0, new Vec3(-7.0f, 1.0f, 2.5f));
                        Place(1, new Vec3(-8.0f, 1.0f, -2.0f));
                        Place(2, new Vec3(-1.6f, 1.0f, -3.4f));
                    }
                    if (ts >= 4.5 && ts < 6.5)
                        inp[900] = Fr(new Vec2(1, 0), 16, Vec3.UnitX);
                    var sp = R.SilentPath(S.PathRows);
                    if (ts >= 6.8 && !LabM.Has("_f_start"))
                    {
                        LabM["_f_start"] = true;
                        LabM["_f_i"] = 0L;
                        Place(1, new Vec3((float)R.HallX0 - 0.6f, 1.0f, sp[0].Z));
                    }
                    if (LabM.Has("_f_start"))
                    {
                        int fi = (int)GdVar.Int(LabM["_f_i"]);
                        var f = Bot(1);
                        if (fi < sp.Count && f != null)
                        {
                            var to = new Vec2(sp[fi].X - f.Position.X, sp[fi].Z - f.Position.Z);
                            if (to.Length() < 0.25f)
                                LabM["_f_i"] = (long)(fi + 1);
                            var n = to.Length() > 1e-6f ? Vec2.Normalize(to) : Vec2.Zero;
                            inp[901] = Fr(n * 0.35f, 0, new Vec3(n.X, 0, n.Y));
                        }
                        else
                            LabM["_f_done"] = true;
                    }
                    if (ts >= 9.0 && ts < 9.6)
                        inp[902] = Fr(new Vec2(0, 1), 16, Vec3.UnitZ);
                    break;
                }
                case "gn_run":
                    inp[1] = Fr(Vec2.Zero, 0, new Vec3(0, 0, -1));
                    if (S.Bs.TryGetValue(900, out var br))
                        br.Route = RoundN == 1 ? 0 : 1;
                    break;
                case "gn_win":
                    inp[1] = Fr(Vec2.Zero, 0, new Vec3(0, 0, -1));
                    if (RoundN >= 2)
                        for (int k = 0; k < 3; k++) inp[900 + k] = Still;
                    break;
            }
        }

        void LabSwivel(NapIt it, double dt)
        {
            if (!double.IsNaN(_lastYaw))
            {
                double step = Math.Abs(GdMath.Wrapf(it.Yaw - _lastYaw, -Math.PI, Math.PI));
                LabM["swivel_degps"] = Math.Round(Math.Max(GdVar.Float(LabM.Get("swivel_degps", 0.0)), GdMath.RadToDeg(step) / Math.Max(dt, 0.001)), 1);
            }
            _lastYaw = it.Yaw;
        }

        /// <summary>What the GDScript counted inside _noise / _startle, read off the calls.</summary>
        void OnLabCall(NapCall c)
        {
            if (!Lab.StartsWith("gn_", StringComparison.Ordinal) || c.Kind != NapCallKind.Send || c.Args == null)
                return;
            if (c.Text == "_c_startle")
                LabM["startled"] = GdVar.Int(LabM.Get("startled", 0L)) + 1;
            else if (c.Text == "_c_ping")
            {
                string text = (string)c.Args[0];
                var pos = (Vec3)c.Args[1];
                string kind = "?";
                foreach (var kv in R.NoiseDefs)
                    if (kv.Value.Ping == text) { kind = kv.Key; break; }
                int src = 0;
                float bd = 0.8f;
                foreach (var b in R.Raiders(S, _r))
                {
                    float d = new Vec2(b.Pos.X - pos.X, b.Pos.Z - pos.Z).Length();
                    if (d < bd) { bd = d; src = b.Pid; }
                }
                string key = GdFormat.F("_heard_%d_%s", (long)src, kind);
                LabM[key] = GdVar.Int(LabM.Get(key, 0L)) + 1;
            }
        }

        /// <summary>game.gd:1828-1906 _lab_measure (+ the busts / crashes / deliveries the GDScript logged as they happened).</summary>
        void LabMeasure(double dt)
        {
            if (!Lab.StartsWith("gn_", StringComparison.Ordinal) || LabDone)
                return;
            double ts = Ts;
            foreach (var kv in S.Busted)
                if (kv.Value > _bustSeen.Get(kv.Key, 0))
                {
                    for (int k = _bustSeen.Get(kv.Key, 0); k < kv.Value; k++)
                        _busts.Add((kv.Key, ts));
                    _bustSeen[kv.Key] = kv.Value;
                }
            foreach (var kv in S.Noisy)
                if (kv.Value.CrashT > _crashSeen.Get(kv.Key, -10.0))
                {
                    _crashSeen[kv.Key] = kv.Value.CrashT;
                    if (kv.Value.CrashT >= 0.0)
                    {
                        LabM["crash"] = GdVar.Int(LabM.Get("crash", 0L)) + 1;
                        if (!LabM.Has("_crash_t") && S.Props.TryGetValue(kv.Key, out var cp))
                        {
                            LabM["_crash_t"] = ts;
                            LabM["_crash_pos"] = cp.Pos;
                        }
                    }
                }
            int dsum = 0;
            foreach (var v in S.Delivered.Values()) dsum += v;
            for (; _delivSeen < dsum; _delivSeen++)
                _deliv.Add(ts);
            switch (Lab)
            {
                case "gn_rules":
                    LabRules(ts);
                    break;
                case "gn_seat":
                {
                    if (!S.It.TryGetValue(1, out var s) || PlayerOf(1) is not PlayerBody p || !Recliners.TryGetValue(1, out var v))
                        return;
                    double drift = Math.Max(Vec3.Distance(v.Position, s.Seat), new Vec2(p.Position.X - s.Seat.X, p.Position.Z - s.Seat.Z).Length());
                    LabM["drift_m"] = Math.Round(Math.Max(GdVar.Float(LabM.Get("drift_m", 0.0)), drift), 2);
                    if (p.Vehicle != v) LabM["ejected"] = true;
                    if (s.St == "look") LabM["looked"] = true;
                    if (s.St == "snort") LabM["snorted"] = true;
                    if (ts >= 9.0)
                    {
                        LabM["seated"] = p.Vehicle == v;
                        bool ok = GdVar.Float(LabM["drift_m"]) < 0.15 && GdVar.Float(LabM.Get("swivel_degps", 0.0)) <= 155.0 && p.Vehicle == v
                            && !LabM.Has("ejected") && LabM.Has("looked");
                        LabM["result"] = ok ? "ok" : "FAIL";
                        Report();
                    }
                    break;
                }
                case "gn_catch":
                    if (ts >= 8.5)
                    {
                        int cm = 0, cs = 0, ch = 0;
                        bool bs = false;
                        foreach (var (pid, t) in _busts)
                            switch (pid)
                            {
                                case 900: cm++; break;
                                case 901: if (t < 6.5) cs++; else bs = true; break;
                                case 902: ch++; break;
                            }
                        LabM["caught_moving"] = (long)cm;
                        LabM["caught_still"] = (long)cs;
                        LabM["caught_hidden"] = (long)ch;
                        LabM["slapped_busted"] = bs;
                        LabM["snitch"] = (long)S.Snitch.Get(903, 0);
                        bool ok = cm == 1 && cs == 0 && ch == 0 && !bs && S.Snitch.Get(903, 0) == 0;
                        LabM["result"] = ok ? "ok" : "FAIL";
                        Report();
                    }
                    break;
                case "gn_noise":
                    if (LabM.Has("_crash_t") && !LabM.Has("turn_err_deg") && ts >= GdVar.Float(LabM["_crash_t"]) + 0.6 && S.It.TryGetValue(1, out var it))
                    {
                        var to = (Vec3)LabM["_crash_pos"]! - it.Seat;
                        LabM["turn_err_deg"] = Math.Round(Math.Abs(GdMath.RadToDeg(GdMath.Wrapf(R.YawOf(to) - it.Yaw, -Math.PI, Math.PI))), 1);
                    }
                    if ((LabM.Has("_f_done") && ts >= 12.0) || ts >= 25.0)
                    {
                        long silent = 0;
                        foreach (var kv in LabM)
                            if (kv.Key.StartsWith("_heard_901_", StringComparison.Ordinal))
                                silent += GdVar.Int(kv.Value);
                        LabM["pings_sprint"] = GdVar.Int(LabM.Get("_heard_900_step", 0L));
                        LabM["pings_silent"] = silent;
                        LabM["f_path_done"] = LabM.Has("_f_done");
                        LabM["crash"] = GdVar.Int(LabM.Get("crash", 0L));
                        LabM["startled"] = GdVar.Int(LabM.Get("startled", 0L));
                        double te = GdVar.Float(LabM.Get("turn_err_deg", 999.0));
                        bool ok = GdVar.Int(LabM["pings_sprint"]) >= 2 && silent == 0 && LabM.Has("_f_done") && GdVar.Int(LabM["crash"]) == 1
                            && GdVar.Int(LabM["startled"]) == 1 && te <= 20.0;
                        LabM["result"] = ok ? "ok" : "FAIL";
                        Report();
                    }
                    break;
            }
        }

        /// <summary>game.gd:1908-1975 _lab_round_end (gn_run, gn_win, gn_scale, gn_bots).</summary>
        void LabRoundEnd(List<int> winners)
        {
            if (!Lab.StartsWith("gn_", StringComparison.Ordinal) || LabDone)
                return;
            string who = winners.Count == 0 ? "none" : IsIt(winners[0]) ? "it" : "crowd";
            switch (Lab)
            {
                case "gn_run":
                {
                    string key = RoundN == 1 ? "living" : "hallway";
                    LabM["cookies_round_" + key] = (long)_deliv.Count;
                    LabM["trip_s_" + key] = _deliv.Count > 0 ? Math.Round(_deliv[0], 1) : -1.0;
                    LabM["avg_s_" + key] = _deliv.Count > 0 ? Math.Round(_deliv[_deliv.Count - 1] / _deliv.Count, 1) : -1.0;
                    _deliv.Clear();
                    if (RoundN >= 2)
                    {
                        LabM["result"] = GdVar.Int(LabM.Get("cookies_round_living", 0L)) >= 1 && GdVar.Int(LabM.Get("cookies_round_hallway", 0L)) >= 1 ? "ok" : "FAIL";
                        Report();
                    }
                    break;
                }
                case "gn_win":
                    LabM[GdFormat.F("r%d_winner", (long)RoundN)] = who;
                    LabM[GdFormat.F("r%d_t", (long)RoundN)] = Math.Round(Ts, 1);
                    LabM[GdFormat.F("r%d_cookies", (long)RoundN)] = (long)S.CookiesN;
                    if (RoundN >= 2)
                    {
                        bool ok = (string?)LabM.Get("r1_winner", "") == "crowd" && GdVar.Float(LabM.Get("r1_t", 999.0)) < RoundTime && (string?)LabM.Get("r2_winner", "") == "it";
                        LabM["result"] = ok ? "ok" : "FAIL";
                        Report();
                    }
                    break;
                case "gn_scale":
                {
                    int nRec = 0;
                    foreach (var v in Recliners.Values()) if (v.Valid) nRec++;
                    var pings = new List<object?>();
                    int pmin = int.MaxValue;
                    foreach (var kv in S.It) { pings.Add((long)kv.Value.Pings); pmin = Math.Min(pmin, kv.Value.Pings); }
                    LabM["its"] = (long)Rounds.Its.Count;
                    LabM["recliners"] = (long)nRec;
                    LabM["target"] = (long)S.Target;
                    LabM["players"] = (long)Everyone().Count;
                    LabM["pings"] = pings;
                    LabM["cookies"] = (long)S.CookiesN;
                    LabM["busts"] = (long)S.TotBusts;
                    LabM["winner"] = who;
                    LabM["t"] = Math.Round(Ts, 1);
                    bool ok = Rounds.Its.Count == 2 && nRec == 2 && S.Target == R.TargetFor(10, 2) && pings.Count == 2 && pmin > 0 && Ts <= RoundTime + 3.0;
                    LabM["result"] = ok ? "ok" : "FAIL";
                    Report();
                    break;
                }
                case "gn_bots":
                    LabM["players"] = (long)Everyone().Count;
                    LabM["target"] = (long)S.Target;
                    LabM[GdFormat.F("r%d", (long)RoundN)] = GdFormat.F("%s %d/%d cookies, %d s", who, (long)S.CookiesN, (long)S.Target, (long)Ts);
                    LabM["kid_rounds"] = GdVar.Int(LabM.Get("kid_rounds", 0L)) + (who == "crowd" ? 1 : 0);
                    LabM["grandma_rounds"] = GdVar.Int(LabM.Get("grandma_rounds", 0L)) + (who == "it" ? 1 : 0);
                    if (RoundN >= RoundCount())
                    {
                        LabM["cookies"] = (long)S.TotCookies;
                        LabM["busts"] = (long)S.TotBusts;
                        LabM["result"] = S.TotCookies >= 3 && S.TotBusts >= 1 ? "ok" : "FAIL";
                        Report();
                    }
                    break;
            }
        }

        /// <summary>game.gd:2298-2369 _lab_rules: the target formula; Grandma looks straight at kid 1 (where gn_catch's kid
        /// stands in plain view) with kid 0 in cane reach: the cane knocks kid 0 without busting, a caned kid isn't seen
        /// moving, a kid in bed isn't seen, a kid up and moving is; jar 2 opens; the card's sight range; the wedge's length.</summary>
        void LabRules(double ts)
        {
            if (!S.It.TryGetValue(1, out var s) || ts < 1.0 || LabM.Has("result"))
                return;
            var at1 = new Vec3(-1.3f, 1.0f, -3.7f);
            if (!LabM.Has("_a"))
            {
                LabM["_a"] = true;
                var tg = new List<object?> { (long)R.TargetFor(1, 1), (long)R.TargetFor(2, 1), (long)R.TargetFor(5, 1), (long)R.TargetFor(10, 2), (long)R.TargetFor(14, 2) };
                LabM["targets"] = tg;
                if (string.Join(",", tg) != "3,4,6,8,8")
                    LabM["_bad_t"] = true;
                var d = at1 - s.Seat;
                s.Yaw = Math.Atan2(-d.X, -d.Z);
                var fwd = R.Fwd(s.Yaw);
                if (Bot(0) is PlayerBody k0) Respawn(k0, s.Seat + fwd * 1.4f + new Vec3(0.5f, 0.6f, 0));
                if (Bot(1) is PlayerBody k1) Respawn(k1, at1);
                LabM["_t0"] = ts;
                return;
            }
            if (!LabM.Has("_b") && ts - GdVar.Float(LabM["_t0"]) > 0.5)
            {
                LabM["_b"] = true;
                var ro = Sync();
                int kid0 = 900, kid1 = 901;
                var to1 = at1 - s.Seat;
                s.Yaw = Math.Atan2(-to1.X, -to1.Z);
                s.St = "look";
                R.Cane(S, ro, 1, s, _ev);
                Apply();
                LabM["cane_knocked"] = ro.Bodies.TryGetValue(kid0, out var b0) && b0.Knocked > 0.0;
                LabM["cane_busted"] = (long)S.Busted.Get(kid0, 0);
                var seen = new GdDict<int, int>();
                R.See(S, ro, 1, s, 1.0 / 60.0, seen, Clear);
                LabM["caned_seen"] = seen.Has(kid0);
                var rs = R.Rsd(S, kid1);
                rs.BedUntil = _now + 2.0;
                if (ro.Bodies.TryGetValue(kid1, out var b1)) b1.Vel = new Vec3(3, 0, 0);
                seen = new GdDict<int, int>();
                R.See(S, ro, 1, s, 1.0 / 60.0, seen, Clear);
                LabM["in_bed_seen"] = seen.Has(kid1);
                rs.BedUntil = -1.0;
                S.Shoved.Remove(kid1);
                if (b1 != null) b1.Vel = new Vec3(3, 0, 0);
                seen = new GdDict<int, int>();
                R.See(S, ro, 1, s, 1.0 / 60.0, seen, Clear);
                LabM["up_moving_seen"] = seen.Has(kid1);
                LabM["jar2_open"] = S.Jar2 >= 0 && R.NearJar(S, R.Jar2Pos + new Vec3(0.5f, 0, 0)) == R.Jar2Pos;
                LabM["card_sight"] = string.Join(" ", MetaTable.Card.How).Contains(GdFormat.F("(%d m)", (long)R.SightRange));
                return;
            }
            if (LabM.Has("_b") && ts - GdVar.Float(LabM["_t0"]) > 1.5)
            {
                LabM["wedge_m"] = Math.Round(WedgeLength, 1);
                var bad = new List<string>();
                if (LabM.Has("_bad_t")) bad.Add("target formula");
                if (!(bool)LabM["cane_knocked"]! || GdVar.Int(LabM["cane_busted"]) != 0 || (bool)LabM["caned_seen"]!) bad.Add("cane");
                if ((bool)LabM["in_bed_seen"]! || !(bool)LabM["up_moving_seen"]!) bad.Add("bed sight");
                if (!(bool)LabM["jar2_open"]!) bad.Add("jar 2");
                if (Math.Abs(WedgeLength - R.SightRange) > 0.6) bad.Add("wedge length");
                if (!(bool)LabM["card_sight"]!) bad.Add("card");
                foreach (var k in new[] { "_a", "_b", "_t0", "_bad_t" }) LabM.Remove(k);
                LabM["result"] = bad.Count == 0 ? "ok" : "FAIL: " + string.Join(", ", bad);
                Report();
            }
        }
    }
}
