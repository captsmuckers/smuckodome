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
    /// P4-KART-12: scripts/modes/kart/jungle.gd, JUNGLE RUINS (the stone causeway, the stepped pyramid, the stone heads,
    /// broken pillars, the jungle, the sunken courtyard). The data (the courtyard shortcut, the sliding stone crosser,
    /// no_scenery) is Core's <see cref="JungleTrack"/>.
    /// </summary>
    public sealed class JungleView : KitView
    {
        /// <summary>jungle.gd:8 STONE_ROAD.</summary>
        static readonly Rgba StoneRoad = new Rgba(0.62f, 0.58f, 0.48f);
        /// <summary>jungle.gd:9 MOSS.</summary>
        static readonly Rgba Moss = new Rgba(0.36f, 0.48f, 0.3f);
        /// <summary>jungle.gd:10 RUIN.</summary>
        static readonly Rgba Ruin = new Rgba(0.58f, 0.56f, 0.5f);

        /// <summary>jungle.gd:33-35 (the visual half of define): dark jungle floor, a hazy green sky.</summary>
        protected override void Define()
        {
            GroundC = Col(0.22, 0.42, 0.18);
            GroundSurface = "kart_grass_worn";   // (ground pass: the jungle floor, darker)
            GroundTint = new UnityEngine.Color(0.62f, 0.8f, 0.55f);
            Look["top"] = Col(0.35, 0.55, 0.6);
            Look["horizon"] = Col(0.7, 0.8, 0.62);
            Look["haze"] = Col(0.95, 0.9, 0.6);
            Look["fog"] = Col(0.55, 0.68, 0.5);
            Look["fog_begin"] = 30.0;
            Look["fog_end"] = 180.0;
            Look["clouds"] = 0.6;
            Look["sun_color"] = Col(1.0, 0.92, 0.7);
        }

        /// <summary>jungle.gd:38-60 build_scene.</summary>
        protected override void BuildScene()
        {
            BuildGround();
            BuildFlatRoad(StoneRoad, false);
            Court();
            BuildFlatPath(T.Shortcuts[0], Col(0.5, 0.48, 0.42));
            var rng = new GodotRng(7101);
            Pyramid();
            Idols();
            // broken pillars along the causeway, some fallen, mossy tops
            AlongRoad(W * 0.5 + 4.2, 14.0, (p, face, f) =>
            {
                double h = rng.RandfRange(1.5f, 6.0f);
                if (rng.Randf() < 0.3)
                {
                    if (Block(p, V3(1.3, 1.3, 4.0), Ruin, YawDeg(f) + rng.RandfRange(-20f, 20f)))
                        Box(V3(1.35, 0.15, 4.0), W3(p, 1.35), Moss, Yaw(YawDeg(f)), false);
                }
                else if (Block(p, V3(1.3, h, 1.3), Ruin))
                    Box(V3(1.5, 0.3, 1.5), W3(p, h + 0.15), Moss, Vec3.Zero, false);
            });
            // the jungle: tall trees thick round the outside, ferns everywhere
            Scatter(rng, 160, 140, K.Extent().Grow(26.0f));   // (thick near the road)
            Scatter(rng, 120, 60);
            // the stone block's slot in the wall
            Block(V(-16.5, -34), V3(12, 5, 3), Ruin, 0.0, true);
            Block(V(-16.5, -22), V3(12, 5, 3), Ruin, 0.0, true);
            GreenDress(7101, 6.0, 0.5, DressOk);   // (ground pass: verges, worn bends, tufts and flowers; visual only, last)
        }

        /// <summary>jungle.gd:63-76 _pyramid: the great stepped pyramid inside the loop: solid steps, a shrine on top.</summary>
        void Pyramid()
        {
            var p = JungleTrack.Pyramid;
            for (int k = 0; k < 6; k++)
            {
                double s = 34.0 - k * 5.0;
                Box(V3(s, 3.0, s), W3(p, 1.5 + k * 3.0), Ruin.Darkened(0.04 * (k % 2)));
                Box(V3(s + 0.2, 0.2, s + 0.2), W3(p, 3.05 + k * 3.0), Moss, Vec3.Zero, false);
            }
            Box(V3(6, 5, 6), W3(p, 20.5), Ruin.Darkened(0.15));
            Box(V3(2.2, 3.0, 0.2), W3(p + V(0, 3.05), 20.0), Col(0.08, 0.08, 0.06), Vec3.Zero, false);
            // stairs up the front
            for (int k = 0; k < 18; k++)
                Box(V3(6, 0.2, 1.0), W3(p + V(0, 17.5 - k * 0.83), 0.5 + k), Ruin.Lightened(0.08), Vec3.Zero, false);
            Claim(p, 25.0);
            Glow(V3(1.4, 1.4, 0.1), W3(p + V(0, 3.15), 21.0), Col(0.3, 1.0, 0.6), 0.0, 1.5);
        }

        /// <summary>jungle.gd:79-92 _idols: giant stone heads along the far side (solid) and a pair of idols by the start.</summary>
        void Idols()
        {
            var specs = new (Vec2 P, double Yaw)[] { (V(132, -76), -90.0), (V(132, -50), -90.0), (V(92, 12), 180.0), (V(-14, -66), 90.0) };
            foreach (var spec in specs)
            {
                var p = spec.P;
                double yaw = spec.Yaw;
                if (!Block(p, V3(4, 6, 4), Ruin, yaw))
                    continue;
                var f = V(-Math.Sin(GdMath.DegToRad(yaw)), -Math.Cos(GdMath.DegToRad(yaw)));   // (the face looks along local -Z)
                var r = new Vec2(f.Y, -f.X);
                foreach (double s in new[] { -1.0, 1.0 })
                    Box(V3(0.9, 0.5, 0.2), W3(p - f * 2.02f + r * (float)s * 0.9f, 4.2), Col(0.12, 0.12, 0.1), Yaw(yaw), false);
                Box(V3(0.8, 1.6, 0.6), W3(p - f * 2.2f, 3.0), Ruin.Darkened(0.1), Yaw(yaw), false);
                Box(V3(2.4, 0.4, 0.2), W3(p - f * 2.02f, 1.6), Col(0.12, 0.12, 0.1), Yaw(yaw), false);
                Box(V3(4.2, 0.4, 4.2), W3(p, 6.2), Moss, Yaw(yaw), false);
            }
        }

        /// <summary>jungle.gd:95-104 _court: the sunken courtyard's flagstones (visual).</summary>
        void Court()
        {
            if (!Draws)
                return;
            var ct = JungleTrack.Court;
            var c = ct.GetCenter();
            Box(V3(ct.Size.X, 0.03, ct.Size.Y), W3(c, 0.015), Col(0.5, 0.48, 0.42), Vec3.Zero, false);
            var xfs = new List<(Vec3 Pos, double Yaw)>();
            for (int i = 0; i < 9; i++)
                for (int j = 0; j < 11; j++)
                    if ((i + j) % 2 == 0)
                        xfs.Add((W3(ct.Position + V(1.5 + i * 2.9, 1.4 + j * 2.7), 0.035), 0.0));
            MultiBox(xfs, V3(2.6, 0.02, 2.4), Col(0.58, 0.55, 0.48));
        }
    }
}
