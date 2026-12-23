using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using SmuckoDome.Game.World.Signs;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;
using World = SmuckoDome.Game.World.Build;
using Y = SmuckoDome.Core.Yard.YardGames;

namespace SmuckoDome.App.Yard
{
    /// <summary>
    /// What THE YARD's lot looks like (2026-12-23): the walled back lot of a roadhouse. Drawing only: every collider is
    /// <see cref="YardLayout"/>'s, and without the art packs its plain shapes stay. Vec3s are yard metres (Godot axes: -Z is the house).
    /// </summary>
    public static class YardLot
    {
        // ------------------------------------------------------------------ the ground

        static float Noise(float x, float z, float per) => Mathf.PerlinNoise(x / per + 211.3f, z / per + 87.1f);

        /// <summary>One flat sheet at height y drawing asphalt, dirt and weeds by a painted map (LotGround.shader). at: what lies at (x, z)
        /// (r dirt, g weeds, b wet, a wear).</summary>
        static GameObject? Sheet(Transform t, string name, Rect area, float y, float tile, int w, int h, System.Func<float, float, Color> at)
        {
            Material? a = Dress.Surface("asphalt"), d = Dress.Surface("kart_dirt"), g = Dress.Surface("kart_grass_worn");
            var src = Resources.Load<Material>(Mats.Dir + "LotGround");
            if (a == null || d == null || g == null || src == null)
                return null;
            var px = new Color[w * h];
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                    px[j * w + i] = at(area.x + (i + 0.5f) / w * area.width, area.y + (1f - (j + 0.5f) / h) * area.height);
            var map = new Texture2D(w, h, TextureFormat.RGBA32, true, true) { name = name + "_map", wrapMode = TextureWrapMode.Clamp };
            map.SetPixels(px);
            map.Apply(true, true);
            var m = new Material(src) { name = name };
            m.SetTexture("_Asphalt", a.GetTexture("_BaseMap"));
            m.SetTexture("_Dirt", d.GetTexture("_BaseMap"));
            m.SetTexture("_Weeds", g.GetTexture("_BaseMap"));
            m.SetTexture("_Map", map);
            m.SetColor("_AsphaltC", new Color(0.42f, 0.39f, 0.36f));
            m.SetColor("_DirtC", new Color(0.52f, 0.44f, 0.35f));
            m.SetColor("_WeedsC", new Color(0.36f, 0.38f, 0.27f));
            m.SetVector("_Lot", new Vector4(area.x, -(area.y + area.height), area.width, area.height));
            m.SetColor("_Sky", YardLook.SkyAt(new Vector3(-0.3f, 0.35f, 0.5f)).linear * 1.6f);
            // (in tiles: the renderer lights an object by its few nearest lamps, so one sheet for the whole lot would go dark at the ends)
            var o = new GameObject(name);
            o.transform.SetParent(t, false);
            int nx = Mathf.Max(1, Mathf.RoundToInt(area.width / tile)), nz = Mathf.Max(1, Mathf.RoundToInt(area.height / tile));
            for (int i = 0; i < nx * nz; i++)
            {
                float xa = area.x + area.width * (i % nx) / nx, xb = area.x + area.width * (i % nx + 1) / nx, za = area.y + area.height * (i / nx) / nz, zb = area.y + area.height * (i / nx + 1) / nz;
                var mesh = new Mesh { name = name };
                mesh.SetVertices(new[] { new Vec3(xa, y, za).ToUnity(), new Vec3(xb, y, za).ToUnity(), new Vec3(xb, y, zb).ToUnity(), new Vec3(xa, y, zb).ToUnity() });
                mesh.SetNormals(new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up });
                mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
                var q = new GameObject("tile");
                q.transform.SetParent(o.transform, false);
                q.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = q.AddComponent<MeshRenderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return o;
        }

