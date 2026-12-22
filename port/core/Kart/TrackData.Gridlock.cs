using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Kart
{
    /// <summary>GRIDLOCK, the 2026-12-21 rework of alley.gd (no longer Back Alley 500): a big city at its worst hour, on narrow
    /// streets. North up the avenue, right and left between the towers, round the grand hotel (or straight through its lobby,
    /// which the rush hour fills), down the subway steps, through a parked train and past one that isn't, up into a building site, down
    /// a storm drain into the sewer, out through a burst street and home. No road crosses another (one height per spot).
    /// +Z is south. Metres; every hazard runs off the race clock.</summary>
    public sealed class AlleyTrack : KitTrack
    {
        /// <summary>The rush hour: every RushPeriod s, the horns first start at RushPhase, RushWarn s of them, RushOn s of it.</summary>
        public const double RushPeriod = 32.0, RushPhase = 14.0, RushWarn = 3.0, RushOn = 9.0;
        /// <summary>The subway's and the sewer's walls, from the centre line.</summary>
        public const double TunnelHalfW = 7.5;
        /// <summary>The waypoints where each tunnel's ramps start and end: at street level, on the level floor.</summary>
        public const int SubwayTop = 10, SubwayFoot = 11, SubwayUp = 16, SewerTop = 21, SewerFoot = 22, SewerUp = 27;
        /// <summary>For the view: the half-built tower beside the building site's bends.</summary>
        public static readonly Rect2 Site = new Rect2(V(80, 12), V(26, 26));

        public override double GroundH(Vector2 p)
        {
            var (dip, s) = DipAt(p);
            return dip == null ? 0.0 : -dip.DepthAt(s);
        }

        protected override void Define()
        {
            Id = "alley";
            Title = "GRIDLOCK";
            Blurb = "Gridlock: down the subway, up through a building site, out of the sewer. When the horns start, stay out of the hotel.";
            W = 8.5;
            BoxN = 3;
            Wp = new List<Vector2> { V(0, 0), V(0, -40), V(0, -71), V(8, -80), V(34, -80),
                // round the hotel
                V(43, -89), V(43, -111), V(52, -120), V(112, -120), V(121, -111),
                // down the steps, the subway, up again
                V(121, -75), V(121, -37), V(112, -27), V(81, -27), V(72, -18), V(72, 26), V(72, 40),
                // the building site
                V(80, 48), V(88, 48), V(97, 57), V(97, 66),
                // down the drain, the sewer, out through the burst street
                V(88, 75), V(48, 75), V(37, 83), V(33, 97), V(23, 108), V(9, 111), V(-28, 111),
                // home
                V(-37, 102), V(-37, 88), V(-28, 79), V(-9, 71), V(0, 58) };
            Cps = new List<int> { 0, 2, 4, 10, 13, 17, 20, 22, 25, 28 };
            Shortcuts = new List<KartShortcut> { Sc("hotel lobby", 4.6, 4, 10, 0.85, 0.35, -1, V(45, -81), V(56, -84), V(80, -88), V(104, -87)) };
            Rooms = new List<KartRoom> { new KartRoom { Id = "lobby", High = 24.0, Floor = Rc(V(54.5, -111.5), V(55, 55)) } };
            Openings = new List<KartOpening>
            {
                new KartOpening { Id = "front", A = V(54.5, -92), B = V(54.5, -76), Shortcut = 0 },
                new KartOpening { Id = "side", A = V(109.5, -92), B = V(109.5, -75), Shortcut = 0 },
            };
            Dips = new List<KartDip>
            {
                new KartDip { Id = "subway", HalfW = TunnelHalfW, S0 = LapAt(SubwayTop, 0.0) + 1.0, S1 = LapAt(SubwayUp, 0.0) - 2.0 },
                new KartDip { Id = "sewer", HalfW = TunnelHalfW, S0 = LapAt(SewerTop, 0.0) + 3.0, S1 = LapAt(SewerUp, 0.0) + 1.0 },
            };
            // two trains parked side by side with the walls between them torn out: their outsides are the tunnel's walls there
            Shells = new List<KartShell> { new KartShell { Id = "train", S0 = LapAt(12, 0.1), S1 = LapAt(12, 0.85), HalfW = TunnelHalfW, High = 6.0 } };
            Pads = new List<KartPad> { PadAt(0, 0.55), PadS(31), PadAt(21, 0.08), PadAt(32, 0.12), PadS(698), JumpS(168), JumpS(236) }   /* (over the garbage truck's nose; over the steam) */;
            BoxRows = new List<BoxRow> { R(1, 2, 0.72), R(7, 8, 0.75), R(12, 13, 0.4), R(30, 31, 0.6) };
            RowCands = new List<RowCand> { C(1, 2, 0.72, 0), C(7, 8, 0.75, 0), C(12, 13, 0.4, 0), C(30, 31, 0.6, 0), C(3, 4, 0.75, 0),
                C(6, 7, 0.5, 0), C(25, 26, 0.55, 0), C(18, 19, 0.35, 0) };
            CurbProps = new List<CurbProp> { P(1, 0.2, -1.0), P(6, 0.5, -1.0), P(16, 0.5, -1.0), P(28, 0.8, -1.0) };
            NoScenery = new List<Rect2> { Rooms[0].Floor, Site };
            DefineHazards();
            DefineSlots();
        }

        /// <summary>Out over the road and back (a taxi, a truck, the wrecking ball), R m round.</summary>
        void Sway(string id, int seg, double t, double from, double to, double r, double period, double phase, double warn, double on)
            => Hazards.Add(new KartHazard { Id = id, A = On(seg, t, from), B = On(seg, t, to), R = r, Sway = true, Period = period, Phase = phase, Warn = warn, On = on });

        void Stay(string id, int seg, double t, double lat, double r, double period, double phase, double warn, double on, string effect = "spin")
            => Hazards.Add(new KartHazard { Id = id, A = On(seg, t, lat), B = On(seg, t, lat), R = r, Period = period, Phase = phase, Warn = warn, On = on, Effect = effect });

        /// <summary>A long box running down one side, nose first, a little further out all the way (so the CPUs go by on the open side).</summary>
        void Run(string id, Vector2 a, Vector2 b, double halfL, double halfW, double period, double phase, double warn, double on)
            => Hazards.Add(new KartHazard { Id = id, A = a, B = b, Dir = (b - a).Normalized(), HalfL = halfL, HalfW = halfW, Period = period, Phase = phase, Warn = warn, On = on });

        void DefineHazards()
        {
            Erupt = new KartHazard { Id = "rush_hour", Period = RushPeriod, Phase = RushPhase, Warn = RushWarn, On = RushOn };
            // the streets
            Sway("cab", 1, 0.45, 8.0, 2.2, 1.6, 8.0, 1.0, 1.2, 3.0);
            Stay("steam", 3, 0.5, -2.6, 1.7, 6.0, 0.5, 1.3, 1.8);
            Stay("hydrant", 5, 0.5, 2.6, 1.8, 8.0, 3.0, 1.3, 3.0, "slick");
            Sway("garbage_truck", 7, 0.4, -9.0, -2.2, 2.0, 9.0, 2.0, 1.5, 3.4);
            Stay("steam", 9, 0.45, -2.6, 1.7, 6.0, 3.5, 1.3, 1.8);
            // the subway: sparks off the live rail, and the express, head-on down the outside of the last straight before the climb
            // (out of a side tunnel, and off up another past the bend)
            Stay("sparks", 12, 0.96, -2.7, 1.6, 7.0, 1.0, 1.4, 1.6);
            Run("express", V(69.0, -6), V(68.4, -46), 9.0, 1.5, 10.0, 2.0, 2.0, 3.0);
            // the building site
            Sway("wrecking_ball", 18, 0.5, -8.0, -1.9, 1.6, 7.0, 0.5, 1.4, 3.0);
            Stay("wet_cement", 20, 0.45, 2.7, 1.7, 9.0, 4.0, 1.4, 4.0, "slick");
            // the sewer
            Stay("pipe", 22, 0.5, 2.7, 1.6, 6.0, 0.0, 1.3, 1.8, "slick");
            Stay("gator", 23, 0.6, -2.5, 2.1, 7.0, 3.0, 1.5, 1.7);
            Stay("pipe", 24, 0.7, 2.7, 1.6, 6.0, 3.0, 1.3, 1.8, "slick");
            // home
            Stay("water_main", 27, 0.6, -2.6, 1.8, 8.0, 2.0, 1.4, 2.4);
            Sway("cab", 29, 0.4, 8.0, 2.4, 1.5, 8.0, 5.0, 1.2, 3.0);
            // the rush hour: the lobby full of commuters, taxis nose to tail down one side, runaway hot dog carts
            var l = new[] { V(56, -84), V(80, -88), V(104, -87) };
            for (int k = 0; k < l.Length - 1; k++)
                Hazards.Add(new KartHazard { Id = "commuters", A = l[k].Lerp(l[k + 1], 0.5), B = l[k].Lerp(l[k + 1], 0.5), Dir = (l[k + 1] - l[k]).Normalized(),
                    HalfL = l[k].DistanceTo(l[k + 1]) * 0.5, HalfW = 2.3, Shortcut = 0, Period = RushPeriod, Phase = RushPhase, Warn = RushWarn, On = RushOn });
            Run("cab_rank", On(0, 0.3, -2.6), On(0, 0.95, -3.0), 4.0, 1.3, RushPeriod, RushPhase, RushWarn, 6.0);
            Run("cab_rank", On(9, 0.02, -2.6), On(9, 0.8, -3.0), 4.0, 1.3, RushPeriod, RushPhase + 1.5, RushWarn, 6.0);
            Run("cab_rank", On(32, 0.15, 2.6), On(32, 0.8, 3.0), 4.0, 1.3, RushPeriod, RushPhase + 3.0, RushWarn, 6.0);
            var carts = new[]
            {
                new[] { On(2, 0.5, 2.4), On(3, 0.2, 2.6), On(3, 0.8, 2.4) }, new[] { On(7, 0.12, 2.6), On(7, 0.9, 2.6), On(7, 0.12, -2.6) },
                new[] { On(16, 0.5, 2.4), On(16, 0.3, -2.4), On(16, 0.7, 2.4) }, new[] { On(28, 0.5, -2.6), On(28, 0.7, 2.6), On(28, 0.3, -2.6) },
            };
            for (int k = 0; k < carts.Length; k++)
                Hazards.Add(new KartHazard { Id = "hot_dog_cart", A = carts[k][0], B = carts[k][0], Spots = carts[k], R = 1.5,
                    Period = RushPeriod, Phase = RushPhase + 3.0 + 1.1 * k, Warn = 1.6, On = 2.2 });
        }

        void DefineSlots()
        {
            Slots = new List<KartSlot>
            {
                new KartSlot("gator", "gator", 1, 5.0, 1.2, 1.6, "lies half in the wall's side pipe; lunges over its spot and snaps, slides back"),
                new KartSlot("rat", "", 12, 0.6, 0.3, 0.25, "runs along the sewer's walls and off when a kart comes"),
                new KartSlot("commuter", "commuters", 30, 0.5, 1.8, 0.6, "pours in at the lobby's front door in the rush hour, packed along the shortcut; out of the side door after"),
                new KartSlot("pedestrian", "", 24, 0.5, 1.8, 0.6, "walks the pavements, 3 m or more off the road; jumps back from karts"),
                new KartSlot("cabbie", "cab", 2, 0.5, 1.8, 0.6, "leans out of the taxi's window, shaking a fist"),
                new KartSlot("hot_dog_seller", "hot_dog_cart", 4, 0.5, 1.8, 0.6, "runs after the cart, arms up"),
                new KartSlot("builder", "", 6, 0.5, 1.8, 0.6, "stands on the half-built tower's floors, pointing at the wrecking ball"),
                new KartSlot("bellhop", "", 2, 0.5, 1.8, 0.6, "either side of the lobby's front door; dives aside for a kart"),
                new KartSlot("bin_man", "garbage_truck", 2, 0.5, 1.8, 0.6, "hangs off the back of the truck"),
            };
        }

        /// <summary>The hazards that are always in one place (the carts roll about).</summary>
        public override List<(Vector2 A, Vector2 B)> KeepAway()
        {
            var o = CrosserKeep();
            foreach (var h in Hazards)
                if (h.Spots == null)
                    o.Add((h.A, h.B));
            return o;
        }
    }
}
