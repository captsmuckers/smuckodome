using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Kart
{
    /// <summary>
    /// P4-KART-02, one Smuckodome Grand Prix track (scripts/modes/kart/track.gd:1-280 and :341-366, the parts that are data
    /// and queries; the scenery is Unity's). A loop of waypoints with the finish line at wp[0] = the origin, heading
    /// -Z, the last ~25 m before the line running straight up x = 0 from the south (the starting grid). Subclasses
    /// (TrackData.Classic / TrackData.Kit) fill the data in <see cref="Define"/> and override the ground / water /
    /// hazard queries. Godot's Vector2 is 32-bit and its scalars 64-bit: this keeps the same split, so every query is
    /// bit-exact with track.gd (golden kart_track).
    /// </summary>
    public partial class KartTrack
    {
        public const double PadLen = 3.4, PadW = 3.2, ChevronArmLen = 1.35;

        public string Id = "", Title = "", Blurb = "";
        public double W = 11.0;
        public List<Vector2> Wp = new List<Vector2>();
        public List<double> Cum = new List<double>();
        public double LapLen;
        public List<int> Cps = new List<int>();
        public List<BoxRow> BoxRows = new List<BoxRow>();
        public int BoxN = 4;
        public List<KartShortcut> Shortcuts = new List<KartShortcut>();
        public List<CurbProp> CurbProps = new List<CurbProp>();
        public double FallY = -1.6;
        public double Offroad = 0.55;
        public int GridCols = 2;
        public List<KartPad> Pads = new List<KartPad>();
        public bool Night;
        /// <summary>The timed hazards (KartHazards.cs), all off the race clock; and the track's big event, if it has one (Mount
        /// Kaboom's eruption: a clock only, for the looks and sounds; it hits nothing itself).</summary>
        public List<KartHazard> Hazards = new List<KartHazard>();
        public KartHazard? Erupt;
        /// <summary>track.gd:410 row_cands (BoxRows.cs).</summary>
        public List<RowCand> RowCands = new List<RowCand>();
        /// <summary>track.gd:412 curb_flip: per curb prop, on the other curb (seeded; empty = as listed).</summary>
        public List<bool> CurbFlip = new List<bool>();
        public long BoxSeed;

        /// <summary>track.gd:48-56 setup: define(), the lap distances, the auto pads.</summary>
        public void Setup()
        {
            Define();
            Cum = new List<double> { 0.0 };
            int n = Wp.Count;
            for (int i = 0; i < n; i++)
                Cum.Add(Cum[i] + Wp[i].DistanceTo(Wp[(i + 1) % n]));
            LapLen = Cum[n];
            if (Pads.Count == 0)
                AutoPads();
        }

        /// <summary>track.gd:60-75 auto_pads: a pad 40 % of the way along each of the (up to) three longest
        /// straights (26 m or more, not the grid straight), on the centre line, unless it's over water.</summary>
        public void AutoPads()
        {
            int n = Wp.Count;
            var segs = new List<(double L, int I)>();
            for (int i = 0; i < n; i++)
            {
                Vector2 a = Wp[i], b = Wp[(i + 1) % n];
                if (a.DistanceTo(b) >= 26.0 && i != n - 1)
                    segs.Add((a.DistanceTo(b), i));
            }
            GdSort.Custom(segs, (x, y) => x.L > y.L);
            for (int k = 0; k < Math.Min(3, segs.Count); k++)
            {
                int i = segs[k].I;
                Vector2 a = Wp[i], b = Wp[(i + 1) % n];
                var c = a.Lerp(b, 0.4);
                if (IsWater(c))
                    continue;
                Pads.Add(new KartPad(c, (b - a).Normalized()));
            }
        }

        /// <summary>track.gd:79-87 on_pad: this spot (XZ, and the kart's height) is on a boost pad.</summary>
        public bool OnPad(Vector2 p, double y) => PadAt(p, y) >= 0;

        /// <summary>Which pad (-1 = none).</summary>
        public int PadAt(Vector2 p, double y)
        {
            for (int i = 0; i < Pads.Count; i++)
            {
                var pd = Pads[i];
                var rel = p - pd.C;
                if (Math.Abs(rel.Dot(pd.D)) < PadLen * 0.5 + 0.4 && Math.Abs(rel.Dot(new Vector2(-pd.D.Y, pd.D.X))) < PadW * 0.5 + 0.3
                        && Math.Abs(y - GroundH(pd.C) - 0.42) < 1.2)
                    return i;
            }
            return -1;
        }

        static double RadToDeg(double r) => r * (180.0 / Math.PI);
        static double DegToRad(double d) => d * (Math.PI / 180.0);

        /// <summary>track.gd:111-122 chevron_arms: the arms of one pad's three chevrons, each turned so its front end
        /// leans in toward the centre line (a "&gt;" along the push).</summary>
        public List<ChevronArm> ChevronArms(KartPad pd)
        {
            var c = pd.C;
            var d = pd.D;
            double yaw = RadToDeg(YawOf(d));
            var o = new List<ChevronArm>();
            for (int k = 0; k < 3; k++)
            {
                var at = c + d * (float)(k - 1) * 1.0f;
                foreach (double side in new[] { -1.0, 1.0 })
                    o.Add(new ChevronArm(at - d * 0.28f + new Vector2(-d.Y, d.X) * (float)side * 0.55f, yaw + side * 50.0, k));
            }
            return o;
        }

        /// <summary>track.gd:127-153 check_pad_arrows (lab kart_procgen): every chevron points the way its pad pushes,
        /// and that is the racing direction. "" = fine.</summary>
        public string CheckPadArrows()
        {
            for (int i = 0; i < Pads.Count; i++)
            {
                var d = Pads[i].D;
                var front = Vector2.Zero;
                var back = Vector2.Zero;
                foreach (var arm in ChevronArms(Pads[i]))
                {
                    var ax = new Vector2((float)-Math.Sin(DegToRad(arm.Yaw)), (float)-Math.Cos(DegToRad(arm.Yaw)));
                    front += arm.C + ax * (float)ChevronArmLen * 0.5f;
                    back += arm.C - ax * (float)ChevronArmLen * 0.5f;
                }
                double spreadF = 0.0, spreadB = 0.0;
                var perp = new Vector2(-d.Y, d.X);
                foreach (var arm in ChevronArms(Pads[i]))
                {
                    var ax = new Vector2((float)-Math.Sin(DegToRad(arm.Yaw)), (float)-Math.Cos(DegToRad(arm.Yaw)));
                    spreadF += Math.Abs((arm.C + ax * (float)ChevronArmLen * 0.5f - Pads[i].C).Dot(perp));
                    spreadB += Math.Abs((arm.C - ax * (float)ChevronArmLen * 0.5f - Pads[i].C).Dot(perp));
                }
                if ((front - back).Dot(d) <= 0.0 || spreadF >= spreadB)
                    return GdFormat.F("pad %d at %s points backwards", (long)i, GdFormat.Str(Pads[i].C));
                var rd = RoadDist(Pads[i].C);
                Vector2 a = Wp[rd.I], b = Wp[(rd.I + 1) % Wp.Count];
                if (d.Dot((b - a).Normalized()) < 0.7)
                    return GdFormat.F("pad %d at %s pushes against the racing line", (long)i, GdFormat.Str(Pads[i].C));
            }
            return "";
        }

        // ------------------------------------------------------------------ for subclasses (track.gd:156-200)

        /// <summary>The track's data (waypoints, checkpoints, rows, shortcuts...).</summary>
        protected virtual void Define() { }

        /// <summary>Things CPU karts steer round: (centre, radius). The moving hazards are the server's (Unity), so
        /// a track's own list is empty here unless it has fixed ones (Back Alley's truck).</summary>
        public virtual List<(Vector2 C, double R)> Obstacles() => new List<(Vector2, double)>();

        /// <summary>The engine's live obstacles (court.gd / park.gd / kit.gd obstacles(): Dad's van, the park mower, the
        /// crossers, where their props are now); when set, the CPU driver steers round these instead of
        /// <see cref="Obstacles"/>. A fresh list per call.</summary>
        public Func<List<(Vector2 C, double R)>>? LiveObstacles;

        /// <summary>CPU karts: wait here for now? (closed doors ahead...)</summary>
        public virtual bool BotHold(Vector2 p) => false;

        public virtual double GroundH(Vector2 p) => 0.0;

        /// <summary>Over water? (falling below fall_y here = splash and respawn)</summary>
        public virtual bool IsWater(Vector2 p) => false;

        /// <summary>Off the road but not grass (bridges, decks...)</summary>
        public virtual bool NoGrass(Vector2 p) => false;

        /// <summary>track.gd:431 keep_away: segments the box rows stay clear of (ramp lips, hedges, hazards' paths).</summary>
        public virtual List<(Vector2 A, Vector2 B)> KeepAway() => new List<(Vector2, Vector2)>();

        // ------------------------------------------------------------------ geometry helpers (track.gd:203-280)

        public static Vector3 W3(Vector2 p, double y = 0.0) => new Vector3(p.X, (float)y, p.Y);

        /// <summary>A point on the ground, dy above it.</summary>
        public Vector3 G3(Vector2 p, double dy = 0.0) => new Vector3(p.X, (float)(GroundH(p) + dy), p.Y);

        /// <summary>What lies or drives on the road at p: the ground, or a ramp built on it (the view's own; GroundH doesn't know it).</summary>
        public virtual double SurfaceH(Vector2 p) => GroundH(p);
        public Vector3 S3(Vector2 p, double dy = 0.0) => new Vector3(p.X, (float)(SurfaceH(p) + dy), p.Y);

        /// <summary>track.gd:213-216 seg: (distance from p to segment ab, t along it).</summary>
        public static (double D, double T) Seg(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            double t = GdMath.Clamp((p - a).Dot(ab) / Math.Max((double)ab.LengthSquared(), 0.0001), 0.0, 1.0);
            return (p.DistanceTo(a + ab * (float)t), t);
        }

        /// <summary>track.gd:220-228 road_dist: distance to the main road centre line and the segment it's nearest.</summary>
        public (double D, int I) RoadDist(Vector2 p)
        {
            double bd = 1e9;
            int bi = 0;
            int n = Wp.Count;
            for (int i = 0; i < n; i++)
            {
                var r = Seg(p, Wp[i], Wp[(i + 1) % n]);
                if (r.D < bd)
                {
                    bd = r.D;
                    bi = i;
                }
            }
            return (bd, bi);
        }

        /// <summary>track.gd:232-242 shortcut_dist: (distance to its centre line, shortcut index); (1e9, -1) if none.</summary>
        public (double D, int K) ShortcutDist(Vector2 p)
        {
            double bd = 1e9;
            int bi = -1;
            for (int k = 0; k < Shortcuts.Count; k++)
            {
                var pts = Shortcuts[k].Pts;
                for (int i = 0; i < pts.Count - 1; i++)
                {
                    double d = Seg(p, pts[i], pts[i + 1]).D;
                    if (d < bd)
                    {
                        bd = d;
                        bi = k;
                    }
                }
            }
            return (bd, bi);
        }

        public Vector2 DirAt(int i)
        {
            int n = Wp.Count;
            return (Wp[(i + 1) % n] - Wp[(i - 1 + n) % n]).Normalized();
        }

        /// <summary>track.gd:250-251 yaw_of: local -Z points along d.</summary>
        public static double YawOf(Vector2 d) => Math.Atan2(-(double)d.X, -(double)d.Y);

        public Vector2 RowCenter(BoxRow row) => Wp[row.A].Lerp(Wp[row.B], row.T);

        public Vector2 RowRight(BoxRow row)
        {
            var d = (Wp[row.B] - Wp[row.A]).Normalized();
            return new Vector2(-d.Y, d.X);
        }

        /// <summary>track.gd:266-274 grid_pos: slot i behind the line, facing -Z: two staggered columns for up to 8
        /// karts, four for 9-16.</summary>
        public Vector3 GridPos(int i)
        {
            if (GridCols == 4)
            {
                int k = i % 16;
                int col = k % 4;
                var p4 = new Vector2((float)((col - 1.5) * 2.5), (float)(5.0 + (k / 4) * 3.6 + (col % 2) * 1.2));
                return G3(p4, 0.75);
            }
            var p = new Vector2(i % 2 == 0 ? -2.6f : 2.6f, (float)(5.0 + (i % 8) * 2.6 + (i / 8) * 21.0));
            return G3(p, 0.75);
        }

        public int GridSlots() => GridCols == 4 ? 16 : 8;

        /// <summary>track.gd:361-365 box_spots: where the boxes of every row sit.</summary>
        public List<Vector3> BoxSpots()
        {
            var o = new List<Vector3>();
            foreach (var row in BoxRows)
                o.AddRange(RowSpots(row));
            return o;
        }

        /// <summary>track.gd:589-608 _row_spots: "full" evenly across, "stagger" every other one 1.5 m further along,
        /// "split" two groups at the curbs, "mouth" bunched on the side of the shortcut mouth just ahead.</summary>
        public List<Vector3> RowSpots(BoxRow row)
        {
            var o = new List<Vector3>();
            var c = RowCenter(row);
            var rt = RowRight(row);
            var fw = new Vector2(rt.Y, -rt.X);   // along the road
            string pat = row.Pat ?? "full";
            double gap = Math.Min(2.6, (W - 1.6) / BoxN);
            double edge = W * 0.5 - 1.3;
            for (int k = 0; k < BoxN; k++)
            {
                double lat = (k - (BoxN - 1) * 0.5) * gap;
                double along = 0.0;
                switch (pat)
                {
                    case "stagger":
                        along = k % 2 == 1 ? 1.5 : -1.5;
                        break;
                    case "split":
                        bool left = k < (BoxN + 1) / 2;
                        int j = left ? k : k - (BoxN + 1) / 2;
                        lat = (edge - j * 1.4) * (left ? -1.0 : 1.0);
                        break;
                    case "mouth":
                        lat = (edge - k * 1.4) * row.Side;
                        break;
                }
                o.Add(G3(c + rt * (float)lat + fw * (float)along, 1.1));
            }
            return o;
        }

        /// <summary>track.gd:581-586 _can_pos: trash can k on its curb (flipped: the other one).</summary>
        public Vector2 CanPos(int k, bool flipped)
        {
            var s = CurbProps[k];
            Vector2 a = Wp[s.Seg], b = Wp[(s.Seg + 1) % Wp.Count];
            var f = (b - a).Normalized();
            return a.Lerp(b, s.T) + new Vector2(-f.Y, f.X) * (float)s.Side * (flipped ? -1f : 1f) * (float)(W * 0.5 - 0.8);
        }

        // ------------------------------------------------------------------ data helpers for TrackData

        protected static Vector2 V(double x, double y) => new Vector2((float)x, (float)y);

        /// <summary>A classic row [a, b, t].</summary>
        protected static BoxRow R(int a, int b, double t) => new BoxRow(a, b, t);

        protected static RowCand C(int a, int b, double t, int side) => new RowCand(a, b, t, side);

        protected static CurbProp P(int seg, double t, double side) => new CurbProp(seg, t, side);

        protected static KartShortcut Sc(string name, double w, int from, int to, double speed, double bot, int respawn, params Vector2[] pts)
            => new KartShortcut { Name = name, Pts = new List<Vector2>(pts), W = w, From = from, To = to, Speed = speed, Bot = bot, Respawn = respawn };

        /// <summary>The (cos, -sin) points of a ring (court.gd / neon.gd define(): RING_C + RING_R * Vector2(cos, -sin)).</summary>
        protected static void Ring(List<Vector2> wp, Vector2 c, double r, params double[] degs)
        {
            foreach (double a in degs)
                wp.Add(new Vector2((float)Math.Cos(DegToRad(a)), (float)-Math.Sin(DegToRad(a))) * (float)r + c);
        }
    }
}
