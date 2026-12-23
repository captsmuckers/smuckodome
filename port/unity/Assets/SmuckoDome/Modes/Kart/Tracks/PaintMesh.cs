using System;
using System.Collections.Generic;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// Many plain coloured shapes in one mesh with one material (port-only, the speedway and the start gate): each shape's UVs
    /// point at its colour's texel in a small shared palette, so a whole pit building or tyre wall is one draw call that casts and
    /// takes shadows as any URP Lit thing does. Shapes are added in a frame (<see cref="At"/>): x right, y up, z toward what it
    /// faces, in Unity space, local to the parent. Looks only: colliders are the view's own plain boxes.
    /// </summary>
    public sealed class PaintMesh
    {
        readonly List<Vector3> _v = new List<Vector3>();
        readonly List<Vector3> _n = new List<Vector3>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<int> _t = new List<int>();
        Matrix4x4 _m = Matrix4x4.identity;

        public int Triangles => _t.Count / 3;

        // ------------------------------------------------------------------ the palette

        const int Side = 32;
        static Texture2D? _pal;
        static Material? _mat;
        static readonly Dictionary<Color32, Vector2> _spots = new Dictionary<Color32, Vector2>();

        static Vector2 Spot(Color c)
        {
            Color32 k = c;
            k = new Color32((byte)(k.r & 0xfc), (byte)(k.g & 0xfc), (byte)(k.b & 0xfc), 255);
            if (_spots.TryGetValue(k, out var uv))
                return uv;
            if (_pal == null)
                _pal = new Texture2D(Side, Side, TextureFormat.RGBA32, false) { name = "paint palette", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            int i = Math.Min(_spots.Count, Side * Side - 1);
            _pal.SetPixel(i % Side, i / Side, (Color)k);
            _dirty = true;
            return _spots[k] = new Vector2((i % Side + 0.5f) / Side, (i / Side + 0.5f) / Side);
        }

        static bool _dirty;

        static Material Mat()
        {
            if (_mat == null)
            {
                Spot(Color.white);
                _mat = Mats.Lit(Color.white, "paint");
                _mat.SetTexture("_BaseMap", _pal);
            }
            if (_dirty)
                _pal!.Apply(false);
            _dirty = false;
            return _mat;
        }

        /// <summary>A new material that glows in the shapes' own colours, `power` times over (bulbs, fluorescent paint): for <see cref="Commit"/>.</summary>
        public static Material Glowing(string name, float power)
        {
            Spot(Color.white);
            var m = Mats.Glowing(Color.white, Color.white * power, name);
            m.SetTexture("_BaseMap", _pal);
            m.SetTexture("_EmissionMap", _pal);
            return m;
        }

        // ------------------------------------------------------------------ the frame

        /// <summary>Shapes from here on stand at foot, their z toward `face` (level; Unity space).</summary>
        public PaintMesh At(Vector3 foot, Vector3 face)
        {
            _m = Matrix4x4.TRS(foot, Quaternion.LookRotation(new Vector3(face.x, 0f, face.z), Vector3.up), Vector3.one);
            return this;
        }

        public PaintMesh At(Vector3 foot, Quaternion turn)
        {
            _m = Matrix4x4.TRS(foot, turn, Vector3.one);
            return this;
        }

        public PaintMesh At(Matrix4x4 m)
        {
            _m = m;
            return this;
        }

        public Matrix4x4 Frame => _m;

        // ------------------------------------------------------------------ shapes

        int Put(Vector3 p, Vector3 n, Vector2 uv)
        {
            _v.Add(_m.MultiplyPoint3x4(p));
            _n.Add(_m.MultiplyVector(n));
            _uv.Add(uv);
            return _v.Count - 1;
        }

        /// <summary>A triangle facing the side of n (n: its normals too; the winding is turned to suit).</summary>
        void Tri(int a, int b, int c, Vector3 n)
        {
            var w = _m.MultiplyVector(n);
            if (Vector3.Dot(Vector3.Cross(_v[b] - _v[a], _v[c] - _v[a]), w) < 0f)
                (b, c) = (c, b);
            _t.Add(a); _t.Add(b); _t.Add(c);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Color col)
        {
            var uv = Spot(col);
            int i = Put(a, n, uv);
            Put(b, n, uv); Put(c, n, uv); Put(d, n, uv);
            Tri(i, i + 1, i + 2, n);
            Tri(i, i + 2, i + 3, n);
        }

        /// <summary>A quad seen from both sides (flags, awnings).</summary>
        public void Sheet(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col)
        {
            var n = Vector3.Cross(b - a, d - a).normalized;
            Quad(a, b, c, d, n, col);
            Quad(a, b, c, d, -n, col);
        }

        /// <summary>A box by its middle and size; under: its bottom face too.</summary>
        public void Box(Vector3 mid, Vector3 size, Color col, bool under = false)
        {
            var h = size * 0.5f;
            Vector3 P(float x, float y, float z) => mid + new Vector3(x * h.x, y * h.y, z * h.z);
            Quad(P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1), Vector3.up, col);
            if (under)
                Quad(P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1), Vector3.down, col);
            Quad(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), Vector3.forward, col);
            Quad(P(-1, -1, -1), P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1), Vector3.back, col);
            Quad(P(1, -1, -1), P(1, -1, 1), P(1, 1, 1), P(1, 1, -1), Vector3.right, col);
            Quad(P(-1, -1, -1), P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), Vector3.left, col);
        }

        /// <summary>A round bar from a to b (radii ra, rb; closed at b when cap).</summary>
        public void Bar(Vector3 a, Vector3 b, float ra, float rb, Color col, int sides = 8, bool cap = false)
        {
            var d = (b - a).normalized;
            var x = Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            var y = Vector3.Cross(d, x);
            var uv = Spot(col);
            int i = _v.Count;
            for (int k = 0; k <= sides; k++)
            {
                float t = k * Mathf.PI * 2f / sides;
                var o = x * Mathf.Cos(t) + y * Mathf.Sin(t);
                Put(a + o * ra, o, uv);
                Put(b + o * rb, o, uv);
            }
            for (int k = 0; k < sides; k++)
            {
                float t = (k + 0.5f) * Mathf.PI * 2f / sides;
                var o = x * Mathf.Cos(t) + y * Mathf.Sin(t);
                Tri(i + k * 2, i + k * 2 + 1, i + k * 2 + 3, o);
                Tri(i + k * 2, i + k * 2 + 3, i + k * 2 + 2, o);
            }
            if (cap)
                Disc(b, d, rb, col, sides);
        }

        public void Bar(Vector3 a, Vector3 b, float r, Color col, int sides = 6) => Bar(a, b, r, r, col, sides);

        /// <summary>A flat disc facing n.</summary>
        public void Disc(Vector3 c, Vector3 n, float r, Color col, int sides = 12)
        {
            var x = Vector3.Cross(n, Mathf.Abs(n.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            var y = Vector3.Cross(n, x);
            var uv = Spot(col);
            int i = Put(c, n, uv);
            for (int k = 0; k < sides; k++)
            {
                float t = k * Mathf.PI * 2f / sides;
                Put(c + (x * Mathf.Cos(t) + y * Mathf.Sin(t)) * r, n, uv);
            }
            for (int k = 0; k < sides; k++)
                Tri(i, i + 1 + k, i + 1 + (k + 1) % sides, n);
        }

        /// <summary>A ball (or an egg: r per axis), smooth.</summary>
        public void Ball(Vector3 c, Vector3 r, Color col, int around = 10, int up = 6, Func<int, int, Color>? paint = null)
        {
            for (int j = 0; j < up; j++)
                for (int i = 0; i < around; i++)
                {
                    Vector3 N(int a, int b)
                    {
                        float t = a * Mathf.PI * 2f / around, p = b * Mathf.PI / up;
                        return new Vector3(Mathf.Sin(p) * Mathf.Cos(t), Mathf.Cos(p), Mathf.Sin(p) * Mathf.Sin(t));
                    }
                    var uv = Spot(paint != null ? paint(i, j) : col);
                    var n0 = N(i, j); var n1 = N(i + 1, j); var n2 = N(i + 1, j + 1); var n3 = N(i, j + 1);
                    int k = Put(c + Vector3.Scale(n0, r), n0, uv);
                    Put(c + Vector3.Scale(n1, r), n1, uv); Put(c + Vector3.Scale(n2, r), n2, uv); Put(c + Vector3.Scale(n3, r), n3, uv);
                    var o = (n0 + n1 + n2 + n3).normalized;
                    if (j > 0)
                        Tri(k, k + 1, k + 2, o);
                    if (j < up - 1)
                        Tri(k, k + 2, k + 3, o);
                }
        }

        /// <summary>A smooth skin over nu x nv points (a hide, a sail, a face): at(i, j), each patch its own colour, turned away from mid(j).
        /// round: i goes all the way round and meets itself.</summary>
        public void Skin(int nu, int nv, Func<int, int, Vector3> at, Func<int, int, Color> paint, Func<int, Vector3> mid, bool round = true)
        {
            var p = new Vector3[nv, nu];
            var n = new Vector3[nv, nu];
            for (int j = 0; j < nv; j++)
                for (int i = 0; i < nu; i++)
                    p[j, i] = at(i, j);
            for (int j = 0; j < nv; j++)
                for (int i = 0; i < nu; i++)
                {
                    int i0 = round ? (i + nu - 1) % nu : Math.Max(0, i - 1), i1 = round ? (i + 1) % nu : Math.Min(nu - 1, i + 1);
                    var q = Vector3.Cross(p[j, i1] - p[j, i0], p[Math.Min(nv - 1, j + 1), i] - p[Math.Max(0, j - 1), i]);
                    var o = p[j, i] - mid(j);
                    if (q.sqrMagnitude < 1e-10f) q = o;
                    n[j, i] = (Vector3.Dot(q, o) < 0f ? -q : q).normalized;
                }
            for (int j = 0; j < nv - 1; j++)
                for (int i = 0; i < (round ? nu : nu - 1); i++)
                {
                    int e = (i + 1) % nu;
                    var uv = Spot(paint(i, j));
                    int k = Put(p[j, i], n[j, i], uv);
                    Put(p[j, e], n[j, e], uv); Put(p[j + 1, e], n[j + 1, e], uv); Put(p[j + 1, i], n[j + 1, i], uv);
                    var o = n[j, i] + n[j, e] + n[j + 1, e] + n[j + 1, i];
                    Tri(k, k + 1, k + 2, o);
                    Tri(k, k + 2, k + 3, o);
                }
        }

        /// <summary>A tyre lying flat (its hole up), r across, h thick.</summary>
        public void Tyre(Vector3 mid, float r, float h, Color col, int sides = 10)
        {
            var uv = Spot(col);
            var prof = new[] { (0.52f, 0.36f), (0.62f, 0.5f), (0.9f, 0.5f), (1f, 0.25f), (1f, -0.25f), (0.9f, -0.5f) };
            for (int p = 0; p + 1 < prof.Length; p++)
                for (int k = 0; k < sides; k++)
                {
                    Vector3 V((float R, float Y) q, int a)
                    {
                        float t = a * Mathf.PI * 2f / sides;
                        return new Vector3(Mathf.Cos(t) * q.R * r, q.Y * h, Mathf.Sin(t) * q.R * r);
                    }
                    Vector3 a0 = V(prof[p], k), a1 = V(prof[p], k + 1), b1 = V(prof[p + 1], k + 1), b0 = V(prof[p + 1], k);
                    float mt = (k + 0.5f) * Mathf.PI * 2f / sides;
                    var along = new Vector2(prof[p + 1].Item1 - prof[p].Item1, (prof[p + 1].Item2 - prof[p].Item2) * h / r);
                    var o2 = new Vector2(-along.y, along.x);
                    var n = new Vector3(Mathf.Cos(mt) * o2.x, o2.y, Mathf.Sin(mt) * o2.x).normalized;
                    int i = Put(mid + a0, n, uv);
                    Put(mid + a1, n, uv); Put(mid + b1, n, uv); Put(mid + b0, n, uv);
                    Tri(i, i + 1, i + 2, n);
                    Tri(i, i + 2, i + 3, n);
                }
        }

        // ------------------------------------------------------------------ done

        public GameObject? Commit(Transform parent, string name, bool shadow = true, Material? mat = null)
        {
            if (_t.Count == 0 || !Build.Draws)
                return null;
            var m = new Mesh { name = name, indexFormat = _v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(_v);
            m.SetNormals(SmuckoDome.Game.World.MeshCheck.Heal(_v, _n, _t));
            m.SetUVs(0, _uv);
            m.SetTriangles(_t, 0);
            m.RecalculateBounds();
            var paint = Mat();   // (the palette goes up with it)
            return RockMesh.Put(parent, name, m, mat != null ? mat : paint, shadow);
        }
    }
}
