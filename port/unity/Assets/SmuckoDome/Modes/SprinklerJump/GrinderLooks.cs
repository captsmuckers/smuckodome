using System.Collections.Generic;
using SmuckoDome.Game;
using SmuckoDome.Game.Audio;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.World;
using SmuckoDome.Game.World.Sets;
using UnityEngine;
using UnityEngine.Rendering;
using R = SmuckoDome.Core.Modes.SprinklerJump.SprinklerJumpRules;

namespace SmuckoDome.Modes.SprinklerJump
{
    /// <summary>
    /// MEAT GRINDER (Sprinkler Jump till 2026-12-23): a motor in the middle of a scrapyard turns a steel boom round a ring. The boom to jump is
    /// yellow and black, lies at the shin the rules know (its top at 0.5 m), ends in a red ram where the reach ends, drags chains and has an amber
    /// line of light along its top. The boom to stay under is blue and white, held by cables from a mast, a cold line of light along its
    /// underside, which is where the heads go. A ring worn into the ground shows how far they reach. The rules' puddles are oil in a rim of sawdust.
    /// Before the arm changes the motor lets off steam and a red and white ring is pushed up it (a flag of the arm's says so); no words, no blinking lamp.
    /// Drawing only; the arm is the entity the rules turn, so what's seen hangs on it.
    /// </summary>
    public sealed class GrinderLooks
    {
        /// <summary>The arm's flag: a change is coming (KinematicBody's own bit 1 is a tint).</summary>
        public const int Warned = 2;

        /// <summary>The calls of the rules' as they're shown here; "" = the machine says it.</summary>
        public static string Say(string text)
        {
            if (text == "HSSSSS..." || text == "FASTER!")
                return "";
            if (text == "FULL BLAST!")
                return "FULL THROTTLE!";
            int i = text.LastIndexOf(": SOAKED", System.StringComparison.Ordinal);
            return i < 0 ? text : text.Substring(0, i) + ": SWEPT OFF" + text.Substring(i + 8);
        }

        static readonly Color Yellow = new Color(1f, 0.66f, 0.03f), Black = new Color(0.025f, 0.025f, 0.028f), Steel = new Color(0.4f, 0.41f, 0.43f), Chrome = new Color(0.74f, 0.76f, 0.8f),
            Red = new Color(0.82f, 0.06f, 0.03f), White = new Color(0.82f, 0.82f, 0.8f), Blue = new Color(0.03f, 0.2f, 0.78f), Rust = new Color(0.33f, 0.15f, 0.07f), Paint = new Color(0.5f, 0.13f, 0.04f),
            Sawdust = new Color(0.55f, 0.45f, 0.31f);

        // ------------------------------------------------------------------ meshes and light

        static readonly Dictionary<string, Mesh?> _made = new Dictionary<string, Mesh?>();
        static Material? _light;

        static Material Light(string name)
        {
            var m = Mats.VertexUnlit(Color.white, name);
            m.SetFloat("_Surface", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.One);
            m.SetFloat("_DstBlend", (float)BlendMode.Zero);
            m.SetFloat("_ZWrite", 1f);
            m.renderQueue = (int)RenderQueue.Geometry + 60;
            return m;
        }

        static Mesh? Of(string name, System.Action<SetMesh> make, bool raw = false)
        {
            if (_made.TryGetValue(name, out var had) && had != null)
                return had;
            var s = new SetMesh();
            make(s);
            if (s.Done(null!, "grinder " + name, null, true, raw) is not { } g)
                return null;
            Object.DontDestroyOnLoad(g);   // (its mesh goes with it: kept, switched off)
            g.SetActive(false);
            return _made[name] = g.GetComponent<MeshFilter>().sharedMesh;
        }

