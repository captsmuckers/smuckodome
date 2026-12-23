using System;
using System.Collections.Generic;
using UnityEngine;

namespace SmuckoDome.Editor
{
    /// <summary>
    /// A lighter copy of a mesh: corners are pulled onto a neighbour where the shape changes least (quadric errors, Garland and Heckbert), until
    /// about `keep` of the triangles are left. Corners only ever move onto ones that are there, so texture places, normals and
    /// submeshes stay as they were; edges where the mesh or its texture ends are held.
    /// </summary>
    public static class MeshLighter
    {
        struct Q
        {
            double a, b, c, d, e, f, g, h, i, j;
            public static Q Plane(Vector3 n, float w, double k)
            {
                double x = n.x, y = n.y, z = n.z;
                return new Q { a = k * x * x, b = k * x * y, c = k * x * z, d = k * x * w, e = k * y * y, f = k * y * z, g = k * y * w, h = k * z * z, i = k * z * w, j = k * w * w };
            }
            public static Q operator +(Q p, Q q) => new Q { a = p.a + q.a, b = p.b + q.b, c = p.c + q.c, d = p.d + q.d, e = p.e + q.e, f = p.f + q.f, g = p.g + q.g, h = p.h + q.h, i = p.i + q.i, j = p.j + q.j };
            public double At(Vector3 v) => a * v.x * v.x + 2 * b * v.x * v.y + 2 * c * v.x * v.z + 2 * d * v.x + e * v.y * v.y + 2 * f * v.y * v.z + 2 * g * v.y + h * v.z * v.z + 2 * i * v.z + j;
        }

