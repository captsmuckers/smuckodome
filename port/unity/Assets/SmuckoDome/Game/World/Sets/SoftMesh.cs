using System.Collections.Generic;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace SmuckoDome.Game.World.Sets
{
    /// <summary>Light as a thing to see: flat shapes whose colour runs out softly to nothing, added to what's behind them (a halo on the floor, a
    /// headlight's pool, a shine standing in the air). How bright: its material's colour, so it can swell and fade evenly.</summary>
    public sealed class SoftMesh
    {
        readonly List<Vector3> _v = new List<Vector3>();
        readonly List<Color> _c = new List<Color>();
        readonly List<int> _t = new List<int>();
        public Matrix4x4 M = Matrix4x4.identity;

        int Add(Vector3 p, Color c)
        {
            _v.Add(M.MultiplyPoint3x4(p));
            _c.Add(c);
            return _v.Count - 1;
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color ca, Color cb, Color cc, Color cd)
        {
            int i = Add(a, ca);
            Add(b, cb); Add(c, cc); Add(d, cd);
            _t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }

        /// <summary>A flat ring on the ground (y up) from r0 to r1, its colour from c0 to c1; r0 0: a disc.</summary>
        public void Ring(float y, float r0, float r1, Color c0, Color c1, int n = 32)
        {
            for (int k = 0; k < n; k++)
            {
                float a = k * Mathf.PI * 2f / n, b = (k + 1) * Mathf.PI * 2f / n;
                Vector3 P(float an, float r) => new Vector3(Mathf.Cos(an) * r, y, Mathf.Sin(an) * r);
                Quad(P(a, r0), P(b, r0), P(b, r1), P(a, r1), c0, c0, c1, c1);
            }
        }

        /// <summary>A new material for one: black shows nothing, white all of it.</summary>
        public static Material Shine(string name)
        {
            var m = Mats.VertexUnlit(Color.white, name);
            Mats.SetClear(m, additive: true);
            m.SetFloat("_Cull", 0f);
            return m;
        }

        public GameObject? Done(Transform? parent, string name, Material mat)
        {
            if (_t.Count == 0 || !Build.Draws)
                return null;
            var m = new Mesh { name = name };
            m.SetVertices(_v);
            m.SetColors(_c);
            m.SetTriangles(_t, 0);
            var n = new Vector3[_v.Count];
            for (int i = 0; i < n.Length; i++)
                n[i] = Vector3.up;
            m.SetNormals(n);
            m.RecalculateBounds();
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = m;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            g.AddComponent<OwnMesh>().Mesh = m;
            return g;
        }
    }
}
