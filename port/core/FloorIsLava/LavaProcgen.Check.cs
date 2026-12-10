// games/floor_is_lava/procgen.gd part 6: the checks (reach_input, validate, band_pairs, check, timings, _top_level,
// _snap_input, _walk_check; procgen.gd:334-371, 1440-1697). _debug (FIL_DEBUG prints) is not ported.
using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;

namespace SmuckoDome.Core.FloorIsLava
{
    /// <summary>validate() / check() / _check_with(): {"why"} or the floor's numbers.</summary>
    public sealed class LavaReport
    {
        public string? Why;
        /// <summary>"decoy": the decoy that leaks (with Why).</summary>
        public int? Decoy;
        /// <summary>"own": the extra that decoy belongs to (-1: the core's); set by _check_with.</summary>
        public int Own;
        /// <summary>"ndec": dead ends checked (_check_with).</summary>
        public int Ndec;
        public List<int> Moves = new List<int>();
        public List<int> Best = new List<int>();
        public List<List<string>> Kinds = new List<List<string>>();
        public List<int> Hard = new List<int>();
        public List<int> HardRoute = new List<int>();
        public int DecoysOpen;
        public double TSafe, TFast, HSafe, HFast;
        public List<string> SafeMoves = new List<string>();
        public List<string> FastMoves = new List<string>();
    }

    /// <summary>reach_input(): {"s": surfaces (with "way"), "c": climbs, "g": goals}.</summary>
    public sealed class LavaReachInput
    {
        public List<ReachSurface> S = new List<ReachSurface>();
        public List<bool> Way = new List<bool>();
        public List<ReachClimb> C = new List<ReachClimb>();
        public List<ReachGoal> G = new List<ReachGoal>();
    }

    public sealed partial class LavaProcgen
    {
        /// <summary>procgen.gd:334 _walk_check: bots walk the floor round anything they can't step onto; from where people
        /// arrive they must get to the foot of every way up. null = fine, else the why.</summary>
        public static string? WalkCheck(int k, List<Rec> recs, List<List<Waypoint>> routes, List<List<double>> below)
        {
            var rects = new List<object>();
            foreach (var r in recs)
            {
                // (generated floors have "blk" colliders; "plat" / "hang" / "mdl" / "tower" / "solid" come from the hand pieces)
                if (r.F != "blk" && r.F != "plat" && r.F != "hang" && r.F != "mdl")
                    continue;
                double w = r.W!.Value, d = r.D!.Value;
                var rr = new Rect2((float)(r.X - w * 0.5), (float)(r.Z - d * 0.5), (float)w, (float)d);
                double top = r.Top!.Value;
                double y0 = r.F == "blk" || r.F == "mdl" ? (r.Y0 ?? 0.0) : top - 0.25;
                if (y0 <= 1.6 && top > 1.15)
                    rects.Add(rr);
            }
            var walk = Walk.FromRects(new Rect2((float)-LavaCtx.HX, (float)-LavaCtx.HZ, (float)(LavaCtx.HX * 2.0), (float)(LavaCtx.HZ * 2.0)), rects, 0.42, 0.5);
            walk.Snap = 1.4;
            var pts = new List<Vector2>();
            if (k == 0)
                pts.Add(Spawn.GetCenter());
            foreach (var h in below)
                pts.Add(new Vector2((float)h[0], (float)h[1]));
            foreach (var rt in routes)
            {
                var p = rt[0].P;
                pts.Add(new Vector2(p.X, p.Z));
            }
            if (walk.Unreachable(pts).Count > 0)
                return "a way up walled in";
            return null;
        }

