using System;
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
    /// scripts/modes/paintball/maps/park.gd build (101-150), _gazebo (154-171), _pond (175-191), _tower (196-236),
    /// _shelter (240-263): PINECONE PARK, a town park. Bases at the two park gates, a gazebo in the middle, a duck pond
    /// north of it, a playground tower and a picnic shelter each side. Mirrored on x = 0. 3D labels and models are
    /// missing in the port (their fallbacks are built).
    /// </summary>
    public sealed class ParkMap : PbMapBuild
    {
        static readonly Rgba GRASS = K.Col(0.36, 0.62, 0.28);
        static readonly Rgba PATH = K.Col(0.8, 0.74, 0.6);
        static readonly Rgba WOOD = K.Col(0.55, 0.38, 0.22);
        static readonly Rgba DARK_WOOD = K.Col(0.32, 0.2, 0.12);
        static readonly Rgba WHITE = K.Col(0.95, 0.95, 0.95);
        static readonly Rgba[] PLAY = { K.Col(0.98, 0.78, 0.2), K.Col(0.3, 0.75, 0.9), K.Col(0.95, 0.45, 0.6) };

        static readonly Vec3 POND = V(0, 0, 13.5);
        const double POND_R = 5.2;
        const double GZ_R = 3.4;                        // gazebo radius
        static readonly Vec3 TOWER = V(15.5, 0, 10.0);  // playground climbing tower (x > 0 side)
        const double TOWER_Y = 2.4;
        static readonly Vec3 SHELTER = V(14.0, 0, -12.0);
        static readonly Vec3[] TREES =
        {
            V(8, 0, -14), V(9.5, 0, 19.5), V(21, 0, -15.5), V(25.5, 0, 15), V(26, 0, -11),
            V(19, 0, 2.8), V(10.5, 0, -2.6), V(30, 0, 18.5), V(30, 0, -20.5), V(4.5, 0, -21),
            V(13.5, 0, 20.5), V(28.5, 0, 9.0), V(6.5, 0, 7.6),
        };

        static Vec3 V(double x, double y, double z) => K.V(x, y, z);

        public override void Build(IPbMapHost m)
        {
            var r = m.Root;
            m.WallIn(V(-36, -3, -28), V(36, 0, 28));
            Ground = B.Box(r, V(74, 1, 58), V(0, -0.5, 0), GRASS);
            K.FreshFriction(Ground);
            bool field = Dress.Skin(Ground, "grass", 3f);   // (map pass 1: turf, concrete paths, no painted stripes)
            var mm = new K.Batch();
            // Mowed stripes and gravel paths: a long one east-west, a loop round the pond, spurs to the shelters
            for (int i = 0; i < 11 && !field; i++)
                B.Box(r, V(64, 0.01, 2.0), V(0, 0.006, -20 + i * 4.0), GRASS.Lightened(0.07), default, false);
            K.Skin(B.Box(r, V(60, 0.03, 2.4), V(0, 0.016, 0), PATH, default, false), "concrete_c", 2.5f);
            K.Skin(B.Box(r, V(2.4, 0.03, 16), V(0, 0.017, -12), PATH, default, false), "concrete_c", 2.5f);
            K.Skin(B.Cyl(r, POND_R + 2.2, 0.025, POND + V(0, 0.013, 0), PATH, default, false), "concrete_c", 2.5f);
            // Edges: a hedge wall with a fence behind the bases; low walls under the decks
            foreach (double s in new[] { -1.0, 1.0 })
            {
                K.FenceWall(r, V(0.2, 1.4, 44), V(s * 33.2, 0.7, 0));
                Dress.Tile(B.Box(r, V(66.6, 1.2, 0.2), V(0, 0.6, s * 22.6), WHITE), "kit/concrete_low", 2.4f, 90f);
                K.Deck(r, s, Data.DeckZ, 20.0, 2.2, WOOD, DARK_WOOD);
                for (int x = -30; x < 31; x += 4)
                    mm.Add("nature/plant_bushLarge", V(x + 1.0, 0, s * 21.9), V(0, 1.1, 0), x * 25.0);
                // Park gate behind each base: two brick pillars and an arch sign
                foreach (double z in new[] { -4.6, 4.6 })
                {
                    K.Skin(B.Box(r, V(1.0, 3.2, 1.0), V(s * 32.4, 1.6, z), K.Col(0.6, 0.33, 0.25)), "concrete_b", 1.5f);
                    K.Skin(B.Box(r, V(1.2, 0.3, 1.2), V(s * 32.4, 3.35, z), K.Col(0.85, 0.82, 0.75)), "concrete", 1.5f);
                }
                B.Box(r, V(0.3, 0.9, 9.4), V(s * 32.4, 3.9, 0), DARK_WOOD);
                B.LabelText(r, "PINECONE PARK", V(s * 32.2, 3.9, 0), 64, K.Col(1, 0.92, 0.6), false, outline: 12, yawDeg: -90.0 * s, doubleSided: false);
            }
            B.Board(r, "PINECONE\nPARK", V(0, 0, -21.2), 0.0, 40);
            for (int t = 0; t < 2; t++)
                K.Base(r, Data, t, new Vec2(4.0f, 7.5f));
            Gazebo(r);
            Pond(r, mm);
            var kinds = new[] { "nature/tree_pineRoundA", "nature/tree_oak", "nature/tree_default", "nature/tree_tall" };
            foreach (double s in new[] { -1.0, 1.0 })
            {
                Tower(r, s);
                Shelter(r, s);
                // swings next to the tower (visual frame; the seats are just for looks)
                var sw = V(s * (TOWER.X + 1.0), 0, TOWER.Z + 5.8);
                foreach (double dx in new[] { -2.0, 2.0 })
                    foreach (double dz in new[] { -0.7, 0.7 })
                        B.Box(r, V(0.12, 2.6, 0.12), sw + V(dx, 1.25, dz * 0.9), PLAY[1], V(dz * 18.0, 0, 0));
                B.Cyl(r, 0.08, 4.2, sw + V(0, 2.5, 0), PLAY[1], V(0, 0, 90));
                foreach (double dx in new[] { -1.0, 1.0 })
                {
                    B.Box(r, V(0.6, 0.06, 0.3), sw + V(dx, 0.55, 0), K.Col(0.2, 0.2, 0.22), default, false);
                    foreach (double k in new[] { -0.25, 0.25 })
                        B.Box(r, V(0.03, 1.95, 0.03), sw + V(dx + k, 1.55, 0), K.Col(0.5, 0.5, 0.5), default, false);
                }
                // Trees (trunks collide), benches and lamp posts along the paths
                foreach (var tr in TREES)
                    K.Tree(r, V(s * tr.X, 0, tr.Z), kinds[(int)Math.Abs(tr.X + tr.Z) % kinds.Length], 7.5, 0.7, mm);
                foreach (double bx in new[] { 9.0, 24.0 })
                    foreach (double bz in new[] { -1.9, 1.9 })
                        K.Solid(r, "holiday/bench", V(s * bx, 0, bz), V(1.5, 0, 0.6), bz > 0 ? 0.0 : 180.0, false, mm, (V(1.5, 0.8, 0.6), V(s * bx, 0.4, bz)));
                foreach (double lx in new[] { 5.0, 16.5, 27.0 })
                {
                    B.Cyl(r, 0.09, 3.6, V(s * lx, 1.8, -1.6), K.Col(0.18, 0.2, 0.22));
                    K.Solid(r, "holiday/lantern", V(s * lx, 3.4, -1.6), V(0, 0.9, 0), 0.0, false, mm);
                }
                foreach (var sp in Data.Sprinklers)
                    B.Cyl(r, 0.12, 0.1, sp + V(0, 0.05, 0), K.Col(0.3, 0.3, 0.3), default, false);
            }
            mm.Flush(r);
            B.Surround(r, Vec3.Zero, new Vec2(37, 28), 77, "nswe");
        }

        /// <summary>No loose props on this map (pb_map.gd props: pass).</summary>
        public override void Props(IPbMapHost m) { }

        /// <summary>The gazebo: a low round floor, 8 posts, chest-high rails between them except the 4 ways in, a roof.</summary>
        static void Gazebo(Transform r)
        {
            B.Cyl(r, GZ_R, 0.2, V(0, 0.1, 0), K.Col(0.92, 0.9, 0.85));
            B.Cyl(r, GZ_R + 0.4, 0.08, V(0, 0.04, 0), K.Col(0.75, 0.72, 0.66), default, false);
            for (int k = 0; k < 8; k++)
            {
                double a = Math.PI * 2.0 * (k + 0.5) / 8.0;
                var p = V(Math.Cos(a), 0, Math.Sin(a)) * (float)(GZ_R - 0.15);
                B.Cyl(r, 0.13, 3.0, p + V(0, 1.6, 0), WHITE);
            }
            for (int k = 0; k < 8; k++)
            {
                double a = Math.PI * 2.0 * k / 8.0;
                if (k % 2 == 0)
                    continue;   // entrances at 0, 90, 180, 270 degrees
                var p = V(Math.Cos(a), 0, Math.Sin(a)) * (float)((GZ_R - 0.15) * Math.Cos(Math.PI / 8.0));
                B.Box(r, V(0.12, 0.95, 2.5), p + V(0, 0.67, 0), WHITE, V(0, -a * 180.0 / Math.PI, 0));
            }
            var roof = K.Col(0.45, 0.62, 0.5);
            B.Cyl(r, GZ_R + 0.6, 0.22, V(0, 3.2, 0), roof);
            B.Cyl(r, GZ_R - 0.6, 0.3, V(0, 3.45, 0), roof);
            B.Cyl(r, 1.4, 0.35, V(0, 3.75, 0), roof);
            B.Cyl(r, 0.2, 0.7, V(0, 4.2, 0), K.Col(0.95, 0.8, 0.3));
        }

        /// <summary>The duck pond: shallow water you can wade through (washes paint off), a stone rim, lily pads, ducks.</summary>
        static void Pond(Transform r, K.Batch mm)
        {
            B.Cyl(r, POND_R, 0.02, POND + V(0, 0.02, 0), K.Col(0.18, 0.32, 0.38), default, false);
            B.Cyl(r, POND_R - 0.1, 0.32, POND + V(0, 0.16, 0), K.Col(0.3, 0.6, 1.0, 0.6), default, false);
            for (int i = 0; i < 14; i++)
            {
                double a = Math.PI * 2.0 * i / 14.0;
                if (i == 0 || i == 7)
                    continue;   // two gaps to wade in east and west
                K.Solid(r, "nature/rock_largeA", POND + V(Math.Cos(a), 0, Math.Sin(a)) * (float)(POND_R + 0.2), V(1.1, 0.45, 0), -a * 180.0 / Math.PI, false, mm);
            }
            foreach (var p in new[] { V(-2, 0, 1.5), V(2.4, 0, -1.2), V(-0.6, 0, -2.8), V(1.0, 0, 2.6) })
                mm.Add("nature/lily_large", POND + p + V(0, 0.3, 0), V(0.9, 0, 0), p.X * 50.0);
            var duck = K.Col(1.0, 0.85, 0.2);
            foreach (var p in new[] { V(-1.0, 0, 0.4), V(1.6, 0, 1.0), V(0.2, 0, -1.6) })
            {
                var d = POND + p + V(0, 0.38, 0);
                var rot = V(0, p.X * 60.0, 0);
                B.Box(r, V(0.34, 0.2, 0.26), d, duck, rot);
                B.Box(r, V(0.16, 0.16, 0.16), d + V(0.12, 0.16, 0), duck, rot);
                B.Box(r, V(0.08, 0.05, 0.06), d + V(0.23, 0.15, 0), K.Col(1.0, 0.5, 0.1), rot, false);
            }
            B.Paint(r, "DUCK POND\nNO FISHING", POND + V(0, 0.04, -POND_R - 1.5), 54, K.Col(1, 1, 1, 0.7));
        }

        /// <summary>A playground climbing tower: a platform on posts, rails, stairs up from the middle side, a slippery
        /// slide down the outside, monkey bars.</summary>
        static void Tower(Transform r, double s)
        {
            var c = V(s * TOWER.X, 0, TOWER.Z);
            double y = TOWER_Y;
            var col = PLAY[0];
            B.Box(r, V(3.0, 0.2, 3.0), c + V(0, y - 0.1, 0), WOOD);
            foreach (double dx in new[] { -1.4, 1.4 })
                foreach (double dz in new[] { -1.4, 1.4 })
                    B.Box(r, V(0.22, y + 2.5, 0.22), c + V(dx, (y + 2.5) * 0.5, dz), PLAY[2]);
            // rails: inner side (toward the centre, -s) solid, the +z side solid, gaps for the stairs (-z) and the slide (+s)
            B.Box(r, V(0.12, 1.0, 2.8), c + V(-s * 1.45, y + 0.5, 0), col);
            B.Box(r, V(2.8, 1.0, 0.12), c + V(0, y + 0.5, 1.45), col);
            B.Box(r, V(0.55, 1.0, 0.12), c + V(-s * 1.17, y + 0.5, -1.45), col);
            B.Box(r, V(0.55, 1.0, 0.12), c + V(s * 1.17, y + 0.5, -1.45), col);
            B.Box(r, V(0.12, 1.0, 0.8), c + V(s * 1.45, y + 0.5, 1.0), col);
            B.Box(r, V(0.12, 1.0, 0.8), c + V(s * 1.45, y + 0.5, -1.0), col);
            // a pointy roof
            B.Box(r, V(3.4, 0.15, 3.4), c + V(0, y + 2.6, 0), PLAY[1]);
            B.Cyl(r, 1.2, 0.5, c + V(0, y + 2.9, 0), PLAY[1]);
            // stairs up from -z
            K.Stairs(r, c + V(0, 0, -6.6), c + V(0, y, -1.5), 1.6, col.Darkened(0.2));
            foreach (double k in new[] { -0.85, 0.85 })
                B.Box(r, V(0.08, 0.1, 5.6), c + V(k, y * 0.5 + 0.95, -4.05), PLAY[2], V(-Math.Atan2(y, 5.1) * 180.0 / Math.PI, 0, 0), false);
            // slide down the outside (+s): slippery, steep
            var sl = K.Ramp(r, 1.0, 4.2, y, c + V(s * 3.6, y * 0.5 - 0.05, 0), -90.0 * s + 180.0, PLAY[1]);
            sl.AddComponent<SlipperyGround>();
            foreach (double k in new[] { -0.55, 0.55 })
                B.Box(r, V(4.9, 0.3, 0.06), c + V(s * 3.6, y * 0.5 + 0.2, k), PLAY[1].Darkened(0.2), V(0, 0, -s * Math.Atan2(y, 4.2) * 180.0 / Math.PI), false);
            // monkey bars over to a little frame toward the pond side
            var mb = c + V(-s * 3.8, 0, 0.0);
            foreach (double dz in new[] { -0.5, 0.5 })
            {
                B.Box(r, V(0.12, 2.2, 0.12), mb + V(-s * 1.0, 1.1, dz), PLAY[2]);
                B.Box(r, V(3.6, 0.08, 0.08), mb + V(s * 0.6, 2.2, dz), PLAY[2]);
            }
            for (int i = 0; i < 6; i++)
                B.Box(r, V(0.06, 0.06, 1.0), mb + V(s * (-0.8 + i * 0.55), 2.22, 0), K.Col(0.75, 0.75, 0.78));
            // wood chips under it all
            B.Box(r, V(12, 0.03, 15), c + V(0, 0.014, -1.0), K.Col(0.62, 0.45, 0.3), default, false);
        }

        /// <summary>A picnic shelter: a roof on four posts, two picnic tables under it.</summary>
        static void Shelter(Transform r, double s)
        {
            var c = V(s * SHELTER.X, 0, SHELTER.Z);
            foreach (double dx in new[] { -2.8, 2.8 })
                foreach (double dz in new[] { -1.9, 1.9 })
                    B.Box(r, V(0.25, 3.0, 0.25), c + V(dx, 1.5, dz), DARK_WOOD);
            B.Box(r, V(6.6, 0.2, 4.6), c + V(0, 3.1, 0), K.Col(0.6, 0.26, 0.2));
            foreach (double k in new[] { -1.0, 1.0 })
                B.Box(r, V(6.8, 0.2, 2.6), c + V(0, 3.55, k * 1.15), K.Col(0.6, 0.26, 0.2), V(k * 20.0, 0, 0));
            K.Skin(B.Box(r, V(6.6, 0.03, 4.6), c + V(0, 0.016, 0), K.Col(0.72, 0.71, 0.68), default, false), "concrete", 2f);
            foreach (double tx in new[] { -1.6, 1.6 })
            {
                var t = c + V(tx, 0, 0);
                // (the top, the benches and the A-frame legs are what stops paint: it used to be one 0.9 x 0.8 x 2.2 box)
                B.Box(r, V(0.9, 0.08, 2.2), t + V(0, 0.78, 0), WOOD);
                foreach (double bx in new[] { -0.75, 0.75 })
                    B.Box(r, V(0.3, 0.06, 2.2), t + V(bx, 0.45, 0), WOOD);
                foreach (double lz in new[] { -0.85, 0.85 })
                {
                    B.Box(r, V(1.6, 0.06, 0.08), t + V(0, 0.4, lz), DARK_WOOD, V(0, 0, 25));
                    B.Box(r, V(1.6, 0.06, 0.08), t + V(0, 0.4, lz), DARK_WOOD, V(0, 0, -25));
                }
            }
            var tc = c + V(s * 3.4, 0, 2.6);
            K.Solid(r, "furniture/trashcan", tc, V(0, 1.0, 0), 0.0, false, null, (V(0.6, 1.0, 0.6), tc + V(0, 0.5, 0)));
        }
    }
}
