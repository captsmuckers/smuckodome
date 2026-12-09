// games/floor_is_lava/procgen.gd part 1: constants, the tower (generate, gen_floor, _try_floor, _check_with),
// floor_order, hole_rect, arrivals. Other parts: LavaProcgen.Free.cs (the placement rules), .Way.cs (_way, _way_try),
// .Fast.cs (_fast_try), .Room.cs (the room's furniture groups), .Check.cs (validate, check, the walk check).
// Not ported: the hand-made piece library (_make_lib, _place, _pick_routes, the _r_* / _d_* builders): USE_LIB is
// false and CHAIN_P is 1.0 on every floor, so the generated floors never use it (the draws it costs are kept).
using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;

namespace SmuckoDome.Core.FloorIsLava
{
    /// <summary>procgen.gd generate(): {"seed", "order", "floors"}.</summary>
    public sealed class LavaTower
    {
        public long Seed;
        public List<int> Order = new List<int>();
        public List<LavaFloor> Floors = new List<LavaFloor>();
    }

    /// <summary>procgen.gd gen_floor(): a floor, or (Why set) a failed attempt.</summary>
    public sealed class LavaFloor
    {
        public string? Why;
        public int Theme;
        public bool Fallback;
        public List<List<double>> Holes = new List<List<double>>();
        public List<Rec> Recs = new List<Rec>();
        public List<List<Waypoint>> Routes = new List<List<Waypoint>>();
        public List<LavaDecoy> Decoys = new List<LavaDecoy>();
        public List<int> Moves = new List<int>();
        public int Attempt;
        public GdDict<string, int> Fails = new GdDict<string, int>();
        // a generated floor only (the fallback has none of these keys)
        public List<int> Best = new List<int>();
        public List<string> Pieces = new List<string>();
        public int Extras;
        public int Dropped;
        public List<string> Ways = new List<string>();
        public List<int> Hard = new List<int>();
        public List<int> HardRoute = new List<int>();
        public int DecoysOpen;
        public double TSafe, TFast, HSafe, HFast;
        public List<string> SafeMoves = new List<string>();
        public List<string> FastMoves = new List<string>();
    }

