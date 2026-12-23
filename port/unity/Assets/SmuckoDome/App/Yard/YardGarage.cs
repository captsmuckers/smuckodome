using System;
using System.Collections.Generic;
using SmuckoDome.Game.World;
using SmuckoDome.Game.World.Signs;
using UnityEngine;
using F = SmuckoDome.App.Yard.YardKit.Finish;
using Random = System.Random;

namespace SmuckoDome.App.Yard
{
    /// <summary>
    /// How the garage and the kart track look (drawing peers only, no colliders: those are YardLayout's boxes, as they always were): an open
    /// workshop of rusty tin on wooden posts with lamps, a bench, shelves and tyres; in front of it worn asphalt with rubber and paint on
    /// it round an island of old tyres. Unity space about the garage's / the track's middle, on the ground; the garage opens to +Z.
    /// </summary>
    static class YardGarage
    {
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Vector2 R(float r, float y) => new Vector2(r, y);
        static readonly float[] Sides = { -1f, 1f };

        /// <summary>The walls' outer faces (half the width, back, front) and the roof's height at the back and at the front edge.</summary>
        const float HW = 7.73f, Back = -3.23f, Front = 3.0f, RoofBack = 3.04f, RoofFront = 3.55f, RoofZ0 = -3.5f, RoofZ1 = 3.45f, RoofX = 8.0f;
        static float RoofY(float z) => Mathf.LerpUnclamped(RoofBack, RoofFront, (z - RoofZ0) / (RoofZ1 - RoofZ0));

        /// <summary>How far a camera may stand from `from` along `dir` (unit), at most `len`, without the roof between them: it has no collider
        /// (whoever hangs on balloons floats through it), so the camera's own feeler went through it and looked at the tin from above, the driver
        /// somewhere underneath (2026-12-23). About the garage's middle.</summary>
        public static float UnderRoof(Vector3 from, Vector3 dir, float len)
        {
            const float Clear = 0.3f;
            float gap = RoofY(from.z) - Clear - from.y, slope = dir.y - dir.z * (RoofFront - RoofBack) / (RoofZ1 - RoofZ0);
            if (gap < 0f || slope < 1e-4f)
                return len;   // (over it already, or looking up from below)
            float d = gap / slope;
            var at = from + dir * d;
            return d < len && Mathf.Abs(at.x) < RoofX && at.z > RoofZ0 && at.z < RoofZ1 ? d : len;
        }

        static readonly Dictionary<string, Material> _mats = new Dictionary<string, Material>();
        static readonly Dictionary<string, Mesh> _meshes = new Dictionary<string, Mesh>();

        static Material Sheet(string tex, Color c, float smooth, float metal, bool clear = false)
        {
            string key = tex + c;
            if (_mats.TryGetValue(key, out var m) && m != null)
                return m;
            m = Mats.Lit(clear ? new Color(c.r, c.g, c.b, 0.999f) : c, "yard " + tex);
            m.SetTexture("_BaseMap", Resources.Load<Texture2D>("Yard/garage_" + tex));
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            return _mats[key] = m;
        }


        // ------------------------------------------------------------------ the building

        public static void Building(Transform t)
        {
            Walls(t);
            YardKit.Make("garage", t, "garage frame", Frame);
            YardKit.Make("garage things", t, "garage things", Things);
            var bulbs = new List<Vector3>();
            for (int i = 0; i < 22; i++)   // (one is missing)
                if (i != 15)
                    bulbs.Add(Wire((i + 0.5f) / 22f) - V(0, 0.07f, 0));
            YardVehicles.Glow(t, "garage string", bulbs, 0.034f, 1.35f);
            var shades = new List<Vector3>();
            foreach (var l in Lamps)
                shades.Add(l + V(0, -0.02f, 0));
            YardVehicles.Glow(t, "garage lamps", shades, 0.075f, 1.1f);
            foreach (var at in Lamps)
            {
                var o = new GameObject("garage light");
                o.transform.SetParent(t, false);
                o.transform.localPosition = at + V(0, -0.12f, 0.55f);   // (a little to the front: what one sees from outside is lit)
                var l = o.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1f, 0.74f, 0.45f);
                l.intensity = 14f;
                l.range = 8f;
                l.shadows = LightShadows.None;
            }
            // on the outside wall, over the bathtub and the hot tub: they stand in the darkest corner of the lot
            var side = new System.Numerics.Vector3(HW + 0.75f, 2.6f, -0.9f);
            YardVehicles.Glow(t, "garage side lamp", new[] { V(HW + 0.34f, 2.52f, 0.9f) }, 0.07f, 1.1f);
            Lights.Omni(t, side, new SmuckoDome.Core.Gd.Rgba(1f, 0.74f, 0.45f), 10.0, 14.0);
            // what somebody has carried here (free models; nothing without them)
            Models.Place(t, "yard/boombox", V(-3.55f, 0.95f, Back + 0.45f), Quaternion.Euler(0, 12f, 0), V(0, 0.27f, 0), false);
            Models.Place(t, "yard/propane", V(7.18f, 0.04f, 0.5f), Quaternion.Euler(0, -70f, 0), V(0, 0.62f, 0), false);
            Models.Place(t, "yard/plastic_chair", V(0.95f, 0.04f, Back + 1.05f), Quaternion.Euler(0, 24f, 0), V(0, 0.84f, 0), false);
            Models.Place(t, "yard/beer_crate_b", V(1.5f, 0.04f, Back + 1.15f), Quaternion.Euler(0, -8f, 0), V(0, 0.28f, 0), false);
            Marks("garage floor", t, 0.05f, m =>
            {
                for (int i = -5; i <= 5; i++)   // between the bays
                    m.Strip(1, 0.09f, 0f, false, V(i, 0, -2.2f), V(i, 0, 2.6f));
                foreach (float x in new[] { -6f, -4f, -2f, 0f, 2f, 6f })
                    foreach (float s in Sides)
                        m.Strip(0, 0.15f, 0.002f, false, V(x + s * 0.5f, 0, -0.9f), V(x + s * 0.5f, 0, 1.2f), V(x + s * 0.5f + 0.05f * x * 0.2f, 0, 3.4f));
                m.Strip(2, 0.7f, 0.001f, false, V(-7.2f, 0, 1.6f), V(-3.5f, 0, 0.6f), V(0.2f, 0, 1.4f), V(3.2f, 0, -0.3f));
            });
            Sign(t);
        }

