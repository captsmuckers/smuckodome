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
    /// scripts/modes/paintball/maps/culdesac.gd build (108-187), _house (193-266), _treehouse (269-281): CUL-DE-SAC
    /// SHOWDOWN, two rival families in matching two-storey houses across a dead-end street. Mirrored on x = 0. 3D labels
    /// and models are missing in the port (their fallbacks are built).
    /// </summary>
    public sealed class CuldesacMap : PbMapBuild
    {
        static readonly Rgba GRASS = K.Col(0.36, 0.62, 0.28);
        static readonly Rgba ASPHALT = K.Col(0.22, 0.22, 0.24);
        static readonly Rgba CONCRETE = K.Col(0.72, 0.71, 0.68);
        static readonly Rgba WOOD = K.Col(0.55, 0.38, 0.22);
        static readonly Rgba DARK_WOOD = K.Col(0.32, 0.2, 0.12);
        static readonly Rgba WHITE = K.Col(0.95, 0.95, 0.95);
        static readonly Rgba FLOOR = K.Col(0.62, 0.45, 0.3);
        static readonly Rgba[] SIDING = { K.Col(0.93, 0.66, 0.6), K.Col(0.62, 0.76, 0.93) };   // the Reds' house, the Blues' house
        static readonly Rgba[] ROOF = { K.Col(0.45, 0.2, 0.18), K.Col(0.2, 0.26, 0.42) };
        static readonly Rgba[] TRIM = { K.Col(0.95, 0.3, 0.25), K.Col(0.3, 0.52, 1.0) };

        const double HX0 = 8.0;     // house front wall (|x|)
        const double HX1 = 16.0;    // house back wall
        const double HZ = 6.0;      // house half width
        const double UP = 3.0;      // upstairs floor
        const double WALL_H = 2.7;  // wall height per floor
        const double ST_Z = -5.25;  // stairs run along x here (inside the -z wall)
        const double ST_X0 = 9.4;   // stairs bottom ... top (|x|)
        const double ST_X1 = 15.6;
        static readonly Vec3 TH = V(8.0, 2.6, 10.5);   // treehouse platform centre (x > 0 side)
        static readonly Vec3 VAN_POS = V(0, 0, -2.5), VAN_SIZE = V(2.6, 3.0, 7.2);

        static Vec3 V(double x, double y, double z) => K.V(x, y, z);
        static double[] H(params double[] v) => v;

        public override void Build(IPbMapHost m)
        {
            var r = m.Root;
            m.WallIn(V(-25, -3, -19), V(25, 0, 19));
            Cage(m, 22.4, 13.5);   // the back fences (x) and the side fences / street ends (z): no bounce clears them
            Ground = B.Box(r, V(52, 1, 40), V(0, -0.5, 0), GRASS);
            K.FreshFriction(Ground);
            K.Skin(Ground, "grass", 3f);   // (map pass 1: real surfaces: turf, asphalt, concrete)
            var mm = new K.Batch();
            // The street: a strip in from the +z edge, a turning circle in the middle, curbs and sidewalks.
            K.Skin(B.Box(r, V(9, 0.04, 16), V(0, 0.02, 5.5), ASPHALT, default, false), "asphalt", 4f);
            K.Skin(B.Cyl(r, 7.6, 0.04, V(0, 0.021, -3.5), ASPHALT, default, false), "asphalt", 4f);
            K.Skin(B.Cyl(r, 8.4, 0.03, V(0, 0.012, -3.5), CONCRETE, default, false), "concrete", 3f);
            foreach (double s in new[] { -1.0, 1.0 })
                K.Skin(B.Box(r, V(1.0, 0.03, 9.5), V(s * 5.0, 0.016, 8.6), CONCRETE, default, false), "concrete", 2f);
            for (int i = 0; i < 4; i++)
                B.Box(r, V(0.12, 0.012, 1.4), V(0, 0.045, 1.5 + i * 3.0), K.Col(0.95, 0.85, 0.3), default, false);   // centre line
            B.Paint(r, "DEAD END", V(0, 0.05, -9.5), 90, K.Col(1, 1, 1, 0.75), 0.0);
            // Edges: back fences, the end of the street, a barricade where the road leaves
            foreach (double s in new[] { -1.0, 1.0 })
            {
                K.FenceWall(r, V(0.2, 1.4, 26), V(s * 22.3, 0.7, 0));
                K.FenceWall(r, V(17.4, 1.4, 0.2), V(s * 13.7, 0.7, -13.2));
                K.FenceWall(r, V(17.4, 1.4, 0.2), V(s * 13.7, 0.7, 13.2));
                // backyard side fences with a gate gap at |z| 7 .. 8.8
                foreach (double zs in new[] { -1.0, 1.0 })
                {
                    K.FenceWall(r, V(0.2, 1.4, 1.0), V(s * HX1, 0.7, zs * 6.5));
                    K.FenceWall(r, V(0.2, 1.4, 4.2), V(s * HX1, 0.7, zs * 10.9));
                    B.Box(r, V(0.14, 1.6, 0.14), V(s * HX1, 0.8, zs * 7.0), WHITE);
                    B.Box(r, V(0.14, 1.6, 0.14), V(s * HX1, 0.8, zs * 8.8), WHITE);
                }
            }
            Dress.Tile(B.Box(r, V(10.0, 1.4, 0.3), V(0, 0.7, -13.2), K.Col(0.85, 0.82, 0.75)), "kit/concrete_fence", 2.6f, 90f);
            // the road-closed barricade: its boards stop paint, a player-only wall keeps people in (it used to be one
            // invisible 10 x 1.4 m box: paint stopped in the gaps)
            foreach (double x in new[] { -3.0, 0.0, 3.0 })
            {
                B.Box(r, V(2.2, 0.25, 0.12), V(x, 1.0, 13.3), K.Col(0.95, 0.5, 0.1));
                B.Box(r, V(2.2, 0.25, 0.12), V(x, 0.6, 13.3), WHITE);
            }
            B.Barrier(r, V(10.0, 1.4, 0.3), V(0, 0.7, 13.3));
            B.Board(r, "ROAD CLOSED\nFAMILY FEUD", V(0, 1.9, 13.25), 180.0, 30);
            // Heckler decks: the neighbours' porches at both ends of the street
            foreach (double s in new[] { -1.0, 1.0 })
                K.Deck(r, s, Data.DeckZ, 14.0, 2.2, WOOD, DARK_WOOD);
            // The two houses
            for (int t = 0; t < 2; t++)
            {
                House(r, t);
                // Nobody lands on the roof: a player-only block over each house from the top of the walls up (a
                // trampoline bounce reached it; pb_lab.gd paintball_tramp_culdesac)
                double top = UP + WALL_H;
                B.Barrier(r, V(HX1 - HX0 + 0.9, CageH - top, HZ * 2 + 0.9), V((t == 0 ? -1.0 : 1.0) * (HX0 + HX1) * 0.5, top + (CageH - top) * 0.5, 0));
                K.Base(r, Data, t, new Vec2(3.6f, 7.0f));
            }
            // Moving van in the turning circle (big middle cover). Godot's colliders follow the model; without it, the
            // fallback 2.6 x 3 x 7.2 m box.
            K.Solid(r, "car/delivery", VAN_POS, V(VAN_SIZE.X, 0, VAN_SIZE.Z), 0.0, true, null, (VAN_SIZE, VAN_POS + V(0, VAN_SIZE.Y * 0.5, 0)));
            foreach (double k in new[] { -1.0, 1.0 })
                B.LabelText(r, "SMUCKO MOVERS", VAN_POS + V(k * 1.33, 2.0, 1.2), 44, K.Col(1, 0.95, 0.6), false, outline: 10, yawDeg: 90.0 * k, doubleSided: false);
            foreach (double s in new[] { -1.0, 1.0 })
            {
                K.Car(r, V(s * 3.3, 0, 8.0), 0.0, s < 0 ? "car/sedan" : "car/suv", mm);
                K.Car(r, V(s * 11.5, 0, -10.0), 90.0, "car/hatchback-sports", mm);
                K.Skin(B.Box(r, V(5.2, 0.03, 3.0), V(s * 11.5, 0.015, -10.0), CONCRETE, default, false), "concrete", 2f);   // driveway
                foreach (double z in new[] { -8.2, -7.1 })
                    K.Solid(r, "furniture/trashcan", V(s * 5.2, 0, z), V(0, 1.05, 0), 0.0, false, null, (V(0.7, 1.05, 0.7), V(s * 5.2, 0.52, z)));
                // Treehouse in the +z side yard: a tree through a platform, a ramp up from the gate side
                Treehouse(r, s, mm);
                // Trampoline in the backyard
                var tp = Data.Tramps[s < 0 ? 0 : 1];
                double trampR = Data.TrampR, trampTop = Data.TrampTop;
                B.Cyl(r, trampR, trampTop, tp + V(0, trampTop * 0.5, 0), K.Col(0.15, 0.15, 0.18));
                B.Cyl(r, trampR + 0.12, 0.06, tp + V(0, trampTop + 0.02, 0), TRIM[s < 0 ? 0 : 1], default, false);
                B.Paint(r, "BOING", tp + V(0, trampTop + 0.06, 0), 46, K.Col(1, 1, 1, 0.8));
                // Backyard and front yard trees, bushes along the front
                K.Tree(r, V(s * 21.0, 0, 11.6), "nature/tree_oak", 6.5, 0.7, mm);
                K.Tree(r, V(s * 21.0, 0, -11.8), "nature/tree_default", 6.0, 0.7, mm);
                foreach (double z in new[] { -11.5, 11.0 })
                    mm.Add("nature/plant_bushLarge", V(s * 6.6, 0, z), V(0, 1.0, 0), 30.0 * z);
                foreach (var sp in Data.Sprinklers)
                    B.Cyl(r, 0.12, 0.1, sp + V(0, 0.05, 0), K.Col(0.3, 0.3, 0.3), default, false);
            }
            mm.Flush(r);
            B.Surround(r, Vec3.Zero, new Vec2(26, 19), 41, "nswe");
        }

        /// <summary>No loose props on this map (pb_map.gd props: pass).</summary>
        public override void Props(IPbMapHost m) { }

        /// <summary>One family's house (team t: RED at -x, BLUE at +x). Front door to the street, back door to the
        /// backyard, a side door to the treehouse yard, stairs inside the -z wall, an upstairs with big front windows and a
        /// balcony over the front door, a gable roof.</summary>
        static void House(Transform r, int t)
        {
            double s = t == 0 ? -1.0 : 1.0;
            var c = SIDING[t];
            double x0 = s * HX0;
            double x1 = s * HX1;
            double xm = s * (HX0 + HX1) * 0.5;
            double dep = HX1 - HX0;
            const double W = K.SILL, Hd = K.HEAD, D = K.DOOR;
            // Floors
            K.Skin(B.Box(r, V(dep, 0.1, HZ * 2), V(xm, 0.05, 0), FLOOR), "concrete_c", 2.5f);
            // upstairs: everything but the stairwell (|x| ST_X0 .. ST_X1 along the -z wall)
            K.Skin(B.Box(r, V(dep, 0.2, HZ * 2 - 1.6), V(xm, UP - 0.1, 0.8), FLOOR), "concrete_c", 2.5f);
            K.Skin(B.Box(r, V(ST_X0 - HX0, 0.2, 1.6), V(s * (HX0 + ST_X0) * 0.5, UP - 0.1, -HZ + 0.8), FLOOR), "concrete_c", 2.5f);
            K.Skin(B.Box(r, V(HX1 - ST_X1, 0.2, 1.6), V(s * (ST_X1 + HX1) * 0.5, UP - 0.1, -HZ + 0.8), FLOOR), "concrete_c", 2.5f);
            // Ground floor walls: front (door + 2 windows), back (door + window), sides (+z: side door + window)
            K.WallZ(r, x0, -HZ, HZ, 0.1, WALL_H, c, new[] { H(-0.7, 0.7, 0, D), H(-4.6, -2.4, W, Hd), H(2.4, 4.6, W, Hd) }, 0.25, "concrete_b");
            K.WallZ(r, x1, -HZ, HZ, 0.1, WALL_H, c, new[] { H(1.5, 3.0, 0, D), H(-4.0, -2.0, W, Hd) }, 0.25, "concrete_b");
            K.WallX(r, HZ, x0, x1, 0.1, WALL_H, c, new[] { H(s * 12.8, s * 14.2, 0, D), H(s * 9.6, s * 11.6, W, Hd) }, 0.25, "concrete_b");
            K.WallX(r, -HZ, x0, x1, 0.1, WALL_H, c, null, 0.25, "concrete_b");
            // Upstairs walls (a balcony door at the front)
            K.WallZ(r, x0, -HZ, HZ, UP, WALL_H, c, new[] { H(-0.8, 0.8, 0, D), H(-4.4, -1.8, 0.9, Hd), H(1.8, 4.4, 0.9, Hd) }, 0.25, "concrete_b");
            K.WallZ(r, x1, -HZ, HZ, UP, WALL_H, c, new[] { H(-1.2, 1.2, W, Hd) }, 0.25, "concrete_b");
            K.WallX(r, HZ, x0, x1, UP, WALL_H, c, new[] { H(s * 10.0, s * 12.5, W, Hd) }, 0.25, "concrete_b");
            K.WallX(r, -HZ, x0, x1, UP, WALL_H, c, new[] { H(s * 11.0, s * 13.0, W, Hd) }, 0.25, "concrete_b");
            // Team trim: a stripe between the floors, door frames
            B.Box(r, V(0.3, 0.25, HZ * 2 + 0.3), V(x0 - s * 0.05, UP - 0.1, 0), TRIM[t]);
            B.Box(r, V(0.3, 0.25, HZ * 2 + 0.3), V(x1 + s * 0.05, UP - 0.1, 0), TRIM[t]);
            B.Box(r, V(0.32, 0.18, 1.8), V(x0, D + 0.15, 0), WHITE);
            // Stairs and the rail along the stairwell
            K.Stairs(r, V(s * ST_X0, 0.1, ST_Z), V(s * ST_X1, UP, ST_Z), 1.3, WOOD);
            B.Box(r, V(ST_X1 - 1.0 - ST_X0, 1.0, 0.12), V(s * (ST_X0 + ST_X1 - 1.0) * 0.5, UP + 0.5, -HZ + 1.6), DARK_WOOD);
            // Balcony over the front door
            B.Box(r, V(1.4, 0.2, 4.0), V(s * (HX0 - 0.7), UP - 0.1, 0), WOOD);
            B.Box(r, V(0.1, 1.0, 4.0), V(s * (HX0 - 1.35), UP + 0.5, 0), WHITE);
            foreach (double zz in new[] { -1.95, 1.95 })
                B.Box(r, V(1.4, 1.0, 0.1), V(s * (HX0 - 0.7), UP + 0.5, zz), WHITE);
            foreach (double zz in new[] { -1.8, 1.8 })
                B.Box(r, V(0.18, UP, 0.18), V(s * (HX0 - 1.3), UP * 0.5, zz), WHITE);
            // Gable roof (ridge along z)
            double top = UP + WALL_H;
            double run = dep * 0.5 + 0.5;
            double rise = 1.9;
            double ang = Math.Atan2(rise, run) * 180.0 / Math.PI;
            double slab = Math.Sqrt(run * run + rise * rise);
            foreach (double k in new[] { -1.0, 1.0 })
                B.Box(r, V(slab, 0.25, HZ * 2 + 0.8), V(xm + k * run * 0.5, top + rise * 0.5, 0), ROOF[t], V(0, 0, -k * ang));
            foreach (double zz in new[] { -HZ, HZ })   // gable ends
                for (int i = 0; i < 4; i++)
                {
                    double f = (i + 0.5) / 4.0;
                    K.Skin(B.Box(r, V(dep * (1.0 - f) + 0.1, rise / 4.0, 0.2), V(xm, top + rise * f - rise / 8.0, zz), c), "concrete_b", 2.5f, c.Lightened(0.35));
                }
            B.Box(r, V(0.6, 1.4, 0.6), V(xm + s * 1.5, top + 1.8, 2.5), K.Col(0.55, 0.3, 0.25));   // chimney
            // Inside: a kitchen island, a sofa, a bed and a bookcase upstairs (static: cover you can count on)
            K.Skin(B.Box(r, V(0.9, 0.95, 2.4), V(s * 11.5, 0.575, 2.6), K.Col(0.85, 0.82, 0.75)), "concrete", 1.5f);
            B.Box(r, V(1.0, 0.06, 2.5), V(s * 11.5, 1.07, 2.6), K.Col(0.3, 0.3, 0.32), default, false);
            // (Godot: colliders from the models; here the fallback boxes)
            K.Solid(r, "furniture/loungeSofa", V(s * 14.6, 0.1, -1.5), V(2.1, 0, 0.95), -90.0 * s, true, null, (V(0.95, 0.8, 2.1), V(s * 14.6, 0.5, -1.5)));
            K.Solid(r, "furniture/televisionModern", V(s * 12.4, 0.1, -1.5), V(0, 1.0, 0), 90.0 * s);
            K.Solid(r, "furniture/kitchenFridge", V(s * 15.4, 0.1, 5.2), V(0, 1.9, 0), -90.0 * s, false, null, (V(0.8, 1.9, 0.8), V(s * 15.4, 1.05, 5.2)));
            K.Solid(r, "furniture/bedDouble", V(s * 14.6, UP, 3.8), V(1.7, 0, 2.0), 90.0 * s, true, null, (V(2.0, 0.6, 1.7), V(s * 14.6, UP + 0.3, 3.8)));
            K.Solid(r, "furniture/bookcaseOpen", V(s * 11.0, UP, 2.0), V(1.6, 1.8, 0.5), 90.0 * s, true, null, (V(0.5, 1.8, 1.6), V(s * 11.0, UP + 0.9, 2.0)));
            B.Model(r, "furniture/rugRectangle", V(s * 12.0, 0.11, -1.5), V(2.6, 0, 2.0), 0.0, true);
            B.Paint(r, t == 0 ? "THE REDS" : "THE BLUES", V(s * (HX0 - 0.15), 2.55, 0), 40, TRIM[t].Lightened(0.3), -90.0 * s);
            B.Box(r, V(0.05, 0.4, 1.8), V(s * (HX0 - 0.14), 2.55, 0), WHITE, default, false);
            // A path from the front door to the sidewalk
            B.Box(r, V(3.0, 0.03, 1.4), V(s * 6.5, 0.016, 0), CONCRETE, default, false);
        }

        static void Treehouse(Transform r, double s, K.Batch mm)
        {
            var c = V(s * TH.X, 0, TH.Z);
            double y = TH.Y;
            B.Box(r, V(3.2, 0.2, 3.2), c + V(0, y - 0.1, 0), WOOD);
            foreach (double dx in new[] { -1.4, 1.4 })
                foreach (double dz in new[] { -1.4, 1.4 })
                    B.Box(r, V(0.2, y, 0.2), c + V(dx, y * 0.5, dz), DARK_WOOD);
            // walls: low (1.1 m) on the street side and the far side, open at the ramp (the +z / gate side)
            B.Box(r, V(0.15, 1.1, 3.2), c + V(-s * 1.55, y + 0.55, 0), WOOD);    // street side
            B.Box(r, V(3.2, 1.1, 0.15), c + V(0, y + 0.55, -1.55), WOOD);         // -z side
            B.Box(r, V(1.6, 1.1, 0.15), c + V(-s * 0.8, y + 0.55, 1.55), WOOD);   // +z, half (ramp at the other half)
            B.Box(r, V(0.15, 1.1, 1.4), c + V(s * 1.55, y + 0.55, -0.85), WOOD);
            // a little roof on posts
            foreach (double dx in new[] { -1.5, 1.5 })
                B.Box(r, V(0.12, 1.9, 0.12), c + V(dx, y + 0.95, -1.5), DARK_WOOD);
            B.Box(r, V(3.6, 0.15, 2.2), c + V(0, y + 2.0, -0.6), K.Col(0.75, 0.3, 0.25), V(-12, 0, 0));
            B.LabelText(r, "NO GROWNUPS", c + V(-s * 1.64, y + 0.6, 0), 30, K.Col(1, 0.95, 0.85), false, outline: 8, yawDeg: -90.0 * s, doubleSided: false);
            // ramp from the side yard up to the open side
            K.Stairs(r, V(s * 15.0, 0, 11.6), V(s * (TH.X + 1.6), y, 11.6), 1.2, WOOD);
            // the tree (trunk next to the platform, canopy over it)
            K.Tree(r, c + V(-s * 2.3, 0, -1.6), "nature/tree_fat", 7.5, 0.6, mm);
        }
    }
}