    /// <summary>procgen.gd: the tower generator (one per tower: it keeps the floor being made's state).</summary>
    public sealed partial class LavaProcgen
    {
        /// <summary>procgen.gd:39 NF: floors in the tower.</summary>
        public const int NF = 7;
        /// <summary>procgen.gd:40 THEMES.</summary>
        public static readonly string[] Themes = { "garage", "kitchen", "kids", "laundry", "living", "library", "attic" };
        /// <summary>floor rerolls before the classic room is used</summary>
        public const int MaxAtt = 40;
        /// <summary>hatches at least this far apart (centres)</summary>
        public const double Spread = 7.0;
        /// <summary>ceiling lamps (game.gd _room)</summary>
        public static readonly Vector2[] Lamps = { new Vector2(-7.0f, 0.0f), new Vector2(0.0f, 0.0f), new Vector2(7.0f, 0.0f) };
        /// <summary>the garage spawn rows (round_spawn)</summary>
        public static readonly Rect2 Spawn = new Rect2(-8.0f, 3.4f, 14.0f, 4.1f);
        public static readonly Vector2[] CamKeep = { new Vector2(-10.5f, 5.5f), new Vector2(10.5f, -5.5f) };
        /// <summary>The roof's fixtures (game.gd _f_roof): the attic's hatches stay clear of them.</summary>
        public static readonly Rect2[] RoofKeep =
        {
            new Rect2(-2.4f, -0.4f, 2.8f, 2.8f), new Rect2(3.3f, 2.5f, 1.4f, 1.0f), new Rect2(5.2f, -3.1f, 1.2f, 1.2f),
            new Rect2(11.0f, 3.6f, 1.2f, 2.4f), new Rect2(-9.5f, 3.7f, 1.0f, 1.0f),
        };
        public static readonly int[] RampMin = { 5, 5, 5, 6, 6, 6, 6 };
        public static readonly int[] RampSum = { 16, 17, 17, 18, 19, 19, 20 };
        /// <summary>(hand decoys: none since the room layouts, 2026-12-08; see USE_LIB)</summary>
        public static readonly int[] RampDecoys = { 0, 0, 0, 0, 0, 0, 0 };
        /// <summary>a way up is a generated chain of perches (else a hand piece)</summary>
        public static readonly double[] ChainP = { 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0 };
        /// <summary>false chains: they look like the real ones and end in the air</summary>
        public static readonly int[] FalseN = { 4, 4, 4, 5, 5, 5, 6 };
        /// <summary>a chain link is a pull-up (else a jump across a gap)</summary>
        public static readonly double[] MantleP = { 0.6, 0.55, 0.5, 0.45, 0.4, 0.35, 0.3 };
        /// <summary>... or a rope to climb (from 2 m up)</summary>
        public static readonly double[] RopeP = { 0.0, 0.1, 0.15, 0.2, 0.25, 0.3, 0.3 };
        /// <summary>... or a jump down to a lower perch (a longer way)</summary>
        public static readonly double[] DropP = { 0.0, 0.0, 0.06, 0.08, 0.1, 0.12, 0.14 };
        /// <summary>a false chain's perches over 2.5 m stay this far from the real ways up</summary>
        public const double FalseAway = 2.8;
        /// <summary>procgen.gd:86 WAYS: per floor, the kinds of its three ways up.</summary>
        public static readonly string[][] WaysOf =
        {
            new[] { "safe", "safe", "fast" }, new[] { "safe", "safe", "fast" }, new[] { "long1", "fast", "fast" }, new[] { "long1", "fast", "fast" },
            new[] { "long1", "fast", "fast" }, new[] { "long2", "fast", "fast" }, new[] { "long2", "fast", "fast" },
        };
        /// <summary>placed in this order (the biggest first)</summary>
        public static readonly GdDict<string, int> WayOrder = new GdDict<string, int> { ["long2"] = 0, ["long1"] = 1, ["fast"] = 2, ["safe"] = 3 };
        public static readonly int[] HardMin = { 0, 0, 1, 1, 1, 2, 2 };
        /// <summary>the fast way is at least this much quicker (estimated) than the safe one</summary>
        public const double FastGain = 0.3;
        /// <summary>the highest take-off for a jump</summary>
        public const double JumpTop = 5.3;
        public const double Iso = 3.0;
        public const double IsoUp = 3.5;
        public const double RopeUp = 3.3;
        public const double BandDy = 1.0;
        /// <summary>dead ends a floor keeps (hand decoys and false chains)</summary>
        public const int MinDecoys = 3;
        /// <summary>surfaces under this are floor clutter (you walk over them): not in the band rule</summary>
        public const double Elev = 1.2;
        public const double HungMin = 3.0;
        public const double UpP = 0.45;
        public const double FalsePerchMax = 2.6;
        public const int FillMax = 16;
        public const double TallDead = 3.6;
        /// <summary>where things go (furniture stands against the walls: rooms.gd WALL_GAP)</summary>
        public static readonly Rect2 RoomIn = new Rect2(-12.47f, -7.47f, 24.94f, 14.94f);
        /// <summary>_free() for the room's furniture: it may stand under a thing hung over it with HEAD_ROOM to spare.</summary>
        public const double HeadRoom = 2.4;
        public static readonly Vector2[] Dirs = { new Vector2(1, 0), new Vector2(0, 1), new Vector2(-1, 0), new Vector2(0, -1) };
        /// <summary>A dead-end check may go this far back down.</summary>
        public const double DropBack = 1.02;
        /// <summary>procgen.gd:1427 PAL: colours per theme.</summary>
        public static readonly Rgba[][] Pal =
        {
            new[] { new Rgba(0.45f, 0.48f, 0.52f), new Rgba(0.78f, 0.16f, 0.14f), new Rgba(0.55f, 0.38f, 0.22f), new Rgba(0.3f, 0.45f, 0.3f), new Rgba(0.85f, 0.65f, 0.2f) },
            new[] { new Rgba(0.95f, 0.95f, 0.92f), new Rgba(0.5f, 0.75f, 0.92f), new Rgba(0.55f, 0.38f, 0.22f), new Rgba(0.85f, 0.35f, 0.3f) },
            new[] { new Rgba(0.95f, 0.35f, 0.3f), new Rgba(0.3f, 0.7f, 0.95f), new Rgba(0.98f, 0.85f, 0.25f), new Rgba(0.4f, 0.85f, 0.4f), new Rgba(0.75f, 0.45f, 0.9f) },
            new[] { new Rgba(0.95f, 0.96f, 0.97f), new Rgba(0.6f, 0.85f, 0.9f), new Rgba(0.7f, 0.7f, 0.72f), new Rgba(0.55f, 0.38f, 0.22f) },
            new[] { new Rgba(0.32f, 0.2f, 0.12f), new Rgba(0.35f, 0.5f, 0.78f), new Rgba(0.6f, 0.55f, 0.4f), new Rgba(0.75f, 0.2f, 0.25f) },
            new[] { new Rgba(0.32f, 0.2f, 0.12f), new Rgba(0.6f, 0.2f, 0.2f), new Rgba(0.2f, 0.35f, 0.6f), new Rgba(0.25f, 0.5f, 0.3f), new Rgba(0.55f, 0.38f, 0.22f) },
            new[] { new Rgba(0.45f, 0.3f, 0.2f), new Rgba(0.62f, 0.46f, 0.28f), new Rgba(0.5f, 0.36f, 0.22f), new Rgba(0.4f, 0.3f, 0.22f) },
        };

