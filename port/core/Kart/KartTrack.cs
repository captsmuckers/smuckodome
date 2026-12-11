using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Kart
{
    /// <summary>
    /// P4-KART-02, one Cul-de-sac Cup track (scripts/modes/kart/track.gd:1-280 and :341-366, the parts that are data
    /// and queries; the scenery is Unity's). A loop of waypoints with the finish line at wp[0] = the origin, heading
    /// -Z, the last ~25 m before the line running straight up x = 0 from the south (the starting grid). Subclasses
    /// (TrackData.Classic / TrackData.Kit) fill the data in <see cref="Define"/> and override the ground / water /
    /// hazard queries. Godot's Vector2 is 32-bit and its scalars 64-bit: this keeps the same split, so every query is
    /// bit-exact with track.gd (golden kart_track).
    /// </summary>
    public class KartTrack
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
        /// <summary>track.gd:410 row_cands (BoxRows.cs).</summary>
        public List<RowCand> RowCands = new List<RowCand>();
        /// <summary>track.gd:412 curb_flip: per curb prop, on the other curb (seeded; empty = as listed).</summary>
        public List<bool> CurbFlip = new List<bool>();
        public long BoxSeed;

        /// <summary>track.gd:48-56 setup: define(), the lap distances, the auto pads.</summary>
        public void Setup()
        {
            throw new System.NotImplementedException();
        }

        /// <summary>track.gd:60-75 auto_pads: a pad 40 % of the way along each of the (up to) three longest
        /// straights (26 m or more, not the grid straight), on the centre line, unless it's over water.</summary>
        public void AutoPads()
        {
            throw new System.NotImplementedException();
        }

        /// <summary>track.gd:79-87 on_pad: this spot (XZ, and the kart's height) is on a boost pad.</summary>
        public bool OnPad(Vector2 p, double y)
        {
            throw new System.NotImplementedException();
        }

        static double RadToDeg(double r) => r * (180.0 / Math.PI);
        static double DegToRad(double d) => d * (Math.PI / 180.0);

        /// <summary>track.gd:111-122 chevron_arms: the arms of one pad's three chevrons, each turned so its front end
        /// leans in toward the centre line (a "&gt;" along the push).</summary>
        public List<ChevronArm> ChevronArms(KartPad pd)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>track.gd:127-153 check_pad_arrows (lab kart_procgen): every chevron points the way its pad pushes,
        /// and that is the racing direction. "" = fine.</summary>
        public string CheckPadArrows()
        {
            throw new System.NotImplementedException();
        }

        // ------------------------------------------------------------------ for subclasses (track.gd:156-200)

        /// <summary>The track's data (waypoints, checkpoints, rows, shortcuts...).</summary>
        protected virtual void Define() { }

        /// <summary>Things CPU karts steer round: (centre, radius). The moving hazards are the server's (Unity), so
        /// a track's own list is empty here unless it has fixed ones (Back Alley's truck).</summary>
        public virtual List<(Vector2 C, double R)> Obstacles() => throw new System.NotImplementedException();

        /// <summary>CPU karts: wait here for now? (closed doors ahead...)</summary>
        public virtual bool BotHold(Vector2 p) => throw new System.NotImplementedException();

        public virtual double GroundH(Vector2 p) => throw new System.NotImplementedException();

        /// <summary>Over water? (falling below fall_y here = splash and respawn)</summary>
        public virtual bool IsWater(Vector2 p) => throw new System.NotImplementedException();

        /// <summary>Off the road but not grass (bridges, decks...)</summary>
        public virtual bool NoGrass(Vector2 p) => throw new System.NotImplementedException();

        /// <summary>track.gd:431 keep_away: segments the box rows stay clear of (ramp lips, hedges, hazards' paths).</summary>
        public virtual List<(Vector2 A, Vector2 B)> KeepAway() => throw new System.NotImplementedException();

        // ------------------------------------------------------------------ geometry helpers (track.gd:203-280)

        public static Vector3 W3(Vector2 p, double y = 0.0) => throw new System.NotImplementedException();

        /// <summary>A point on the ground, dy above it.</summary>
        public Vector3 G3(Vector2 p, double dy = 0.0) => throw new System.NotImplementedException();

        /// <summary>track.gd:213-216 seg: (distance from p to segment ab, t along it).</summary>
        public static (double D, double T) Seg(Vector2 p, Vector2 a, Vector2 b)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>track.gd:220-228 road_dist: distance to the main road centre line and the segment it's nearest.</summary>
        public (double D, int I) RoadDist(Vector2 p)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>track.gd:232-242 shortcut_dist: (distance to its centre line, shortcut index); (1e9, -1) if none.</summary>
        public (double D, int K) ShortcutDist(Vector2 p)
        {
            throw new System.NotImplementedException();
        }

        public Vector2 DirAt(int i)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>track.gd:250-251 yaw_of: local -Z points along d.</summary>
        public static double YawOf(Vector2 d) => throw new System.NotImplementedException();

        public Vector2 RowCenter(BoxRow row) => throw new System.NotImplementedException();

        public Vector2 RowRight(BoxRow row)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>track.gd:266-274 grid_pos: slot i behind the line, facing -Z: two staggered columns for up to 8
        /// karts, four for 9-16.</summary>
        public Vector3 GridPos(int i)
        {
            throw new System.NotImplementedException();
        }

        public int GridSlots() => throw new System.NotImplementedException();

        /// <summary>track.gd:361-365 box_spots: where the boxes of every row sit.</summary>
        public List<Vector3> BoxSpots()
        {
            throw new System.NotImplementedException();
        }

        /// <summary>track.gd:589-608 _row_spots: "full" evenly across, "stagger" every other one 1.5 m further along,
        /// "split" two groups at the curbs, "mouth" bunched on the side of the shortcut mouth just ahead.</summary>
        public List<Vector3> RowSpots(BoxRow row)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>track.gd:581-586 _can_pos: trash can k on its curb (flipped: the other one).</summary>
        public Vector2 CanPos(int k, bool flipped)
        {
            throw new System.NotImplementedException();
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
