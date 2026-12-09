using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;

namespace SmuckoDome.Core.Modes.Bumper
{
    /// <summary>
    /// games/bumper/game.gd, the procedural floor (cards 102 and 103): the arena tile layouts, the seats, floor-plan
    /// geometry, ring symmetry, the seeded floor generator and its validator.
    /// Engine side (phase 4): the whole match (balls, vehicle_step, contacts and punches, tiles crumbling, the
    /// sprinkler, junk, pies, outs, overtime, bots, labs), building tiles from the layout, the bumps' parts
    /// (_bump_parts), the tile colours / boards, and _round_variant (level_seed, map, round, seat count, outer).
    /// </summary>
    public static class BumperFloor
    {
        /// <summary>game.gd:68</summary>
        public static readonly string[] MapIds = { "pool", "tramp", "deck" };
        /// <summary>game.gd:70 centre disc radius, then the outer edge of each ring.</summary>
        public static readonly double[] Rings = { 3.0, 5.5, 8.0, 10.5 };
        /// <summary>game.gd:71 tiles per ring (round arenas).</summary>
        public static readonly int[] Segs = { 10, 14, 18 };
        /// <summary>game.gd:106</summary>
        public const double SeatClear = 2.0;
        /// <summary>game.gd:107</summary>
        public const double MinSolid = 0.8;
        /// <summary>game.gd:108</summary>
        public const int MaxOrbit = 8;
        /// <summary>game.gd:109</summary>
        public const int VariantTries = 6;

        const double Tau = Math.PI * 2.0;

        /// <summary>MAPS[map].shape (game.gd:60-66): "round" for pool and tramp, "square" for deck.</summary>
        public static string Shape(string map) => map == "deck" ? "square" : "round";

        // ------------------------------------------------------------------ card 102 (A)

        /// <summary>A basis from Basis(Vector3.UP, yaw) in float: X (c, 0, -s), Z (s, 0, c).</summary>
        static void Yaw(BpTile t, double yaw)
        {
            float c = MathF.Cos((float)yaw);
            float s = MathF.Sin((float)yaw);
            t.BX = new Vector3(c, 0f, -s);
            t.BZ = new Vector3(s, 0f, c);
        }

        /// <summary>game.gd:312-351 _layout_of: the tiles for an arena with rings 1..outer.</summary>
        public static List<BpTile> LayoutOf(string map, int outer)
        {
            var output = new List<BpTile>();
            if (Shape(map) == "round")
            {
                output.Add(new BpTile { Ring = 0, Origin = new Vector3(0f, -0.25f, 0f), Size = new Vector3((float)(Rings[0] * 2.0), 0.5f, (float)(Rings[0] * 2.0)) });
                for (int k = 1; k <= outer; k++)
                {
                    double r0 = Rings[k - 1];
                    double r1 = Rings[k];
                    int n = Segs[k - 1];
                    double mid = (r0 + r1) * 0.5;
                    double w = Tau * (r0 + (r1 - r0) * 0.8) / n;
                    for (int i = 0; i < n; i++)
                    {
                        double ang = (i + 0.5) * Tau / n;
                        var pos = new Vector3((float)Math.Cos(ang), 0f, (float)Math.Sin(ang)) * (float)mid + new Vector3(0f, (float)(-0.25 + (i % 2) * 0.004), 0f);
                        var t = new BpTile { Ring = k, Origin = pos, Size = new Vector3((float)w, 0.5f, (float)(r1 - r0)) };
                        Yaw(t, Math.PI * 0.5 - ang);
                        output.Add(t);
                    }
                }
            }
            else
            {
                double h0 = Rings[0];
                output.Add(new BpTile { Ring = 0, Origin = new Vector3(0f, -0.25f, 0f), Size = new Vector3((float)(h0 * 2), 0.5f, (float)(h0 * 2)) });
                for (int k = 1; k <= outer; k++)
                {
                    double r0 = Rings[k - 1];
                    double r1 = Rings[k];
                    double mid = (r0 + r1) * 0.5;
                    double dep = r1 - r0;
                    int idx = 0;
                    foreach (double s in new[] { -1.0, 1.0 })
                    {
                        int nNs = (int)Math.Ceiling(r1 * 2.0 / 3.0);
                        for (int i = 0; i < nNs; i++)
                        {
                            double w = r1 * 2.0 / nNs;
                            output.Add(new BpTile { Ring = k, Origin = new Vector3((float)(-r1 + (i + 0.5) * w), (float)(-0.25 + (idx % 2) * 0.004), (float)(s * mid)), Size = new Vector3((float)w, 0.5f, (float)dep) });
                            idx += 1;
                        }
                        int nEw = (int)Math.Ceiling(r0 * 2.0 / 3.0);
                        for (int i = 0; i < nEw; i++)
                        {
                            double w = r0 * 2.0 / nEw;
                            output.Add(new BpTile { Ring = k, Origin = new Vector3((float)(s * mid), (float)(-0.25 + (idx % 2) * 0.004), (float)(-r0 + (i + 0.5) * w)), Size = new Vector3((float)dep, 0.5f, (float)w) });
                            idx += 1;
                        }
                    }
                }
            }
            return output;
        }