        public static Mesh Make(Mesh src, float keep, string name)
        {
            var p = src.vertices;
            float size = Mathf.Max(src.bounds.size.x, Mathf.Max(src.bounds.size.y, src.bounds.size.z));
            // corners at one place are one point, however many normals and texture places it has
            var at = new Dictionary<Vector3Int, int>();
            var pt = new int[p.Length];
            var pos = new List<Vector3>();
            for (int i = 0; i < p.Length; i++)
            {
                var k = Vector3Int.RoundToInt(p[i] / size * 100000f);
                if (!at.TryGetValue(k, out pt[i]))
                {
                    at[k] = pt[i] = pos.Count;
                    pos.Add(p[i]);
                }
            }
            var tri = new List<(int A, int B, int C, int Sub)>();
            for (int s = 0; s < src.subMeshCount; s++)
            {
                var t = src.GetTriangles(s);
                for (int i = 0; i < t.Length; i += 3)
                    if (pt[t[i]] != pt[t[i + 1]] && pt[t[i + 1]] != pt[t[i + 2]] && pt[t[i]] != pt[t[i + 2]])
                        tri.Add((t[i], t[i + 1], t[i + 2], s));
            }
            var by = new HashSet<int>[pos.Count];   // the triangles round a point
            var q = new Q[pos.Count];
            for (int i = 0; i < by.Length; i++)
                by[i] = new HashSet<int>();
            Vector3 P(int corner) => pos[pt[corner]];
            var edges = new Dictionary<(int, int), int>();   // corner pairs: one used by a single triangle is a border or a seam
            for (int i = 0; i < tri.Count; i++)
            {
                var (a, b, c, _) = tri[i];
                var n = Vector3.Cross(P(b) - P(a), P(c) - P(a));
                float area = n.magnitude;
                n = area > 1e-12f ? n / area : Vector3.up;
                var pl = Q.Plane(n, -Vector3.Dot(n, P(a)), area / (size * size) + 1e-7);
                foreach (int v in new[] { a, b, c })
                {
                    by[pt[v]].Add(i);
                    q[pt[v]] += pl;
                }
                foreach (var (u, w) in new[] { (a, b), (b, c), (c, a) })
                {
                    var e = u < w ? (u, w) : (w, u);
                    edges[e] = edges.TryGetValue(e, out int m) ? m + 1 : 1;
                }
            }
            for (int i = 0; i < tri.Count; i++)
            {
                var (a, b, c, _) = tri[i];
                var n = Vector3.Cross(P(b) - P(a), P(c) - P(a)).normalized;
                foreach (var (u, w) in new[] { (a, b), (b, c), (c, a) })
                    if (edges[u < w ? (u, w) : (w, u)] == 1)
                    {
                        var d = P(w) - P(u);
                        var side = Vector3.Cross(d, n).normalized;
                        var pl = Q.Plane(side, -Vector3.Dot(side, P(u)), 0.4 * d.sqrMagnitude / (size * size));
                        q[pt[u]] += pl;
                        q[pt[w]] += pl;
                    }
            }

            var heap = new SortedSet<(double Cost, int From, int To, int Stamp)>();
            var stamp = new int[pos.Count];
            void Offer(int from)
            {
                stamp[from]++;
                double best = double.MaxValue;
                int to = -1;
                foreach (int i in by[from])
                    foreach (int v in new[] { tri[i].A, tri[i].B, tri[i].C })
                        if (pt[v] != from)
                        {
                            double c = (q[from] + q[pt[v]]).At(pos[pt[v]]) + 1e-9 * (pos[from] - pos[pt[v]]).sqrMagnitude / (size * size);
                            if (c < best && Fits(from, pt[v]))
                                (best, to) = (c, pt[v]);
                        }
                if (to >= 0)
                    heap.Add((best, from, to, stamp[from]));
            }
            // where each corner of `from` goes: the corner at `to` it shares a triangle with; none: a seam would tear
            Dictionary<int, int>? Map(int from, int to)
            {
                var m = new Dictionary<int, int>();
                foreach (int i in by[from])
                {
                    var c = new[] { tri[i].A, tri[i].B, tri[i].C };
                    int f = Array.Find(c, v => pt[v] == from), t = Array.FindIndex(c, v => pt[v] == to);
                    if (t >= 0)
                        m[f] = c[t];
                }
                foreach (int i in by[from])
                    foreach (int v in new[] { tri[i].A, tri[i].B, tri[i].C })
                        if (pt[v] == from && !m.ContainsKey(v))
                            return null;
                return m;
            }
            bool Fits(int from, int to)
            {
                if (Map(from, to) == null)
                    return false;
                foreach (int i in by[from])
                {
                    var (a, b, c, _) = tri[i];
                    if (pt[a] == to || pt[b] == to || pt[c] == to)
                        continue;
                    Vector3 M(int v) => pt[v] == from ? pos[to] : P(v);
                    var n0 = Vector3.Cross(P(b) - P(a), P(c) - P(a));
                    var n1 = Vector3.Cross(M(b) - M(a), M(c) - M(a));
                    if (Vector3.Dot(n0.normalized, n1.normalized) < 0.35f)
                        return false;   // (it would fold over)
                }
                return true;
            }
            int left = tri.Count, want = Mathf.RoundToInt(tri.Count * keep);
            for (int i = 0; i < pos.Count; i++)
                Offer(i);
            while (left > want && heap.Count > 0)
            {
                var e = heap.Min;
                heap.Remove(e);
                if (e.Stamp != stamp[e.From] || by[e.From].Count == 0)
                    continue;
                var m = Fits(e.From, e.To) ? Map(e.From, e.To) : null;
                if (m == null)
                {
                    Offer(e.From);
                    continue;
                }
                var round = new HashSet<int>();
                foreach (int i in new List<int>(by[e.From]))
                {
                    var (a, b, c, s) = tri[i];
                    foreach (int v in new[] { a, b, c })
                        round.Add(pt[v]);
                    if (pt[a] == e.To || pt[b] == e.To || pt[c] == e.To)
                    {
                        foreach (int v in new[] { a, b, c })
                            by[pt[v]].Remove(i);
                        left--;
                        continue;
                    }
                    int N(int v) => pt[v] == e.From ? m[v] : v;
                    tri[i] = (N(a), N(b), N(c), s);
                    by[e.To].Add(i);
                }
                by[e.From].Clear();
                stamp[e.From]++;
                q[e.To] += q[e.From];
                round.Remove(e.From);
                round.Add(e.To);
                foreach (int v in round)
                    Offer(v);
            }

            // what's left, packed
            var live = new HashSet<int>();
            foreach (var s in by)
                live.UnionWith(s);
            var order = new List<int>(live);
            order.Sort();
            var to2 = new Dictionary<int, int>();
            var from2 = new List<int>();
            var subs = new List<int>[src.subMeshCount];
            for (int s = 0; s < subs.Length; s++)
                subs[s] = new List<int>();
            foreach (int i in order)
                foreach (int v in new[] { tri[i].A, tri[i].B, tri[i].C })
                {
                    if (!to2.TryGetValue(v, out int k))
                    {
                        to2[v] = k = from2.Count;
                        from2.Add(v);
                    }
                    subs[tri[i].Sub].Add(k);
                }
            var o = new Mesh { name = name, indexFormat = from2.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            T[] Take<T>(T[] all) => all.Length == p.Length ? from2.ConvertAll(i => all[i]).ToArray() : Array.Empty<T>();
            o.vertices = Take(p);
            o.normals = Take(src.normals);
            o.tangents = Take(src.tangents);
            o.uv = Take(src.uv);
            o.colors32 = Take(src.colors32);
            o.subMeshCount = subs.Length;
            for (int s = 0; s < subs.Length; s++)
                o.SetTriangles(subs[s], s);
            o.RecalculateBounds();
            return o;
        }
    }
}
