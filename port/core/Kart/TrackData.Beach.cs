using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Kart
{
    /// <summary>SUNNY BOARDWALK, the 2026-12-21 rework of beach.gd (no longer round a lagoon): a seaside pleasure pier that was grand in about 1958,
    /// on the last hot evening of the season. Up the promenade, up and over the old wooden rollercoaster (its track is the road), through
    /// the funhouse (or in at its staff door, which the big wheel shuts), out along the pier with the sea under the boards, through the ghost
    /// train, and home over the sand past the bar. From above it's an M: up, down, up, down, and back along the bottom. The road and the land
    /// are one heightmap: one height per spot. The gentle one: +Z is south, 0 = the promenade. Metres; every hazard runs off the race clock.</summary>
    public sealed class BeachTrack : KitTrack
    {
        /// <summary>The big wheel comes loose: every WheelPeriod s, its bolts first ping at WheelPhase, WheelWarn s of it, WheelOn s of it rolling.</summary>
        public const double WheelPeriod = 34.0, WheelPhase = 4.0, WheelWarn = 3.0, WheelOn = 9.0;
        /// <summary>The waypoints: where the coaster's climb starts, its top, the staff door's way in, the foot of it, the funhouse's way in and out (the staff
        /// door comes out between them), onto the pier, its far end, into the ghost train and out, the sand.</summary>
        public const int Climb = 1, Top = 5, StaffIn = 8, Foot = 9, FunIn = 13, StaffOut = 14, PierOn = 19, PierEnd = 22, GhostIn = 24, Sand = 26;
        /// <summary>The sea's top and its bed; it's water where the bed is under WaterY inside <see cref="KitTrack.Water"/>.</summary>
        public const double WaterY = -0.7, SeaBed = -2.8, CoasterY = 10.0;
        /// <summary>For the view: where the big wheel stands and how big it is, the bar on the sand, the helter-skelter, the bandstand.</summary>
        public static readonly Vector2 BigWheel = V(178, 42), HelterSkelter = V(64, 22), Bandstand = V(-18, -20);
        public const double WheelR = 20.0;
        public static readonly Rect2 Bar = new Rect2(V(28, 18), V(22, 14));

        /// <summary>The heightmap and the road's planned heights.</summary>
        public KartLand Land = new KartLand();

        protected override void Define()
        {
            Id = "beach";
            Title = "SUNNY BOARDWALK";
            Blurb = "Sunny Boardwalk: over the old rollercoaster, through the funhouse, out along the pier. When the bolts ping, the big wheel is coming.";
            W = 12.0;
            Wp = new List<Vector2> { V(0, 0), V(0, -36), V(0, -64),
                // over the top of the coaster and down
                V(3, -80), V(13, -90), V(26, -88), V(33, -76), V(38, -58), V(46, -34), V(52, -14),
                // the turn at the bottom, the funhouse
                V(60, 0), V(73, 5), V(85, -2), V(90, -16), V(92, -40), V(94, -66),
                // the turn by the water, the pier
                V(101, -82), V(114, -90), V(131, -85), V(139, -70), V(141, -44), V(143, -10), V(144, 22),
                // the ghost train, the sand, home
                V(136, 40), V(118, 50), V(66, 48), V(42, 45), V(22, 56), V(5, 50), V(0, 32) };
            Cps = new List<int> { 0, 2, 6, StaffIn, StaffOut, 18, 21, GhostIn, Sand, 28 };
            Shortcuts = new List<KartShortcut> { Sc("staff door", 5.0, StaffIn, StaffOut, 0.85, 0.35, -1, V(54, -24), V(66, -23), V(78, -26), V(87, -33)) };
            Rooms = new List<KartRoom> { new KartRoom { Id = "funhouse", High = 22.0, Floor = Rc(V(63, -72), V(58, 57)) } };
            Openings = new List<KartOpening>
            {
                new KartOpening { Id = "mouth", A = V(80, -15), B = V(100, -15) }, new KartOpening { Id = "ear", A = V(85, -72), B = V(107, -72) },
                new KartOpening { Id = "staff", A = V(63, -28), B = V(63, -18), Shortcut = 0 },
            };
            Shells = new List<KartShell> { new KartShell { Id = "ghost_train", S0 = LapAt(GhostIn, 0.05), S1 = LapAt(GhostIn, 0.95), HalfW = 10.0, High = 9.0 } };
            Pads = new List<KartPad> { PadAt(0, 0.6), PadS(40), PadAt(20, 0.2), PadAt(27, 0.4), PadS(640), JumpS(127), JumpS(502) }   /* (off the top of the big drop; over the coffin) */;
            BoxRows = new List<BoxRow> { R(2, 3, 0.7), R(10, 11, 0.5), R(15, 16, 0.5), R(25, 26, 0.3) };
            RowCands = new List<RowCand> { C(2, 3, 0.7, 0), C(10, 11, 0.5, 0), C(15, 16, 0.5, 0), C(25, 26, 0.3, 0), C(6, 7, 0.5, 0), C(12, 13, 0.5, 0),
                C(22, 23, 0.6, 0), C(4, 5, 0.5, 0) };
            CurbProps = new List<CurbProp> { P(0, 0.3, -1.0), P(11, 0.5, 1.0), P(17, 0.5, -1.0), P(28, 0.5, 1.0) };
            Water = new List<Rect2> { Rc(V(124, -140), V(120, 240)), Rc(V(60, 66), V(120, 60)), Rc(V(-70, 74), V(140, 60)) };
            FallY = WaterY - 0.4;
            Offroad = 0.65;
            NoScenery = new List<Rect2> { Rooms[0].Floor, Bar };
            DefineHazards();
            DefineSlots();
            MakeLand();
        }

        void MakeLand()
        {
            Land = new KartLand();
            double sand = LapAt(Sand, 0.0);
            Land.Plan(Wp, W, new[]
            {
                (0.0, 0.0), (LapAt(Climb, 0.0), 0.0), (LapAt(4, 0.0), CoasterY), (LapAt(Top, 0.5), CoasterY), (LapAt(7, 0.4), 4.0), (LapAt(7, 0.8), 3.2),
                (LapAt(StaffIn, 0.2), 3.2), (LapAt(Foot, 0.6), 0.0), (1000.0, 0.0),
            }, s => 0.5 * (Math.Exp(-(s - sand - 6.0) * (s - sand - 6.0) / 40.0) + Math.Exp(-(s - sand - 24.0) * (s - sand - 24.0) / 40.0)));   // (two dunes)
            var sc = Shortcuts[0];
            double y = Land.RoadY(Wp[StaffIn]);
            Land.Lane(sc.W, y, y - 0.8, Wp[StaffIn], sc.Pts[0]);
            Land.Lane(sc.W, y - 0.8, 0.0, sc.Pts[0], sc.Pts[1], sc.Pts[2]);
            Land.Lane(sc.W, 0.0, 0.0, sc.Pts[2], sc.Pts[3], Wp[StaffOut]);
            Land.Make(V(-61, -160), 94, 94, (p, h, edge) => InSea(p) ? GdMath.Lerp(h, SeaBed, GdMath.SmoothStep(3.2, 9.0, edge)) : h);
        }

        bool InSea(Vector2 p) => base.IsWater(p);

        public override bool IsWater(Vector2 p) => InSea(p) && Land.At(p) < WaterY;

        public override double GroundH(Vector2 p) => Land.At(p);

        void Stay(string id, int seg, double t, double lat, double r, double period, double phase, double warn, double on, string effect = "spin")
            => Hazards.Add(new KartHazard { Id = id, A = On(seg, t, lat), B = On(seg, t, lat), R = r, Period = period, Phase = phase, Warn = warn, On = on, Effect = effect });

        void Hop(string id, double r, double period, double phase, double warn, double on, string effect, params Vector2[] spots)
            => Hazards.Add(new KartHazard { Id = id, A = spots[0], B = spots[0], Spots = spots, R = r, Period = period, Phase = phase, Warn = warn, On = on, Effect = effect });

        /// <summary>A long box coming down one side of a stretch towards the karts, a little further out all the way.</summary>
        void Run(string id, int seg, double t0, double t1, double side, double halfL, double halfW, double period, double phase, double warn, double on)
        {
            Vector2 a = On(seg, t0, side * 3.0), b = On(seg, t1, side * 3.4);
            Hazards.Add(new KartHazard { Id = id, A = a, B = b, Dir = (b - a).Normalized(), HalfL = halfL, HalfW = halfW, Period = period, Phase = phase, Warn = warn, On = on });
        }

        void DefineHazards()
        {
            Erupt = new KartHazard { Id = "big_wheel", Period = WheelPeriod, Phase = WheelPhase, Warn = WheelWarn, On = WheelOn };
            // the promenade: somebody drops a whole tray of ice creams
            Stay("ice_cream", 1, 0.3, 3.2, 1.9, 8.0, 1.0, 1.4, 3.6, "slick");
            // the coaster: the one car that still runs, coming up the other rail
            Run("coaster_car", 7, 0.9, 0.05, -1.0, 2.0, 1.1, 9.0, 2.0, 2.0, 3.0);
            // the funhouse: a boxing glove as big as a kart, on a spring
            Vector2 ga = On(14, 0.55, W * 0.5 + 1.2 + 3.6), gb = On(14, 0.55, 3.6 - 0.3);
            Hazards.Add(new KartHazard { Id = "boxing_glove", A = ga, B = gb, Dir = (gb - ga).Normalized(), HalfL = 3.6, HalfW = 1.3, Strike = true, Period = 7.0, Phase = 1.0, Warn = 1.7, On = 2.2 });
            // the pier: the shark comes up through the boards, a different hole each time (seven to a turn of the big wheel, so that the two it
            // takes while the wheel is on the pier are on the wheel's side)
            Hop("shark", 2.0, WheelPeriod / 7.0, 0.5, 1.9, 1.5, "spin", On(20, 0.6, 3.2), On(21, 0.35, -3.2), On(20, 0.7, -3.2), On(21, 0.45, 3.2), On(20, 0.6, -3.2),
                On(21, 0.35, 3.2), On(20, 0.7, 3.2));
            // the ghost train: something sits up in its coffin
            Stay("coffin", GhostIn, 0.35, -3.2, 1.9, 7.0, 2.0, 1.6, 2.0);
            // the sand: a gang of crabs from one side to the other
            Hazards.Add(new KartHazard { Id = "crabs", A = On(27, 0.75, 10.0), B = On(27, 0.75, -10.0), R = 1.3, Period = 9.0, Phase = 3.0, Warn = 1.6, On = 4.0 });
            // the big wheel: it rolls off its stand and up the pier at you, down the seaward side; its cabins bounce all over the place; the
            // funhouse's staff door jams
            var l = new List<Vector2>(Shortcuts[0].Pts);
            for (int k = 0; k < l.Count - 1; k++)
                Hazards.Add(new KartHazard { Id = "jammed_door", A = l[k].Lerp(l[k + 1], 0.5), B = l[k].Lerp(l[k + 1], 0.5), Dir = (l[k + 1] - l[k]).Normalized(),
                    HalfL = l[k].DistanceTo(l[k + 1]) * 0.5, HalfW = 2.5, Shortcut = 0, Period = WheelPeriod, Phase = WheelPhase, Warn = WheelWarn, On = WheelOn });
            Run("rolling_wheel", 21, 0.98, 0.0, -1.0, 3.0, 1.1, WheelPeriod, WheelPhase, WheelWarn, 3.2);
            Run("rolling_wheel", 20, 1.0, 0.0, -1.0, 3.0, 1.1, WheelPeriod, WheelPhase + 3.2, WheelWarn, 3.3);
            Run("rolling_wheel", 19, 1.0, 0.0, -1.0, 3.0, 1.1, WheelPeriod, WheelPhase + 6.5, WheelWarn, 2.5);
            var cabins = new[]
            {
                new[] { On(0, 0.35, -3.0), On(0, 0.35, 3.0), On(0, 0.4, -3.0) }, new[] { On(11, 0.6, 3.0), On(11, 0.6, -3.0), On(11, 0.5, 3.0) },
                new[] { On(16, 0.6, -3.0), On(16, 0.6, 3.0), On(16, 0.5, -3.0) }, new[] { On(26, 0.5, 3.0), On(26, 0.5, -3.0), On(26, 0.4, 3.0) },
            };
            for (int k = 0; k < cabins.Length; k++)
                Hop("loose_cabin", 1.9, WheelPeriod, WheelPhase + 1.8 + 1.4 * k, 1.8, 2.2, "spin", cabins[k]);
        }

        void DefineSlots()
        {
            Slots = new List<KartSlot>
            {
                new KartSlot("shark", "shark", 1, 7.0, 3.0, 2.4, "a fin follows the karts along under the pier, seen through the gaps; the boards bulge in the warning, it comes up jaws first and drops back"),
                new KartSlot("crab", "crabs", 7, 0.9, 0.5, 1.1, "a gang going sideways over the sand in a line, claws up, one with a bottle"),
                new KartSlot("coffin_ghoul", "coffin", 1, 1.0, 2.2, 1.0, "plywood and fluorescent paint; sits up in the warning with a tired scream on tape, falls back"),
                new KartSlot("glove_clown", "boxing_glove", 1, 5.0, 7.0, 1.5, "the funhouse's painted clown; one eye lights, his mouth opens and the glove comes out on its spring"),
                new KartSlot("mirror_kart", "", 6, 2.0, 1.6, 1.4, "the funhouse's mirrors: karts like yours, too tall, too fat, upside down, half a second late"),
                new KartSlot("wheel_rider", "loose_cabin", 8, 0.5, 1.7, 0.6, "two to a cabin, holding on, drinks still in hand"),
                new KartSlot("wheel_man", "", 1, 0.5, 1.8, 0.6, "at the big wheel's lever with a spanner; looks up, looks at the spanner, walks quickly away"),
                new KartSlot("ice_cream_man", "ice_cream", 1, 0.6, 1.8, 0.6, "carries a tray of twelve and trips on the same board every time"),
                new KartSlot("drinker", "", 16, 0.5, 1.8, 0.6, "round the bar on the sand and the tables, sunburnt, singing; glasses up for the karts"),
                new KartSlot("sunbather", "", 12, 0.6, 0.5, 1.8, "too red, in striped deckchairs, 4 m or more off the road; doesn't look up"),
                new KartSlot("crooner", "", 1, 0.5, 1.8, 0.6, "in a gold jacket on the bandstand, one song behind the times"),
                new KartSlot("fortune_teller", "", 1, 0.6, 1.6, 0.6, "in a booth by the pier; shakes her head at every kart that goes on it"),
                new KartSlot("angler", "", 5, 0.5, 1.8, 0.6, "along the pier's rail; one has the shark's fin on his line"),
                new KartSlot("gull", "", 18, 0.5, 0.4, 1.2, "on every rail and roof; after the ice creams, the chips and the drivers' hats"),
            };
        }

        /// <summary>The hazards that are always about, with every spot they take; a strike: to its end. (Not the loose cabins.)</summary>
        public override List<(Vector2 A, Vector2 B)> KeepAway()
        {
            var o = CrosserKeep();
            foreach (var h in Hazards)
            {
                if (h.Spots != null && h.Period < WheelPeriod)
                    foreach (var p in h.Spots)
                        o.Add((p, p));
                else if (h.Spots == null)
                    o.Add((h.A, h.Strike ? h.B + h.Dir * (float)h.HalfL : h.B));
            }
            return o;
        }
    }
}