        static readonly Vector3[] Lamps = { V(-5f, 2.42f, 0.2f), V(-1f, 2.42f, 0.2f), V(4f, 2.42f, 0.2f) };

        /// <summary>The wire the bulbs hang on, along the front edge: 0..1, three bows.</summary>
        static Vector3 Wire(float u)
        {
            float w = u * 3f, f = w - Mathf.Floor(w);
            return V(Mathf.Lerp(-7.6f, 7.6f, u), RoofFront - 0.16f - 0.24f * 4f * f * (1f - f), RoofZ1 + 0.03f);
        }

        /// <summary>Corrugated sheets, a metre wide, each hung a little its own way, some redder: a mesh for the walls and one for the roof, seen from both sides.</summary>
        static void Walls(Transform t)
        {
            foreach (string which in new[] { "tin", "zinc" })
            {
                if (!_meshes.TryGetValue(which, out var mesh) || mesh == null)
                    _meshes[which] = mesh = Sheets(which == "zinc");
                YardKit.Show(mesh, Sheet(which, Color.white, 0.36f, 0.12f), t, "garage " + which);
            }
        }

        static Mesh Sheets(bool roof)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var tr = new List<int>();
            var rnd = new Random(7);
            float J(float a) => ((float)rnd.NextDouble() * 2f - 1f) * a;
            // from corner o along `along` (its length), up `up`; pushed along `nn` in waves
            void Panel(Vector3 o, Vector3 along, Vector3 up, Vector3 nn)
            {
                const float Wave = 0.13f, Deep = 0.017f;
                int cols = Mathf.RoundToInt(along.magnitude / Wave * 4f);
                var u0 = new Vector2(rnd.Next(4) * 0.25f + 0.004f, (float)rnd.NextDouble() * 0.3f);
                float len = up.magnitude;
                foreach (float s in Sides)
                {
                    for (int i = 0; i <= cols; i++)
                    {
                        float w = i * Mathf.PI * 0.5f;
                        var p = o + along * (i / (float)cols) + nn * (Mathf.Sin(w) * Deep);
                        var nr = (nn - along.normalized * (Mathf.Cos(w) * Deep * Mathf.PI * 2f / Wave)).normalized * s;
                        for (int k = 0; k < 2; k++)
                        {
                            v.Add(p + up * k);
                            n.Add(nr);
                            uv.Add(u0 + new Vector2(i / (float)cols * 0.242f, k * len / 3.1f));
                        }
                        if (i == 0)
                            continue;
                        int q = v.Count - 4;
                        bool ok = Vector3.Dot(Vector3.Cross(v[q + 1] - v[q], v[q + 3] - v[q]), nn * s) > 0f;
                        tr.AddRange(ok ? new[] { q, q + 1, q + 3, q, q + 3, q + 2 } : new[] { q, q + 3, q + 1, q, q + 2, q + 3 });
                    }
                }
            }
            const int NB = 14;
            float bw = HW * 2f / NB;
            for (int i = 0; i < NB && !roof; i++)   // the back
                Panel(V(-HW + i * bw - 0.05f, J(0.03f) - 0.02f, Back + (i % 2) * 0.012f), V(bw + 0.1f, 0, 0), V(J(0.02f), RoofBack - 0.03f + J(0.03f), 0), Vector3.back);
            foreach (float s in Sides)
                for (int i = 0; i < 6 && !roof; i++)
                {
                    float sw = (Front - Back) / 6f, z = Back + i * sw;
                    Panel(V(s * (HW - (i % 2) * 0.012f), J(0.03f) - 0.02f, z - 0.05f), V(0, 0, sw + 0.1f), V(0, RoofY(z) - 0.02f + J(0.03f), J(0.02f)), V(s, 0, 0));
                }
            const int NR = 15;
            float rw = RoofX * 2f / NR;
            var slope = V(0, RoofFront - RoofBack, RoofZ1 - RoofZ0);
            for (int i = 0; i < NR && roof; i++)
                Panel(V(-RoofX + i * rw - 0.05f, RoofBack + 0.03f + (i % 2) * 0.012f, RoofZ0 + J(0.08f)), V(rw + 0.1f, 0, 0), slope * (1f + J(0.012f)), Vector3.up);
            var mesh = new Mesh { name = roof ? "yard garage roof" : "yard garage walls" };
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tr, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static void Frame(YardKit k)
        {
            float tilt = Mathf.Atan2(RoofFront - RoofBack, RoofZ1 - RoofZ0) * Mathf.Rad2Deg;
            // posts along the back and sides, rails between them
            for (int i = 0; i <= 6; i++)
                k.Box(F.DarkWood, V(-7.5f + i * 2.5f, 1.5f, Back + 0.12f), V(0.12f, 3.0f, 0.1f));
            foreach (float y in new[] { 0.5f, 1.55f, 2.75f })
            {
                k.Box(F.Wood, V(0, y, Back + 0.07f), V(15.2f, 0.1f, 0.045f));
                foreach (float s in Sides)
                    k.Box(F.Wood, V(s * (HW - 0.06f), y, -0.1f), V(0.045f, 0.1f, 6.1f));
            }
            foreach (float s in Sides)
            {
                foreach (float z in new[] { -1.0f, 1.0f })
                    k.Box(F.DarkWood, V(s * (HW - 0.11f), RoofY(z) * 0.5f - 0.05f, z), V(0.1f, RoofY(z) - 0.1f, 0.12f));
                k.Box(F.DarkWood, V(s * (HW - 0.06f), RoofY(Front) * 0.5f - 0.02f, Front), V(0.22f, RoofY(Front), 0.22f));
                k.Box(F.Yellow, V(s * (HW - 0.06f), 0.55f, Front), V(0.235f, 0.9f, 0.235f));
                k.Box(F.Rust, V(s * (HW - 0.55f), RoofY(Front) - 0.5f, Front), V(1.2f, 0.09f, 0.09f), Quaternion.Euler(0, 0, s * -42f));
            }
            // under the roof
            k.Box(F.DarkWood, V(0, RoofY(Front) - 0.13f, Front), V(15.7f, 0.22f, 0.14f));
            for (int i = 0; i <= 8; i++)
                k.Box(F.Wood, V(-7.4f + i * 1.85f, RoofY(-0.02f) - 0.06f, -0.02f), V(0.07f, 0.12f, 6.85f), Quaternion.Euler(-tilt, 0, 0));
            foreach (float z in new[] { -2.2f, -0.1f, 1.9f })
                k.Box(F.DarkWood, V(0, RoofY(z) - 0.17f, z), V(15.5f, 0.07f, 0.09f));
            k.Box(F.Rust, V(0, RoofFront + 0.0f, RoofZ1), V(RoofX * 2f, 0.11f, 0.03f));
            // what keeps the tin on in a wind
            foreach (var (x, z) in new[] { (-6.3f, -1.4f), (-3.1f, 1.3f), (0.9f, -1.9f), (4.2f, 0.7f), (6.6f, -1.7f) })
            {
                k.At = Matrix4x4.TRS(V(x, RoofY(z) + 0.14f, z), Quaternion.Euler(-tilt, x * 30f, 0), Vector3.one);
                Tyre(k, 0.32f, 0.2f, 12);
            }
            k.At = Matrix4x4.identity;
            // the lamps on their wires, the string along the front
            foreach (var l in Lamps)
            {
                k.Rod(F.Rubber, l + V(0, 0.2f, 0), V(l.x, RoofY(l.z) - 0.1f, l.z), 0.008f, 5);
                k.Turn(F.Green, l, Quaternion.identity, 18, false, R(0.235f, -0.03f), R(0.24f, -0.02f), R(0.20f, 0.06f), R(0.07f, 0.13f), R(0.05f, 0.21f), R(0, 0.22f));
                k.Turn(F.Cream, l, Quaternion.identity, 18, false, R(0.05f, 0.12f), R(0.19f, 0.05f), R(0.232f, -0.028f));
            }
            // the one on the outside wall
            k.Tube(F.Rust, 0.018f, 7, false, YardKit.Bend(4, V(HW, 2.62f, 0.9f), V(HW + 0.2f, 2.86f, 0.9f), V(HW + 0.34f, 2.80f, 0.9f), V(HW + 0.34f, 2.66f, 0.9f)));
            k.Turn(F.Green, V(HW + 0.34f, 2.54f, 0.9f), Quaternion.identity, 16, false, R(0.19f, -0.03f), R(0.195f, -0.02f), R(0.16f, 0.05f), R(0.05f, 0.1f), R(0.04f, 0.15f), R(0, 0.15f));
            k.Turn(F.Cream, V(HW + 0.34f, 2.54f, 0.9f), Quaternion.identity, 16, false, R(0.04f, 0.09f), R(0.15f, 0.04f), R(0.188f, -0.028f));
            var wire = new Vector3[37];
            for (int i = 0; i < 37; i++)
                wire[i] = Wire(Mathf.Min(i / 36f, 0.9999f));
            k.Tube(F.Rubber, 0.007f, 4, false, wire);
            for (int i = 0; i < 22; i++)
                k.Rod(F.Vinyl, Wire((i + 0.5f) / 22f) - V(0, 0.035f, 0), Wire((i + 0.5f) / 22f), 0.017f, 6);
        }