        static MeshRenderer? Put(Transform t, string name, Mesh? mesh, Material mat, bool shadow)
        {
            if (mesh == null)
                return null;
            var g = new GameObject(name);
            g.transform.SetParent(t, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return r;
        }

        // ------------------------------------------------------------------ the booms (along +x, their own axes)

        const float Reach = (float)R.ArmR, Low = (float)R.LowY, High = (float)R.HighY, Thick = (float)R.PipeR;

        /// <summary>Slanted bands on a beam's three seen sides, from x0 to x1, `y` its middle, half high h, half deep d.</summary>
        static void Bands(SetMesh m, float x0, float x1, float y, float h, float d, float step, Color c)
        {
            float w = step * 0.27f, sl = 0.12f;
            for (float x = x0 + step * 0.5f; x < x1 - 0.2f; x += step)
            {
                foreach (float s in new[] { -1f, 1f })
                    m.Quad(new Vector3(x - w - sl, y - h + 0.02f, s * (d + 0.003f)), new Vector3(x + w - sl, y - h + 0.02f, s * (d + 0.003f)), new Vector3(x + w + sl, y + h - 0.02f, s * (d + 0.003f)), new Vector3(x - w + sl, y + h - 0.02f, s * (d + 0.003f)), new Vector3(0, 0, s), c);
                foreach (float s in new[] { -1f, 1f })   // (top and underside: an arrow's halves, pointing out)
                    foreach (float v in new[] { -1f, 1f })
                        m.Quad(new Vector3(x - w + sl, y + s * (h + 0.003f), 0), new Vector3(x + w + sl, y + s * (h + 0.003f), 0), new Vector3(x + w - sl, y + s * (h + 0.003f), v * (d - 0.02f)), new Vector3(x - w - sl, y + s * (h + 0.003f), v * (d - 0.02f)), new Vector3(0, s, 0), c);
            }
        }

        static void LowBoom(SetMesh m)
        {
            const float d = 0.17f, from = 0.62f, to = 6.5f;
            m.Box(new Vector3((from + to) * 0.5f, Low, 0), new Vector3(to - from, Thick * 2f, d * 2f), Yellow, 0.025f);
            Bands(m, 0.95f, to, Low, Thick, d, 0.62f, Black);
            // where it's bolted on, and ribs along it
            m.Box(new Vector3(0.86f, Low, 0), new Vector3(0.34f, Thick * 2f + 0.03f, 0.62f), Steel, 0.03f);
            foreach (float s in new[] { -1f, 1f })
            {
                m.Bar(new Vector3(0.95f, Low, s * 0.3f), new Vector3(2.1f, Low, s * 0.17f), 0.1f, Steel, 0.02f);
                for (int i = 0; i < 2; i++)
                    Bolt(m, new Vector3(0.78f + i * 0.17f, Low + Thick + 0.015f, s * 0.24f), Vector3.up);
            }
            // the ram at the end: the reach ends with it
            m.Box(new Vector3(Reach - 0.25f, Low, 0), new Vector3(0.5f, Thick * 2f + 0.03f, 0.74f), Red, 0.05f);
            m.Box(new Vector3(Reach - 0.25f, Low, 0), new Vector3(0.16f, Thick * 2f + 0.045f, 0.755f), White, 0.05f);
            foreach (float s in new[] { -1f, 1f })
                foreach (float x in new[] { -0.41f, -0.09f })
                {
                    Bolt(m, new Vector3(Reach + x, Low + Thick + 0.015f, s * 0.27f), Vector3.up);
                    Bolt(m, new Vector3(Reach + x, Low, s * 0.37f), new Vector3(0, 0, s));
                }
        }

        static void LowLight(SetMesh m)
        {
            var amber = new Color(2.6f, 1.15f, 0.12f);
            m.Box(new Vector3(3.6f, Low + Thick + 0.012f, 0), new Vector3(5.4f, 0.024f, 0.045f), amber, 0f);
            foreach (float s in new[] { -1f, 1f })
                m.Box(new Vector3(3.6f, Low - Thick + 0.035f, s * 0.176f), new Vector3(5.4f, 0.025f, 0.012f), amber * 0.7f, 0f);
        }

        static void HighBoom(SetMesh m)
        {
            const float d = 0.15f, to = 6.5f;
            m.Box(new Vector3(to * 0.5f, High, 0), new Vector3(to, Thick * 2f, d * 2f), Blue, 0.025f);
            Bands(m, 0.6f, to, High, Thick, d, 0.9f, White);
            m.Box(new Vector3(Reach - 0.25f, High, 0), new Vector3(0.5f, Thick * 2f, 0.7f), White, 0.05f);
            m.Box(new Vector3(Reach - 0.25f, High, 0), new Vector3(0.16f, Thick * 2f + 0.012f, 0.712f), Blue, 0.05f);
            // the mast and the cables that hold it, and a weight on the short side
            m.Turn(new Vector3(0, 1.6f, 0), new[] { (0.24f, 0f, Steel), (0.24f, 0.2f, Steel), (0.16f, 0.24f, Steel), (0.13f, 1.7f, Steel), (0.2f, 1.72f, Black), (0.2f, 1.86f, Black), (0f, 1.9f, Black) }, 14);
            foreach (float x in new[] { 3.3f, 6.55f })
                foreach (float s in new[] { -1f, 1f })
                    m.Bar(new Vector3(0.05f, 3.38f, s * 0.08f), new Vector3(x, High + Thick, s * 0.11f), 0.035f, Steel * 0.6f);
            m.Bar(new Vector3(-0.05f, 3.38f, 0), new Vector3(-0.5f, High + Thick, 0), 0.05f, Steel * 0.6f);
            m.Box(new Vector3(-0.4f, High + 0.05f, 0), new Vector3(0.55f, 0.42f, 0.6f), Rust, 0.04f);
        }

        static void HighLight(SetMesh m)
        {
            var cold = new Color(0.35f, 1.5f, 2.8f);
            foreach (float s in new[] { -1f, 1f })
                m.Box(new Vector3(3.5f, High - Thick + 0.03f, s * 0.156f), new Vector3(5.8f, 0.045f, 0.014f), cold, 0f);
            m.Box(new Vector3(3.5f, High - Thick - 0.004f, 0), new Vector3(5.8f, 0.012f, 0.06f), cold, 0f);
            m.Box(new Vector3(3.5f, High + Thick + 0.008f, 0), new Vector3(5.8f, 0.016f, 0.03f), cold * 0.7f, 0f);
        }

        static void Bolt(SetMesh m, Vector3 at, Vector3 up)
        {
            var was = m.M;
            m.M = was * Matrix4x4.TRS(at, Quaternion.FromToRotation(Vector3.up, up), Vector3.one);
            m.Turn(Vector3.zero, new[] { (0.034f, 0f, Chrome), (0.034f, 0.018f, Chrome), (0f, 0.02f, Chrome) }, 6);
            m.M = was;
        }

        /// <summary>The ring gear the booms are bolted to, and the cap on the motor: both turn with them.</summary>
        static void Turning(SetMesh m, bool mast)
        {
            m.Turn(new Vector3(0, 0.06f, 0), new[] { (0.72f, 0f, Rust), (0.76f, 0.02f, Steel), (0.76f, 0.1f, Steel), (0.7f, 0.11f, Steel), (0.7f, 0.42f, Paint), (0.66f, 0.46f, Steel), (0.6f, 0.46f, Steel) }, 28);
            for (int i = 0; i < 26; i++)
            {
                var q = Quaternion.Euler(0, i * 360f / 26f, 0);
                m.Box(q * new Vector3(0, 0.11f, 0.79f), new Vector3(0.09f, 0.09f, 0.09f), Steel, 0.015f, q);
            }
            if (mast)
                return;
            m.Turn(new Vector3(0, 1.6f, 0), new[] { (0.4f, 0f, Black), (0.4f, 0.05f, Steel), (0.3f, 0.07f, Steel), (0.3f, 0.2f, Paint), (0.24f, 0.26f, Paint), (0.09f, 0.28f, Chrome), (0.09f, 0.36f, Chrome), (0f, 0.37f, Chrome) }, 20);
            for (int i = 0; i < 6; i++)
                Bolt(m, Quaternion.Euler(0, i * 60f, 0) * new Vector3(0, 1.65f, 0.35f), Vector3.up);
            m.Box(new Vector3(0, 1.88f, 0), new Vector3(0.62f, 0.05f, 0.12f), Yellow, 0.012f);   // (a crank across it: you see it turn)
        }

        /// <summary>A chain of links hanging down from zero.</summary>
        static void Chain(SetMesh m)
        {
            const int n = 5;
            for (int i = 0; i < n; i++)
            {
                float y0 = -i * 0.095f, y1 = y0 - 0.125f, w = 0.032f;
                bool flat = i % 2 == 0;
                foreach (float s in new[] { -1f, 1f })
                {
                    var o = flat ? new Vector3(s * w, 0, 0) : new Vector3(0, 0, s * w);
                    m.Bar(o + Vector3.up * y0, o + Vector3.up * y1, 0.022f, Steel);
                }
                foreach (float y in new[] { y0, y1 })
                    m.Bar(flat ? new Vector3(-w, y, 0) : new Vector3(0, y, -w), flat ? new Vector3(w, y, 0) : new Vector3(0, y, w), 0.022f, Steel);
            }
        }

        // ------------------------------------------------------------------ the motor and the yard

        /// <summary>The motor: upright, ribbed, on the solid drum in the middle (r 0.6, 1.6 high).</summary>
        static void Motor(SetMesh m)
        {
            m.Turn(Vector3.zero, new[] { (1.05f, 0f, Rust), (1.05f, 0.03f, Rust), (0.98f, 0.045f, Steel * 0.7f), (0.6f, 0.05f, Steel * 0.7f) }, 24);
            for (int i = 0; i < 8; i++)
                Bolt(m, Quaternion.Euler(0, i * 45f + 20f, 0) * new Vector3(0, 0.045f, 0.92f), Vector3.up);
            m.Turn(new Vector3(0, 0.5f, 0), new[] { (0.6f, 0f, Steel), (0.6f, 0.07f, Steel), (0.52f, 0.09f, Paint), (0.52f, 0.86f, Paint), (0.6f, 0.88f, Yellow), (0.6f, 1.02f, Yellow), (0.58f, 1.1f, Steel), (0.4f, 1.1f, Steel), (0f, 1.1f, Steel) }, 28);
            for (int i = 0; i < 30; i++)
            {
                var q = Quaternion.Euler(0, i * 12f, 0);
                if (i % 10 != 0)
                    m.Box(q * new Vector3(0, 0.98f, 0.555f), new Vector3(0.022f, 0.76f, 0.085f), Paint * 1.15f, 0.006f, q);
                if (i % 2 == 0)
                    m.Box(q * new Vector3(0, 1.45f, 0.592f), new Vector3(0.062f, 0.13f, 0.02f), Black, 0.004f, q);
            }
            // three gauges and pipes between the ribs, the exhaust
            for (int i = 0; i < 3; i++)
            {
                var q = Quaternion.Euler(0, i * 120f, 0);
                m.Bar(q * new Vector3(0, 0.6f, 0.565f), q * new Vector3(0, 1.3f, 0.565f), 0.05f, Chrome, 0.012f);
                m.M = Matrix4x4.TRS(q * new Vector3(0, 1.08f, 0.57f), q * Quaternion.Euler(90f, 0, 0), Vector3.one);
                m.Turn(Vector3.zero, new[] { (0.075f, 0f, Chrome), (0.075f, 0.035f, Chrome), (0.06f, 0.035f, White), (0f, 0.036f, White) }, 14);
                m.M = Matrix4x4.identity;
            }
            foreach (float s in new[] { -1f, 1f })
                m.Turn(new Vector3(s * 0.48f, 1.55f, 0.14f), new[] { (0.05f, 0f, Rust), (0.05f, 0.26f, Rust), (0.035f, 0.26f, Black), (0f, 0.2f, Black) }, 10);
        }

        /// <summary>The pressure ring: down on the gear while nothing's coming, pushed up to the yellow rim before a change.</summary>
        static void PressureRing(SetMesh m)
        {
            m.Turn(Vector3.zero, new[] { (0.61f, 0f, Steel), (0.66f, 0.01f, Red), (0.66f, 0.07f, Red), (0.665f, 0.07f, White), (0.665f, 0.15f, White), (0.66f, 0.15f, Red), (0.66f, 0.22f, Red), (0.61f, 0.23f, Steel) }, 30);
            for (int i = 0; i < 4; i++)
                m.Bar(Quaternion.Euler(0, i * 90f + 45f, 0) * new Vector3(0, -0.5f, 0.63f), Quaternion.Euler(0, i * 90f + 45f, 0) * new Vector3(0, 0.02f, 0.63f), 0.05f, Chrome, 0.01f);
        }

        static float Ragged(float a, int seed) => Mathf.Sin(a * 3f + seed) * 0.5f + Mathf.Sin(a * 7f + seed * 2.3f) * 0.3f + Mathf.Sin(a * 13f + seed * 0.7f) * 0.2f;

        static readonly Vector3[] Oil = System.Array.ConvertAll(R.Puddles, p => new Vector3((float)(System.Math.Cos(p[1]) * p[0]), (float)p[2], -(float)(System.Math.Sin(p[1]) * p[0])));   // (x, its radius, z)

        static Mesh? _oil;
        static Mesh OilPools()
        {
            if (_oil != null)
                return _oil;
            var v = new List<Vector3>();
            var u = new List<Vector2>();
            var up = new List<Vector3>();
            var t = new List<int>();
            const int n = 48;
            for (int k = 0; k < Oil.Length; k++)
            {
                int mid = v.Count;
                for (int i = -1; i < n; i++)
                {
                    float a = i * Mathf.PI * 2f / n;
                    var p = new Vector3(Oil[k].x, 0.047f, Oil[k].z);
                    if (i >= 0)
                        p += new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * Oil[k].y * (1f + 0.035f * Ragged(a, k));
                    v.Add(p);
                    up.Add(Vector3.up);
                    u.Add(new Vector2(p.x, p.z) / 3.1f);
                    if (i >= 0)
                        t.AddRange(new[] { mid, mid + 1 + (i + 1) % n, mid + 1 + i });
                }
            }
            _oil = new Mesh { name = "grinder oil" };
            _oil.SetVertices(v);
            _oil.SetNormals(up);
            _oil.SetUVs(0, u);
            _oil.SetTriangles(t, 0);
            _oil.RecalculateBounds();
            return _oil;
        }

        static void Rims(SetMesh m)
        {
            var rng = new System.Random(3);
            for (int k = 0; k < Oil.Length; k++)
            {
                var o = new Vector3(Oil[k].x, 0, Oil[k].z);
                const int n = 44;
                Vector3 P(int j, float r, float y) { float a = j * Mathf.PI * 2f / n; return new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r + o + Vector3.up * y; }
                float In(int j) => Oil[k].y * (1f + 0.035f * Ragged(j * Mathf.PI * 2f / n, k)) - 0.03f;
                float Out(int j) => In(j) + 0.2f + 0.09f * Ragged(j * Mathf.PI * 2f / n, k + 9);
                for (int i = 0; i < n; i++)
                {
                    var c = Sawdust * (0.85f + 0.3f * (float)rng.NextDouble());
                    m.Quad(P(i, In(i), 0.044f), P(i + 1, In(i + 1), 0.044f), P(i + 1, In(i + 1) + 0.08f, 0.062f), P(i, In(i) + 0.08f, 0.062f), Vector3.up, c);
                    m.Quad(P(i, In(i) + 0.08f, 0.062f), P(i + 1, In(i + 1) + 0.08f, 0.062f), P(i + 1, Out(i + 1), 0.008f), P(i, Out(i), 0.008f), Vector3.up, c * 0.9f);
                }
            }
            // how far the booms reach: a groove their ends have worn, a chip of red or yellow in it here and there
            const int g = 120;
            for (int i = 0; i < g; i++)
            {
                Vector3 P(int j, float r) { float a = j * Mathf.PI * 2f / g; return new Vector3(Mathf.Cos(a) * r, 0.011f, Mathf.Sin(a) * r); }
                m.Quad(P(i, Reach - 0.09f), P(i + 1, Reach - 0.09f), P(i + 1, Reach + 0.05f), P(i, Reach + 0.05f), Vector3.up, i % 7 == 3 ? Red * 0.55f : i % 5 == 1 ? Yellow * 0.5f : Black * 1.3f);
            }
        }

        /// <summary>Where the swept-off sit: bench seats out of old cars along the back of their platform.</summary>
        static void Seats(SetMesh m)
        {
            var cols = new[] { new Color(0.28f, 0.06f, 0.05f), new Color(0.32f, 0.25f, 0.17f), new Color(0.07f, 0.1f, 0.16f), new Color(0.1f, 0.1f, 0.1f) };
            for (int i = 0; i < 4; i++)
            {
                m.At(new Vector3(-3.3f + i * 2.2f, 0.3f, -12.72f), (i * 37 % 13) - 6f);
                var c = cols[i];
                m.Box(new Vector3(0, 0.08f, 0), new Vector3(1.6f, 0.14f, 0.5f), Black, 0.02f);
                m.Box(new Vector3(0, 0.25f, 0.02f), new Vector3(1.7f, 0.22f, 0.6f), c, 0.07f);
                m.Box(new Vector3(0, 0.62f, -0.28f), new Vector3(1.7f, 0.66f, 0.18f), c, 0.07f, Quaternion.Euler(-14f, 0, 0));
                foreach (float s in new[] { -0.42f, 0.42f })
                {
                    m.Box(new Vector3(s, 0.98f, -0.37f), new Vector3(0.34f, 0.2f, 0.12f), c * 0.85f, 0.05f, Quaternion.Euler(-14f, 0, 0));
                    m.Box(new Vector3(s, 0.365f, 0.03f), new Vector3(0.6f, 0.02f, 0.42f), c * 1.25f, 0.01f);
                }
                m.Box(new Vector3(0.5f - i * 0.3f, 0.375f, 0.1f), new Vector3(0.3f, 0.012f, 0.07f), Steel, 0f, Quaternion.Euler(0, 25f, 0));   // (duct tape over a tear)
            }
        }

        static Texture2D? _sheen;
        /// <summary>Oil on dirt: black, thin bands of violet, green and gold where it's thinnest.</summary>
        static Material OilMat()
        {
            if (_sheen == null)
            {
                const int n = 256;
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float u = x / 64f, v = y / 64f;
                        float a = Mathf.PerlinNoise(u * 0.8f + 7f, v * 0.8f + 3f) * 6f + Mathf.PerlinNoise(u * 2.1f, v * 2.1f + 11f) * 1.6f;
                        float k = Mathf.SmoothStep(0f, 1f, (Mathf.PerlinNoise(u * 0.6f + 20f, v * 0.6f) - 0.42f) * 3f);
                        var c = Color.HSVToRGB(Mathf.Repeat(0.55f + a * 0.35f, 1f), 0.6f, 0.2f * k);
                        px[y * n + x] = new Color(0.025f + c.r, 0.022f + c.g, 0.03f + c.b);
                    }
                _sheen = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "oil sheen", wrapMode = TextureWrapMode.Mirror };
                _sheen.SetPixels32(px);
                _sheen.Apply(true, true);
            }
            var m = Mats.Lit(Color.white, "oil");
            m.SetTexture("_BaseMap", _sheen);
            m.SetFloat("_Smoothness", 0.86f);
            return m;
        }

