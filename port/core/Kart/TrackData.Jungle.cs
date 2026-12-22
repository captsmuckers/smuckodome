using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Kart
{
    /// <summary>JUNGLE RUINS, the 2026-12-21 rework of jungle.gd (no longer the loop round a pyramid): a lost city the rainforest took back.
    /// North up the avenue of stone heads, under the arched body of a colossal snake, across the crocodiles' ford, round and behind
    /// the great waterfall (or straight up the river bed and out through it, which the flood shuts), in at the temple's door and round the
    /// idol in its great chamber, down the stair into the treasure vault, along the flooded tunnel, up out of a sinkhole and home through
    /// the swamp. No road crosses another (one height per spot). +Z is south. Metres; every hazard runs off the race clock.</summary>
    public sealed class JungleTrack : KitTrack
    {
        /// <summary>The flood: every FloodPeriod s, the temple's gong first sounds at FloodPhase, FloodWarn s of it, FloodOn s of water.</summary>
        public const double FloodPeriod = 34.0, FloodPhase = 12.0, FloodWarn = 3.0, FloodOn = 9.0;
        /// <summary>The waypoints: into the ford and back on the road behind the fall (the shortcut's ends), the temple's door, where the
        /// stair down starts, its foot, the foot of the climb out of the sinkhole, its top.</summary>
        public const int FordIn = 6, FallsOut = 13, Door = 14, StairTop = 17, StairFoot = 18, SinkFoot = 23, SinkTop = 24;
        /// <summary>The river's middle, from the fall away to the south; how far its bed is level each side, how far its banks slope, how far down
        /// the bed is and the water's top. The road goes through it: about 0.3 m of water over the ford and the shortcut.</summary>
        public static readonly Vector2[] River = { V(82, -126), V(80, -84), V(78, -50), V(84, 0), V(78, 90) };
        public const double RiverHalfW = 13.0, BankW = 12.2, BedY = -0.7, WaterY = -0.4;
        /// <summary>The deep water: the pool under the fall, and the river below the ford.</summary>
        public static readonly Rect2 Pool = new Rect2(V(86, -141), V(16, 28)), Deep = new Rect2(V(70, -70), V(19, 36));
        /// <summary>For the view: the curtain of the fall (it comes down along this line, FallsHigh m), the pyramid's outside (a thick shell round the chamber,
        /// PyramidHigh to its top), the idol in the
        /// middle of its chamber and how big its foot is, the treasure hunters' camp.</summary>
        public static readonly Vector2 FallsA = V(60, -144), FallsB = V(94, -144), Idol = V(-2, -131);
        public const double FallsHigh = 26.0, IdolR = 10.0, PyramidHigh = 62.0;
        public static readonly Rect2 Pyramid = new Rect2(V(-82, -206), V(116, 110)), Camp = new Rect2(V(-36, 8), V(22, 26));
        /// <summary>The stone heads down the avenue, both sides (metres north of the line; HeadOff from the centre line).</summary>
        public static readonly double[] Heads = { 8.0, 22.0, 36.0, 50.0 };
        public const double HeadOff = 11.0;

        /// <summary>The river's bed, eased into its banks; the stair, the vault and the tunnel.</summary>
        public override double GroundH(Vector2 p)
        {
            var (dip, s) = DipAt(p);
            if (dip != null)
                return -dip.DepthAt(s);
            double d = 1e9;
            for (int i = 0; i < River.Length - 1; i++)
                d = Math.Min(d, Seg(p, River[i], River[i + 1]).D);
            return BedY * (1.0 - GdMath.SmoothStep(RiverHalfW, RiverHalfW + BankW, d));
        }

        protected override void Define()
        {
            Id = "jungle";
            Title = "JUNGLE RUINS";
            Blurb = "Jungle Ruins: under a giant snake, behind the waterfall, down into the treasure vault. When the gong sounds, get out of the river.";
            W = 11.0;
            Wp = new List<Vector2> { V(0, 0), V(0, -30), V(0, -58), V(7, -73), V(22, -82), V(44, -84), V(62, -84),
                // the ford, the river bend, behind the fall
                V(96, -84), V(110, -90), V(117, -104), V(117, -132), V(110, -146), V(96, -153), V(50, -153),
                // the temple: in at the door, round the idol, down the stair
                V(16, -153), V(-16, -153), V(-31, -149), V(-38, -138), V(-38, -92),
                // the vault, the flooded tunnel, up out of the sinkhole
                V(-44, -78), V(-58, -69), V(-70, -60), V(-74, -46), V(-68, -32), V(-54, 10),
                // the swamp, home
                V(-54, 26), V(-62, 40), V(-58, 56), V(-42, 65), V(-20, 64), V(-5, 54), V(0, 40) };
            Cps = new List<int> { 0, 2, FordIn, FallsOut, 16, 20, 25, 29 };
            Shortcuts = new List<KartShortcut> { Sc("river bed", 5.0, FordIn, FallsOut, 0.75, 0.45, -1, V(70, -92), V(74, -106), V(74, -128), V(68, -143)) };
            Rooms = new List<KartRoom> { new KartRoom { Id = "temple", High = 34.0, Floor = Rc(V(-62, -186), V(76, 70)) } };
            Openings = new List<KartOpening>
            {
                new KartOpening { Id = "door", A = V(14, -163), B = V(14, -143) },
                new KartOpening { Id = "stair", A = V(-50, -116), B = V(-26, -116) },
            };
            Dips = new List<KartDip>
            {
                new KartDip { Id = "vault", HalfW = 12.0, S0 = LapAt(StairTop, 0.0) + 1.0, S1 = LapAt(SinkTop, 0.0) - 1.0 },
            };
            Shells = new List<KartShell>
            {
                new KartShell { Id = "great_snake", S0 = LapAt(4, 0.2), S1 = LapAt(5, 0.35), HalfW = 9.0, High = 9.0 },
                new KartShell { Id = "waterfall", S0 = LapAt(12, 0.05), S1 = LapAt(12, 0.8), HalfW = 9.0, High = 14.0 },
                new KartShell { Id = "flooded_tunnel", S0 = LapAt(20, 0.6), S1 = LapAt(23, 0.1), HalfW = 8.5, High = 7.0 },
            };
            Pads = new List<KartPad> { PadAt(1, 0.15), PadS(43), PadAt(13, 0.35), PadS(323), PadAt(24, 0.3), JumpS(132) }   /* (over the first crocodile) */;
            BoxRows = new List<BoxRow> { R(4, 5, 0.5), R(12, 13, 0.15), R(20, 21, 0.6), R(27, 28, 0.5) };
            RowCands = new List<RowCand> { C(4, 5, 0.5, 0), C(12, 13, 0.15, 0), C(20, 21, 0.6, 0), C(27, 28, 0.5, 0), C(0, 1, 0.3, 0), C(14, 15, 0.52, 0),
                C(10, 11, 0.5, 0), C(23, 24, 0.45, 0), C(8, 9, 0.7, 0) };
            CurbProps = new List<CurbProp> { P(1, 0.9, -1.0), P(7, 0.8, 1.0), P(13, 0.7, 1.0), P(25, 0.5, -1.0), P(29, 0.5, 1.0) };
            Water = new List<Rect2> { Pool, Deep };
            Offroad = 0.6;
            NoScenery = new List<Rect2> { Pyramid, Camp };
            DefineHazards();
            DefineSlots();
        }

        /// <summary>It stays on one side of the road: a disc R m round.</summary>
        void Stay(string id, int seg, double t, double lat, double r, double period, double phase, double warn, double on, string effect = "spin")
            => Hazards.Add(new KartHazard { Id = id, A = On(seg, t, lat), B = On(seg, t, lat), R = r, Period = period, Phase = phase, Warn = warn, On = on, Effect = effect });

        /// <summary>It stays on one side of the road: a box, along m by across m.</summary>
        void Slab(string id, int seg, double t, double lat, double along, double across, double period, double phase, double warn, double on, string effect = "spin")
            => Hazards.Add(new KartHazard { Id = id, A = On(seg, t, lat), B = On(seg, t, lat), Dir = (Wp[(seg + 1) % Wp.Count] - Wp[seg]).Normalized(),
                HalfL = along * 0.5, HalfW = across * 0.5, Period = period, Phase = phase, Warn = warn, On = on, Effect = effect });

        /// <summary>From one side of the road to the other.</summary>
        void Over(string id, int seg, double t, double from, double to, double r, double period, double phase, double warn, double on, bool sway = false)
            => Hazards.Add(new KartHazard { Id = id, A = On(seg, t, from), B = On(seg, t, to), R = r, Sway = sway, Period = period, Phase = phase, Warn = warn, On = on });

        /// <summary>A snake's strike from the side (-1 left, 1 right): SnakeL m of head and neck shoot out until the nose is past m over the
        /// middle, and draw back.</summary>
        void StrikeAt(string id, int seg, double t, double side, double past, double period, double phase)
        {
            var b = On(seg, t, side * (SnakeL * 0.5 - past));
            var a = On(seg, t, side * (W * 0.5 + 1.2 + SnakeL * 0.5));
            Hazards.Add(new KartHazard { Id = id, A = a, B = b, Dir = (b - a).Normalized(), HalfL = SnakeL * 0.5, HalfW = 1.3, Strike = true,
                Period = period, Phase = phase, Warn = 1.6, On = 2.4 });
        }
        public const double SnakeL = 9.0;

        void DefineHazards()
        {
            Erupt = new KartHazard { Id = "flood", Period = FloodPeriod, Phase = FloodPhase, Warn = FloodWarn, On = FloodOn };
            // the avenue: the stone heads breathe fire over their half of the road, one side and then the other
            Slab("stone_breath", 0, 0.7, 2.9, 2.4, 4.6, 7.0, 2.0, 1.4, 1.8);
            Slab("stone_breath", 1, 0.6, -2.9, 2.4, 4.6, 7.0, 5.5, 1.4, 1.8);
            // under the great snake: its head, waiting past the last arch
            StrikeAt("great_snake", 5, 0.55, 1.0, 0.4, 8.0, 1.0);
            // the ford
            Stay("crocodile", 6, 0.38, -2.9, 2.0, 7.0, 0.5, 1.5, 1.8);
            Stay("crocodile", 6, 0.78, 2.9, 2.0, 7.0, 4.0, 1.5, 1.8);
            // the river bend: a python hanging from a branch
            Over("hanging_snake", 9, 0.5, -5.5, 5.5, 1.2, 7.0, 3.0, 1.3, 3.4, true);
            // behind the fall: it throws a sheet of water over its side of the road
            Stay("cascade", 12, 0.45, -2.9, 1.9, 7.0, 1.0, 1.4, 2.4, "slick");
            // the temple: a blade swinging in the great chamber, the snake coiled round the idol
            Over("blade", 14, 0.2, -5.5, 5.5, 1.2, 6.0, 0.0, 1.3, 3.4, true);
            StrikeAt("temple_snake", 14, 0.85, -1.0, 0.4, 8.0, 5.0);
            // the vault: darts out of the walls' faces, one half and then the other; a stone wheel rolling out of its slot over half the road and back; a block out of the roof
            Slab("darts", 18, 0.25, -2.9, 2.6, 4.6, 6.0, 0.0, 1.2, 1.7);
            Slab("darts", 18, 0.85, 2.9, 2.6, 4.6, 6.0, 3.0, 1.2, 1.7);
            var d = (Wp[20] - Wp[19]).Normalized();
            Hazards.Add(new KartHazard { Id = "stone_wheel", A = On(19, 0.45, 11.0), B = On(19, 0.45, 2.0), Sway = true, Dir = new Vector2(-d.Y, d.X), HalfL = 1.6, HalfW = 0.5,
                Period = 8.0, Phase = 2.0, Warn = 1.3, On = 3.0 });
            Slab("falling_block", 21, 0.2, 2.9, 3.4, 3.4, 7.0, 3.0, 1.5, 2.2);
            // the flooded tunnel
            Stay("electric_eel", 22, 0.5, -2.8, 2.0, 7.0, 0.0, 1.5, 1.8);
            // the swamp
            Stay("quicksand", 25, 0.5, 2.9, 2.0, 8.0, 1.0, 1.4, 4.0, "slow");
            Over("hornets", 28, 0.65, 9.0, -9.0, 1.2, 9.0, 4.0, 1.4, 3.4);
            // the flood: it fills the river bed; trees come down over the ford one behind the other; water bursts over one side of the road
            // all round the lap; and it leaves crocodiles where there were none
            var l = new List<Vector2>(Shortcuts[0].Pts);
            for (int k = 0; k < l.Count - 1; k++)
                Hazards.Add(new KartHazard { Id = "torrent", A = l[k].Lerp(l[k + 1], 0.5), B = l[k].Lerp(l[k + 1], 0.5), Dir = (l[k + 1] - l[k]).Normalized(),
                    HalfL = l[k].DistanceTo(l[k + 1]) * 0.5, HalfW = 2.5, Shortcut = 0, Period = FloodPeriod, Phase = FloodPhase, Warn = FloodWarn, On = FloodOn });
            foreach (var (t, k) in new[] { (0.15, 0), (0.58, 1), (0.97, 2), (0.15, 3), (0.58, 4) })
                Over("drift_tree", 6, t, -10.0, 10.0, 1.3, FloodPeriod, FloodPhase + 1.1 * k, FloodWarn, 3.4);
            foreach (var (seg, t, lat, k) in new[] { (12, 0.72, -3.0, 0), (17, 0.35, 3.0, 1), (22, 0.05, 3.0, 2), (26, 0.5, 3.0, 2), (31, 0.4, 3.0, 1) })
                Slab("surge", seg, t, lat, 7.0, 4.4, FloodPeriod, FloodPhase + k, FloodWarn, FloodOn - k, "slick");
            var strays = new[]
            {
                new[] { On(0, 0.35, -2.8), On(0, 0.35, 2.8), On(0, 0.3, -2.8) }, new[] { On(13, 0.15, 2.8), On(13, 0.2, -2.8), On(13, 0.1, 2.8) },
                new[] { On(24, 0.6, 2.8), On(24, 0.5, -2.8), On(24, 0.7, 2.8) }, new[] { On(29, 0.5, -2.8), On(29, 0.4, 2.8), On(29, 0.6, -2.8) },
            };
            for (int k = 0; k < strays.Length; k++)
                Hazards.Add(new KartHazard { Id = "stray_crocodile", A = strays[k][0], B = strays[k][0], Spots = strays[k], R = 1.9,
                    Period = FloodPeriod, Phase = FloodPhase + 2.6 + 1.2 * k, Warn = 1.6, On = 2.4 });
        }

        void DefineSlots()
        {
            Slots = new List<KartSlot>
            {
                new KartSlot("great_snake", "great_snake", 1, 70.0, 3.0, 3.0, "a colossal python; its body arches over the road three times and lies in the trees; the head rears back in the warning, strikes out over its spot and draws back; in the flood it lifts its arches and hisses"),
                new KartSlot("temple_snake", "temple_snake", 1, 50.0, 2.6, 2.6, "coiled round the idol from foot to shoulder, tongue flicking; uncoils its neck in the warning, strikes over the road, winds back"),
                new KartSlot("hanging_snake", "hanging_snake", 1, 8.0, 1.0, 1.0, "hangs from a branch over the river bend and swings right across the road and back"),
                new KartSlot("crocodile", "crocodile", 2, 6.0, 1.3, 1.8, "eyes and back above the water; in the warning it slides up to its spot, bursts out and snaps, sinks again"),
                new KartSlot("stray_crocodile", "stray_crocodile", 4, 6.0, 1.3, 1.8, "washed up by the flood: thrashes on its spot, then is carried off the road"),
                new KartSlot("basking_crocodile", "", 5, 6.0, 1.3, 1.8, "on the banks beside the ford, mouth open; slides into the water when a kart comes"),
                new KartSlot("electric_eel", "electric_eel", 1, 4.0, 0.6, 0.6, "a glow under the water of the tunnel; crackles brighter in the warning, then the whole patch flashes"),
                new KartSlot("hornet", "hornets", 40, 0.25, 0.2, 0.3, "one dark cloud from a nest in a dead tree, over the road and into the reeds"),
                new KartSlot("howler_monkey", "", 10, 0.9, 1.0, 0.6, "on the stone heads and the temple's steps; howls when the gong sounds and goes up the nearest tree"),
                new KartSlot("macaw", "", 14, 0.8, 0.5, 1.0, "bursts out of the trees in pairs when the pack goes by, over the river, back again"),
                new KartSlot("bat", "", 24, 0.3, 0.2, 0.7, "under the vault's roof; pours out over the karts and up the sinkhole when the first one comes"),
                new KartSlot("jaguar", "", 1, 1.9, 1.0, 0.6, "lies on a ledge over the temple's door, watching; never moves more than its tail"),
                new KartSlot("treasure_hunter", "", 8, 0.5, 1.8, 0.6, "round the camp and in the vault, arms full of gold; drops it and dives aside for a kart; runs for high ground in the flood"),
                new KartSlot("camp_boss", "", 1, 0.5, 1.9, 0.6, "on a crate in the camp with a cigar, waving the others on; climbs on the truck in the flood"),
                new KartSlot("skeleton", "", 7, 0.5, 1.7, 0.6, "earlier treasure hunters, sitting in the vault and the tunnel where the traps got them; never moves"),
            };
        }

        /// <summary>The hazards that are always in one place (the stray crocodiles aren't); a snake: to the end of its nose.</summary>
        public override List<(Vector2 A, Vector2 B)> KeepAway()
        {
            var o = CrosserKeep();
            foreach (var h in Hazards)
                if (h.Spots == null)
                    o.Add((h.A, h.Strike ? h.B + h.Dir * (float)h.HalfL : h.B));
            return o;
        }
    }
}
