using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Kart
{
    /// <summary>FROSTBITE PASS, the 2026-12-21 rework of snow.gd (no longer a flat loop through the pines): a ski resort that should have been
    /// evacuated. Out of the village, up INSIDE a glacier (the ice tunnel, then the great ice hall), out on top through the cable-car
    /// station, along the ridge past the yeti, down the race piste in one long sweep (or straight down the bobsleigh run, which the avalanche
    /// fills), out over a frozen lake with something living under it, and home. The road and the land are one heightmap: one height per
    /// spot. +Z is south, 0 = the lake's ice. Metres; every hazard runs off the race clock.</summary>
    public sealed class SnowTrack : KitTrack
    {
        /// <summary>The avalanche: every SlidePeriod s, the sirens first at SlidePhase, SlideWarn s of them, SlideOn s of snow.</summary>
        public const double SlidePeriod = 37.0, SlidePhase = 14.0, SlideWarn = 3.0, SlideOn = 9.0;
        /// <summary>The waypoints: the glacier's snout, where the ice hall starts, out on top, the piste's start gate (the shortcut goes off
        /// there), its finish (the shortcut comes back), onto the ice, off it.</summary>
        public const int Snout = 3, IceHall = 5, OnTop = 11, StartGate = 14, Finish = 21, IceOn = 22, IceOff = 25;
        public const double VillageY = 4.0, TopY = 32.0;
        /// <summary>For the view: the lake (its middle, how far out it goes in X and Z), the hotel and the chalet the last
        /// avalanche went through, the yeti's cave, the ski jump's tower.</summary>
        public static readonly Vector2 Lake = V(-70, 40), LakeR = V(62, 40);
        public static readonly Rect2 Hotel = new Rect2(V(12, -34), V(18, 40)), Chalet = new Rect2(V(-34, -40), V(20, 16));
        public static readonly Vector2 YetiCave = V(-40, -128), JumpTower = V(-34, -84);

        /// <summary>The heightmap and the road's planned heights.</summary>
        public KartLand Land = new KartLand();

        protected override void Define()
        {
            Id = "snow";
            Title = "FROSTBITE PASS";
            Blurb = "Frostbite Pass: up inside a glacier, down the race piste, over the frozen lake. When the sirens go, stay out of the bobsleigh run.";
            W = 11.0;
            Wp = new List<Vector2> { V(0, 0), V(0, -30), V(6, -52),
                // the ice tunnel, the ice hall
                V(24, -66), V(52, -68), V(70, -75), V(81, -88), V(84, -105), V(76, -121), V(60, -130), V(44, -134),
                // the cable-car station, the ridge
                V(18, -138), V(-16, -140), V(-42, -147), V(-66, -152),
                // the piste
                V(-100, -146), V(-126, -126), V(-138, -98), V(-134, -68), V(-118, -46), V(-94, -36), V(-76, -16),
                // the lake, home
                V(-81, 10), V(-82, 38), V(-60, 56), V(-30, 60), V(-9, 50), V(0, 32) };
            Cps = new List<int> { 0, 2, 7, OnTop, StartGate, Finish, 24, 26 };
            Shortcuts = new List<KartShortcut> { Sc("bobsleigh run", 5.0, StartGate, Finish, 0.95, 0.4, -1,
                V(-80, -144), V(-89, -130), V(-93, -112), V(-90, -90), V(-81, -62), V(-76, -36)) };
            Shells = new List<KartShell>
            {
                new KartShell { Id = "ice_tunnel", S0 = LapAt(Snout, 0.1), S1 = LapAt(IceHall, 0.0), HalfW = 10.0, High = 10.0 },
                new KartShell { Id = "ice_hall", S0 = LapAt(IceHall, 0.0), S1 = LapAt(OnTop, -0.1), HalfW = 17.0, High = 30.0 },
                new KartShell { Id = "cable_station", S0 = LapAt(OnTop, 0.15), S1 = LapAt(OnTop, 0.95), HalfW = 13.0, High = 14.0 },
            };
            Pads = new List<KartPad> { PadAt(2, 0.7), PadAt(14, 0.35), PadS(343), PadAt(24, 0.45), PadS(695), JumpS(274) }   /* (over the yeti's arm) */;
            BoxRows = new List<BoxRow> { R(5, 6, 0.5), R(10, 11, 0.4), R(20, 21, 0.2), R(25, 26, 0.3) };
            RowCands = new List<RowCand> { C(5, 6, 0.5, 0), C(10, 11, 0.4, 0), C(20, 21, 0.2, 0), C(25, 26, 0.3, 0), C(0, 1, 0.3, 0), C(8, 9, 0.5, 0),
                C(13, 14, 0.35, 0), C(14, 15, 0.85, 0), C(16, 17, 0.1, 0), C(18, 19, 0.1, 0), C(17, 18, 0.15, 0) };
            CurbProps = new List<CurbProp> { P(1, 0.4, 1.0), P(12, 0.2, 1.0), P(19, 0.2, 1.0), P(25, 0.5, -1.0) };
            Offroad = 0.55;
            NoScenery = new List<Rect2> { Hotel, Chalet };
            DefineHazards();
            DefineSlots();
            MakeLand();
        }

        void MakeLand()
        {
            Land = new KartLand();
            Land.Plan(Wp, W, new[]
            {
                (0.0, VillageY), (LapAt(2, 0.4), VillageY), (LapAt(OnTop, 0.0), TopY - 5.0), (LapAt(StartGate, -0.6), TopY), (LapAt(StartGate, 0.0), TopY),
                // the piste: a steep pitch, a flatter one, another steep one, the run-out
                (LapAt(15, 0.0), 27.3), (LapAt(16, 0.0), 19.8), (LapAt(17, 0.0), 16.3), (LapAt(18, 0.0), 9.2), (LapAt(19, 0.0), 5.2), (LapAt(Finish, 0.0), 1.5),
                (LapAt(IceOn, 0.0), 0.0), (LapAt(IceOff, 0.0), 0.0), (LapAt(27, 0.0), VillageY), (1000.0, VillageY),
            });
            var sc = Shortcuts[0];
            double y0 = Land.RoadY(Wp[StartGate]), ya = Land.RoadY(sc.Pts[0]), y1 = Land.RoadY(Wp[Finish]);
            Land.Lane(sc.W, y0, ya, Wp[StartGate], sc.Pts[0]);
            Land.Lane(sc.W, ya, y1 + 0.8, sc.Pts[0], sc.Pts[1], sc.Pts[2], sc.Pts[3], sc.Pts[4], sc.Pts[5]);
            Land.Lane(sc.W, y1 + 0.8, y1, sc.Pts[5], Wp[Finish]);
            Land.Make(V(-201, -216), 121, 121, Shape);
        }

        /// <summary>The lake lies flat, and the ridge falls away both sides.</summary>
        static double Shape(Vector2 p, double y, double edge)
        {
            double off = GdMath.SmoothStep(3.2, 12.0, edge);
            if (OnLake(p))
                y = GdMath.Lerp(y, 0.0, off);
            double ridge = GdMath.SmoothStep(-98.0, -110.0, p.Y) * GdMath.SmoothStep(14.0, 2.0, p.X);
            return y - 16.0 * ridge * GdMath.SmoothStep(3.2, 22.0, edge);
        }

        public static bool OnLake(Vector2 p)
        {
            double x = (p.X - Lake.X) / LakeR.X, z = (p.Y - Lake.Y) / LakeR.Y;
            return x * x + z * z < 1.0;
        }

        public override double GroundH(Vector2 p) => Land.At(p);

        void Stay(string id, int seg, double t, double lat, double r, double period, double phase, double warn, double on, string effect = "spin")
            => Hazards.Add(new KartHazard { Id = id, A = On(seg, t, lat), B = On(seg, t, lat), R = r, Period = period, Phase = phase, Warn = warn, On = on, Effect = effect });

        /// <summary>It stays: a box, along m by across m.</summary>
        void Slab(string id, int seg, double t, double lat, double along, double across, double period, double phase, double warn, double on, string effect = "spin")
            => Hazards.Add(new KartHazard { Id = id, A = On(seg, t, lat), B = On(seg, t, lat), Dir = (Wp[(seg + 1) % Wp.Count] - Wp[seg]).Normalized(),
                HalfL = along * 0.5, HalfW = across * 0.5, Period = period, Phase = phase, Warn = warn, On = on, Effect = effect });

        void Over(string id, int seg, double t, double from, double to, double r, double period, double phase, double warn, double on, bool sway = false)
            => Hazards.Add(new KartHazard { Id = id, A = On(seg, t, from), B = On(seg, t, to), R = r, Sway = sway, Period = period, Phase = phase, Warn = warn, On = on });

        /// <summary>A tongue of it shoots out from the side (-1 left, 1 right) to just past the middle, and draws back: long m of it, wide m
        /// along the road (the yeti's arm; an avalanche's snow, which melts back).</summary>
        void Tongue(string id, int seg, double t, double side, double longM, double wide, double period, double phase, double warn, double on)
        {
            var b = On(seg, t, side * (longM * 0.5 - 0.4));
            Hazards.Add(new KartHazard { Id = id, A = On(seg, t, side * (W * 0.5 + 1.2 + longM * 0.5)), B = b, Dir = (On(seg, t, 0.0) - b).Normalized(), HalfL = longM * 0.5, HalfW = wide * 0.5,
                Strike = true, Period = period, Phase = phase, Warn = warn, On = on });
        }

        void DefineHazards()
        {
            Erupt = new KartHazard { Id = "avalanche", Period = SlidePeriod, Phase = SlidePhase, Warn = SlideWarn, On = SlideOn };
            // the village: the piste basher backs out, the hotel's roof lets go
            Over("piste_basher", 1, 0.45, -9.5, -2.4, 2.0, 9.0, 1.0, 1.5, 3.6, true);
            // the glacier: icicles off the tunnel's roof, meltwater, a block coming off the ice hall's wall
            Slab("icicles", 3, 0.55, 2.9, 3.0, 4.4, 6.0, 0.0, 1.4, 1.6);
            Slab("icicles", 4, 0.6, -2.9, 3.0, 4.4, 6.0, 3.0, 1.4, 1.6);
            Stay("meltwater", 6, 0.6, 2.8, 2.0, 8.0, 2.0, 1.3, 3.4, "slick");
            Slab("ice_block", 9, 0.5, -2.9, 3.6, 3.6, 8.0, 4.0, 1.6, 2.2);
            // the station: a cabin swinging through; the ridge: the yeti's arm out of its cave, a gust that takes the grip away
            Over("cable_car", 11, 0.6, 5.5, -5.5, 1.5, 7.0, 1.0, 1.4, 3.8, true);
            Tongue("yeti", 12, 0.55, -1.0, 8.0, 2.6, 8.0, 3.0, 1.6, 2.4);
            // the piste: racers who won't stop, a snowball that started small
            Over("ski_racer", 16, 0.55, -9.0, 9.0, 0.9, 7.0, 0.0, 1.4, 2.2);
            Over("giant_snowball", 18, 0.5, 11.0, -11.0, 1.7, 8.0, 3.0, 1.4, 2.8);
            // the lake: the ice opens, and what's under it comes up
            Stay("ice_crack", 22, 0.45, -2.8, 2.1, 7.0, 0.0, 1.6, 2.4);
            Stay("lake_beast", 23, 0.6, 2.8, 2.3, 9.0, 4.0, 1.8, 1.8);
            Stay("ice_crack", 24, 0.2, -2.8, 2.1, 7.0, 3.5, 1.6, 2.4);
            // home: the roof of the bar
            Stay("roof_snow", 26, 0.4, 2.8, 1.9, 7.0, 2.0, 1.4, 2.2);
            // the avalanche: down the bobsleigh run; tongues of it over half the piste, the ridge and the village; it shakes the ice open
            var l = new List<Vector2>(Shortcuts[0].Pts);
            for (int k = 0; k < l.Count - 1; k++)
                Hazards.Add(new KartHazard { Id = "white_wall", A = l[k].Lerp(l[k + 1], 0.5), B = l[k].Lerp(l[k + 1], 0.5), Dir = (l[k + 1] - l[k]).Normalized(),
                    HalfL = l[k].DistanceTo(l[k + 1]) * 0.5, HalfW = 2.5, Shortcut = 0, Period = SlidePeriod, Phase = SlidePhase, Warn = SlideWarn, On = SlideOn });
            foreach (var (seg, t, side, k) in new[] { (15, 0.5, -1.0, 0.0), (17, 0.5, -1.0, 1.0), (19, 0.5, -1.0, 2.0), (20, 0.6, -1.0, 2.6), (0, 0.6, -1.0, 3.0) })
                Tongue("snow_tongue", seg, t, side, 9.0, 6.0, SlidePeriod, SlidePhase + k, SlideWarn, SlideOn - k);
            foreach (var (seg, t, lat, k) in new[] { (21, 0.7, 2.8, 2.6), (22, 0.9, 2.8, 3.2), (24, 0.8, 2.8, 3.8) })
                Stay("big_crack", seg, t, lat, 2.3, SlidePeriod, SlidePhase + k, SlideWarn, SlideOn - k);
        }

        void DefineSlots()
        {
            Slots = new List<KartSlot>
            {
                new KartSlot("yeti", "yeti", 1, 5.0, 7.0, 4.0, "sits in its cave by the ridge; stands up and roars in the warning, sweeps an arm over the road, scratches itself"),
                new KartSlot("lake_beast", "lake_beast", 1, 14.0, 4.0, 4.0, "a shadow as long as a bus sliding under the ice beside the karts; circles its spot in the warning, bursts up jaws first, sinks"),
                new KartSlot("frozen_mammoth", "", 2, 5.5, 4.0, 2.4, "in the ice hall's walls, lit from behind; one of them blinks"),
                new KartSlot("frozen_viking", "", 6, 0.6, 1.9, 0.6, "in the walls round their longship, axes up; never moves"),
                new KartSlot("ski_racer", "ski_racer", 1, 1.6, 1.4, 0.7, "tucked, number on, straight over the road from one bank to the other in 2.2 s"),
                new KartSlot("piste_driver", "piste_basher", 1, 0.5, 1.8, 0.6, "at the piste basher's wheel with headphones on"),
                new KartSlot("skier", "", 14, 1.6, 1.7, 0.7, "in the lift queue, on the terrace, on the slopes; flat out ahead of the avalanche, straight-legged and screaming"),
                new KartSlot("bar_crowd", "", 16, 0.5, 1.8, 0.6, "dances on the bar's tables in ski boots; carries on dancing when the sirens go, a bit faster"),
                new KartSlot("rescuer", "", 3, 0.5, 1.8, 0.6, "red jackets round a buried chalet with long poles; points karts past"),
                new KartSlot("rescue_dog", "", 2, 1.1, 0.8, 0.4, "a barrel at its neck, digging; runs along with a kart on the lake"),
                new KartSlot("ice_fisher", "", 5, 0.6, 1.3, 0.7, "on a stool by a hole on the lake; picks up the stool and runs when the shadow comes by"),
                new KartSlot("bobsleigh_crew", "white_wall", 4, 0.5, 1.2, 0.5, "in a bob at the top of the run, arguing; comes out of the bottom on top of the avalanche"),
                new KartSlot("cable_passenger", "cable_car", 6, 0.5, 1.8, 0.6, "faces pressed to the swinging cabin's windows"),
                new KartSlot("raven", "", 8, 0.6, 0.4, 1.1, "on the lift's pylons; goes up a second before the sirens do"),
            };
        }

        /// <summary>The hazards are all always in one place; a tongue: to its end.</summary>
        public override List<(Vector2 A, Vector2 B)> KeepAway()
        {
            var o = CrosserKeep();
            foreach (var h in Hazards)
                o.Add((h.A, h.Strike ? h.B + h.Dir * (float)h.HalfL : h.B));
            return o;
        }
    }
}