        // the floor being made
        public List<RectTop> IsoList = new List<RectTop>();     // _iso: the perches past a long jump (and the fast way's high ropes)
        public List<RectTop> Wayp = new List<RectTop>();        // _wayp: every perch of the generated ways up (the band rule)
        public List<RectTop> ElevList = new List<RectTop>();    // _elev: every surface / climb of the ways up placed so far
        public LavaRooms? Rm;                                    // _rm: the room being furnished
        public List<RectTop> High = new List<RectTop>();        // _high: Rect2 -> top of the things hung over head height

        /// <summary>game.gd HOLES (the fallback).</summary>
        public List<List<List<double>>> ClassicHoles;

        /// <summary>game.gd:115 HOLES: the classic rooms' hatches [x, z, w, d], per theme (procgen.gd's fallback).</summary>
        public static List<List<List<double>>> GameHoles() => new List<List<List<double>>>
        {
            H(new[] { -10.6, -6.8, 1.6, 1.4 }, new[] { 3.4, -2.0, 1.6, 1.6 }, new[] { 10.9, 4.0, 1.4, 1.6 }),     // garage: rack ladder, loft rope, shelving rim
            H(new[] { -0.2, -6.8, 1.6, 1.4 }, new[] { -11.9, 1.5, 1.2, 1.6 }, new[] { 6.0, 3.5, 1.6, 1.6 }),      // kitchen: cabinet rim, tile holds, pot-rack rope
            H(new[] { 11.9, -3.6, 1.2, 1.6 }, new[] { -6.0, 4.0, 1.6, 1.6 }, new[] { 2.5, -4.0, 1.4, 1.4 }),      // kids: bunk ladder, toy-block rim, climbing-frame rope
            H(new[] { -9.0, -6.8, 1.6, 1.4 }, new[] { 4.0, 6.8, 1.6, 1.4 }, new[] { 9.0, 1.0, 1.4, 1.4 }),        // laundry: shelf rim, drying-loft ladder, drain pipe
            H(new[] { 3.0, -6.8, 1.4, 1.4 }, new[] { -4.0, 0.5, 1.6, 1.6 }, new[] { 11.8, 4.5, 1.4, 1.6 }),       // living: bookcase holds, chandelier rim, chimney ladder
            H(new[] { -11.8, -3.0, 1.4, 1.6 }, new[] { 6.4, -1.5, 1.4, 1.4 }, new[] { -2.0, 6.8, 1.4, 1.4 }),     // library: gallery ladder, stacks rim, balcony holds
            H(new[] { -6.0, -3.6, 1.4, 1.4 }, new[] { 8.0, 3.5, 1.4, 1.4 }, new[] { 11.8, -5.0, 1.4, 1.6 }),      // attic: beam rope, crate rim, chimney ladder
        };

