using System.Collections.Generic;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace SmuckoDome.Modes.Kart.Items
{
    /// <summary>
    /// Builds one mesh out of chunky pieces, each in its own flat color (Unity space, +Z ahead). All of them share one material
    /// and one small palette texture, a little of it glowing (<see cref="Paint"/>), so a whole weapon is one draw and still
    /// reads in a dark track.
    /// </summary>
    public sealed class KartKit
    {
        readonly List<Vector3> _v = new List<Vector3>(), _n = new List<Vector3>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<int> _t = new List<int>();

        // ------------------------------------------------------------------ the palette

        const int Side = 32;
        static readonly Dictionary<Color32, int> _cells = new Dictionary<Color32, int>();
        static Texture2D? _tex;
        static Material? _mat;

        /// <summary>The shared material of everything made here.</summary>
        public static Material Paint
        {
            get
            {
                if (_mat != null)
                    return _mat;
                _mat = Mats.Glowing(Color.white, Color.white * 0.2f, "kart kit");
                _mat.SetTexture("_BaseMap", Tex);
                _mat.SetTexture("_EmissionMap", Tex);
                _mat.SetFloat("_Smoothness", 0.45f);
                _mat.enableInstancing = true;
                return _mat;
            }
        }

        static Texture2D Tex
        {
            get
            {
                if (_tex == null)
                {
                    _tex = new Texture2D(Side, Side, TextureFormat.RGBA32, false) { name = "kart kit palette", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                    _cells.Clear();
                }
                return _tex;
            }
        }

        static Vector2 Uv(Color c)
        {
            var tex = Tex;
            Color32 k = c;
            if (!_cells.TryGetValue(k, out int i))
            {
                _cells[k] = i = _cells.Count % (Side * Side);
                tex.SetPixel(i % Side, i / Side, c);
                tex.Apply(false);
            }
            return new Vector2((i % Side + 0.5f) / Side, (i / Side + 0.5f) / Side);
        }

        // ------------------------------------------------------------------ pieces

        /// <summary>A mesh put in at m, in c.</summary>
        public KartKit Add(Mesh mesh, Matrix4x4 m, Color c)
        {
            int b = _v.Count;
            var uv = Uv(c);
            var nm = m.inverse.transpose;
            foreach (var p in mesh.vertices)
            {
                _v.Add(m.MultiplyPoint3x4(p));
                _uv.Add(uv);
            }
            foreach (var n in mesh.normals)
                _n.Add(nm.MultiplyVector(n).normalized);
            foreach (int i in mesh.triangles)
                _t.Add(b + i);
            return this;
        }

        public KartKit Box(Vector3 at, Vector3 size, Color c, Quaternion? rot = null, float bevel = 0.03f)
            => Add(ArtMesh.Box(size, bevel), Matrix4x4.TRS(at, rot ?? Quaternion.identity, size), c);

        /// <summary>Another shape's pieces, put down at `at`, turned yaw degrees.</summary>
        public KartKit Sub(System.Action<KartKit> make, Vector3 at, float yaw = 0f)
        {
            int b = _v.Count;
            make(this);
            for (int i = b; i < _v.Count; i++)
            {
                _v[i] = Quaternion.Euler(0f, yaw, 0f) * _v[i] + at;
                _n[i] = Quaternion.Euler(0f, yaw, 0f) * _n[i];
            }
            return this;
        }

        /// <summary>A flat piece with these corners in order, both its sides.</summary>
        public KartKit Plate(Color c, params Vector3[] ps)
        {
            var uv = Uv(c);
            var nn = Vector3.zero;
            for (int i = 1; i + 1 < ps.Length; i++)
                nn += Vector3.Cross(ps[i] - ps[0], ps[i + 1] - ps[0]);
            nn = nn.normalized;
            foreach (float s in new[] { 1f, -1f })
            {
                int b = _v.Count;
                foreach (var p in ps)
                {
                    _v.Add(p);
                    _n.Add(nn * s);
                    _uv.Add(uv);
                }
                for (int i = 1; i + 1 < ps.Length; i++)
                {
                    _t.Add(b);
                    _t.Add(b + (s > 0f ? i : i + 1));
                    _t.Add(b + (s > 0f ? i + 1 : i));
                }
            }
            return this;
        }

        /// <summary>A round bar from a to b, r thick at a and r2 at b (less than 0: the same).</summary>
        public KartKit Rod(Vector3 a, Vector3 b, float r, Color c, float r2 = -1f, int seg = 10)
        {
            var d = b - a;
            float len = d.magnitude;
            var mesh = ArtMesh.Lathe(new[] { new Vector2(r, 0f), new Vector2(r2 < 0f ? r : r2, len) }, seg);
            Add(mesh, Matrix4x4.TRS(a, Quaternion.FromToRotation(Vector3.up, d / len), Vector3.one), c);
            Object.Destroy(mesh);
            return this;
        }

        /// <summary>A turned shape round the axis dir from at (profile: radius, distance along it).</summary>
        public KartKit Turn(Vector3 at, Vector3 dir, Color c, int seg, params Vector2[] prof)
        {
            var mesh = ArtMesh.Lathe(prof, seg);
            Add(mesh, Matrix4x4.TRS(at, Quaternion.FromToRotation(Vector3.up, dir), Vector3.one), c);
            Object.Destroy(mesh);
            return this;
        }

        /// <summary>A standing n-sided column with hard edges and a chipped, tilted top (basalt).</summary>
        public KartKit Column(Vector3 foot, float r, float h, Color c, int n = 6, float turn = 0f)
        {
            Vector3 P(int i, bool top)
            {
                float a = turn + i * Mathf.PI * 2f / n;
                var o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (top ? r * 0.93f : r * 1.07f);
                return foot + o + Vector3.up * (top ? h + o.x * 0.35f : 0f);
            }
            void Face(Vector3 nn, Color k, params Vector3[] ps)
            {
                int b = _v.Count;
                foreach (var p in ps)
                {
                    _v.Add(p);
                    _n.Add(nn);
                    _uv.Add(Uv(k));
                }
                for (int i = 1; i + 1 < ps.Length; i++)
                {
                    bool flip = Vector3.Dot(Vector3.Cross(ps[i] - ps[0], ps[i + 1] - ps[0]), nn) < 0f;
                    _t.Add(b);
                    _t.Add(b + (flip ? i + 1 : i));
                    _t.Add(b + (flip ? i : i + 1));
                }
            }
            var lid = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 a = P(i, false), b = P(i + 1, false), d = P(i, true), e = P(i + 1, true);
                var nn = Vector3.Cross(Vector3.up, b - a).normalized;
                if (Vector3.Dot(nn, (a + b) * 0.5f - foot) < 0f)
                    nn = -nn;
                Face(nn, i % 2 == 0 ? c : c * 0.8f, a, b, e, d);
                lid[i] = d;
            }
            Face(new Vector3(-0.33f, 0.94f, 0f), c * 1.35f, lid);
            return this;
        }

        /// <summary>A stretched link of chain (or any ring): a loop of round bar in the plane of rot's X and Y.</summary>
        public KartKit Link(Vector3 at, Quaternion rot, float w, float h, float r, Color c, int n = 10, int seg = 5)
        {
            int b = _v.Count;
            var uv = Uv(c);
            float arc = w * 0.5f - r, straight = h * 0.5f - w * 0.5f;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                var o = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                var mid = o * arc + Vector3.up * (Mathf.Sin(a) > 0f ? straight : -straight);
                for (int k = 0; k < seg; k++)
                {
                    float q = k * Mathf.PI * 2f / seg;
                    var nn = o * Mathf.Cos(q) + Vector3.forward * Mathf.Sin(q);
                    _v.Add(at + rot * (mid + nn * r));
                    _n.Add(rot * nn);
                    _uv.Add(uv);
                }
            }
            for (int i = 0; i < n; i++)
                for (int k = 0; k < seg; k++)
                {
                    int p = b + i * seg + k, q = b + i * seg + (k + 1) % seg, r2 = b + (i + 1) % n * seg + k, s = b + (i + 1) % n * seg + (k + 1) % seg;
                    _t.Add(p); _t.Add(r2); _t.Add(q);
                    _t.Add(q); _t.Add(r2); _t.Add(s);
                }
            return this;
        }

        /// <summary>A chain hanging from at, len long.</summary>
        public KartKit Chain(Vector3 at, float len, Color c, float w = 0.13f)
        {
            float h = w * 1.75f, step = h - w * 0.42f;
            int n = Mathf.Max(1, Mathf.RoundToInt(len / step));
            for (int i = 0; i < n; i++)
                Link(at + Vector3.down * (step * (i + 0.5f)), Quaternion.Euler(0f, i % 2 * 90f + 20f, 0f), w, h, w * 0.17f, c, 8, 4);
            return this;
        }

        /// <summary>The color of a palette cell (a mesh made here: any of its uvs).</summary>
        public static Color ColorAt(Vector2 uv) => Tex.GetPixel((int)(uv.x * Side), (int)(uv.y * Side));

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name, indexFormat = _v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(_v);
            m.SetNormals(_n);
            m.SetUVs(0, _uv);
            m.SetTriangles(_t, 0);
            m.RecalculateBounds();
            return m;
        }

        // ------------------------------------------------------------------ putting meshes in the scene

        public static GameObject Put(Transform parent, string name, Mesh mesh, Material mat, bool shadow = true)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.receiveShadows = shadow;
            return g;
        }

        static readonly MaterialPropertyBlock _mpb = new MaterialPropertyBlock();

        /// <summary>The color of an unlit piece now (no material of its own).</summary>
        public static void Tint(Renderer r, Color c)
        {
            _mpb.Clear();
            _mpb.SetColor("_BaseColor", c);
            r.SetPropertyBlock(_mpb);
        }

        /// <summary>A lit piece painted over, and glowing.</summary>
        public static void Tint(Renderer r, Color c, Color glow)
        {
            _mpb.Clear();
            _mpb.SetColor("_BaseColor", c);
            _mpb.SetColor("_EmissionColor", glow);
            r.SetPropertyBlock(_mpb);
        }

        // ------------------------------------------------------------------ light and fire: shared shapes

        static Mesh? _flame, _puff, _disc, _ring, _ball, _star, _beam;
        static Material? _add, _clear, _solid;

        /// <summary>A flame: a drop 1 high standing on the origin, 0.5 across at its widest.</summary>
        public static Mesh Flame => _flame != null ? _flame : _flame = ArtMesh.Lathe(new[] { new Vector2(0.1f, 0f), new Vector2(0.22f, 0.12f), new Vector2(0.25f, 0.27f),
            new Vector2(0.17f, 0.52f), new Vector2(0.08f, 0.78f), new Vector2(0f, 1f) }, 9, "kart flame");
        public static Mesh Disc => _disc != null ? _disc : _disc = Tracks.RockMesh.Ring(0f);
        public static Mesh Ring => _ring != null ? _ring : _ring = Tracks.RockMesh.Ring(0.86f);
        public static Mesh Ball => _ball != null ? _ball : _ball = ArtMesh.Lathe(new[] { new Vector2(0f, -0.5f), new Vector2(0.27f, -0.42f), new Vector2(0.45f, -0.2f), new Vector2(0.5f, 0f),
            new Vector2(0.45f, 0.2f), new Vector2(0.27f, 0.42f), new Vector2(0f, 0.5f) }, 12, "kart ball");
        /// <summary>A puff of smoke, 1 across.</summary>
        public static Mesh Puff
        {
            get
            {
                if (_puff != null)
                    return _puff;
                _puff = Tracks.RockMesh.Cloud(3);
                var v = _puff.vertices;
                float k = 1f / Mathf.Max(_puff.bounds.size.x, 0.01f);
                for (int i = 0; i < v.Length; i++)
                    v[i] = (v[i] - _puff.bounds.center) * k;
                _puff.vertices = v;
                _puff.RecalculateBounds();
                return _puff;
            }
        }
        /// <summary>A beam: a square bar 1 long from the origin along +Z, 1 thick.</summary>
        public static Mesh Beam
        {
            get
            {
                if (_beam != null)
                    return _beam;
                var k = new KartKit().Box(new Vector3(0, 0, 0.5f), Vector3.one, Color.white, null, 0f);
                return _beam = k.ToMesh("kart beam");
            }
        }
        /// <summary>A muzzle flash: spikes round +Z, 1 long.</summary>
        public static Mesh Star
        {
            get
            {
                if (_star != null)
                    return _star;
                var k = new KartKit().Rod(Vector3.zero, Vector3.forward, 0.16f, Color.white, 0.001f, 6);
                for (int i = 0; i < 7; i++)
                {
                    float a = i * Mathf.PI * 2f / 7f;
                    k.Rod(Vector3.zero, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0.75f) * (i % 2 == 0 ? 0.62f : 0.42f), 0.11f, Color.white, 0.001f, 4);
                }
                return _star = k.ToMesh("kart flash");
            }
        }

        /// <summary>Added light (flames, lamps, tracers); tinted per piece (<see cref="Tint"/>).</summary>
        public static Material Light => _add != null ? _add : _add = Mats.Unlit(new Color(1f, 1f, 1f, 0.99f), "kart light", true, true);
        /// <summary>See-through color.</summary>
        public static Material Clear => _clear != null ? _clear : _clear = Mats.Unlit(new Color(1f, 1f, 1f, 0.5f), "kart clear", true);
        static Material? _smoke;
        /// <summary>Smoke: drawn curls with a soft edge (Tracks/SoftPuff.cs), on a quad that faces the camera; tinted per piece.</summary>
        public static Material Smoke => _smoke != null ? _smoke : _smoke = Tracks.SoftPuff.Mat(Color.white, "kart smoke");
        /// <summary>How bright unlit smoke may be here (0.5 in the dark to 1), by the track's own light.</summary>
        public static float Daylight => Mathf.Lerp(0.5f, 1f, Mathf.Clamp01(RenderSettings.ambientSkyColor.grayscale * 1.6f));
        /// <summary>Flat bright color (lamps, blinkers), no shading.</summary>
        public static Material Solid => _solid != null ? _solid : _solid = Mats.Unlit(Color.white, "kart solid");
    }
}