        /// <summary>game.gd:1505-1511 _seats: n seats on a circle, x / z.</summary>
        public static List<Vector2> Seats(int n, int outer)
        {
            double r = GdMath.Clamp(2.5 + n * 0.55, 4.0, Rings[outer] - 1.6);
            var output = new List<Vector2>();
            for (int i = 0; i < n; i++)
            {
                double a = Tau * i / n + Math.PI * 0.5;
                output.Add(new Vector2((float)(Math.Cos(a) * r), (float)(Math.Sin(a) * r)));
            }
            return output;
        }

        /// <summary>game.gd:1515-1535 _feet</summary>
        public static List<BpFoot> Feet(string map, List<BpTile> lay)
        {
            var output = new List<BpFoot>();
            foreach (var t in lay)
            {
                int k = t.Ring;
                var o = new Vector2(t.Origin.X, t.Origin.Z);
                var f = new BpFoot { Ring = k, O = o };
                if (Shape(map) == "round" && k == 0)
                {
                    f.Kind = "disc";
                    f.R1 = Rings[0];
                    f.Area = Math.PI * Rings[0] * Rings[0];
                }
                else if (Shape(map) == "round")
                {
                    int segs = Segs[k - 1];
                    double ang = Math.Atan2(o.Y, o.X);
                    f.Kind = "sector";
                    f.R0 = Rings[k - 1];
                    f.R1 = Rings[k];
                    f.A0 = ang - Math.PI / segs;
                    f.A1 = ang + Math.PI / segs;
                    f.Area = Math.PI * (f.R1 * f.R1 - f.R0 * f.R0) / segs;
                }
                else
                {
                    Vector3 sz = t.Size;
                    f.Kind = "rect";
                    f.Rect = new Rect2(o - new Vector2(sz.X, sz.Z) * 0.5f, new Vector2(sz.X, sz.Z));
                    f.Area = (double)sz.X * sz.Z;
                }
                output.Add(f);
            }
            return output;
        }

        /// <summary>game.gd:1539-1555 _foot_dist: distance from a point to a tile (0 inside).</summary>
        public static double FootDist(BpFoot f, Vector2 p)
        {
            switch (f.Kind)
            {
                case "disc":
                    return Math.Max(p.LengthGd() - f.R1, 0.0);
                case "rect":
                {
                    Rect2 rc = f.Rect;
                    return new Vector2((float)Math.Max(Math.Max(rc.Position.X - p.X, p.X - rc.End.X), 0.0), (float)Math.Max(Math.Max(rc.Position.Y - p.Y, p.Y - rc.End.Y), 0.0)).LengthGd();
                }
            }
            double rr = p.LengthGd();
            double a0 = f.A0;
            double a1 = f.A1;
            if (GdMath.Wrapf(Math.Atan2(p.Y, p.X) - a0, 0.0, Tau) <= a1 - a0)
                return Math.Max(Math.Max(f.R0 - rr, rr - f.R1), 0.0);
            double best = 1e9;
            foreach (double e in new[] { a0, a1 })
            {
                var d = new Vector2((float)Math.Cos(e), (float)Math.Sin(e));
                best = Math.Min(best, p.DistanceTo(d * (float)GdMath.Clamp(Vector2.Dot(p, d), f.R0, f.R1)));
            }
            return best;
        }