        /// <summary>An old tyre lying down, few sides (there are hundreds).</summary>
        static void Tyre(YardKit k, float r, float h, int seg, F f = F.Rubber)
            => k.Turn(f, Vector3.zero, Quaternion.identity, seg, true, R(r * 0.56f, -h * 0.34f), R(r * 0.82f, -h * 0.5f), R(r, -h * 0.26f), R(r, h * 0.26f), R(r * 0.82f, h * 0.5f), R(r * 0.56f, h * 0.34f));

        static void Things(YardKit k)
        {
            var rnd = new Random(12);
            float J(float a) => ((float)rnd.NextDouble() * 2f - 1f) * a;
            float zb = Back + 0.18f;   // the wall's inside

            // the bench behind the karts
            for (int i = 0; i < 3; i++)
                k.Box(F.Wood, V(-4.6f, 0.92f, zb + 0.12f + i * 0.19f), V(4.6f, 0.06f, 0.18f));
            foreach (float x in new[] { -6.75f, -4.6f, -2.45f })
                foreach (float z in new[] { 0.1f, 0.48f })
                    k.Box(F.DarkWood, V(x, 0.45f, zb + z), V(0.1f, 0.88f, 0.09f));
            k.Box(F.DarkWood, V(-4.6f, 0.3f, zb + 0.29f), V(4.4f, 0.04f, 0.5f));
            k.Box(F.Red, V(-6.1f, 1.09f, zb + 0.26f), V(0.62f, 0.26f, 0.3f), null, 0.02f);   // the tool box
            k.Tube(F.Steel, 0.012f, 6, false, V(-6.3f, 1.22f, zb + 0.26f), V(-6.25f, 1.31f, zb + 0.26f), V(-5.95f, 1.31f, zb + 0.26f), V(-5.9f, 1.22f, zb + 0.26f));
            for (int i = 0; i < 2; i++)
                k.Box(F.Steel, V(-6.1f, 1.04f + i * 0.1f, zb + 0.415f), V(0.56f, 0.012f, 0.012f), null, 0.003f);
            k.Box(F.Blue, V(-2.75f, 1.02f, zb + 0.48f), V(0.16f, 0.14f, 0.3f), null, 0.02f);   // the vice
            k.Box(F.Steel, V(-2.75f, 1.12f, zb + 0.62f), V(0.2f, 0.1f, 0.06f));
            k.Box(F.Steel, V(-2.75f, 1.12f, zb + 0.53f), V(0.2f, 0.1f, 0.06f));
            k.Rod(F.Steel, V(-2.87f, 1.04f, zb + 0.70f), V(-2.63f, 1.04f, zb + 0.70f), 0.01f, 6);
            // an engine in bits
            k.Box(F.Rust, V(-4.5f, 1.09f, zb + 0.28f), V(0.42f, 0.28f, 0.32f), null, 0.03f);
            for (int i = 0; i < 4; i++)
                k.Turn(F.Steel, V(-4.65f + i * 0.1f, 1.22f, zb + 0.28f), Quaternion.identity, 10, false, R(0.036f, 0), R(0.036f, 0.12f), R(0.03f, 0.125f), R(0, 0.125f));
            k.Turn(F.Steel, V(-4.24f, 1.08f, zb + 0.28f), Quaternion.Euler(0, 0, -90), 16, false, R(0.12f, 0), R(0.13f, 0.01f), R(0.13f, 0.04f), R(0.05f, 0.05f), R(0, 0.05f));
            for (int i = 0; i < 9; i++)
            {
                float x = -5.55f + i * 0.13f + (i > 4 ? 1.6f : 0f);
                Can(k, V(x, 0.95f, zb + 0.18f + J(0.1f)), i);
            }
            // tools on the wall over it
            k.Box(F.DarkWood, V(-4.6f, 1.95f, zb + 0.0f), V(3.6f, 0.95f, 0.03f));
            for (int i = 0; i < 7; i++)   // spanners, small to big
            {
                float x = -6.1f + i * 0.15f, l = 0.22f + i * 0.035f;
                k.Box(F.Chrome, V(x, 2.2f - l * 0.5f, zb + 0.03f), V(0.022f + i * 0.002f, l, 0.012f), Quaternion.Euler(0, 0, J(3f)), 0.003f);
                foreach (float e in Sides)
                    k.Turn(F.Chrome, V(x, 2.2f - l * 0.5f + e * l * 0.5f, zb + 0.03f), Quaternion.Euler(90, 0, 0), 8, true, R(0.013f, -0.007f), R(0.03f + i * 0.002f, -0.007f), R(0.03f + i * 0.002f, 0.007f), R(0.013f, 0.007f));
            }
            for (int i = 0; i < 3; i++)   // hammers
            {
                float x = -4.85f + i * 0.26f;
                k.Rod(F.Wood, V(x, 1.72f, zb + 0.04f), V(x, 2.2f, zb + 0.04f), 0.014f, 7);
                k.Box(i == 1 ? F.Rust : F.Steel, V(x, 2.2f, zb + 0.04f), V(0.15f + i * 0.02f, 0.05f, 0.05f));
            }
            k.Box(F.Steel, V(-3.75f, 2.1f, zb + 0.03f), V(0.52f, 0.13f, 0.006f), Quaternion.Euler(0, 0, -8), 0.002f, new Vector2(1f, 1f));   // a saw
            k.Box(F.Red, V(-3.44f, 2.06f, zb + 0.035f), V(0.12f, 0.15f, 0.025f), Quaternion.Euler(0, 0, -8), 0.01f);
            for (int i = 0; i < 5; i++)
                k.Rod(i % 2 == 0 ? F.Red : F.Yellow, V(-4.15f + i * 0.1f, 1.62f, zb + 0.04f), V(-4.15f + i * 0.1f, 1.74f, zb + 0.04f), 0.014f, 7);
            k.Tube(F.Rust, 0.014f, 5, true, YardKit.Ring(V(-3.1f, 0, 0), 0.17f, 0.17f, 14, 2f).Turned(V(-3.1f, 0, 0), 1.95f, zb + 0.06f));

            // shelves on the right: oil, paint, a jerrycan, crates
            foreach (float x in new[] { 3.3f, 5.2f, 7.1f })
                foreach (float z in new[] { 0.04f, 0.42f })
                    k.Box(F.Steel, V(x, 1.1f, zb + z), V(0.045f, 2.2f, 0.045f));
            for (int s = 0; s < 4; s++)
                k.Box(F.Wood, V(5.2f, 0.25f + s * 0.6f, zb + 0.23f), V(3.95f, 0.035f, 0.44f));
            for (int s = 0; s < 4; s++)
            {
                float x = 3.5f, y = 0.27f + s * 0.6f;
                while (x < 6.85f)
                {
                    int w = rnd.Next(6);
                    float z = zb + 0.24f + J(0.05f);
                    if (w == 0)
                    {
                        YardVehicles.Crate(k, V(x + 0.24f, y + 0.12f, z), 0.44f, 0.24f, 0.32f);
                        x += 0.56f;
                    }
                    else if (w == 1)
                    {
                        var f = rnd.Next(2) == 0 ? F.Red : F.Green;   // a jerrycan
                        k.Box(f, V(x + 0.18f, y + 0.2f, z), V(0.33f, 0.4f, 0.15f), Quaternion.Euler(0, J(12f), 0), 0.03f);
                        k.Rod(f, V(x + 0.08f, y + 0.44f, z), V(x + 0.28f, y + 0.44f, z), 0.014f, 6);
                        foreach (float e in Sides)
                            k.Rod(f, V(x + 0.18f + e * 0.09f, y + 0.39f, z), V(x + 0.18f + e * 0.09f, y + 0.44f, z), 0.012f, 6);
                        x += 0.44f;
                    }
                    else if (w == 2)
                    {
                        k.Turn(F.Zinc, V(x + 0.15f, y, z), Quaternion.identity, 14, false, R(0.1f, 0), R(0.13f, 0.24f), R(0.138f, 0.245f), R(0.128f, 0.25f), R(0.1f, 0.03f), R(0, 0.03f));   // a bucket
                        x += 0.36f;
                    }
                    else
                    {
                        Can(k, V(x + 0.07f, y, z), rnd.Next(9));
                        x += 0.16f + 0.1f * (float)rnd.NextDouble();
                    }
                }
            }

            // the beer fridge between them
            k.Box(F.Cream, V(1.6f, 0.78f, zb + 0.33f), V(0.7f, 1.46f, 0.6f), null, 0.07f);
            k.Box(F.Cream, V(1.6f, 0.62f, zb + 0.655f), V(0.68f, 1.02f, 0.06f), null, 0.03f);
            k.Box(F.Cream, V(1.6f, 1.33f, zb + 0.655f), V(0.68f, 0.32f, 0.06f), null, 0.03f);
            foreach (float y in new[] { 0.95f, 1.25f })
                k.Rod(F.Chrome, V(1.33f, y, zb + 0.71f), V(1.33f, y + (y > 1f ? 0.13f : -0.26f), zb + 0.71f), 0.013f, 7);
            for (int i = 0; i < 5; i++)
                Can(k, V(1.38f + i * 0.11f, 1.51f, zb + 0.25f + J(0.06f)), i + 2);
            // a rag, a hose, belts: what hangs about
            for (int i = 0; i < 3; i++)
                k.Tube(F.Rubber, 0.011f, 5, true, YardKit.Ring(V(2.45f, 0, 0), 0.13f + i * 0.03f, 0.26f + i * 0.04f, 16, 2f).Turned(V(2.45f, 0, 0), 1.9f - i * 0.04f, zb + 0.04f + i * 0.025f));

            // tyres in the corners, drums along the right wall, a jack
            foreach (var (x, z, h) in new[] { (-7.1f, 1.9f, 4), (-7.1f, 1.1f, 2), (0.3f, zb + 0.4f, 3), (-0.45f, zb + 0.42f, 5), (-1.3f, zb + 0.4f, 2) })
                for (int i = 0; i < h; i++)
                {
                    k.At = Matrix4x4.TRS(V(x + J(0.03f), 0.12f + i * 0.2f, z + J(0.03f)), Quaternion.Euler(0, J(180f), 0), Vector3.one);
                    Tyre(k, 0.32f, 0.21f, 14);
                }
            k.At = Matrix4x4.identity;
            Drum(k, V(7.18f, 0.04f, 1.95f), F.Blue);
            Drum(k, V(7.16f, 0.04f, 1.25f), F.Rust);
            Drum(k, V(7.18f, 0.04f, -2.6f), F.Red);
            k.Tube(F.Steel, 0.014f, 6, false, YardKit.Bend(4, V(7.16f, 0.9f, 1.25f), V(7.16f, 1.18f, 1.25f), V(7.05f, 1.25f, 1.25f), V(6.9f, 1.1f, 1.25f)));
        }

