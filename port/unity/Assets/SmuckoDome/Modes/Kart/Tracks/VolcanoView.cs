using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game.World;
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
            GroundSurface = "kart_lava_rock";   // (ground pass: cracked black rock, glowing fissures)
            GroundTile = 7f;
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
                    // ground pass: the basalt cliff or boulder closest in shape to the spire (stretched least), else the old rock
                    string? rock = Draws ? Models.BestFit(VolcanoRocks, V3(r * 2.4, h * 1.25, r * 2.4), p.X * 0.37 + p.Y * 0.11) : null;
                    if (spire != null && Model(rock ?? SpireRocks[(int)Math.Abs(p.X * 3.1 + p.Y * 1.7) % SpireRocks.Length], W3(p), V3(r * 2.4, h * 1.25, r * 2.4), p.X * 37.0, true) != null)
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
            Dress();
        }

        /// <summary>Ground pass: Mount Kaboom's basalt (Idyllic cliffs and boulders, PolyOne's rocks, darkened).</summary>
        static readonly string[] VolcanoRocks = { "kart/volcano/cliff_a", "kart/volcano/cliff_b", "kart/volcano/cliff_c", "kart/volcano/cliff_d",
            "kart/volcano/cliff_e", "kart/volcano/boulder_a", "kart/volcano/boulder_b", "kart/volcano/boulder_c", "kart/volcano/rock_a", "kart/volcano/rock_b",
            "kart/volcano/rock_c", "kart/volcano/rock_d", "kart/volcano/rock_e", "kart/volcano/rock_f", "kart/volcano/rock_g", "kart/volcano/rock_h",
            "kart/volcano/rock_i", "kart/volcano/rock_j", "kart/volcano/rock_k" };

        static readonly (string Name, float W)[] Rubble =
        {
            ("kart/volcano/rock_a", 1f), ("kart/volcano/rock_c", 1f), ("kart/volcano/rock_e", 1f), ("kart/volcano/rock_g", 1f), ("kart/volcano/rock_i", 1f),
            ("kart/volcano/boulder_a", 0.6f), ("kart/volcano/boulder_c", 0.6f),
        };

        /// <summary>Ground pass (visual only, after every solid piece; no game random draws): cooled crust patches and rubble off
        /// the road, cliffs round the volcano's foot, smoke and embers from the crater, embers over the lava, warm light
        /// from the lava on the rocks.</summary>
        void Dress()
        {
            if (!Draws)
                return;
            Patches(7451, "kart_crust", 3.0, 8.0, DressOk);
            Patches(7452, "kart_crust", 2.0, 5.0, DressOk);
            EdgeScatter(7453, Rubble, 1.6, 6.0, 1.6, DressOk, 0.5f, 1.4f, 0.45f);
            var c = V(-40, -30) * (float)VolcanoTrack.S;
            // the volcano's foot: a ring of cliffs leaning on the cone (inside its claimed 34 m)
            for (int k = 0; k < 14; k++)
            {
                double a = k * GdMath.TAU / 14.0 + 0.2;
                var d = V(Math.Cos(a), Math.Sin(a));
                string n = VolcanoRocks[k % 5];
                Model(n, W3(c + d * 27.5f, -0.5), V3(14.0 + (k % 3) * 3.0, 9.0 + (k % 4) * 2.5, 9.0), YawDeg(d) + 90.0 + k * 13.0, true);
            }
            Ruins();
            // the crater: smoke rolling up, embers, and the lava glow from below the rim
            Fx("crater_smoke", W3(c, 41.0), 9f);
            Fx("embers", W3(c, 42.0), 4f);
            Light(W3(c + V(0, 31), 4.0), Col(1.0, 0.4, 0.1), 26.0, 2.0);
            Light(W3(c + V(0, -31), 4.0), Col(1.0, 0.4, 0.1), 26.0, 2.0);
            // the lava: embers rising off each pool and the channel, a low warm light from below
            foreach (var r in Water)
            {
                var pc = r.GetCenter();
                Fx("embers", W3(pc, -0.8), Math.Max(r.Size.X, r.Size.Y) > 20f ? 2.2f : 1.4f);
                Light(W3(pc, 0.3), Col(1.0, 0.38, 0.08), 18.0, 2.0);
            }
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
                    // (ground pass: the basalt cliffs where installed)
                    string n = Models.Load(VolcanoRocks[0]) != null ? VolcanoRocks[(i + j) % 5] : SpireRocks[(i + j) % SpireRocks.Length];
                    Model(n, W3(p, -0.4), V3(s * 1.6, s * 0.8, s * 1.4), (i * 53 + j * 31) % 360, true);
                }
        }

        /// <summary>Ground pass: Inferno World's ruins (visual only, off everything solid): colonnades of whole and broken
        /// columns on the open ground, a ruined tower and a knight on his pedestal far out, braziers burning by the road, the
        /// pack's great cliffs as the mountains round the valley.</summary>
        void Ruins()
        {
            if (Models.Load("kart/volcano/column") == null)
                return;
            var e = K.Extent().Grow(20f);
            string[] cols = { "kart/volcano/column", "kart/volcano/column_broken_a", "kart/volcano/column_broken_b" };
            int clusters = 0;
            for (int i = 0; i < 7 && clusters < 4; i++)
                for (int j = 0; j < 7 && clusters < 4; j++)
                {
                    var p = new Vec2(e.Position.X + (i + 0.5f) * e.Size.X / 7f, e.Position.Y + (j + 0.5f) * e.Size.Y / 7f);
                    if (((i * 3 + j * 5) % 4) != 1 || !DressOk(p, 9.0))
                        continue;
                    for (int k = 0; k < 4; k++)
                    {
                        double a = k * GdMath.TAU / 4.0 + i;
                        var q = p + V(Math.Cos(a), Math.Sin(a)) * 5.0f;
                        string n = cols[(i + j + k) % cols.Length];
                        Model(n, W3(q), V3(0, n == "kart/volcano/column" ? 8.0 : 4.5, 0), k * 37.0 + j * 11.0);
                    }
                    clusters++;
                }
            // the tower and the knight: the two open spots furthest from the road
            var far = new List<(double D, Vec2 P)>();
            for (int i = 0; i < 9; i++)
                for (int j = 0; j < 9; j++)
                {
                    var p = new Vec2(e.Position.X + (i + 0.5f) * e.Size.X / 9f, e.Position.Y + (j + 0.5f) * e.Size.Y / 9f);
                    if (DressOk(p, 13.0))
                        far.Add((RoadDist(p), p));
                }
            far.Sort((a, b) => b.D.CompareTo(a.D));
            if (far.Count > 0)
                Model("kart/volcano/tower", W3(far[0].P), V3(0, 26, 0), far[0].P.X * 7.0);
            if (far.Count > 1 && Vec2.Distance(far[0].P, far[1].P) > 30f)
            {
                Model("kart/volcano/pedestal", W3(far[1].P), V3(16, 0, 0), 0.0);
                Model("kart/volcano/statue", W3(far[1].P, 4.4), V3(0, 13, 0), YawDeg(Wp[T.RoadDist(far[1].P).I] - far[1].P));
            }
            // braziers burning by the road, past the runoff
            int n2 = 0;
            AlongRoad(W * 0.5 + Clear + 1.4, 26.0, (p, face, f) =>
            {
                if ((n2++ % 2) != 0 || !DressOk(p, 1.2))
                    return;
                if (Model(n2 % 4 == 1 ? "kart/volcano/brazier_a" : "kart/volcano/brazier_b", W3(p), V3(0, 1.5, 0), YawDeg(face)) != null)
                {
                    Fx("embers", W3(p, 1.5), 0.35f);
                    Light(W3(p, 2.0), Col(1.0, 0.5, 0.15), 9.0, 1.6);
                }
            }, 0.4);
            // the mountains round the valley
            var c = e.GetCenter();
            double r = Math.Max(e.Size.X, e.Size.Y) * 0.5 + 90.0;
            string[] mts = { "kart/volcano/inf_cliff_a", "kart/volcano/inf_cliff_b", "kart/volcano/inf_cliff_c" };
            for (int k = 0; k < 6; k++)
            {
                double a = k * GdMath.TAU / 6.0 + 0.5;
                Model(mts[k % 3], W3(c + V(Math.Cos(a), Math.Sin(a)) * (float)r, -6.0), V3(170, 0, 0), k * 61.0);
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
