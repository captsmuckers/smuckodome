using System.Collections.Generic;
using UnityEngine;

namespace SmuckoDome.Game.World
{
    /// <summary>The dealer's visor (2026-12-23: it was the ball cap dyed green, and under the cage's lamps a green box): a dark band round the head and a see-through green
    /// shade in front. Made here once; its front is where the ball cap's is (+x: the catalogue turns both by 90 degrees), about 1 wide.</summary>
    public static class VisorModel
    {
        public const string Id = "dealer_visor";
        static Mesh? _band, _shade;

        static Mesh Made(List<Vector3> v, List<int> t, string name)
        {
            var m = new Mesh { name = name };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>A strip between two lines of points, seen from both sides, `thick` through (along `through`).</summary>
        static void Strip(List<Vector3> v, List<int> t, IReadOnlyList<Vector3> a, IReadOnlyList<Vector3> b, System.Func<int, Vector3> through, bool closed)
        {
            int n = a.Count;
            Vector3 P(int side, int i) => side switch { 0 => a[i], 1 => b[i], 2 => b[i] + through(i), _ => a[i] + through(i) };
            for (int s = 0; s < 4; s++)
                for (int i = 0; i + (closed ? 0 : 1) < n; i++)
                {
                    int j = (i + 1) % n, o = v.Count, u = (s + 1) % 4;
                    v.Add(P(s, i)); v.Add(P(u, i)); v.Add(P(s, j)); v.Add(P(u, j));
                    t.AddRange(new[] { o, o + 1, o + 2, o + 2, o + 1, o + 3 });
                }
            if (closed)
                return;
            foreach (int i in new[] { 0, n - 1 })
            {
                int o = v.Count;
                for (int s = 0; s < 4; s++)
                    v.Add(P(s, i));
                t.AddRange(i == 0 ? new[] { o, o + 2, o + 1, o, o + 3, o + 2 } : new[] { o, o + 1, o + 2, o, o + 2, o + 3 });
            }
        }

        static void Make()
        {
            const float rx = 0.46f, rz = 0.40f;
            // the band: low at the back, all the way round
            var lo = new List<Vector3>();
            var hi = new List<Vector3>();
            const int n = 40;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n, c = Mathf.Cos(a), s = Mathf.Sin(a);
                lo.Add(new Vector3(-c * rx, 0.02f, s * rz));
                hi.Add(new Vector3(-c * rx * 0.985f, 0.15f, s * rz * 0.985f));
            }
            var v = new List<Vector3>();
            var t = new List<int>();
            Strip(v, t, lo, hi, i => new Vector3(-lo[i].x, 0f, -lo[i].z).normalized * 0.03f, true);
            _band = Made(v, t, "visor band");
            // the shade: from the band's front outwards and down
            var near = new List<Vector3>();
            var far = new List<Vector3>();
            for (int i = 0; i <= 24; i++)
            {
                float k = i / 24f * 2f - 1f, a = k * 78f * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a), w = Mathf.Sqrt(Mathf.Max(0f, 1f - k * k));
                near.Add(new Vector3(-c * rx * 1.005f, 0.055f, s * rz * 1.005f));
                far.Add(new Vector3(-c * rx * 1.005f - 0.36f * w, 0.055f - 0.075f * w - 0.02f * k * k * w, s * (rz * 1.005f + 0.05f * w)));
            }
            v = new List<Vector3>();
            t = new List<int>();
            Strip(v, t, near, far, i => new Vector3(0f, 0.012f, 0f), false);
            _shade = Made(v, t, "visor shade");
        }

        /// <summary>The visor under `parent` (nothing where nothing draws).</summary>
        public static GameObject? Put(Transform parent)
        {
            if (!Build.Draws)
                return null;
            if (_band == null || _shade == null)
                Make();
            var g = new GameObject("visor");
            g.transform.SetParent(parent, false);
            void Part(Mesh m, Material mat)
            {
                var p = new GameObject(m.name);
                p.transform.SetParent(g.transform, false);
                p.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // (made with its front to -x)
                p.AddComponent<MeshFilter>().sharedMesh = m;
                p.AddComponent<MeshRenderer>().sharedMaterial = mat;
            }
            var band = Mats.Lit(new Color(0.045f, 0.04f, 0.04f), "visor band");
            band.SetFloat("_Smoothness", 0.35f);
            var shade = Mats.Lit(new Color(0.04f, 0.52f, 0.20f, 0.72f), "visor shade");
            shade.SetFloat("_Smoothness", 0.7f);
            Part(_band!, band);
            Part(_shade!, shade);
            return g;
        }
    }
}
