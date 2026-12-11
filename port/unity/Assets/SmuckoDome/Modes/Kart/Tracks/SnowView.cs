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
    /// P4-KART-12: scripts/modes/kart/snow.gd, FROSTBITE PASS: a ploughed mountain road through the pines. Up past the ski
    /// lodge, across the top under the chairlift, down the S-bends by the frozen falls, round the far hairpin and back past
    /// the snowmen. The plough backs out across the road by the lodge. Shortcut: down the SKI RUN instead of the S-bends
    /// (powder: slower). Data: Core <see cref="SnowTrack"/>.
    /// </summary>
    public sealed class SnowView : KitView
    {
        /// <summary>snow.gd:6 ICE_ROAD.</summary>
        static readonly Rgba IceRoad = new Rgba(0.62f, 0.66f, 0.72f);
        /// <summary>snow.gd:7 SNOW.</summary>
        static readonly Rgba Snow = new Rgba(0.92f, 0.94f, 0.98f);
        /// <summary>snow.gd:8 PINE.</summary>
        static readonly string[] Pine = { "nature/tree_pineRoundA", "nature/tree_tall" };

        /// <summary>snow.gd:30, :32-34 (define's visual half: ground colour and sky).</summary>
        protected override void Define()
        {
            GroundC = Snow;
            Look["top"] = Col(0.45, 0.58, 0.75);
            Look["horizon"] = Col(0.85, 0.88, 0.92);
            Look["haze"] = Col(0.95, 0.95, 1.0);
            Look["clouds"] = 0.75;
            Look["cloud_lit"] = Col(0.95, 0.96, 1.0);
            Look["cloud_shade"] = Col(0.7, 0.74, 0.82);
            Look["sun"] = 1.3;
            Look["sun_color"] = Col(0.9, 0.95, 1.0);
            Look["fog"] = Col(0.86, 0.89, 0.94);
            Look["fog_begin"] = 30.0;
            Look["fog_end"] = 200.0;
            Look["exposure"] = 0.92;
            Look["ambient"] = 0.9;
        }

        /// <summary>snow.gd:37-82 build_scene.</summary>
        protected override void BuildScene()
        {
            BuildGround();
            BuildFlatRoad(IceRoad, false);
            BuildFlatPath(T.Shortcuts[0], Snow.Darkened(0.06));
            var rng = new GodotRng(7701);
            Lodge(V(-26, -40));
            Lift();
            Falls(V(66, -40));
            // reflector poles along the road, snowbanks a little further out
            AlongRoad(W * 0.5 + 3.4, 9.0, (p, face, f) =>
            {
                if (rng.Randf() < 0.55f && SpotOk(p, 0.2))
                {
                    Claim(p, 0.2);
                    Box(V3(0.12, 1.6, 0.12), W3(p, 0.8), Col(0.9, 0.25, 0.15));
                }
            });
            AlongRoad(W * 0.5 + 5.5, 11.0, (p, face, f) =>
            {
                if (rng.Randf() < 0.45f && SpotOk(p, 1.2))
                {
                    Claim(p, 1.2);
                    Cyl(1.2, 0.8, W3(p, 0.3), Snow.Darkened(0.03));
                }
            }, 0.25);
            // snowmen by the bottom road
            foreach (var p in new[] { V(60, 74), V(70, 75), V(90, 76), V(40, 46) })
            {
                if (Block(p, V3(1.6, 1.4, 1.6), Snow))
                {
                    Cyl(0.6, 1.0, W3(p, 1.9), Snow, Vec3.Zero, false);
                    Cyl(0.4, 0.7, W3(p, 2.75), Snow, Vec3.Zero, false);
                    Box(V3(0.12, 0.12, 0.5), W3(p, 2.75) + V3(0, 0, -0.55), Col(1, 0.5, 0.1), Vec3.Zero, false);
                    Cyl(0.45, 0.5, W3(p, 3.3), Black, Vec3.Zero, false);
                }
            }
            // the pines, thick
            var e = K.Extent().Grow((float)(K.Margin * 0.8));
            int got = 0;
            for (int k = 0; k < 600; k++)
            {
                if (got >= 150)
                    break;
                var p = new Vec2(rng.RandfRange(e.Position.X, e.End.X), rng.RandfRange(e.Position.Y, e.End.Y));
                if (SpotOk(p, 1.0))
                {
                    Claim(p, 1.0);
                    string n = Pine[rng.Randi() % (uint)Pine.Length];
                    double h = rng.RandfRange(7.0f, 12.0f);
                    Model(n, W3(p), V3(0, h, 0), rng.Randf() * 360.0);
                    Trunk(W3(p), 0.6, 3.0);
                    got += 1;
                }
            }
            // mountains all round
            for (int k = 0; k < 10; k++)
            {
                double a = k * GdMath.TAU / 10.0;
                var c = K.Extent().GetCenter() + V(Math.Cos(a), Math.Sin(a)) * 260.0f;
                double h = 70.0 + 30.0 * Math.Sin(k * 2.3);
                Cone(75.0, 22.0, h * 0.6, W3(c), Col(0.5, 0.53, 0.6));
                Cone(22.0, 0.0, h * 0.4, W3(c, h * 0.6), Snow);
            }
        }

        /// <summary>snow.gd:85-96 _lodge: the ski lodge (solid), its roof, chimney, lit windows and sign; the plough's
        /// bay kept clear.</summary>
        void Lodge(Vec2 p)
        {
            if (!Block(p, V3(14, 6, 20), Col(0.5, 0.32, 0.2), 0.0, true))
                return;
            Box(V3(16, 0.6, 22), W3(p, 6.6), Snow, V3(0, 0, 0), false);
            Box(V3(1.6, 4.0, 1.6), W3(p + V(4, -6), 8.0), Col(0.5, 0.48, 0.45));
            for (int k = 0; k < 4; k++)
                Glow(V3(0.1, 1.2, 2.0), W3(p + V(7.05, -7 + k * 4.6), 3.0), Col(1.0, 0.8, 0.45), 0.0, 1.5);
            Label("FROSTBITE LODGE", W3(p + V(7.1, 0), 5.2), 64, Col(0.95, 0.9, 0.7), false);   // (pixel_size 0.012, yaw 90: dropped)
            // the plough's bay
            NoScenery.Add(new Rect2(V(-20, -36), V(16, 12)));
        }

        /// <summary>snow.gd:99-113 _lift: a chairlift crossing over the top road: towers off the road, a cable and chairs
        /// (visual above).</summary>
        void Lift()
        {
            var a = V(46, -170);
            var b = V(46, -60);
            foreach (double t in new[] { 0.0, 0.25, 0.75, 1.0 })
            {
                var p = a.Lerp(b, t);
                if (SpotOk(p, 0.8))
                {
                    Claim(p, 0.8);
                    Box(V3(0.8, 12, 0.8), W3(p, 6.0), Col(0.4, 0.42, 0.46));
                    Box(V3(5, 0.4, 0.4), W3(p, 12.0), Col(0.4, 0.42, 0.46), Vec3.Zero, false);
                }
            }
            if (!Draws)
                return;   // (the rest is visual)
            foreach (double s in new[] { -1.0, 1.0 })
            {
                Box(V3(0.06, 0.06, b.DistanceTo(a)), W3((a + b) * 0.5f + V(s * 2.2, 0), 11.8), Black, Vec3.Zero, false);
                for (int k = 0; k < 9; k++)
                {
                    var q = a.Lerp(b, (k + 0.5) / 9.0) + V(s * 2.2, 0);
                    Box(V3(1.4, 0.5, 0.6), W3(q, 10.2), Col(0.2, 0.3, 0.7), Vec3.Zero, false);
                }
            }
        }

        /// <summary>snow.gd:116-121 _falls: a frozen waterfall on a cliff inside the S-bends.</summary>
        void Falls(Vec2 p)
        {
            if (!Block(p, V3(10, 14, 8), Col(0.5, 0.52, 0.56)))
                return;
            Box(V3(4, 13, 0.6), W3(p + V(0, 4.2), 6.5), Col(0.7, 0.88, 1.0), Vec3.Zero, false);
            Cyl(4.0, 0.2, W3(p + V(0, 8.0), 0.1), Col(0.75, 0.9, 1.0), Vec3.Zero, false);
        }
    }
}
