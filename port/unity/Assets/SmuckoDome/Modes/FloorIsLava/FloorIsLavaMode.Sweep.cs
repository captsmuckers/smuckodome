using System;
using System.Collections.Generic;
using System.Diagnostics;
using SmuckoDome.Core.FloorIsLava;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;
using LB = SmuckoDome.Core.FloorIsLava.LavaBuild;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.FloorIsLava
{
    /// <summary>
    /// Card P4-FIL-21 (the rest): game.gd:4596-4851 lava_procgen part 1, the generator sweep (part 2 is lava_routes on the
    /// tower this run built): the generator and the validator on FIL_SWEEP_N seeds (default 40): first-try rates, mean
    /// attempts, rerolls by reason, classic fallbacks, the fewest moves per floor, hatch layout variety, determinism
    /// (seeds generated twice give the same layout hash), the validator on the floors as float32 colliders would hold
    /// them, and on the colliders this run really built. All Core (LavaProcgen); nothing is built. Not ported: the
    /// hand-made piece library report (pieces_retired / pieces_never: USE_LIB is off, the library isn't in Core).
    /// </summary>
    public sealed partial class FloorIsLavaMode
    {
        public readonly GdDict<string, object?> SweepM = new GdDict<string, object?>();

        /// <summary>game.gd:4807-4821 _as_built: a reach input as float32 colliders at floor height B hold it.</summary>
        static LavaReachInput AsBuilt(LavaReachInput inp, double B)
        {
            double Y32(double y) => (double)(float)(y + B) - B;
            Rect2 R32(Rect2 r) => new Rect2((float)r.Position.X, (float)r.Position.Y, (float)(r.End.X) - (float)r.Position.X, (float)r.End.Y - (float)r.Position.Y);
            var o = new LavaReachInput();
            foreach (var x in inp.S)
                o.S.Add(new ReachSurface { R = R32(x.R), Y = Y32(x.Y), Y0 = Y32(x.Y0) });
            o.Way.AddRange(inp.Way);
            foreach (var x in inp.C)
                o.C.Add(new ReachClimb { R = R32(x.R), Y0 = Y32(x.Y0), Y1 = Y32(x.Y1) });
            foreach (var x in inp.G)
                o.G.Add(new ReachGoal { R = R32(x.R), Y = Y32(x.Y) });
            return o;
        }

        /// <summary>game.gd:4833-4851 _reach_input_built: from what was built on floor k (fixtures, climb volumes,
        /// hatches), y local.</summary>
        LavaReachInput ReachInputBuilt(int k)
        {
            double B = LB.B(k);
            var o = new LavaReachInput();
            o.S.Add(new ReachSurface { R = new Rect2((float)-LB.HX, (float)-LB.HZ, (float)(LB.HX * 2.0), (float)(LB.HZ * 2.0)), Y = 0.0, Y0 = -0.3 });
            foreach (var f in Tower.Fixtures)
                if (f.K == k)
                    o.S.Add(new ReachSurface { R = new Rect2(f.P.X - f.S.X * 0.5f, f.P.Z - f.S.Z * 0.5f, f.S.X, f.S.Z), Y = f.P.Y - B, Y0 = f.P.Y - B - f.S.Y });
            foreach (var c in Tower.Climbs)
                if (c.K == k)
                    o.C.Add(new ReachClimb { R = new Rect2(c.Box.Position.X, c.Box.Position.Z, c.Box.Size.X, c.Box.Size.Z), Y0 = c.Box.Position.Y - B, Y1 = c.Box.End.Y - B });
            foreach (var h in Tower.Holes[k])
                o.G.Add(new ReachGoal { R = LavaProcgen.HoleRect(h), Y = LB.FH });
            foreach (var _ in o.S)
                o.Way.Add(false);   // (built colliders carry no "way" flag: Godot's x.get("way", false))
            return o;
        }

        /// <summary>Godot snappedf (floor(v / step + 0.5) * step), rounded to the step's decimals for printing.</summary>
        static double SnapG(double v, double step) => Math.Round(Math.Floor(v / step + 0.5) * step, step < 0.05 ? 2 : 1);

        /// <summary>game.gd:4603-4780 _sweep.</summary>
        void Sweep()
        {
            var env = Environment.GetEnvironmentVariable("FIL_SWEEP_N");
            int n = int.TryParse(env, out var en) ? en : 40;
            int NF = LB.NF;
            var gen = new LavaProcgen(LavaProcgen.GameHoles());
            var sw = Stopwatch.StartNew();
            var first = new int[NF];
            var atts = new int[NF];
            var fb = new long[NF];
            var mvMin = new int[NF];
            var mvSum = new int[NF];
            var tsSum = new double[NF];
            var tfSum = new double[NF];
            var hmin = new int[NF];
            var shapes = new HashSet<string>[NF];
            for (int k = 0; k < NF; k++)
            {
                hmin[k] = 99;
                shapes[k] = new HashSet<string>();
            }
            var why = new GdDict<string, int>();
            var pieces = new GdDict<string, int>();
            var orders = new HashSet<string>();
            int badOrder = 0;
            var nondet = new List<long>();
            var f32Bad = new List<string>();
            long slowMs = 0;
            for (int i = 0; i < n; i++)
            {
                long s = int.TryParse(Environment.GetEnvironmentVariable("FIL_SWEEP_FROM"), out var from) ? from + i : 1000 + i * 7919;
                var t1 = sw.ElapsedMilliseconds;
                var L = gen.Generate(s);
                slowMs = Math.Max(slowMs, sw.ElapsedMilliseconds - t1);
                orders.Add(string.Join(",", L.Order));
                var attL = new List<int>();
                foreach (var fl0 in L.Floors)
                    attL.Add(fl0.Attempt);
                UnityEngine.Debug.Log("SWEEPSEED " + s + " [" + string.Join(", ", L.Order) + "] [" + string.Join(", ", attL) + "]");
                if (L.Order[0] != 0 || L.Order[NF - 1] != 6)
                    badOrder++;
                if (i < 12)
                {
                    // (Godot hashes the generator's own output twice and through a second generator; here two builds
                    // of the seed, each with its own generator, through the same layout_hash)
                    var b1 = new LB(true);
                    b1.BuildLayout(s);
                    var b2 = new LB(true);
                    b2.BuildLayout(s);
                    if (b1.LayoutHash != b2.LayoutHash)
                        nondet.Add(s);
                }
                for (int k = 0; k < NF; k++)
                {
                    var f = L.Floors[k];
                    if (f.Attempt == 0)
                        first[k]++;
                    atts[k] += f.Attempt + 1;
                    foreach (var kv in f.Fails)
                        why[kv.Key] = why.Get(kv.Key, 0) + kv.Value;
                    if (f.Fallback)
                    {
                        fb[k]++;
                        continue;
                    }
                    var rt = AsBuilt(LavaProcgen.ReachInput(f.Recs, f.Holes), LB.B(k));
                    var dec32 = new List<LavaDecoy>();
                    foreach (var d in f.Decoys)
                        dec32.Add(new LavaDecoy { P = new Vec3(d.P.X, (float)((double)(float)(d.P.Y + LB.B(k)) - LB.B(k)), d.P.Z), Soft = d.Soft, What = d.What });
                    var below = k > 0 ? L.Floors[k - 1].Holes : new List<List<double>>();
                    if (LavaProcgen.Check(k, rt, f.Holes, new List<List<Waypoint>>(), dec32, f.Ways, LavaProcgen.Arrivals(k, below)).Why != null)
                        f32Bad.Add(s + " F" + (k + 1));
                    int mn = int.MaxValue, tot = 0;
                    foreach (int mv in f.Moves)
                    {
                        mn = Math.Min(mn, mv);
                        tot += mv;
                    }
                    mvMin[k] += f.Moves.Count > 0 ? mn : 0;
                    mvSum[k] += tot;
                    tsSum[k] += f.TSafe;
                    tfSum[k] += f.TFast;
                    int hr = 0;
                    if (f.HardRoute.Count > 0)
                    {
                        hr = int.MaxValue;
                        foreach (int h in f.HardRoute)
                            hr = Math.Min(hr, h);
                    }
                    hmin[k] = Math.Min(hmin[k], hr);
                    var hs = new List<string>();
                    foreach (var h in f.Holes)
                        hs.Add((long)Math.Round(h[0], MidpointRounding.AwayFromZero) + "," + (long)Math.Round(h[1], MidpointRounding.AwayFromZero));
                    hs.Sort(string.CompareOrdinal);
                    shapes[k].Add(f.Theme + ":" + string.Join(",", hs));
                    foreach (var id in f.Pieces)
                        pieces[id] = pieces.Get(id, 0) + 1;
                }
            }
            double secs = sw.ElapsedMilliseconds / 1000.0;
            var m = SweepM;
            m.Clear();
            m["seeds"] = (long)n;
            m["sweep_s"] = Math.Round(secs, 1);
            m["per_seed_ms"] = (long)(secs * 1000.0 / Math.Max(n, 1));
            m["slowest_ms"] = slowMs;
            var pct = new List<object?>();
            var meanAtt = new List<object?>();
            var mmin = new List<object?>();
            var msum = new List<object?>();
            var variety = new List<object?>();
            var tsm = new List<object?>();
            var tfm = new List<object?>();
            var fbl = new List<object?>();
            var hml = new List<object?>();
            long fbTot = 0;
            for (int k = 0; k < NF; k++)
            {
                pct.Add((long)Math.Round(100.0 * first[k] / n, MidpointRounding.AwayFromZero));   // (Godot round(): half away from zero)
                meanAtt.Add(SnapG((double)atts[k] / n, 0.01));
                double ok = Math.Max(n - fb[k], 1);
                mmin.Add(SnapG(mvMin[k] / ok, 0.1));
                msum.Add(SnapG(mvSum[k] / ok, 0.1));
                tsm.Add(SnapG(tsSum[k] / ok, 0.1));
                tfm.Add(SnapG(tfSum[k] / ok, 0.1));
                variety.Add((long)shapes[k].Count);
                fbl.Add(fb[k]);
                hml.Add((long)hmin[k]);
                fbTot += fb[k];
            }
            m["first_try_pct"] = pct;
            m["mean_attempts"] = meanAtt;
            m["fallbacks"] = fbl;
            m["moves_min"] = mmin;
            m["moves_sum"] = msum;
            m["t_safe_mean"] = tsm;
            m["t_fast_mean"] = tfm;
            m["hard_moves_min"] = hml;
            m["hatch_layouts"] = variety;
            m["orders"] = (long)orders.Count;
            var top = why.Keys();
            top.Sort((a, b) => why[b].CompareTo(why[a]));
            var whys = new GdDict<string, object?>();
            for (int i = 0; i < Math.Min(8, top.Count); i++)
                whys[top[i]] = (long)why[top[i]];
            m["rerolls"] = whys;
            m["pieces_used"] = (long)pieces.Count;
            m["way_kinds"] = new GdDict<string, object?> { ["safe"] = (long)pieces.Get("way.safe", 0), ["long1"] = (long)pieces.Get("way.long1", 0), ["long2"] = (long)pieces.Get("way.long2", 0), ["fast"] = (long)pieces.Get("way.fast", 0) };
            // the colliders this run built, through the same rules
            var built = new List<object?>();
            var builtFail = new List<string>();
            for (int k = 0; k < NF; k++)
            {
                double B = LB.B(k);
                var dec = new List<LavaDecoy>();
                foreach (var d in Tower.Decoys[k])
                    dec.Add(new LavaDecoy { P = d.P - new Vec3(0, (float)B, 0), What = d.What, Soft = d.Soft });
                if (Tower.Layout != null && Tower.Layout.Floors[k].Fallback)
                {
                    built.Add(-2L);
                    continue;
                }
                var ways = Tower.Layout != null && k < Tower.Layout.Floors.Count ? Tower.Layout.Floors[k].Ways : new List<string>();
                var rep = LavaProcgen.Check(k, ReachInputBuilt(k), Tower.Holes[k], new List<List<Waypoint>>(), dec, ways, LavaProcgen.Arrivals(k, k > 0 ? Tower.Holes[k - 1] : new List<List<double>>()));
                if (rep.Why != null)
                {
                    builtFail.Add("F" + (k + 1) + " " + rep.Why);
                    built.Add(-1L);
                }
                else
                    built.Add(new List<object?>(rep.Moves.ConvertAll(x => (object?)(long)x)));
            }
            m["this_tower"] = TowerSeed;
            m["this_tower_moves"] = built;
            var fl = new List<string>();
            if (fbTot > (long)Math.Ceiling(n * NF * 0.01))
                fl.Add(fbTot + " of " + n * NF + " floors fell back to the classic room");
            if (nondet.Count > 0)
                fl.Add("not deterministic: seeds " + string.Join(",", nondet));
            m["built_mismatch"] = new List<object?>(f32Bad);
            if (f32Bad.Count > 0)
                fl.Add("valid when generated, not as built: " + string.Join(", ", f32Bad));
            if (badOrder > 0)
                fl.Add(badOrder + " towers not garage first / attic last");
            if (builtFail.Count > 0 && TowerSeed != 0)
                fl.Add("the built tower fails the validator: " + string.Join(", ", builtFail));
            if (TowerSeed == 0)
                m["classic_fails"] = new List<object?>(builtFail);
            if (fl.Count > 0)
                m["SWEEP_FAIL"] = string.Join("; ", fl);
            UnityEngine.Debug.Log("FIL sweep: " + GdJson.Stringify(m));
        }
    }
}
