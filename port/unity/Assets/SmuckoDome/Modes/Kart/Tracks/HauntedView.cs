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
    /// P4-KART-12: scripts/modes/kart/haunted.gd, GHOUL MANOR: a moonlit drive round a haunted estate. Up the avenue of
    /// dead trees, round the mansion's turning circle, down through the graveyard bends, past the crypt (a coffin slides
    /// out of it across the road) and back by the pumpkin patch. Lanterns light the way. Data: Core
    /// <see cref="HauntedTrack"/> (MANSION / GRAVES are <see cref="HauntedTrack.Mansion"/> / <see cref="HauntedTrack.Graves"/>).
    /// </summary>
    public sealed class HauntedView : KitView
    {
        /// <summary>haunted.gd:8 DEAD.</summary>
        static readonly Rgba Dead = new Rgba(0.18f, 0.15f, 0.14f);
        /// <summary>haunted.gd:9 GHOST.</summary>
        static readonly Rgba Ghost = new Rgba(0.6f, 1.0f, 0.75f);

        /// <summary>haunted.gd:29-30, :32-35 (define's visual half: ground and lamp colours, the night sky).</summary>
        /// <summary>Map pass: purple and red willows for its trees (<c>kart/haunted/</c>).</summary>
        protected override string Theme => "haunted";

        protected override void Define()
        {
            GroundC = Col(0.16, 0.22, 0.14);
            LampColor = Col(1.0, 0.6, 0.25);
            Look["top"] = Col(0.02, 0.03, 0.06);
            Look["horizon"] = Col(0.12, 0.16, 0.2);
            Look["haze"] = Col(0.35, 0.4, 0.35);
            Look["ground"] = Col(0.03, 0.04, 0.04);
            Look["clouds"] = 0.5;
            Look["cloud_lit"] = Col(0.35, 0.38, 0.45);
            Look["cloud_shade"] = Col(0.06, 0.07, 0.1);
            Look["sky_energy"] = 0.75;
            Look["ambient"] = 0.45;
            Look["sun"] = 0.45;
            Look["sun_color"] = Col(0.6, 0.7, 1.0);
            Look["sun_rot"] = new List<object?> { -40.0, -40.0, 0.0 };
            Look["fog"] = Col(0.18, 0.24, 0.22);
            Look["fog_begin"] = 25.0;
            Look["fog_end"] = 170.0;
            Look["exposure"] = 1.35;
        }

        /// <summary>haunted.gd:38-61 build_scene.</summary>
        protected override void BuildScene()
        {
            BuildGround();
            BuildFlatRoad(Col(0.3, 0.28, 0.26), false);
            var rng = new GodotRng(7801);
            Mansion();
            Graveyard(rng);
            Crypt(V(-90, 22));
            AlongRoad(W * 0.5 + 4.0, 22.0, (p, face, f) => Lamp(p, face));
            // dead trees along the avenue and everywhere else
            for (int k = 0; k < 400; k++)
            {
                var p = new Vec2(rng.RandfRange(-170f, 70f), rng.RandfRange(-200f, 130f));
                if (k > 140)
                    break;
                DeadTree(p, rng);
            }
            // the pumpkin patch
            for (int k = 0; k < 26; k++)
            {
                var p = new Vec2(rng.RandfRange(-50f, -10f), rng.RandfRange(74f, 96f));
                if (RoadDist(p) > W * 0.5 + 2.0)
                {
                    Cyl(0.5, 0.6, W3(p, 0.3), Col(0.95, 0.45, 0.08), Vec3.Zero, false);
                    if (k % 3 == 0)
                        Glow(V3(0.3, 0.15, 0.05), W3(p, 0.35) + V3(0, 0, 0.5), Col(1.0, 0.7, 0.1), 0.0, 4.0);
                }
            }
            // a moon
            Glow(V3(30, 30, 1), V3(-260, 120, -330), Col(0.9, 0.95, 1.0), 30.0, 2.0);
        }

        /// <summary>haunted.gd:64-78 _mansion: the house and its tower (solid), roofs, lit windows, the ghost in the tower
        /// window.</summary>
        void Mansion()
        {
            var p = HauntedTrack.Mansion;
            if (!Block(p, V3(30, 14, 18), Col(0.28, 0.24, 0.3), 0.0, true))
                return;
            Block(p + V(-13, 0), V3(6, 22, 6), Col(0.25, 0.22, 0.28), 0.0, true);
            Cyl(3.6, 4.0, W3(p + V(-13, 0), 24.0), Dead, Vec3.Zero, false);
            Box(V3(31, 1.0, 19), W3(p, 14.5), Dead, Vec3.Zero, false);
            for (int i = 0; i < 6; i++)
                for (int j = 0; j < 3; j++)
                {
                    bool lit = (i * 3 + j) % 4 != 1;
                    var c = lit ? Col(1.0, 0.75, 0.3) : Col(0.05, 0.05, 0.08);
                    Glow(V3(2.0, 2.4, 0.1), W3(p + V(-11 + i * 4.4, 9.06), 2.5 + j * 4.0), c, 0.0, lit ? 1.8 : 0.0);
                }
            Light(W3(p + V(0, 12), 4.0), Col(1.0, 0.7, 0.35), 20.0, 2.5);
            // the ghost in the tower window
            Glow(V3(1.2, 2.0, 0.1), W3(p + V(-13, 3.06), 17.0), Ghost, 0.0, 3.0);
        }

        /// <summary>haunted.gd:81-97 _graveyard: headstones and crosses (solid) inside the bends, ghost lights.</summary>
        void Graveyard(GodotRng rng)
        {
            var r = HauntedTrack.Graves;
            for (int i = 0; i < 5; i++)
                for (int j = 0; j < 6; j++)
                {
                    var p = r.Position + V(3 + i * 5.0, 3 + j * 4.6) + new Vec2(rng.RandfRange(-0.6f, 0.6f), rng.RandfRange(-0.5f, 0.5f));
                    if (!SpotOk(p, 0.6))
                        continue;
                    Claim(p, 0.6);
                    if (rng.Randf() < 0.25f)
                    {
                        Box(V3(0.25, 1.8, 0.25), W3(p, 0.9), Col(0.6, 0.6, 0.62));
                        Box(V3(1.0, 0.25, 0.25), W3(p, 1.3), Col(0.6, 0.6, 0.62), Vec3.Zero, false);
                    }
                    else
                        Box(V3(1.0, rng.RandfRange(0.9f, 1.4f), 0.3), W3(p, 0.6), Col(0.55, 0.55, 0.58),
                            V3(rng.RandfRange(-8f, 8f), 0, rng.RandfRange(-6f, 6f)));
                }
            for (int k = 0; k < 6; k++)
                Glow(V3(0.4, 0.4, 0.4), W3(r.Position + new Vec2(rng.Randf() * r.Size.X, rng.Randf() * r.Size.Y), 1.6 + rng.Randf()), Ghost, 0.0, 2.0);
            Light(W3(r.GetCenter(), 3.0), Ghost, 18.0, 1.5);
        }

        /// <summary>haunted.gd:100-105 _crypt: the crypt (solid) the coffin slides out of; its path kept clear.</summary>
        void Crypt(Vec2 p)
        {
            if (!Block(p + V(-3, 0), V3(8, 6, 10), Col(0.45, 0.45, 0.48), 0.0, true))
                return;
            Box(V3(8.6, 1.0, 10.6), W3(p + V(-3, 0), 6.5), Dead, Vec3.Zero, false);
            Box(V3(0.1, 3.0, 2.4), W3(p + V(1.06, 0), 1.5), Col(0.02, 0.02, 0.02), Vec3.Zero, false);
            NoScenery.Add(new Rect2(p + V(0, -4), V(14, 10)));
        }

        static readonly string[] WillowNames = { "nature/tree_oak", "nature/tree_default", "nature/tree_detailed", "nature/tree_fat", "nature/tree_simple" };

        /// <summary>haunted.gd:108-118 _dead_tree: a solid trunk and four bare branches (the draws come after the spot
        /// check, as in the GDScript).</summary>
        void DeadTree(Vec2 p, GodotRng rng)
        {
            if (!SpotOk(p, 0.6))
                return;
            Claim(p, 0.6);
            double h = rng.RandfRange(4.0f, 8.0f);
            var trunk = Cyl(0.3, h, W3(p, h * 0.5), Dead);
            // map pass: every other one (by place, not a draw) a purple / red willow over the solid trunk
            bool kit = false;
            if (trunk != null && ((int)Math.Abs(p.X * 1.3 + p.Y * 2.9) % 2) == 0
                && Model(WillowNames[(int)Math.Abs(p.X + p.Y) % WillowNames.Length], W3(p), V3(0, h + 1.5, 0), p.X * 41.0) != null)
            {
                kit = true;
                if (trunk.GetComponentInChildren<UnityEngine.Renderer>() is UnityEngine.Renderer tr)
                    tr.enabled = false;
            }
            for (int k = 0; k < 4; k++)
            {
                double a = rng.Randf() * GdMath.TAU;
                double y = h * rng.RandfRange(0.5f, 0.95f);
                var size = V3(0.15, 0.15, rng.RandfRange(1.5f, 3.0f));
                var rot = V3(rng.RandfRange(-35f, -15f), GdMath.RadToDeg(a), 0);   // (drawn either way: every peer keeps the same draws)
                if (!kit)
                    Box(size, W3(p, y) + V3(Math.Cos(a), 0.4, Math.Sin(a)) * 0.9f, Dead, rot, false);
            }
        }
    }
}