        static void Can(YardKit k, Vector3 at, int kind)
        {
            var f = (F)new[] { (int)F.Red, (int)F.Yellow, (int)F.Blue, (int)F.Steel, (int)F.Green, (int)F.Cream }[kind % 6];
            if (kind % 3 == 0)   // a bottle of oil
                k.Turn(f, at, Quaternion.identity, 8, false, R(0.04f, 0), R(0.045f, 0.01f), R(0.045f, 0.15f), R(0.018f, 0.19f), R(0.018f, 0.22f), R(0, 0.22f));
            else
                k.Turn(f, at, Quaternion.identity, 10, false, R(0.05f, 0), R(0.055f, 0.005f), R(0.052f, 0.01f), R(0.052f, 0.125f), R(0.055f, 0.13f), R(0.045f, 0.13f), R(0.044f, 0.122f), R(0, 0.122f));
        }

        static void Drum(YardKit k, Vector3 at, F f)
            => k.Turn(f, at, Quaternion.identity, 18, false, R(0.28f, 0), R(0.29f, 0.01f), R(0.28f, 0.025f), R(0.28f, 0.28f), R(0.292f, 0.295f), R(0.28f, 0.31f), R(0.28f, 0.57f), R(0.292f, 0.585f), R(0.28f, 0.60f),
                R(0.28f, 0.855f), R(0.29f, 0.87f), R(0.27f, 0.88f), R(0.265f, 0.86f), R(0, 0.86f));