        static float Near(float x, float z, float cx, float cz, float r) => Mathf.Clamp01(1f - Mathf.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz)) / r);

        static Color LotAt(float x, float z)
        {
            float edge = Mathf.Min(Mathf.Min(x - Y.X0, Y.X1 - x), Mathf.Min(z - Y.Z0, Y.Z1 - z));
            float n1 = Noise(x, z, 7.5f), n2 = Noise(x + 40f, z, 2.6f), n3 = Noise(x, z + 60f, 1.1f);
            // dirt: patches, all round the kart track, and where people stand about
            float tx = Mathf.Max(0f, Mathf.Abs(x - Y.Track.X) - Y.TrackSize.X * 0.5f), tz = Mathf.Max(0f, Mathf.Abs(z - Y.Track.Z) - Y.TrackSize.Y * 0.5f);
            float dirt = Mathf.SmoothStep(0.5f, 0.78f, n1 * 0.75f + n2 * 0.35f);
            dirt = Mathf.Max(dirt, 1.1f - Mathf.Sqrt(tx * tx + tz * tz) / 2.6f + (n2 - 0.5f) * 0.8f);
            dirt = Mathf.Max(dirt, Near(x, z, -12f, 3f, 5.5f) * 1.6f + (n2 - 0.6f));
            // weeds: along the walls, round the trees, in cracks
            float weeds = Mathf.Clamp01(1f - edge / 2.2f) * 1.1f + (n2 - 0.5f) * 0.9f - 0.15f;
            foreach (var p in YardLayout.Trees)
                weeds = Mathf.Max(weeds, Near(x, z, p.X, p.Z, 2.6f) * 2f + (n3 - 0.5f) * 0.6f);
            weeds = Mathf.Max(weeds, Mathf.SmoothStep(0.66f, 0.8f, n2 * 0.6f + n3 * 0.5f) * 0.6f);
            // puddles, where the asphalt sank
            float wet = 0f;
            foreach (var (px, pz, r) in new[] { (1.5f, 9f, 3.4f), (-3.5f, -9.5f, 3.2f), (15f, -9f, 2.8f), (20f, 6.5f, 3f), (9f, 20.5f, 3.2f), (-6.5f, 18.5f, 2.2f), (4.5f, -14.5f, 2.6f) })
                wet = Mathf.Max(wet, Mathf.SmoothStep(0f, 0.6f, Near(x, z, px, pz, r)) * (0.55f + n2 * 0.9f));
            return new Color(Mathf.Clamp01(dirt), Mathf.Clamp01(weeds), Mathf.Clamp01(wet), Mathf.Clamp01(0.25f + n1 * 0.7f + (n3 - 0.5f) * 0.25f));
        }

        static Color RoundAt(float x, float z)
        {
            float n1 = Noise(x + 300f, z, 37f), n2 = Noise(x, z + 300f, 9f);
            bool street = z > 31.5f && z < 42f;
            return new Color(street ? 0f : 0.75f, street ? 0f : Mathf.Clamp01(n1 * 0.6f + n2 * 0.6f), 0f, 0.1f + n2 * 0.4f);
        }

        /// <summary>The lot's ground over the box it stands on, and the land round it. False without the packs.</summary>
        public static bool Ground(Transform t, GameObject lawn, GameObject land)
        {
            if (Sheet(t, "lot", new Rect(Y.X0, Y.Z0, Y.X1 - Y.X0, Y.Z1 - Y.Z0), 0.006f, 16f, 256, 192, LotAt) == null)
                return false;
            Sheet(t, "round the lot", new Rect(-260f, -260f, 520f, 520f), -0.03f, 130f, 260, 260, RoundAt);
            Off(lawn);
            Off(land);
            return true;
        }

        public static void Off(GameObject? g)
        {
            if (g != null && g.GetComponent<Renderer>() is Renderer r)
                r.forceRenderingOff = true;
        }

        // ------------------------------------------------------------------ the edge

        /// <summary>Pieces side by side from a to b (their long side is the model's Z), h high, thick thick.</summary>
        static void Row(Transform t, string model, Vec3 a, Vec3 b, float seg, float h, float thick)
        {
            float len = Vec3.Distance(a, b);
            int n = Mathf.Max(1, Mathf.RoundToInt(len / seg));
            double yaw = Mathf.Abs(b.X - a.X) > Mathf.Abs(b.Z - a.Z) ? 90.0 : 0.0;
            for (int i = 0; i < n; i++)
                World.Model(t, model, Vec3.Lerp(a, b, (i + 0.5f) / n), new Vec3(thick, h, len / n), yaw + (i * 7 % 3 == 1 ? 180.0 : 0.0), true);
        }

        /// <summary>A chain-link fence from a to b on steel posts, h high.</summary>
        static void Links(Transform t, Vec3 a, Vec3 b, float h)
        {
            var mat = Dress.Surface("chainlink");
            var steel = new Rgba(0.34f, 0.35f, 0.38f);
            float len = Vec3.Distance(a, b);
            bool alongX = Mathf.Abs(b.X - a.X) > Mathf.Abs(b.Z - a.Z);
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 3f));
            for (int i = 0; i <= n; i++)
                World.Cyl(t, 0.05, h + 0.1f, Vec3.Lerp(a, b, i / (float)n) + new Vec3(0, h * 0.5f, 0), steel, default, false);
            foreach (float y in new[] { 0.08f, h })
                World.Box(t, alongX ? new Vec3(len, 0.06f, 0.06f) : new Vec3(0.06f, 0.06f, len), (a + b) * 0.5f + new Vec3(0, y, 0), steel, default, false);
            if (mat == null)
                return;
            var mesh = new Mesh { name = "links" };
            Vector3 u0 = a.ToUnity(), u1 = b.ToUnity(), up = Vector3.up * h, nn = Vector3.Cross((u1 - u0).normalized, Vector3.up);
            mesh.SetVertices(new[] { u0, u1, u1 + up, u0 + up, u0, u1, u1 + up, u0 + up });
            mesh.SetNormals(new[] { nn, nn, nn, nn, -nn, -nn, -nn, -nn });
            float ku = len / 0.9f, kv = h / 0.9f;
            mesh.SetUVs(0, new[] { new Vector2(0, 0), new Vector2(ku, 0), new Vector2(ku, kv), new Vector2(0, kv), new Vector2(0, 0), new Vector2(ku, 0), new Vector2(ku, kv), new Vector2(0, kv) });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3, 4, 6, 5, 4, 7, 6 }, 0);
            mesh.RecalculateTangents();
            var o = new GameObject("links");
            o.transform.SetParent(t, false);
            o.AddComponent<MeshFilter>().sharedMesh = mesh;
            o.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        /// <summary>The walls round the lot (their inner face is the old fence's), and what looks over them. False without the packs.</summary>
        public static bool Edge(Transform t)
        {
            if (!Dress.Has("kit/concrete_panel"))
                return false;
            const float W = 0.42f, H = 3.0f, O = 0.08f;   // (O: how far out the middle of a panel stands)
            float x0 = Y.X0 - O, x1 = Y.X1 + O, z0 = Y.Z0 - O, z1 = Y.Z1 + O;
            Row(t, "kit/concrete_panel", new Vec3(x0, 0, z0), new Vec3(x0, 0, z1), 4f, H, W);
            Row(t, "kit/concrete_panel", new Vec3(x0, 0, z0), new Vec3(12, 0, z0), 4f, H, W);
            Links(t, new Vec3(12, 0, z0), new Vec3(x1, 0, z0), 3.6f);
            Links(t, new Vec3(x1, 0, z0), new Vec3(x1, 0, -4), 3.6f);
            Row(t, "kit/concrete_panel", new Vec3(x1, 0, 20), new Vec3(x1, 0, z1), 4f, H, W);
            Row(t, "kit/concrete_panel", new Vec3(x0, 0, z1), new Vec3(-4, 0, z1), 4f, H, W);
            Links(t, new Vec3(-4, 0, z1), new Vec3(8, 0, z1), 3.4f);
            Row(t, "kit/concrete_panel", new Vec3(8, 0, z1), new Vec3(x1, 0, z1), 4f, H, W);
            // containers behind the bowling lane
            for (int i = 0; i < 3; i++)
                World.Model(t, "kit/container", new Vec3(Y.X1 + 1.55f, 0, i * 8f), new Vec3(8, 3, 3), 90.0, true);
            World.Model(t, "kit/container", new Vec3(Y.X1 + 1.7f, 3f, 5.5f), new Vec3(8, 3, 3), 93.0, true);
            // the street side: a gate you can see the street through
            foreach (var (m, x, z, yaw) in new[] { ("kart/car/sedan", -6.5f, 33.4f, 90.0), ("kart/car/taxi", 1.2f, 33.5f, 90.0), ("kart/car/truck", 9.5f, 33.6f, 90.0), ("kart/car/suv", 4f, 40f, -90.0), ("kit/police_bike", -1.9f, 30.2f, 20.0) })
                World.Model(t, m, new Vec3(x, 0, z), default, yaw);
            World.Model(t, "kart/street_lamp", new Vec3(-4.6f, 0, 31f), new Vec3(0, 7.5f, 0), 90.0);
            World.Model(t, "kart/street_lamp", new Vec3(22f, 0, 31f), new Vec3(0, 7.5f, 0), 90.0);
            // tin halls, a chimney, tanks
            World.Model(t, "kit/hangar_b", new Vec3(-45, 0, -4), default, 90.0);
            World.Model(t, "kit/hangar", new Vec3(-50, 0, 20), default, 0.0);
            World.Model(t, "kit/pipe", new Vec3(-60, 0, -20), new Vec3(0, 24, 0), 0.0);
            World.Model(t, "kit/oil_tank", new Vec3(46, 0, -12), default, 0.0);
            World.Model(t, "kit/oil_tank", new Vec3(52, 0, 0), new Vec3(0, 8, 0), 40.0);
            World.Model(t, "kit/hangar", new Vec3(56, 0, 20), default, 90.0);
            World.Model(t, "kit/shed", new Vec3(-24, 0, -30), default, 0.0);
            World.Model(t, "kit/hangar_b", new Vec3(38, 0, -38), default, 0.0);
            // the town, far off: some of it still at work, the rest a shape in the haze
            foreach (var (m, x, z, h, yaw) in new[] { ("kart/skyline_low", 20f, -150f, 40f, 0.0), ("kart/skyline_slim", 88f, -128f, 60f, -20.0), ("kart/skyline_low", 150f, 20f, 36f, -90.0), ("kart/skyline_slim", 128f, 60f, 48f, -90.0),
                ("kart/skyline_a", 50f, 150f, 50f, 180.0), ("kart/skyline_low", -90f, -120f, 28f, 30.0) })
                World.Model(t, m, new Vec3(x, -1, z), new Vec3(0, h, 0), yaw);
            var lit = new MeshBits();
            var rnd = new System.Random(41);
            foreach (var (x, z, w, h) in new[] { (38f, -112f, 17f, 25f), (-52f, -108f, 15f, 21f), (118f, -26f, 16f, 26f), (-16f, 116f, 16f, 24f), (62f, -104f, 13f, 17f), (112f, 6f, 14f, 18f) })
            {
                // an old block of flats, dark, somebody still up here and there
                World.Box(t, new Vec3(w, h, w), new Vec3(x, h * 0.5f - 1f, z), new Rgba(0.13f, 0.12f, 0.16f), default, false);
                World.Box(t, new Vec3(w * 0.3f, 2.4f, w * 0.3f), new Vec3(x + w * 0.2f, h + 0.2f, z), new Rgba(0.1f, 0.1f, 0.13f), default, false);
                bool ns = Mathf.Abs(z) > Mathf.Abs(x);
                float face = ns ? z - Mathf.Sign(z) * (w * 0.5f + 0.05f) : x - Mathf.Sign(x) * (w * 0.5f + 0.05f);
                for (float y = 2f; y < h - 3f; y += 2.6f)
                    for (float u = -w * 0.5f + 1.4f; u < w * 0.5f - 1f; u += 2.1f)
                        if (rnd.NextDouble() < 0.16)
                            lit.Pane(new Vec3(ns ? x + u : face, y, ns ? face : z + u).ToUnity(), ns ? new Vector3(0.55f, 0.7f, 0.03f) : new Vector3(0.03f, 0.7f, 0.55f));
            }
            lit.Done(t, "windows", Mats.Unlit(new Color(1.0f, 0.66f, 0.3f, 1f), "yard_window"));
            return true;
        }

        // ------------------------------------------------------------------ the roadhouse

        /// <summary>The roadhouse behind the old facade's wall (16 x 6 x 1 m, its front at z -18; it stays the collider). False without the packs.</summary>
        public static bool House(Transform t)
        {
            var hall = World.Model(t, "kit/hangar", new Vec3(0, 0, -24.6f), new Vec3(17.2f, 0, 0), 0.0);
            if (hall == null)
                return false;
            var s = new SignKit(t, 1223);
            var south = new Vec3(0, 0, 1).ToUnity();
            Vector3 At(float x, float y, float z) => new Vec3(x, y, z).ToUnity();
            // two lit windows with their awnings, the door between them under a canopy of bulbs
            s.ShopFront(SignKit.Shops[2], At(-4.9f, 0, -18.92f), south, 5.9f, true, 7);
            s.ShopFront(SignKit.Shops[7], At(4.9f, 0, -18.92f), south, 5.9f, true, 1);
            s.Marquee(At(0, 3.05f, -18.4f), south, 3.6f, new Color(0.32f, 0.05f, 0.06f), "cocktail");
            var dark = new Rgba(0.1f, 0.08f, 0.09f);
            World.Box(t, new Vec3(4.1f, 5.4f, 0.5f), new Vec3(0, 2.7f, -18.3f), dark, default, false);
            var red = new Rgba(0.34f, 0.05f, 0.05f);
            foreach (float x in new[] { -0.62f, 0.62f })
            {
                World.Box(t, new Vec3(1.18f, 2.5f, 0.1f), new Vec3(x, 1.27f, -17.98f), red, default, false);
                Lights.Glow(t, new Vec3(0.42f, 0.62f, 0.03f), new Vec3(x, 1.75f, -17.92f), new Rgba(1f, 0.62f, 0.25f), 0.0, 1.6);
                World.Box(t, new Vec3(0.05f, 0.6f, 0.07f), new Vec3(x * 0.2f, 1.15f, -17.9f), new Rgba(0.75f, 0.55f, 0.25f), default, false);
            }
            // the name in tubes on a frame along the eaves
            var iron = new Rgba(0.09f, 0.09f, 0.11f);
            foreach (float y in new[] { 5.55f, 6.75f })
                World.Box(t, new Vec3(14.2f, 0.09f, 0.09f), new Vec3(0, y, -17.95f), iron, default, false);
            foreach (float x in new[] { -7f, -3.5f, 0f, 3.5f, 7f })
                World.Box(t, new Vec3(0.09f, 2.3f, 0.09f), new Vec3(x, 5.85f, -17.98f), iron, default, false);
            float h = 13f / NeonTubes.Word("SMUCKODOME", 'y').Width;
            s.Name("SMUCKODOME", 'y', At(0, 6.15f, -17.9f), south, h, false);
            s.Name("SMUCK HAPPENS", 'p', At(0, 4.85f, -17.98f), south, 3.7f / NeonTubes.Word("SMUCK HAPPENS", 'p').Width, false);
            s.Rooftop("skull", At(-5.8f, 6.3f, -20f), south, 2.6f);
            s.Rooftop("dice", At(6.2f, 6.3f, -20f), south, 2.2f);
            s.Billboard("bb_tequila", At(24f, 0, -27f), south, 11f, 5f);
            s.Billboard("bb_skull", At(-40f, 0, 9f), new Vec3(1, 0, 0.15f).ToUnity().normalized, 9f, 4.5f);
            return true;
        }

        // ------------------------------------------------------------------ trees, bulbs on wires, lamps

        static readonly string[] TreeModels = { "yard/tree_a", "yard/tree_c", "yard/tree_b", "yard/tree_d", "yard/tree_a" };

        /// <summary>The i-th tree over its trunk's collider (7.5 m, as Godot's). Null without the pack.</summary>
        public static GameObject? Tree(Transform t, int i, Vec3 at)
            => World.Model(t, TreeModels[i % TreeModels.Length], at, new Vec3(0, 7.5f, 0), Mathf.Abs(at.X * 37f + at.Z * 91f) % 360f);

        /// <summary>Weeds along the walls and round the trees.</summary>
        public static void Weeds(Transform t)
        {
            var rnd = new System.Random(77);
            float R(float a, float b) => a + (b - a) * (float)rnd.NextDouble();
            var kinds = new[] { "yard/weeds_a", "yard/weeds_b", "yard/weeds_c", "yard/bush_a" };
            for (int i = 0; i < 46; i++)
            {
                int side = rnd.Next(4);
                float u = R(0f, 1f), off = R(0.25f, 0.8f);
                var p = side switch
                {
                    0 => new Vec3(Y.X0 + off, 0, Mathf.Lerp(Y.Z0, Y.Z1, u)), 1 => new Vec3(Y.X1 - off, 0, Mathf.Lerp(Y.Z0, Y.Z1, u)),
                    2 => new Vec3(Mathf.Lerp(Y.X0, Y.X1, u), 0, Y.Z0 + off), _ => new Vec3(Mathf.Lerp(Y.X0, Y.X1, u), 0, Y.Z1 - off),
                };
                string k = kinds[rnd.Next(10) switch { < 4 => 0, < 7 => 1, < 9 => 2, _ => 3 }];
                World.Model(t, k, p, new Vec3(0, R(0.35f, 0.7f), 0), R(0f, 360f));
            }
        }

        /// <summary>Bulbs on wires over the lot, from the roadhouse to poles behind the walls, and the lamps that light it.</summary>
        public static void Bulbs(Transform t)
        {
            var wire = new MeshBits();
            var bulbs = new MeshBits();
            Vec3 hl = new Vec3(-7.6f, 6.9f, -18f), hr = new Vec3(7.6f, 6.9f, -18f);
            var poles = new[] { new Vec3(-32.7f, 7.4f, -5), new Vec3(-32.7f, 7.4f, 17), new Vec3(32.6f, 7.4f, -5), new Vec3(32.6f, 7.4f, 21), new Vec3(-7, 7.4f, 28.8f), new Vec3(12, 7.4f, 28.8f) };
            foreach (var p in poles)
                World.Cyl(t, 0.1, 7.6, new Vec3(p.X, 3.8f, p.Z), new Rgba(0.2f, 0.17f, 0.15f), default, false);
            foreach (var (a, b, sag) in new[] { (hl, poles[0], 1.2f), (hl, poles[4], 1.6f), (hr, poles[2], 1.2f), (hr, poles[5], 1.6f), (poles[1], poles[4], 1.0f), (poles[5], poles[3], 1.0f), (poles[0], poles[5], 1.5f), (poles[4], poles[2], 1.5f) })
            {
                float len = Vec3.Distance(a, b);
                int n = Mathf.RoundToInt(len / 0.75f);
                Vector3 P(float u) => (Vec3.Lerp(a, b, u) - new Vec3(0, sag * 4f * u * (1f - u), 0)).ToUnity();
                for (int i = 0; i < n; i++)
                {
                    wire.Bar(P(i / (float)n), P((i + 1f) / n), 0.018f);
                    if (i % 2 == 1)
                    {
                        var q = P(i / (float)n);
                        wire.Bar(q, q - Vector3.up * 0.12f, 0.035f);
                        bulbs.Ball(q - Vector3.up * 0.19f, 0.075f);
                    }
                }
            }
            wire.Done(t, "wires", Mats.Lit(new Color(0.05f, 0.05f, 0.06f), "yard_wire"));
            bulbs.Done(t, "bulbs", Mats.Unlit(new Color(3.0f, 1.9f, 0.85f, 1f), "yard_bulb"));
            var warm = new Rgba(1f, 0.72f, 0.42f);
            Lights.Omni(t, new Vec3(0, 3.4f, -14.8f), new Rgba(1f, 0.6f, 0.32f), 15.0, 9.0);    // under the canopy
            Lights.Omni(t, new Vec3(0f, 4.4f, 8.5f), warm, 17.0, 17.0);                           // where people arrive: on their faces, and on their backs from the camera
            Lights.Omni(t, new Vec3(-7f, 4.8f, -4f), warm, 16.0, 12.0);                           // the mirror, the pool, faces turned to the house
            Lights.Omni(t, new Vec3(9f, 5.2f, 3f), warm, 17.0, 10.0);                             // the rack, the trampoline
            Lights.Omni(t, new Vec3(-23f, 5.6f, -9f), warm, 16.0, 9.0);                           // the throw games
            Lights.Omni(t, new Vec3(3f, 5.6f, 23f), new Rgba(1f, 0.55f, 0.25f), 18.0, 10.0);      // the street lamp by the gate
            Lights.Omni(t, new Vec3(23f, 5.8f, -8f), new Rgba(0.8f, 0.88f, 1f), 16.0, 9.0);       // the court's floodlight
        }

        /// <summary>Many small parts in one mesh.</summary>
        sealed class MeshBits
        {
            readonly List<Vector3> _v = new List<Vector3>(), _n = new List<Vector3>();
            readonly List<int> _t = new List<int>();

            /// <summary>A three-sided bar.</summary>
            public void Bar(Vector3 a, Vector3 b, float r)
            {
                var q = Quaternion.LookRotation(b - a, Mathf.Abs((b - a).normalized.y) > 0.9f ? Vector3.right : Vector3.up);
                int o = _v.Count;
                for (int e = 0; e < 2; e++)
                    for (int k = 0; k < 3; k++)
                    {
                        var d = q * new Vector3(Mathf.Cos(k * 2.0944f), Mathf.Sin(k * 2.0944f), 0);
                        _v.Add((e == 0 ? a : b) + d * r);
                        _n.Add(d);
                    }
                for (int k = 0; k < 3; k++)
                {
                    int c = (k + 1) % 3;
                    _t.AddRange(new[] { o + k, o + c, o + 3 + k, o + c, o + 3 + c, o + 3 + k });
                }
            }

            /// <summary>A thin box (half sizes).</summary>
            public void Pane(Vector3 c, Vector3 e)
            {
                for (int ax = 0; ax < 3; ax++)
                    for (int sg = -1; sg <= 1; sg += 2)
                    {
                        Vector3 n = Vector3.zero, u = Vector3.zero, v = Vector3.zero;
                        n[ax] = sg;
                        u[(ax + 1) % 3] = e[(ax + 1) % 3];
                        v[(ax + 2) % 3] = e[(ax + 2) % 3] * sg;
                        int o = _v.Count;
                        var m = c + n * e[ax];
                        _v.AddRange(new[] { m - u - v, m - u + v, m + u + v, m + u - v });
                        _n.AddRange(new[] { n, n, n, n });
                        _t.AddRange(new[] { o, o + 2, o + 1, o, o + 3, o + 2 });
                    }
            }

            /// <summary>A small eight-cornered ball.</summary>
            public void Ball(Vector3 c, float r)
            {
                int o = _v.Count;
                _v.Add(c + Vector3.up * r); _n.Add(Vector3.up);
                _v.Add(c - Vector3.up * r * 1.3f); _n.Add(Vector3.down);
                for (int k = 0; k < 6; k++)
                {
                    var d = new Vector3(Mathf.Cos(k * 1.0472f), 0, Mathf.Sin(k * 1.0472f));
                    _v.Add(c + d * r);
                    _n.Add(d);
                }
                for (int k = 0; k < 6; k++)
                {
                    int a = o + 2 + k, b = o + 2 + (k + 1) % 6;
                    _t.AddRange(new[] { o, b, a, o + 1, a, b });
                }
            }

            public void Done(Transform t, string name, Material m)
            {
                var mesh = new Mesh { name = "yard " + name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.SetVertices(_v);
                mesh.SetNormals(_n);
                mesh.SetTriangles(_t, 0);
                var g = new GameObject(name);
                g.transform.SetParent(t, false);
                g.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = g.AddComponent<MeshRenderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
    }
}
