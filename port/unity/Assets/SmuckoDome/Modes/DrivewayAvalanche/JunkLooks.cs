using System.Collections.Generic;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.World;
using SmuckoDome.Game.World.Sets;
using UnityEngine;

namespace SmuckoDome.Modes.DrivewayAvalanche
{
    /// <summary>
    /// JUNKYARD HILL: what comes down it (2026-12-23). Five things you must tell apart from the bottom, at the speed they come, at night: each
    /// has a shape and a colour nothing else on the hill has. A blue OIL DRUM with a yellow band; a TYRE, black, its walls and blocks of its tread painted white; a BUOY,
    /// orange and white, the light one that bounces; an ENGINE BLOCK, bare steel, red covers; and the FRIDGE, which takes the whole lane and looks
    /// it: striped, chained, a skull on every side, a red lamp burning at each end. Drawing only, over the props' own colliders (Data "junk"
    /// says which; the plain shapes stay where nothing draws). A mesh each, made once, one draw call.
    /// </summary>
    public sealed class JunkLooks
    {
        /// <summary>The rules' names and what they're called here.</summary>
        public static readonly (string Was, string Now)[] Names = { ("BIN", "OIL DRUM"), ("BEACH BALL", "BUOY"), ("GRILL", "ENGINE BLOCK") };

        /// <summary>A call of the rules' ("STRIKE! ... with one GRILL"): the thing at its end by its name here. (Only at its end: people have names too.)</summary>
        public static string Say(string text)
        {
            if (text.StartsWith("STRIKE!", System.StringComparison.Ordinal))
                foreach (var (was, now) in Names)
                    if (text.EndsWith(" " + was, System.StringComparison.Ordinal))
                        return text.Substring(0, text.Length - was.Length) + now;
            return text;
        }

        static readonly Dictionary<string, (Mesh Body, Mesh? Lamp)> _made = new Dictionary<string, (Mesh, Mesh?)>();
        static Material? _lamp;
        readonly HashSet<int> _seen = new HashSet<int>();

        /// <summary>Every drawn frame: what has been rolled since gets its looks.</summary>
        public void Frame(IGame g)
        {
            if (!Build.Draws)
                return;
            foreach (var kv in g.Entities)
                if (kv.Value is PropBody p && p.Valid && _seen.Add(kv.Key) && p.Data.TryGetValue("junk", out var v) && v is string kind)
                    Dress(p, kind);
            if (_seen.Count > 300)
                _seen.RemoveWhere(id => !g.Entities.TryGetValue(id, out _));
        }

        static void Dress(PropBody p, string kind)
        {
            var old = p.GetComponentsInChildren<MeshRenderer>();
            if (!Draw(p.transform, kind))
                return;
            foreach (var r in old)
                r.enabled = false;
        }

        /// <summary>One of the things to look at, its middle at the object's own place (null where nothing draws).</summary>
        public static GameObject? Stand(Transform under, string kind)
        {
            var g = new GameObject("picked " + kind);
            g.transform.SetParent(under, false);
            if (Draw(g.transform, kind))
                return g;
            Object.Destroy(g);
            return null;
        }

        static bool Draw(Transform t, string kind)
        {
            if (!_made.TryGetValue(kind, out var m) || m.Body == null)
            {
                if (!(Make(kind) is { } made))
                    return false;
                _made[kind] = m = made;
            }
            Put(t, "junk", m.Body, Mats.VertexLit(), true);
            if (m.Lamp != null)
            {
                _lamp ??= Mats.Glowing(new Color(1f, 0.12f, 0.06f), new Color(7f, 0.5f, 0.2f), "junk lamp");
                Put(t, "junk lamp", m.Lamp, _lamp, false);
            }
            return true;
        }

