using System.Collections.Generic;
using UnityEngine;

namespace SmuckoDome.Game.World
{
    /// <summary>
    /// An explosion (2026-12-23): a warm orange core that is there at once and fades within half a second, a ring running out over the ground, chips and
    /// earth thrown outwards, and a scorch mark that stays for a while; the pack's smoke and sparks come with it (FxTable.Clouds). One rise and one fall of brightness, no white frame, no second flash, never more
    /// than about a quarter of the picture however near it is. <see cref="FxTable"/> allows two within two seconds (FxLimit); one more is <see cref="Warn"/>: the
    /// same ring, chips and mark without the core, glowing orange-red, so that it's seen and read as danger without a flash. Visual only.
    /// </summary>
    public sealed class FxBlast : MonoBehaviour
    {
        /// <summary>The row's name in <see cref="FxTable.Rows"/> (made here, no pack).</summary>
        public const string Name = "blast";

        /// <summary>
        /// How strong explosions are, 0..1: THE one place. 1: as described above. 0: the packs' effects, tamed (<see cref="FxTable.Tamed"/>), what the
        /// game had on 2026-12-23. For the setting "Reduce flashing".
        /// </summary>
        public static float Strength = 1f;

        /// <summary>Seconds: the core's rise and its fade; the ring's rise when there's no core; how long a ring and a mark last.</summary>
        public const float Rise = 0.07f, Fall = 0.5f, WarnRise = 0.15f, RingLife = 1.3f, MarkLife = 7f;
        /// <summary>The core's and the ring's width in the picture at most, in parts of its height.</summary>
        public const float CoreWide = 0.5f, RingWide = 0.9f;
        const int MostMarks = 16;

        static readonly Color Core = new Color(1.5f, 0.95f, 0.35f), Hot = new Color(1f, 0.38f, 0.07f), Burnt = new Color(0.05f, 0.04f, 0.035f);
        static Texture2D? _glow, _smudge;
        static Mesh? _hoop, _rim, _quad;
        static readonly List<FxBlast> _marks = new List<FxBlast>();

        Transform? _core, _ring, _edge, _mark;
        Material? _coreM, _ringM, _edgeM, _markM;
        float _t, _r, _ringR, _strong;
        bool _warn;

        /// <summary>The core's brightness t seconds after it went off, 0..1: up at once, down once.</summary>
        public static float CoreAt(float t) => t <= 0f ? 0f : t < Rise ? t / Rise : 1f - Mathf.SmoothStep(0f, 1f, (t - Rise) / Fall);

        /// <summary>The ring's: with a core it comes up with it, alone a little softer; it fades slowly.</summary>
        public static float RingAt(float t, bool warn)
        {
            float up = warn ? WarnRise : Rise, stay = warn ? 0.45f : 0f;
            return t <= 0f ? 0f : t < up ? t / up : 1f - Mathf.SmoothStep(0f, 1f, (t - up - stay) / (RingLife - up - stay));
        }

        /// <summary>A radius no wider in the picture than `wide` of its height (d: metres from the lens, fov: upright, degrees).</summary>
        public static float Capped(float r, float d, float fov, float wide) => Mathf.Min(r, Mathf.Max(0f, d) * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * wide);

        /// <summary>It goes off at `at` (Unity space), its core r metres in radius.</summary>
        public static GameObject Boom(Vector3 at, float r, bool mark = true) => Make(at, r, false, mark);

        /// <summary>One over the limit: no core, a broad orange-red ring with a low rim, chips and the mark.</summary>
        public static GameObject Warn(Vector3 at, float r, bool mark = true) => Make(at, r, true, mark);