        /// <summary>game.gd:1558-1565 _bump_dist</summary>
        public static double BumpDist(BpBump b, Vector2 p)
        {
            if (b.Kind == "noodle")
            {
                Vector2 tn = b.Tan;
                Vector2 a = b.P - tn * 0.9f;
                Vector2 ab = tn * 1.8f;
                double t = GdMath.Clamp((double)Vector2.Dot(p - a, ab) / ab.LengthSquared(), 0.0, 1.0);
                return p.DistanceTo(a + ab * (float)t) - 0.18;
            }
            return p.DistanceTo(b.P) - 0.3;
        }

        /// <summary>game.gd:1568-1573 _area: the area of the tiles that are not holes.</summary>
        public static double Area(List<BpFoot> feet, List<int> holes)
        {
            double a = 0.0;
            for (int li = 0; li < feet.Count; li++)
                if (!holes.Contains(li))
                    a += feet[li].Area;
            return a;
        }

        /// <summary>game.gd:1597-1602 _ring_ids</summary>
        public static List<int> RingIds(List<BpFoot> feet, int k)
        {
            var ids = new List<int>();
            for (int li = 0; li < feet.Count; li++)
                if (feet[li].Ring == k)
                    ids.Add(li);
            return ids;
        }

        /// <summary>game.gd:1578-1594 _ring_sym</summary>
        public static BpSym RingSym(List<BpFoot> feet, int k, int n)
        {
            var ids = RingIds(feet, k);
            for (int d = Math.Min(n, MaxOrbit); d > 1; d--)
            {
                if (n % d != 0)
                    continue;
                var nxt = new GdDict<int, int>();
                foreach (int li in ids)
                {
                    Vector2 q = Seeded.RotateN(feet[li].O, 1, d);
                    foreach (int lj in ids)
                    {
                        if (feet[lj].O.DistanceTo(q) < 0.05)
                        {
                            nxt[li] = lj;
                            break;
                        }
                    }
                    if (!nxt.Has(li))
                        break;
                }
                if (nxt.Count == ids.Count)
                    return new BpSym { D = d, Next = nxt };
            }
            return new BpSym();
        }

        /// <summary>game.gd:1605-1609 _orbit: li and the tiles it turns onto.</summary>
        public static List<int> Orbit(int li, BpSym sym)
        {
            var output = new List<int> { li };
            for (int j = 0; j < sym.D - 1; j++)
                output.Add(sym.Next[output[output.Count - 1]]);
            return output;
        }

        // ------------------------------------------------------------------ card 103 (B)

        /// <summary>game.gd:1489-1501 _variant: up to VARIANT_TRIES seeded tries of Gen + Check.</summary>
        public static BpResult Variant(long s, string map, int rnd, int n, int outer, List<BpTile> lay)
        {
            var feet = Feet(map, lay);
            var seats = Seats(n, outer);
            string why = "";
            for (int attempt = 0; attempt < VariantTries; attempt++)
            {
                var r = new Seeded(s, new object[] { "bumper", map, rnd, n, outer, attempt });
                var v = Gen(r, map, feet, seats, n, outer);
                why = Check(v, feet, seats, n, outer);
                if (why == "")
                    return new BpResult { V = v, Tries = attempt + 1, Fallback = false, Why = "" };
            }
            return new BpResult { V = null, Tries = VariantTries, Fallback = true, Why = why };
        }

