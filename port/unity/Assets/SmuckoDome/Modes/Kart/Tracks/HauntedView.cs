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
    /// GHOUL MANOR (P4-KART-12, reworked 2026-12-21: "we should drive through the mansion"). In at the front doors of a gigantic
    /// house, through its hall, ballroom and conservatory (or the library, the shortcut), out through the graveyard, down an
    /// open grave into the catacombs, up again past the pond and home; every half minute the clock strikes the witching hour.
    /// The course and its timed hazards are Core's <see cref="HauntedTrack"/>. This file is the grounds; .Solid what stops a kart,
    /// .House the rooms, .Catacombs the tunnel. All the looks are made only where something draws, and the packs' pieces have a
    /// plain stand-in.
    /// </summary>
    public sealed partial class HauntedView : KitView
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
            GroundTint = new UnityEngine.Color(0.62f, 0.7f, 0.6f);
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

        protected override void BuildScene()
        {
            Dig();
            BuildGround();
            HouseSolid();
            CatacombsSolid();
            NoScenery.Add(K.Water[0].Grow(2f));
            HouseLooks();        // (first: the lights are first come, first served)
            Later(CatacombsLooks);
            Later(HazardLooks);
            Later(Road);
            var rng = new GodotRng(7801);
            Crypts();
            Chapel();
            Statues();
            Graveyard(rng);
            AlongRoad(W * 0.5 + 4.0, 24.0, (p, face, f) =>
            {
                if (Outdoors(p, 0.5))
                    Lamp(p, face);
            });
            for (int k = 0; k < 190; k++)
            {
                var p = new Vec2(rng.RandfRange(-185f, 130f), rng.RandfRange(-265f, 100f));
                if (Outdoors(p, 1.0))
                    DeadTree(p, rng);
            }
            PumpkinPatch(rng);
            Later(MoonLook);
            Later(() => Verges("kart_verge", 1.6, 6f, new UnityEngine.Color(0.55f, 0.5f, 0.5f), p => Outdoors(p, 0.0)));
            Later(() => Patches(7851, "kart_worn", 2.5, 5.0, p => Outdoors(p, 3.0) && DressOk(p)));
            Later(() => EdgeScatter(7852, DeadScatter, 1.9, 6.0, 0.7, p => Outdoors(p, 0.5) && DressOk(p)));
            Later(Spectators);
            Later(Fences);
            Later(() =>
            {
                foreach (var m in new[] { V(-44, -222), V(16, -188), V(52, -214), V(26, -44), V(86, -8), V(-26, -24) })
                    Fx("mist", W3(m, 0.2), 1.1f);
            });
            Later(Horizon);
            Later(Pond);
            Later(OpenGraves);
            Later(() =>
            {
                foreach (var (m, y, s) in new[] { (V(2, -226), 0.1, 1.2f), (V(36, -196), 0.1, 1.0f), (V(100, -60), 0.1, 1.7f), (V(74, 30), 0.1, 1.6f), (V(-34, 10), 0.1, 1.6f) })
                    if (Outdoors(m, 2.0))
                        Fx("mist", W3(m, y), s);
            });
            Later(() =>
            {
                foreach (var m in new[] { V(-26, -8), V(26, -12), V(-24, -34) })
                    Light(W3(m, 9.0), Col(0.45, 0.55, 1.0), 30.0, 60.0);
            });
        }

        void MoonLook()
        {
            var moon = RockMesh.Put(Root, "moon", RockMesh.Ring(0f), Mats.Glowing(new UnityEngine.Color(0.5f, 0.5f, 0.45f), new UnityEngine.Color(1.5f, 1.5f, 1.3f), "manor_moon"), false)!;
            moon.transform.localPosition = U(V(150, -330), 130.0);
            moon.transform.localRotation = UnityEngine.Quaternion.FromToRotation(UnityEngine.Vector3.up, U(V(-20, -60)) - moon.transform.localPosition);
            moon.transform.localScale = new UnityEngine.Vector3(22f, 1f, 22f);
        }

        /// <summary>May something of the grounds stand at p (radius rad)? Outside the house and off the grave and its walls.</summary>
        bool Outdoors(Vec2 p, double rad)
        {
            if (Indoors(p, 1.5 + rad))
                return false;
            for (int i = HauntedTrack.GraveTop; i < HauntedTrack.ClimbTop; i++)
                if (Seg(p, Wp[i], Wp[i + 1]).D < Dip.HalfW + CryptWall + 0.6 + rad)
                    return false;
            return true;
        }

        /// <summary>The road outdoors (visual): old cobbles in short pieces, each lit by the lamps near it. Indoors and underground
        /// it is part of the floors.</summary>
        void Road()
        {
            if (!Draws)
                return;
            var mat = Rock(new UnityEngine.Color(0.8f, 0.74f, 0.76f), "manor_road", 0.25f);
            for (int i = 0; i < Wp.Count; i++)
                RoadPieces(i, mat, 0.05, p => !Indoors(p) && T.DipAt(p).Dip == null);
            RoadLines(p => !Indoors(p));
        }

        /// <summary>Segment i's road where ok (tested every half metre), in pieces of 8 m that follow the ground, and its corner.</summary>
        void RoadPieces(int i, UnityEngine.Material mat, double lift, Func<Vec2, bool> ok)
        {
            Vec2 a = Wp[i], b = Wp[(i + 1) % Wp.Count];
            var d = Vec2.Normalize(b - a);
            var r = new Vec2(-d.Y, d.X);
            float len = Vec2.Distance(a, b), hw = (float)W * 0.5f;
            int n = Math.Max(1, (int)Math.Round(len / 8f));
            UnityEngine.Vector3 P(Vec2 p, double y) => U(p, y + Math.Min(0.0, FloorYOr0(p)));
            for (int k = 0; k < n; k++)
            {
                float s0 = len * k / n, s1 = len * (k + 1) / n;
                var m = new RockMesh();
                for (float s = s0; s < s1 - 0.01f; s += 0.5f)
                {
                    float e = Math.Min(s + 0.5f, s1);
                    if (!ok(a + d * ((s + e) * 0.5f)))
                        continue;
                    for (int q = -2; q < 2; q++)
                        m.Quad(P(a + d * s + r * (hw * q * 0.5f), lift), P(a + d * s + r * (hw * (q + 1) * 0.5f), lift),
                            P(a + d * e + r * (hw * (q + 1) * 0.5f), lift), P(a + d * e + r * (hw * q * 0.5f), lift), UnityEngine.Vector3.up, 6f);
                }
                if (k == 0 && ok(a))
                    for (int q = 0; q < 28; q++)
                    {
                        double a0 = q * Math.PI * 2.0 / 28.0, a1 = (q + 1) * Math.PI * 2.0 / 28.0;
                        m.Tri(P(a, lift - 0.002), P(a + V(Math.Cos(a0), Math.Sin(a0)) * hw, lift - 0.002), P(a + V(Math.Cos(a1), Math.Sin(a1)) * hw, lift - 0.002), UnityEngine.Vector3.up, 6f);
                    }
                m.Commit(Root, "road", mat, false);
            }
        }

        double FloorYOr0(Vec2 p) => _dig.HasPoint(p) ? FloorY(p) : 0.0;

        /// <summary>A pale line down both edges of the road, so it reads in the dark.</summary>
        void RoadLines(Func<Vec2, bool> ok)
        {
            var mat = Mats.Glowing(new UnityEngine.Color(0.75f, 0.7f, 0.6f), new UnityEngine.Color(0.16f, 0.14f, 0.11f), "manor_line");
            for (int i = 0; i < Wp.Count; i++)
            {
                var m = new RockMesh();
                float len = Vec2.Distance(Wp[i], Wp[(i + 1) % Wp.Count]);
                foreach (double side in new[] { -1.0, 1.0 })
                {
                    var o = T.Offset(T.Cum[i] - (i == 0 ? 0.0 : 1.0), T.Cum[i + 1] + (i == Wp.Count - 1 ? 0.0 : 1.0), side * (W * 0.5 - 0.3));
                    Vec2 a = i == 0 ? o[0] : o[1], b = i == 0 ? o[1] : o[2 < o.Count ? 2 : o.Count - 1];
                    var c = Vec2.Normalize(new Vec2(-(b - a).Y, (b - a).X)) * 0.09f;
                    int n = Math.Max(1, (int)(len / 1.5f));
                    for (int k = 0; k < n; k++)
                    {
                        Vec2 p = Vec2.Lerp(a, b, (float)k / n), q = Vec2.Lerp(a, b, (float)(k + 1) / n);
                        if (!ok((p + q) * 0.5f))
                            continue;
                        double yp = FloorYOr0(p) + 0.066, yq = FloorYOr0(q) + 0.066;
                        m.Quad(U(p - c, yp), U(p + c, yp), U(q + c, yq), U(q - c, yq), UnityEngine.Vector3.up, 4f);
                    }
                }
                m.Commit(Root, "road line", mat, false);
            }
        }

        /// <summary>The volcano's cracked stone texture, tinted: flagstones, earth, bone.</summary>
        static UnityEngine.Material Rock(UnityEngine.Color c, string name, float smooth = 0.12f)
        {
            var m = Mats.Lit(c, name);
            m.SetTexture("_BaseMap", RockMesh.Basalt());
            m.SetFloat("_Smoothness", smooth);
            return m;
        }

        /// <summary>The pumpkin patch, inside the last bends (the kit's pumpkins, else the old drums).</summary>
        void PumpkinPatch(GodotRng rng)
        {
            for (int k = 0; k < 26; k++)
            {
                var p = new Vec2(rng.RandfRange(10f, 30f), rng.RandfRange(8f, 34f));
                if (RoadDist(p) < W * 0.5 + 2.0 || Model(Pumpkins[k % Pumpkins.Length], W3(p), V3(0, 0.6 + (k % 4) * 0.12, 0), k * 47.0) != null)
                    continue;
                Cyl(0.5, 0.6, W3(p, 0.3), Col(0.95, 0.45, 0.08), Vec3.Zero, false);
                if (k % 3 == 0)
                    Glow(V3(0.3, 0.15, 0.05), W3(p, 0.35) + V3(0, 0, 0.5), Col(1.0, 0.7, 0.1), 0.0, 4.0);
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
                if (k % 3 == 1 || !Outdoors(p, 0.9) || !DressOk(p, 0.9))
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

        /// <summary>The cemetery's iron fence round the graveyard (visual, only where it clears the road and everything solid).</summary>
        void Fences()
        {
            if (Models.Load("kart/haunted/fence") == null)
                return;
            var r = HauntedTrack.Graves;
            Vec2 c0 = r.Position, c1 = r.End;
            foreach (var (a, b) in new[] { (c0, V(c1.X, c0.Y)), (V(c1.X, c0.Y), c1), (c1, V(c0.X, c1.Y)), (V(c0.X, c1.Y), c0) })
            {
                double len = Vec2.Distance(a, b);
                var d = Vec2.Normalize(b - a);
                double yaw = YawDeg(d) - 90.0;
                for (double t = 1.4; t < len - 1.0; t += 2.75)
                {
                    var p = a + d * (float)t;
                    if (Outdoors(p, 1.4) && RoadDist(p) > W * 0.5 + Clear + 1.4 && DressOk(p))
                        Model("fence_b", W3(p), V3(2.75, 0, 0), yaw);
                }
            }
        }

        /// <summary>haunted.gd:81-97 _graveyard: headstones and crosses (solid) inside the bends, ghost lights.</summary>
        void Graveyard(GodotRng rng)
        {
            var r = HauntedTrack.Graves;
            for (int i = 0; i < 20; i++)
                for (int j = 0; j < 9; j++)
                {
                    var p = r.Position + V(3 + i * 5.8, 3 + j * 5.4) + new Vec2(rng.RandfRange(-0.9f, 0.9f), rng.RandfRange(-0.7f, 0.7f));
                    if (!Outdoors(p, 0.6) || !SpotOk(p, 0.6))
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
            Light(W3(V(-8, -190), 5.0), Ghost, 34.0, 26.0);
            Light(W3(V(34, -212), 5.0), Ghost, 34.0, 26.0);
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
