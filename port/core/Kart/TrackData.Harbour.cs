using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Kart
{
    /// <summary>PIRATE COVE, the 2026-12-21 rework of harbour.gd (no longer a loop round a bay with a drawbridge): a lawless harbour with a
    /// sea battle going on in it. North along the quay, up through the tavern street, round the fort on the clifftop, down the gallows
    /// road into the smugglers' cave at sea level, out along the beach and in through the side of a colossal wrecked galleon, along her gun
    /// deck and out of her stern; then the causeway, with the kraken in the water beside it, under the guns of both ships (or straight
    /// home over the deck of the nearer one, which nobody does while she's firing). The road and the land are one heightmap: one height
    /// per spot. +Z is south, 0 = the quay. Metres; every hazard runs off the race clock.</summary>
    public sealed class HarbourTrack : KitTrack
    {
        /// <summary>The broadside: every GunsPeriod s, the drums first beat at GunsPhase, GunsWarn s of them, GunsOn s of shot.</summary>
        public const double GunsPeriod = 35.0, GunsPhase = 26.0, GunsWarn = 3.0, GunsOn = 9.0;
        /// <summary>The waypoints where the tavern street starts, the fort's top, the cave's two mouths, the galleon's hole and her stern, the
        /// shortcut's two ends.</summary>
        public const int Street = 4, Fort = 10, CaveIn = 13, CaveOut = 15, HullIn = 16, Stern = 17, DeckOn = 17, DeckOff = 25;
        /// <summary>The sea's top and its bed; it's water where the bed is under WaterY inside <see cref="KitTrack.Water"/>.</summary>
        public const double WaterY = -0.7, SeaBed = -2.8, FortY = 13.0, GunDeckY = 3.0;
        /// <summary>For the view: the man-of-war you may drive over (from her stern to her bow, along the middle of her deck), the enemy out at sea
        /// (the same), where the kraken's head comes up, the fort's yard, the gallows, the tavern's front, the lighthouse.</summary>
        public static readonly Vector2 ShipA = V(-92, 84), ShipB = V(-22, 69), EnemyA = V(-104, 160), EnemyB = V(-20, 166), Kraken = V(-52, 100),
            Gallows = V(-108, -112), Lighthouse = V(24, 118);
        public static readonly Rect2 FortYard = new Rect2(V(-112, -192), V(44, 34)), Tavern = new Rect2(V(-64, -79.5), V(27, 14));
        public const double ShipHalfW = 7.0, GalleonHalfW = 12.0;

        /// <summary>The heightmap and the road's planned heights.</summary>
        public KartLand Land = new KartLand();

        protected override void Define()
        {
            Id = "harbour";
            Title = "PIRATE COVE";
            Blurb = "Pirate Cove: past the tavern, through the smugglers' cave and a wrecked galleon, mind the kraken. When the drums beat, stay off the warship.";
            W = 11.0;
            Wp = new List<Vector2> { V(0, 0), V(0, -24), V(9, -44), V(2, -70),
                // the tavern street, the climb, the fort
                V(-22, -86), V(-50, -90), V(-66, -96), V(-75, -110), V(-76, -128), V(-85, -142), V(-101, -147),
                // the gallows road, the cave
                V(-116, -141), V(-124, -126), V(-125, -82), V(-131, -56), V(-126, -30),
                // the wreck, the causeway
                V(-124, -10), V(-124, 78), V(-116, 98), V(-100, 114), V(-68, 124), V(-30, 124), V(-9, 114), V(8, 99), V(10, 78),
                // home
                V(0, 54), V(0, 24) };
            Cps = new List<int> { 0, 2, 6, 10, 13, 16, 17, 25 };
            Shortcuts = new List<KartShortcut> { Sc("warship", 5.5, DeckOn, DeckOff, 0.85, 0.4, -1, V(-113, 89), ShipA, ShipB, V(-9, 62)) };
            Shells = new List<KartShell>
            {
                new KartShell { Id = "cave", S0 = LapAt(CaveIn, 0.05), S1 = LapAt(CaveOut, 0.0), HalfW = 15.0, High = 22.0 },
                new KartShell { Id = "galleon", S0 = LapAt(HullIn, 0.08), S1 = LapAt(HullIn, 0.97), HalfW = GalleonHalfW, High = 15.0 },
            };
            Pads = new List<KartPad> { PadAt(0, 0.6), PadS(23), PadAt(12, 0.6), PadAt(20, 0.1), PadS(664), JumpS(388) }   /* (over the loose cannon) */;
            BoxRows = new List<BoxRow> { R(2, 3, 0.6), R(11, 12, 0.4), R(15, 16, 0.35), R(22, 23, 0.5) };
            RowCands = new List<RowCand> { C(2, 3, 0.6, 0), C(11, 12, 0.4, 0), C(15, 16, 0.35, 0), C(22, 23, 0.5, 0), C(3, 4, 0.5, 0), C(8, 9, 0.5, 0),
                C(14, 15, 0.15, 0), C(16, 17, 0.88, 0), C(18, 19, 0.7, 0) };
            CurbProps = new List<CurbProp> { P(3, 0.5, -1.0), P(8, 0.5, 1.0), P(15, 0.5, 1.0), P(23, 0.3, 1.0) };
            Water = new List<Rect2> { Rc(V(-111, -64), V(104, 124)), Rc(V(-97, 60), V(90, 150)), Rc(V(-190, 116), V(260, 90)) };
            FallY = WaterY - 0.4;
            Offroad = 0.6;
            NoScenery = new List<Rect2> { FortYard, Tavern };
            DefineHazards();
            DefineSlots();
            MakeLand();
        }

        void MakeLand()
        {
            Land = new KartLand { Origin = V(-186, -201) };
            double hull = LapAt(HullIn, 0.0), stern = LapAt(Stern, 0.0);
            // the road's height (m round, m up), straight between, before it's rounded off
            Land.Plan(Wp, W, new[]
            {
                (0.0, 0.2), (LapAt(Street, 0.0), 0.2), (LapAt(Fort, 0.0), FortY - 1.0), (LapAt(Fort + 1, 0.0), FortY), (LapAt(Fort + 1, 0.95), FortY),
                (LapAt(CaveIn, 0.5), 0.3), (hull, 0.3), (hull + 20.0, GunDeckY), (stern - 22.0, GunDeckY), (stern - 1.0, 0.2), (1000.0, 0.2),
            });
            var sc = Shortcuts[0];
            Land.Lane(sc.W + 3.0, 0.2, 0.2, Wp[DeckOn], sc.Pts[0], sc.Pts[1], sc.Pts[2], sc.Pts[3], Wp[DeckOff]);
            Land.Make(V(-186, -201), 80, 126, (p, y, edge) => InSea(p) ? GdMath.Lerp(y, SeaBed, GdMath.SmoothStep(3.2, 9.0, edge)) : y);
        }

        bool InSea(Vector2 p) => base.IsWater(p);

        public override bool IsWater(Vector2 p) => InSea(p) && Land.At(p) < WaterY;

        public override double GroundH(Vector2 p) => Land.At(p);

        void Stay(string id, int seg, double t, double lat, double r, double period, double phase, double warn, double on, string effect = "spin")
            => Hazards.Add(new KartHazard { Id = id, A = On(seg, t, lat), B = On(seg, t, lat), R = r, Period = period, Phase = phase, Warn = warn, On = on, Effect = effect });

        /// <summary>It stays: a box, along m by across m.</summary>
        void Slab(string id, int seg, double t, double lat, double along, double across, double period, double phase, double warn, double on, string effect = "spin")
            => Hazards.Add(new KartHazard { Id = id, A = On(seg, t, lat), B = On(seg, t, lat), Dir = (Wp[(seg + 1) % Wp.Count] - Wp[seg]).Normalized(),
                HalfL = along * 0.5, HalfW = across * 0.5, Period = period, Phase = phase, Warn = warn, On = on, Effect = effect });

        /// <summary>Out over the road and back.</summary>
        void Sway(string id, int seg, double t, double from, double to, double r, double period, double phase, double warn, double on)
            => Hazards.Add(new KartHazard { Id = id, A = On(seg, t, from), B = On(seg, t, to), R = r, Sway = true, Period = period, Phase = phase, Warn = warn, On = on });

        void DefineHazards()
        {
            Erupt = new KartHazard { Id = "broadside", Period = GunsPeriod, Phase = GunsPhase, Warn = GunsWarn, On = GunsOn };
            // the quay: a crane swinging a net of cargo right across
            Sway("cargo_net", 1, 0.45, 5.5, -5.5, 1.3, 7.0, 1.0, 1.3, 3.6);
            // the tavern street: the brawl spills out of the door, rum barrels roll down the hill at you, slops out of a window
            Stay("brawl", 5, 0.5, -2.9, 2.0, 8.0, 0.5, 1.4, 3.0);
            Hazards.Add(new KartHazard { Id = "rum_barrel", A = On(4, 0.95, 2.5), B = On(4, 0.05, 3.0), R = 1.2, Period = 8.0, Phase = 3.0, Warn = 1.6, On = 3.2 });
            Stay("slops", 7, 0.5, -2.9, 1.8, 7.0, 2.0, 1.3, 2.6, "slick");
            // the fort's gun fires over its half of the road; the gallows road: a cage swinging on its chain
            Slab("fort_gun", 9, 0.6, 2.9, 2.6, 4.6, 7.0, 3.0, 1.5, 1.5);
            Sway("gibbet", 12, 0.3, 5.5, -5.5, 1.2, 6.0, 0.0, 1.3, 3.4);
            // the cave: a powder keg going up, a wave over the dock's edge
            Stay("powder_keg", 13, 0.55, 2.9, 2.2, 8.0, 2.0, 1.8, 1.4);
            Slab("dock_wave", 14, 0.5, -3.0, 6.0, 4.2, 8.0, 5.0, 1.4, 3.0, "slick");
            // the galleon: a loose cannon rolling out over the deck and back as she rocks, lamp oil on fire
            Hazards.Add(new KartHazard { Id = "loose_cannon", A = On(16, 0.4, 9.0), B = On(16, 0.4, 1.9), Dir = V(-1, 0), HalfL = 1.8, HalfW = 0.9, Sway = true,
                Period = 7.0, Phase = 0.0, Warn = 1.3, On = 3.2 });
            Stay("lamp_oil", 16, 0.72, -2.9, 2.0, 7.0, 3.5, 1.4, 2.4);
            // the kraken: its arms come down over one half of the causeway and then the other
            foreach (var (seg, t, side, k) in new[] { (19, 0.5, 1.0, 0), (20, 0.45, -1.0, 1), (20, 0.95, 1.0, 2), (21, 0.7, -1.0, 3) })
                Slab("tentacle", seg, t, side * 3.0, 2.4, 5.0, 9.0, 1.0 + 2.0 * k, 1.6, 1.6);
            // home: the day's catch over the cobbles
            Stay("fish", 24, 0.4, 2.9, 1.9, 8.0, 4.0, 1.3, 4.0, "slick");
            // the broadside: her guns run out and jump back all along her deck; shot falls all round the lap; hot shot burns on the quay
            for (int k = 1; k < 3; k++)
            {
                Vector2 a = k == 1 ? ShipA : (ShipA + ShipB) * 0.5f, b = k == 1 ? (ShipA + ShipB) * 0.5f : ShipB;
                Hazards.Add(new KartHazard { Id = "recoil", A = a.Lerp(b, 0.5), B = a.Lerp(b, 0.5), Dir = (b - a).Normalized(), HalfL = a.DistanceTo(b) * 0.5, HalfW = 2.75,
                    Shortcut = 0, Period = GunsPeriod, Phase = GunsPhase, Warn = GunsWarn, On = GunsOn });
            }
            var shot = new[]
            {
                new[] { On(19, 0.05, -2.8), On(19, 0.05, 2.8), On(19, 0.1, -2.8) }, new[] { On(23, 0.4, 2.8), On(23, 0.4, -2.8), On(23, 0.5, 2.8) },
                new[] { On(15, 0.3, 2.8), On(15, 0.4, -2.8), On(15, 0.35, 2.8) }, new[] { On(0, 0.3, -2.8), On(0, 0.35, 2.8), On(0, 0.3, 2.8) },
                new[] { On(10, 0.5, 2.8), On(10, 0.5, -2.8), On(10, 0.4, 2.8) }, new[] { On(18, 0.5, 2.8), On(18, 0.5, -2.8), On(18, 0.4, 2.8) },
                new[] { On(25, 0.5, -2.8), On(25, 0.5, 2.8), On(25, 0.4, -2.8) },
            };
            for (int k = 0; k < shot.Length; k++)
                Hazards.Add(new KartHazard { Id = "cannon_shot", A = shot[k][0], B = shot[k][0], Spots = shot[k], R = 2.0,
                    Period = GunsPeriod, Phase = GunsPhase + 1.4 + 0.95 * k, Warn = 1.6, On = 2.2 });
        }

        void DefineSlots()
        {
            Slots = new List<KartSlot>
            {
                new KartSlot("kraken", "tentacle", 1, 14.0, 9.0, 12.0, "its head and one eye come up beside the causeway when the pack is on it; four of its arms rise in the warning and slam down over their half of the road"),
                new KartSlot("kraken_arm", "", 4, 16.0, 1.6, 1.6, "its other arms: round the warship's bow and the lighthouse, tightening; one holds a rowing boat in the air"),
                new KartSlot("brawler", "brawl", 6, 0.5, 1.8, 0.6, "two tumble out of the tavern's door in the warning, the rest pile on top; dragged back in after"),
                new KartSlot("drunk", "", 5, 0.5, 1.8, 0.6, "leans on the street's walls, singing; one sleeps in the horse trough"),
                new KartSlot("window_thrower", "slops", 1, 0.5, 1.7, 0.6, "leans out upstairs with a bucket, looks, tips it"),
                new KartSlot("gunner", "fort_gun", 3, 0.5, 1.8, 0.6, "round the fort's gun: one holds the match, the others their ears"),
                new KartSlot("redcoat", "", 6, 0.5, 1.9, 0.6, "marches on the fort's wall; ducks in the broadside"),
                new KartSlot("hanged_skeleton", "gibbet", 1, 0.5, 1.7, 0.5, "sits in the swinging cage"),
                new KartSlot("smuggler", "", 8, 0.5, 1.8, 0.6, "hands crates and barrels from boat to dock in a chain; dives into the water for a kart"),
                new KartSlot("rat", "loose_cannon", 10, 0.5, 0.3, 0.2, "runs along the gun deck's beams ahead of the cannon"),
                new KartSlot("ghost_crew", "", 7, 0.5, 1.8, 0.6, "faint and green at the galleon's guns and wheel; still working; turns to watch the karts"),
                new KartSlot("ship_crew", "recoil", 14, 0.5, 1.8, 0.6, "leans on the warship's rails and cheers; to the guns when the drums beat"),
                new KartSlot("captain", "", 2, 0.6, 1.9, 0.6, "one on each ship's stern, shouting at the other, sword out"),
                new KartSlot("fishwife", "fish", 1, 0.6, 1.7, 0.6, "tips her barrow over in the warning, shakes a cod at the karts"),
                new KartSlot("parrot", "", 6, 0.5, 0.4, 0.9, "on the inn signs; swoops along with a kart for a few metres, swearing"),
                new KartSlot("gull", "", 20, 0.5, 0.4, 1.2, "round the masts and the fish; all up at once at the first gun"),
                new KartSlot("shark", "", 3, 4.0, 1.2, 1.4, "a fin round the warship and along the causeway"),
            };
        }

        /// <summary>The hazards that are always in one place (the falling shot isn't).</summary>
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
