using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Kart
{
    /// <summary>BOOM &amp; SONS (GIZMO WORKS until 2026-12-21; id "factory"), the rework of factory.gd (no longer a clean floor with a forklift): a filthy, enormous, badly run arms
    /// plant, and the karts are on the production line. In through the dispatch bay, round under the ladles in the foundry, down the press line on
    /// two belts (or through the furnace, which the meltdown shuts), round the paint shop, up through the robot arms, up and round the
    /// inside of a cooling tower, down the slag heap to the scrap yard and home across the proving ground, where they test the goods. The road
    /// doubles back on itself through one hall and curls up inside the tower. The road and the land are one heightmap: one height per
    /// spot. +Z is south, 0 = the factory floor. Metres; every hazard runs off the race clock.</summary>
    public sealed class FactoryTrack : KitTrack
    {
        /// <summary>The meltdown: every MeltPeriod s, the klaxon first at MeltPhase, MeltWarn s of it, MeltOn s of molten steel.</summary>
        public const double MeltPeriod = 34.0, MeltPhase = 6.0, MeltWarn = 3.0, MeltOn = 9.0;
        /// <summary>The waypoints: the furnace's doors (the shortcut's ends), where the road leaves the hall and enters the tower, where it leaves the
        /// tower, the bottom of the slag heap.</summary>
        public const int FurnaceIn = 7, FurnaceOut = 13, HallOut = 14, TowerIn = 15, TowerOut = 25, HeapFoot = 30;
        /// <summary>The cooling tower: its middle, its inside radius at the foot and how high it is; the road's own radius in it; how high the
        /// road is when it leaves.</summary>
        public static readonly Vector2 Tower = V(58, -108);
        public const double TowerR = 35.0, TowerHigh = 75.0, SpiralR = 25.0, TowerY = 13.0;
        /// <summary>For the view: the furnace between the two lines (hollow: the shortcut goes through its south end), the slag heap's top, the scrap crusher, the proving ground's targets.</summary>
        public static readonly Rect2 Furnace = new Rect2(V(35, -40), V(14, 37)), Crusher = new Rect2(V(-70, -34), V(16, 20)), Targets = new Rect2(V(-74, 40), V(26, 30));

        /// <summary>The heightmap and the road's planned heights.</summary>
        public KartLand Land = new KartLand();

        protected override void Define()
        {
            Id = "factory";
            Title = "BOOM & SONS";
            Blurb = "Boom & Sons: down the production line of the worst-run arms plant on earth. When the klaxon goes, stay out of the furnace.";
            W = 11.0;
            Wp = new List<Vector2> { V(0, 0), V(0, -24), V(0, -44),
                // the foundry's bend, the press line, the paint shop's bend, the robot hall
                V(4, -54), V(14, -58), V(24, -54), V(28, -44), V(28, -26), V(28, 6), V(32, 16), V(42, 20), V(52, 16), V(56, 6), V(56, -26), V(56, -62),
                // round the inside of the cooling tower
                V(65, -84), V(76, -90), V(82, -102), V(82, -115), V(76, -126), V(64, -132), V(52, -132), V(40, -126), V(34, -115), V(33, -103), V(25, -93),
                // the pipe bridge, the slag heap, the scrap yard
                V(10, -90), V(-16, -90), V(-34, -82), V(-42, -64), V(-42, -24), V(-33, -2), V(-38, 22),
                // the proving ground, home
                V(-34, 46), V(-20, 59), V(-5, 54), V(0, 40) };
            Cps = new List<int> { 0, 2, FurnaceIn, FurnaceOut, 18, 22, 26, HeapFoot, 34 };
            Shortcuts = new List<KartShortcut> { Sc("furnace", 5.5, FurnaceIn, FurnaceOut, 0.85, 0.4, -1, V(30, -17), V(37, -10), V(47, -10), V(54, -17)) };
            Rooms = new List<KartRoom> { new KartRoom { Id = "works", High = 30.0, Floor = Rc(V(-14, -70), V(84, 104)) } };
            Openings = new List<KartOpening>
            {
                new KartOpening { Id = "dispatch", A = V(-9, 34), B = V(9, 34) },
                new KartOpening { Id = "north", A = V(47, -70), B = V(70, -70) },
            };
            Belts = new List<KartBelt>
            {
                new KartBelt { Id = "left", S0 = LapAt(6, 0.1), S1 = LapAt(8, 0.0), Lat0 = -5.2, Lat1 = -0.2 },
                new KartBelt { Id = "right", S0 = LapAt(6, 0.1), S1 = LapAt(8, 0.0), Lat0 = 0.2, Lat1 = 5.2, First = false },
            };
            Pads = new List<KartPad> { PadAt(1, 0.5), PadAt(13, 0.1), PadS(43), PadAt(27, 0.3), PadS(488), JumpS(645) }   /* (down the home straight; the belts' arrows would hide one by the presses) */;
            BoxRows = new List<BoxRow> { R(8, 9, 0.25), R(14, 15, 0.4), R(26, 27, 0.68), R(32, 33, 0.2) };
            RowCands = new List<RowCand> { C(8, 9, 0.25, 0), C(14, 15, 0.4, 0), C(26, 27, 0.68, 0), C(32, 33, 0.2, 0), C(30, 31, 0.6, 0), C(35, 36, 0.2, 0),
                C(11, 12, 0.7, 0), C(4, 5, 0.3, 0) };
            CurbProps = new List<CurbProp> { P(1, 0.3, -1.0), P(27, 0.8, 1.0), P(33, 0.5, 1.0) };
            Offroad = 0.72;
            NoScenery = new List<Rect2> { Rooms[0].Floor, Crusher, Targets };
            DefineHazards();
            DefineSlots();
            MakeLand();
        }

        void MakeLand()
        {
            Land = new KartLand();
            Land.Plan(Wp, W, new[]
            {
                (0.0, 0.0), (LapAt(FurnaceOut, 0.15), 0.0), (LapAt(TowerIn, 0.0), 4.0), (LapAt(TowerOut, 0.0), TowerY), (LapAt(27, 0.4), TowerY),
                (LapAt(29, 0.2), 6.5), (LapAt(29, 0.9), 1.0), (LapAt(HeapFoot, 0.4), 0.0), (1000.0, 0.0),
            });
            var sc = Shortcuts[0];
            Land.Lane(sc.W, 0.0, 0.0, Wp[FurnaceIn], sc.Pts[0], sc.Pts[1], sc.Pts[2], sc.Pts[3], Wp[FurnaceOut]);
            // (the hall's floor is level from the runoff's end right into the corners: the hills outside don't come up through it)
            Land.Make(V(-120, -198), 88, 102, (p, y, edge) => p.X < 48f && Rooms[0].Floor.Grow(3f).HasPoint(p) ? GdMath.Lerp(y, 0.0, GdMath.SmoothStep(3.2, 5.0, edge)) : y);
        }

        public override double GroundH(Vector2 p) => Land.At(p);

        void Stay(string id, int seg, double t, double lat, double r, double period, double phase, double warn, double on, string effect = "spin")
            => Hazards.Add(new KartHazard { Id = id, A = On(seg, t, lat), B = On(seg, t, lat), R = r, Period = period, Phase = phase, Warn = warn, On = on, Effect = effect });

        /// <summary>It stays: a box, along m by across m.</summary>
        void Slab(string id, int seg, double t, double lat, double along, double across, double period, double phase, double warn, double on, string effect = "spin")
            => Hazards.Add(new KartHazard { Id = id, A = On(seg, t, lat), B = On(seg, t, lat), Dir = (Wp[(seg + 1) % Wp.Count] - Wp[seg]).Normalized(),
                HalfL = along * 0.5, HalfW = across * 0.5, Period = period, Phase = phase, Warn = warn, On = on, Effect = effect });

        /// <summary>A long box coming down one side of a stretch, a little further out all the way (so the CPUs go by on the open side).</summary>
        void Run(string id, int seg, double t0, double t1, double side, double halfL, double halfW, double period, double phase, double warn, double on)
        {
            Vector2 a = On(seg, t0, side * 2.5), b = On(seg, t1, side * 3.1);
            Hazards.Add(new KartHazard { Id = id, A = a, B = b, Dir = (b - a).Normalized(), HalfL = halfL, HalfW = halfW, Period = period, Phase = phase, Warn = warn, On = on });
        }

        /// <summary>A robot's arm on the kerb (-1 left, 1 right), folded along the road, swinging across to the middle.</summary>
        void Arm(int seg, double t, double side, double period, double phase)
            => Hazards.Add(new KartHazard { Id = "robot_arm", A = On(seg, t, side * 5.6), B = On(seg, t, side * 5.6), Dir = (Wp[seg + 1] - Wp[seg]).Normalized(), HalfL = 2.5, HalfW = 0.5,
                Swing = -90.0 * side, Period = period, Phase = phase, Warn = 1.0, On = 1.8 });

        void DefineHazards()
        {
            Erupt = new KartHazard { Id = "meltdown", Period = MeltPeriod, Phase = MeltPhase, Warn = MeltWarn, On = MeltOn };
            // the foundry: three ladles pour in turn, each over its own patch
            var pour = new[] { On(2, 0.8, 2.6), On(3, 0.7, -2.6), On(5, 0.2, 2.6) };
            Hazards.Add(new KartHazard { Id = "ladle", A = pour[0], B = pour[0], Spots = pour, R = 2.0, Period = 3.6, Phase = 0.0, Warn = 1.4, On = 1.2 });
            // the press line: three rams in a row, biting left, right and left to a beat
            // (a quick bite, clear of the middle, the first one far enough from the bend to see it coming: in real physics the CPUs were hit by these alone
            // every other lap)
            Slab("press", 6, 0.8, -3.6, 3.4, 3.2, 6.0, 0.0, 1.4, 0.6);
            Slab("press", 7, 0.25, 3.6, 3.4, 3.2, 6.0, 2.0, 1.4, 0.6);
            Slab("press", 7, 0.75, -3.6, 3.4, 3.2, 6.0, 4.0, 1.4, 0.6);
            // the paint shop: the sprayers wet one patch and then another
            Hazards.Add(new KartHazard { Id = "paint", A = On(9, 0.5, 2.8), B = On(9, 0.5, 2.8), Spots = new[] { On(9, 0.5, 2.8), On(10, 0.5, -2.8), On(9, 0.4, -2.8), On(10, 0.6, 2.8) }, R = 2.1,
                Period = 5.0, Phase = 1.0, Warn = 1.4, On = 2.4, Effect = "slick" });
            // the robot hall: two arms, one side and then the other
            Arm(13, 0.3, -1.0, 5.0, 0.0);
            Arm(13, 0.8, 1.0, 5.0, 2.5);
            // the tower: a sweeper going round the other way, over the inside half of the road; on the bridge, a pipe that has burst
            var from = Tower + new Vector2(0f, -(float)(SpiralR - 3.5));
            Hazards.Add(new KartHazard { Id = "sweeper", A = from, B = from, Hub = Tower, Turn = 360.0, Dir = V(0, -1), HalfL = 2.0, HalfW = 0.9, Period = 20.0, Phase = 0.0, Warn = 1.0, On = 19.0 });
            Stay("scald", 26, 0.35, -2.9, 2.0, 7.0, 2.0, 1.4, 2.0);
            // the slag heap and the scrap yard: a tipper coming up the hill at you, the magnet that has hold of your kart
            Run("tipper", 29, 0.95, 0.1, 1.0, 2.6, 1.3, 8.0, 2.0, 1.8, 3.6);
            Slab("magnet", 31, 0.5, 2.8, 7.0, 4.6, 8.0, 4.0, 1.5, 3.6, "slow");
            // the proving ground: they never stop testing
            var test = new[] { On(32, 0.8, -2.8), On(33, 0.6, 2.8), On(32, 0.7, 2.8), On(34, 0.2, -2.6), On(33, 0.5, -2.8) };
            Hazards.Add(new KartHazard { Id = "test_shell", A = test[0], B = test[0], Spots = test, R = 2.2, Period = 3.8, Phase = 1.0, Warn = 1.6, On = 1.1 });
            // the meltdown: the furnace over its floor; molten steel down one side of the line; the finished goods cook off
            var l = new List<Vector2>(Shortcuts[0].Pts);
            l[0] = l[0].Lerp(l[1], 0.5);   // (clear of the line itself)
            l[3] = l[3].Lerp(l[2], 0.5);
            for (int k = 0; k < l.Count - 1; k++)
                Hazards.Add(new KartHazard { Id = "molten_steel", A = l[k].Lerp(l[k + 1], 0.5), B = l[k].Lerp(l[k + 1], 0.5), Dir = (l[k + 1] - l[k]).Normalized(),
                    HalfL = l[k].DistanceTo(l[k + 1]) * 0.5, HalfW = 2.75, Shortcut = 0, Period = MeltPeriod, Phase = MeltPhase, Warn = MeltWarn, On = MeltOn });
            Slab("spill", 12, 0.5, -3.2, 9.0, 4.0, MeltPeriod, MeltPhase, MeltWarn, MeltOn);
            Slab("spill", 28, 0.55, 3.2, 9.0, 4.0, MeltPeriod, MeltPhase + 1.0, MeltWarn, MeltOn - 1.0);
            foreach (var (seg, t0, t1, side, k) in new[] { (0, 0.9, 0.05, 1.0, 1.0), (29, 0.95, 0.05, -1.0, 2.0), (36, 0.95, 0.1, -1.0, 3.0), (27, 0.95, 0.05, -1.0, 4.0) })
                Run("rocket", seg, t0, t1, side, 1.4, 0.6, MeltPeriod, MeltPhase + k, MeltWarn, 2.2);
        }

        void DefineSlots()
        {
            Slots = new List<KartSlot>
            {
                new KartSlot("ladle_man", "ladle", 1, 0.5, 1.8, 0.6, "on the gantry over the foundry, tipping whichever ladle is next without looking down"),
                new KartSlot("press_operator", "press", 2, 0.5, 1.8, 0.6, "one hand on the lever, one on a bottle; pulls to the beat"),
                new KartSlot("sprayer", "paint", 3, 0.5, 1.8, 0.6, "a different colour each, head to foot; sprays its patch, the karts, each other"),
                new KartSlot("robot", "robot_arm", 2, 3.0, 5.0, 3.0, "bolted to the kerb; folds its arm back, swings it over to the middle with a warhead in its claw, folds it again"),
                new KartSlot("tipper_driver", "tipper", 1, 0.5, 1.8, 0.6, "asleep at the wheel; the horn is his forehead"),
                new KartSlot("magnet_man", "magnet", 1, 0.5, 1.8, 0.6, "in the crane's cab, fishing for karts; fists in the air when he gets one"),
                new KartSlot("tester", "test_shell", 4, 0.5, 1.8, 0.6, "behind sandbags with clipboards; duck at each shot, then hold up a score"),
                new KartSlot("worker", "", 26, 0.5, 1.8, 0.6, "all over the works, smoking under the NO SMOKING signs; walk, not run, for the doors when the klaxon goes"),
                new KartSlot("foreman", "", 2, 0.6, 1.8, 0.7, "on the catwalks with a stopwatch, shouting at the karts to speed up"),
                new KartSlot("safety_officer", "", 1, 0.5, 1.8, 0.6, "bandaged, on crutches, changing the DAYS SINCE LAST ACCIDENT board back to 0 every lap"),
                new KartSlot("owner", "", 1, 0.7, 1.8, 0.7, "in a glass office over the press line with a cigar and buyers; closes the blinds in the meltdown"),
                new KartSlot("buyer", "", 4, 0.5, 1.8, 0.6, "in sunglasses round the owner's desk; nod at anything that explodes"),
                new KartSlot("rat", "", 10, 0.6, 0.3, 0.25, "under the belts; leaves by the front door ahead of a meltdown"),
                new KartSlot("yard_dog", "", 2, 1.2, 0.9, 0.4, "chained in the scrap yard; runs at a kart as far as the chain goes"),
            };
        }

        /// <summary>The hazards that are always in one place; an arm: where it swings to; the sweeper: all round the tower.</summary>
        public override List<(Vector2 A, Vector2 B)> KeepAway()
        {
            var o = CrosserKeep();
            foreach (var h in Hazards)
            {
                if (h.Turn != 0.0)
                    for (int i = TowerIn; i < TowerOut; i++)
                        o.Add((Wp[i], Wp[i + 1]));
                else if (h.Spots != null && h.Period < MeltPeriod)
                    foreach (var p in h.Spots)
                        o.Add((p, p));
                else
                    o.Add((h.A, h.Swing != 0.0 ? h.A + h.Turned(1.0) * (float)(h.HalfL * 2.0) : h.B));
            }
            return o;
        }
    }
}
