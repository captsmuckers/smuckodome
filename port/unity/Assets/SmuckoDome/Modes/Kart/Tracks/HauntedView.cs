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
    /// P4-KART-12: scripts/modes/kart/haunted.gd, GHOUL MANOR: a moonlit drive round a haunted estate. Up the avenue of
    /// dead trees, round the mansion's turning circle, down through the graveyard bends, past the crypt (a coffin slides
    /// out of it across the road) and back by the pumpkin patch. Lanterns light the way. Data: Core
    /// <see cref="HauntedTrack"/> (GRAVES is <see cref="HauntedTrack.Graves"/>).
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

        /// <summary>Ground pass: the cemetery kit's street lamp over the lamp poles.</summary>
        protected override string LampKit => "lamp_post";

        protected override void Define()
        {
            GroundC = Col(0.16, 0.22, 0.14);
            GroundSurface = "kart_grass_worn";   // (ground pass: dead grass, dark)
            GroundTint = new UnityEngine.Color(0.36f, 0.42f, 0.38f);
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
                    // ground pass: the kit's pumpkins (glowing jack-o'-lanterns among them), else the old drum
                    if (Model(Pumpkins[k % Pumpkins.Length], W3(p), V3(0, 0.6 + (k % 4) * 0.12, 0), k * 47.0) == null)
                    {
                        Cyl(0.5, 0.6, W3(p, 0.3), Col(0.95, 0.45, 0.08), Vec3.Zero, false);
                        if (k % 3 == 0)
                            Glow(V3(0.3, 0.15, 0.05), W3(p, 0.35) + V3(0, 0, 0.5), Col(1.0, 0.7, 0.1), 0.0, 4.0);
                    }
                }
            }
            // a moon
            Glow(V3(30, 30, 1), V3(-260, 120, -330), Col(0.9, 0.95, 1.0), 30.0, 2.0);
            if (Draws)
            {
                // ground pass (visual only, last): muddy verges, worn bends, dead grass and stones along the road, ground mist
                Verges("kart_verge", 1.6, 6f, new UnityEngine.Color(0.55f, 0.5f, 0.5f));
                Patches(7851, "kart_worn", 2.5, 5.0, DressOk);
                EdgeScatter(7852, DeadScatter, 1.9, 6.0, 0.7, DressOk);
                Spectators();
                Gates();
                foreach (var m in new[] { V(-30, -60), V(-70, -100), V(-50, 40), V(-15, -25), V(-80, 0) })
                    Fx("mist", W3(m, 0.2), 1.1f);
            }
        }

        /// <summary>Ground pass: Ghoul Manor's edge scatter (no flowers: tufts, plants, stones, toadstools, a hand or two).</summary>
        static readonly (string Name, float W)[] DeadScatter =
        {
            ("grass_a", 6f), ("grass_c", 6f), ("plant_a", 1.2f), ("plant_c", 1f), ("pebbles_a", 2f), ("pebbles_b", 2f), ("pebbles_c", 1.5f), ("stone", 1f),
            ("kart/haunted/mushroom", 0.8f), ("kart/haunted/zombie_hand", 0.25f), ("kart/haunted/pumpkin_d", 0.3f), ("kart/haunted/lantern", 0.15f),
        };

        static readonly string[] GraveStones = { "grave_a", "grave_b", "grave_c", "grave_d", "grave_e", "grave_f", "grave_g", "grave_h" };
        static readonly string[] Crosses = { "cross_a", "cross_b" };
        static readonly string[] Spooky = { "spooky_a", "spooky_c", "spooky_e", "spooky_g", "spooky_b", "spooky_d", "spooky_f", "spooky_h" };
        static readonly string[] Pumpkins = { "pumpkin_a", "pumpkin_b", "pumpkin_c", "pumpkin_d", "pumpkin_e" };
        static readonly string[] Fans = { "fan_skeleton", "fan_mummy", "fan_witch", "fan_zombie", "fan_ghost", "fan_cat", "fan_ghost_b" };

        /// <summary>Ground pass: skeletons, mummies, witches, zombies, ghosts and a cat watching from the roadside, past the
        /// lamps (visual only, no collider, off everything solid); a cauldron or candles beside some.</summary>
        void Spectators()
        {
            int k = 0;
            AlongRoad(W * 0.5 + Clear + 2.6, 19.0, (p, face, f) =>
            {
                k++;
                if (k % 3 == 1 || !DressOk(p, 0.9))
                    return;
                double yaw = GdMath.RadToDeg(Math.Atan2(face.X, face.Y));
                string fan = Fans[(k + (int)Math.Abs(p.X)) % Fans.Length];
                Model(fan, W3(p), V3(0, fan.StartsWith("fan_ghost") ? 1.3 : fan == "fan_cat" ? 0.9 : 1.75, 0), yaw);
                if (k % 4 == 0)
                    Model("cauldron", W3(p + f * 1.4f), V3(0, 0.8, 0), yaw);
                else if (k % 4 == 2)
                    Model("candles", W3(p - f * 1.1f), V3(0, 0.35, 0), yaw);
            }, 0.3);
        }

        /// <summary>Ground pass: the cemetery's iron fence and gate before the manor and round the graveyard (visual, only where
        /// it clears the road and everything solid).</summary>
        void Gates()
        {
            if (Models.Load("kart/haunted/fence") == null)
                return;
            var m = OldMansion;
            // the manor's front fence, a gate in the middle, lamps either side
            for (int i = -6; i <= 6; i++)
            {
                var p = m + V(i * 2.75, 15.0);
                if (!DressOk(p, 1.4))
                    continue;
                Model(i == 0 ? "gate" : "fence", W3(p), V3(i == 0 ? 3.5 : 2.75, 0, 0), 0.0);
            }
            foreach (double s in new[] { -1.0, 1.0 })
                if (DressOk(m + V(s * 2.6, 15.6), 0.6))
                    Model("lamp_post_b", W3(m + V(s * 2.6, 15.6)), V3(0, 3.2, 0), 0.0);
            // round the graveyard, a pace outside its plots
            var r = HauntedTrack.Graves;
            var c0 = r.Position - V(1.5, 1.5);
            var c1 = r.End + V(1.5, 1.5);
            foreach (var (a, b) in new[] { (c0, V(c1.X, c0.Y)), (V(c1.X, c0.Y), c1), (c1, V(c0.X, c1.Y)), (V(c0.X, c1.Y), c0) })
            {
                double len = Vec2.Distance(a, b);
                var d = Vec2.Normalize(b - a);
                double yaw = YawDeg(d) - 90.0;
                for (double t = 1.4; t < len - 1.0; t += 2.75)
                {
                    var p = a + d * (float)t;
                    if (RoadDist(p) > W * 0.5 + Clear + 1.4 && DressOk(p))
                        Model("fence_b", W3(p), V3(2.75, 0, 0), yaw);
                }
            }
        }

        /// <summary>STOPGAP: the old house, out of the new course's way (Core has rooms now; the real view is being rewritten).</summary>
        static readonly Vec2 OldMansion = V(-160, -30);

        /// <summary>haunted.gd:64-78 _mansion: the house and its tower (solid), roofs, lit windows, the ghost in the tower
        /// window.</summary>
        void Mansion()
        {
            var p = OldMansion;
            // (Block(..., force: true) for both, spelt out to keep the boxes: the manor kit may draw over them)
            Claim(p, V(30, 18).LengthGd() * 0.5);
            var body = Box(V3(30, 14, 18), W3(p, 7.0), Col(0.28, 0.24, 0.3));
            Claim(p + V(-13, 0), V(6, 6).LengthGd() * 0.5);
            var tower = Box(V3(6, 22, 6), W3(p + V(-13, 0), 11.0), Col(0.25, 0.22, 0.28));
            var cap = Cyl(3.6, 4.0, W3(p + V(-13, 0), 24.0), Dead, Vec3.Zero, false);
            var roof = Box(V3(31, 1.0, 19), W3(p, 14.5), Dead, Vec3.Zero, false);
            // ground pass: the hand-painted tavern, darkened, stretched into the house's box (its front, the lit windows, to the
            // road), its wall tower into the tower's; the boxes stay solid
            if (Draws && Model("manor", W3(p), V3(30, 14, 18), 180.0, true) != null)
            {
                Hide(body);
                Hide(roof);
            }
            if (Draws && Model("manor_tower", W3(p + V(-13, 0)), V3(6, 26, 0), 180.0) != null)
            {
                Hide(tower);
                Hide(cap);
            }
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
                    int pick = (int)Math.Abs(p.X * 3.7 + p.Y * 1.9);   // (ground pass: the kit piece by place, not a draw)
                    if (rng.Randf() < 0.25f)
                    {
                        var post = Box(V3(0.25, 1.8, 0.25), W3(p, 0.9), Col(0.6, 0.6, 0.62));
                        var arm = Box(V3(1.0, 0.25, 0.25), W3(p, 1.3), Col(0.6, 0.6, 0.62), Vec3.Zero, false);
                        if (Draws && Model(Crosses[pick % Crosses.Length], W3(p), V3(0, 1.8, 0), pick * 7.0 % 20.0 - 10.0) != null)
                        {
                            Hide(post);
                            Hide(arm);
                        }
                    }
                    else
                    {
                        double gh = rng.RandfRange(0.9f, 1.4f);
                        var tilt = V3(rng.RandfRange(-8f, 8f), 0, rng.RandfRange(-6f, 6f));
                        var stone = Box(V3(1.0, gh, 0.3), W3(p, 0.6), Col(0.55, 0.55, 0.58), tilt);
                        if (Draws && Model(GraveStones[pick % GraveStones.Length], W3(p), V3(1.0, gh, 0), tilt.Y) != null)
                            Hide(stone);
                    }
                }
            for (int k = 0; k < 6; k++)
                Glow(V3(0.4, 0.4, 0.4), W3(r.Position + new Vec2(rng.Randf() * r.Size.X, rng.Randf() * r.Size.Y), 1.6 + rng.Randf()), Ghost, 0.0, 2.0);
            Light(W3(r.GetCenter(), 3.0), Ghost, 18.0, 1.5);
        }

        /// <summary>haunted.gd:100-105 _crypt: the crypt (solid) the coffin slides out of; its path kept clear.</summary>
        void Crypt(Vec2 p)
        {
            // (Block(..., force: true), spelt out to keep the box: the kit's crypt may draw over it)
            double rad = V(8, 10).LengthGd() * 0.5;
            Claim(p + V(-3, 0), rad);
            var body = Box(V3(8, 6, 10), W3(p + V(-3, 0), 3.0), Col(0.45, 0.45, 0.48));
            var roof = Box(V3(8.6, 1.0, 10.6), W3(p + V(-3, 0), 6.5), Dead, Vec3.Zero, false);
            var door = Box(V3(0.1, 3.0, 2.4), W3(p + V(1.06, 0), 1.5), Col(0.02, 0.02, 0.02), Vec3.Zero, false);
            // ground pass: the cemetery kit's large crypt in the box's footprint, its door to the road (east)
            if (Draws && Model("crypt", W3(p + V(-3, 0)), V3(10, 0, 8), 90.0) != null)
            {
                Hide(body);
                Hide(roof);
                Hide(door);
                Model("candles", W3(p + V(1.6, 1.6)), V3(0, 0.35, 0), 0.0);
                Model("candles_b", W3(p + V(1.6, -1.7)), V3(0, 0.35, 0), 40.0);
            }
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
            // ground pass: the rest become the cemetery kit's spooky trees (by place), over the same solid trunk
            else if (trunk != null && Model(Spooky[(int)Math.Abs(p.X * 2.3 + p.Y) % Spooky.Length], W3(p), V3(0, h + 0.5, 0), p.Y * 29.0) != null)
            {
                kit = true;
                Hide(trunk);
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
