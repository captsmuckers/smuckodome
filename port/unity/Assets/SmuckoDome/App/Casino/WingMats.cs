using UnityEngine;
using Mats = SmuckoDome.Game.World.Mats;

namespace SmuckoDome.App.Lobby
{
    /// <summary>The few materials the Rec Room's machines share (2026-12-23): brass, dark wood, lacquer, glass, painted parts (vertex
    /// colours) and light (vertex colours, unlit). Made once.</summary>
    internal static class WingMats
    {
        static Material? _brass, _steel, _wood, _paint, _light, _glow, _glass, _dark, _brick, _plastic;
        static Texture2D? _grain;

        static Material Metal(Color c, float smooth, string name)
        {
            var m = Mats.Lit(c, name);
            m.SetFloat("_Metallic", 0.75f);
            m.SetFloat("_Smoothness", smooth);
            Mats.Glow(m, c * 0.10f);   // (the room has nothing to mirror: a metal without this is black)
            return m;
        }

        public static Material Brass => _brass != null ? _brass : _brass = Metal(new Color(0.80f, 0.56f, 0.24f), 0.72f, "wing brass");
        public static Material Steel => _steel != null ? _steel : _steel = Metal(new Color(0.55f, 0.57f, 0.60f), 0.70f, "wing steel");

        /// <summary>Dark walnut with its grain along the part.</summary>
        public static Material Wood
        {
            get
            {
                if (_wood != null)
                    return _wood;
                _wood = Mats.Lit(new Color(0.42f, 0.22f, 0.12f), "wing wood");
                _wood.mainTexture = Grain();
                _wood.SetFloat("_Smoothness", 0.55f);
                return _wood;
            }
        }

        /// <summary>The same boards in another stain.</summary>
        public static Material Boards(Color c, float smooth, string name)
        {
            var m = Mats.Lit(c, name);
            m.mainTexture = Grain();
            m.SetFloat("_Smoothness", smooth);
            return m;
        }

        /// <summary>A nearly black lining (the inside of a cabinet).</summary>
        public static Material Dark
        {
            get
            {
                if (_dark != null)
                    return _dark;
                _dark = Mats.Lit(new Color(0.025f, 0.02f, 0.025f), "wing lining");
                _dark.SetFloat("_Smoothness", 0.2f);
                return _dark;
            }
        }

        public static Material Lacquer(Color c, string name)
        {
            var m = Mats.Lit(c, name);
            m.SetFloat("_Smoothness", 0.86f);
            return m;
        }

        /// <summary>Painted parts: lit, in the mesh's own colours.</summary>
        public static Material Paint => _paint != null ? _paint : _paint = Mats.VertexLit();
        /// <summary>Lit windows, lamp heads, a night sky: unlit, in the mesh's own colours.</summary>
        public static Material Lum => _light != null ? _light : _light = Mats.VertexUnlit(Color.white, "wing light");

        /// <summary>Light that falls on things: added to what is behind it.</summary>
        public static Material Glow
        {
            get
            {
                if (_glow != null)
                    return _glow;
                _glow = Mats.VertexUnlit(Color.white, "wing glow");
                Mats.SetClear(_glow, true, 5);
                return _glow;
            }
        }

        public static Material Glass
        {
            get
            {
                if (_glass != null)
                    return _glass;
                _glass = Mats.Lit(new Color(0.75f, 0.88f, 1.0f, 0.06f), "wing glass");
                _glass.SetFloat("_Smoothness", 0.96f);
                _glass.renderQueue += 20;
                return _glass;
            }
        }

        /// <summary>Black bin-bag plastic (vertex colours can't shine).</summary>
        public static Material Plastic => _plastic != null ? _plastic : _plastic = Lacquer(new Color(0.045f, 0.048f, 0.055f), "wing plastic");

