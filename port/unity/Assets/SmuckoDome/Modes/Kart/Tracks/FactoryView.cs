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
    /// P4-KART-12: scripts/modes/kart/factory.gd, GIZMO WORKS (the factory floor, hazard paint, the press, robot arms,
    /// conveyor lines, the walls, smokestacks, furnace and loading docks). The data (the forklift crosser) is Core's
    /// <see cref="FactoryTrack"/>.
    /// </summary>
    public sealed class FactoryView : KitView
    {
        /// <summary>factory.gd:6 FLOOR.</summary>
        static readonly Rgba Floor = new Rgba(0.45f, 0.46f, 0.48f);
        /// <summary>factory.gd:7 STEEL.</summary>
        static readonly Rgba Steel = new Rgba(0.5f, 0.53f, 0.58f);
        /// <summary>factory.gd:8 HAZARD.</summary>
        static readonly Rgba Hazard = new Rgba(0.95f, 0.75f, 0.1f);
        /// <summary>factory.gd:9 MACHINE.</summary>
        static readonly Rgba[] Machine = { new Rgba(0.85f, 0.35f, 0.2f), new Rgba(0.25f, 0.5f, 0.8f), new Rgba(0.3f, 0.65f, 0.4f), new Rgba(0.75f, 0.75f, 0.78f) };

        /// <summary>factory.gd:29, 31-32 (the visual half of define): the concrete floor, a warm smoggy sky.</summary>
        protected override void Define()
        {
            GroundC = Floor;
            Look["horizon"] = Col(0.85, 0.78, 0.68);
            Look["haze"] = Col(1.0, 0.8, 0.55);
            Look["fog"] = Col(0.75, 0.7, 0.62);
            Look["fog_begin"] = 40.0;
            Look["fog_end"] = 220.0;
            Look["clouds"] = 0.55;
            Look["sun_color"] = Col(1.0, 0.86, 0.68);
        }

        /// <summary>factory.gd:35-43 build_scene.</summary>
        protected override void BuildScene()
        {
            BuildGround();
            BuildFlatRoad(Col(0.3, 0.31, 0.33));
            FloorPaint();
            var rng = new GodotRng(7301);
            Islands(rng);
            Outside(rng);
            AlongRoad(W * 0.5 + 4.0, 26.0, (p, face, f) => Lamp(p, face));
        }

        /// <summary>factory.gd:46-61 _floor_paint: yellow-black hazard lines along every aisle edge (visual).</summary>
        void FloorPaint()
        {
            if (!Draws)
                return;
            var xfs = new List<(Vec3 Pos, double Yaw)>();
            int n = Wp.Count;
            for (int i = 0; i < n; i++)
            {
                var a = Wp[i];
                var b = Wp[(i + 1) % n];
                var d = b - a;
                double L = d.LengthGd();
                var f = d / (float)L;
                var r = new Vec2(-f.Y, f.X);
                double k = 1.0;
                while (k < L - 1.0)
                {
                    foreach (double side in new[] { -1.0, 1.0 })
                        xfs.Add((W3(a + f * (float)k + r * (float)side * (float)(W * 0.5 + 0.4), 0.05), YawDeg(f) + 35.0));
                    k += 1.6;
                }
            }
            MultiBox(xfs, V3(0.25, 0.02, 0.9), Hazard);
        }

        /// <summary>factory.gd:64-99 _islands: machines in the islands between the aisles: the press, robot arms, conveyor
        /// lines with boxes on them and machines beside them (every draw kept: they decide which machines stand).</summary>
        void Islands(GodotRng rng)
        {
            // the press at the top of aisle A's hairpin and the robot arms in the B/C hairpin
            if (Block(V(22, -86), V3(8, 9, 6), Machine[0], 0.0))
            {
                Box(V3(6, 1.0, 4), V3(22, 6.0, -86), Steel, Vec3.Zero, false);
                Glow(V3(0.3, 0.3, 0.1), V3(22, 8.0, -82.95), Col(1, 0.2, 0.1));
            }
            foreach (double x in new[] { 60.0, 72.0 })
            {
                if (Block(V(x, -44), V3(2.4, 1.2, 2.4), Steel))
                {
                    Box(V3(0.6, 4.0, 0.6), V3(x, 3.2, -44), Hazard, V3(0, 0, 18), false);
                    Box(V3(0.5, 0.5, 3.0), V3(x + 0.6, 5.0, -45.2), Hazard, V3(30, 0, 0), false);
                }
            }
            // conveyor lines down the islands (solid belts, boxes riding them)
            foreach (double x0 in new[] { 22.0, 66.0, 110.0 })
            {
                double z0 = -76.0;
                double z1 = x0 != 110.0 ? -34.0 : 36.0;
                if (x0 == 66.0)
                    z1 = -54.0;
                double L = z1 - z0;
                var c = V(x0, (z0 + z1) * 0.5);
                if (!SpotOk(c + V(0, -L * 0.5 + 1.5), 1.6) || !SpotOk(c + V(0, L * 0.5 - 1.5), 1.6))
                    continue;
                Claim(c, 0.1);
                Box(V3(2.4, 1.0, L), W3(c, 0.5), Col(0.18, 0.18, 0.2));
                Box(V3(2.0, 0.06, L), W3(c, 1.03), Col(0.1, 0.1, 0.1), Vec3.Zero, false);
                double z = z0 + 2.0;
                while (z < z1 - 2.0)
                {
                    // (the box's yaw is drawn even where nothing draws: it keeps the generator in step)
                    if (rng.Randf() < 0.6)
                        Box(V3(1.0, 0.8, 1.0), V3(x0, 1.45, z), Col(0.75, 0.58, 0.36), Yaw(rng.Randf() * 30.0), false);
                    z += 3.0;
                }
                foreach (double side in new[] { -1.0, 1.0 })
                {
                    double zz = z0 + 6.0;
                    while (zz < z1 - 4.0)
                    {
                        if (rng.Randf() < 0.5)
                        {
                            var mc = Machine[rng.Randi() % (uint)Machine.Length];
                            if (Block(V(x0 + side * 5.5, zz), V3(3.0, rng.RandfRange(2.0f, 4.5f), 3.0), mc))
                                Glow(V3(0.25, 0.25, 0.25), V3(x0 + side * 5.5, 0.6, zz) + V3(0, 1.8, 0), Col(0.2, 1, 0.3), 0.0, 2.0);
                        }
                        zz += 6.0;
                    }
                }
            }
        }

        /// <summary>factory.gd:102-128 _outside: the factory walls round it all, smokestacks, the furnace and the loading
        /// docks with crates.</summary>
        void Outside(GodotRng rng)
        {
            var e = K.Extent().Grow(22.0f);
            var wc = Col(0.55, 0.4, 0.34);
            var ec = e.GetCenter();
            Block(new Vec2(ec.X, e.Position.Y), V3(e.Size.X, 14, 2), wc, 0.0, true);
            Block(new Vec2(e.Position.X, ec.Y), V3(2, 14, e.Size.Y), wc, 0.0, true);
            Block(new Vec2(e.End.X, ec.Y), V3(2, 14, e.Size.Y), wc, 0.0, true);
            // windows along the walls
            for (int k = 0; k < 12; k++)
                Box(V3(6, 3, 0.1), V3(e.Position.X + 12 + k * (e.Size.X - 24) / 11.0, 9, e.Position.Y + 1.06), Col(0.6, 0.75, 0.85), Vec3.Zero, false);
            foreach (double x in new[] { 30.0, 70.0, 110.0 })
            {
                Cyl(2.2, 30.0, V3(x, 15.0, e.Position.Y - 6.0), Col(0.6, 0.35, 0.3));
                Cyl(2.4, 1.0, V3(x, 29.0, e.Position.Y - 6.0), Col(0.3, 0.3, 0.32), Vec3.Zero, false);
            }
            // the furnace by the long run (glowing mouth)
            var fu = V(152, -20);
            if (Block(fu, V3(8, 10, 12), Col(0.3, 0.3, 0.32)))
            {
                Glow(V3(0.1, 3.0, 6.0), V3(fu.X - 4.06, 2.5, fu.Y), Col(1.0, 0.45, 0.1), 0.0, 4.0);
                Light(V3(fu.X - 6, 2.5, fu.Y), Col(1.0, 0.5, 0.2), 18.0, 3.0);
            }
            // loading docks along the bottom with crates
            for (int x = 24; x < 112; x += 12)
            {
                var p = V(x, 78);
                if (Block(p, V3(8, 4.5, 6), Col(0.35, 0.38, 0.42)))
                    Box(V3(6, 3.5, 0.1), W3(p + V(0, -3.06), 1.9), Col(0.5, 0.52, 0.55), Vec3.Zero, false);
            }
            for (int k = 0; k < 10; k++)
            {
                var p = new Vec2(rng.RandfRange(-20f, 150f), rng.RandfRange(66f, 74f));
                Block(p, V3(1.4, 1.4, 1.4), Col(0.72, 0.56, 0.34), rng.Randf() * 90.0);
            }
            PictureSign(V(-12, -24), V(1, 0), "pb_gizmo", true);   // (by hand: the works' long walls claim a circle as wide as they are long, so no later spot is ever free; the old words never showed)
        }
    }
}