        /// <summary>game.gd:1612-1704 _gen: holes, bumps and the crumble order.</summary>
        public static BpVariant Gen(Seeded r, string map, List<BpFoot> feet, List<Vector2> seats, int n, int outer)
        {
            var syms = new GdDict<int, BpSym>();
            for (int k = 1; k <= outer; k++)
                syms[k] = RingSym(feet, k, n);
            double full = Area(feet, new List<int>());
            var holes = new List<int>();
            int want = r.I(0, 3);
            for (int t = 0; t < 24; t++)
            {
                if (want <= 0)
                    break;
                int k = r.Chance(0.6) ? outer : r.I(1, outer);
                var sym = syms[k];
                if (sym.D < 2)
                    continue;
                var orbit = Orbit(r.Pick(RingIds(feet, k)), sym);
                if (orbit.Any(li => holes.Contains(li)) || NearSeat(orbit.Select(li => feet[li]).ToList(), seats)
                    || Area(feet, holes.Concat(orbit).ToList()) < MinSolid * full)
                    continue;
                holes.AddRange(orbit);
                want -= 1;
            }
            var bumps = new List<BpBump>();
            int nb = outer >= 2 ? r.I(0, 2) : 0;
            for (int t = 0; t < 16; t++)
            {
                if (nb <= 0)
                    break;
                int k = r.I(2, outer);
                var sym = syms[k];
                if (sym.D < 2)
                    continue;
                double r0 = Rings[k - 1];
                var cands = RingIds(feet, k).FindAll(li => Shape(map) == "round" || Math.Abs(feet[li].O.X) < r0 || Math.Abs(feet[li].O.Y) < r0);
                int li0 = r.Pick(cands);
                string kind = r.Pick(new[] { "bollard", "noodle" });
                Vector2 o = feet[li0].O;
                Vector2 p;
                Vector2 tn;
                if (Shape(map) == "round")
                {
                    double a = Math.Atan2(o.Y, o.X);
                    if (kind == "bollard")
                        a += r.F(-0.4f, 0.4f) * Math.PI / Segs[k - 1];
                    p = new Vector2((float)Math.Cos(a), (float)Math.Sin(a)) * (float)(r0 + 0.45);
                    tn = new Vector2((float)-Math.Sin(a), (float)Math.Cos(a));
                }
                else if (Math.Abs(o.Y) > Math.Abs(o.X))
                {
                    p = new Vector2((float)(o.X + (kind == "bollard" ? r.F(-0.6f, 0.6f) : 0.0)), (float)(Math.Sign(o.Y) * (r0 + 0.45)));
                    tn = new Vector2(1f, 0f);
                }
                else
                {
                    p = new Vector2((float)(Math.Sign(o.X) * (r0 + 0.45)), (float)(o.Y + (kind == "bollard" ? r.F(-0.6f, 0.6f) : 0.0)));
                    tn = new Vector2(0f, 1f);
                }
                var orbit = Orbit(li0, sym);
                var copies = new List<BpBump>();
                for (int j = 0; j < orbit.Count; j++)
                    copies.Add(new BpBump { Kind = kind, Tile = orbit[j], P = Seeded.RotateN(p, j, orbit.Count), Tan = Seeded.RotateN(tn, j, orbit.Count), D = orbit.Count });
                bool bad = false;
                foreach (var c in copies)
                {
                    if (holes.Contains(c.Tile) || FootDist(feet[c.Tile], c.P) > 0.01)
                        bad = true;
                    foreach (var st in seats)
                        if (BumpDist(c, st) < SeatClear)
                            bad = true;
                    foreach (var b in bumps)
                        if (b.P.DistanceTo(c.P) < 2.5)
                            bad = true;
                }
                if (bad)
                    continue;
                bumps.AddRange(copies);
                nb -= 1;
            }
            var order = new GdDict<int, List<int>>();
            var pats = new GdDict<int, string>();
            for (int k = 1; k <= outer; k++)
            {
                var ids = RingIds(feet, k);
                var sym = syms[k];
                string pat = sym.D < 2 ? "bite" : r.Pick(new[] { "bite", "bites", "scatter" });
                int s0 = r.I(0, ids.Count - 1);
                var seq = new List<int> { ids[s0] };
                for (int j = 1; j < ids.Count; j++)
                    seq.Add(ids[(int)GdMath.PosMod(s0 + (j + 1) / 2 * (j % 2 == 1 ? 1 : -1), ids.Count)]);
                if (pat == "scatter")
                    seq = r.Shuffled(ids);
                var o = new List<int>();
                foreach (int li in seq)
                    foreach (int m in pat == "bite" ? new List<int> { li } : Orbit(li, sym))
                        if (!o.Contains(m))
                            o.Add(m);
                order[k] = o.FindAll(li => !holes.Contains(li));
                pats[k] = pat;
            }
            var dd = new GdDict<int, int>();
            foreach (var kv in syms)
                dd[kv.Key] = kv.Value.D;
            return new BpVariant { Holes = holes, Bumps = bumps, Order = order, Pattern = pats, D = dd };
        }

