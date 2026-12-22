using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Rng;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// P4-KART-12: scripts/modes/kart/beach.gd, SUNNY BOARDWALK (the boardwalk, palms, umbrellas, the pier and its Ferris
    /// wheel, the lifeguard tower, the snack shack). The data (lagoon, sea, the crab crosser) is Core's
    /// <see cref="BeachTrack"/>; the crab's prop and motion are KitView's.
    /// </summary>
    public sealed class BeachView : KitView
    {
        /// <summary>beach.gd:8 BOARDS.</summary>
        static readonly Rgba Boards = new Rgba(0.72f, 0.56f, 0.38f);
        /// <summary>beach.gd:9 PALM_LEAF.</summary>
        static readonly Rgba PalmLeaf = new Rgba(0.25f, 0.6f, 0.25f);
        /// <summary>beach.gd:10 UMBRELLA.</summary>
        static readonly Rgba[] Umbrella = { new Rgba(0.95f, 0.3f, 0.3f), new Rgba(0.2f, 0.6f, 0.95f), new Rgba(1.0f, 0.85f, 0.2f), new Rgba(0.3f, 0.8f, 0.5f) };

        /// <summary>beach.gd:34, 37-38 (the visual half of define): sand ground, a bright seaside sky.</summary>
        protected override void Define()
        {
            GroundC = Sand;
            Look["top"] = Col(0.15, 0.45, 0.9);
            Look["horizon"] = Col(0.7, 0.88, 0.98);
            Look["haze"] = Col(1.0, 0.9, 0.7);
            Look["clouds"] = 0.3;
            Look["fog"] = Col(0.8, 0.9, 0.95);
            Look["fog_begin"] = 60.0;
            Look["fog_end"] = 300.0;
            Look["sun"] = 1.9;
        }

        /// <summary>beach.gd:41-67 build_scene.</summary>
        protected override void BuildScene()
        {
            BuildGround();
            BuildFlatRoad(Boards, false);
            PlankLines();
            BuildFlatPath(T.Shortcuts[0], Sand.Darkened(0.12));
            var rng = new GodotRng(7501);
            Shore(rng);
            Pier();
            // palms along the promenade, umbrellas and towels on the sand
            AlongRoad(W * 0.5 + 4.0, 16.0, (p, face, f) => Palm(p, rng));
            for (int k = 0; k < 40; k++)
            {
                var p = new Vec2(rng.RandfRange(-40f, 190f), rng.RandfRange(-130f, 90f));
                if (!SpotOk(p, 1.4))
                    continue;
                Claim(p, 1.4);
                var c = Umbrella[k % Umbrella.Length];
                Cyl(0.06, 2.4, W3(p, 1.2), White);
                Cyl(1.4, 0.25, W3(p, 2.4), c, Vec3.Zero, false);
                // (the towel's yaw is drawn even where nothing draws: it keeps the generator in step)
                Box(V3(1.0, 0.02, 2.0), W3(p + V(1.6, 0.4), 0.02), Umbrella[(k + 1) % Umbrella.Length], Yaw(rng.Randf() * 180), false);
            }
            Lifeguard(V(30, -70));
            // the snack shack the crab lives under
            Block(V(89, -2), V3(8, 3.5, 6), Col(0.95, 0.85, 0.6), 0.0, true);
            Box(V3(8.6, 0.3, 6.6), V3(89, 3.65, -2), Col(0.9, 0.3, 0.3), Vec3.Zero, false);
            NoScenery.Add(new Rect2(V(84, -16), V(10, 18)));
            PictureSign(V(78, -6), V(0, -1), "pb_crab");
            PictureSign(V(134, -60), V(-0.5, 0.866), "pb_sandbar");   // (by the sandbar's mouth; the old words at V(146, -64) never had room)
        }

        /// <summary>beach.gd:70-81 _plank_lines: the dark lines between the boardwalk's planks (visual).</summary>
        void PlankLines()
        {
            if (!Draws)
                return;
            var xfs = new List<(Vec3 Pos, double Yaw)>();
            int n = Wp.Count;
            for (int i = 0; i < n; i++)
            {
                var a = Wp[i];
                var b = Wp[(i + 1) % n];
                double L = a.DistanceTo(b);
                var f = (b - a) / (float)L;
                double k = 0.6;
                while (k < L)
                {
                    xfs.Add((W3(a + f * (float)k, 0.052), YawDeg(f)));
                    k += 1.2;
                }
            }
            MultiBox(xfs, V3(W - 0.4, 0.01, 0.08), Boards.Darkened(0.3));
        }

        /// <summary>beach.gd:84-97 _palm: a leaning trunk of a few segments (the bottom one solid) and a crown of fronds.</summary>
        void Palm(Vec2 p, GodotRng rng)
        {
            if (!SpotOk(p, 0.5))
                return;
            Claim(p, 0.5);
            var lean = new Vec2(rng.RandfRange(-1f, 1f), rng.RandfRange(-1f, 1f)).Normalized() * 0.35f;
            var top = W3(p);
            for (int k = 0; k < 5; k++)
            {
                Cyl(0.28 - k * 0.03, 1.4, top + V3(0, 0.7, 0), Col(0.55, 0.42, 0.28), V3(lean.Y * 20.0, 0, -lean.X * 20.0), k == 0);
                top += V3(lean.X * 0.5, 1.35, lean.Y * 0.5);
            }
            for (int k = 0; k < 7; k++)
            {
                double a = k * GdMath.TAU / 7.0;
                Box(V3(0.7, 0.08, 3.0), top + V3(Math.Cos(a) * 1.3, -0.3, Math.Sin(a) * 1.3), PalmLeaf,
                    V3(-25, GdMath.RadToDeg(Math.Atan2(Math.Cos(a), Math.Sin(a))), 0), false);
            }
        }

        /// <summary>beach.gd:100-106 _shore: the sea along the east, a band of wet sand and foam (visual).</summary>
        void Shore(GodotRng rng)
        {
            const double seaX = 196.0;   // (stopgap: the old scenery on the new course, until beach-view lands)
            var lg = new Rect2(V(96, -70), V(22, 18));
            Box(V3(8, 0.03, 420), V3(seaX - 4.0, 0.02, -50), Sand.Darkened(0.15), Vec3.Zero, false);
            Box(V3(1.0, 0.04, 420), V3(seaX - 0.5, 0.03, -50), White, Vec3.Zero, false);
            Box(V3(200, 0.05, 420), V3(seaX + 100.0, -0.6, -50), Col(0.2, 0.55, 0.85, 0.85), Vec3.Zero, false);
            for (int k = 0; k < 6; k++)
                Box(V3(lg.Size.X + 2.0, 0.05, 1.0), W3(lg.Position + V(lg.Size.X * 0.5, -0.5 + (lg.Size.Y + 1.0) * (k % 2)), 0.03), White, Vec3.Zero, false);
        }

        /// <summary>beach.gd:109-123 _pier: the pier out into the sea past the far turn, with the Ferris wheel on it (solid
        /// deck and legs, out of the road's way).</summary>
        void Pier()
        {
            const double seaX = 196.0;   // (stopgap: the old scenery on the new course, until beach-view lands)
            double y = 0.0;
            Box(V3(60, 0.5, 10), V3(seaX + 28, y - 0.25, -40), Boards);
            for (int k = 0; k < 7; k++)
                foreach (double s in new[] { -1.0, 1.0 })
                    Cyl(0.3, 4.0, V3(seaX + 2 + k * 9, -2.0, -40 + s * 4.5), DarkWood);
            var wc = V3(seaX + 40, 13.0, -40);
            for (int k = 0; k < 16; k++)
            {
                double a = k * GdMath.TAU / 16.0;
                Box(V3(0.3, 0.3, 24.0), wc, Col(0.9, 0.9, 0.95), V3(GdMath.RadToDeg(a), 90, 0), false);
                var cab = wc + V3(0, Math.Sin(a) * 12.0, Math.Cos(a) * 12.0);
                Box(V3(1.6, 1.4, 1.6), cab, Umbrella[k % Umbrella.Length], Vec3.Zero, false);
            }
            Box(V3(0.6, 13.0, 0.6), wc + V3(0, -6.5, 4), Col(0.9, 0.9, 0.95), V3(18, 0, 0), false);
            Box(V3(0.6, 13.0, 0.6), wc + V3(0, -6.5, -4), Col(0.9, 0.9, 0.95), V3(-18, 0, 0), false);
        }

        /// <summary>beach.gd:126-132 _lifeguard: the lifeguard tower (solid legs and hut).</summary>
        void Lifeguard(Vec2 p)
        {
            if (!Block(p, V3(3, 0.4, 3), White))
                return;
            foreach (var s in new[] { V(-1.2, -1.2), V(1.2, -1.2), V(-1.2, 1.2), V(1.2, 1.2) })
                Box(V3(0.2, 3.5, 0.2), W3(p + s, 1.75), White);
            Box(V3(3.2, 2.0, 3.2), W3(p, 4.5), Col(0.95, 0.3, 0.25));
            Box(V3(3.6, 0.2, 3.6), W3(p, 5.6), White, Vec3.Zero, false);
        }
    }
}