        static List<List<double>> H(params double[][] hs)
        {
            var output = new List<List<double>>();
            foreach (var h in hs)
                output.Add(new List<double>(h));
            return output;
        }

        /// <summary>procgen.gd:119 _init(holes).</summary>
        public LavaProcgen(List<List<List<double>>> holes)
        {
            ClassicHoles = holes;
        }

        static double Sn(double x, double step) => GdMath.Snapped(x, step);
        static double Absf(double x) => Math.Abs(x);
        static Vector2 V2(double x, double y) => new Vector2((float)x, (float)y);
        static double Dot(Vector2 a, Vector2 b) => (float)((float)(a.X * b.X) + (float)(a.Y * b.Y));
        static bool IsVeh(string id) => Array.IndexOf(LavaRooms.Vehicles, id) >= 0;

        /// <summary>Rect2.encloses (float32 sums).</summary>
        public static bool Encloses(Rect2 outer, Rect2 r) =>
            r.Position.X >= outer.Position.X && r.Position.Y >= outer.Position.Y
            && (float)(r.Position.X + r.Size.X) <= (float)(outer.Position.X + outer.Size.X)
            && (float)(r.Position.Y + r.Size.Y) <= (float)(outer.Position.Y + outer.Size.Y);

        /// <summary>_high.has(r) / _high[r] (exact Rect2 equality, like a Dictionary keyed by Rect2).</summary>
        int HighIndex(Rect2 r)
        {
            for (int i = 0; i < High.Count; i++)
            {
                var h = High[i].R;
                if (h.Position == r.Position && h.Size == r.Size)
                    return i;
            }
            return -1;
        }

        /// <summary>_high[r] = top.</summary>
        void SetHigh(Rect2 r, double top)
        {
            int i = HighIndex(r);
            if (i >= 0)
                High[i] = new RectTop(r, top);
            else
                High.Add(new RectTop(r, top));
        }

        // ------------------------------------------------------------------ the layout

        /// <summary>procgen.gd:127 floor_order: the theme on each floor: garage, five shuffled, attic.</summary>
        public static List<int> FloorOrder(long tseed)
        {
            if (tseed == 0)
                return new List<int> { 0, 1, 2, 3, 4, 5, 6 };
            var r = new Seeded(tseed, new object[] { "fil", "order" });
            var output = new List<int> { 0 };
            output.AddRange(r.Shuffled(new[] { 1, 2, 3, 4, 5 }));
            output.Add(6);
            return output;
        }

        /// <summary>procgen.gd:136 generate: the whole tower.</summary>
        public LavaTower Generate(long tseed)
        {
            var order = FloorOrder(tseed);
            var floors = new List<LavaFloor>();
            var below = new List<List<double>>();
            for (int k = 0; k < NF; k++)
            {
                var f = GenFloor(tseed, k, order[k], below);
                floors.Add(f);
                below = f.Holes;
            }
            return new LavaTower { Seed = tseed, Order = order, Floors = floors };
        }

        /// <summary>procgen.gd:147 gen_floor.</summary>
        public LavaFloor GenFloor(long tseed, int k, int theme, List<List<double>> below)
        {
            var fails = new GdDict<string, int>();
            for (int att = 0; att < MaxAtt; att++)
            {
                var rng = new Seeded(tseed, new object[] { "fil", k, Themes[theme], att });
                var f = TryFloor(rng, k, theme, below);
                if (f.Why != null)
                {
                    fails[f.Why] = fails.Get(f.Why, 0) + 1;
                    continue;
                }
                f.Attempt = att;
                f.Fails = fails;
                return f;
            }
            var holes = new List<List<double>>();
            foreach (var h in ClassicHoles[theme])
                holes.Add(new List<double>(h));
            return new LavaFloor { Theme = theme, Fallback = true, Holes = holes, Attempt = MaxAtt, Fails = fails };
        }

        static LavaFloor Fail(string why) => new LavaFloor { Why = why };