        /// <summary>A level ring round `about` as one on a wall: its z goes up, from height y, at z.</summary>
        static Vector3[] Turned(this Vector3[] p, Vector3 about, float y, float z)
        {
            for (int i = 0; i < p.Length; i++)
                p[i] = V(p[i].x, y + p[i].z - about.z, z);
            return p;
        }

        /// <summary>GARAGE in neon on a sheet of tin that stands on the roof's front edge, held by two struts.</summary>
        static void Sign(Transform t)
        {
            const float H = 0.62f, Y = RoofFront + 0.62f, Z = RoofZ1 - 0.06f;
            var (parts, w) = NeonTubes.Word("GARAGE", 'y', 4, -1, 5f);
            float wide = w * H + 0.7f;
            YardKit.Make("garage sign", t, "garage sign", k =>
            {
                k.Box(F.Blue, V(0, Y, Z), V(wide, H + 0.36f, 0.05f), null, 0.015f);
                foreach (float s in Sides)
                {
                    k.Box(F.Rust, V(0, Y + s * (H * 0.5f + 0.19f), Z), V(wide + 0.08f, 0.05f, 0.08f));
                    k.Box(F.Rust, V(s * (wide * 0.5f + 0.02f), Y, Z), V(0.05f, H + 0.42f, 0.08f));
                    k.Box(F.DarkWood, V(s * wide * 0.36f, Y - 0.1f, Z - 0.06f), V(0.09f, H + 0.62f, 0.07f));
                    k.Rod(F.Rust, V(s * wide * 0.36f, Y + 0.2f, Z - 0.08f), V(s * wide * 0.36f, RoofY(Z - 1.0f) + 0.03f, Z - 1.0f), 0.025f);
                }
                k.Box(F.Rubber, V(-wide * 0.42f, Y - H * 0.5f - 0.06f, Z + 0.05f), V(0.2f, 0.1f, 0.07f));   // the transformer
            });
            var motion = SignMotion.On(t);
            foreach (var p in parts)
            {
                var g = YardKit.Show(p.Mesh, p.Act == 'd' ? NeonTubes.Off : NeonTubes.Lit(p.Colour), t, "tubes_" + p.Act, V(0, Y, Z + 0.075f), false);
                g.transform.localScale = Vector3.one * H;
                if (p.Act != '0' && p.Act != 'd')
                    motion.Add(g.GetComponent<Renderer>(), NeonTubes.Lit(p.Colour), NeonTubes.Off, p.Act, 0f);
            }
        }