        /// <summary>procgen.gd:1440 reach_input: surfaces (the floor first), climbs, goals (this floor's hatches; rim at FH).</summary>
        public static LavaReachInput ReachInput(List<Rec> recs, List<List<double>> holes)
        {
            var inp = new LavaReachInput();
            inp.S.Add(new ReachSurface { R = new Rect2((float)-LavaCtx.HX, (float)-LavaCtx.HZ, (float)(LavaCtx.HX * 2.0), (float)(LavaCtx.HZ * 2.0)), Y = 0.0, Y0 = -0.3 });
            inp.Way.Add(false);
            foreach (var r in recs)
            {
                switch (r.F)
                {
                    case "blk":
                    case "plat":
                    case "hang":
                    case "mdl":
                    {
                        double w = r.W!.Value, d = r.D!.Value, top = r.Top!.Value;
                        inp.S.Add(new ReachSurface
                        {
                            R = new Rect2((float)(r.X - w * 0.5), (float)(r.Z - d * 0.5), (float)w, (float)d), Y = top,
                            Y0 = r.F == "blk" || r.F == "mdl" ? r.Y0!.Value : top - 0.25,
                        });
                        inp.Way.Add(r.Way ?? false);
                        break;
                    }
                    case "rope":
                        inp.C.Add(new ReachClimb { R = new Rect2((float)(r.X - 0.15), (float)(r.Z - 0.15), 0.3f, 0.3f), Y0 = r.Y0!.Value, Y1 = r.Y1!.Value });
                        break;
                    // ("tower", "wshelf", "solid", "ladder", "holds": hand pieces only, not on generated floors)
                }
            }
            foreach (var h in holes)
                inp.G.Add(new ReachGoal { R = HoleRect(h), Y = LavaCtx.FH });
            return inp;
        }

        /// <summary>procgen.gd:1476 validate: why a floor is no good, or its numbers.</summary>
        public LavaReport Validate(int k, List<Rec> recs, List<List<double>> holes, List<List<Waypoint>> routes, List<LavaDecoy> decoys,
            List<string>? ways = null, List<Vector2>? arrive = null)
        {
            var rep = Check(k, ReachInput(recs, holes), holes, routes, decoys, ways ?? new List<string>(), arrive ?? new List<Vector2>());
            if (rep.Why != null)
                return rep;
            int band = BandPairs(ReachInput(recs, holes));
            if (band > 0)
                return new LavaReport { Why = GdFormat.F("a gap in the forbidden band (%d)", band) };
            return rep;
        }

        /// <summary>procgen.gd:1500 band_pairs.</summary>
        public static int BandPairs(LavaReachInput inp)
        {
            var band = Reach.Designed().Band;
            var S = inp.S;
            int n = 0;
            for (int i = 0; i < S.Count; i++)
            {
                if (!inp.Way[i])
                    continue;
                for (int j = 0; j < S.Count; j++)
                {
                    if (i == j || S[j].Y < Elev || inp.Way[j] && j < i)
                        continue;
                    if (Absf(S[i].Y - S[j].Y) > BandDy)
                        continue;
                    double g = Reach.RectGap(S[i].R, S[j].R);
                    if (g > band[0] && g < band[1])
                        n += 1;
                }
            }
            return n;
        }

        /// <summary>Vector3.snapped(Vector3.ONE * 0.001): Math::snapped in real_t (float) math.</summary>
        static float SnapF(float x) => MathF.Floor(x / 0.001f + 0.5f) * 0.001f;

