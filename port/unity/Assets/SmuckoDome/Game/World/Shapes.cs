using UnityEngine;

namespace SmuckoDome.Game.World
{
    /// <summary>Procedural meshes Godot has as built-ins (TorusMesh) and Unity doesn't.</summary>
    public static class Shapes
    {
        /// <summary>Godot TorusMesh (y up, in the xz plane): inner / outer radius, rings round the centre line, segs round
        /// the tube.</summary>
        public static Mesh Torus(float rIn, float rOut, int rings = 48, int segs = 12)
        {
            float rc = (rIn + rOut) * 0.5f, rt = (rOut - rIn) * 0.5f;
            var v = new Vector3[(rings + 1) * (segs + 1)];
            var n = new Vector3[v.Length];
            for (int i = 0; i <= rings; i++)
            {
                float a = i * Mathf.PI * 2f / rings;
                var c = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                for (int j = 0; j <= segs; j++)
                {
                    float b = j * Mathf.PI * 2f / segs;
                    var nn = c * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b);
                    v[i * (segs + 1) + j] = c * rc + nn * rt;
                    n[i * (segs + 1) + j] = nn;
                }
            }
            var tri = new int[rings * segs * 6];
            int t = 0;
            for (int i = 0; i < rings; i++)
                for (int j = 0; j < segs; j++)
                {
                    int a0 = i * (segs + 1) + j, a1 = a0 + segs + 1;
                    tri[t++] = a0; tri[t++] = a0 + 1; tri[t++] = a1;
                    tri[t++] = a1; tri[t++] = a0 + 1; tri[t++] = a1 + 1;
                }
            var m = new Mesh { name = "torus", vertices = v, normals = n, triangles = tri };
            m.RecalculateBounds();
            return m;
        }
    }
}
