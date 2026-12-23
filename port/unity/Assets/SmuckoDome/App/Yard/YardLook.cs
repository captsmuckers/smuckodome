using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace SmuckoDome.App.Yard
{
    /// <summary>
    /// THE YARD's evening (2026-12-23): blue hour behind a roadhouse. A painted sky, the last light low from the west, haze that
    /// swallows the far roofs. Only on a peer that draws, and only while its viewer is up in the yard: SMUCKO'S keeps its own light
    /// (<see cref="LobbyMode.ClientFrame"/> takes this off before the casino saves what it finds and puts it back after), and a
    /// game that follows starts from the game's usual day (the look goes with the yard, or when the next one's comes).
    /// </summary>
    public sealed class YardLook
    {
        /// <summary>ArtLook's exposure for the yard's evening.</summary>
        public const string Place = "yard";
        static readonly Color Haze = new Color(0.25f, 0.29f, 0.45f);
        /// <summary>Toward the afterglow (Unity axes; west, a little to the south: over the garage).</summary>
        public static readonly Vector3 Glow = new Vector3(-0.92f, 0.1f, -0.38f).normalized;

        static readonly GdDict<string, object?> Evening = new GdDict<string, object?>
        {
            ["horizon"] = Lum(Haze), ["fog"] = Lum(Haze), ["fog_begin"] = 34.0, ["fog_end"] = 155.0,
            ["sun"] = 0.85, ["sun_color"] = Lum(new Color(1f, 0.56f, 0.34f)), ["sun_rot"] = new List<object?> { -21.0, -67.5, 0.0 },
            ["amb_sky"] = Lum(new Color(0.56f, 0.66f, 1.1f)), ["amb_side"] = Lum(new Color(0.76f, 0.64f, 0.74f)), ["amb_ground"] = Lum(new Color(0.4f, 0.31f, 0.28f)),
        };

        static List<object?> Lum(Color c) => new List<object?> { (double)c.r, (double)c.g, (double)c.b };

        readonly SceneLook _look = new SceneLook();
        readonly Transform _root;
        GameObject? _sky;
        bool _first, _gone;

        /// <summary>The evening is on, on this machine.</summary>
        public bool On { get; private set; }

        public YardLook(Transform root)
        {
            _root = root;
            if (!Build.Draws)
                return;
            _first = true;   // (from the yard's first picture on: a game that just ended has put its own light back by then)
            RenderPipelineManager.beginContextRendering += First;
        }

        void First(ScriptableRenderContext ctx, List<UnityEngine.Camera> cams)
        {
            Unhook();
            if (_root != null && ArtLook.Place == "")
                Set(true);
        }

        void Unhook()
        {
            if (_first)
                RenderPipelineManager.beginContextRendering -= First;
            _first = false;
        }

        public void Set(bool on)
        {
            if (on == On || (on && _gone) || !(Build.Draws || SceneLook.Lab) || (on && _first))
                return;
            On = on;
            if (on)
            {
                _look.Apply(Evening);
                ArtLook.Place = Place;
            }
            else
            {
                _look.Restore();
                if (ArtLook.Place == Place)
                    ArtLook.Place = "";
            }
            if (on && _sky == null && Build.Draws)
                _sky = Dome(_root);
            if (_sky != null)
                _sky.SetActive(on);
        }

        /// <summary>The yard goes: the day is back.</summary>
        public void Dispose()
        {
            Unhook();
            _gone = true;
            Set(false);
        }

        // ------------------------------------------------------------------ the sky

        const int W = 512, H = 160;
        const float Low = -0.12f, Bend = 1.7f;   // (more of the picture near the horizon)
        static Texture2D? _pic;

        /// <summary>The evening sky's colour that way (Unity axes; also what a puddle shows).</summary>
        public static Color SkyAt(Vector3 d)
        {
            d.Normalize();
            float up = Mathf.Clamp01(d.y);
            var flat = new Vector2(d.x, d.z).normalized;
            float west = Mathf.Clamp01(Vector2.Dot(flat, new Vector2(Glow.x, Glow.z).normalized) * 0.5f + 0.5f);
            west = west * west * west;
            var c = Color.Lerp(Haze, new Color(0.13f, 0.2f, 0.46f), Mathf.SmoothStep(0f, 1f, up / 0.3f));
            c = Color.Lerp(c, new Color(0.035f, 0.06f, 0.2f), Mathf.SmoothStep(0f, 1f, (up - 0.12f) / 0.7f));
            // the last strip: violet over rose over orange, only toward the west
            c = Color.Lerp(c, new Color(0.42f, 0.24f, 0.46f), west * 0.8f * Mathf.Exp(-up * up / 0.05f));
            c = Color.Lerp(c, new Color(0.95f, 0.4f, 0.3f), west * Mathf.Exp(-up * up / 0.009f));
            c = Color.Lerp(c, new Color(1.15f, 0.62f, 0.26f), west * west * Mathf.Exp(-up * up / 0.0016f));
            return c;
        }

        static float Fbm(float x, float y)
        {
            float s = 0f, a = 0.5f;
            for (int i = 0; i < 4; i++, a *= 0.5f, x = x * 2.03f + 17f, y = y * 2.03f + 9f)
                s += a * Mathf.PerlinNoise(x, y);
            return s;
        }

        static Texture2D Picture()
        {
            if (_pic != null)
                return _pic;
            var px = new Color[W * H];
            for (int j = 0; j < H; j++)
                for (int i = 0; i < W; i++)
                {
                    float up = Mathf.Lerp(Low, 1f, Mathf.Pow((j + 0.5f) / H, Bend)), az = (i + 0.5f) / W * Mathf.PI * 2f, flat = Mathf.Sqrt(Mathf.Max(0f, 1f - up * up));
                    var d = new Vector3(Mathf.Cos(az) * flat, up, Mathf.Sin(az) * flat);
                    var c = SkyAt(d);
                    if (up > 0.01f)
                    {
                        // long thin clouds, flat to the horizon, lit from under where the sun went (noise on a cylinder: no seam)
                        float f = Fbm(100f + d.x * 2.2f + up * 3f, 100f + d.z * 2.2f + up * 22f);
                        float k = Mathf.SmoothStep(0.5f, 0.68f, f) * Mathf.SmoothStep(0.01f, 0.08f, up) * (1f - Mathf.SmoothStep(0.3f, 0.7f, up)) * 0.75f;
                        float west = Mathf.Pow(Mathf.Clamp01(Vector3.Dot(d, Glow) * 0.5f + 0.5f), 5f);
                        c = Color.Lerp(c, Color.Lerp(new Color(0.13f, 0.14f, 0.28f), new Color(1.0f, 0.42f, 0.34f), west * (1f - up)), k);
                    }
                    c.a = 1f;
                    px[j * W + i] = c;
                }
            _pic = new Texture2D(W, H, TextureFormat.RGBAHalf, false) { name = "yard_sky", wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp };
            for (int i = 0; i < px.Length; i++)
                px[i] = px[i].linear;
            _pic.SetPixels(px);
            _pic.Apply(false, true);
            return _pic;
        }

        static GameObject Dome(Transform root)
        {
            var src = Resources.Load<Material>(Mats.Dir + "PaintedSky");
            var m = new Material(src) { name = "yard_sky" };
            m.SetTexture("_BaseMap", Picture());
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            const int Nu = 64, Nv = 24;
            for (int j = 0; j <= Nv; j++)
                for (int i = 0; i <= Nu; i++)
                {
                    float tv = (float)j / Nv, up = Mathf.Lerp(Low, 1f, Mathf.Pow(tv, Bend)), a = (float)i / Nu * Mathf.PI * 2f, flat = Mathf.Sqrt(Mathf.Max(0f, 1f - up * up));
                    v.Add(new Vector3(Mathf.Cos(a) * flat, up, Mathf.Sin(a) * flat) * 600f);
                    uv.Add(new Vector2((float)i / Nu, tv));
                    if (i == Nu || j == Nv)
                        continue;
                    int q = j * (Nu + 1) + i;
                    t.AddRange(new[] { q, q + 1, q + Nu + 2, q, q + Nu + 2, q + Nu + 1 });
                }
            var mesh = new Mesh { name = "yard sky" };
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(t, 0);
            var g = new GameObject("sky");
            g.transform.SetParent(root, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return g;
        }
    }
}
