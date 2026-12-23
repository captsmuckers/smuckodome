using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SmuckoDome.Game.World.Sets
{
    /// <summary>One mesh of many coloured pieces for a game's set (<see cref="GameSets"/>): chamfered boxes, turned rings, corrugated
    /// sheet, wrecked cars, all in one draw call through the vertex-colour material. Unity space, under <see cref="M"/>. Visual only: it
    /// never has a collider.</summary>
    public sealed class SetMesh
    {
        readonly List<Vector3> _v = new List<Vector3>();
        readonly List<Vector3> _n = new List<Vector3>();
        readonly List<Color> _c = new List<Color>();
        readonly List<Vector2> _u = new List<Vector2>();
        readonly List<int> _t = new List<int>();
        /// <summary>Where the next pieces go.</summary>
        public Matrix4x4 M = Matrix4x4.identity;
        public int Triangles => _t.Count / 3;

        public void At(Vector3 p, float yaw = 0f, float pitch = 0f, float roll = 0f) => M = Matrix4x4.TRS(p, Quaternion.Euler(pitch, yaw, roll), Vector3.one);

        /// <summary>One long, however short it was; zero only for zero.</summary>
        static Vector3 Unit(Vector3 v)
        {
            float big = Mathf.Max(Mathf.Abs(v.x), Mathf.Max(Mathf.Abs(v.y), Mathf.Abs(v.z)));
            return big > 0f && !float.IsInfinity(big) ? (v / big).normalized : Vector3.zero;
        }

        /// <summary>A flat four-sided face whose front looks along <paramref name="outward"/>.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, Color col, Vector2 uv0 = default, Vector2 uv1 = default)
        {
            // (Unity's own `normalized` gives zero for anything shorter than a hundredth of a millimetre, and a chamfer of a thin plate is a face
            // of a thousandth of a square millimetre: a normal of zero has no light, and the bloom made a white ball of that, 2026-12-23)
            var n = Unit(Vector3.Cross(b - a, c - a));
            if (n == Vector3.zero)
                n = Unit(Vector3.Cross(c - a, d - a));
            if (n == Vector3.zero)
                n = Unit(outward);
            bool flip = Vector3.Dot(n, outward) < 0f;
            n = Unit(M.MultiplyVector(flip ? -n : n));
            if (n == Vector3.zero)
                n = Vector3.up;
            int i = _v.Count;
            foreach (var p in new[] { a, b, c, d })
            {
                _v.Add(M.MultiplyPoint3x4(p));
                _n.Add(n);
                _c.Add(col);
            }
            _u.Add(uv0); _u.Add(new Vector2(uv1.x, uv0.y)); _u.Add(uv1); _u.Add(new Vector2(uv0.x, uv1.y));
            if (flip)
                _t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            else
                _t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }

        /// <summary>A face that fades from one colour (a, b) to another (c, d), seen from both sides.</summary>
        public void Fade(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color ab, Color cd)
        {
            int i = _v.Count;
            Quad(a, b, c, d, Vector3.Cross(b - a, c - a), ab);
            _c[i + 2] = _c[i + 3] = cd;
        }

        /// <summary>A box with chamfered edges (bevel 0: none), centred at <paramref name="at"/>.</summary>
        public void Box(Vector3 at, Vector3 size, Color col, float bevel = 0.02f, Quaternion? rot = null)
        {
            var was = M;
            M = was * Matrix4x4.TRS(at, rot ?? Quaternion.identity, Vector3.one);
            var h = size * 0.5f;
            float b = Mathf.Min(bevel, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.6f);
            var lit = Color.Lerp(col, Color.white, 0.12f);
            lit.a = col.a;
            for (int ax = 0; ax < 3; ax++)
            {
                int u = (ax + 1) % 3, w = (ax + 2) % 3;
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector3 P(float su, float sw)
                    {
                        var p = Vector3.zero;
                        p[ax] = s * h[ax]; p[u] = su * (h[u] - b); p[w] = sw * (h[w] - b);
                        return p;
                    }
                    var o = Vector3.zero;
                    o[ax] = s;
                    Quad(P(-1, -1), P(1, -1), P(1, 1), P(-1, 1), o, col);
                }
                if (b <= 0f)
                    continue;
                foreach (float su in new[] { -1f, 1f })   // the edges that run along ax
                    foreach (float sw in new[] { -1f, 1f })
                    {
                        Vector3 E(float sa, bool onU)
                        {
                            var p = Vector3.zero;
                            p[ax] = sa * (h[ax] - b); p[u] = su * (onU ? h[u] : h[u] - b); p[w] = sw * (onU ? h[w] - b : h[w]);
                            return p;
                        }
                        var o = Vector3.zero;
                        o[u] = su; o[w] = sw;
                        Quad(E(-1, true), E(1, true), E(1, false), E(-1, false), o, lit);
                    }
            }
            M = was;
        }

        /// <summary>A bar from a to b.</summary>
        public void Bar(Vector3 a, Vector3 b, float thick, Color col, float bevel = 0f)
            => Box((a + b) * 0.5f, new Vector3(thick, thick, Vector3.Distance(a, b)), col, bevel, Quaternion.LookRotation((b - a).normalized, Mathf.Abs((b - a).normalized.y) > 0.95f ? Vector3.right : Vector3.up));

        /// <summary>A shape turned about the upright through <paramref name="at"/>: (radius, height, colour) from bottom to top, outside first.</summary>
        public void Turn(Vector3 at, IReadOnlyList<(float R, float Y, Color C)> p, int sides = 14)
        {
            for (int i = 0; i + 1 < p.Count; i++)
                for (int k = 0; k < sides; k++)
                {
                    float a0 = Mathf.PI * 2f * k / sides, a1 = Mathf.PI * 2f * (k + 1) / sides;
                    Vector3 P(float a, int j) => at + new Vector3(Mathf.Cos(a) * p[j].R, p[j].Y, Mathf.Sin(a) * p[j].R);
                    float dy = p[i + 1].Y - p[i].Y, dr = p[i + 1].R - p[i].R, am = (a0 + a1) * 0.5f;
                    var o = new Vector3(Mathf.Cos(am) * dy, -dr, Mathf.Sin(am) * dy);
                    Quad(P(a0, i), P(a1, i), P(a1, i + 1), P(a0, i + 1), o, p[i].C);
                }
        }

        /// <summary>An oil drum r wide, h high: two ribs, a rim and a lid.</summary>
        public void Drum(Vector3 at, float r, float h, Color col, System.Random rng)
        {
            var rust = Color.Lerp(col, new Color(0.26f, 0.13f, 0.07f), 0.55f);
            var p = new List<(float, float, Color)> { (r * 0.96f, 0f, rust), (r, h * 0.02f, rust), (r, h * 0.06f, col) };
            foreach (float y in new[] { 0.34f, 0.67f })
            {
                p.Add((r * 0.96f, h * (y - 0.03f), col)); p.Add((r * 1.0f, h * y, Color.Lerp(col, Color.white, 0.15f))); p.Add((r * 0.96f, h * (y + 0.03f), rng.NextDouble() < 0.5 ? rust : col));
            }
            p.Add((r * 0.96f, h * 0.96f, col)); p.Add((r, h * 0.98f, col)); p.Add((r * 0.97f, h, Color.Lerp(col, Color.white, 0.2f))); p.Add((r * 0.9f, h * 0.975f, rust)); p.Add((0f, h * 0.975f, rust));
            Turn(at, p, 16);
        }

        /// <summary>A pile of tyres n high, r wide; painted: every second one in that colour.</summary>
        public void Tyres(Vector3 at, float r, float each, int n, System.Random rng, Color? painted = null)
        {
            for (int i = 0; i < n; i++)
            {
                float g = 0.045f + 0.03f * (float)rng.NextDouble();
                var c = new Color(g, g, g * 1.08f);
                var side = new Color(g * 1.9f, g * 1.85f, g * 1.8f);
                if (painted is Color pc && i % 2 == 1)   // (every second one painted, as on a race track: seen in any light)
                {
                    c = pc * (0.8f + 0.2f * (float)rng.NextDouble());
                    side = Color.Lerp(c, side, 0.35f);
                }
                var o = at + new Vector3(((float)rng.NextDouble() - 0.5f) * r * 0.12f, i * each, ((float)rng.NextDouble() - 0.5f) * r * 0.12f);
                Turn(o, new[] { (r * 0.55f, each * 0.08f, side), (r * 0.86f, 0f, side), (r, each * 0.2f, c), (r, each * 0.8f, c), (r * 0.86f, each, side), (r * 0.55f, each * 0.92f, side), (r * 0.5f, each * 0.5f, c), (r * 0.55f, each * 0.08f, c) }, 16);
            }
        }

        /// <summary>A wall of corrugated sheet w wide, h high, d deep in all, its foot at <paramref name="at"/>, front along +z: sheets of about a
        /// metre, each its own colour, lapped, streaked with rust at foot and head.</summary>
        public void Corrugated(Vector3 at, float w, float h, float d, IReadOnlyList<Color> cols, System.Random rng, float wave = 0.16f)
        {
            int sheets = Mathf.Max(1, Mathf.RoundToInt(w / 1.05f));
            float sw = w / sheets, amp = Mathf.Min(d * 0.5f, 0.05f);
            for (int s = 0; s < sheets; s++)
            {
                var col = cols[rng.Next(cols.Count)];
                var low = Color.Lerp(col, new Color(0.23f, 0.11f, 0.055f), 0.35f + 0.5f * (float)rng.NextDouble());
                int n = Mathf.Max(2, Mathf.RoundToInt(sw / wave)) * 2;
                float x0 = at.x - w * 0.5f + s * sw, lap = rng.Next(2) * 0.012f, foot = 0.12f + 0.25f * (float)rng.NextDouble();
                for (int k = 0; k < n; k++)
                {
                    float xa = x0 + sw * k / n, xb = x0 + sw * (k + 1) / n;
                    float za = (k % 2 == 0 ? -1f : 1f) * amp * 0.5f, zb = -za;
                    foreach (float f in new[] { 1f, -1f })
                    {
                        float zo = f * (amp * 0.5f + lap) + at.z;
                        var o = new Vector3(-(zb - za) * f, 0f, (xb - xa) * f);
                        float y1 = at.y + h * foot;
                        Quad(new Vector3(xa, at.y, zo + za), new Vector3(xb, at.y, zo + zb), new Vector3(xb, y1, zo + zb), new Vector3(xa, y1, zo + za), o, low);
                        Quad(new Vector3(xa, y1, zo + za), new Vector3(xb, y1, zo + zb), new Vector3(xb, at.y + h, zo + zb), new Vector3(xa, at.y + h, zo + za), o, col);
                    }
                }
            }
        }

        static readonly float[] StZ = { -0.5f, -0.47f, -0.30f, -0.20f, -0.08f, 0.08f, 0.20f, 0.30f, 0.47f, 0.5f };
        static readonly float[] StH = { 0.34f, 0.56f, 0.64f, 0.68f, 0.98f, 1.0f, 0.97f, 0.66f, 0.6f, 0.36f };

        /// <summary>A scrapped car standing on <paramref name="at"/>, its nose along +z: size across, high, long; dents by noise, holes where
        /// the windows were, rust. wheels: it still has them.</summary>
        public void Wreck(Vector3 at, Vector3 size, float yaw, Color paint, System.Random rng, float dent = 0.07f, bool wheels = false)
        {
            var was = M;
            M = was * Matrix4x4.TRS(at, Quaternion.Euler(0f, yaw, 0f), Vector3.one);
            float R() => (float)rng.NextDouble() * 2f - 1f;
            var rust = new Color(0.24f, 0.115f, 0.06f);
            var hole = new Color(0.018f, 0.018f, 0.022f);
            int n = StZ.Length;
            var ring = new Vector3[n][];
            float hw = size.x * 0.5f, waist = size.y * 0.58f, foot = size.y * (wheels ? 0.16f : 0.02f);
            for (int i = 0; i < n; i++)
            {
                float y = StH[i] * size.y, wd = hw * (i == 0 || i == n - 1 ? 0.86f : 0.98f), wb = Mathf.Min(waist, y), top = i >= 4 && i <= 6 ? hw * 0.74f : hw * 0.86f;
                ring[i] = new[] { new Vector3(-wd, foot, 0), new Vector3(-wd, wb, 0), new Vector3(-top, y, 0), new Vector3(top, y, 0), new Vector3(wd, wb, 0), new Vector3(wd, foot, 0) };
                for (int k = 0; k < 6; k++)
                {
                    var j = new Vector3(R(), k == 0 || k == 5 ? 0f : R() * 0.6f - 0.4f, R()) * dent * size.y;
                    var p = ring[i][k] + j;
                    p.z = StZ[i] * size.z + j.z;
                    p.x = Mathf.Clamp(p.x, -hw, hw);
                    p.y = Mathf.Min(p.y, size.y);
                    p.z = Mathf.Clamp(p.z, -size.z * 0.5f, size.z * 0.5f);
                    ring[i][k] = p;
                }
            }
            for (int i = 0; i + 1 < n; i++)
                for (int k = 0; k < 5; k++)
                {
                    float r = Mathf.Clamp01(R() * 0.5f + 0.25f);
                    var c = Color.Lerp(paint, rust, r * r * 1.4f);
                    bool cab = i >= 3 && i <= 6;
                    if (cab && (k == 1 || k == 3) || k == 2 && (i == 3 || i == 6))
                        c = hole;
                    if (cab && (k == 1 || k == 3) && i < 6)   // (a pillar between the windows)
                    {
                        float zp = ring[i + 1][k].z, hp = 0.05f * size.z * 0.35f;
                        var lo = Vector3.Lerp(ring[i + 1][k], ring[i + 1][k + 1], 0.02f);
                        var hi = ring[i + 1][k + 1];
                        var push = new Vector3(k == 1 ? -0.012f : 0.012f, 0.004f, 0);
                        Quad(lo + push + Vector3.back * hp, lo + push + Vector3.forward * hp, hi + push + Vector3.forward * hp, hi + push + Vector3.back * hp, k == 1 ? new Vector3(-1, 0.6f, 0) : new Vector3(1, 0.6f, 0), Color.Lerp(paint, rust, 0.4f));
                    }
                    var o = k == 0 ? Vector3.left : k == 4 ? Vector3.right : k == 1 ? new Vector3(-1, 0.6f, 0) : k == 3 ? new Vector3(1, 0.6f, 0) : Vector3.up;
                    Quad(ring[i][k], ring[i + 1][k], ring[i + 1][k + 1], ring[i][k + 1], o, c);
                }
            foreach (int e in new[] { 0, n - 1 })
            {
                var o = e == 0 ? Vector3.back : Vector3.forward;
                Quad(ring[e][0], ring[e][1], ring[e][4], ring[e][5], o, Color.Lerp(paint, rust, 0.6f));
                Quad(ring[e][1], ring[e][2], ring[e][3], ring[e][4], o, Color.Lerp(paint, rust, 0.3f));
                // the lamps (one often gone), the grille, a bumper hanging on
                float zf = e == 0 ? Mathf.Min(ring[e][1].z, ring[e][4].z) - 0.015f : Mathf.Max(ring[e][1].z, ring[e][4].z) + 0.015f, yl = Mathf.Min(ring[e][1].y, ring[e][4].y) * 0.82f;
                foreach (float sx in new[] { -1f, 1f })
                    Box(new Vector3(sx * hw * 0.62f, yl, zf), new Vector3(size.x * 0.17f, size.y * 0.13f, 0.03f), rng.NextDouble() < 0.4 ? hole : e == 0 ? new Color(0.35f, 0.04f, 0.03f) : new Color(0.62f, 0.62f, 0.56f), 0f);
                Box(new Vector3(0, yl, zf), new Vector3(size.x * 0.4f, size.y * 0.12f, 0.02f), hole, 0f);
                Box(new Vector3(R() * 0.05f, foot + size.y * 0.13f, zf), new Vector3(size.x * 0.94f, size.y * 0.12f, 0.09f), new Color(0.3f, 0.3f, 0.31f), 0.02f, Quaternion.Euler(0, 0, R() * 5f));
            }
            if (wheels)
                foreach (float sx in new[] { -1f, 1f })
                    foreach (float sz in new[] { -0.31f, 0.31f })
                    {
                        var keep = M;
                        M = keep * Matrix4x4.TRS(new Vector3(sx * (hw - 0.11f), size.y * 0.22f, sz * size.z), Quaternion.Euler(0, 0, 90f), Vector3.one);
                        float wr = size.y * 0.22f;
                        Turn(new Vector3(0, -0.1f, 0), new[] { (0f, 0f, new Color(0.2f, 0.19f, 0.18f)), (wr * 0.6f, 0f, new Color(0.05f, 0.05f, 0.055f)), (wr, 0.02f, new Color(0.04f, 0.04f, 0.045f)), (wr, 0.18f, new Color(0.05f, 0.05f, 0.055f)), (wr * 0.6f, 0.2f, new Color(0.2f, 0.19f, 0.18f)), (0f, 0.2f, new Color(0.2f, 0.19f, 0.18f)) }, 14);
                        M = keep;
                    }
            M = was;
        }

        /// <summary>The mesh itself (a caller that draws it many times keeps it).</summary>
        public Mesh Bake(string name, bool raw = false, bool tangents = false)
        {
            var m = new Mesh { name = name, indexFormat = _v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(_v);
            m.SetNormals(_n);
            if (!raw)   // (the shader takes vertex colours as they come: linear)
                for (int i = 0; i < _c.Count; i++)
                    _c[i] = _c[i].linear;
            m.SetColors(_c);
            m.SetUVs(0, _u);
            m.SetTriangles(_t, 0);
            m.RecalculateBounds();
            if (tangents)
                m.RecalculateTangents();
            m.UploadMeshData(true);
            return m;
        }

        /// <summary>The finished mesh under parent (null: nothing to draw). mat null: lit vertex colours.</summary>
        public GameObject? Done(Transform parent, string name, Material? mat = null, bool shadows = true, bool raw = false)
        {
            if (_t.Count == 0 || !Build.Draws)
                return null;
            var m = Bake(name, raw, mat != null && mat.HasProperty("_BumpMap") && mat.GetTexture("_BumpMap") != null);
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = m;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat != null ? mat : Mats.VertexLit();
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            g.AddComponent<OwnMesh>().Mesh = m;
            return g;
        }
    }

    /// <summary>A mesh made for this object goes with it.</summary>
    public sealed class OwnMesh : MonoBehaviour
    {
        public Mesh? Mesh;
        void OnDestroy()
        {
            if (Mesh != null)
                Destroy(Mesh);
        }
    }
}