        /// <summary>procgen.gd:163 _try_floor.</summary>
        public LavaFloor TryFloor(Seeded rng, int k, int theme, List<List<double>> below)
        {
            var reserved = new List<Rect2>();
            foreach (var h in below)
                reserved.Add(HoleRect(h).Grow(1.0f));   // people come up there: keep the column clear
            foreach (var a in Arrivals(k, below))
                reserved.Add(new Rect2(a - new Vector2(0.7f, 0.7f), new Vector2(1.4f, 1.4f)));   // (and where they step off it)
            if (k == 0)
                reserved.Add(Spawn);
            foreach (var cam in CamKeep)   // (two spots kept clear: the room previews' eye-level cameras stand there)
                reserved.Add(new Rect2(cam - new Vector2(0.9f, 0.9f), new Vector2(1.8f, 1.8f)));
            var used = new List<Rect2>();
            var routeRects = new List<Rect2>();
            var holes = new List<List<double>>();
            var recs = new List<Rec>();
            var routes = new List<List<Waypoint>>();
            var decoys = new List<LavaDecoy>();
            var ids = new List<string>();
            var ways = new List<string>();
            IsoList = new List<RectTop>();
            Wayp = new List<RectTop>();
            ElevList = new List<RectTop>();
            Rm = new LavaRooms(theme, rng);
            High = new List<RectTop>();
            var kinds = new List<string>(WaysOf[k]);
            GdSort.Custom(kinds, (a, b) => WayOrder[a] < WayOrder[b]);
            int handN = 0;
            foreach (var kd in kinds)
                if (kd == "safe" && !rng.Chance(ChainP[k]))
                    handN += 1;
            if (handN > 0)   // (CHAIN_P is 1.0 everywhere: the hand pieces are not ported, see the header)
                throw new NotSupportedException("procgen.gd hand pieces (USE_LIB / CHAIN_P < 1) are not ported");
            foreach (var kd in kinds)
            {
                var it = Way(rng, k, theme, kd, used, reserved, holes, routeRects);
                if (it == null)
                    return Fail(GdFormat.F("no room for a %s way", kd));
                used.AddRange(it.Rects);
                routeRects.AddRange(it.Rects);
                holes.Add(it.Hole);
                recs.AddRange(it.Recs);
                routes.AddRange(it.Routes);
                ids.Add("way." + kd);
                ways.Add(kd);
            }
            // (the hand decoys and props: USE_LIB is false, no draws)
            var extra = new List<LavaItem>();
            for (int j = 0; j < FalseN[k]; j++)
            {
                var it = Way(rng, k, theme, "false", used, reserved, holes, routeRects);
                if (it != null)
                {
                    used.AddRange(it.Rects);
                    extra.Add(it);
                }
            }
            if (extra.Count + decoys.Count < 1)
                return Fail(GdFormat.F("too few dead ends (%d)", extra.Count + decoys.Count));
            // The room's own furniture (rooms.gd PLAN)
            var sets = new List<Rect2>();
            foreach (var g in LavaCatalogue.Plan[theme])
            {
                var it = RoomGroup(rng, k, theme, g, used, reserved, holes, routeRects, sets);
                if (it != null)
                {
                    used.AddRange(it.Rects);
                    extra.Add(it);
                    if (g.Kind == "set")
                        sets.Add(it.Rects[0]);
                }
            }
            extra.AddRange(FillWalls(rng, theme, used, reserved, routeRects));
            // Validate everything; an extra that spoils the floor goes (see procgen.gd:269)
            bool coreOk = false;
            int dropped = 0;
            for (int passI = 0; passI < 40; passI++)
            {
                var rep = CheckWith(k, recs, decoys, extra, extra.Count, holes, routes, ways, below);
                if (rep.Why == null && rep.Ndec < MinDecoys)
                    return Fail(GdFormat.F("too few dead ends (%d)", rep.Ndec));
                if (rep.Why == null)
                {
                    var allRecs = new List<Rec>(recs);
                    var allDec = new List<LavaDecoy>(decoys);
                    foreach (var it in extra)
                    {
                        allRecs.AddRange(it.Recs);
                        allDec.AddRange(it.Decoys);
                    }
                    return new LavaFloor
                    {
                        Theme = theme, Fallback = false, Holes = holes, Recs = allRecs, Routes = routes, Decoys = allDec,
                        Moves = rep.Moves, Best = rep.Best, Pieces = ids, Extras = extra.Count, Dropped = dropped, Ways = ways,
                        Hard = rep.Hard, HardRoute = rep.HardRoute, DecoysOpen = rep.DecoysOpen, TSafe = rep.TSafe, TFast = rep.TFast,
                        HSafe = rep.HSafe, HFast = rep.HFast, SafeMoves = rep.SafeMoves, FastMoves = rep.FastMoves,
                    };
                }
                if (extra.Count == 0)
                    return Fail(rep.Why!);
                if (rep.Decoy.HasValue && rep.Own >= 0)
                {
                    extra.RemoveAt(rep.Own);
                    dropped += 1;
                    continue;
                }
                if (!coreOk)
                {
                    var rc = CheckWith(k, recs, decoys, extra, 0, holes, routes, ways, below);
                    if (rc.Why != null)
                        return Fail(rc.Why);
                    coreOk = true;
                }
                int lo = 0;
                int hi = extra.Count;
                while (hi - lo > 1)
                {
                    int mid = (lo + hi) / 2;
                    if (CheckWith(k, recs, decoys, extra, mid, holes, routes, ways, below).Why != null)
                        hi = mid;
                    else
                        lo = mid;
                }
                extra.RemoveAt(hi - 1);
                dropped += 1;
            }
            return Fail("extras never settled");
        }