        /// <summary>Old brickwork (made here, 256 x 256, tiles; 8 courses to a tile): every brick its own red, sooty joints.</summary>
        public static Material Brick
        {
            get
            {
                if (_brick != null)
                    return _brick;
                const int N = 256, Rows = 8, Cols = 4;
                var px = new Color32[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        int row = y * Rows / N, off = row % 2 * (N / Cols / 2), col = (x + off) % N * Cols / N;
                        float fy = y % (N / Rows), fx = (x + off) % (N / Cols), e = Mathf.Min(Mathf.Min(fy, N / Rows - 1 - fy), Mathf.Min(fx, N / Cols - 1 - fx));
                        int h = (row * 73 + col * 151 + 29) % 97;
                        float k = 0.72f + 0.38f * h / 97f + 0.10f * (((x * 31 + y * 57) ^ (x * y)) % 13) / 13f;
                        var c = h % 11 == 0 ? new Color(0.30f, 0.17f, 0.14f) : new Color(0.52f, 0.235f, 0.165f);
                        c *= k * (e < 2f ? 1f : fy > N / Rows - 5 ? 1.18f : 1f);
                        if (e < 1.5f)
                            c = new Color(0.21f, 0.18f, 0.165f);
                        c.a = 1f;
                        px[y * N + x] = c;
                    }
                var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "wing brick", wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
                t.SetPixels32(px);
                t.Apply(true, true);
                _brick = Mats.Lit(new Color(0.80f, 0.76f, 0.76f), "wing brick");
                _brick.mainTexture = t;
                _brick.SetFloat("_Smoothness", 0.22f);
                return _brick;
            }
        }

        /// <summary>Wood grain (made here, 256 x 256, tiles): long streaks along u with a slow wander, a few dark pores.</summary>
        static Texture2D Grain()
        {
            if (_grain != null)
                return _grain;
            const int N = 256;
            var px = new Color32[N * N];
            var r = new System.Random(5);
            var line = new float[N];
            for (int o = 1; o <= 32; o *= 2)
            {
                float ph = (float)r.NextDouble() * 6.28f;
                for (int y = 0; y < N; y++)
                    line[y] += Mathf.Sin(y * 6.2832f / N * o * 2 + ph + Mathf.Sin(y * 6.2832f / N * o) * 1.6f) / Mathf.Sqrt(o) * 0.5f;
            }
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float w = Mathf.Sin(x * 6.2832f / N) * 5f + Mathf.Sin(x * 6.2832f / N * 2f + 1.3f) * 2.5f;
                    float yy = Mathf.Repeat(y + w, N);
                    int a = (int)yy % N, b = (a + 1) % N;
                    float v = Mathf.Lerp(line[a], line[b], yy - Mathf.Floor(yy));
                    float k = 0.80f + 0.17f * v;
                    if (((a * 7919 + 13) % 41) == 0)
                        k -= 0.16f * Mathf.Max(0f, Mathf.Sin(x * 6.2832f / N * 3f + a));
                    byte g = (byte)Mathf.Clamp(k * 255f, 40f, 255f);
                    px[y * N + x] = new Color32(g, g, g, 255);
                }
            _grain = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "wing grain", wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
            _grain.SetPixels32(px);
            _grain.Apply(true, true);
            return _grain;
        }

        /// <summary>A small lamp inside a cabinet: it reaches the stage and nothing behind the cabinet (a room lamp's eight places per
        /// surface are full enough).</summary>
        public static Light Lamp(Transform parent, Vector3 at, Color c, float power, float range)
        {
            var g = new GameObject("wing lamp");
            g.transform.SetParent(parent, false);
            g.transform.localPosition = at;
            var l = g.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = c;
            l.intensity = power;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }

        /// <summary>A burst of little flat bits (rubber, splinters, leaves): thrown once at every Play.</summary>
        public static ParticleSystem Bits(Transform parent, string name, int n, Color a, Color b, float speed, float size, float life, float gravity, float radius)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 0.1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
            main.startRotation3D = true;
            main.startRotationX = main.startRotationY = main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(a, b);
            main.gravityModifier = gravity;
            main.maxParticles = n;
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)n) });
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = radius;
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.separateAxes = true;
            rot.x = rot.y = rot.z = new ParticleSystem.MinMaxCurve(-3.5f, 3.5f);
            var lim = ps.limitVelocityOverLifetime;
            lim.enabled = true;
            lim.drag = 1.6f;
            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1), new Keyframe(0.75f, 1), new Keyframe(1, 0)));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Lum;
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = Bit();
            r.alignment = ParticleSystemRenderSpace.World;
            return ps;
        }

        static Mesh? _bit;

        static Mesh Bit()
        {
            if (_bit != null)
                return _bit;
            _bit = new Mesh { name = "bit" };
            _bit.vertices = new[] { new Vector3(-0.5f, -0.28f, 0), new Vector3(0.38f, -0.34f, 0.08f), new Vector3(0.5f, 0.2f, 0), new Vector3(-0.3f, 0.36f, 0.1f) };
            _bit.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            _bit.triangles = new[] { 0, 1, 2, 0, 2, 3, 2, 1, 0, 3, 2, 0 };
            _bit.RecalculateNormals();
            return _bit;
        }
    }
}
