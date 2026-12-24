using SmuckoDome.Game.World;
using UnityEngine;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>Steam, dust and water as flat cartoon shapes that always face the camera: a puff (a clump of curls, lit from above, with a
    /// soft rim) and a streak (a drop pulled out along its way). One quad each; what moves them is the caller's.</summary>
    public static class SoftPuff
    {
        static readonly int ColorId = Shader.PropertyToID("_BaseColor");
        static Mesh? _quad;

        /// <summary>A square 2 x 2 facing -z.</summary>
        public static Mesh Quad
        {
            get
            {
                if (_quad != null)
                    return _quad;
                _quad = new Mesh { name = "soft_quad" };
                _quad.SetVertices(new[] { new Vector3(-1, -1, 0), new Vector3(1, -1, 0), new Vector3(1, 1, 0), new Vector3(-1, 1, 0) });
                _quad.SetUVs(0, new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
                _quad.SetNormals(new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back });
                _quad.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
                _quad.RecalculateBounds();
                return _quad;
            }
        }

        /// <summary>A puff's (or a streak's) see-through material in colour c.</summary>
        public static Material Mat(Color c, string name, bool streak = false)
        {
            c.a = Mathf.Min(c.a, 0.99f);
            var m = Mats.Unlit(c, name, true);
            m.SetTexture("_BaseMap", streak ? Streak() : Puff());
            return m;
        }

        static Texture2D Puff()
        {
            if (Pics.Find("soft_puff") is { } had)
                return had;
            const int N = 128;
            var sheet = new Pics.Sheet<Color>(N * N, px =>
            {
                Pics.Rows(N, y =>
                {
                    for (int x = 0; x < N; x++)
                    {
                        var p = new Vector2((x + 0.5f) / N * 2f - 1f, (y + 0.5f) / N * 2f - 1f);
                        // curls round a middle: how deep inside the clump, and how far down its own curl
                        float deep = 0.56f - p.magnitude, low = p.y;
                        for (int k = 0; k < 8; k++)
                        {
                            float a = k * Mathf.PI / 4f + 0.35f * RockMesh.Hash(k, 1, 8801), r = 0.27f + 0.12f * RockMesh.Hash(k, 2, 8801);
                            var c = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (0.9f - r);
                            float d = r - (p - c).magnitude;
                            if (d > deep)
                            {
                                deep = d;
                                low = (p.y - c.y) * 1.6f + c.y * 0.5f;
                            }
                        }
                        float g = Mathf.Lerp(0.74f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.42f, -0.05f, low)));
                        px[y * N + x] = new Color(g, g, Mathf.Min(1f, g * 1.03f), Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.02f, 0.13f, deep)));
                    }
                });
            });
            return Tex("soft_puff", N, N, sheet);
        }

        static Texture2D Streak()
        {
            if (Pics.Find("soft_streak") is { } had)
                return had;
            const int W = 48, H = 128;
            var sheet = new Pics.Sheet<Color>(W * H, px =>
            {
                Pics.Rows(H, y =>
                {
                    for (int x = 0; x < W; x++)
                    {
                        float u = Mathf.Abs((x + 0.5f) / W * 2f - 1f), v = (y + 0.5f) / H;
                        // round at its head (v = 1), drawn out to nothing at its tail
                        float half = v > 0.8f ? Mathf.Sqrt(Mathf.Max(0f, 1f - (v - 0.8f) * (v - 0.8f) / 0.04f)) : Mathf.Pow(v / 0.8f, 0.75f);
                        float d = half * 0.86f - u, g = Mathf.Lerp(0.8f, 1.35f, Mathf.InverseLerp(0.3f, 0.6f, d));
                        px[y * W + x] = new Color(Mathf.Min(1f, g), Mathf.Min(1f, g), Mathf.Min(1f, g), Mathf.SmoothStep(0f, 1f, d / 0.28f) * Mathf.Min(1f, v * 4f));
                    }
                });
            });
            return Tex("soft_streak", W, H, sheet);
        }

        static Texture2D Tex(string name, int w, int h, Pics.Sheet<Color> px)
            => Pics.Of(name, px, () => new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp });

        static Quaternion _eye = Quaternion.identity;
        static Vector3 _from;
        static int _frame = -1;

        /// <summary>(tests) the camera has moved within a frame.</summary>
        public static void LookAgain() => _frame = -1;

        static void Look()
        {
            if (_frame == Time.frameCount)
                return;
            _frame = Time.frameCount;
            var c = Camera.main;
            if (c == null)
                return;
            _eye = c.transform.rotation;
            _from = c.transform.position;
        }

        /// <summary>Turn a puff to the camera, rolled by `roll` degrees. One that comes near the camera is drawn smaller, down to nothing (NearFade: nobody drives
        /// blind through a cloud), so its size is set before, every time. thick: weather, that's meant to be driven through.</summary>
        public static void Face(Transform t, float roll, bool thick = false)
        {
            Look();
            t.rotation = _eye * Quaternion.Euler(0, 0, roll);
            if (thick)
                return;
            float d = Vector3.Distance(t.position, _from);
            if (d >= 25f)
                return;
            var s = t.lossyScale;
            float k = SmuckoDome.Game.World.NearFade.Of(Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y)) * 0.8f, d);
            if (k < 1f)
                t.localScale *= Mathf.Max(k, 0.001f);
        }

        /// <summary>How big (1 = as it is) a loose piece at `at` (world) that reaches r is drawn: down to nothing before the camera's in it, like the puffs. For what flies over the
        /// road, not for a body that hits you. column: something that stands from the ground up, whatever its middle's height.</summary>
        public static float Near(Vector3 at, float r, bool column = false)
        {
            Look();
            var d = at - _from;
            if (column)
                d.y = 0f;
            return SmuckoDome.Game.World.NearFade.Of(r, d.magnitude);
        }

        /// <summary>Lay a streak along `way` (world), as flat to the camera as that allows: w its half width, len its half length.</summary>
        public static void Lay(Transform t, Vector3 way, float w, float len)
        {
            Look();
            var to = t.position - _from;
            var n = Vector3.ProjectOnPlane(to, way);
            if (way.sqrMagnitude < 1e-8f || n.sqrMagnitude < 1e-6f)
                t.rotation = _eye;
            else
                t.rotation = Quaternion.LookRotation(n, way);
            // (thinner as the camera comes near any part of it)
            var along = way.sqrMagnitude < 1e-8f ? Vector3.up : way.normalized;
            float d = Vector3.Distance(_from, t.position + along * Mathf.Clamp(Vector3.Dot(_from - t.position, along), -len, len));
            float k = SmuckoDome.Game.World.NearFade.Of(w, d);
            t.localScale = new Vector3(w * k, len, 1f);
        }

        /// <summary>This one's own see-through-ness (0..1 of its material's), (calm) on its way to a: it never appears or goes at a stroke (Calm.cs). Returns what it is now.</summary>
        public static float Fade(Renderer r, MaterialPropertyBlock b, float a)
        {
            a = Calm.Puff(r, Mathf.Clamp01(a));
            var c = r.sharedMaterial.GetColor(ColorId);
            c.a *= a;
            b.Clear();
            b.SetColor(ColorId, c);
            r.SetPropertyBlock(b);
            return a;
        }
    }
}
