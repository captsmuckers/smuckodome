using System.Collections.Generic;
using UnityEngine;

namespace SmuckoDome.Game.World
{
    /// <summary>--mesh-check (tools): every 5 seconds the log names each new mesh in the scene that has a corner whose normal is no direction (zero, or
    /// not a number). The light on such a face has no result, and the bloom makes a white flash of it (2026-12-23, thin plates in Junkyard Hill).
    /// Meshes that can't be read any more are only counted.</summary>
    public static class MeshCheck
    {
        static readonly HashSet<Mesh> _seen = new HashSet<Mesh>();
        static readonly List<Vector3> _n = new List<Vector3>();
        static float _next;
        static int _shut;

        public static void Frame()
        {
            if (Time.realtimeSinceStartup < _next)
                return;
            _next = Time.realtimeSinceStartup + 5f;
            int now = 0;
            foreach (var f in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var m = f.sharedMesh;
                if (m == null || !_seen.Add(m))
                    continue;
                now++;
                if (!m.isReadable)
                {
                    _shut++;
                    continue;
                }
                m.GetNormals(_n);
                int bad = Bad(_n);
                if (bad > 0)
                    Debug.LogWarning("mesh-check: " + Path(f.transform) + ", mesh " + m.name + ": " + bad + " of " + _n.Count + " corners have no normal");
            }
            if (now > 0)
                Debug.Log("mesh-check: " + _seen.Count + " meshes seen, " + _shut + " of them can't be read");
        }

        /// <summary>How many of them are no direction.</summary>
        public static int Bad(List<Vector3> normals)
        {
            int bad = 0;
            foreach (var n in normals)
                if (!(n.sqrMagnitude > 0.25f))   // (written so that a NaN counts as well)
                    bad++;
            return bad;
        }

        /// <summary>The normals n of a mesh being made (corners v, triangles t), every one a direction when this returns: a corner without one gets its
        /// faces' own, or up where they have no surface. (Unity's `normalized` gives zero for anything shorter than a hundredth of a millimetre:
        /// the bevels of small things.) Returns n.</summary>
        public static List<Vector3> Heal(List<Vector3> v, List<Vector3> n, List<int> t)
        {
            bool all = true;
            for (int i = 0; i < n.Count && all; i++)
                all = n[i].sqrMagnitude > 0.25f;
            if (all || n.Count != v.Count)
                return n;
            var sum = new Dictionary<int, Vector3>();
            for (int k = 0; k + 2 < t.Count; k += 3)
            {
                int a = t[k], b = t[k + 1], c = t[k + 2];
                bool Bare(int i) => !(n[i].sqrMagnitude > 0.25f);
                if (!Bare(a) && !Bare(b) && !Bare(c))
                    continue;
                var f = Unit(Vector3.Cross(Unit(v[b] - v[a]), Unit(v[c] - v[a])));
                foreach (int i in new[] { a, b, c })
                    if (Bare(i))
                        sum[i] = (sum.TryGetValue(i, out var s) ? s : Vector3.zero) + f;
            }
            for (int i = 0; i < n.Count; i++)
                if (!(n[i].sqrMagnitude > 0.25f))
                {
                    // (one that's only short, not without a direction, keeps it)
                    var u = Unit(n[i]);
                    if (u == Vector3.zero && sum.TryGetValue(i, out var s))
                        u = Unit(s);
                    n[i] = u != Vector3.zero ? u : Vector3.up;
                }
            return n;
        }

        /// <summary>The same for a mesh that has been through RecalculateNormals (it leaves a corner of nothing but thin faces at zero).</summary>
        public static void Heal(Mesh m)
        {
            var n = new List<Vector3>();
            m.GetNormals(n);
            if (Bad(n) == 0)
                return;
            var v = new List<Vector3>();
            m.GetVertices(v);
            var t = new List<int>();
            for (int i = 0; i < m.subMeshCount; i++)
                if (m.GetTopology(i) == MeshTopology.Triangles)
                    t.AddRange(m.GetTriangles(i));
            m.SetNormals(Heal(v, n, t));
        }

        /// <summary>One long, however short it was; zero only for zero (and for what isn't a number).</summary>
        static Vector3 Unit(Vector3 d)
        {
            float big = Mathf.Max(Mathf.Abs(d.x), Mathf.Max(Mathf.Abs(d.y), Mathf.Abs(d.z)));
            return big > 0f && !float.IsInfinity(big) && !float.IsNaN(d.x + d.y + d.z) ? (d / big).normalized : Vector3.zero;
        }

        static string Path(Transform t)
        {
            string s = t.name;
            for (var p = t.parent; p != null; p = p.parent)
                s = p.name + "/" + s;
            return s;
        }
    }
}
