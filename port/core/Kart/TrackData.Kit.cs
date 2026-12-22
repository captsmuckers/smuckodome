using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Kart
{
    /// <summary>
    /// P4-KART-03: kit.gd's data side (:16-47, :280-283, :368-370, :411-436) and the nine kit tracks' define()
    /// (beach, jungle, factory, harbour, snow, neon, haunted, volcano, space). Every kit track is flat (ground 0; Ghoul Manor has catacombs under it: KartDips.cs);
    /// water / lava is Rect2 holes in the ground; crossers are frozen props sliding across the road and back (their
    /// motion is the server's: Unity), and the box rows keep clear of their paths.
    /// </summary>
    public abstract class KitTrack : KartTrack
    {
        public List<Rect2> Water = new List<Rect2>();
        public bool Lava;
        public double Margin = 70.0;
        public List<KartCrosser> Crossers = new List<KartCrosser>();
        public List<Rect2> NoScenery = new List<Rect2>();

        public override bool IsWater(Vector2 p)
        {
            foreach (var r in Water)
                if (r.HasPoint(p))
                    return true;
            return false;
        }

        public override bool NoGrass(Vector2 p) => IsWater(p);

        /// <summary>kit.gd:37-45 extent: the course's bounding rect (waypoints and shortcuts).</summary>
        public Rect2 Extent()
        {
            var r = new Rect2(Wp[0], Vector2.Zero);
            foreach (var p in Wp)
                r = r.Expand(p);
            foreach (var sc in Shortcuts)
                foreach (var p in sc.Pts)
                    r = r.Expand(p);
            return r;
        }

        /// <summary>kit.gd:280-283 pad_at: a pad t of the way along segment i.</summary>
        protected KartPad PadAt(int i, double t)
        {
            Vector2 a = Wp[i], b = Wp[(i + 1) % Wp.Count];
            return new KartPad(a.Lerp(b, t), (b - a).Normalized());
        }

        /// <summary>A spot t along segment i, lat metres right of the centre line.</summary>
        protected Vector2 On(int i, double t, double lat)
        {
            Vector2 a = Wp[i], b = Wp[(i + 1) % Wp.Count];
            var d = (b - a).Normalized();
            return a.Lerp(b, t) + new Vector2(-d.Y, d.X) * (float)lat;
        }

        static readonly Rgba Grey = new Rgba(0.6f, 0.6f, 0.6f);

        /// <summary>kit.gd:368-370 add_crosser.</summary>
        protected void AddCrosser(string model, Vector3 size, Vector2 a, Vector2 b, double yaw, double wait = 3.0, double move = 2.0,
            string snd = "", double t0 = 0.0, Rgba? color = null)
            => Crossers.Add(new KartCrosser { A = a, B = b, Yaw = yaw, Wait = wait, Move = move, T = t0, Size = size, Model = model, Snd = snd, Color = color ?? Grey });

        /// <summary>kit.gd:411-416 crosser_keep: box rows stay clear of the crossers' paths.</summary>
        protected List<(Vector2 A, Vector2 B)> CrosserKeep()
        {
            var o = new List<(Vector2, Vector2)>();
            foreach (var c in Crossers)
                o.Add((c.A, c.B));
            return o;
        }

        public override List<(Vector2 A, Vector2 B)> KeepAway() => CrosserKeep();

        protected static Vector3 V3(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);
        protected static Rgba Col(double r, double g, double b) => new Rgba((float)r, (float)g, (float)b);
        protected static Rect2 Rc(Vector2 pos, Vector2 size) => new Rect2(pos, size);
    }

    /// <summary>beach.gd: SUNNY BOARDWALK.</summary>
    public sealed class BeachTrack : KitTrack
    {
        public static readonly Rect2 Lagoon = new Rect2(V(96, -70), V(22, 18));
        public const double SeaX = 196.0;

        protected override void Define()
        {
            Id = "beach";
            Title = "SUNNY BOARDWALK";
            Blurb = "Sunny Boardwalk: round the lagoon, out to the pier. Mind the crab.";
            W = 10.0;
            Wp = new List<Vector2> { V(0, 0), V(0, -36), V(4, -64), V(18, -84), V(40, -92), V(62, -86),
                V(74, -70), V(72, -50), V(80, -32), V(98, -24), V(118, -30), V(132, -48),
                V(150, -56), V(168, -46), V(172, -24), V(162, -4), V(140, 8), V(112, 12),
                V(84, 18), V(64, 32), V(40, 42), V(20, 58), V(4, 54), V(0, 40) };
            Cps = new List<int> { 0, 3, 6, 9, 15, 18, 21 };
            Shortcuts = new List<KartShortcut> { Sc("sandbar", 5.0, 11, 15, 0.88, 0.35, 0, V(137, -52), V(148, -42), V(156, -26), V(163, -9)) };
            Water = new List<Rect2> { Lagoon, Rc(V(SeaX, -260), V(200, 420)) };
            Pads = new List<KartPad> { PadAt(1, 0.45), PadAt(16, 0.45), PadAt(18, 0.3) };
            BoxRows = new List<BoxRow> { R(3, 4, 0.5), R(15, 16, 0.5), R(17, 18, 0.5), R(19, 20, 0.5) };
            RowCands = new List<RowCand> { C(3, 4, 0.5, 0), C(8, 9, 0.5, 0), C(15, 16, 0.5, 0), C(19, 20, 0.5, 0), C(10, 11, 0.4, 1), C(6, 7, 0.5, 0),
                C(13, 14, 0.5, 0), C(17, 18, 0.5, 0) };
            CurbProps = new List<CurbProp> { P(1, 0.3, 1.0), P(4, 0.6, -1.0), P(8, 0.5, 1.0), P(12, 0.5, -1.0), P(16, 0.7, 1.0), P(20, 0.4, -1.0) };
            Offroad = 0.6;
            FallY = -1.6;
            Margin = 60.0;
            AddCrosser("", V3(3.2, 1.4, 2.2), V(89, -12), V(89, -25.5), 0.0, 3.0, 2.6, "", 0.5, Col(0.9, 0.25, 0.15));
        }
    }

    /// <summary>jungle.gd: JUNGLE RUINS.</summary>
    public sealed class JungleTrack : KitTrack
    {
        public static readonly Vector2 Pyramid = V(74, -60);
        public static readonly Rect2 Court = new Rect2(V(38, -16), V(26, 30));
        static readonly Rgba Ruin = Col(0.58, 0.56, 0.5);

        protected override void Define()
        {
            Id = "jungle";
            Title = "JUNGLE RUINS";
            Blurb = "Jungle Ruins: round the pyramid, mind the sliding stone.";
            W = 11.0;
            Wp = new List<Vector2> { V(0, 0), V(0, -40), V(0, -72), V(8, -92), V(26, -104), V(60, -106),
                V(92, -104), V(110, -92), V(118, -70), V(118, -40), V(112, -16), V(96, -4),
                V(76, -8), V(60, -22), V(44, -28), V(32, -20), V(28, -2), V(32, 18),
                V(40, 36), V(32, 56), V(14, 64), V(0, 50), V(0, 26) };
            Cps = new List<int> { 0, 3, 6, 9, 12, 17, 19 };
            Shortcuts = new List<KartShortcut> { Sc("courtyard", 6.0, 13, 17, 0.92, 0.35, 0, V(57, -19), V(48, -6), V(38, 8), V(33, 16)) };
            Pads = new List<KartPad> { PadAt(1, 0.5), PadAt(5, 0.4), PadAt(8, 0.5) };
            BoxRows = new List<BoxRow> { R(4, 5, 0.45), R(9, 10, 0.5), R(12, 13, 0.4), R(17, 18, 0.55) };
            RowCands = new List<RowCand> { C(4, 5, 0.45, 0), C(9, 10, 0.5, 0), C(12, 13, 0.4, -1), C(17, 18, 0.55, 0), C(2, 3, 0.4, 0), C(6, 7, 0.5, 0),
                C(19, 20, 0.5, 0), C(10, 11, 0.5, 0) };
            CurbProps = new List<CurbProp> { P(1, 0.3, 1.0), P(5, 0.7, -1.0), P(9, 0.25, 1.0), P(11, 0.5, -1.0), P(18, 0.3, 1.0), P(20, 0.5, -1.0) };
            AddCrosser("", V3(9.0, 3.0, 3.0), V(-16.5, -28), V(-5.5, -28), 0.0, 3.5, 2.2, "", 1.0, Ruin.Darkened(0.1));
            NoScenery = new List<Rect2> { Court, Rc(V(-23, -33), V(17, 10)) };
        }
    }

    /// <summary>factory.gd: GIZMO WORKS.</summary>
    public sealed class FactoryTrack : KitTrack
    {
        static readonly Rgba Hazard = Col(0.95, 0.75, 0.1);

        protected override void Define()
        {
            Id = "factory";
            Title = "GIZMO WORKS";
            Blurb = "Gizmo Works: hairpins round the factory floor. Watch for the forklift.";
            W = 13.0;
            Wp = new List<Vector2> { V(0, 0), V(0, -45), V(0, -84), V(6, -98), V(22, -104), V(38, -98),
                V(44, -84), V(44, -40), V(50, -26), V(66, -20), V(82, -26), V(88, -40),
                V(88, -84), V(94, -98), V(110, -104), V(126, -98), V(132, -84), V(132, 36),
                V(126, 52), V(110, 58), V(22, 58), V(6, 54), V(0, 40) };
            Cps = new List<int> { 0, 4, 7, 9, 12, 14, 17, 20 };
            Pads = new List<KartPad> { PadAt(1, 0.5), PadAt(7, 0.3), PadAt(17, 0.35) };
            BoxRows = new List<BoxRow> { R(2, 3, 0.1), R(6, 7, 0.6), R(11, 12, 0.25), R(19, 20, 0.5) };
            RowCands = new List<RowCand> { C(2, 3, 0.1, 0), C(6, 7, 0.6, 0), C(11, 12, 0.25, 0), C(19, 20, 0.5, 0), C(16, 17, 0.7, 0), C(16, 17, 0.15, 0),
                C(19, 20, 0.2, 0), C(0, 1, 0.75, 0) };
            CurbProps = new List<CurbProp> { P(1, 0.3, 1.0), P(6, 0.2, -1.0), P(11, 0.5, 1.0), P(16, 0.5, -1.0), P(16, 0.85, 1.0), P(19, 0.7, -1.0) };
            Offroad = 0.72;
            AddCrosser("", V3(1.6, 2.2, 3.2), V(100, -62), V(92.0, -62), 90.0, 3.0, 2.5, "kart_beepback", 0.0, Hazard);
        }
    }

    /// <summary>harbour.gd: PIRATE COVE.</summary>
    public sealed class HarbourTrack : KitTrack
    {
        public static readonly Rect2 Bay = new Rect2(V(22, -112), V(78, 92)), Channel = new Rect2(V(62, -20), V(12, 90));

        protected override void Define()
        {
            Id = "harbour";
            Title = "PIRATE COVE";
            Blurb = "Pirate Cove: round the bay, over the drawbridge. The water's deep.";
            W = 11.0;
            Wp = new List<Vector2> { V(0, 0), V(0, -40), V(0, -90), V(6, -114), V(24, -128), V(60, -132),
                V(96, -128), V(116, -114), V(124, -90), V(124, -56), V(118, -30), V(124, -6),
                V(116, 30), V(96, 50), V(60, 50), V(24, 52), V(8, 48), V(0, 34) };
            Cps = new List<int> { 0, 3, 5, 8, 11, 13, 15 };
            Water = new List<Rect2> { Bay, Channel };
            Pads = new List<KartPad> { PadAt(1, 0.55), PadAt(4, 0.5), PadAt(8, 0.5) };
            BoxRows = new List<BoxRow> { R(2, 3, 0.3), R(6, 7, 0.4), R(9, 10, 0.5), R(14, 15, 0.3) };
            RowCands = new List<RowCand> { C(2, 3, 0.3, 0), C(6, 7, 0.4, 0), C(9, 10, 0.5, 0), C(14, 15, 0.3, 0), C(5, 6, 0.4, 0), C(11, 12, 0.5, 0),
                C(12, 13, 0.5, 0), C(0, 1, 0.8, 0) };
            CurbProps = new List<CurbProp> { P(1, 0.3, -1.0), P(4, 0.5, 1.0), P(8, 0.4, -1.0), P(10, 0.5, 1.0), P(14, 0.8, -1.0), P(15, 0.6, 1.0) };
            AddCrosser("", V3(3.2, 1.6, 2.0), V(136, -20), V(123.0, -20), 90.0, 3.5, 2.4, "", 1.5, Col(0.25, 0.22, 0.2));
        }
    }

    /// <summary>snow.gd: FROSTBITE PASS.</summary>
    public sealed class SnowTrack : KitTrack
    {
        protected override void Define()
        {
            Id = "snow";
            Title = "FROSTBITE PASS";
            Blurb = "Frostbite Pass: through the pines, down the ski run if you dare.";
            W = 10.0;
            Wp = new List<Vector2> { V(0, 0), V(0, -50), V(0, -96), V(10, -114), V(30, -120), V(70, -120),
                V(92, -110), V(100, -90), V(96, -66), V(84, -50), V(84, -26), V(96, -6),
                V(116, 4), V(130, 22), V(128, 46), V(110, 60), V(80, 62), V(50, 56),
                V(30, 62), V(12, 60), V(0, 46), V(0, 26) };
            Cps = new List<int> { 0, 3, 5, 7, 12, 14, 16, 19 };
            Shortcuts = new List<KartShortcut> { Sc("ski run", 5.0, 7, 12, 0.85, 0.35, 0, V(99, -84), V(106, -62), V(110, -32), V(114, 0)) };
            Pads = new List<KartPad> { PadAt(1, 0.45), PadAt(4, 0.6), PadAt(15, 0.4) };
            BoxRows = new List<BoxRow> { R(2, 3, 0.2), R(5, 6, 0.5), R(9, 10, 0.5), R(17, 18, 0.5) };
            RowCands = new List<RowCand> { C(2, 3, 0.2, 0), C(5, 6, 0.5, 0), C(9, 10, 0.5, 0), C(17, 18, 0.5, 0), C(6, 7, 0.6, 1), C(13, 14, 0.5, 0),
                C(16, 17, 0.5, 0), C(0, 1, 0.75, 0) };
            CurbProps = new List<CurbProp> { P(1, 0.3, 1.0), P(4, 0.4, -1.0), P(9, 0.15, 1.0), P(12, 0.5, -1.0), P(16, 0.5, 1.0), P(18, 0.5, -1.0) };
            Offroad = 0.55;
            AddCrosser("", V3(2.6, 2.8, 5.0), V(-14, -30), V(-3.5, -30), 90.0, 4.0, 2.4, "kart_beepback", 1.0, Col(0.95, 0.5, 0.1));
        }
    }

    /// <summary>neon.gd: NEON CITY.</summary>
    public sealed class NeonTrack : KitTrack
    {
        public static readonly Vector2 RingC = V(84, -110);
        public const double RingR = 16.0;

        protected override void Define()
        {
            Id = "neon";
            Title = "NEON CITY";
            Blurb = "Neon City: a street circuit after dark. Round the plaza, down Arcade Street.";
            W = 12.0;
            Night = true;
            Wp = new List<Vector2> { V(0, 0), V(0, -45), V(0, -88), V(8, -104), V(24, -110), V(48, -110) };
            Ring(Wp, RingC, RingR, 165.0, 135.0, 105.0, 75.0, 45.0, 15.0, -15.0);
            Wp.AddRange(new[] { V(106, -86), V(108, -50), V(104, -24), V(88, -12), V(60, -10), V(44, -4),
                V(38, 12), V(38, 40), V(30, 58), V(12, 64), V(0, 50), V(0, 26) });
            Cps = new List<int> { 0, 3, 7, 12, 14, 17, 20, 23 };
            Pads = new List<KartPad> { PadAt(1, 0.55), PadAt(14, 0.45), PadAt(17, 0.5) };
            BoxRows = new List<BoxRow> { R(1, 2, 0.15), R(13, 14, 0.5), R(15, 16, 0.5), R(19, 20, 0.5) };
            RowCands = new List<RowCand> { C(1, 2, 0.15, 0), C(13, 14, 0.5, 0), C(15, 16, 0.5, 0), C(19, 20, 0.5, 0), C(4, 5, 0.5, 0), C(16, 17, 0.45, 0),
                C(21, 22, 0.5, 0), C(14, 15, 0.85, 0) };
            CurbProps = new List<CurbProp> { P(1, 0.25, 1.0), P(2, 0.5, -1.0), P(13, 0.4, 1.0), P(14, 0.2, -1.0), P(16, 0.6, 1.0), P(19, 0.3, -1.0), P(20, 0.6, 1.0) };
            AddCrosser("car/delivery", V3(2.2, 2.6, 5.4), V(119.5, -62), V(110.5, -62), 90.0, 4.0, 2.0, "kart_beepback", 2.5);
        }
    }

    /// <summary>GHOUL MANOR, the 2026-12-21 rework (no longer haunted.gd's loop round the mansion: the road goes through it).
    /// North up the avenue and in at the front doors, left across the hall, round the ballroom under the chandelier, through
    /// the conservatory, out of the back into the graveyard, home down the east lane past the pond. Or straight on out of the
    /// hall through the library, which the witching hour shuts. +Z is south. Metres; every hazard runs off the race clock.</summary>
    public sealed class HauntedTrack : KitTrack
    {
        /// <summary>The witching hour: every WitchPeriod s, the clock first strikes at WitchPhase, WitchWarn s of chimes,
        /// WitchOn s of it.</summary>
        public const double WitchPeriod = 32.0, WitchPhase = 15.0, WitchWarn = 3.0, WitchOn = 8.0;
        /// <summary>The graveyard (for the view), either side of the road behind the house.</summary>
        public static readonly Rect2 Graves = new Rect2(V(-56, -230), V(116, 50));

        /// <summary>The waypoints where the road starts down into the open grave, reaches the catacombs' level floor, leaves it, and
        /// is back at the top (the lane above the pond).</summary>
        public const int GraveTop = 20, GraveFoot = 21, ClimbFoot = 29, ClimbTop = 30;

        public override double GroundH(Vector2 p)
        {
            var (dip, s) = DipAt(p);
            return dip == null ? 0.0 : -dip.DepthAt(s);
        }

        protected override void Define()
        {
            Id = "haunted";
            Title = "GHOUL MANOR";
            Blurb = "Ghoul Manor: in at the front doors, out through an open grave and the catacombs. When the clock strikes, stay out of the library.";
            W = 12.0;
            Night = true;
            Wp = new List<Vector2> { V(0, 0), V(0, -40),
                // in at the front, the hall, the ballroom, the conservatory
                V(0, -70), V(-7, -82), V(-20, -89), V(-40, -91), V(-60, -87), V(-78, -82), V(-95, -86), V(-106, -99),
                V(-107, -118), V(-98, -133), V(-82, -141), V(-64, -146), V(-52, -158), V(-47, -177),
                // the graveyard
                V(-38, -193), V(-21, -203), V(6, -205), V(32, -197), V(50, -180),
                // down the open grave, through the catacombs, up again
                V(62, -146), V(61, -136), V(52, -130), V(47, -121), V(50, -111), V(60, -106), V(66, -98), V(65, -89), V(68, -79.5), V(66, -42),
                // the lane past the pond, home
                V(62, -14), V(49, 8), V(44, 24), V(34, 38), V(20, 46), V(7, 45), V(0, 34) };
            Cps = new List<int> { 0, 1, 15, 18, 21, 26, 31, 34 };
            Shortcuts = new List<KartShortcut>
            {
                Sc("library", 5.0, 2, 14, 0.85, 0.35, -1, V(4, -90), V(10, -112), V(10, -130), V(-3, -144), V(-18, -150), V(-32, -150)),
            };
            Rooms = new List<KartRoom>
            {
                Room("hall", -32, -112, 30, -52, 28.0), Room("ballroom", -124, -112, -32, -52, 26.0),
                Room("conservatory", -124, -176, -32, -112, 24.0), Room("library", -32, -176, 30, -112, 26.0),
            };
            Openings = new List<KartOpening>
            {
                Gap("front", V(-10, -52), V(10, -52)), Gap("hall_ballroom", V(-32, -103), V(-32, -78)),
                Gap("ballroom_conservatory", V(-117, -112), V(-97, -112)), Gap("back", V(-60, -176), V(-35, -176)),
                Gap("hall_library", V(4, -112), V(16, -112), 0), Gap("library_conservatory", V(-32, -156), V(-32, -144), 0),
            };
            Pads = new List<KartPad> { PadAt(18, 0.4), PadAt(30, 0.5), PadAt(37, 0.15) };
            BoxRows = new List<BoxRow> { R(0, 1, 0.6), R(5, 6, 0.4), R(22, 23, 0.6), R(33, 34, 0.4) };
            RowCands = new List<RowCand> { C(0, 1, 0.6, 0), C(5, 6, 0.4, 0), C(22, 23, 0.6, 0), C(33, 34, 0.4, 0), C(12, 13, 0.6, 0),
                C(16, 17, 0.4, 0), C(31, 32, 0.4, 0), C(19, 20, 0.6, 0) };
            CurbProps = new List<CurbProp> { P(0, 0.3, 1.0), P(18, 0.8, -1.0), P(30, 0.2, -1.0), P(32, 0.5, 1.0), P(34, 0.6, 1.0) };
            Water = new List<Rect2> { Rc(V(16, -34), V(26, 32)) };   // the pond, inside the last bends
            double s0 = 0.0, s1 = 0.0;   // (Cum isn't made yet)
            for (int i = 0; i < ClimbTop; i++)
            {
                s0 += i < GraveTop ? Wp[i].DistanceTo(Wp[i + 1]) : 0.0;
                s1 += Wp[i].DistanceTo(Wp[i + 1]);
            }
            Dips = new List<KartDip> { new KartDip { Id = "catacombs", S0 = s0, S1 = s1 + 1.0 } };
            DefineHazards();
        }

        static KartRoom Room(string id, double x0, double z0, double x1, double z1, double high)
            => new KartRoom { Id = id, High = high, Floor = Rc(V(x0, z0), V(x1 - x0, z1 - z0)) };

        static KartOpening Gap(string id, Vector2 a, Vector2 b, int shortcut = -1)
            => new KartOpening { Id = id, A = a, B = b, Shortcut = shortcut };

        /// <summary>A door leaf at an opening the road goes north through: hinged at its side (-1 = west, 1 = east), open along the
        /// road, swinging in to just short of the middle.</summary>
        void Door(Vector2 hinge, double side, double phase)
            => Hazards.Add(new KartHazard { Id = "door", A = hinge, B = hinge, Dir = V(0, -1), HalfL = 4.75, HalfW = 0.3, Swing = -90.0 * side,
                Period = 7.0, Phase = phase, Warn = 1.0, On = 2.1 });

        void Drift(string id, int seg, double t, double from, double r, double period, double phase, double on)
            => Hazards.Add(new KartHazard { Id = id, A = On(seg, t, from), B = On(seg, t, -from), R = r, Period = period, Phase = phase, Warn = 1.2, On = on });

        void Snap(string id, int seg, double t, double lat, double r, double period, double phase, double on)
            => Hazards.Add(new KartHazard { Id = id, A = On(seg, t, lat), B = On(seg, t, lat), R = r, Period = period, Phase = phase, Warn = 1.4, On = on });

        void DefineHazards()
        {
            Erupt = new KartHazard { Id = "witching", Period = WitchPeriod, Phase = WitchPhase, Warn = WitchWarn, On = WitchOn };
            // the front doors and the conservatory's: one leaf, then the other
            Door(V(-10, -52), -1.0, 0.0);
            Door(V(10, -52), 1.0, 3.5);
            Door(V(-117, -112), -1.0, 1.5);
            Door(V(-97, -112), 1.0, 5.0);
            // ghosts drifting over the road: the hall, the lane past the pond
            Drift("ghost", 3, 0.6, 9.0, 1.6, 8.0, 1.0, 3.4);
            Drift("ghost", 32, 0.5, 9.0, 1.6, 8.0, 5.0, 3.4);
            // the ballroom's chandelier, down on the inside of the line and winched up again
            Snap("chandelier", 6, 0.8, 2.2, 2.6, 9.0, 2.0, 2.4);
            // the conservatory's plants snapping from either side
            Snap("vine", 10, 0.8, -3.4, 2.2, 6.0, 0.0, 1.8);
            Snap("vine", 12, 0.3, 3.4, 2.2, 6.0, 3.0, 1.8);
            // the graveyard: hands out of the ground, a coffin sliding over the road
            Snap("hand", 15, 0.7, 3.2, 2.0, 6.0, 1.0, 1.7);
            Snap("hand", 17, 0.4, -3.2, 2.0, 6.0, 3.0, 1.7);
            Drift("coffin", 17, 0.75, 10.0, 1.8, 8.0, 2.0, 2.4);
            // the catacombs: arms out of the bone wall, a bone cart rolling from one side tunnel to the other, a stack of skulls
            // spilling over the outside half of a bend, a censer swinging from the vault before the climb
            Hazards.Add(new KartHazard { Id = "arms", A = On(21, 0.4, -4.6), B = On(21, 0.4, -4.6), Dir = (Wp[22] - Wp[21]).Normalized(), HalfL = 3.4, HalfW = 1.7,
                Period = 6.0, Warn = 1.3, On = 1.6 });
            Hazards.Add(new KartHazard { Id = "cart", A = On(24, 0.3, -10.5), B = On(24, 0.3, 10.5), R = 1.8, Period = 8.0, Phase = 4.0, Warn = 1.2, On = 2.8 });
            Hazards.Add(new KartHazard { Id = "skulls", A = On(26, 0.3, 3.2), B = On(26, 0.3, 3.2), Dir = (Wp[27] - Wp[26]).Normalized(), HalfL = 2.2, HalfW = 2.6,
                Period = 8.0, Phase = 1.0, Warn = 1.4, On = 2.8 });
            Hazards.Add(new KartHazard { Id = "censer", A = On(28, 0.5, 5.5), B = On(28, 0.5, -5.5), R = 1.3, Sway = true, Period = 7.0, Phase = 2.0, Warn = 1.2, On = 3.6 });
            // the witching hour: the library's books take to the air, wraiths all along the course
            var lib = Shortcuts[0].Pts;
            foreach (var (a, b) in new[] { (lib[1], lib[2]), (lib[2], lib[3]), (lib[3], lib[4]), (lib[4], lib[5]) })
                Hazards.Add(new KartHazard { Id = "books", A = a.Lerp(b, 0.5), B = a.Lerp(b, 0.5), Dir = (b - a).Normalized(), HalfL = a.DistanceTo(b) * 0.5,
                    HalfW = 2.5, Shortcut = 0, Period = WitchPeriod, Phase = WitchPhase, Warn = WitchWarn, On = WitchOn });
            var wraiths = new[]
            {
                new[] { On(0, 0.4, -3.2), On(0, 0.5, 3.2), On(0, 0.3, 0.0) }, new[] { On(4, 0.5, 3.2), On(4, 0.4, -3.2), On(4, 0.6, 3.0) },
                new[] { On(13, 0.6, -3.2), On(13, 0.4, 3.2), On(13, 0.5, -3.0) }, new[] { On(16, 0.6, 3.2), On(16, 0.4, -3.2), On(16, 0.5, 3.0) },
                new[] { On(37, 0.4, 3.2), On(37, 0.5, -3.2), On(37, 0.45, 0.0) },
            };
            for (int k = 0; k < wraiths.Length; k++)
                Hazards.Add(new KartHazard { Id = "wraith", A = wraiths[k][0], B = wraiths[k][0], Spots = wraiths[k], R = 2.2,
                    Period = WitchPeriod, Phase = WitchPhase + 1.6 + 0.8 * k, Warn = 1.6, On = 2.4 });
        }

        /// <summary>The hazards that are always in one place (the wraiths move about); a door: where it swings to.</summary>
        public override List<(Vector2 A, Vector2 B)> KeepAway()
        {
            var o = CrosserKeep();
            foreach (var h in Hazards)
                if (h.Spots == null)
                    o.Add((h.A, h.Swing != 0.0 ? h.A + h.Turned(1.0) * (float)(h.HalfL * 2.0) : h.B));
            return o;
        }
    }

    /// <summary>MOUNT KABOOM, the 2026-12-21 rework (no longer volcano.gd's loop round the mountain: the road goes through
    /// it). North up the ash straight, west past the fumaroles, in at the mountain's north mouth, round the lava lake in the
    /// crater chamber (or straight over it on the causeway, which floods in an eruption), out of the west mouth under the
    /// lava fall, the channel jump, the boulder gully, home. +Z is south. Metres; every hazard runs off the race clock.</summary>
    public sealed class VolcanoTrack : KitTrack
    {
        /// <summary>The lava channel's length, the ramp before it (z from, to) and the west road it's on (x).</summary>
        public const double Channel = 3.4, RampZ0 = 46.0, RampZ1 = 56.0, RampX = -134.0;
        /// <summary>The mountain (its middle and foot radius) and the hollow chamber inside it.</summary>
        public static readonly Vector2 Mountain = V(-76, -34);
        public const double MountainR = 48.0, ChamberR = 40.0;
        /// <summary>The eruption: every EruptPeriod s, first rumbling at EruptPhase, EruptWarn s of warning, EruptOn s of it.
        /// Against real laps (47-57 s; the pack is at the causeway at about 20-25, 70-83 and 118-138 s): it blows with everyone
        /// inside on lap 1 (17-25) and again round lap 3 (125-133), and lap 2 (61-89) finds the causeway dry.</summary>
        public const double EruptPeriod = 36.0, EruptPhase = 14.0, EruptWarn = 3.0, EruptOn = 8.0;

        protected override void Define()
        {
            Id = "volcano";
            Title = "MOUNT KABOOM";
            Blurb = "Mount Kaboom: straight through a live volcano. When it rumbles, stay off the causeway.";
            W = 12.0;
            Wp = new List<Vector2> { V(0, 0), V(0, -48), V(0, -92), V(-10, -112), V(-32, -122), V(-64, -124),
                V(-92, -118), V(-104, -100), V(-100, -80), V(-88, -60), V(-72, -61), V(-55, -52),
                V(-48, -34), V(-55, -16), V(-72, -8), V(-96, -6), V(-118, 0), V(-130, 14),
                V(-134, 34), V(-134, 76), V(-122, 92), V(-98, 100), V(-60, 100), V(-26, 96),
                V(-6, 82), V(0, 60) };
            Cps = new List<int> { 0, 2, 5, 8, 15, 18, 21, 24 };
            Shortcuts = new List<KartShortcut>
            {
                Sc("causeway", 4.8, 9, 15, 0.85, 0.6, -1, V(-84, -53), V(-82, -46), V(-82, -22), V(-85, -13)),
            };
            Pads = new List<KartPad> { PadAt(1, 0.3), PadAt(14, 0.3), PadAt(25, 0.2) };
            BoxRows = new List<BoxRow> { R(0, 1, 0.75), R(5, 6, 0.5), R(16, 17, 0.6), R(22, 23, 0.65) };
            RowCands = new List<RowCand> { C(0, 1, 0.75, 0), C(5, 6, 0.5, 0), C(16, 17, 0.6, 0), C(22, 23, 0.65, 0), C(6, 7, 0.5, 0),
                C(19, 20, 0.5, 0), C(20, 21, 0.4, 0), C(10, 11, 0.5, 0) };
            CurbProps = new List<CurbProp> { P(1, 0.7, 1.0), P(6, 0.3, -1.0), P(16, 0.2, 1.0), P(20, 0.7, -1.0), P(23, 0.4, 1.0) };
            Offroad = 0.6;
            Lava = true;
            Water = new List<Rect2>
            {
                Rc(V(RampX - W * 0.5 - 4.0, RampZ1 + 1.0), V(W + 8.0, Channel)),   // the channel (the ramp jumps it)
                Rc(V(-79.6, -46), V(19.6, 24)), Rc(V(-78, -49.5), V(11, 3.5)), Rc(V(-78, -22), V(11, 3.5)),   // the lake, east of the causeway
                Rc(V(-98, -46), V(13.6, 24)),   // the lake, west of it
                Rc(V(-60, -110), V(24, 14)), Rc(V(-92, 40), V(30, 24)), Rc(V(-42, 44), V(18, 18)),   // pools in the open
            };
            DefineHazards();
        }

        /// <summary>Inside the mountain.</summary>
        public override bool RoofOver(Vector2 p) => p.DistanceTo(Mountain) < MountainR;

        Vector2 Along(int i) => (Wp[(i + 1) % Wp.Count] - Wp[i]).Normalized();

        void DefineHazards()
        {
            Erupt = new KartHazard { Id = "erupt", Period = EruptPeriod, Phase = EruptPhase, Warn = EruptWarn, On = EruptOn };
            // the fumaroles: vents left and right of the line; the left ones and the right ones blow in turn (never two in a
            // row at once: 11 m apart, that was a slalom no kart could make)
            var vents = new[] { On(3, 0.6, 3.0), On(4, 0.15, -3.0), On(4, 0.5, 3.0), On(4, 0.85, -3.0) };
            for (int k = 0; k < vents.Length; k++)
                Hazards.Add(new KartHazard { Id = "geyser", A = vents[k], B = vents[k], R = 2.4, Period = 6.0, Phase = 3.0 * (k % 2), Warn = 1.4, On = 1.8 });
            // the lava fall over the west mouth: one half of the road, then the other
            for (int k = 0; k < 2; k++)
            {
                var c = On(15, 0.75, k == 0 ? -3.2 : 3.2);
                Hazards.Add(new KartHazard { Id = "fall", A = c, B = c, Dir = Along(15), HalfL = 1.2, HalfW = 2.8, Period = 8.0, Phase = 4.0 * k, Warn = 0.8, On = 3.2 });
            }
            // the gully: boulders rolling out of the north cliff, over the road
            for (int k = 0; k < 2; k++)
                Hazards.Add(new KartHazard { Id = "boulder", A = On(21 + k, 0.55 - 0.3 * k, 10.0 * (k == 0 ? -1.0 : 1.0)), B = On(21 + k, 0.55 - 0.3 * k, 10.0 * (k == 0 ? 1.0 : -1.0)),
                    R = 1.8, Period = 7.0, Phase = 3.5 * k, Warn = 1.2, On = 2.4 });
            // the eruption: the lake over the causeway, a surge over the inside of the bend, lava bombs on the open road
            Hazards.Add(new KartHazard { Id = "flood", A = V(-82, -34), B = V(-82, -34), Dir = V(0, 1), HalfL = 12.0, HalfW = 2.4, Shortcut = 0,
                Period = EruptPeriod, Phase = EruptPhase, Warn = EruptWarn, On = EruptOn });
            Hazards.Add(new KartHazard { Id = "surge", A = V(-52.4, -34), B = V(-52.4, -34), Dir = V(0, 1), HalfL = 4.5, HalfW = 2.2,
                Period = EruptPeriod, Phase = EruptPhase + 1.0, Warn = EruptWarn, On = EruptOn - 2.0 });
            var bombs = new[]
            {
                new[] { On(0, 0.5, -3.2), On(0, 0.6, 3.2), On(0, 0.4, 3.0) }, new[] { On(1, 0.75, 3.2), On(1, 0.8, -3.2), On(1, 0.7, 0.0) },
                new[] { On(5, 0.8, -3.2), On(6, 0.3, 3.0), On(5, 0.7, 3.2) }, new[] { On(17, 0.6, 3.0), On(17, 0.4, -3.0), On(17, 0.5, 0.0) },
                new[] { On(20, 0.4, -3.0), On(20, 0.6, 3.0), On(20, 0.5, 0.0) }, new[] { On(25, 0.5, 3.2), On(25, 0.6, -3.2), On(25, 0.55, 0.0) },
            };
            for (int k = 0; k < bombs.Length; k++)
                Hazards.Add(new KartHazard { Id = "bomb", A = bombs[k][0], B = bombs[k][0], Spots = bombs[k], R = 2.4,
                    Period = EruptPeriod, Phase = EruptPhase + 2.0 + 1.1 * k, Warn = 1.6, On = 2.2 });
        }

        /// <summary>The ramp, the channel and its landing; the hazards that are always in one place (the bombs move about).</summary>
        public override List<(Vector2 A, Vector2 B)> KeepAway()
        {
            var o = CrosserKeep();
            o.Add((V(RampX, RampZ0 - 2.0), V(RampX, RampZ1 + 9.0)));
            foreach (var h in Hazards)
                if (h.Spots == null)
                    o.Add((h.A, h.B));
            return o;
        }
    }

    /// <summary>space.gd: STAR STATION.</summary>
    public sealed class SpaceTrack : KitTrack
    {
        protected override void Define()
        {
            Id = "space";
            Title = "STAR STATION";
            Blurb = "Star Station: walled corridors on an orbital deck. Brake for the corners.";
            W = 10.0;
            Night = true;
            Wp = new List<Vector2> { V(0, 0), V(0, -50), V(0, -90), V(14, -104), V(40, -104), V(54, -90),
                V(54, -60), V(68, -46), V(96, -46), V(110, -60), V(110, -96), V(124, -110),
                V(150, -110), V(164, -96), V(164, -10), V(150, 6), V(110, 6), V(96, 20),
                V(96, 44), V(82, 58), V(14, 58), V(0, 44) };
            Cps = new List<int> { 0, 3, 6, 9, 12, 14, 16, 19 };
            Pads = new List<KartPad> { PadAt(1, 0.45), PadAt(13, 0.5), PadAt(19, 0.45) };
            BoxRows = new List<BoxRow> { R(2, 3, 0.4), R(5, 6, 0.5), R(10, 11, 0.4), R(15, 16, 0.5) };
            RowCands = new List<RowCand> { C(2, 3, 0.4, 0), C(6, 7, 0.4, 0), C(10, 11, 0.4, 0), C(15, 16, 0.5, 0), C(5, 6, 0.5, 0), C(9, 10, 0.5, 0),
                C(13, 14, 0.75, 0), C(19, 20, 0.2, 0), C(17, 18, 0.5, 0) };
            CurbProps = new List<CurbProp> { P(1, 0.3, 1.0), P(5, 0.2, -1.0), P(9, 0.5, 1.0), P(13, 0.3, -1.0), P(15, 0.15, 1.0), P(19, 0.7, -1.0) };
            Offroad = 0.75;
        }
    }
}