        static void Put(Transform t, string name, Mesh mesh, Material mat, bool shadow)
        {
            var g = new GameObject(name);
            g.transform.SetParent(t, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ------------------------------------------------------------------ the things (Unity space, the prop's own axes; what rolls rolls round x)

        static readonly Color Black = new Color(0.03f, 0.03f, 0.034f), Rubber = new Color(0.055f, 0.055f, 0.06f), Steel = new Color(0.52f, 0.53f, 0.55f), Chrome = new Color(0.82f, 0.83f, 0.86f),
            Rust = new Color(0.36f, 0.17f, 0.08f), White = new Color(0.8f, 0.78f, 0.73f), Yellow = new Color(1f, 0.74f, 0.06f), Red = new Color(0.86f, 0.07f, 0.04f), Orange = new Color(1f, 0.36f, 0.03f);
        static readonly Quaternion AlongX = Quaternion.Euler(0, 0, 90f);

        static (Mesh, Mesh?)? Make(string kind)
        {
            var m = new SetMesh();
            SetMesh? lamp = null;
            int at = kind.IndexOf(':'), colour = at > 0 && int.TryParse(kind.Substring(at + 1), out var c) ? Mathf.Abs(c) : 0;
            switch (at > 0 ? kind.Substring(0, at) : kind)
            {
                case "bin": Drum(m, new[] { new Color(0.05f, 0.26f, 0.72f), new Color(0.03f, 0.36f, 0.62f), new Color(0.09f, 0.18f, 0.58f) }[colour % 3]); break;
                case "tyre": Tyre(m); break;
                case "ball": Buoy(m, new[] { Orange, new Color(1f, 0.28f, 0.03f), new Color(1f, 0.44f, 0.04f), Orange }[colour % 4]); break;
                case "grill": Engine(m); break;
                case "fridge": Fridge(m, lamp = new SetMesh()); break;
                default: return null;
            }
            // (SetMesh gives its mesh on an object of its own, and the mesh goes with that: kept, switched off, for as long as the game runs)
            Mesh? Take(SetMesh? s)
            {
                if (s?.Done(null!, "junk " + kind) is not { } g)
                    return null;
                Object.DontDestroyOnLoad(g);
                g.SetActive(false);
                var mesh = g.GetComponent<MeshFilter>().sharedMesh;
                return mesh != null && mesh.vertexCount > 0 ? mesh : null;
            }
            return Take(m) is { } body ? (body, Take(lamp)) : ((Mesh, Mesh?)?)null;
        }

        static void Drum(SetMesh m, Color c)
        {
            m.M = Matrix4x4.Rotate(AlongX);
            var dark = c * 0.72f; dark.a = 1f;
            m.Turn(new Vector3(0, -0.5f, 0), new[]
            {
                (0f, 0.035f, dark), (0.365f, 0.035f, dark), (0.365f, 0f, Steel), (0.4f, 0f, Steel), (0.4f, 0.03f, Steel), (0.385f, 0.04f, c),
                (0.385f, 0.29f, c), (0.405f, 0.31f, c), (0.385f, 0.33f, c), (0.385f, 0.4f, Yellow), (0.385f, 0.6f, Yellow), (0.385f, 0.67f, c), (0.405f, 0.69f, c), (0.385f, 0.71f, c),
                (0.385f, 0.96f, c), (0.4f, 0.97f, Steel), (0.4f, 1f, Steel), (0.365f, 1f, Steel), (0.365f, 0.965f, dark), (0f, 0.965f, dark),
            }, 20);
            // bungs in the lid, a dent's rust and a run of tar: you see it roll
            foreach (float s in new[] { -1f, 1f })
            {
                m.Turn(new Vector3(0.24f, s > 0 ? 0.465f : -0.485f, 0.05f), new[] { (0.05f, 0f, Steel), (0.05f, 0.02f, Steel), (0f, 0.02f, Black) }, 8);
                m.Box(new Vector3(-0.16f, s * 0.468f, 0), new Vector3(0.3f, 0.006f, 0.09f), White, 0.002f);
            }
            for (int i = 0; i < 3; i++)
                m.Box(Quaternion.Euler(0, i * 120f, 0) * new Vector3(0.384f, 0, 0), new Vector3(0.012f, 0.17f, 0.2f), Black, 0.003f, Quaternion.Euler(0, i * 120f, 0));   // (a black mark three times round the band)
            m.Box(Quaternion.Euler(0, 60f, 0) * new Vector3(0.383f, 0.3f, 0), new Vector3(0.012f, 0.2f, 0.17f), Rust, 0.004f, Quaternion.Euler(0, 60f, 0));
            m.Box(Quaternion.Euler(0, 200f, 0) * new Vector3(0.383f, -0.32f, 0), new Vector3(0.012f, 0.24f, 0.12f), Rust, 0.004f, Quaternion.Euler(0, 200f, 0));
        }

        static void Tyre(SetMesh m)
        {
            m.M = Matrix4x4.Rotate(AlongX);
            m.Turn(new Vector3(0, -0.16f, 0), new[]
            {
                (0.235f, 0.09f, Black), (0.24f, 0.03f, Rubber), (0.265f, 0.008f, Rubber), (0.285f, 0f, White), (0.37f, 0.004f, White), (0.385f, 0.012f, Rubber), (0.42f, 0.04f, Rubber),
                (0.432f, 0.08f, Rubber), (0.432f, 0.24f, Rubber), (0.42f, 0.28f, Rubber), (0.385f, 0.308f, Rubber), (0.37f, 0.316f, White), (0.285f, 0.32f, White), (0.265f, 0.312f, Rubber),
                (0.24f, 0.29f, Rubber), (0.235f, 0.23f, Black), (0.225f, 0.16f, Black), (0.235f, 0.09f, Black),
            }, 26);
            for (int i = 0; i < 20; i++)
                foreach (float s in new[] { -1f, 1f })
                {
                    var q = Quaternion.Euler(0, i * 18f + (s > 0 ? 9f : 0f), 0);
                    m.Box(q * new Vector3(0.434f, s * 0.07f, 0), new Vector3(0.034f, 0.13f, 0.062f), Rubber * 1.5f, 0.008f, q * Quaternion.Euler(s * 24f, 0, 0));
                }
            // white blocks round the tread: one that comes straight at you shows nothing else, and the road is as black as it is
            for (int i = 0; i < 8; i++)
            {
                var q = Quaternion.Euler(0, i * 45f + 4f, 0);
                m.Box(q * new Vector3(0.44f, 0, 0), new Vector3(0.03f, 0.2f, 0.17f), White, 0.006f, q);
            }
            // somebody's chalk: a bar across either wall, so that a rolling tyre is seen to roll
            foreach (float s in new[] { -1f, 1f })
                for (int k = 0; k < 2; k++)
                {
                    var q = Quaternion.Euler(0, k * 180f, 0);
                    m.Box(q * new Vector3(0.328f, s * 0.161f, 0), new Vector3(0.1f, 0.008f, 0.12f), k == 0 ? Orange : Black, 0.002f, q);
                }
        }

        static void Buoy(SetMesh m, Color c)
        {
            m.M = Matrix4x4.Rotate(AlongX);
            var p = new List<(float, float, Color)>();
            const int N = 18;
            for (int i = 0; i <= N; i++)
            {
                float a = Mathf.PI * i / N - Mathf.PI * 0.5f, lat = Mathf.Abs(a) * Mathf.Rad2Deg;
                p.Add((Mathf.Max(0f, 0.54f * Mathf.Cos(a)), 0.54f * Mathf.Sin(a), lat < 14f || lat > 44f && lat < 62f ? White : c));
            }
            m.Turn(Vector3.zero, p, 24);
            // the neck and its iron eye at one end, a patch at the other, a seam round the middle
            m.Turn(new Vector3(0, 0.5f, 0), new[] { (0.13f, 0f, Black), (0.13f, 0.045f, Black), (0.09f, 0.06f, Black), (0f, 0.06f, Black) }, 14);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 7f, b = (i + 1) * Mathf.PI / 7f;
                if (i < 7)
                    m.Bar(new Vector3(Mathf.Cos(a) * 0.065f, 0.555f + Mathf.Sin(a) * 0.055f, 0), new Vector3(Mathf.Cos(b) * 0.065f, 0.555f + Mathf.Sin(b) * 0.055f, 0), 0.024f, Steel);
            }
            m.Turn(new Vector3(0, -0.545f, 0), new[] { (0.1f, 0f, Black), (0.1f, 0.02f, Black) }, 12);
            m.Turn(new Vector3(0, -0.012f, 0), new[] { (0.54f, 0f, Black), (0.547f, 0.006f, Black), (0.547f, 0.018f, Black), (0.54f, 0.024f, Black) }, 24);
        }

        /// <summary>A V8 without its car. In 0.9 x 0.7 x 0.6.</summary>
        static void Engine(SetMesh m)
        {
            var block = new Color(0.34f, 0.35f, 0.37f);
            m.M = Matrix4x4.identity;
            m.Box(new Vector3(0, -0.13f, 0), new Vector3(0.74f, 0.3f, 0.34f), block, 0.03f);
            m.Box(new Vector3(0, -0.31f, 0), new Vector3(0.66f, 0.08f, 0.24f), Black, 0.02f);   // (the sump)
            foreach (float s in new[] { -1f, 1f })
            {
                var q = Quaternion.Euler(s * 42f, 0, 0);
                m.Box(new Vector3(0, 0.04f, s * 0.15f), new Vector3(0.72f, 0.26f, 0.16f), Steel, 0.02f, q);
                m.Box(q * new Vector3(0, 0.2f, 0) + new Vector3(0, 0.02f, s * 0.06f), new Vector3(0.7f, 0.09f, 0.17f), Red, 0.03f, q);
                for (int i = 0; i < 4; i++)
                {
                    float x = -0.27f + i * 0.18f;
                    m.Box(q * new Vector3(x, 0.25f, 0) + new Vector3(0, 0.02f, s * 0.06f), new Vector3(0.1f, 0.02f, 0.03f), Chrome, 0.004f, q);
                    // a pipe out of every cylinder, into one along the side
                    m.Bar(new Vector3(x, 0.03f, s * 0.24f), new Vector3(x - 0.03f, -0.08f, s * 0.285f), 0.055f, Rust);
                }
                m.Bar(new Vector3(-0.4f, -0.11f, s * 0.272f), new Vector3(0.36f, -0.09f, s * 0.272f), 0.07f, Rust);
            }
            // the air filter on top: a flat round tin
            m.Turn(new Vector3(-0.04f, 0.19f, 0), new[] { (0.08f, 0f, Black), (0.2f, 0.03f, Black), (0.21f, 0.04f, Chrome), (0.21f, 0.1f, Chrome), (0.19f, 0.13f, Chrome), (0.05f, 0.14f, Chrome), (0.03f, 0.158f, Black), (0f, 0.158f, Black) }, 18);
            // pulleys and a fan's stump in front, the bell behind
            m.M = Matrix4x4.TRS(new Vector3(0.37f, 0, 0), Quaternion.Euler(0, 0, -90f), Vector3.one);
            foreach (var (y, z, r) in new[] { (-0.12f, 0f, 0.13f), (0.1f, -0.02f, 0.1f), (0.03f, 0.19f, 0.065f) })
                m.Turn(new Vector3(-y, 0, z), new[] { (r, 0f, Black), (r, 0.015f, Chrome), (r * 0.82f, 0.03f, Black), (r, 0.045f, Chrome), (r, 0.06f, Chrome), (r * 0.4f, 0.06f, Yellow), (0f, 0.065f, Yellow) }, 16);
            m.M = Matrix4x4.TRS(new Vector3(-0.36f, -0.1f, 0), AlongX, Vector3.one);
            m.Turn(Vector3.zero, new[] { (0.2f, 0f, block), (0.22f, 0.04f, block), (0.22f, 0.075f, block), (0.1f, 0.08f, Black), (0f, 0.085f, Black) }, 16);
        }

        /// <summary>The fridge, on its back: 1.9 long, 0.8 high, 0.85 deep; the door is up. It goes over and over, so every side says the same.</summary>
        static void Fridge(SetMesh m, SetMesh lamp)
        {
            m.M = Matrix4x4.identity;
            m.Box(new Vector3(0, -0.04f, 0), new Vector3(1.88f, 0.7f, 0.83f), White, 0.05f);
            foreach (var (x, len) in new[] { (-0.63f, 0.58f), (0.31f, 1.24f) })   // (freezer above, the rest below)
                m.Box(new Vector3(x, 0.345f, 0), new Vector3(len, 0.09f, 0.83f), White, 0.035f);
            m.Box(new Vector3(-0.327f, 0.3f, 0), new Vector3(0.03f, 0.1f, 0.8f), Black, 0f);
            foreach (var (x, len) in new[] { (-0.52f, 0.24f), (-0.06f, 0.4f) })
            {
                m.Bar(new Vector3(x - len * 0.5f, 0.425f, 0.33f), new Vector3(x + len * 0.5f, 0.425f, 0.33f), 0.045f, Chrome, 0.01f);
                foreach (float s in new[] { -1f, 1f })
                    m.Bar(new Vector3(x + s * len * 0.45f, 0.37f, 0.33f), new Vector3(x + s * len * 0.45f, 0.425f, 0.33f), 0.035f, Chrome);
            }

            // red and black round either end, sides, top and bottom: a slanted bar is a warning everywhere
            void Side(Quaternion turn, float off, float wide)
            {
                m.M = Matrix4x4.TRS(Vector3.zero, turn, Vector3.one) * Matrix4x4.Translate(new Vector3(0, off, 0));   // (on it: y is out, x along the fridge)
                foreach (float e in new[] { -1f, 1f })
                {
                    m.Box(new Vector3(e * 0.8f, 0, 0), new Vector3(0.24f, 0.012f, wide), Red, 0.002f);
                    int n = 4;
                    for (int i = 0; i < n; i++)
                    {
                        float z = (i - (n - 1) * 0.5f) * wide / n, hz = wide / n * 0.26f, sl = 0.05f;
                        m.Quad(new Vector3(e * 0.8f - 0.12f, 0.0075f, z - hz - sl), new Vector3(e * 0.8f + 0.12f, 0.0075f, z - hz + sl), new Vector3(e * 0.8f + 0.12f, 0.0075f, z + hz + sl), new Vector3(e * 0.8f - 0.12f, 0.0075f, z + hz - sl), Vector3.up, Black);
                    }
                }
                Skull(m, 0.0075f, Mathf.Min(wide, 0.8f) * 0.95f);
            }
            Side(Quaternion.identity, 0.392f, 0.76f);
            Side(Quaternion.Euler(180f, 0, 0), 0.392f, 0.76f);
            Side(Quaternion.Euler(90f, 0, 0), 0.418f, 0.62f);
            Side(Quaternion.Euler(-90f, 0, 0), 0.418f, 0.62f);
            m.M = Matrix4x4.identity;
            // two chains round it, so that the door stays shut
            foreach (float x in new[] { -0.5f, 0.56f })
            {
                var loop = new[] { new Vector2(0.41f, -0.435f), new Vector2(0.41f, 0.435f), new Vector2(-0.41f, 0.435f), new Vector2(-0.41f, -0.435f) };
                for (int k = 0; k < 4; k++)
                {
                    Vector2 a = loop[k], b = loop[(k + 1) % 4];
                    int links = 9;
                    for (int i = 0; i < links; i++)
                    {
                        Vector2 p = Vector2.Lerp(a, b, i / (float)links), q = Vector2.Lerp(a, b, (i + 1.15f) / links);
                        m.Bar(new Vector3(x + (i % 2 == 0 ? 0.012f : -0.012f), p.x, p.y), new Vector3(x + (i % 2 == 0 ? 0.012f : -0.012f), q.x, q.y), i % 2 == 0 ? 0.045f : 0.032f, Steel * 0.7f);
                    }
                }
            }
            // a lamp in a cage at each end
            foreach (float s in new[] { -1f, 1f })
            {
                m.M = lamp.M = Matrix4x4.TRS(new Vector3(s * 0.94f, 0, 0), Quaternion.Euler(0, 0, -s * 90f), Vector3.one);
                m.Turn(Vector3.zero, new[] { (0.16f, 0f, Black), (0.16f, 0.02f, Black), (0.12f, 0.03f, Black) }, 14);
                lamp.Turn(new Vector3(0, 0.02f, 0), new[] { (0.12f, 0f, White), (0.115f, 0.04f, White), (0.08f, 0.075f, White), (0f, 0.09f, White) }, 14);
                foreach (float a in new[] { 0f, 90f })
                {
                    var q = Quaternion.Euler(0, a, 0);
                    m.Bar(q * new Vector3(-0.14f, 0.02f, 0), q * new Vector3(-0.09f, 0.11f, 0), 0.014f, Black);
                    m.Bar(q * new Vector3(-0.09f, 0.11f, 0), q * new Vector3(0.09f, 0.11f, 0), 0.014f, Black);
                    m.Bar(q * new Vector3(0.09f, 0.11f, 0), q * new Vector3(0.14f, 0.02f, 0), 0.014f, Black);
                }
            }
        }

        /// <summary>A skull stencilled in black at the height y, `high` across; its crown toward -x.</summary>
        static void Skull(SetMesh m, float y, float high)
        {
            void Blob(float x, float z, float rx, float rz, Color c, float up, int n = 14)
            {
                var o = new Vector3(x * high, y + up, z * high);
                for (int i = 0; i < n; i += 2)
                {
                    Vector3 P(int k) { float a = k * Mathf.PI * 2f / n; return o + new Vector3(Mathf.Cos(a) * rx * high, 0, Mathf.Sin(a) * rz * high); }
                    m.Quad(o, P(i), P(i + 1), P(i + 2), Vector3.up, c);
                }
            }
            Blob(-0.1f, 0, 0.34f, 0.38f, Black, 0f, 20);
            m.Quad(new Vector3(0.12f * high, y, -0.2f * high), new Vector3(0.42f * high, y, -0.17f * high), new Vector3(0.42f * high, y, 0.17f * high), new Vector3(0.12f * high, y, 0.2f * high), Vector3.up, Black);
            foreach (float s in new[] { -1f, 1f })
                Blob(0.0f, s * 0.16f, 0.105f, 0.1f, Red, 0.004f);
            m.Quad(new Vector3(0.1f * high, y + 0.004f, 0), new Vector3(0.21f * high, y + 0.004f, -0.05f * high), new Vector3(0.19f * high, y + 0.004f, 0), new Vector3(0.21f * high, y + 0.004f, 0.05f * high), Vector3.up, White);
            for (int i = -1; i <= 1; i++)
                m.Quad(new Vector3(0.28f * high, y + 0.004f, i * 0.09f * high - 0.012f * high), new Vector3(0.42f * high, y + 0.004f, i * 0.09f * high - 0.012f * high), new Vector3(0.42f * high, y + 0.004f, i * 0.09f * high + 0.012f * high), new Vector3(0.28f * high, y + 0.004f, i * 0.09f * high + 0.012f * high), Vector3.up, White);
        }
    }
}