        // ------------------------------------------------------------------ every drawn frame

        Transform? _yard;
        Transform? _ring;
        float _warn;
        KinematicBody? _arm;
        readonly List<Transform> _chains = new List<Transform>();
        float _yaw, _trail;
        AudioSource? _hum;
        /// <summary>How fast the arm turns as it's drawn (rad/s, the rules' sign), smoothed.</summary>
        public float Speed { get; private set; }

        public void Frame(IGame g, Transform mode, float dt)
        {
            if (!Build.Draws)
                return;
            if (_yard == null)
                Yard(mode);
            if (_arm == null || !_arm.Valid)
            {
                _arm = null;
                foreach (var kv in g.Entities)
                    if (kv.Value is KinematicBody k && k.Valid && k.Data.TryGetValue("arms", out var v) && v is string arms)
                    {
                        _arm = k;
                        Dress(k, arms);
                        _yaw = Yaw(k);
                        break;
                    }
            }
            float now = 0f;
            if (_arm != null && dt > 0f)
            {
                float yaw = Yaw(_arm);
                now = -Mathf.DeltaAngle(_yaw, yaw) * Mathf.Deg2Rad / dt;   // (Unity turns the other way round)
                _yaw = yaw;
                Speed = Mathf.Lerp(Speed, now, 1f - Mathf.Exp(-6f * dt));
            }
            // the chains drag behind, whichever way it goes
            _trail = Mathf.Lerp(_trail, Mathf.Clamp(Speed / 0.9f, -1f, 1f), 1f - Mathf.Exp(-5f * dt));
            float lie = _trail * (64f + 5f * Mathf.Clamp01(Mathf.Abs(Speed) / 4f));
            foreach (var c in _chains)
                if (c != null)
                    c.localRotation = Quaternion.Euler(lie, 0, 0);
            bool warned = _arm != null && (_arm.NetFlags & Warned) != 0;
            _warn = Mathf.MoveTowards(_warn, warned ? 1f : 0f, dt / (warned ? 1.2f : 0.8f));
            if (_ring != null)
                _ring.localPosition = new Vector3(0, Mathf.Lerp(0.56f, 1.13f, Mathf.SmoothStep(0f, 1f, _warn)), 0);
            if (_hum != null)
            {
                float s = Mathf.Clamp(Mathf.Abs(Speed), 0f, 7f);
                _hum.pitch = 0.62f + s * 0.15f + _warn * 0.08f;
                _hum.volume = (float)((0.1f + 0.34f * Mathf.Clamp01(s / 3.5f)) * Volumes.Gain("SFX"));
            }
        }

