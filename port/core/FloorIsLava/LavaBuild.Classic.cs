// games/floor_is_lava/game.gd 528-545, 1108-1365: the classic hand-built rooms (card P4-FIL-05). See LavaBuild.cs.
// Pure transcription: one primitive call per GDScript line, in the same order. Doubles are computed first and cast
// to float once (V3), as Godot does when it builds a Vector3 from floats.
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.FloorIsLava
{
    public sealed partial class LavaBuild
    {
        private static Vector3 V3(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);
        private static Rgba C3(double r, double g, double b) => new Rgba((float)r, (float)g, (float)b);
        private static List<Waypoint> Wps(params Waypoint[] w) => new List<Waypoint>(w);

        /// <summary>game.gd:528-544 _classic: the classic room for theme th on floor k (the classic tower, or a floor
        /// that never validated).</summary>
        public void Classic(int th, int k)
        {
            switch (th)
            {
                case 0: FGarage(k); break;
                case 1: FKitchen(k); break;
                case 2: FKids(k); break;
                case 3: FLaundry(k); break;
                case 4: FLiving(k); break;
                case 5: FLibrary(k); break;
                case 6: FAttic(k); break;
            }
        }

        /// <summary>game.gd:1108-1151 _f_garage</summary>
        public void FGarage(int k)
        {
            var metal = C3(0.45, 0.48, 0.52);
            var red = C3(0.78, 0.16, 0.14);
            Blk(k, -6.0, -6.9, 3.0, 1.2, 1.0, Wood);
            Deco(k, V3(3.0, 1.6, 0.05), V3(-6.0, 2.2, -HZ + 0.06), C3(0.75, 0.62, 0.42));
            Blk(k, -8.2, -6.95, 1.2, 1.1, 2.6, red);
            Plat(k, -10.8, -6.0, 3.0, 3.0, 4.4, metal);
            Solid(k, V3(1.0, 0.9, 1.0), V3(-11.4, 4.85, -5.2), C3(0.75, 0.6, 0.4));
            var xa = XLadder(k, 0, "n", 4.4, 4.4, metal);
            Route(k, Wps(Go(k, -6.0, 1.0, -6.6), Go(k, -8.2, 2.6, -6.8), Go(k, -10.0, 4.4, -6.3), xa));
            Blk(k, -5.8, -2.0, 4.4, 2.0, 1.1, red, 0.3);
            Blk(k, -5.8, -2.0, 2.2, 1.8, 1.7, C3(0.7, 0.82, 0.92), 1.1);
            foreach (double wx in new[] { -7.2, -4.4 })
                foreach (double wz in new[] { -2.9, -1.1 })
                    BuildCyl(Par, 0.34, 0.26, V3(wx, B(k) + 0.34, wz), C3(0.1, 0.1, 0.1), new Vector3(90, 0, 0), false);
            Hang(k, -2.6, -2.0, 3.0, 2.0, 3.4, Wood);
            Hang(k, 0.95, -2.0, 2.9, 2.0, 5.0, Wood);
            var xb = XRope(k, 1, 5.4, 5.0);
            Route(k, Wps(Go(k, -4.4, 1.1, -2.0), Go(k, -5.6, 1.7, -2.0), Go(k, -3.3, 3.4, -2.0), Jp(k, 1.2, 5.0, -2.0), xb));
            Blk(k, 6.0, 6.2, 1.0, 1.0, 1.0, C3(0.12, 0.12, 0.13));
            Blk(k, 7.8, 6.6, 1.6, 1.0, 2.6, metal);
            Blk(k, 9.9, 6.6, 1.6, 1.0, 4.4, metal);
            Rope(k, 11.3, 5.5, 4.2, Topp + 0.3, true);
            Blk(k, 11.3, 4.1, 2.4, 1.8, Topp, metal, Topp - 0.25);
            Route(k, Wps(Go(k, 6.0, 1.0, 6.2), Go(k, 7.8, 2.6, 6.6), Go(k, 9.9, 4.4, 6.6),
                Clmb(k, 11.3, 4.4, 5.5, Vector3.Zero, 4.2, Topp + 0.3), Go(k, 10.9, Topp, 4.0), Up(k, 10.9, 2.4)));
            Ladder(k, V3(-HX + 0.05, 0, 1.6), new Vector3(1, 0, 0), 0.0, C3(0.7, 0.7, 0.72), 4.3);
            Wshelf(k, "w", 3.0, 1.6, 0.9, 4.0, Wood);
            Deco(k, V3(0.5, 0.4, 1.0), V3(-12.1, 4.2, 3.0), C3(0.3, 0.5, 0.8));
            Decoy(k, "paint shelf", V3(-12.0, 4.0, 3.0));
            Rope(k, -1.0, 5.0, 1.6, 5.0);
            Decoy(k, "hook rope", V3(-1.0, 5.0, 5.0));
            Holds(k, V3(8.0, 0, -HZ + 0.05), new Vector3(0, 0, 1), 3.0, 0.4, C3(0.7, 0.58, 0.4), 4.3);
            Wshelf(k, "n", 8.0, 3.0, 0.8, 4.0, Wood);
            Decoy(k, "pegboard ledge", V3(8.0, 4.0, -7.1));
            Blk(k, -11.6, 6.6, 1.1, 1.1, 2.2, White);
            Rope(k, -11.6, 6.6, 2.2, 6.4, true);
            Decoy(k, "flue pipe", V3(-11.6, 6.4, 6.6));
        }

        /// <summary>game.gd:1154-1192 _f_kitchen</summary>
        public void FKitchen(int k)
        {
            var cab = C3(0.95, 0.95, 0.92);
            var tile = C3(0.5, 0.75, 0.92);
            var top = C3(0.35, 0.35, 0.38);
            Blk(k, -7.9, -7.0, 1.8, 1.0, 1.0, cab);
            Deco(k, V3(1.8, 0.05, 1.0), V3(-7.9, 1.02, -7.0), top);
            Blk(k, -6.4, -7.0, 1.2, 1.0, 2.6, cab);
            Blk(k, -5.1, -7.15, 1.4, 0.7, 4.2, cab, 3.6);
            Blk(k, -2.6, -7.15, 1.6, 0.7, 5.6, cab, 5.0);
            Blk(k, -0.2, -6.9, 2.0, 1.2, Topp, cab, Topp - 0.3);
            Route(k, Wps(Go(k, -7.9, 1.0, -7.0), Go(k, -6.4, 2.6, -7.0), Go(k, -5.1, 4.2, -7.15), Jp(k, -2.6, 5.6, -7.15),
                Go(k, -0.2, Topp, -6.9), Up(k, -0.2, -5.2)));
            Blk(k, -10.2, 4.4, 1.4, 0.8, 1.0, Wood);
            Blk(k, -11.8, 4.4, 1.4, 1.6, 2.4, DarkWood);
            var xb = XHolds(k, 1, "w", 4.0, 1.2, 3.4, 2.4, new Vector2(-11.8f, 4.4f), tile);
            Route(k, Wps(Go(k, -10.2, 1.0, 4.4), Go(k, -11.6, 2.4, 4.4), xb));
            Blk(k, 2.5, 5.0, 4.0, 2.0, 1.0, cab);
            Deco(k, V3(4.1, 0.06, 2.1), V3(2.5, 1.03, 5.0), top);
            Blk(k, 5.4, 6.2, 1.2, 1.2, 2.6, C3(0.2, 0.2, 0.22));
            Hang(k, 7.4, 5.8, 2.0, 1.6, 4.2, C3(0.55, 0.35, 0.2));
            for (int i = 0; i < 3; i++)
                BuildCyl(Par, 0.18, 0.2, V3(6.8 + i * 0.6, B(k) + 3.8, 5.8), C3(0.75, 0.45, 0.25), Vector3.Zero, false);
            var xc = XRope(k, 2, 5.0, 4.2);
            Route(k, Wps(Go(k, 3.8, 1.0, 5.0), Go(k, 5.4, 2.6, 6.2), Go(k, 7.2, 4.2, 5.8), xc));
            Blk(k, 12.0, -3.5, 1.0, 3.0, 3.5, cab);
            Ladder(k, V3(11.5, 0, -3.5), new Vector3(-1, 0, 0), 0.0, C3(0.8, 0.8, 0.82), 3.8);
            Decoy(k, "cabinet top", V3(12.0, 3.5, -3.5));
            Blk(k, 9.0, -6.9, 1.4, 1.2, 1.0, C3(0.2, 0.2, 0.22));
            Blk(k, 9.0, -7.1, 1.6, 0.8, 2.8, C3(0.75, 0.75, 0.78), 2.2);
            Rope(k, 9.0, -7.2, 2.8, 7.5, true);
            Decoy(k, "hood duct", V3(9.0, 7.5, -7.2));
            Hang(k, -1.2, 2.5, 0.9, 0.9, 2.9, C3(0.95, 0.85, 0.5));
            Hang(k, -3.5, 2.0, 0.9, 0.9, 4.4, C3(0.95, 0.85, 0.5));
            Decoy(k, "pendant lamp", V3(-3.5, 4.4, 2.0));
            Solid(k, V3(1.6, 3.4, 1.4), V3(-8.5, 1.7, -1.5), White);
        }

        /// <summary>game.gd:1195-1225 _f_kids</summary>
        public void FKids(int k)
        {
            var toy = Toy;
            Blk(k, 9.1, -0.3, 1.0, 1.0, 0.8, toy[1]);
            Plat(k, 11.15, -0.6, 2.7, 2.0, 2.2, C3(0.95, 0.6, 0.5));
            Plat(k, 11.4, -3.7, 2.2, 2.6, 4.0, C3(0.5, 0.75, 0.95));
            Deco(k, V3(2.0, 0.25, 2.4), V3(11.4, 4.12, -3.7), C3(0.95, 0.95, 0.85));
            var xa = XLadder(k, 0, "e", 4.0, 4.0, Wood);
            Route(k, Wps(Go(k, 9.1, 0.8, -0.3), Go(k, 11.0, 2.2, -0.6), Go(k, 11.2, 4.0, -2.8), xa));
            double[][] blocks = { new[] { -1.5, 5.8, 1.0 }, new[] { -3.0, 6.4, 2.4 }, new[] { -4.6, 6.6, 3.8 }, new[] { -6.6, 6.2, 5.2 }, new[] { -6.0, 4.0, Topp } };
            for (int i = 0; i < blocks.Length; i++)
                Tower(k, blocks[i][0], blocks[i][1], 1.2, blocks[i][2], i);
            Route(k, Wps(Go(k, -1.5, 1.0, 5.8), Go(k, -3.0, 2.4, 6.4), Go(k, -4.6, 3.8, 6.6), Jp(k, -6.6, 5.2, 6.4),
                Jp(k, -6.0, Topp, 4.2), Up(k, -6.0, 2.3)));
            Blk(k, 5.5, -7.1, 1.8, 0.8, 1.2, C3(0.95, 0.95, 0.9));
            Blk(k, 3.5, -7.0, 1.8, 1.0, 2.8, C3(0.6, 0.8, 0.6));
            Plat(k, 2.5, -5.6, 1.8, 1.2, 4.4, toy[0]);
            var xc = XRope(k, 2, 5.2, 4.4);
            Route(k, Wps(Go(k, 5.5, 1.2, -7.1), Go(k, 3.5, 2.8, -7.0), Go(k, 2.5, 4.4, -5.6), xc));
            Rope(k, -8.0, -2.0, 1.0, 6.0);
            Deco(k, V3(0.9, 0.08, 0.35), V3(-8.0, 1.0, -2.0), C3(0.95, 0.35, 0.3));
            Decoy(k, "swing rope", V3(-8.0, 6.0, -2.0));
            Blk(k, -12.0, -4.5, 1.0, 3.0, 4.6, C3(0.95, 0.85, 0.5));
            Ladder(k, V3(-11.5, 0, -4.5), new Vector3(1, 0, 0), 0.0, Wood, 4.9);
            Decoy(k, "bookshelf top", V3(-12.0, 4.6, -4.5));
            Holds(k, V3(7.5, 0, HZ - 0.05), new Vector3(0, 0, -1), 3.0, 0.4, C3(0.6, 0.85, 0.95), 4.8);
            Wshelf(k, "s", 7.5, 3.0, 0.8, 4.5, Wood);
            Decoy(k, "kite shelf", V3(7.5, 4.5, 7.1));
        }

        /// <summary>game.gd:1228-1261 _f_laundry</summary>
        public void FLaundry(int k)
        {
            var appl = C3(0.95, 0.96, 0.97);
            Blk(k, -2.3, -7.05, 1.0, 0.9, 1.0, appl);
            Blk(k, -3.5, -7.05, 1.0, 0.9, 2.6, appl);
            Deco(k, V3(0.6, 0.6, 0.05), V3(-3.5, 1.9, -6.58), C3(0.3, 0.35, 0.4));
            Wshelf(k, "n", -5.3, 1.8, 0.8, 4.2, Wood);
            Wshelf(k, "n", -7.3, 0.8, 0.8, 5.6, Wood);
            Blk(k, -9.0, -6.9, 1.8, 1.2, Topp, Wood, Topp - 0.25);
            Route(k, Wps(Go(k, -2.3, 1.0, -7.0), Go(k, -3.5, 2.6, -7.0), Go(k, -5.3, 4.2, -7.1), Jp(k, -7.3, 5.6, -7.1),
                Go(k, -9.0, Topp, -6.8), Up(k, -9.0, -5.2)));
            Blk(k, 8.2, 7.05, 1.6, 0.9, 1.0, appl);
            Blk(k, 6.6, 7.0, 1.2, 1.0, 2.6, C3(0.7, 0.85, 0.85));
            Plat(k, 4.0, 6.65, 2.4, 1.7, 4.2, Wood);
            for (int i = 0; i < 4; i++)
                Deco(k, V3(0.5, 0.7, 0.04), V3(3.0 + i * 0.6, 3.2, 5.9), new[] { C3(0.95, 0.5, 0.5), C3(0.5, 0.7, 0.95), White, C3(0.95, 0.85, 0.4) }[i]);
            var xb = XLadder(k, 1, "s", 4.2, 4.2, C3(0.7, 0.7, 0.72));
            Route(k, Wps(Go(k, 8.2, 1.0, 7.0), Go(k, 6.6, 2.6, 7.0), Go(k, 4.9, 4.2, 6.4), xb));
            Blk(k, 6.0, 4.4, 1.0, 1.0, 1.0, C3(0.85, 0.85, 0.9));
            Blk(k, 7.5, 2.7, 1.4, 1.4, 2.4, C3(0.75, 0.3, 0.2));
            var xc = XRope(k, 2, 4.2, 2.4, true);
            Route(k, Wps(Go(k, 6.0, 1.0, 4.4), Go(k, 7.5, 2.4, 2.7), xc));
            Rope(k, -10.0, 0.0, 1.6, 6.5);
            Deco(k, V3(1.2, 2.0, 0.05), V3(-10.0, 4.0, 0.15), C3(0.95, 0.95, 1.0));
            Decoy(k, "bed-sheet rope", V3(-10.0, 6.5, 0.0));
            Blk(k, 12.1, -6.75, 0.8, 1.5, 4.6, C3(0.7, 0.85, 0.85));
            Ladder(k, V3(11.7, 0, -6.75), new Vector3(-1, 0, 0), 0.0, C3(0.7, 0.7, 0.72), 4.9);
            Decoy(k, "corner shelving", V3(12.1, 4.6, -6.75));
            Holds(k, V3(-HX + 0.05, 0, 1.0), new Vector3(1, 0, 0), 2.0, 0.3, C3(0.6, 0.85, 0.9), 5.3);
            Wshelf(k, "w", 1.0, 2.0, 0.8, 5.0, Wood);
            Decoy(k, "detergent shelf", V3(-12.1, 5.0, 1.0));
        }

        /// <summary>game.gd:1264-1294 _f_living</summary>
        public void FLiving(int k)
        {
            Blk(k, 6.3, -6.0, 2.6, 1.0, 1.0, C3(0.35, 0.5, 0.78));
            Blk(k, 5.6, -7.1, 2.4, 0.8, 2.6, DarkWood);
            var xa = XHolds(k, 0, "n", 4.2, -1.5, 3.6, 2.6, new Vector2(5.6f, -7.1f), C3(0.4, 0.25, 0.16));
            Route(k, Wps(Go(k, 6.3, 1.0, -6.0), Go(k, 5.6, 2.6, -7.0), xa));
            Blk(k, -9.0, 2.4, 2.0, 1.2, 1.4, C3(0.1, 0.1, 0.12));
            Blk(k, -7.2, 2.3, 1.2, 1.4, 3.0, DarkWood);
            Rope(k, -5.4, 1.2, 3.4, Topp + 0.3);
            Hang(k, -4.0, 0.5, 2.2, 2.2, Topp, C3(0.95, 0.8, 0.35));
            Route(k, Wps(Go(k, -9.0, 1.4, 2.4), Go(k, -7.2, 3.0, 2.3), Clmb(k, -5.4, 3.0, 1.2, Vector3.Zero, 3.4, Topp + 0.3),
                Go(k, -4.0, Topp, 0.5), Up(k, -4.0, -1.2)));
            Blk(k, 10.4, 4.5, 1.0, 1.0, 1.0, C3(0.6, 0.55, 0.4));
            Blk(k, 11.85, 4.5, 1.3, 2.2, 2.4, C3(0.62, 0.32, 0.25));
            Deco(k, V3(0.05, 0.9, 1.2), V3(11.18, 0.6, 4.5), C3(0.12, 0.08, 0.06));
            Blk(k, 12.0, 2.4, 1.0, 1.4, 4.0, C3(0.62, 0.32, 0.25));
            var xc = XLadder(k, 2, "e", 5.6, 4.0, C3(0.25, 0.25, 0.27));
            Route(k, Wps(Go(k, 10.4, 1.0, 4.5), Go(k, 11.8, 2.4, 4.6), Go(k, 12.0, 4.0, 2.6), xc));
            foreach (double x in new[] { -10.0, -8.6 })
            {
                Rope(k, x, 7.1, 0.8, 6.0);
                Deco(k, V3(1.1, 6.0, 0.08), V3(x, 4.0, 7.3), C3(0.75, 0.2, 0.25));
            }
            Decoy(k, "curtain", V3(-10.0, 6.0, 7.1));
            Blk(k, -12.0, -1.5, 1.0, 3.0, 4.4, DarkWood);
            Ladder(k, V3(-11.5, 0, -1.5), new Vector3(1, 0, 0), 0.0, Wood, 4.7);
            Decoy(k, "tall bookcase", V3(-12.0, 4.4, -1.5));
            Holds(k, V3(1.5, 0, HZ - 0.05), new Vector3(0, 0, -1), 3.0, 0.4, C3(0.85, 0.75, 0.55), 4.7);
            Wshelf(k, "s", 1.5, 3.0, 0.8, 4.4, Wood);
            Decoy(k, "picture ledge", V3(1.5, 4.4, 7.1));
        }

        /// <summary>game.gd:1297-1328 _f_library</summary>
        public void FLibrary(int k)
        {
            Rgba[] books = { C3(0.6, 0.2, 0.2), C3(0.2, 0.35, 0.6), C3(0.25, 0.5, 0.3), C3(0.7, 0.55, 0.2) };
            Blk(k, -8.7, -0.5, 1.8, 1.0, 0.8, Wood);
            Blk(k, -10.4, -0.8, 0.8, 0.8, 2.6, C3(0.5, 0.52, 0.55));
            Blk(k, -12.05, -2.5, 0.9, 7.0, 4.4, DarkWood, 4.1);
            var xa = XLadder(k, 0, "w", 4.4, 4.4, Wood);
            Route(k, Wps(Go(k, -8.7, 0.8, -0.5), Go(k, -10.4, 2.6, -0.8), Go(k, -12.0, 4.4, -1.0), xa));
            Blk(k, -1.1, -1.5, 1.0, 1.0, 1.0, C3(0.5, 0.25, 0.2));
            double[][] stacks = { new[] { 0.4, 0.8, 1.8, 2.4 }, new[] { 2.3, 0.6, 1.4, 3.8 }, new[] { 4.1, 0.6, 1.4, 5.4 }, new[] { 6.4, 1.2, 1.4, Topp } };
            for (int i = 0; i < stacks.Length; i++)
            {
                var s = stacks[i];
                Blk(k, s[0], -1.5, s[1], s[2], s[3], books[i % books.Length]);
            }
            Route(k, Wps(Go(k, -1.1, 1.0, -1.5), Go(k, 0.4, 2.4, -1.5), Jp(k, 2.3, 3.8, -1.5), Jp(k, 4.1, 5.4, -1.5),
                Jp(k, 6.4, Topp, -1.5), Up(k, 6.4, -3.1)));
            Blk(k, 3.4, 5.6, 0.8, 0.8, 0.6, C3(0.5, 0.25, 0.2));
            Rope(k, 2.4, 6.0, 1.8, 4.5);
            Wshelf(k, "s", 1.2, 2.4, 0.9, 4.2, DarkWood);
            var xc = XHolds(k, 2, "s", 4.4, 1.6, 5.2, 4.2, new Vector2(1.0f, 7.0f), C3(0.3, 0.2, 0.12));
            Route(k, Wps(Go(k, 3.4, 0.6, 5.6), Clmb(k, 2.4, 0.6, 6.0, Vector3.Zero, 1.8, 4.5), Go(k, 1.0, 4.2, 7.0), xc));
            Blk(k, 12.05, -4.0, 0.9, 4.0, 4.4, DarkWood, 4.1);
            Ladder(k, V3(11.55, 0, -4.0), new Vector3(-1, 0, 0), 0.0, Wood, 4.7);
            Decoy(k, "right gallery", V3(12.0, 4.4, -4.0));
            Plat(k, 9.5, -6.7, 3.0, 1.6, 4.0, Wood);
            Ladder(k, V3(9.5, 0, -5.9), new Vector3(0, 0, 1), 0.0, Wood, 4.3);
            Decoy(k, "reading loft", V3(9.5, 4.0, -6.7));
            Rope(k, -8.5, 3.0, 1.8, 6.0);
            Decoy(k, "bell rope", V3(-8.5, 6.0, 3.0));
            Solid(k, V3(1.0, 1.6, 1.0), V3(-5.0, 0.8, 4.5), C3(0.4, 0.3, 0.2));
        }

        /// <summary>game.gd:1331-1364 _f_attic</summary>
        public void FAttic(int k)
        {
            var beam = C3(0.5, 0.36, 0.22);
            Blk(k, -3.4, -7.0, 1.2, 0.8, 0.8, C3(0.45, 0.3, 0.2));
            Blk(k, -5.0, -7.0, 1.2, 1.0, 2.2, C3(0.75, 0.6, 0.4));
            Blk(k, -6.8, -7.05, 1.2, 0.9, 3.6, C3(0.4, 0.3, 0.22));
            Blk(k, -7.0, -5.6, 6.0, 0.6, 5.2, beam, 4.9);
            var xa = XRope(k, 0, 6.0, 5.2);
            Route(k, Wps(Go(k, -3.4, 0.8, -7.0), Go(k, -5.0, 2.2, -7.0), Go(k, -6.8, 3.6, -7.05), Go(k, -6.8, 5.2, -5.6), xa));
            Blk(k, 1.5, 3.5, 1.0, 1.0, 1.0, C3(0.62, 0.46, 0.28));
            Blk(k, 3.4, 3.5, 1.2, 1.2, 2.4, C3(0.55, 0.42, 0.3));
            Blk(k, 5.2, 5.4, 1.0, 1.2, 4.0, C3(0.4, 0.3, 0.22));
            Blk(k, 6.4, 6.05, 0.6, 2.9, 5.6, beam, 5.3);
            Hang(k, 8.0, 3.5, 2.0, 2.0, Topp, C3(0.62, 0.46, 0.28));
            Route(k, Wps(Go(k, 1.5, 1.0, 3.5), Go(k, 3.4, 2.4, 3.5), Jp(k, 5.2, 4.0, 5.4), Go(k, 6.4, 5.6, 5.4),
                Jp(k, 8.0, Topp, 3.5), Up(k, 8.0, 1.9)));
            Blk(k, 9.5, -7.05, 1.0, 0.9, 1.2, C3(0.45, 0.3, 0.2));
            Blk(k, 10.8, -7.1, 0.8, 0.8, 2.8, C3(0.5, 0.35, 0.25));
            Hang(k, 10.4, -5.0, 0.8, 0.8, 4.2, C3(0.95, 0.85, 0.5));
            Deco(k, V3(0.04, Clear, 2.4), V3(HX - 0.06, Clear * 0.5, -5.0), C3(0.62, 0.32, 0.25));
            var xc = XLadder(k, 2, "e", 6.2, 4.2, C3(0.25, 0.25, 0.27));
            Route(k, Wps(Go(k, 9.5, 1.2, -7.0), Go(k, 10.8, 2.8, -7.1), Jp(k, 10.4, 4.2, -5.0), xc));
            Rope(k, 0.0, -1.0, 2.0, 6.5);
            Decoy(k, "ridge rope", V3(0.0, 6.5, -1.0));
            Plat(k, -11.0, 6.0, 3.0, 3.0, 4.8, Wood);
            Ladder(k, V3(-11.0, 0, 4.5), new Vector3(0, 0, -1), 0.0, Wood, 5.1);
            Decoy(k, "storage platform", V3(-11.0, 4.8, 6.0));
            Holds(k, V3(-HX + 0.05, 0, 1.5), new Vector3(1, 0, 0), 2.6, 0.4, C3(0.55, 0.45, 0.35), 4.3);
            Wshelf(k, "w", 1.5, 2.6, 0.8, 4.0, beam);
            Decoy(k, "rafter ledge", V3(-12.1, 4.0, 1.5));
        }
    }
}