        /// <summary>procgen.gd:1523 check: the floor's numbers on any Reach input, or {"why"}.</summary>
        public static LavaReport Check(int k, LavaReachInput inpRaw, List<List<double>> holes, List<List<Waypoint>> routes, List<LavaDecoy> decoysRaw,
            List<string> ways, List<Vector2> arrive)
        {
            // Everything to the millimetre first (see procgen.gd:1524)
            var inp = SnapInput(inpRaw);
            var decoys = new List<Vector3>();
            foreach (var d in decoysRaw)
                decoys.Add(new Vector3(SnapF(d.P.X), SnapF(d.P.Y), SnapF(d.P.Z)));
            var S = inp.S;
            int nS = S.Count;
            int nC = inp.C.Count;
            // 1. every hatch can be climbed to with the designed moves, and none too easily
            var g = Reach.Build(S, inp.C, inp.G, Reach.Route());
            var res = Reach.Search(g, new[] { 0 });
            var moves = new List<int>();
            var kinds = new List<List<string>>();
            var slow = new List<int>();
            for (int i = 0; i < holes.Count; i++)
            {
                int d = res.Dist[nS + nC + i];
                if (d < 0)
                    return new LavaReport { Why = "a hatch can't be reached" };
                var pk = Reach.PathKinds(res, nS + nC + i);
                if (Reach.IsStaircase(pk))
                    return new LavaReport { Why = "a staircase" };
                moves.Add(d);
                kinds.Add(pk);
                if (i >= ways.Count || ways[i] != "fast")
                    slow.Add(d);
            }
            int tot = 0;
            int smin = int.MaxValue;
            foreach (var m in slow)
            {
                tot += m;
                smin = Math.Min(smin, m);
            }
            if (smin < RampMin[k])
                return new LavaReport { Why = GdFormat.F("too easy (a hatch in %d moves)", smin) };
            if (tot * 3 < RampSum[k] * slow.Count)
                return new LavaReport { Why = GdFormat.F("too easy (%d moves in all)", tot) };
            // 2. a great jumper (Reach.best(); every decoy's top a surface too)
            var S2 = new List<ReachSurface>(S);
            foreach (var P in decoys)
                S2.Add(new ReachSurface { R = new Rect2((float)(P.X - 0.3), (float)(P.Z - 0.3), 0.6f, 0.6f), Y = P.Y, Y0 = P.Y });
            var gb = Reach.Build(S2, inp.C, inp.G, Reach.Best());
            int nS2 = S2.Count;
            var rb = Reach.Search(gb, new[] { 0 });
            var best = new List<int>();
            for (int i = 0; i < holes.Count; i++)
            {
                int d = rb.Dist[nS2 + nC + i];
                best.Add(d);
                if (d >= 0 && d <= 2)
                    return new LavaReport { Why = "a hatch two moves from the floor" };
            }
            var hc = Reach.HardCount(gb, new[] { 0 });
            var hr = Reach.HardCount(g, new[] { 0 });
            var hardN = new List<int>();
            for (int i = 0; i < holes.Count; i++)
            {
                int hn = hc[nS2 + nC + i];
                hardN.Add(hn);
                if (hr[nS + nC + i] < HardMin[k])
                    return new LavaReport { Why = GdFormat.F("a way up with %d designed hard moves (want %d)", hr[nS + nC + i], HardMin[k]) };
                if (hn < Math.Min(HardMin[k], 1))
                    return new LavaReport { Why = GdFormat.F("a way up with %d hard moves (want %d)", hn, HardMin[k]) };
            }
            // A decoy is a dead end: from its top no hatch without going more than DROP_BACK back down or a hard move
            int open = 0;
            for (int j = 0; j < decoys.Count; j++)
            {
                var P2 = decoys[j];
                var rd = Reach.Search(gb, new[] { nS + j }, P2.Y - DropBack, Reach.Hard);
                for (int i = 0; i < holes.Count; i++)
                    if (rd.Dist[nS2 + nC + i] >= 0)
                        return new LavaReport { Why = "a decoy that isn't a dead end", Decoy = j };
                var ro = Reach.Search(gb, new[] { nS + j }, P2.Y - DropBack);
                for (int i = 0; i < holes.Count; i++)
                {
                    if (ro.Dist[nS2 + nC + i] >= 0)
                    {
                        open += 1;
                        break;
                    }
                }
            }
            // 3. a safe way and a fast way, timed
            var tm = Timings(k, g, arrive);
            if (tm.Why != null)
                return tm;
            // 4. the bots' waypoints stand on something
            foreach (var rt in routes)
            {
                foreach (var w in rt)
                {
                    if (w.A == "go" || w.A == "jump" || w.A == "long")
                    {
                        var p = w.P;
                        bool on = false;
                        foreach (var s in S)
                        {
                            if (Absf(s.Y - p.Y) < 0.06 && s.R.Grow(0.06f).HasPoint(new Vector2(p.X, p.Z)))
                            {
                                on = true;
                                break;
                            }
                        }
                        if (!on)
                            return new LavaReport { Why = "a bot waypoint in the air" };
                    }
                }
            }
            var hardR = new List<int>();
            for (int i = 0; i < holes.Count; i++)
                hardR.Add(hr[nS + nC + i]);
            tm.Moves = moves;
            tm.Best = best;
            tm.Kinds = kinds;
            tm.Hard = hardN;
            tm.HardRoute = hardR;
            tm.DecoysOpen = open;
            return tm;
        }