        // ------------------------------------------------------------------ marks on the ground

        /// <summary>Strips of the picture garage_marks (a row each: 0 rubber, 1 worn paint, 2 cracks, 3 loose gravel), one mesh.</summary>
        sealed class MarkMesh
        {
            public readonly List<Vector3> P = new List<Vector3>();
            public readonly List<Vector2> U = new List<Vector2>();
            public readonly List<int> T = new List<int>();
            int _n;

            /// <summary>A strip `wide` m wide along the points (y ignored), `up` above the others.</summary>
            public void Strip(int row, float wide, float up, bool closed, params Vector3[] p)
            {
                float per = Mathf.Max(0.3f, wide * 4f), along = 0f, u0 = _n++ * 0.37f;
                int n = p.Length;
                float v0 = 1f - (row + 1) * 0.25f + 0.004f, v1 = 1f - row * 0.25f - 0.004f;
                for (int i = 0; i < n + (closed ? 1 : 0); i++)
                {
                    int k = i % n;
                    var d = closed ? p[(k + 1) % n] - p[(k + n - 1) % n] : p[Mathf.Min(k + 1, n - 1)] - p[Mathf.Max(k - 1, 0)];
                    d.y = 0f;
                    var side = Vector3.Cross(Vector3.up, d.normalized) * (wide * 0.5f);
                    if (i > 0)
                        along += (p[k] - p[(k + n - 1) % n]).magnitude;
                    var at = V(p[k].x, up, p[k].z);
                    P.Add(at - side);
                    P.Add(at + side);
                    U.Add(new Vector2(u0 + along / per, v0));
                    U.Add(new Vector2(u0 + along / per, v1));
                    if (i > 0)
                    {
                        int q = P.Count - 4;
                        T.AddRange(new[] { q, q + 2, q + 3, q, q + 3, q + 1 });
                    }
                }
            }
        }

