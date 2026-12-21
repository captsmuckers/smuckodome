using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.World;
using UnityEngine;
using B = SmuckoDome.Game.World.Build;
using K = SmuckoDome.Modes.Paintball.Maps.PbKit;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Paintball.Maps
{
    /// <summary>
    /// scripts/modes/paintball/maps/mall.gd build (107-179), _cars (84-98), _deck (183-200), _ramp (204-222),
    /// _storefront (226-246), _bus_shelter (250-264): MALL PARKING LOT, rows of parked cars, cart corrals, light poles,
    /// a parking deck with ramps in the north middle, the shop fronts behind the north walkway, a bus shelter on the
    /// south edge. Mirrored on x = 0. 3D labels and models are missing in the port (their fallbacks are built).
    /// </summary>
    public sealed class MallMap : PbMapBuild
    {
        static readonly Rgba ASPHALT = K.Col(0.22, 0.22, 0.24);
        static readonly Rgba CONCRETE = K.Col(0.72, 0.71, 0.68);
        static readonly Rgba LINE = K.Col(0.95, 0.95, 0.92);
        static readonly Rgba STUCCO = K.Col(0.9, 0.82, 0.68);
        static readonly Rgba GLASS = K.Col(0.35, 0.55, 0.75);
        static readonly Rgba STEEL = K.Col(0.55, 0.58, 0.62);
        static readonly Rgba DARK = K.Col(0.2, 0.21, 0.24);

        const double DY = 3.2;                                    // parking deck level
        const double DECK_X = -9, DECK_Z = -18.5, DECK_W = 18, DECK_D = 10;   // Rect2(-9, -18.5, 18, 10): x, z, w, d
        const double RAMP_Z0 = -17.2, RAMP_Z1 = -12.8;           // ramp width (z range)
        const double RAMP_X = 16.5;                               // ramp foot (|x|); the top meets the deck at |x| = 9
        static readonly string[] MODELS = { "car/sedan", "car/suv", "car/hatchback-sports", "car/van", "car/taxi", "car/truck", "car/sedan", "car/police" };
        // Car rows (x > 0 side): [x, z from, z to, slots to leave empty]
        static readonly (double X, double Z0, double Z1, int[] Skip)[] ROWS =
        {
            (21.5, -18.5, 18.5, new[] { 3, 7, 8, 12 }), (13.0, 0.5, 18.5, new[] { 3 }), (5.6, 2.0, 16.5, new[] { 2 }),
        };
        static readonly Vec3[] CORRALS = { V(17.3, 0, 7.0), V(25.0, 0, -9.0) };
        static readonly Vec3[] POLES = { V(17.3, 0, -3.0), V(9.3, 0, 10.0), V(25.0, 0, 9.0), V(17.3, 0, 16.5), V(29.0, 0, -16.0) };

        static Vec3 V(double x, double y, double z) => K.V(x, y, z);

        static int RowSlots((double X, double Z0, double Z1, int[] Skip) row)
            => (int)Math.Round((row.Z1 - row.Z0) / 2.7, MidpointRounding.AwayFromZero) + 1;

        /// <summary>mall.gd _cars: the parked cars of one side, [pos, yaw, model].</summary>
        static List<(Vec3 Pos, double Yaw, string Model)> Cars(double s)
        {
            var o = new List<(Vec3 Pos, double Yaw, string Model)>();
            int k = 0;
            foreach (var row in ROWS)
            {
                double x = row.X;
                int n = RowSlots(row);
                for (int i = 0; i < n; i++)
                {
                    k++;
                    if (Array.IndexOf(row.Skip, i) >= 0)
                        continue;
                    double z = row.Z0 + i * 2.7;
                    double fwd = (i + k) % 3 != 0 ? 90.0 : -90.0;
                    o.Add((V(s * (x + (i % 2 == 0 ? 0.25 : -0.2)), 0, z), fwd, MODELS[(k * 5 + (int)x) % MODELS.Length]));
                }
            }
            o.Add((V(s * 4.3, 0, -13.5), s > 0 ? 0.0 : 180.0, "car/hatchback-sports"));   // under the deck
            return o;
        }

        public override void Build(IPbMapHost m)
        {
            var r = m.Root;
            m.WallIn(V(-37, -3, -30), V(37, 0, 29));
            Ground = B.Box(r, V(78, 1, 64), V(0, -0.5, 0), ASPHALT);
            K.FreshFriction(Ground);
            K.Skin(Ground, "asphalt", 4f);   // (map pass 1: real asphalt and concrete; the cars are the kit's police cars)
            var mm = new K.Batch();
            var lines = new List<Vec3>();
            foreach (double s in new[] { -1.0, 1.0 })
            {
                // parked cars: one body per side for all of them, the models batched
                var body = new GameObject("cars").transform;
                body.SetParent(r, false);
                foreach (var c in Cars(s))
                    K.Car(r, c.Pos, c.Yaw, c.Model, mm, 4.2, 1.9, body);
                // stall lines either side of every slot of each row
                foreach (var row in ROWS)
                {
                    int n = RowSlots(row);
                    for (int i = 0; i < n + 1; i++)
                    {
                        double z = row.Z0 + (i - 0.5) * 2.7;
                        foreach (double dx in new[] { -1.6, 1.6 })
                            lines.Add(V(s * (row.X + dx), 0.012, z));
                    }
                }
                // cart corrals: a low rail pen with trolleys nested inside
                foreach (var cr in CORRALS)
                {
                    var c = V(s * cr.X, 0, cr.Z);
                    // rails, posts and trolleys stop paint; a players-only box keeps people out of the pen (it used to
                    // be one solid invisible 1.2 x 1.1 x 3.4 box: paint stopped under the trolleys and between rails)
                    B.Barrier(r, V(1.2, 1.1, 3.4), c + V(0, 0.55, 0));
                    foreach (double k in new[] { -0.6, 0.6 })
                    {
                        B.Box(r, V(0.06, 0.06, 3.4), c + V(k, 1.05, 0), STEEL);
                        B.Box(r, V(0.06, 0.06, 3.4), c + V(k, 0.55, 0), STEEL);
                        foreach (double z in new[] { -1.7, 0.0, 1.7 })
                            B.Box(r, V(0.06, 1.1, 0.06), c + V(k, 0.55, z), STEEL);
                    }
                    for (int i = 0; i < 4; i++)
                    {
                        double tz = -1.2 + i * 0.7;
                        B.Box(r, V(0.7, 0.5, 0.75), c + V(0, 0.6, tz), K.Col(0.75, 0.15, 0.15));
                        B.Box(r, V(0.72, 0.04, 0.04), c + V(0, 0.95, tz - 0.38), K.Col(0.75, 0.15, 0.15), default, false);
                    }
                    B.LabelText(r, "CARTS", c + V(0, 1.4, 1.75), 30, K.Col(1, 1, 1), false, outline: 8, doubleSided: false);
                }
                // light poles (thin colliders, a lamp head)
                foreach (var lp in POLES)
                {
                    var c = V(s * lp.X, 0, lp.Z);
                    B.Cyl(r, 0.12, 7.0, c + V(0, 3.5, 0), DARK);
                    B.Cyl(r, 0.4, 0.25, c + V(0, 0.12, 0), CONCRETE);
                    B.Box(r, V(1.6, 0.18, 0.5), c + V(0, 7.0, 0), DARK);
                    B.Box(r, V(1.4, 0.04, 0.4), c + V(0, 6.89, 0), K.Col(1.0, 0.97, 0.8), default, false);
                }
                // the ramp up to the deck and its parapet
                DeckRamp(r, s);
                // staff parking at each end: kerb, painted bay
                K.Skin(B.Box(r, V(0.3, 0.15, 44), V(s * 28.0, 0.075, 0), CONCRETE, default, false), "concrete", 2f);
                B.Paint(r, "STAFF ONLY", V(s * 33.0, 0.02, 8.0), 70, K.Col(1, 1, 0.7, 0.8), s < 0 ? 90.0 : -90.0);
                // planter islands at the aisle ends (low: shoot over, can't walk through)
                foreach (double z in new[] { -5.0 })
                {
                    var pc = V(s * 13.0, 0, z);
                    K.Skin(B.Box(r, V(3.4, 0.6, 1.4), pc + V(0, 0.3, 0), CONCRETE), "concrete", 2f);
                    mm.Add("nature/plant_bushLarge", pc + V(-0.8, 0.6, 0), V(0, 0.9, 0), 20.0);
                    mm.Add("nature/plant_bushLarge", pc + V(0.8, 0.6, 0), V(0, 0.9, 0), 80.0);
                }
                // edge walls: kerbs + low walls behind the bases, the decks (mall walkway north, sidewalk south)
                Dress.Tile(B.Box(r, V(0.4, 1.2, 46), V(s * 35.2, 0.6, 0), CONCRETE), "kit/concrete_low", 2.4f, 90f);
                Dress.Tile(B.Box(r, V(70.8, 1.2, 0.3), V(0, 0.6, s * 22.6), CONCRETE), "kit/concrete_low", 2.4f, 90f);
                K.Deck(r, s, Data.DeckZ, 22.0, 2.2, CONCRETE.Darkened(0.1), CONCRETE.Lightened(0.1), "", "concrete");
            }
            K.Many(r, V(1.4, 0.012, 0.1), lines, LINE);
            // aisle arrows down the middle
            foreach (double z in new[] { -2.0, 10.0 })
                B.Paint(r, "SLOW", V(0, 0.02, z), 80, K.Col(1, 1, 1, 0.7), 0.0);
            for (int t = 0; t < 2; t++)
                K.Base(r, Data, t, new Vec2(4.0f, 7.5f));
            ParkingDeck(r);
            Storefront(r, Data.DeckZ);
            BusShelter(r);
            mm.Flush(r);
            B.Surround(r, V(0, 0, 4), new Vec2(38, 26), 91, "swe");
        }

        /// <summary>No loose props on this map (pb_map.gd props: pass).</summary>
        public override void Props(IPbMapHost m) { }

        /// <summary>mall.gd _deck: the parking deck, a slab on pillars, a parapet with gaps where the ramps come in.</summary>
        static void ParkingDeck(Transform r)
        {
            var c = V(DECK_X + DECK_W * 0.5, 0, DECK_Z + DECK_D * 0.5);
            K.Skin(B.Box(r, V(DECK_W, 0.3, DECK_D), c + V(0, DY - 0.15, 0), CONCRETE), "concrete", 2.5f);
            K.Skin(B.Box(r, V(DECK_W - 0.4, 0.01, DECK_D - 0.4), c + V(0, DY + 0.005, 0), ASPHALT, default, false), "asphalt", 4f);
            foreach (double x in new[] { -6.5, -2.5, 2.5, 6.5 })
                foreach (double z in new[] { -16.0, -11.0 })
                    K.Skin(B.Box(r, V(0.6, DY - 0.3, 0.6), V(x, (DY - 0.3) * 0.5, z), CONCRETE.Darkened(0.05)), "concrete", 1.5f);
            // parapet: south (toward the lot) has two shooting gaps, north solid, the ends open at the ramps
            K.WallX(r, DECK_Z + DECK_D, DECK_X, DECK_X + DECK_W, DY, 1.05, CONCRETE, new[] { new[] { -1.2, 1.2, 0.5, 1.05 } }, 0.3, "concrete");
            K.WallX(r, DECK_Z, DECK_X, DECK_X + DECK_W, DY, 1.05, CONCRETE, null, 0.3, "concrete");
            foreach (double s in new[] { -1.0, 1.0 })
            {
                K.WallZ(r, s * 9.0, DECK_Z, RAMP_Z0, DY, 1.05, CONCRETE, null, 0.3, "concrete");
                K.WallZ(r, s * 9.0, RAMP_Z1, DECK_Z + DECK_D, DY, 1.05, CONCRETE, null, 0.3, "concrete");
            }
            B.Box(r, V(DECK_W, 0.12, 0.32), V(0, DY + 0.5, DECK_Z + DECK_D), K.Col(0.95, 0.75, 0.2), default, false);
            B.Paint(r, "LEVEL 2", V(0, DY + 0.02, -16.0), 90, K.Col(1, 1, 1, 0.75), 0.0);
            foreach (double x in new[] { -4.0, 4.0 })
                B.Paint(r, "P", V(x, DY + 0.02, -12.5), 120, K.Col(1, 1, 1, 0.5), 0.0);
        }

        /// <summary>mall.gd _ramp: a ramp up to the deck along x, with the space under it filled in (no wedge to get stuck
        /// in) and low walls along both edges.</summary>
        static void DeckRamp(Transform r, double s)
        {
            double zc = (RAMP_Z0 + RAMP_Z1) * 0.5;
            double w = RAMP_Z1 - RAMP_Z0;
            K.Stairs(r, V(s * RAMP_X, 0, zc), V(s * 9.0, DY, zc), w, CONCRETE.Darkened(0.05));
            double ln = RAMP_X - 9.0;
            const int n = 4;
            for (int i = 0; i < n; i++)
            {
                double x0 = RAMP_X - ln * (i + 1) / n;
                double x1 = RAMP_X - ln * i / n;
                double h = DY * i / n;
                if (h > 0.05)
                    K.Skin(B.Box(r, V(x1 - x0, h, w), V(s * (x0 + x1) * 0.5, h * 0.5, zc), CONCRETE.Darkened(0.15)), "concrete", 2f);
            }
            double ang = Math.Atan2(DY, ln) * 180.0 / Math.PI;
            double sl = Math.Sqrt(ln * ln + DY * DY);
            foreach (double z in new[] { RAMP_Z0 - 0.15, RAMP_Z1 + 0.15 })
            {
                K.Skin(B.Box(r, V(sl, 0.9, 0.3), V(s * (RAMP_X + 9.0) * 0.5, DY * 0.5 + 0.45, z), CONCRETE, V(0, 0, -s * ang)), "concrete", 2f);
                K.Skin(B.Box(r, V(ln, DY * 0.5, 0.3), V(s * (RAMP_X + 9.0) * 0.5, DY * 0.25, z), CONCRETE.Darkened(0.1)), "concrete", 2f);
            }
            B.Paint(r, "UP", V(s * (RAMP_X - 1.0), 0.45, zc), 90, K.Col(1, 1, 1, 0.7), -90.0 * s);
        }

        /// <summary>mall.gd _storefront: a long shop front behind the north walkway (where the hecklers stand), shop windows,
        /// signs, an awning over the walkway.</summary>
        static void Storefront(Transform r, double deckZ)
        {
            double z = -(deckZ + 2.7);
            K.Skin(B.Box(r, V(76, 9.0, 1.0), V(0, 4.5, z - 0.5), STUCCO), "concrete_b", 3f, STUCCO.Lightened(0.3));
            B.Box(r, V(76, 0.6, 1.4), V(0, 9.2, z - 0.4), K.Col(0.75, 0.35, 0.3), default, false);
            var shops = new (string Name, Rgba Col)[]
            {
                ("PRETZEL\nPALACE", K.Col(0.95, 0.6, 0.2)), ("SOCK\nEMPORIUM", K.Col(0.6, 0.4, 0.85)), ("BARGAIN BARN", K.Col(0.85, 0.25, 0.25)),
                ("SMUCKO MART", K.Col(0.25, 0.55, 0.95)), ("PET PALS", K.Col(0.3, 0.7, 0.4)), ("GAME\nHUT", K.Col(0.95, 0.8, 0.2)),
            };
            var xs = new[] { -30.0, -20.0, -9.5, 4.0, 18.5, 29.5 };
            for (int i = 0; i < shops.Length; i++)
            {
                double x = xs[i];
                double w = i != 2 && i != 3 ? 8.6 : 11.0;
                B.Box(r, V(w - 1.2, 3.0, 0.1), V(x, 4.1, z + 0.02), GLASS, default, false);
                B.Box(r, V(1.8, 2.4, 0.12), V(x, 3.4, z + 0.05), K.Col(0.2, 0.3, 0.38), default, false);
                B.Box(r, V(w - 0.6, 1.4, 0.3), V(x, 7.0, z + 0.15), shops[i].Col);
                B.LabelText(r, shops[i].Name, V(x, 7.0, z + 0.32), shops[i].Name.Contains("\n") ? 72 : 110, K.Col(1, 1, 0.95), false, outline: 16, doubleSided: false);
                K.Skin(B.Box(r, V(0.4, 6.0, 0.4), V(x + w * 0.5, 3.0, z + 0.1), STUCCO.Darkened(0.1)), "concrete", 2f);
            }
            // awning over the walkway
            B.Box(r, V(76, 0.2, 3.2), V(0, 5.6, z + 1.4), K.Col(0.75, 0.35, 0.3), V(-8, 0, 0));
            for (int x = -34; x < 35; x += 8)
                B.Box(r, V(0.2, 3.4, 0.2), V(x, 3.9, z + 2.8), DARK);
        }

        /// <summary>mall.gd _bus_shelter: the bus shelter on the south edge, a back panel, a roof, a bench, a timetable.</summary>
        static void BusShelter(Transform r)
        {
            var c = V(0, 0, 19.6);
            var pane = K.Col(0.6, 0.8, 0.95, 0.4);
            B.Box(r, V(5.0, 2.4, 0.12), c + V(0, 1.3, 0.8), pane);
            foreach (double x in new[] { -2.5, 2.5 })
            {
                B.Box(r, V(0.12, 2.6, 1.8), c + V(x, 1.3, 0), pane);
                B.Box(r, V(0.14, 2.6, 0.14), c + V(x, 1.3, 0.8), DARK);
            }
            B.Box(r, V(5.4, 0.15, 2.2), c + V(0, 2.65, 0.1), DARK);
            B.Box(r, V(3.6, 0.45, 0.5), c + V(0, 0.225, 0.45), K.Col(0.3, 0.5, 0.75));
            B.Box(r, V(1.4, 0.8, 0.06), c + V(1.6, 1.6, 0.73), K.Col(0.95, 0.95, 0.9), default, false);
            B.LabelText(r, "BUS 9\nEVERY\nSO OFTEN", c + V(1.6, 1.6, 0.69), 22, K.Col(0.15, 0.15, 0.2), false, outline: 0, yawDeg: 180.0, doubleSided: false);
            B.Box(r, V(2.8, 0.04, 1.2), c + V(0, 0.02, -1.6), K.Col(0.95, 0.8, 0.2, 0.9), default, false);
            B.Paint(r, "BUS", c + V(0, 0.05, -1.6), 70, K.Col(0.2, 0.2, 0.2, 0.85), 180.0);
        }
    }
}