        /// <summary>procgen.gd:1649 timings: the safe way and the fast way from the worst of the places people arrive.</summary>
        public static LavaReport Timings(int k, ReachGraph g, List<Vector2> arrive)
        {
            var pts = arrive.Count > 0 ? arrive : new List<Vector2> { Vector2.Zero };
            var output = new LavaReport();
            foreach (var a in pts)
            {
                var at = new Vector3(a.X, 0.0f, a.Y);
                var sp = Reach.Fastest(g, 0, at, false, 0, HardMin[k], new[] { "lunge" });
                if (sp == null)
                    return new LavaReport { Why = "no safe way up" };
                var fp = Reach.Fastest(g, 0, at, true, 2, 99);
                if (fp == null)
                    return new LavaReport { Why = "no fast way up" };
                if (fp.T > (1.0 - FastGain) * sp.T)
                    return new LavaReport { Why = GdFormat.F("the fast way isn't fast (%.1f vs %.1f s)", fp.T, sp.T) };
                if (sp.T > output.TSafe)
                {
                    output.TSafe = Sn(sp.T, 0.01);
                    output.HSafe = TopLevel(g, sp.Nodes);
                    output.SafeMoves = sp.Moves;
                }
                if (fp.T > output.TFast)
                {
                    output.TFast = Sn(fp.T, 0.01);
                    output.HFast = TopLevel(g, fp.Nodes);
                    output.FastMoves = fp.Moves;
                }
            }
            return output;
        }

        /// <summary>procgen.gd:1674 _top_level: the highest surface or climb bottom on a way (not the hatch).</summary>
        static double TopLevel(ReachGraph g, List<int> nodes)
        {
            double h = 0.0;
            foreach (int v in nodes)
                if (v < g.S + g.C)
                    h = Math.Max(h, g.Lo[v]);
            return Sn(h, 0.01);
        }

        /// <summary>procgen.gd:1686 _snap_input.</summary>
        static LavaReachInput SnapInput(LavaReachInput inp)
        {
            Rect2 sn(Rect2 r) => new Rect2((float)Sn(r.Position.X, 0.001), (float)Sn(r.Position.Y, 0.001), (float)Sn(r.Size.X, 0.001), (float)Sn(r.Size.Y, 0.001));
            var output = new LavaReachInput();
            for (int i = 0; i < inp.S.Count; i++)
            {
                var x = inp.S[i];
                output.S.Add(new ReachSurface { R = sn(x.R), Y = Sn(x.Y, 0.001), Y0 = Sn(x.Y0, 0.001) });
                output.Way.Add(inp.Way[i]);
            }
            foreach (var x in inp.C)
                output.C.Add(new ReachClimb { R = sn(x.R), Y0 = Sn(x.Y0, 0.001), Y1 = Sn(x.Y1, 0.001) });
            foreach (var x in inp.G)
                output.G.Add(new ReachGoal { R = sn(x.R), Y = Sn(x.Y, 0.001) });
            return output;
        }
    }
}