        /// <summary>game.gd:1707-1712 _near_seat</summary>
        public static bool NearSeat(List<BpFoot> fs, List<Vector2> seats)
        {
            foreach (var f in fs)
                foreach (var st in seats)
                    if (FootDist(f, st) < SeatClear)
                        return true;
            return false;
        }

        /// <summary>game.gd:1718-1764 _check: the validator ("" = fine, else why not).</summary>
        public static string Check(BpVariant v, List<BpFoot> feet, List<Vector2> seats, int n, int outer)
        {
            var holes = v.Holes;
            foreach (int li in holes)
                if (feet[li].Ring == 0)
                    return "the centre disc has a hole";
            foreach (var b in v.Bumps)
                if (feet[b.Tile].Ring == 0 || holes.Contains(b.Tile) || FootDist(feet[b.Tile], b.P) > 0.01)
                    return "a bump isn't on a solid ring tile";
            foreach (var st in seats)
            {
                bool on = false;
                for (int li = 0; li < feet.Count; li++)
                {
                    if (!holes.Contains(li) && FootDist(feet[li], st) < 0.001)
                    {
                        on = true;
                        break;
                    }
                }
                if (!on)
                    return "a seat isn't on solid floor";
                foreach (int li in holes)
                    if (FootDist(feet[li], st) < SeatClear)
                        return GdFormat.F("a seat is %.1f m from a hole", FootDist(feet[li], st));
                foreach (var b in v.Bumps)
                    if (BumpDist(b, st) < SeatClear)
                        return GdFormat.F("a seat is %.1f m from a %s", BumpDist(b, st), b.Kind);
            }
            if (Area(feet, holes) < MinSolid * Area(feet, new List<int>()) - 0.01)
                return GdFormat.F("under %d %% of the floor", (int)(MinSolid * 100.0));
            foreach (int li in holes)
            {
                int d = v.D[feet[li].Ring];
                if (d < 2 || n % d != 0)
                    return "a hole in a ring with no seat symmetry";
                Vector2 q = Seeded.RotateN(feet[li].O, 1, d);
                if (!holes.Any(lj => feet[lj].O.DistanceTo(q) < 0.05))
                    return GdFormat.F("the holes aren't %d-fold symmetric", d);
            }
            foreach (var b in v.Bumps)
            {
                int d = b.D;
                if (d < 2 || n % d != 0)
                    return "a bump orbit doesn't divide the seats";
                Vector2 q = Seeded.RotateN(b.P, 1, d);
                if (!v.Bumps.Any(c => c.Kind == b.Kind && c.P.DistanceTo(q) < 0.05))
                    return GdFormat.F("the bumps aren't %d-fold symmetric", d);
            }
            for (int k = 1; k <= outer; k++)
            {
                var want = RingIds(feet, k).FindAll(li => !holes.Contains(li));
                var got = new List<int>(v.Order[k]);
                want.Sort();
                got.Sort();
                if (!got.SequenceEqual(want))
                    return GdFormat.F("ring %d's crumble order isn't its tiles", k);
            }
            return "";
        }
    }
}
