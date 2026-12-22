using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Kart
{
    /// <summary>The national park, the 2026-12-21 rework of park.gd (no longer Pinecone Park; the bends, the trail and the jump are
    /// its, the hills aren't): autumn, tourists, and wildlife that has had enough. From the park gate on its shelf, through the
    /// campground, round the switchback (or up the hikers' trail, which the stampede fills), through a hollow redwood to the
    /// lookout, down through the bear's cave and the big downhill to the valley floor, round the lake (or over it, with a boost),
    /// over the covered bridge and up home. The road and the land are one heightmap, as they were: one height per spot, so the
    /// redwood, the cave and the bridge are <see cref="KartTrack.Shells"/> standing on it. +Z is south, 0 = the valley floor.
    /// Metres; every hazard runs off the race clock.</summary>
    public sealed class ParkTrack : KitTrack
    {
        /// <summary>The stampede: every HerdPeriod s, the ground first shakes at HerdPhase, HerdWarn s of it, HerdOn s of bison.</summary>
        public const double HerdPeriod = 33.0, HerdPhase = 15.0, HerdWarn = 3.0, HerdOn = 9.0;
        public const double Cell = 3.0;
        public const int NX = 86, NZ = 96;
        public static readonly Vector2 Origin = V(-114.0, -186.0);
        /// <summary>The lake: water where the ground is under WaterY; a kart is in it for good inside PondR.</summary>
        public const double PondR = 6.8, WaterY = -0.7, Shore = 0.2;
        public static readonly Vector2 Pond = V(78, 4);
        /// <summary>The jump: its ramp runs RampLen m up to RampTop, along JumpDir, its lip RampRise over the shore.</summary>
        public static readonly Vector2 RampTop = V(78, -2.95), JumpDir = V(0, 1);
        public const double RampLen = 6.0, RampRise = 1.33, RampW = 6.0;
        /// <summary>The river, out of the lake, under the bridge and away south: its middle, in XZ.</summary>
        public static readonly Vector2[] River = { V(70, 10), V(62, 25), V(60, 39.5), V(57, 58), V(60, 96) };
        /// <summary>For the view: the campground beside the road, the lookout's platform, the park gate's booths.</summary>
        public static readonly Rect2 Campground = new Rect2(V(-62, -66), V(32, 15)), Lookout = new Rect2(V(-16, -146), V(16, 10)), Gate = new Rect2(V(8, 6), V(6, 14));
        /// <summary>The whoops on the big downhill, metres round the lap, and their height.</summary>
        public static readonly double[] Whoops = { 344.0, 369.0, 387.0 };
        public const double WhoopH = 0.55;

        /// <summary>The road's height round the lap (m round, m up), straight between, before it's rounded off.</summary>
        static readonly (double S, double Y)[] Knots =
        {
            (0, 8), (28, 8), (58, 9.4), (118, 15.8), (145, 17.6), (182, 19.2), (228, 24), (256, 24), (300, 18.5), (340, 13), (393, 4.7), (414, 3.6),
            (437, 0.2), (561, 0.2), (584, 4.3), (604, 5.8), (618, 8), (1000, 8),
        };

        /// <summary>The heightmap, x fastest.</summary>
        public float[] H = new float[0];
        /// <summary>Road height every 2 m along the lap.</summary>
        public List<double> ProfTab = new List<double>();
        List<double> _cum = new List<double>();

        protected override void Define()
        {
            Id = "park";
            Title = "STAMPEDE VALLEY";
            Blurb = "Stampede Valley: through a giant tree, past a bear, down to the lake. When the ground shakes, stay off the hikers' trail.";
            W = 10.0;
            Wp = new List<Vector2> { V(0, 0), V(0, -36), V(-6, -62),
                // the campground, the switchback, the redwood, the lookout
                V(-28, -74), V(-58, -76), V(-73, -82), V(-77, -92), V(-70, -102), V(-48, -107), V(-16, -108), V(4, -118), V(14, -136),
                // the cave, the big downhill
                V(38, -144), V(62, -132), V(74, -110), V(70, -86), V(80, -62), V(78, -40),
                // round the lake, the bridge
                V(92, -23), V(112, -7), V(114, 16), V(98, 34), V(74, 41), V(46, 38),
                // home
                V(30, 53), V(21, 59), V(12, 59), V(4, 51), V(0, 30) };
            Cps = new List<int> { 0, 2, 8, 11, 14, 17, 23, 26 };
            var trail = Sc("trail", 5.0, 3, 8, 0.85, 0.4, -1, V(-50, -76), V(-54, -84), V(-56, -94), V(-52, -106));
            trail.Flat = true;
            var jump = Sc("jump", 6.0, 17, 22, 1.0, 0.0, -1, V(78, -16), RampTop, V(78, 22), V(77, 36));
            jump.Flat = false;
            Shortcuts = new List<KartShortcut> { trail, jump };
            Shells = new List<KartShell>
            {
                new KartShell { Id = "redwood", S0 = LapAt(8, 0.14), S1 = LapAt(8, 0.88), HalfW = 9.0, High = 20.0 },
                new KartShell { Id = "cave", S0 = LapAt(12, 0.3), S1 = LapAt(14, 0.18), HalfW = 9.0, High = 16.0 },
                new KartShell { Id = "bridge", S0 = LapAt(22, 0.13), S1 = LapAt(22, 0.85), HalfW = 8.0, High = 9.0 },
            };
            Pads = new List<KartPad> { PadAt(1, 0.1), PadAt(11, 0.6), PadAt(28, 0.4), JumpS(160) }   /* (over the pine cone) */;
            BoxRows = new List<BoxRow> { R(0, 1, 0.7), R(8, 9, 0.6), R(14, 15, 0.5), R(22, 23, 0.5) };
            RowCands = new List<RowCand> { C(0, 1, 0.7, 0), C(8, 9, 0.6, 0), C(14, 15, 0.5, 0), C(22, 23, 0.5, 0), C(4, 5, 0.4, 0), C(12, 13, 0.6, 0),
                C(5, 6, 0.6, 0), C(27, 28, 0.4, 0), C(10, 11, 0.4, 0) };
            CurbProps = new List<CurbProp> { P(1, 0.4, 1.0), P(9, 0.2, -1.0), P(12, 0.4, 1.0), P(22, 0.5, -1.0), P(27, 0.6, 1.0) };
            FallY = WaterY - 0.4;
            Offroad = 0.6;
            NoScenery = new List<Rect2> { Campground, Lookout, Gate };
            DefineHazards();
            DefineSlots();
            MakeGround();
        }

        void Add(string id, Vector2 a, Vector2 b, double r, double period, double phase, double warn, double on, bool sway = false, string effect = "spin")
            => Hazards.Add(new KartHazard { Id = id, A = a, B = b, R = r, Period = period, Phase = phase, Warn = warn, On = on, Sway = sway, Effect = effect });

        void Stay(string id, int seg, double t, double lat, double r, double period, double phase, double warn, double on, string effect = "spin")
            => Add(id, On(seg, t, lat), On(seg, t, lat), r, period, phase, warn, on, false, effect);

        void DefineHazards()
        {
            Erupt = new KartHazard { Id = "stampede", Period = HerdPeriod, Phase = HerdPhase, Warn = HerdWarn, On = HerdOn };
            // the campground: raccoons making off with a picnic, a camper backing out
            Add("raccoons", On(2, 0.5, -9.0), On(2, 0.5, 9.0), 1.1, 9.0, 4.0, 1.4, 3.0);
            Add("camper", On(3, 0.55, 9.5), On(3, 0.55, 2.8), 2.0, 10.0, 1.0, 1.5, 4.0, true);
            // the woods: pine cones the size of a kart
            Stay("pinecone", 7, 0.35, -2.9, 1.7, 7.0, 2.0, 1.4, 2.0);
            Stay("pinecone", 9, 0.5, 2.9, 1.7, 7.0, 5.5, 1.4, 2.0);
            // the cave: the bear, on the outside of the bend
            Stay("bear", 13, 0.45, -3.1, 2.2, 7.0, 1.0, 1.5, 1.8);
            // the big downhill: a log rolling down one side of it, a little further out all the way
            var d = (Wp[16] - Wp[15]).Normalized();
            Hazards.Add(new KartHazard { Id = "log", A = On(15, 0.1, 2.4), B = On(15, 0.95, 2.8), Dir = new Vector2(-d.Y, d.X), HalfL = 2.2, HalfW = 0.6,
                Period = 9.0, Phase = 3.0, Warn = 1.5, On = 2.6 });
            // the lake meadow
            Stay("hot_spring", 19, 0.5, -2.9, 2.1, 8.0, 2.0, 1.5, 2.2);
            Stay("geese", 21, 0.5, 2.8, 1.9, 8.0, 5.0, 1.4, 3.0);
            // the climb home
            Add("moose", On(23, 0.6, 10.0), On(23, 0.6, 2.2), 1.7, 9.0, 0.0, 1.5, 3.0, true);
            Stay("mud", 24, 0.5, -2.8, 1.9, 8.0, 4.0, 1.4, 4.0, "slick");
            // the stampede: bison out of the woods, over the road one behind the other (there's always a gap between two), and the
            // rest of the herd along the hikers' trail
            var at = new[] { (16, 0.25), (16, 0.65), (17, 0.15), (17, 0.6), (18, 0.1), (18, 0.5), (18, 0.9), (20, 0.2), (20, 0.7) };
            for (int k = 0; k < at.Length; k++)
                Add("bison", On(at[k].Item1, at[k].Item2, -9.0), On(at[k].Item1, at[k].Item2, 9.0), 1.25, HerdPeriod, HerdPhase + 0.45 * k, HerdWarn, 3.4);
            var l = new[] { V(-54, -84.5), V(-56, -94), V(-55.2, -97) };   // (the trail between the two roads' edges)
            for (int k = 0; k < l.Length - 1; k++)
                Hazards.Add(new KartHazard { Id = "herd", A = l[k].Lerp(l[k + 1], 0.5), B = l[k].Lerp(l[k + 1], 0.5), Dir = (l[k + 1] - l[k]).Normalized(),
                    HalfL = l[k].DistanceTo(l[k + 1]) * 0.5, HalfW = 2.5, Shortcut = 0, Period = HerdPeriod, Phase = HerdPhase, Warn = HerdWarn, On = HerdOn });
        }

        void DefineSlots()
        {
            Slots = new List<KartSlot>
            {
                new KartSlot("bison", "bison", 9, 3.0, 2.0, 1.3, "gallops from its hazard's A to B in 3.4 s, head down; grazes at A before the shaking starts"),
                new KartSlot("bison_herd", "herd", 8, 3.0, 2.0, 1.3, "packs the hikers' trail in the stampede, two abreast, trotting; grazes inside the switchback the rest of the time"),
                new KartSlot("bison_far", "", 14, 3.0, 2.0, 1.3, "grazes in the lake meadow; runs with the others in the stampede, off the road"),
                new KartSlot("bear", "bear", 1, 2.6, 2.8, 1.8, "asleep against the cave wall; rears up in the warning, swipes over its spot, lies down again"),
                new KartSlot("moose", "moose", 1, 2.8, 2.6, 1.2, "steps out of the trees, charges out to its spot and backs off (the hazard's sway)"),
                new KartSlot("raccoon", "raccoons", 3, 0.8, 0.5, 0.4, "three in a row carrying a cool box, from the campground over the road and back into the woods"),
                new KartSlot("goose", "geese", 6, 0.8, 0.9, 0.5, "a gang on one side of the road: struts, then flaps and hisses while it's on"),
                new KartSlot("deer", "", 5, 1.6, 1.5, 0.5, "stands at the wood's edge, looks up, bounds off when a kart is near"),
                new KartSlot("eagle", "", 2, 0.9, 0.5, 2.2, "circles over the lookout, 12 m up"),
                new KartSlot("squirrel", "", 8, 0.4, 0.4, 0.2, "runs up a trunk when a kart is near"),
                new KartSlot("tourist", "", 20, 0.5, 1.8, 0.6, "round the campground, the gate, the lookout: takes photos; runs in circles in the stampede; dives aside for a kart"),
                new KartSlot("camper_driver", "camper", 1, 0.5, 1.8, 0.6, "at the camper's wheel, looking the wrong way"),
                new KartSlot("picnicker", "", 4, 0.5, 1.8, 0.6, "at the campground's tables; chases the raccoons as far as the road's edge"),
                new KartSlot("ranger", "", 2, 0.5, 1.9, 0.6, "one at the gate waving a flag, one at the lookout pointing at the herd"),
            };
        }

        /// <summary>The ramp, and the hazards that are always there.</summary>
        public override List<(Vector2 A, Vector2 B)> KeepAway()
        {
            var o = CrosserKeep();
            o.Add((RampTop - JumpDir * (float)RampLen, RampTop));
            foreach (var h in Hazards)
                o.Add((h.A, h.B));
            return o;
        }

        // ------------------------------------------------------------------ the land

        public override bool IsWater(Vector2 p) => p.DistanceTo(Pond) < PondR;

        /// <summary>The road's height s metres round the lap by the plan: the knots rounded off over 14 m either way, the whoops on
        /// top.</summary>
        double Plan(double s, double lap)
        {
            double acc = 0.0, w = 0.0;
            for (int k = -14; k <= 14; k++)
            {
                double g = 1.0 - Math.Abs(k) / 15.0, x = GdMath.FPosMod(s + k, lap);
                int i = 0;
                while (Knots[i + 1].S <= x)
                    i++;
                acc += g * GdMath.Lerp(Knots[i].Y, Knots[i + 1].Y, (x - Knots[i].S) / (Knots[i + 1].S - Knots[i].S));
                w += g;
            }
            double y = acc / w;
            foreach (double z in Whoops)
                y += WhoopH * Math.Exp(-(s - z) * (s - z) / (2.0 * 4.5 * 4.5));
            return y;
        }

        /// <summary>The road height s metres along the lap.</summary>
        public double ProfAt(double s)
        {
            int n = ProfTab.Count;
            double f = GdMath.FPosMod(s, _cum[Wp.Count]) / 2.0;
            int j = (int)Math.Floor(f);
            return GdMath.Lerp(ProfTab[j % n], ProfTab[(j + 1) % n], f - j);
        }

        /// <summary>The road's height where it's nearest p.</summary>
        double RoadH(Vector2 p)
        {
            int i = RoadDist(p).I;
            return ProfAt(GdMath.Lerp(_cum[i], _cum[i + 1], Seg(p, Wp[i], Wp[(i + 1) % Wp.Count]).T));
        }

        /// <summary>The land, then the road and both shortcuts pressed into it (flat to 3.2 m past their edges, back to the land by 12),
        /// then the lake and the river dug out.</summary>
        void MakeGround()
        {
            int n = Wp.Count;
            _cum = new List<double> { 0.0 };
            for (int i = 0; i < n; i++)
                _cum.Add(_cum[i] + Wp[i].DistanceTo(Wp[(i + 1) % n]));
            double lap = _cum[n];
            ProfTab = new List<double>();
            for (int k = 0; k * 2.0 < lap; k++)
                ProfTab.Add(Plan(k * 2.0, lap));
            var lanes = new List<(Vector2 A, Vector2 B, double Ya, double Yb, double Hw, int Road)>();
            for (int i = 0; i < n; i++)
                lanes.Add((Wp[i], Wp[(i + 1) % n], _cum[i], _cum[i + 1], W * 0.5, i));
            // the trail: an even slope between the two roads; the jump's run-up and its landing
            var tr = Shortcuts[0].Pts;
            Vector2 t0 = tr[0] + (tr[1] - tr[0]).Normalized() * 6.0f, t1 = tr[3] + (tr[2] - tr[3]).Normalized() * 5.0f;   // (level across the roads themselves)
            Slope(lanes, Shortcuts[0].W * 0.5, RoadH(tr[0]), RoadH(t0), tr[0], t0);
            Slope(lanes, Shortcuts[0].W * 0.5, RoadH(t0), RoadH(t1), t0, tr[1], tr[2], t1);
            Slope(lanes, Shortcuts[0].W * 0.5, RoadH(t1), RoadH(tr[3]), t1, tr[3]);
            var ju = Shortcuts[1];
            var brow = V(78, -31);   // (it leaves the road level with it, then drops to the shore)
            Slope(lanes, ju.W * 0.5, RoadH(Wp[ju.From]), RoadH(Wp[ju.From]) - 0.4, Wp[ju.From], brow);
            Slope(lanes, ju.W * 0.5, RoadH(Wp[ju.From]) - 0.4, Shore, brow, V(78, -12));
            Slope(lanes, ju.W * 0.5, Shore, Shore, V(78, -12), RampTop);
            Slope(lanes, ju.W * 0.5, Shore, Shore, ju.Pts[2], ju.Pts[3], Wp[ju.To]);
            // the land follows the road's heights, the nearer the more
            var near = new List<(double X, double Z, double Y)>();
            for (double s = 0.0; s < lap; s += 6.0)
            {
                var p = At(s);
                near.Add((p.X, p.Y, ProfAt(s)));
            }
            H = new float[NX * NZ];
            for (int iz = 0; iz < NZ; iz++)
                for (int ix = 0; ix < NX; ix++)
                {
                    var p = V(Origin.X + ix * Cell, Origin.Y + iz * Cell);
                    double a = 0.0, b = 0.0;
                    foreach (var (x, z, h) in near)
                    {
                        double q = (p.X - x) * (p.X - x) + (p.Y - z) * (p.Y - z) + 60.0;
                        double w = 1.0 / (q * Math.Sqrt(q));
                        a += w * h;
                        b += w;
                    }
                    double y = a / b, best = 1e9, want = 0.0, road = 1e9;
                    foreach (var l in lanes)
                    {
                        var r = Seg(p, l.A, l.B);
                        double e = r.D - l.Hw;
                        if (l.Road >= 0)
                            road = Math.Min(road, e);
                        if (e >= best)
                            continue;
                        best = e;
                        want = l.Road >= 0 ? ProfAt(GdMath.Lerp(l.Ya, l.Yb, r.T)) : GdMath.Lerp(l.Ya, l.Yb, r.T);
                    }
                    y = GdMath.Lerp(want, y, GdMath.SmoothStep(3.2, 12.0, best));
                    double river = 1e9;
                    for (int k = 0; k < River.Length - 1; k++)
                        river = Math.Min(river, Seg(p, River[k], River[k + 1]).D);
                    y = GdMath.Lerp(y, Shore - 1.3, (1.0 - GdMath.SmoothStep(2.0, 8.0, river)) * GdMath.SmoothStep(3.2, 8.0, road));
                    double pd = p.DistanceTo(Pond);
                    if (pd < PondR + 6.0)
                        y = Math.Min(y, Shore - 2.6 * (1.0 - GdMath.SmoothStep(PondR - 3.0, PondR + 6.0, pd)));
                    H[iz * NX + ix] = (float)y;
                }
        }

        /// <summary>A lane along pts, its height going evenly from ya to yb.</summary>
        static void Slope(List<(Vector2 A, Vector2 B, double Ya, double Yb, double Hw, int Road)> o, double hw, double ya, double yb, params Vector2[] pts)
        {
            double len = 0.0, s = 0.0;
            for (int i = 0; i < pts.Length - 1; i++)
                len += pts[i].DistanceTo(pts[i + 1]);
            for (int i = 0; i < pts.Length - 1; i++)
            {
                double e = s + pts[i].DistanceTo(pts[i + 1]);
                o.Add((pts[i], pts[i + 1], GdMath.Lerp(ya, yb, s / len), GdMath.Lerp(ya, yb, e / len), hw, -1));
                s = e;
            }
        }

        Vector2 At(double s)
        {
            int i = 0;
            while (i < Wp.Count - 1 && _cum[i + 1] <= s)
                i++;
            return Wp[i].Lerp(Wp[(i + 1) % Wp.Count], (s - _cum[i]) / (_cum[i + 1] - _cum[i]));
        }

        /// <summary>park.gd:195-204 ground_h: bilinear over the heightmap.</summary>
        public override double GroundH(Vector2 p)
        {
            double fx = ((double)p.X - Origin.X) / Cell, fz = ((double)p.Y - Origin.Y) / Cell;
            int ix = Math.Clamp((int)Math.Floor(fx), 0, NX - 2), iz = Math.Clamp((int)Math.Floor(fz), 0, NZ - 2);
            double tx = GdMath.Clamp(fx - ix, 0.0, 1.0), tz = GdMath.Clamp(fz - iz, 0.0, 1.0);
            int k = iz * NX + ix;
            return GdMath.Lerp(GdMath.Lerp(H[k], H[k + 1], tx), GdMath.Lerp(H[k + NX], H[k + NX + 1], tx), tz);
        }

        /// <summary>Up the jump's ramp.</summary>
        public override double SurfaceH(Vector2 p)
        {
            var d = p - (RampTop - JumpDir * (float)RampLen);
            double u = d.Dot(JumpDir) / RampLen;
            return u > 0.0 && u < 1.0 && Math.Abs(d.Dot(new Vector2(-JumpDir.Y, JumpDir.X))) < RampW * 0.5 ? Math.Max(GroundH(p), RampFootY + (RampLipY - RampFootY) * u) : GroundH(p);
        }

        /// <summary>How high the jump's ramp is over 0 at its foot and at its lip.</summary>
        public double RampFootY => GroundH(RampTop - JumpDir * (float)RampLen) - 0.08;
        public double RampLipY => Math.Max(GroundH(RampTop - JumpDir * 2.0f), WaterY + 0.4) + RampRise;
    }
}
