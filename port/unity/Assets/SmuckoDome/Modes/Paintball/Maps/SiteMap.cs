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
    /// scripts/modes/paintball/maps/site.gd build (95-162), _house (166-197), _scaffold (201-224), _mixer (227-238),
    /// _chain (242-250): HALF-BUILT HOUSE, a building site. A framed house in the middle (shoot through the studs, not
    /// walk through), scaffolding on each end, lumber, pipes, a cement mixer, a dirt pile, port-a-potties. Mirrored on
    /// x = 0. Models are missing in the port (their fallbacks are built).
    /// </summary>
    public sealed class SiteMap : PbMapBuild
    {
        static readonly Rgba DIRT = K.Col(0.6, 0.48, 0.34);
        static readonly Rgba SLAB = K.Col(0.72, 0.71, 0.68);
        static readonly Rgba STUD = K.Col(0.86, 0.7, 0.48);
        static readonly Rgba PLY = K.Col(0.78, 0.62, 0.4);
        static readonly Rgba DARK_WOOD = K.Col(0.32, 0.2, 0.12);
        static readonly Rgba STEEL = K.Col(0.55, 0.58, 0.62);
        static readonly Rgba ORANGE = K.Col(1.0, 0.55, 0.12);
        static readonly Rgba YELLOW = K.Col(0.98, 0.8, 0.15);

        const double HX = 7.0;      // house half length (x)
        const double HZ = 6.0;      // house half depth (z)
        const double UP = 3.0;      // second floor (z < -0.5 only)
        const double DECK_Z = -0.5;
        const double SC_X0 = 7.1, SC_X1 = 9.0;   // scaffold |x| range
        static readonly Vec3 PILE = V(0, 0, -12.6);
        static readonly Vec3 MIXER = V(0, 0, 12.5);
        static readonly (Vec3 Pos, Vec3 Size)[] LUMBER =
        {
            (V(13.0, 0, -8.0), V(4.2, 1.1, 1.3)), (V(4.6, 0, 10.0), V(1.3, 1.1, 3.6)), (V(14.5, 0, 4.5), V(1.3, 1.5, 3.4)),
        };
        static readonly Vec3[] PIPES = { V(11.5, 0, -12.5), V(15.0, 0, -1.5) };

        static Vec3 V(double x, double y, double z) => K.V(x, y, z);

        public override void Build(IPbMapHost m)
        {
            var r = m.Root;
            m.WallIn(V(-25, -3, -24), V(25, 0, 24));
            Ground = B.Box(r, V(52, 1, 50), V(0, -0.5, 0), DIRT);
            K.FreshFriction(Ground);
            K.Skin(Ground, "asphalt", 5f, K.Col(0.9, 0.72, 0.5));   // (map pass 1: packed dirt; kit pieces over the colliders)
            var mm = new K.Batch();
            // tyre tracks and gravel patches (visual)
            foreach (double z in new[] { -3.0, 3.0 })
                B.Box(r, V(44, 0.01, 0.5), V(0, 0.006, z + 10.5 * Math.Sign(z)), DIRT.Darkened(0.15), default, false);
            House(r);
            foreach (double s in new[] { -1.0, 1.0 })
            {
                Scaffold(r, s);
                // chain-link site fence behind the bases and along the sides
                Chain(r, true, s * 18.2, -22.5, 22.5);
                Chain(r, false, s * 22.4, -18.2, 18.2);
                K.Deck(r, s, Data.DeckZ, 16.0, 2.2, STEEL.Darkened(0.2), STEEL, "");
                // lumber stacks: a box collider, planks drawn on top of each other
                foreach (var l in LUMBER)
                {
                    var c = V(s * l.Pos.X, 0, l.Pos.Z);
                    var sz = l.Size;
                    var stack = B.Collider(r, sz, c + V(0, sz.Y * 0.5, 0));
                    if (Dress.Tile(stack, "kit/pallets", 2.1f) != null)   // (map pass 1: stacked pallets in the lumber's box)
                        continue;
                    bool alongX = sz.X > sz.Z;
                    int rows = (int)(sz.Y / 0.18);
                    double across = alongX ? sz.Z : sz.X;
                    for (int ri = 0; ri < rows; ri++)
                        for (int k = 0; k < (int)(across / 0.32); k++)
                        {
                            double off = -(across * 0.5) + 0.16 + k * 0.32;
                            var pp = c + V(alongX ? 0 : off, 0.09 + ri * 0.18, alongX ? off : 0);
                            B.Box(r, alongX ? V(sz.X, 0.16, 0.3) : V(0.3, 0.16, sz.Z), pp, PLY.Lightened(0.05 * (ri % 2)), default, false);
                        }
                    B.Box(r, alongX ? V(sz.X + 0.05, 0.08, 0.08) : V(0.08, 0.08, sz.Z + 0.05), c + V(0, sz.Y * 0.55, 0), ORANGE, default, false);
                }
                // concrete pipes: two on the ground, one on top
                foreach (var pp in PIPES)
                {
                    var c = V(s * pp.X, 0, pp.Z);
                    foreach (var k in new[] { (-0.6, 0.6), (0.6, 0.6), (0.0, 1.6) })
                    {
                        K.Skin(B.Cyl(r, 0.62, 3.0, c + V(0, k.Item2, k.Item1), SLAB, V(0, 0, 90)), "concrete", 1.5f);
                        B.Cyl(r, 0.45, 3.05, c + V(0, k.Item2, k.Item1), K.Col(0.3, 0.3, 0.3), V(0, 0, 90), false);
                    }
                }
                // port-a-potties (2 a side, doors toward the middle)
                foreach (double k in new[] { -0.65, 0.65 })
                {
                    var pc = V(s * (12.5 + k * 2.0), 0, 12.8);
                    B.Box(r, V(1.25, 2.3, 1.25), pc + V(0, 1.15, 0), k < 0 ? K.Col(0.25, 0.55, 0.85) : K.Col(0.3, 0.7, 0.35));
                    B.Box(r, V(1.35, 0.12, 1.35), pc + V(0, 2.36, 0), K.Col(0.9, 0.9, 0.9));
                    B.Box(r, V(0.8, 1.9, 0.04), pc + V(0, 1.05, -0.64), K.Col(0.9, 0.9, 0.9), default, false);
                    B.Box(r, V(0.3, 0.12, 0.05), pc + V(0.2, 1.4, -0.67), K.Col(0.2, 0.75, 0.3), default, false);
                }
                // pallets, cones, barrels, a wheelbarrow-ish cart, tyres
                var pal = V(s * 3.5, 0, -8.2);
                Dress.Fit(B.Box(r, V(1.2, 1.0, 1.2), pal + V(0, 0.5, 0), K.Col(0.75, 0.62, 0.42)), "kit/pallets");
                Dress.FitAligned(B.Box(r, V(1.0, 0.5, 1.0), pal + V(0, 1.25, 0), K.Col(0.85, 0.85, 0.8)), "kit/bags_pallet");   // cement bags
                foreach (var cp in new[] { V(9.5, 0, 6.5), V(10.2, 0, 7.4), V(18.0, 0, -9.0), V(6.5, 0, -14.5) })
                    K.Solid(r, "car/cone", V(s * cp.X, 0, cp.Z), V(0, 0.7, 0), 0.0, false, mm);
                foreach (var bp in new[] { V(17.5, 0, 6.5), V(18.3, 0, 7.2) })
                    K.Solid(r, "survival/barrel", V(s * bp.X, 0, bp.Z), V(0, 1.0, 0), 0.0, false, mm, (V(0.7, 1.0, 0.7), V(s * bp.X, 0.5, bp.Z)));
                foreach (var tp in new[] { V(20.5, 0, 10.5), V(20.5, 0.55, 10.5) })
                    K.Solid(r, "car/debris-tire", V(s * tp.X, tp.Y, tp.Z), V(0, 0, 1.0), 0.0, false, mm, (V(1.0, 0.55, 1.0), V(s * tp.X, tp.Y + 0.275, tp.Z)));
                // a dumpster behind each base corner
                var dp = V(s * 19.5, 0, -12.5);
                var bin = B.Box(r, V(3.2, 1.6, 1.8), dp + V(0, 0.8, 0), K.Col(0.25, 0.45, 0.3));
                var binLid = B.Box(r, V(3.3, 0.1, 1.9), dp + V(0, 1.65, 0), K.Col(0.15, 0.3, 0.2), V(-6, 0, 0));
                if (Dress.Fit(bin, "kit/dumpster", 0f, true, new Vector3(0, -0.1f, 0)) != null)   // (its own rim: the lid's 0.1 m too)
                    binLid.GetComponent<Renderer>().forceRenderingOff = true;
            }
            for (int t = 0; t < 2; t++)
                K.Base(r, Data, t, new Vec2(3.6f, 7.0f));
            // Dirt pile (south): run up it for a look over the site
            K.Mound(r, PILE, new[] { new[] { 5.2, 0.0 }, new[] { 3.6, 0.75 }, new[] { 2.2, 1.4 }, new[] { 1.0, 1.85 }, new[] { 0.0, 1.95 } }, DIRT.Darkened(0.08));
            K.Solid(r, "nature/rock_largeA", PILE + V(3.6, 0.4, 1.5), V(0.9, 0, 0), 30.0, false, mm);
            K.Solid(r, "nature/rock_largeA", PILE + V(-3.6, 0.4, 1.5), V(0.9, 0, 0), -30.0, false, mm);
            // Cement mixer (north)
            Mixer(r);
            // The site sign over the street side
            B.Board(r, "COMING SOON:\nA HOUSE", V(0, 0, 18.0), 180.0, 34);
            mm.Flush(r);
            B.Surround(r, Vec3.Zero, new Vec2(26, 24), 53, "nswe");
        }

        /// <summary>No loose props on this map (pb_map.gd props: pass).</summary>
        public override void Props(IPbMapHost m) { }

        /// <summary>The house: a slab, framed walls (door gaps front, back and at both ends), a plywood deck over the back
        /// half at y = 3 with stairs up from inside, joists over the front half, a few roof trusses.</summary>
        static void House(Transform r)
        {
            K.Skin(B.Box(r, V(HX * 2 + 0.6, 0.06, HZ * 2 + 0.6), V(0, 0.03, 0), SLAB), "concrete", 3f);
            double h = UP - 0.12;
            // ground floor walls
            K.FrameWall(r, true, HZ, -HX, HX, 0.06, h, STUD, new[] { new[] { 1.0, 2.6 }, new[] { -2.6, -1.0 }, new[] { 4.3, 5.7 }, new[] { -5.7, -4.3 } });
            K.FrameWall(r, true, -HZ, -HX, HX, 0.06, h, STUD, new[] { new[] { 1.2, 2.8 }, new[] { -2.8, -1.2 } });
            foreach (double s in new[] { -1.0, 1.0 })
                K.FrameWall(r, false, s * HX, -HZ, HZ, 0.06, h, STUD, new[] { new[] { 1.0, 2.6 } });
            K.FrameWall(r, false, 0.0, -HZ, -1.6, 0.06, h, STUD, new[] { new[] { -3.6, -2.4 } });   // an inner wall, back half
            // second floor: plywood deck over the back half, joists over the front half
            B.Box(r, V(HX * 2 + 0.3, 0.16, HZ + DECK_Z + 0.15), V(0, UP - 0.08, (-HZ + DECK_Z) * 0.5), PLY);
            for (int i = 0; i < 12; i++)
            {
                double x = -HX + 0.6 + i * (HX * 2 - 1.2) / 11.0;
                B.Box(r, V(0.1, 0.22, HZ - DECK_Z), V(x, UP - 0.11, (HZ + DECK_Z) * 0.5), STUD.Darkened(0.08));
            }
            B.Box(r, V(HX * 2, 0.22, 0.2), V(0, UP - 0.11, HZ), STUD.Darkened(0.08));   // rim joist (a ledge, nothing to stand on; it was invisible)
            // second floor walls: the back and the ends (with a gap to the scaffold), a low rail along the deck edge
            K.FrameWall(r, true, -HZ, -HX, HX, UP, 2.4, STUD, new[] { new[] { -1.0, 1.0 } });
            foreach (double s in new[] { -1.0, 1.0 })
            {
                K.FrameWall(r, false, s * HX, -HZ, DECK_Z, UP, 2.4, STUD, new[] { new[] { -4.2, -2.2 } });
                B.Box(r, V(HX - 3.8, 0.1, 0.1), V(s * (HX + 3.8) * 0.5 + s * 0.0, UP + 1.0, DECK_Z), YELLOW);
                B.Box(r, V(0.1, 1.0, 0.1), V(s * 3.8, UP + 0.5, DECK_Z), YELLOW, default, false);
                B.Box(r, V(0.1, 1.0, 0.1), V(s * (HX - 0.1), UP + 0.5, DECK_Z), YELLOW, default, false);
                // stairs inside: up from the front half (+z) to the deck edge
                K.Stairs(r, V(s * 3.0, 0.06, 5.0), V(s * 3.0, UP, DECK_Z + 0.1), 1.3, PLY.Darkened(0.1));
            }
            // roof trusses (visual) and a little flag on the top
            for (int i = 0; i < 5; i++)
            {
                double x = -HX + 1.0 + i * (HX * 2 - 2.0) / 4.0;
                foreach (double k in new[] { -1.0, 1.0 })
                    B.Box(r, V(0.12, 0.16, HZ + 0.7), V(x, UP + 2.4 + 1.0, k * HZ * 0.5), STUD, V(k * -18.0, 0, 0), false);
            }
            B.Cyl(r, 0.05, 1.6, V(0, UP + 4.4, 0), DARK_WOOD, default, false);
            B.Box(r, V(0.7, 0.45, 0.04), V(0.38, UP + 4.95, 0), K.Col(0.2, 0.7, 0.3), default, false);
        }

        /// <summary>Scaffolding on each end of the house: a plank walkway at deck height along the end wall, a guard rail on
        /// the outside, a ramp up from the +z end, poles and cross braces (visual).</summary>
        static void Scaffold(Transform r, double s)
        {
            double xc = s * (SC_X0 + SC_X1) * 0.5;
            double w = SC_X1 - SC_X0;
            K.Skin(B.Box(r, V(w, 0.14, HZ * 2 + 0.6), V(xc, UP - 0.07, 0), PLY.Darkened(0.15)), "grating", 1.2f);
            // guard rails: the rails and poles stop paint, a players-only wall keeps people on the planks (it used to be a
            // solid invisible 1.1 m wall: paint stopped between the rails)
            B.Box(r, V(0.08, 0.08, HZ * 2 + 0.6), V(s * SC_X1, UP + 1.05, 0), YELLOW);
            B.Barrier(r, V(0.12, 1.1, HZ * 2 + 0.6), V(s * SC_X1, UP + 0.55, 0));
            B.Box(r, V(0.08, 0.08, HZ * 2 + 0.6), V(s * SC_X1, UP + 0.5, 0), YELLOW);
            B.Barrier(r, V(w, 1.1, 0.12), V(xc, UP + 0.55, -HZ - 0.3));
            B.Box(r, V(w, 0.08, 0.08), V(xc, UP + 1.05, -HZ - 0.3), YELLOW);
            B.Box(r, V(w, 0.08, 0.08), V(xc, UP + 0.5, -HZ - 0.3), YELLOW);
            foreach (double z in new[] { -HZ - 0.3, -2.0, 2.0, HZ + 0.3 })
                foreach (double x in new[] { SC_X0 + 0.05, SC_X1 })
                    B.Cyl(r, 0.05, UP + 1.1, V(s * x, (UP + 1.1) * 0.5, z), STEEL);
            for (int k = 0; k < 3; k++)
            {
                double z0 = -HZ - 0.3 + k * (HZ * 2 + 0.6) / 3.0;
                double ln = (HZ * 2 + 0.6) / 3.0;
                B.Box(r, V(0.05, 0.05, Math.Sqrt(ln * ln + UP * UP)), V(s * SC_X1, UP * 0.5, z0 + ln * 0.5), STEEL,
                    V(Math.Atan2(UP, ln) * 180.0 / Math.PI * (k % 2 == 0 ? 1 : -1), 0, 0), false);
            }
            // ramp up from the +z end (rises toward -z)
            K.Stairs(r, V(xc, 0, 12.6), V(xc, UP, HZ + 0.3), w - 0.1, PLY.Darkened(0.15));
            double run = 12.6 - HZ - 0.3;
            double ang = Math.Atan2(UP, run) * 180.0 / Math.PI;
            double ln2 = Math.Sqrt(run * run + UP * UP);
            B.Box(r, V(0.06, 0.06, ln2), V(s * SC_X1, UP * 0.5 + 0.9, (12.6 + HZ + 0.3) * 0.5), YELLOW, V(-ang, 0, 0), false);
        }

        static void Mixer(Transform r)
        {
            var c = MIXER;
            // (its parts are what stops paint: it used to be one invisible 2.2 x 1.8 x 1.6 box)
            B.Box(r, V(2.2, 0.25, 1.2), c + V(0, 0.55, 0), K.Col(0.3, 0.3, 0.32));
            foreach (double x in new[] { -0.8, 0.8 })
            {
                B.Cyl(r, 0.35, 0.2, c + V(x, 0.35, 0.7), K.Col(0.12, 0.12, 0.12), V(90, 0, 0));
                B.Cyl(r, 0.35, 0.2, c + V(x, 0.35, -0.7), K.Col(0.12, 0.12, 0.12), V(90, 0, 0));
            }
            B.Cyl(r, 0.7, 1.4, c + V(0.2, 1.3, 0), ORANGE, V(0, 0, 60));
            B.Cyl(r, 0.45, 0.4, c + V(-0.55, 1.75, 0), ORANGE.Darkened(0.2), V(0, 0, 60));
            B.Box(r, V(1.4, 0.08, 0.08), c + V(1.6, 0.6, 0), K.Col(0.3, 0.3, 0.32));
            // a splash of wet cement
            B.Cyl(r, 1.1, 0.02, c + V(-1.4, 0.012, 1.0), K.Col(0.6, 0.6, 0.58), default, false);
        }

        /// <summary>A chain-link fence (visual posts + a see-through panel); the hard walls are wall_in.</summary>
        static void Chain(Transform r, bool alongX, double at, double lo, double hi)
        {
            double ln = hi - lo;
            double mid = (lo + hi) * 0.5;
            K.Skin(B.Box(r, alongX ? V(ln, 1.9, 0.04) : V(0.04, 1.9, ln), alongX ? V(mid, 1.0, at) : V(at, 1.0, mid), K.Col(0.7, 0.72, 0.75, 0.35)), "chainlink", 1.9f);
            int n = (int)(ln / 3.0);
            for (int i = 0; i < n + 1; i++)
            {
                double t = lo + ln * i / n;
                B.Cyl(r, 0.05, 2.0, alongX ? V(t, 1.0, at) : V(at, 1.0, t), STEEL, default, false);
            }
            B.Cyl(r, 0.03, ln, alongX ? V(mid, 1.95, at) : V(at, 1.95, mid), STEEL, alongX ? V(0, 0, 90) : V(90, 0, 0), false);
        }
    }
}
