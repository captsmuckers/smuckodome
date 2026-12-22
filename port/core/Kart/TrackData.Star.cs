using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Kart
{
    /// <summary>STAR STATION, the 2026-12-21 rework of space.gd (no longer walled corridors on one deck): a station that has seen better
    /// centuries, with something loose in its vents. Out of the hangar, more than half way round the inside of the great ring with the planet in
    /// its windows, in along a spoke and round the reactor's core, out by the airlock onto the hull among the stars, down through the
    /// greenhouse dome and home (or straight through the waste chute, which the hull breach seals). From above it's a spiral in to
    /// the core and a loop out of it. The road and the land are one heightmap: one height per spot. +Z is south, 0 = the ring's
    /// deck. Metres; every hazard runs off the race clock.</summary>
    public sealed class SpaceTrack : KitTrack
    {
        /// <summary>The hull breach: every BreachPeriod s, the alarm first at BreachPhase, BreachWarn s of it, BreachOn s of meteors.</summary>
        public const double BreachPeriod = 36.0, BreachPhase = 25.0, BreachWarn = 3.0, BreachOn = 9.0;
        /// <summary>The waypoints: into the ring and out of it, onto the road round the core and off it, the waste chute's two ends (the first is the airlock),
        /// into the dome and out of it.</summary>
        public const int RingIn = 3, RingOut = 13, CoreIn = 16, CoreOut = 21, ChuteIn = 24, DomeIn = 28, DomeOut = 32, ChuteOut = 33;
        /// <summary>The ring's middle and the road's radius in it; the core's middle, how big the core itself is and the road's radius round it.</summary>
        public static readonly Vector2 Ring = V(50, -88), Core = V(46, -88);
        public const double RingR = 50.0, CoreR = 8.5, CoreRoadR = 18.0, HubY = 5.0, HullY = 10.5;
        /// <summary>For the view: the greenhouse dome's middle and radius.</summary>
        public static readonly Vector2 Dome = V(82, 42);
        public const double DomeR = 34.0;

        /// <summary>The heightmap and the road's planned heights.</summary>
        public KartLand Land = new KartLand();

        protected override void Define()
        {
            Id = "space";
            Title = "STAR STATION";
            Blurb = "Star Station: round the ring, past the reactor, out onto the hull. Something is loose in the vents. When the alarm goes, stay out of the waste chute.";
            W = 10.5;
            Night = true;
            Wp = new List<Vector2> { V(0, 0), V(0, -30), V(0, -62) };
            for (int k = 0; k <= 10; k++)   // (the ring, from its west side clockwise)
            {
                double a = k * 22.5 * Math.PI / 180.0;
                Wp.Add(V(Ring.X - RingR * Math.Cos(a), Ring.Y - RingR * Math.Sin(a)));
            }
            Wp.AddRange(new[] {
                // the spoke, round the core, out by the airlock
                V(72, -50), V(64, -58), V(64, -76), V(63, -94), V(54, -104), V(41, -105), V(31, -97), V(28, -84), V(31, -62), V(37, -40), V(37, -18),
                // the hull, the dome
                V(43, -1), V(57, 9), V(78, 10), V(94, 20), V(98, 38), V(90, 55), V(74, 64), V(54, 65), V(30, 66),
                // home
                V(14, 65), V(3, 55), V(0, 40) });
            Cps = new List<int> { 0, 2, 6, 10, RingOut, 18, 21, ChuteIn, ChuteOut };
            Shortcuts = new List<KartShortcut> { Sc("waste chute", 5.0, ChuteIn, ChuteOut, 0.8, 0.4, -1, V(37, -6), V(34, 10), V(34, 34), V(35, 52)) };
            Rooms = new List<KartRoom> { new KartRoom { Id = "hangar", High = 26.0, Floor = Rc(V(-32, -24), V(60, 60)) } };
            Openings = new List<KartOpening>
            {
                new KartOpening { Id = "in", A = V(-10, 36), B = V(10, 36) },
                new KartOpening { Id = "out", A = V(-10, -24), B = V(10, -24) },
            };
            Shells = new List<KartShell>
            {
                new KartShell { Id = "ring", S0 = LapAt(RingIn, 0.0), S1 = LapAt(RingOut - 1, 0.9), HalfW = 11.0, High = 14.0 },
                new KartShell { Id = "airlock", S0 = LapAt(23, 0.1), S1 = LapAt(23, 0.95), HalfW = 8.5, High = 9.0 },
            };
            Pads = new List<KartPad> { PadAt(1, 0.2), PadS(45), PadAt(22, 0.35), PadAt(32, 0.7), PadS(640),
                JumpS(406), JumpS(598) }   /* (over the vents the specimen comes out of; over the greenhouse's spores) */;
            BoxRows = new List<BoxRow> { R(1, 2, 0.75), R(16, 17, 0.35), R(28, 29, 0.5), R(33, 34, 0.6) };
            RowCands = new List<RowCand> { C(1, 2, 0.75, 0), C(16, 17, 0.35, 0), C(28, 29, 0.5, 0), C(33, 34, 0.6, 0), C(14, 15, 0.5, 0), C(19, 20, 0.5, 0),
                C(23, 24, 0.35, 0), C(31, 32, 0.8, 0), C(27, 28, 0.6, 0) };
            CurbProps = new List<CurbProp> { P(1, 0.4, 1.0), P(22, 0.7, -1.0), P(33, 0.5, 1.0) };
            Offroad = 0.75;
            NoScenery = new List<Rect2> { Rooms[0].Floor };
            DefineHazards();
            DefineSlots();
            MakeLand();
        }

        void MakeLand()
        {
            Land = new KartLand();
            Land.Plan(Wp, W, new[]
            {
                (0.0, 0.0), (LapAt(RingOut, 0.0), 0.0), (LapAt(17, 0.0), HubY), (LapAt(CoreOut, 0.0), HubY), (LapAt(23, 0.5), 4.0),
                (LapAt(25, 0.4), 4.3), (LapAt(27, 0.3), HullY), (LapAt(28, 0.0), HullY), (LapAt(30, 0.0), 6.0), (LapAt(DomeOut, 0.0), 2.0), (LapAt(ChuteOut, 0.6), 0.0), (1000.0, 0.0),
            });
            var sc = Shortcuts[0];
            double y0 = Land.RoadY(Wp[ChuteIn]), y1 = Land.RoadY(Wp[ChuteOut]);
            Land.Lane(sc.W, y0, y0, Wp[ChuteIn], sc.Pts[0]);
            Land.Lane(sc.W, y0, y1, sc.Pts[0], sc.Pts[1], sc.Pts[2], sc.Pts[3]);
            Land.Lane(sc.W, y1, y1, sc.Pts[3], Wp[ChuteOut]);
            Land.Make(V(-60, -201), 78, 114);
        }

        public override double GroundH(Vector2 p) => Land.At(p);

        void Stay(string id, int seg, double t, double lat, double r, double period, double phase, double warn, double on, string effect = "spin")
            => Hazards.Add(new KartHazard { Id = id, A = On(seg, t, lat), B = On(seg, t, lat), R = r, Period = period, Phase = phase, Warn = warn, On = on, Effect = effect });

        /// <summary>It stays: a box, along m by across m.</summary>
        void Slab(string id, int seg, double t, double lat, double along, double across, double period, double phase, double warn, double on, string effect = "spin")
            => Hazards.Add(new KartHazard { Id = id, A = On(seg, t, lat), B = On(seg, t, lat), Dir = (Wp[(seg + 1) % Wp.Count] - Wp[seg]).Normalized(),
                HalfL = along * 0.5, HalfW = across * 0.5, Period = period, Phase = phase, Warn = warn, On = on, Effect = effect });

        void DefineHazards()
        {
            Erupt = new KartHazard { Id = "breach", Period = BreachPeriod, Phase = BreachPhase, Warn = BreachWarn, On = BreachOn };
            // the hangar: a ship comes down on half the deck
            Slab("lander", 0, 0.35, -2.8, 7.0, 4.6, 9.0, 1.0, 2.0, 3.0);
            // the ring: the service tram, out of its siding and right round the ring against the karts, on the outer rail
            double a0 = 208.0 * Math.PI / 180.0;
            Vector2 radial = V(-Math.Cos(a0), -Math.Sin(a0)), from = Ring + radial * (float)(RingR + 2.7);
            Hazards.Add(new KartHazard { Id = "tram", A = from, B = from, Hub = Ring, Turn = -196.0, Dir = new Vector2(-radial.Y, radial.X), HalfL = 3.6, HalfW = 1.3,
                Period = 21.0, Phase = 2.0, Warn = 2.0, On = 17.0 });
            // and the lasers over its inner half: each is off when the tram goes by it (its 7 s three times in the tram's 21)
            foreach (var (seg, t, phase) in new[] { (5, 0.5, 4.55), (8, 0.5, 5.65), (11, 0.3, 0.2) })
                Slab("laser_grid", seg, t, 2.7, 4.0, 4.2, 7.0, phase, 1.3, 1.7);
            // the spoke: a bulkhead whose two halves can't agree; the middle of the road stays clear
            for (int k = 0; k < 2; k++)
                Slab("bulkhead", 15, 0.6, k == 0 ? -3.4 : 3.4, 1.2, 3.4, 6.0, 3.0 * k, 1.3, 1.0);
            // the core: it vents over one side of the road and then the other, chasing round
            foreach (var (seg, t, lat, k) in new[] { (17, 0.4, -3.4, 0), (18, 0.9, 3.4, 1), (20, 0.4, -3.4, 2) })
                Slab("core_vent", seg, t, lat, 4.0, 3.2, 6.0, 2.0 * k, 1.4, 0.9);
            // the specimen: from vent to vent, in through one and out of the next
            var vents = new[] { On(22, 0.15, 3.3), On(22, 0.75, -3.3), On(22, 0.4, -3.3), On(22, 0.95, 3.3) };   // (past the bend out of the hall)
            Hazards.Add(new KartHazard { Id = "specimen", A = vents[0], B = vents[0], Spots = vents, R = 1.6, Period = 4.5, Phase = 0.5, Warn = 1.5, On = 1.1 });
            // the hull: small meteors all the time, a dead satellite sliding along it at you
            var hits = new[] { On(24, 0.7, 2.5), On(25, 0.5, -2.5), On(25, 0.7, 2.5), On(24, 0.8, -2.5), On(25, 0.4, 2.5) };
            Hazards.Add(new KartHazard { Id = "micrometeor", A = hits[0], B = hits[0], Spots = hits, R = 1.8, Period = 3.2, Phase = 0.0, Warn = 1.4, On = 1.0 });
            Vector2 sa = On(26, 0.95, 2.4), sb = On(26, 0.05, 3.0);
            Hazards.Add(new KartHazard { Id = "dead_satellite", A = sa, B = sb, Dir = (sb - sa).Normalized(), HalfL = 2.0, HalfW = 1.2, Period = 8.0, Phase = 3.0, Warn = 1.6, On = 3.2 });
            // the dome: a plant that has got out of its bed, spores
            Vector2 pb = On(29, 0.4, -(3.6 - 0.3)), pa = On(29, 0.4, -(W * 0.5 + 1.2 + 3.6));
            Hazards.Add(new KartHazard { Id = "flytrap", A = pa, B = pb, Dir = (pb - pa).Normalized(), HalfL = 3.6, HalfW = 1.4, Strike = true, Period = 7.0, Phase = 1.0, Warn = 1.6, On = 2.4 });
            Stay("spores", 31, 0.4, 2.7, 2.2, 8.0, 3.0, 1.4, 4.0, "slow");
            // home: coolant on the deck
            Stay("coolant", 34, 0.6, -2.6, 1.9, 8.0, 5.0, 1.3, 4.0, "slick");
            // the breach: the chute seals and vents to space; meteors through the roof all round the lap; the air going out drags at one side of the road
            var l = new List<Vector2>(Shortcuts[0].Pts);
            l[0] = l[0].Lerp(l[1], 0.5);   // (clear of the road itself)
            for (int k = 0; k < l.Count - 1; k++)
                Hazards.Add(new KartHazard { Id = "vacuum", A = l[k].Lerp(l[k + 1], 0.5), B = l[k].Lerp(l[k + 1], 0.5), Dir = (l[k + 1] - l[k]).Normalized(),
                    HalfL = l[k].DistanceTo(l[k + 1]) * 0.5, HalfW = 2.5, Shortcut = 0, Period = BreachPeriod, Phase = BreachPhase, Warn = BreachWarn, On = BreachOn });
            foreach (var (seg, t, lat, k) in new[] { (2, 0.75, 3.3, 0.0), (30, 0.6, -3.3, 1.0), (35, 0.4, 3.3, 2.0) })
                Slab("rupture", seg, t, lat, 7.0, 3.4, BreachPeriod, BreachPhase + k, BreachWarn, BreachOn - k, "slick");
            var big = new[]
            {
                new[] { On(27, 0.5, 2.5), On(27, 0.5, -2.5), On(27, 0.6, 2.5) }, new[] { On(36, 0.4, -2.5), On(36, 0.5, 2.5), On(36, 0.4, 2.5) },
                new[] { On(14, 0.5, 2.5), On(14, 0.5, -2.5), On(14, 0.4, 2.5) }, new[] { On(33, 0.6, 2.5), On(33, 0.6, -2.5), On(33, 0.5, 2.5) },
                new[] { On(22, 0.15, 2.6), On(22, 0.15, -2.6), On(22, 0.2, 2.6) }, new[] { On(32, 0.35, -2.5), On(32, 0.35, 2.5), On(32, 0.3, -2.5) },
            };
            for (int k = 0; k < big.Length; k++)
                Hazards.Add(new KartHazard { Id = "meteor", A = big[k][0], B = big[k][0], Spots = big[k], R = 1.9,
                    Period = BreachPeriod, Phase = BreachPhase + 1.4 + 1.1 * k, Warn = 1.6, On = 2.2 });
        }

        void DefineSlots()
        {
            Slots = new List<KartSlot>
            {
                new KartSlot("specimen", "specimen", 1, 2.6, 2.2, 2.0, "too many legs; the vent's grille rattles in the warning, it bursts out over its spot, looks at the karts and goes back in; a different vent each time"),
                new KartSlot("specimen_shadow", "", 3, 2.6, 2.2, 2.0, "the same thing seen going along behind glass, over a skylight and round a corner ahead, never on the road"),
                new KartSlot("flytrap", "flytrap", 1, 7.0, 3.0, 2.8, "a plant with a head like a car boot; rears back in the warning, snaps over the road, draws back chewing"),
                new KartSlot("pilot", "lander", 1, 0.5, 1.8, 0.6, "in the landing ship's window, waving the karts out of the way with a sandwich"),
                new KartSlot("tram_driver", "tram", 1, 0.5, 1.8, 0.6, "a skeleton in a uniform; the tram runs itself"),
                new KartSlot("deckhand", "", 8, 0.5, 1.8, 0.6, "round the hangar with glowing sticks; throw themselves flat for a landing"),
                new KartSlot("spacewalker", "", 4, 0.7, 1.9, 0.7, "on lines along the hull, welding; spun round by every kart that goes by"),
                new KartSlot("scientist", "", 5, 0.5, 1.8, 0.6, "running the other way along the spoke with nets and an empty cage"),
                new KartSlot("barfly", "", 9, 0.6, 1.9, 0.7, "every shape of customer in the ring's bar, noses to the glass as the karts go by; hold on to the tables in the breach"),
                new KartSlot("gardener", "", 1, 0.5, 1.8, 0.6, "in the dome with a flame-thrower and one arm in a sling"),
                new KartSlot("cleaning_robot", "", 6, 0.8, 0.5, 0.8, "along the walls after the karts' tyre marks; beeps when one goes past"),
            };
        }

        /// <summary>The hazards that are always in one place; the tram: all its way round the ring; the specimen's vents and the small meteors' marks.</summary>
        public override List<(Vector2 A, Vector2 B)> KeepAway()
        {
            var o = CrosserKeep();
            foreach (var h in Hazards)
            {
                if (h.Turn != 0.0)
                    for (int i = RingIn; i < RingOut; i++)
                        o.Add((Wp[i], Wp[i + 1]));
                else if (h.Spots != null && h.Period < BreachPeriod)
                    foreach (var p in h.Spots)
                        o.Add((p, p));
                else if (h.Spots == null)
                    o.Add((h.A, h.Strike ? h.B + h.Dir * (float)h.HalfL : h.B));
            }
            return o;
        }
    }
}