        static float Yaw(KinematicBody k) => k.DrawnPose.rotation.eulerAngles.y;

        void Dress(KinematicBody k, string arms)
        {
            _chains.Clear();
            foreach (var r in k.GetComponentsInChildren<MeshRenderer>())
                r.enabled = false;
            _light ??= Light("grinder light");
            bool mast = arms.Contains("high");
            Put(k.transform, "gear", Of(mast ? "gear and mast" : "gear", m => Turning(m, mast)), Mats.VertexLit(), true);
            foreach (var (off, high) in R.Arms(arms))
            {
                var t = new GameObject(high ? "high boom" : "low boom").transform;
                t.SetParent(k.transform, false);
                t.localRotation = Quaternion.Euler(0, off == 0.0 ? 0f : 180f, 0);
                Put(t, "boom", high ? Of("high", HighBoom) : Of("low", LowBoom), Mats.VertexLit(), true);
                Put(t, "boom light", high ? Of("high light", HighLight, true) : Of("low light", LowLight, true), _light, false);
                if (high)
                    continue;
                foreach (float x in new[] { 1.7f, 2.9f, 4.1f, 5.3f, 6.35f, 6.75f, 6.92f })
                {
                    var c = new GameObject("chain").transform;
                    c.SetParent(t, false);
                    c.localPosition = new Vector3(x, 0.24f, 0);
                    Put(c, "links", Of("chain", Chain), Mats.VertexLit(), false);
                    _chains.Add(c);
                }
            }
        }

        void Yard(Transform mode)
        {
            _yard = new GameObject("grinder").transform;
            _yard.SetParent(mode, false);
            Put(_yard, "motor", Of("motor", Motor), Mats.VertexLit(), true);
            _ring = Put(_yard, "pressure ring", Of("pressure ring", PressureRing), Mats.VertexLit(), true)?.transform;
            Put(_yard, "sawdust", Of("sawdust", Rims), Mats.VertexLit(), false);
            Put(_yard, "seats", Of("seats", Seats), Mats.VertexLit(), true);
            Put(_yard, "oil", OilPools(), OilMat(), false);
            var at = new GameObject("motor sound");
            at.transform.SetParent(_yard, false);
            at.transform.localPosition = new Vector3(0, 1f, 0);
            _hum = AudioSystem.LoopPlayer(at, "veh_engine_big", -60.0);
        }
    }
}