        static GameObject Make(Vector3 at, float r, bool warn, bool mark)
        {
            r = Mathf.Clamp(r, 0.3f, 5f);
            var g = new GameObject(warn ? "fx blast ring" : "fx blast");
            g.transform.position = at;
            var b = g.AddComponent<FxBlast>();
            b._warn = warn;
            b._r = r;
            b._ringR = r * 1.7f;
            b._strong = Mathf.Clamp01(Strength);
            var (ground, up) = Ground(at);
            var lie = Quaternion.FromToRotation(Vector3.up, up);
            if (!warn)
                b._core = b.Part("core", Quad(), out b._coreM, Core, Glow());
            b._ring = b.Part("ring", Hoop(), out b._ringM, Hot, null);
            b._ring.SetPositionAndRotation(ground + up * 0.07f, lie);
            b._edge = b.Part("rim", Rim(), out b._edgeM, Hot, null);
            b._edge.SetPositionAndRotation(ground + up * 0.02f, lie);
            if (mark)
            {
                b._mark = b.Part("scorch", Quad(), out b._markM, Burnt, Smudge());
                b._mark.SetPositionAndRotation(ground + up * 0.03f, lie * Quaternion.Euler(90f, Random.Range(0f, 360f), 0f));
                b._mark.localScale = Vector3.one * r * 2.4f;
                _marks.RemoveAll(m => m == null);
                if (_marks.Count >= MostMarks)
                    _marks[0]._t = Mathf.Max(_marks[0]._t, MarkLife - 1f);   // (the oldest fades now)
                _marks.Add(b);
            }
            FxGrit.Throw(ground + up * 0.15f, r * 1.6f, null);
            FxGrit.Throw(ground + up * 0.15f, r * 1.1f, new Color(0.16f, 0.13f, 0.11f));   // (and earth)
            b.Paint();
            return g;
        }

        /// <summary>The ground under a point (at most 5 m), and which way it faces.</summary>
        static (Vector3 At, Vector3 Up) Ground(Vector3 at)
        {
            var cam = UnityEngine.Camera.main;
            if (cam != null && cam.gameObject.scene.IsValid()
                && cam.gameObject.scene.GetPhysicsScene().Raycast(at + Vector3.up * 0.8f, Vector3.down, out var hit, 5.8f, 1, QueryTriggerInteraction.Ignore) && hit.normal.y > 0.3f)
                return (hit.point, hit.normal);
            return (at, Vector3.up);
        }

