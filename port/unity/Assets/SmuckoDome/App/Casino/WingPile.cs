using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Mats = SmuckoDome.Game.World.Mats;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// A heap of small parts drawn as one object (2026-12-23, the Rec Room's little stages): every part is put into one mesh, one
    /// submesh per material, so a whole stage costs as many draw calls as it has materials. Unity space, metres. Each part carries a
    /// colour (materials that draw vertex colours use it) and a texture laid in metres along its long side.
    /// </summary>
    internal sealed class WingPile
    {
        sealed class Sub
        {
            public Material M = null!;
            public readonly List<int> T = new List<int>();
        }

        readonly List<Vector3> _v = new List<Vector3>();
        readonly List<Vector3> _n = new List<Vector3>();
        readonly List<Color> _c = new List<Color>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<Sub> _subs = new List<Sub>();
        /// <summary>Everything added is placed through this (a part's own frame first).</summary>
        public Matrix4x4 At = Matrix4x4.identity;
        /// <summary>The bone each vertex belongs to (a jointed figure): the number set when it was added.</summary>
        public int Bone;
        readonly List<int> _bones = new List<int>();

        Sub For(Material m)
        {
            foreach (var s in _subs)
                if (s.M == m)
                    return s;
            var n = new Sub { M = m };
            _subs.Add(n);
            return n;
        }

        public int Vert(Vector3 p, Vector3 n, Color c, Vector2 uv = default)
        {
            _v.Add(At.MultiplyPoint3x4(p));
            _n.Add(At.MultiplyVector(n).normalized);
            _c.Add(c);
            _uv.Add(uv);
            _bones.Add(Bone);
            return _v.Count - 1;
        }

        public void Tri(Material m, int a, int b, int c)
        {
            var t = For(m).T;
            t.Add(a);
            t.Add(b);
            t.Add(c);
        }

        /// <summary>A triangle whose front is the side its first corner's normal points to.</summary>
        void Face(Material m, int a, int b, int c)
        {
            if (Vector3.Dot(Vector3.Cross(_v[b] - _v[a], _v[c] - _v[a]), _n[a] + _n[b] + _n[c]) >= 0f)
                Tri(m, a, b, c);
            else
                Tri(m, a, c, b);
        }

        /// <summary>A flat four-cornered face (corners in order round it), its front along n.</summary>
        public void Quad(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Color col, Color? far = null)
        {
            var f = far ?? col;
            int i = Vert(a, n, col, new Vector2(0, 0)), j = Vert(b, n, col, new Vector2(1, 0)), k = Vert(c, n, f, new Vector2(1, 1)), l = Vert(d, n, f, new Vector2(0, 1));
            Face(m, i, j, k);
            Face(m, i, k, l);
        }

        /// <summary>A box with its edges rounded over by bevel metres (each face keeps its own normals, so the edge catches the light).</summary>
        public void Box(Material m, Vector3 size, Vector3 at, Color col, Quaternion? rot = null, float bevel = 0.006f, float tile = 1f)
        {
            var q = rot ?? Quaternion.identity;
            var h = size * 0.5f;
            float r = Mathf.Min(bevel, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.6f);
            int lng = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
            var id = new int[8, 3];
            for (int k = 0; k < 8; k++)
            {
                var s = new Vector3((k & 1) != 0 ? 1 : -1, (k & 2) != 0 ? 1 : -1, (k & 4) != 0 ? 1 : -1);
                for (int ax = 0; ax < 3; ax++)
                {
                    var p = Vector3.zero;
                    for (int j = 0; j < 3; j++)
                        p[j] = s[j] * (j == ax ? h[j] : h[j] - r);
                    var n = Vector3.zero;
                    n[ax] = s[ax];
                    // (the texture runs along the longest side; on the two end faces along what is left)
                    int u = ax == lng ? (ax + 1) % 3 : lng, w = 3 - ax - u;
                    id[k, ax] = Vert(at + q * p, q * n, col, new Vector2(p[u] + at[u], p[w] + at[w]) / tile);
                }
            }
            for (int ax = 0; ax < 3; ax++)
            {
                int b1 = 1 << ((ax + 1) % 3), b2 = 1 << ((ax + 2) % 3), b0 = 1 << ax;
                foreach (int s in new[] { 0, b0 })
                {
                    Face(m, id[s, ax], id[s | b1, ax], id[s | b1 | b2, ax]);
                    Face(m, id[s, ax], id[s | b1 | b2, ax], id[s | b2, ax]);
                }
                // the four edges along this axis
                int a1 = (ax + 1) % 3, a2 = (ax + 2) % 3;
                foreach (int s in new[] { 0, b1, b2, b1 | b2 })
                {
                    Face(m, id[s, a1], id[s | b0, a1], id[s | b0, a2]);
                    Face(m, id[s, a1], id[s | b0, a2], id[s, a2]);
                }
            }
            for (int k = 0; k < 8; k++)
                Face(m, id[k, 0], id[k, 1], id[k, 2]);
        }

        /// <summary>Turned on a lathe round +Y: (radius, height) from the bottom up, smooth; the same point twice makes a hard edge. rot turns
        /// it, shade colours each ring (null: col).</summary>
        public void Lathe(Material m, IReadOnlyList<Vector2> prof, Vector3 at, Color col, Quaternion? rot = null, int seg = 20, System.Func<int, Color>? shade = null,
            float squashZ = 1f, float tile = 1f)
        {
            var q = rot ?? Quaternion.identity;
            int first = _v.Count, n = prof.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2 d = Vector2.zero;
                if (i > 0 && prof[i] != prof[i - 1])
                    d += (prof[i] - prof[i - 1]).normalized;
                if (i + 1 < n && prof[i + 1] != prof[i])
                    d += (prof[i + 1] - prof[i]).normalized;
                var pn = new Vector2(d.y, -d.x).normalized;
                for (int s = 0; s <= seg; s++)
                {
                    float a = s * Mathf.PI * 2f / seg, c = Mathf.Cos(a), z = Mathf.Sin(a);
                    Vert(at + q * new Vector3(prof[i].x * c, prof[i].y, prof[i].x * z * squashZ), q * new Vector3(pn.x * c, pn.y, pn.x * z / squashZ),
                        shade != null ? shade(i) : col, new Vector2(prof[i].y / tile, (float)s / seg * Mathf.Max(1f, Mathf.Round(prof[i].x * 6.3f / tile))));
                }
            }
            for (int i = 0; i + 1 < n; i++)
            {
                if (prof[i] == prof[i + 1])
                    continue;
                for (int s = 0; s < seg; s++)
                {
                    int p = first + i * (seg + 1) + s, u = p + seg + 1;
                    Tri(m, p, u, u + 1);
                    Tri(m, p, u + 1, p + 1);
                }
            }
        }

        /// <summary>A round rod from a to b, thickness ra to rb, with rounded-off ends.</summary>
        public void Rod(Material m, Vector3 a, Vector3 b, float ra, float rb, Color col, int seg = 10, bool round = false)
        {
            var d = b - a;
            float len = d.magnitude;
            if (len < 1e-5f)
                return;
            var rot = Quaternion.FromToRotation(Vector3.up, d / len);
            var prof = new List<Vector2>();
            if (round)
            {
                for (int i = 0; i <= 4; i++)
                    prof.Add(new Vector2(ra * Mathf.Sin(i * Mathf.PI / 8f), -ra * Mathf.Cos(i * Mathf.PI / 8f)));
                for (int i = 4; i >= 0; i--)
                    prof.Add(new Vector2(rb * Mathf.Sin(i * Mathf.PI / 8f), len + rb * Mathf.Cos(i * Mathf.PI / 8f)));
            }
            else
                prof.AddRange(new[] { new Vector2(0, 0), new Vector2(ra, 0), new Vector2(ra, 0), new Vector2(rb, len), new Vector2(rb, len), new Vector2(0, len) });
            Lathe(m, prof, a, col, rot, seg);
        }

        /// <summary>A tube along a path (a hose, a rope, a rail).</summary>
        public void Tube(Material m, IReadOnlyList<Vector3> path, float r, Color col, int seg = 8)
        {
            int first = _v.Count;
            var side = Vector3.right;
            for (int i = 0; i < path.Count; i++)
            {
                var d = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                side = Vector3.ProjectOnPlane(side, d);
                if (side.sqrMagnitude < 1e-4f)
                    side = Vector3.ProjectOnPlane(Mathf.Abs(d.y) < 0.9f ? Vector3.up : Vector3.forward, d);
                side.Normalize();
                var up = Vector3.Cross(d, side);
                for (int s = 0; s <= seg; s++)
                {
                    float a = s * Mathf.PI * 2f / seg;
                    var n = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                    Vert(path[i] + n * r, n, col, new Vector2(i, (float)s / seg));
                }
            }
            for (int i = 0; i + 1 < path.Count; i++)
                for (int s = 0; s < seg; s++)
                {
                    int p = first + i * (seg + 1) + s, u = p + seg + 1;
                    Face(m, p, u, u + 1);
                    Face(m, p, u + 1, p + 1);
                }
        }

        /// <summary>A ball (squash: height / width).</summary>
        public void Ball(Material m, float r, Vector3 at, Color col, Vector3? scale = null, int seg = 14, Quaternion? rot = null)
        {
            var s = scale ?? Vector3.one;
            var keep = At;
            At = At * Matrix4x4.TRS(at, rot ?? Quaternion.identity, Vector3.one);
            int rings = Mathf.Max(4, seg / 2), first = _v.Count;
            for (int i = 0; i <= rings; i++)
            {
                float b = -Mathf.PI * 0.5f + i * Mathf.PI / rings;
                for (int k = 0; k <= seg; k++)
                {
                    float a = k * Mathf.PI * 2f / seg;
                    var n = new Vector3(Mathf.Cos(b) * Mathf.Cos(a), Mathf.Sin(b), Mathf.Cos(b) * Mathf.Sin(a));
                    Vert(Vector3.Scale(n, s) * r, new Vector3(n.x / s.x, n.y / s.y, n.z / s.z), col, new Vector2((float)k / seg, (float)i / rings));
                }
            }
            for (int i = 0; i < rings; i++)
                for (int k = 0; k < seg; k++)
                {
                    int p = first + i * (seg + 1) + k, u = p + seg + 1;
                    Tri(m, p, u, u + 1);
                    Tri(m, p, u + 1, p + 1);
                }
            At = keep;
        }

        /// <summary>A soft pool of light lying on a face: bright in the middle, gone at the rim (rx along right, ry along up).</summary>
        public void Pool(Material m, Vector3 at, Vector3 right, Vector3 up, Color mid, int seg = 18)
        {
            var n = Vector3.Cross(up, right).normalized;
            var rim = mid;
            rim.a = 0f;
            var half = mid;
            half.a *= 0.42f;
            int c = Vert(at, n, mid);
            int f = _v.Count;
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                var d = right * Mathf.Cos(a) + up * Mathf.Sin(a);
                Vert(at + d * 0.5f, n, half);
                Vert(at + d, n, rim);
            }
            for (int i = 0; i < seg; i++)
            {
                int p = f + i * 2;
                Face(m, c, p, p + 2);
                Face(m, p, p + 1, p + 3);
                Face(m, p, p + 3, p + 2);
            }
        }

        public int Count => _v.Count;

        /// <summary>Move every point added since `from` (bark's bumps, a leaning post): f(point) in the pile's own space.</summary>
        public void Bend(int from, System.Func<Vector3, Vector3> f)
        {
            for (int i = from; i < _v.Count; i++)
                _v[i] = f(_v[i]);
        }

        public void Tint(int from, System.Func<Vector3, Vector3, Color, Color> f)
        {
            for (int i = from; i < _v.Count; i++)
                _c[i] = f(_v[i], _n[i], _c[i]);
        }

        public Mesh Mesh(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = _v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(_v);
            mesh.SetNormals(_n);
            mesh.SetColors(_c);
            mesh.SetUVs(0, _uv);
            mesh.subMeshCount = _subs.Count;
            for (int i = 0; i < _subs.Count; i++)
                mesh.SetTriangles(_subs[i].T, i);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        public Material[] Materials()
        {
            var o = new Material[_subs.Count];
            for (int i = 0; i < o.Length; i++)
                o[i] = _subs[i].M;
            return o;
        }

        /// <summary>The heap as one object under parent (no collider, no shadow unless asked).</summary>
        public GameObject Put(Transform parent, string name, bool shadows = false)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = Mesh(name);
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterials = Materials();
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return g;
        }

        /// <summary>The heap as one skinned object: every part follows its bone (bind poses: the bones as they stand now, under root).</summary>
        public SkinnedMeshRenderer PutOn(Transform root, Transform[] bones, string name)
        {
            var mesh = Mesh(name);
            var w = new BoneWeight[_v.Count];
            for (int i = 0; i < w.Length; i++)
                w[i] = new BoneWeight { boneIndex0 = _bones[i], weight0 = 1f };
            mesh.boneWeights = w;
            var bind = new Matrix4x4[bones.Length];
            for (int i = 0; i < bind.Length; i++)
                bind[i] = bones[i].worldToLocalMatrix * root.localToWorldMatrix;
            mesh.bindposes = bind;
            var g = new GameObject(name);
            g.transform.SetParent(root, false);
            var r = g.AddComponent<SkinnedMeshRenderer>();
            r.sharedMesh = mesh;
            r.bones = bones;
            r.rootBone = bones[0];
            r.sharedMaterials = Materials();
            r.quality = SkinQuality.Bone1;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.localBounds = new Bounds(Vector3.zero, Vector3.one * 2.4f);
            return r;
        }
    }
}