        /// <summary>procgen.gd:310 _check_with: validate() and the walk check on the core and the first m extras.</summary>
        public LavaReport CheckWith(int k, List<Rec> recs, List<LavaDecoy> decoys, List<LavaItem> extra, int m, List<List<double>> holes,
            List<List<Waypoint>> routes, List<string> ways, List<List<double>> below)
        {
            var allRecs = new List<Rec>(recs);
            var allDec = new List<LavaDecoy>(decoys);
            var own = new List<int>();
            foreach (var d in decoys)
                own.Add(-1);
            for (int x = 0; x < m; x++)
            {
                allRecs.AddRange(extra[x].Recs);
                foreach (var d in extra[x].Decoys)
                {
                    allDec.Add(d);
                    own.Add(x);
                }
            }
            var rep = Validate(k, allRecs, holes, routes, allDec, ways, Arrivals(k, below));
            if (rep.Why == null)
            {
                var wk = WalkCheck(k, allRecs, routes, below);
                if (wk != null)
                    rep = new LavaReport { Why = wk };
            }
            rep.Ndec = allDec.Count;
            if (rep.Decoy.HasValue)
                rep.Own = own[rep.Decoy.Value];
            return rep;
        }

        /// <summary>procgen.gd:476 hole_rect: [x, z, w, d] -> the hatch's rect.</summary>
        public static Rect2 HoleRect(IReadOnlyList<double> h) =>
            new Rect2((float)(h[0] - h[2] * 0.5), (float)(h[1] - h[3] * 0.5), (float)h[2], (float)h[3]);

        /// <summary>procgen.gd:1488 arrivals: where people come onto floor k.</summary>
        public static List<Vector2> Arrivals(int k, List<List<double>> below)
        {
            if (k == 0)
                return new List<Vector2> { Spawn.GetCenter() };
            var output = new List<Vector2>();
            foreach (var h in below)
            {
                var hc = new Vector2((float)h[0], (float)h[1]);
                output.Add(hc + (Absf(hc.X) / LavaCtx.HX > Absf(hc.Y) / LavaCtx.HZ ? new Vector2(-Math.Sign(hc.X), 0.0f) : new Vector2(0.0f, -Math.Sign(hc.Y))) * 1.7f);
            }
            return output;
        }

        /// <summary>procgen.gd:492 _ident: a Ctx that places things where they are written.</summary>
        static LavaCtx Ident()
        {
            var c = new LavaCtx();
            c.Setup("n", "n", 1.0, 0.0, 0.0, 1.0);
            return c;
        }
    }
}