        Transform Part(string name, Mesh mesh, out Material m, Color c, Texture2D? tex)
        {
            var g = new GameObject(name);
            g.transform.SetParent(transform, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            m = Mats.Unlit(new Color(c.r, c.g, c.b, 0.5f), "fx blast", true);
            if (tex != null)
                m.mainTexture = tex;
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return g.transform;
        }

        void LateUpdate()
        {
            _t += Time.deltaTime;
            if (_t >= (_mark != null ? MarkLife : RingLife))
            {
                Destroy(gameObject);
                return;
            }
            Paint();
        }

        void Paint()
        {
            var cam = UnityEngine.Camera.main;
            float d = 1000f, fov = 60f;
            if (cam != null)
            {
                d = Vector3.Distance(cam.transform.position, transform.position);
                fov = cam.fieldOfView;
            }
            if (_core != null)
            {
                float a = CoreAt(_t);
                _core.gameObject.SetActive(a > 0f || _t < Rise);
                if (cam != null)
                    _core.rotation = cam.transform.rotation;
                _core.localScale = Vector3.one * 2f * Capped(_r * Mathf.Lerp(0.75f, 1.1f, Mathf.Clamp01(_t / (Rise + Fall))), d, fov, CoreWide);
                Tint(_coreM, Core, 0.95f * a * _strong);
            }
            if (_ring != null && _edge != null)
            {
                float a = RingAt(_t, _warn), run = 1f - Mathf.Pow(1f - Mathf.Clamp01(_t / RingLife), 3f);
                float w = Capped(_ringR * Mathf.Lerp(_warn ? 0.55f : 0.35f, 1f, run), d, fov, RingWide);
                _ring.gameObject.SetActive(_t < RingLife);
                _edge.gameObject.SetActive(_t < RingLife);
                _ring.localScale = Vector3.one * w;
                _edge.localScale = new Vector3(w, Mathf.Clamp(_r * 0.22f, 0.12f, 0.5f), w);
                Tint(_ringM, Hot, (_warn ? 0.8f : 0.6f) * a);
                Tint(_edgeM, Hot, (_warn ? 0.6f : 0.35f) * a);
            }
            if (_mark != null)
                Tint(_markM, Burnt, 0.6f * Mathf.SmoothStep(0f, 1f, _t / 0.4f) * Mathf.SmoothStep(0f, 1f, (MarkLife - _t) / 1.5f));
        }

        static void Tint(Material? m, Color c, float a)
        {
            if (m != null)
                m.color = new Color(c.r, c.g, c.b, a);
        }

        void OnDestroy()
        {
            foreach (var m in new[] { _coreM, _ringM, _edgeM, _markM })
                if (m != null)
                    Destroy(m);
        }

        // ------------------------------------------------------------------ the shapes, made once

        /// <summary>The core's picture: yellow-orange inside, red-orange towards a soft edge. Nowhere white.</summary>
        static Texture2D Glow() => _glow != null ? _glow : _glow = Round("blast glow", r => new Color(1f, Mathf.Lerp(1f, 0.55f, r), Mathf.Lerp(1f, 0.25f, r), 1f - Mathf.SmoothStep(0.35f, 1f, r)));

        static Texture2D Smudge() => _smudge != null ? _smudge : _smudge = Round("blast scorch", r => new Color(1f, 1f, 1f, 1f - Mathf.SmoothStep(0.25f, 1f, r)));

        static Texture2D Round(string name, System.Func<float, Color> at)
        {
            const int N = 64;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                    px[y * N + x] = at(Mathf.Min(1f, new Vector2((x + 0.5f) / N * 2f - 1f, (y + 0.5f) / N * 2f - 1f).magnitude));
            t.SetPixels(px);
            t.Apply(true);
            return t;
        }

        /// <summary>1 m square, upright, facing the lens that has its rotation.</summary>
        static Mesh Quad()
        {
            if (_quad != null)
                return _quad;
            _quad = new Mesh
            {
                name = "blast quad",
                vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(-0.5f, 0.5f, 0) },
                normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back },
                uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up },
                triangles = new[] { 0, 2, 1, 0, 3, 2 },
            };
            return _quad;
        }

        static Mesh Hoop() => _hoop != null ? _hoop : _hoop = Band("blast ring", new Vector3(1f, 0f, 1f), new Vector3(0.62f, 0f, 0.62f), Vector3.up);

        /// <summary>The low rim on the ring's outer edge, leaning out a little.</summary>
        static Mesh Rim() => _rim != null ? _rim : _rim = Band("blast rim", new Vector3(1f, 0f, 1f), new Vector3(1.05f, 1f, 1.05f), Vector3.zero);

        /// <summary>A band round the middle, from circle a to circle b (x, z: radius; y: height); normal zero: outwards.</summary>
        static Mesh Band(string name, Vector3 a, Vector3 b, Vector3 normal)
        {
            const int N = 40;
            var v = new Vector3[N * 2];
            var n = new Vector3[N * 2];
            var t = new int[N * 6];
            for (int i = 0; i < N; i++)
            {
                float q = i * Mathf.PI * 2f / N;
                var d = new Vector3(Mathf.Cos(q), 1f, Mathf.Sin(q));
                v[i * 2] = Vector3.Scale(d, a);
                v[i * 2 + 1] = Vector3.Scale(d, b);
                n[i * 2] = n[i * 2 + 1] = normal == Vector3.zero ? new Vector3(d.x, 0f, d.z) : normal;
                int o = i * 2, e = (i + 1) % N * 2, k = i * 6;
                foreach (int x in new[] { o, e, o + 1, e, e + 1, o + 1 })
                    t[k++] = x;
            }
            var m = new Mesh { name = name, vertices = v, normals = n, triangles = t };
            m.RecalculateBounds();
            return m;
        }
    }
}