        static void Marks(string key, Transform t, float y, Action<MarkMesh> draw)
        {
            if (!_meshes.TryGetValue(key, out var mesh) || mesh == null)
            {
                var m = new MarkMesh();
                draw(m);
                mesh = new Mesh { name = "yard " + key };
                mesh.SetVertices(m.P);
                mesh.SetUVs(0, m.U);
                mesh.SetTriangles(m.T, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                _meshes[key] = mesh;
            }
            YardKit.Show(mesh, Sheet("marks", Color.white, 0.2f, 0f, true), t, key, V(0, y, 0), false);
        }

        // ------------------------------------------------------------------ the track

        /// <summary>Points round a lap: a rounded rectangle.</summary>
        static Vector3[] Lap(float hx, float hz, int n, float sharp, Vector3 off = default) => YardKit.Ring(off, hx, hz, n, sharp);

        public static void Slab(Transform t, string key, float y, float x0, float z0, float x1, float z1, Color c, float ragged, float tile)
        {
            if (!_meshes.TryGetValue(key, out var mesh) || mesh == null)
            {
                var rnd = new Random(5);
                var p = new List<Vector3> { V((x0 + x1) * 0.5f, 0, (z0 + z1) * 0.5f) };
                void Side(Vector3 a, Vector3 b, Vector3 inw)
                {
                    int n = Mathf.CeilToInt((b - a).magnitude / 0.45f);
                    for (int i = 0; i < n; i++)
                        p.Add(Vector3.Lerp(a, b, i / (float)n) + inw * (ragged * (float)rnd.NextDouble()));
                }
                Side(V(x0, 0, z0), V(x0, 0, z1), Vector3.right);
                Side(V(x0, 0, z1), V(x1, 0, z1), Vector3.back);
                Side(V(x1, 0, z1), V(x1, 0, z0), Vector3.left);
                Side(V(x1, 0, z0), V(x0, 0, z0), Vector3.forward);
                var tr = new List<int>();
                for (int i = 1; i < p.Count; i++)
                    tr.AddRange(new[] { 0, i, i == p.Count - 1 ? 1 : i + 1 });
                var uv = new List<Vector2>();
                foreach (var q in p)
                    uv.Add(new Vector2(q.x, q.z) / tile);
                mesh = new Mesh { name = "yard " + key };
                mesh.SetVertices(p);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(tr, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                _meshes[key] = mesh;
            }
            YardKit.Show(mesh, Sheet("asphalt", c, 0.22f, 0f), t, key, V(0, y, 0), false);
        }

        /// <summary>hx, hz: half the track; ix, iz: half the island.</summary>
        public static void Track(Transform t, float hx, float hz, float ix, float iz)
        {
            Slab(t, "track", 0.025f, -hx, -hz, hx, hz, new Color(2.4f, 2.36f, 2.28f), 0.3f, 4f);
            Marks("track marks", t, 0.032f, m =>
            {
                var rnd = new Random(21);
                float J(float a) => ((float)rnd.NextDouble() * 2f - 1f) * a;
                // gravel over the edges and round the island
                m.Strip(3, 1.5f, 0.000f, true, Lap(hx - 0.12f, hz - 0.12f, 72, 14f));
                m.Strip(3, 1.1f, 0.000f, true, Lap(ix + 0.35f, iz + 0.35f, 48, 9f));
                for (int i = 0; i < 9; i++)
                {
                    float a = i * 0.7f + J(0.2f);
                    var at = V(Mathf.Cos(a) * 6.2f, 0, Mathf.Sin(a) * 6.4f);
                    var d = V(J(1f), 0, J(1f)).normalized * (1.2f + J(0.5f));
                    m.Strip(2, 0.75f + J(0.2f), 0.002f, false, at - d, at + V(J(0.3f), 0, J(0.3f)), at + d);
                }
                // the outer line, what's left of it
                m.Strip(1, 0.13f, 0.004f, true, Lap(hx - 0.75f, hz - 0.8f, 72, 7f));
                // the start: squares across the lane in front of the garage (it's on the -Z side), and where the karts line up
                const int Rows = 11;
                float z0 = -iz - 0.75f, z1 = -hz + 0.95f, sq = (z0 - z1) / Rows;
                for (int r = 0; r < Rows; r++)
                    for (int c = 0; c < 3; c++)
                        if ((r + c) % 2 == 0)
                            m.Strip(1, sq, 0.004f, false, V((c - 1.5f) * sq, 0, z1 + (r + 0.5f) * sq), V((c - 0.5f) * sq, 0, z1 + (r + 0.5f) * sq));
                for (int i = 0; i < 4; i++)
                {
                    float x = 1.9f + i * 1.35f, z = i % 2 == 0 ? -4.1f : -6.6f;
                    m.Strip(1, 0.1f, 0.004f, false, V(x, 0, z - 0.8f), V(x, 0, z + 0.8f));
                    foreach (float s in Sides)
                        m.Strip(1, 0.1f, 0.004f, false, V(x, 0, z + s * 0.75f), V(x + 0.7f, 0, z + s * 0.75f));
                }
                // rubber: laps in pairs of lines, some wide, some cutting it; a doughnut
                for (int i = 0; i < 6; i++)
                {
                    var lap = Lap(Mathf.Lerp(5.4f, 6.9f, i / 5f) + J(0.1f), Mathf.Lerp(3.6f, 8.0f, (float)rnd.NextDouble()), 54, 2.4f + J(0.35f), V(J(0.3f), 0, J(0.4f)));
                    int from = rnd.Next(54), len = 20 + rnd.Next(26);
                    foreach (float s in Sides)
                    {
                        var p = new Vector3[len];
                        for (int k = 0; k < len; k++)
                        {
                            var a = lap[(from + k) % 54];
                            var d = (lap[(from + k + 1) % 54] - lap[(from + k + 53) % 54]).normalized;
                            p[k] = a + Vector3.Cross(Vector3.up, d) * (s * 0.5f);
                        }
                        m.Strip(0, 0.17f, 0.006f, false, p);
                    }
                }
                foreach (float r in new[] { 0.95f, 1.95f })
                    m.Strip(0, 0.17f, 0.007f, true, Lap(r, r, 26, 2f, V(-4.6f, 0, 5.7f)));
                foreach (float s in Sides)   // out of the garage
                    m.Strip(0, 0.16f, 0.006f, false, V(-1.0f + s * 0.5f, 0, -hz + 0.1f), V(-1.2f + s * 0.5f, 0, -8f), V(-2.4f + s * 0.45f, 0, -6.6f - s * 0.2f), V(-5f, 0, -5.8f - s * 0.5f));
            });
            YardKit.Make("track island", t, "track island", k => Island(k, ix, iz));
            Glow(t);
            Lights.Omni(t, new System.Numerics.Vector3(0, 5f, 0), new SmuckoDome.Core.Gd.Rgba(1f, 0.74f, 0.45f), 16.0, 60.0);   // (from the mast: the whole lap)
            // cones at the corners, as ever
            if (Dress.Has("kit/cone"))
                foreach (float sx in Sides)
                    foreach (float sz in Sides)
                        Models.Place(t, "kit/cone", V(sx * (hx - 0.5f), 0.02f, sz * (hz - 0.5f)), Quaternion.Euler(0, sx * 25f, 0), V(0, 0.7f, 0), false);
        }

        static void Glow(Transform t) => YardVehicles.Glow(t, "track lamps", new[] { V(-0.42f, 5.12f, 0.16f), V(0.42f, 5.12f, 0.16f), V(-0.42f, 5.12f, -0.16f), V(0.42f, 5.12f, -0.16f) }, 0.11f, 0.8f);

        static void Island(YardKit k, float ix, float iz)
        {
            var rnd = new Random(3);
            float J(float a) => ((float)rnd.NextDouble() * 2f - 1f) * a;
            const float Rad = 0.33f, H = 0.215f;
            float ax = ix - Rad, az = iz - Rad;
            int nx = Mathf.RoundToInt(ax * 2f / (Rad * 2.02f)), nz = Mathf.RoundToInt(az * 2f / (Rad * 2.02f));
            var at = new List<Vector3>();
            for (int i = 0; i < nx; i++)
            {
                at.Add(V(-ax + i * 2f * ax / nx, 0, az));
                at.Add(V(ax - i * 2f * ax / nx, 0, -az));
            }
            for (int i = 0; i < nz; i++)
            {
                at.Add(V(ax, 0, az - i * 2f * az / nz));
                at.Add(V(-ax, 0, -az + i * 2f * az / nz));
            }
            for (int s = 0; s < at.Count; s++)
                for (int i = 0; i < 3; i++)
                {
                    k.At = Matrix4x4.TRS(at[s] + V(J(0.02f), H * (i + 0.5f), J(0.02f)), Quaternion.Euler(J(1.5f), J(180f), J(1.5f)), Vector3.one);
                    bool corner = Mathf.Abs(at[s].x) > ax - 0.8f;
                    var f = i == 1 && (corner || s % 4 < 2) ? (s / 2 % 2 == 0 ? F.Cream : F.Red) : F.Rubber;
                    Tyre(k, Rad, H, 11, f);
                }
            k.At = Matrix4x4.identity;
            // dirt inside, up to the top tyre; on it what's been thrown there
            float dx = ax - Rad * 0.6f, dz = az - Rad * 0.6f;
            k.Loft(F.DarkWood, new[] { YardKit.Ring(V(0, 0.30f, 0), dx, dz, 36, 6f), YardKit.Ring(V(0, 0.52f, 0), dx * 0.9f, dz * 0.85f, 36, 5f), YardKit.Ring(V(0.2f, 0.68f, 0), dx * 0.6f, dz * 0.55f, 36, 3f), YardKit.Ring(V(0.1f, 0.74f, 0), dx * 0.1f, dz * 0.1f, 36, 2f) }, true);
            Drum(k, V(-2.6f, 0.45f, 0.35f), F.Rust);
            Drum(k, V(-3.1f, 0.42f, -0.35f), F.Yellow);
            k.At = Matrix4x4.TRS(V(2.9f, 0.86f, -0.2f), Quaternion.Euler(0, 35, 90), Vector3.one);
            k.At *= Matrix4x4.Translate(V(0, -0.44f, 0));
            Drum(k, Vector3.zero, F.Blue);
            k.At = Matrix4x4.identity;
            // the lamp mast
            k.Rod(F.Rust, V(0, 0.4f, 0), V(0, 5.3f, 0), 0.07f, 10, 0.05f);
            k.Rod(F.Rust, V(-0.55f, 5.1f, 0), V(0.55f, 5.1f, 0), 0.03f);
            foreach (float s in Sides)
            {
                k.Rod(F.Rust, V(s * 0.45f, 0.55f, 0.35f), V(0, 1.5f, 0), 0.025f, 6);
                foreach (float e in Sides)
                    k.Turn(F.Zinc, V(s * 0.42f, 5.13f, e * 0.10f), Quaternion.Euler(e * 118f, 0, 0), 12, false, R(0.05f, -0.1f), R(0.09f, -0.08f), R(0.17f, 0.07f), R(0.155f, 0.075f), R(0.08f, -0.05f));
            }
        }
    }
}
