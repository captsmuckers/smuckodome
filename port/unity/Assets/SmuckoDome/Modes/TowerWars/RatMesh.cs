using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SmuckoDome.Modes.TowerWars
{
    /// <summary>
    /// RAT RACE's models: one mesh of coloured pieces a model, for the shader Resources/RatRace/RatRace (vertex colours, glow, and the joints a
    /// piece moves about: legs, tails, wheels). Unity metres, standing on y = 0, the front along +z. Made for the games' own camera: few,
    /// big pieces. Nothing here collides.
    /// </summary>
    public sealed class RatMesh
    {
        readonly List<Vector3> _v = new List<Vector3>(), _n = new List<Vector3>();
        readonly List<Color> _c = new List<Color>();
        readonly List<Vector4> _m = new List<Vector4>(), _j = new List<Vector4>();
        readonly List<int> _t = new List<int>();
        Vector4 _move;
        Vector3 _joint;

        /// <summary>Where the next pieces go.</summary>
        public Matrix4x4 M = Matrix4x4.identity;
        /// <summary>How much the next pieces shine (0 matt .. 1 wet).</summary>
        public float Gloss = 0.25f;
        public int Triangles => _t.Count / 3;

        // ---- what a piece does by itself (the shader's numbers)
        public void Still() { _move = Vector4.zero; _joint = Vector3.zero; }
        void Do(int k, Vector3 joint, float amp, float beat, float rate) { _move = new Vector4(k, amp, beat, rate); _joint = M.MultiplyPoint3x4(joint); }   // (where it is now: the pieces have their own places)
        /// <summary>Swings fore and aft about the joint while walking.</summary>
        public void Leg(Vector3 joint, float amp, float beat, float rate = 1f) => Do(1, joint, amp, beat, rate);
        public void Sway(Vector3 joint, float amp, float beat = 0f, float rate = 1f) => Do(2, joint, amp, beat, rate);
        public void Flap(Vector3 joint, float amp, float beat = 0f, float rate = 1f) => Do(3, joint, amp, beat, rate);
        public void Roll(Vector3 joint, float rate = 1f) => Do(4, joint, 0f, 0f, rate);
        public void Turn(Vector3 joint, float rate = 1f) => Do(5, joint, 0f, 0f, rate);
        public void Bob(float amp, float beat = 0f, float rate = 1f) => Do(6, Vector3.zero, amp, beat, rate);

        public static Color C(float r, float g, float b, float glow = 0f) => new Color(r, g, b, glow);
        public static Color Glow(Color c, float a = 1f) => new Color(c.r, c.g, c.b, a);
        public static Color Mix(Color a, Color b, float t) { var c = Color.Lerp(a, b, t); c.a = a.a; return c; }

        int Vert(Vector3 p, Vector3 n, Color c)
        {
            _v.Add(M.MultiplyPoint3x4(p));
            // (not .normalized: that gives nothing for a sliver, and a face without a normal is a white flash)
            var w = M.MultiplyVector(n);
            float len = w.magnitude;
            _n.Add(len > 1e-20f ? w / len : Vector3.up);
            var l = c.linear;
            l.a = c.a;
            _c.Add(l);
            _m.Add(_move);
            _j.Add(new Vector4(_joint.x, _joint.y, _joint.z, Gloss));
            return _v.Count - 1;
        }

        void Tri(int a, int b, int c)
        {
            // (wound so that its front is where its corners' normals look)
            var f = Vector3.Cross(_v[b] - _v[a], _v[c] - _v[a]);
            if (f.sqrMagnitude < 1e-14f)
                return;
            _t.Add(a);
            if (Vector3.Dot(f, _n[a] + _n[b] + _n[c]) >= 0f) { _t.Add(b); _t.Add(c); }
            else { _t.Add(c); _t.Add(b); }
        }

        /// <summary>A flat face looking along o.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 o, Color col)
        {
            var n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-16f)
                n = Vector3.Cross(c - a, d - a);
            n = n.sqrMagnitude > 1e-20f ? n * (1f / n.magnitude) : o;
            if (Vector3.Dot(n, o) < 0f)
                n = -n;
            int i = Vert(a, n, col); Vert(b, n, col); Vert(c, n, col); Vert(d, n, col);
            Tri(i, i + 1, i + 2);
            Tri(i, i + 2, i + 3);
        }

        /// <summary>A box round <paramref name="at"/>, its edges cut; top: the upper face's own colour.</summary>
        public void Box(Vector3 at, Vector3 size, Color col, float bevel = 0.03f, Quaternion? rot = null, Color? top = null)
        {
            var was = M;
            M = was * Matrix4x4.TRS(at, rot ?? Quaternion.identity, Vector3.one);
            var h = size * 0.5f;
            float b = Mathf.Min(bevel, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.6f);
            var lit = Mix(col, Color.white, 0.22f);
            for (int ax = 0; ax < 3; ax++)
            {
                int u = (ax + 1) % 3, w = (ax + 2) % 3;
                for (int si = -1; si <= 1; si += 2)
                {
                    var o = Vector3.zero;
                    o[ax] = si;
                    Vector3 P(float su, float sw) { var p = Vector3.zero; p[ax] = si * h[ax]; p[u] = su * (h[u] - b); p[w] = sw * (h[w] - b); return p; }
                    Quad(P(-1, -1), P(1, -1), P(1, 1), P(-1, 1), o, ax == 1 && si > 0 && top != null ? top.Value : col);
                }
                if (b <= 0f)
                    continue;
                for (int su = -1; su <= 1; su += 2)
                    for (int sw = -1; sw <= 1; sw += 2)
                    {
                        if (at.y - h.y < 0.02f && ((u == 1 && su < 0) || (w == 1 && sw < 0)))
                            continue;   // (the edges on the ground: nobody sees them)
                        Vector3 E(float sa, bool onU) { var p = Vector3.zero; p[ax] = sa * (h[ax] - b); p[u] = su * (onU ? h[u] : h[u] - b); p[w] = sw * (onU ? h[w] - b : h[w]); return p; }
                        var o = Vector3.zero;
                        o[u] = su; o[w] = sw;
                        Quad(E(-1, true), E(1, true), E(1, false), E(-1, false), o, lit);
                    }
            }
            M = was;
        }

        /// <summary>A round thing about the line a..b, r0 thick at a and r1 at b, its ends closed.</summary>
        public void Cyl(Vector3 a, Vector3 b, float r0, float r1, Color col, int sides = 10, Color? cap = null)
        {
            var y = (b - a).normalized;
            var x = Vector3.Cross(y, Mathf.Abs(y.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            var z = Vector3.Cross(x, y);
            Vector3 D(int k) { float t = Mathf.PI * 2f * k / sides; return x * Mathf.Cos(t) + z * Mathf.Sin(t); }
            float slope = (r0 - r1) / Mathf.Max(0.001f, Vector3.Distance(a, b));
            int i = _v.Count;
            for (int k = 0; k <= sides; k++)
            {
                var d = D(k);
                Vert(a + d * r0, d + y * slope, col);
                Vert(b + d * r1, d + y * slope, col);
            }
            for (int k = 0; k < sides; k++) { int q = i + k * 2; Tri(q, q + 1, q + 3); Tri(q, q + 3, q + 2); }
            var cc = cap ?? Mix(col, Color.white, 0.12f);
            for (int e = 0; e < 2; e++)
            {
                float r = e == 0 ? r0 : r1;
                if (r < 0.005f || (e == 0 && M.MultiplyPoint3x4(a).y < 0.03f && y.y > 0.9f))
                    continue;
                var p = e == 0 ? a : b;
                var n = e == 0 ? -y : y;
                int m = Vert(p, n, cc);
                for (int k = 0; k <= sides; k++) Vert(p + D(k) * r, n, cc);
                for (int k = 0; k < sides; k++) Tri(m, m + 1 + k, m + 2 + k);
            }
        }

        public void Up(float x, float y0, float z, float y1, float r0, float r1, Color c, int sides = 10, Color? cap = null) =>
            Cyl(new Vector3(x, y0, z), new Vector3(x, y1, z), r0, r1, c, sides, cap);

        /// <summary>A shape turned about the upright through at: (radius, height, colour), bottom to top.</summary>
        public void Lathe(Vector3 at, (float R, float Y, Color C)[] p, int sides = 12)
        {
            for (int i = 0; i + 1 < p.Length; i++)
            {
                float dy = p[i + 1].Y - p[i].Y, dr = p[i + 1].R - p[i].R;
                int q0 = _v.Count;
                for (int k = 0; k <= sides; k++)
                {
                    float t = Mathf.PI * 2f * k / sides;
                    var d = new Vector3(Mathf.Cos(t), 0, Mathf.Sin(t));
                    var n = d * dy + Vector3.down * dr;
                    Vert(at + d * p[i].R + Vector3.up * p[i].Y, n, p[i].C);
                    Vert(at + d * p[i + 1].R + Vector3.up * p[i + 1].Y, n, p[i].C);
                }
                for (int k = 0; k < sides; k++) { int q = q0 + k * 2; Tri(q, q + 1, q + 3); Tri(q, q + 3, q + 2); }
            }
        }

        /// <summary>An egg r wide each way.</summary>
        public void Ball(Vector3 at, Vector3 r, Color col, int seg = 8, Quaternion? rot = null, Color? under = null)
        {
            var was = M;
            M = was * Matrix4x4.TRS(at, rot ?? Quaternion.identity, Vector3.one);
            int rows = Mathf.Max(3, seg / 2 + 1), i0 = _v.Count;
            for (int a = 0; a <= rows; a++)
            {
                float f = Mathf.PI * a / rows - Mathf.PI * 0.5f;
                for (int k = 0; k <= seg; k++)
                {
                    float t = Mathf.PI * 2f * k / seg;
                    var d = new Vector3(Mathf.Cos(f) * Mathf.Cos(t), Mathf.Sin(f), Mathf.Cos(f) * Mathf.Sin(t));
                    Vert(Vector3.Scale(d, r), new Vector3(d.x / r.x, d.y / r.y, d.z / r.z), under != null && d.y < -0.2f ? under.Value : col);
                }
            }
            for (int a = 0; a < rows; a++)
                for (int k = 0; k < seg; k++)
                {
                    int q = i0 + a * (seg + 1) + k;
                    Tri(q, q + seg + 1, q + seg + 2);
                    Tri(q, q + seg + 2, q + 1);
                }
            M = was;
        }

        public void Ball(Vector3 at, float r, Color col, int seg = 8) => Ball(at, Vector3.one * r, col, seg);

        /// <summary>A body along its spine: (z, y, half width, half height, colour) from tail to nose, closed at both ends.</summary>
        public void Loft((float Z, float Y, float W, float H, Color C)[] p, int sides = 8)
        {
            int i0 = _v.Count, L = p.Length;
            for (int i = 0; i < L; i++)
            {
                int a = Mathf.Max(0, i - 1), b = Mathf.Min(L - 1, i + 1);
                float dz = p[b].Z - p[a].Z, dw = (p[b].W - p[a].W) / Mathf.Max(0.001f, Mathf.Abs(dz));
                for (int k = 0; k <= sides; k++)
                {
                    float t = Mathf.PI * 2f * k / sides;
                    float cx = Mathf.Cos(t), sy = Mathf.Sin(t);
                    var n = new Vector3(cx / Mathf.Max(0.01f, p[i].W), sy / Mathf.Max(0.01f, p[i].H), 0).normalized;
                    n.z = -dw * Mathf.Sign(dz) * 0.8f;
                    if (i == 0) n.z = -1.2f * Mathf.Sign(dz);
                    if (i == L - 1) n.z = 1.2f * Mathf.Sign(dz);
                    Vert(new Vector3(cx * p[i].W, p[i].Y + sy * p[i].H, p[i].Z), n, sy < -0.35f ? Mix(p[i].C, Color.black, 0.25f) : p[i].C);
                }
            }
            for (int i = 0; i + 1 < L; i++)
                for (int k = 0; k < sides; k++)
                {
                    int q = i0 + i * (sides + 1) + k;
                    Tri(q, q + sides + 1, q + sides + 2);
                    Tri(q, q + sides + 2, q + 1);
                }
            for (int e = 0; e < 2; e++)
            {
                int i = e == 0 ? 0 : L - 1;
                if (p[i].W < 0.01f)
                    continue;
                float s = Mathf.Sign(p[L - 1].Z - p[0].Z) * (e == 0 ? -1f : 1f);
                int m = Vert(new Vector3(0, p[i].Y, p[i].Z), Vector3.forward * s, p[i].C);
                for (int k = 0; k <= sides; k++)
                {
                    float t = Mathf.PI * 2f * k / sides;
                    Vert(new Vector3(Mathf.Cos(t) * p[i].W, p[i].Y + Mathf.Sin(t) * p[i].H, p[i].Z), Vector3.forward * s, p[i].C);
                }
                for (int k = 0; k < sides; k++) Tri(m, m + 1 + k, m + 2 + k);
            }
        }

        /// <summary>A bent round thing through the points, r0 thick at the first and r1 at the last.</summary>
        public void Tube(Vector3[] p, float r0, float r1, Color col, int sides = 6)
        {
            for (int i = 0; i + 1 < p.Length; i++)
            {
                float a = Mathf.Lerp(r0, r1, (float)i / (p.Length - 1)), b = Mathf.Lerp(r0, r1, (i + 1f) / (p.Length - 1));
                Cyl(p[i], p[i + 1], a, b, col, sides, col);
                if (i > 0)
                    Ball(p[i], a, col, 6);
            }
        }

        /// <summary>A ring lying round n, R wide to its middle, r thick.</summary>
        public void Ring(Vector3 at, Vector3 n, float R, float r, Color col, int seg = 16, int sides = 6)
        {
            var was = M;
            M = was * Matrix4x4.TRS(at, Quaternion.FromToRotation(Vector3.up, n), Vector3.one);
            int i0 = _v.Count;
            for (int a = 0; a <= seg; a++)
            {
                float t = Mathf.PI * 2f * a / seg;
                var d = new Vector3(Mathf.Cos(t), 0, Mathf.Sin(t));
                for (int k = 0; k <= sides; k++)
                {
                    float f = Mathf.PI * 2f * k / sides;
                    var o = d * Mathf.Cos(f) + Vector3.up * Mathf.Sin(f);
                    Vert(d * R + o * r, o, col);
                }
            }
            for (int a = 0; a < seg; a++)
                for (int k = 0; k < sides; k++)
                {
                    int q = i0 + a * (sides + 1) + k;
                    Tri(q, q + sides + 1, q + sides + 2);
                    Tri(q, q + sides + 2, q + 1);
                }
            M = was;
        }

        /// <summary>A spike on at, along d.</summary>
        public void Spike(Vector3 at, Vector3 d, float r, Color col, int sides = 5) => Cyl(at, at + d, r, 0.001f, col, sides);

        /// <summary>A thin sheet seen from both sides (an ear, a wing, a sail).</summary>
        public void Sheet(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col)
        {
            var n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-12f)
                n = Vector3.Cross(c - a, d - a);
            Quad(a, b, c, d, n, col);
            Quad(a, b, c, d, -n, Mix(col, Color.black, 0.15f));
        }

        public Mesh Done(string name)
        {
            var m = new Mesh { name = name, indexFormat = _v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(_v);
            m.SetNormals(_n);
            m.SetColors(_c);
            m.SetUVs(0, _m);
            m.SetUVs(1, _j);
            m.SetTriangles(_t, 0);
            m.RecalculateBounds();
            var b = m.bounds;
            b.Expand(0.4f);   // (what moves by itself stays inside)
            m.bounds = b;
            m.UploadMeshData(!Application.isEditor);   // (the tests look at every normal)
            return m;
        }

        // ------------------------------------------------------------------ the materials, and things drawn with them

        static Material? _mat, _bar;
        public static Material Mat => _mat != null ? _mat : _mat = Load("RatRace/RatRace", "SmuckoDome/RatRace");
        public static Material BarMat => _bar != null ? _bar : _bar = Load("RatRace/RatBar", "SmuckoDome/RatBar");
        static Material Load(string res, string shader)
        {
            var m = Resources.Load<Material>(res);
            return m != null ? m : new Material(Shader.Find(shader)) { enableInstancing = true };
        }

        public static readonly int AnimId = Shader.PropertyToID("_Anim"), TintId = Shader.PropertyToID("_Tint");

        /// <summary>The mesh as a thing under parent, at p in its space.</summary>
        public static MeshRenderer Put(Transform parent, Mesh mesh, Vector3 p, string name, bool shadows = true, Material? mat = null)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = p;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat != null ? mat : Mat;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return r;
        }

        static readonly MaterialPropertyBlock Pb = new MaterialPropertyBlock();
        public static void Set(Renderer r, Vector4 anim, Color tint)
        {
            Pb.Clear();
            Pb.SetVector(AnimId, anim);
            Pb.SetColor(TintId, tint);
            r.SetPropertyBlock(Pb);
        }
        public static void Set(Renderer r, Vector4 anim) => Set(r, anim, new Color(1, 1, 1, 0));

        static Mesh? _quad, _shade;
        /// <summary>A quad one wide, for the health bar.</summary>
        public static Mesh BarQuad
        {
            get
            {
                if (_quad != null)
                    return _quad;
                _quad = new Mesh { name = "rat bar", vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) }, triangles = new[] { 0, 2, 1, 0, 3, 2 } };
                _quad.bounds = new Bounds(Vector3.zero, Vector3.one * 2f);
                return _quad;
            }
        }

        /// <summary>A soft dark spot one wide, for the ground under a thing.</summary>
        public static Mesh Shade
        {
            get
            {
                if (_shade != null)
                    return _shade;
                const int n = 16;
                var v = new List<Vector3> { Vector3.zero };
                var c = new List<Color> { new Color(0, 0, 0, 0.62f) };
                var t = new List<int>();
                for (int ring = 0; ring < 2; ring++)
                    for (int k = 0; k < n; k++)
                    {
                        float a = Mathf.PI * 2f * k / n, r = ring == 0 ? 0.28f : 0.5f;
                        v.Add(new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r));
                        c.Add(new Color(0, 0, 0, ring == 0 ? 0.5f : 0f));
                    }
                for (int k = 0; k < n; k++)
                {
                    int a = 1 + k, b = 1 + (k + 1) % n;
                    t.AddRange(new[] { 0, b, a, a, b, b + n, a, b + n, a + n });
                }
                _shade = new Mesh { name = "rat shade" };
                _shade.SetVertices(v);
                _shade.SetColors(c);
                _shade.SetTriangles(t, 0);
                _shade.RecalculateBounds();
                return _shade;
            }
        }
        static Material? _shadeMat;
        public static Material ShadeMat => _shadeMat != null ? _shadeMat : _shadeMat = SmuckoDome.Game.World.Mats.VertexUnlit(Color.white, "rat shade");
    }
}
