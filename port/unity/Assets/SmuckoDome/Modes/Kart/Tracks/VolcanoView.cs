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
    /// P4-KART-12: scripts/modes/kart/volcano.gd, MOUNT KABOOM: a basalt road round the foot of a live volcano at dusk.
    /// Through the lava-pool chicane, a jump off the rock ramp over the lava channel on the west road, past the boulder
    /// that rolls out of the cliff on the bottom road. Lava = back to the last checkpoint. Data (S, RAMP_Z, CHANNEL, the
    /// lava rects, keep_away): Core <see cref="VolcanoTrack"/>.
    /// </summary>
    public sealed class VolcanoView : KitView
    {
        /// <summary>volcano.gd:9 ROCK (Core's copy is private).</summary>
        static readonly Rgba Rock = new Rgba(0.2f, 0.18f, 0.18f);
        /// <summary>volcano.gd:10 BASALT.</summary>
        static readonly Rgba Basalt = new Rgba(0.28f, 0.25f, 0.24f);

        /// <summary>volcano.gd:30, :39-42 (define's visual half: ground colour and the dusk sky).</summary>
        protected override void Define()
        {
            GroundC = Basalt;
            Look["top"] = Col(0.12, 0.05, 0.08);
            Look["horizon"] = Col(0.75, 0.25, 0.1);
            Look["haze"] = Col(1.0, 0.45, 0.15);
            Look["ground"] = Col(0.1, 0.05, 0.05);
            Look["clouds"] = 0.7;
            Look["cloud_lit"] = Col(0.9, 0.4, 0.2);
            Look["cloud_shade"] = Col(0.2, 0.1, 0.12);
            Look["ambient"] = 0.45;
            Look["sun"] = 1.0;
            Look["sun_color"] = Col(1.0, 0.5, 0.3);
            Look["sun_rot"] = new List<object?> { -14.0, 60.0, 0.0 };
            Look["fog"] = Col(0.45, 0.2, 0.15);
            Look["fog_begin"] = 35.0;
            Look["fog_end"] = 200.0;
            Look["exposure"] = 1.1;
        }

        /// <summary>volcano.gd:51-74 build_scene.</summary>
        protected override void BuildScene()
        {
            BuildGround();
            BuildFlatRoad(Col(0.16, 0.15, 0.15), false);
            RockRamp();
            var rng = new GodotRng(7401);
            Volcano();
            // rock spires and boulders along the road, glowing cracks
            AlongRoad(W * 0.5 + 5.0, 12.0, (p, face, f) =>
            {
                double h = rng.RandfRange(1.0f, 7.0f);
                double r = rng.RandfRange(0.8f, 2.2f);
                if (rng.Randf() < 0.55f && SpotOk(p, r))
                {
                    Claim(p, r);
                    var spire = Cyl(r, h, W3(p, h * 0.5), Rock.Lightened(rng.Randf() * 0.1));
                    // the kit's rock over the solid cylinder (map pass; chosen by place, not by a draw)
                    if (spire != null && Model(SpireRocks[(int)Math.Abs(p.X * 3.1 + p.Y * 1.7) % SpireRocks.Length], W3(p), V3(r * 2.4, h * 1.25, r * 2.4), p.X * 37.0, true) != null)
                    {
                        if (spire.GetComponentInChildren<UnityEngine.Renderer>() is UnityEngine.Renderer sr)
                            sr.enabled = false;
                    }
                    else
                        Cyl(r * 0.6, h * 0.5, W3(p, h + h * 0.25), Rock, Vec3.Zero, false);
                }
            });
            for (int k = 0; k < 40; k++)
            {
                var p = new Vec2(rng.RandfRange(-160f, 70f), rng.RandfRange(-170f, 130f));
                if (RoadDist(p) > W * 0.5 + 1.5 && !K.IsWater(p))
                    Glow(V3(rng.RandfRange(2f, 6f), 0.03, 0.3), W3(p, 0.02), Col(1.0, 0.4, 0.05), rng.Randf() * 180.0, 2.0);
            }
            // lava pool rims
            for (int i = 1; i < Water.Count; i++)
                Light(W3(Water[i].GetCenter(), 1.5), Col(1.0, 0.45, 0.15), 16.0, 2.5);
            BoardSign(V(30, -20), V(-1, 0), "DANGER\nACTIVE VOLCANO\nNO SWIMMING", Col(1.0, 0.8, 0.2));
            Outcrops();
        }

        /// <summary>The kit's boulders for the spires (Idyllic's bare rocks: Tiny Forest's carry moss).</summary>
        static readonly string[] SpireRocks = { "rock/big_a", "rock/big_b", "nature/rock_largeA", "rock/small" };

        /// <summary>Map pass: boulder outcrops over the empty ground round the loop (visual only, no colliders, off the road
        /// by CLEAR; drawn last and never claimed, so the solid scenery and every random draw are as before). Nothing
        /// without the kit.</summary>
        void Outcrops()
        {
            if (!Draws)
                return;
            var e = K.Extent().Grow((float)(K.Margin * 0.6));
            for (int i = 0; i < 18; i++)
                for (int j = 0; j < 18; j++)
                {
                    var p = new Vec2(e.Position.X + (i + 0.5f) * e.Size.X / 18f + (float)Math.Sin(i * 7.7 + j) * 4f,
                        e.Position.Y + (j + 0.5f) * e.Size.Y / 18f + (float)Math.Cos(j * 5.3 + i) * 4f);
                    if (((i * 7 + j * 11) % 5) != 0 || !SpotOk(p, 7.0))
                        continue;
                    double s = 6.0 + ((i * 13 + j * 5) % 7);
                    Model(SpireRocks[(i + j) % SpireRocks.Length], W3(p, -0.4), V3(s * 1.6, s * 0.8, s * 1.4), (i * 53 + j * 31) % 360, true);
                }
        }

        /// <summary>volcano.gd:77-88 _ramp: the rock ramp across the whole west road (heading south), 1.3 m up; the lava
        /// channel right after it.</summary>
        void RockRamp()
        {
            double s = VolcanoTrack.S;
            double x = -82.0 * s;
            double z0 = VolcanoTrack.RampZ.X * s;
            double z1 = VolcanoTrack.RampZ.Y * s;
            double len = z1 - z0;
            Ramp(W, len, 1.3, V3(x, 0.6, (z0 + z1) * 0.5), 180.0, Col(0.32, 0.28, 0.26));
            Box(V3(W, 1.3, 0.3), V3(x, 0.65, z1), Col(0.25, 0.22, 0.2));
            foreach (double side in new[] { -1.0, 1.0 })
                Cyl(0.25, 2.0, V3(x + side * (W * 0.5 + 0.8), 1.0, z0 - 1.0), Col(0.95, 0.75, 0.2));
            NoScenery.Add(new Rect2(V(x - W, z0 - 6.0), V(W * 2.0, len + 22.0)));
            Light(V3(x, 1.0, z1 + 1.0 + VolcanoTrack.Channel * 0.5), Col(1.0, 0.45, 0.15), 14.0, 3.0);
        }

        /// <summary>volcano.gd:91-104 _volcano: the volcano itself, off in the middle of the loop: stacked cones, a glowing
        /// crater, lava streaks.</summary>
        void Volcano()
        {
            var c = V(-40, -30) * (float)VolcanoTrack.S;
            Claim(c, 34.0);
            Cyl(29.0, 4.0, W3(c, 2.0), Rock);   // (the solid foot; the cone above is out of reach)
            Cone(30.0, 5.0, 42.0, W3(c), Rock.Lightened(0.04));
            Glow(V3(5.0, 0.4, 5.0), W3(c, 42.5), Col(1.0, 0.5, 0.1), 45.0, 4.0);
            Light(W3(c, 46.0), Col(1.0, 0.45, 0.15), 40.0, 4.0);
            for (int k = 0; k < 6; k++)
            {
                double a = k * GdMath.TAU / 6.0 + 0.4;
                var d = V(Math.Cos(a), Math.Sin(a));
                for (int j = 0; j < 6; j++)
                {
                    double rr = 30.0 - 25.0 * (41.0 - j * 6.0) / 42.0 + 0.4;   // (on the cone's surface)
                    Glow(V3(1.2, 0.5, 4.5), W3(c + d * (float)rr, 41.0 - j * 6.0), Col(1.0, 0.35, 0.05), YawDeg(d), 2.5);
                }
            }
        }
    }
}
