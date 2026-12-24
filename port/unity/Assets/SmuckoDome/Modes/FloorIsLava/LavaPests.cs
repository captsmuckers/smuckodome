using System.Collections.Generic;
using SmuckoDome.Game.World;
using SmuckoDome.Game.World.Sets;
using UnityEngine;

namespace SmuckoDome.Modes.FloorIsLava
{
    /// <summary>What lives in the works (the rules' critters, LavaEnemies): one metre in their longest, scaled to their size; the walkers stand
    /// on the origin, the flyers have it in their middle; they look along +z. Drawing only, a mesh a kind, made once.</summary>
    public static class LavaPests
    {
        static readonly Color Black = new Color(0.035f, 0.033f, 0.036f), Steel = new Color(0.42f, 0.43f, 0.46f), Iron = new Color(0.14f, 0.14f, 0.155f), Bone = new Color(0.8f, 0.76f, 0.64f), Amber = new Color(0.9f, 0.52f, 0.05f), Rust = new Color(0.40f, 0.19f, 0.09f), Hazard = new Color(0.9f, 0.58f, 0.04f);
        static readonly Color Eye = new Color(1.9f, 0.35f, 0.08f);
        static readonly float[] Two = { -1f, 1f };
        static Vector3 V(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);

        static void Blob(SetMesh m, Vector3 at, Vector3 r, Color top, Color? low = null, int lon = 12, int lat = 7)
        {
            for (int i = 0; i < lat; i++)
            {
                float a0 = Mathf.PI * (i / (float)lat - 0.5f), a1 = Mathf.PI * ((i + 1) / (float)lat - 0.5f);
                for (int k = 0; k < lon; k++)
                {
                    float b0 = Mathf.PI * 2f * k / lon, b1 = Mathf.PI * 2f * (k + 1) / lon;
                    Vector3 P(float a, float b) => new Vector3(Mathf.Cos(a) * Mathf.Cos(b) * r.x, Mathf.Sin(a) * r.y, Mathf.Cos(a) * Mathf.Sin(b) * r.z);
                    m.Quad(at + P(a0, b0), at + P(a0, b1), at + P(a1, b1), at + P(a1, b0), P((a0 + a1) * 0.5f, (b0 + b1) * 0.5f), low is Color l && i < lat * 0.4f ? l : top);
                }
            }
        }

        static void Horn(SetMesh m, Vector3 a, Vector3 b, float r0, float r1, Color c, int sides = 7)
        {
            var was = m.M;
            m.M = was * Matrix4x4.TRS(a, Quaternion.FromToRotation(Vector3.up, b - a), Vector3.one);
            float l = Vector3.Distance(a, b);
            m.Turn(Vector3.zero, new[] { (0f, 0f, c), (r0, 0f, c), (r1, l, c), (0f, l, c) }, sides);
            m.M = was;
        }

        static void Eyes(SetMesh lit, double x, double y, double z, float r)
        {
            foreach (float s in Two)
                Blob(lit, V(s * x, y, z), Vector3.one * r, Eye, null, 7, 5);
        }

        static void Make(string kind, SetMesh m, SetMesh lit)
        {
            switch (kind)
            {
                case "rat":
                {
                    Color fur = new Color(0.17f, 0.14f, 0.13f), skin = new Color(0.5f, 0.27f, 0.25f);
                    Blob(m, V(0, 0.17, -0.02), V(0.13, 0.14, 0.23), fur, fur * 1.5f);
                    Blob(m, V(0, 0.18, 0.24), V(0.085, 0.085, 0.12), fur);
                    Horn(m, V(0, 0.17, 0.3), V(0, 0.14, 0.44), 0.055f, 0.012f, fur * 1.3f);
                    Horn(m, V(0, 0.13, -0.22), V(0.06, 0.05, -0.38), 0.022f, 0.016f, skin); Horn(m, V(0.06, 0.05, -0.38), V(-0.03, 0.03, -0.56), 0.016f, 0.004f, skin);
                    foreach (float s in Two)
                    {
                        Blob(m, V(s * 0.07, 0.27, 0.19), V(0.045, 0.05, 0.012), skin, null, 8, 5);
                        foreach (float z in new[] { 0.13f, -0.14f })
                            Horn(m, V(s * 0.08, 0.12, z), V(s * 0.1, 0.0, z + 0.03), 0.032f, 0.02f, skin);
                    }
                    Eyes(lit, 0.045, 0.215, 0.32, 0.014f);
                    break;
                }
                case "wasp":
                {
                    Blob(m, V(0, 0, 0.08), V(0.12, 0.12, 0.13), Black);
                    m.M = Matrix4x4.TRS(V(0, -0.02, 0), Quaternion.Euler(-105f, 0, 0), Vector3.one);
                    m.Turn(Vector3.zero, new[] { (0.05f, 0f, Black), (0.12f, 0.05f, Amber), (0.14f, 0.12f, Black), (0.14f, 0.18f, Amber), (0.12f, 0.24f, Black), (0.08f, 0.3f, Amber), (0.02f, 0.36f, Steel), (0f, 0.46f, Steel) }, 12);
                    m.M = Matrix4x4.identity;
                    Blob(m, V(0, 0.02, 0.24), V(0.09, 0.085, 0.07), Amber, Black);
                    foreach (float s in Two)
                    {
                        Horn(m, V(s * 0.04, 0.08, 0.26), V(s * 0.09, 0.17, 0.36), 0.009f, 0.005f, Black, 5);
                        for (int i = 0; i < 3; i++)
                            Horn(m, V(s * 0.07, -0.07, 0.1 - i * 0.05), V(s * 0.15, -0.26, 0.08 - i * 0.09), 0.013f, 0.005f, Black, 5);
                        foreach (float f in Two)   // (the wings: seen from both sides)
                            m.Quad(V(s * 0.04, 0.1, 0.1), V(s * 0.44, 0.2, 0.08), V(s * 0.42, 0.18, -0.1), V(s * 0.05, 0.1, -0.02), V(0, f, 0), new Color(0.42f, 0.3f, 0.17f));
                    }
                    Eyes(lit, 0.06, 0.045, 0.28, 0.03f);
                    break;
                }
                case "robot":   // a cleaning machine that nobody has switched off
                {
                    m.Box(V(0, 0.2, 0), V(0.62, 0.22, 0.66), Hazard, 0.04f);
                    m.Box(V(0, 0.33, -0.04), V(0.48, 0.08, 0.46), Iron, 0.02f);
                    foreach (float s in Two)
                    {
                        m.Box(V(s * 0.34, 0.13, 0), V(0.12, 0.26, 0.74), Black, 0.05f);
                        for (int i = 0; i < 6; i++)
                            m.Box(V(s * 0.34, 0.27, -0.28 + i * 0.112), V(0.13, 0.03, 0.05), Iron * 1.6f, 0f);
                        m.Bar(V(s * 0.2, 0.3, 0.22), V(s * 0.26, 0.34, 0.5), 0.05f, Steel);
                        m.Box(V(s * 0.26, 0.33, 0.52), V(0.12, 0.05, 0.1), Steel, 0.01f);
                    }
                    m.Turn(V(0, 0.36, -0.02), new[] { (0.09f, 0f, Steel), (0.09f, 0.3f, Steel), (0.17f, 0.32f, Iron), (0.19f, 0.42f, Hazard), (0.15f, 0.54f, Hazard), (0f, 0.6f, Hazard) }, 12);
                    lit.Box(V(0, 0.8, 0.165), V(0.2, 0.05, 0.03), Eye, 0f);
                    m.Bar(V(-0.12, 0.92, -0.05), V(-0.14, 1.0, -0.08), 0.02f, Black);
                    break;
                }
                case "ghost":   // what is left of a caster: his apron, his mask
                {
                    Color cloth = new Color(0.46f, 0.49f, 0.5f);
                    m.Turn(V(0, -0.5, 0), new[] { (0.07f, 0f, cloth * 0.4f), (0.2f, 0.12f, cloth * 0.55f), (0.24f, 0.36f, cloth * 0.8f), (0.25f, 0.56f, cloth), (0.17f, 0.7f, cloth), (0.17f, 0.78f, cloth), (0.18f, 0.9f, cloth), (0.1f, 1f, cloth), (0f, 1.02f, cloth) }, 13);
                    for (int i = 0; i < 9; i++)
                    {
                        float a = i * Mathf.PI * 2f / 9f;
                        Horn(m, V(Mathf.Cos(a) * 0.19, -0.34, Mathf.Sin(a) * 0.19), V(Mathf.Cos(a) * 0.2, -0.5 - (i % 3) * 0.05, Mathf.Sin(a) * 0.2 - 0.04), 0.07f, 0.008f, cloth * 0.5f, 5);
                    }
                    m.Box(V(0, 0.3, 0.13), V(0.27, 0.32, 0.12), Iron, 0.05f);
                    lit.Box(V(0, 0.34, 0.196), V(0.19, 0.07, 0.01), new Color(0.35f, 1.1f, 0.9f), 0f);
                    foreach (float s in Two)
                    {
                        Horn(m, V(s * 0.2, 0.12, 0.02), V(s * 0.3, 0.02, 0.26), 0.085f, 0.05f, cloth * 0.85f);
                        m.Box(V(s * 0.3, 0.02, 0.31), V(0.09, 0.08, 0.13), Rust, 0.03f);
                    }
                    break;
                }
                case "cat":
                {
                    Blob(m, V(0, 0.42, -0.05), V(0.14, 0.15, 0.32), Black);
                    Blob(m, V(0, 0.62, 0.27), V(0.13, 0.12, 0.13), Black);
                    Blob(m, V(0, 0.57, 0.38), V(0.06, 0.045, 0.05), Black * 1.8f);
                    foreach (float s in Two)
                    {
                        Horn(m, V(s * 0.075, 0.7, 0.26), V(s * 0.1, 0.86, 0.25), 0.05f, 0.006f, Black, 5);
                        foreach (float z in new[] { 0.17f, -0.27f })
                            Horn(m, V(s * 0.08, 0.38, z), V(s * 0.09, 0.0, z + 0.02), 0.05f, 0.036f, Black);
                    }
                    Horn(m, V(0, 0.46, -0.34), V(0, 0.72, -0.48), 0.035f, 0.032f, Black); Horn(m, V(0, 0.72, -0.48), V(0.05, 0.98, -0.42), 0.032f, 0.018f, Black);
                    foreach (float s in Two)
                        Blob(lit, V(s * 0.055, 0.645, 0.375), V(0.024, 0.02, 0.014), new Color(0.9f, 1.2f, 0.12f), null, 7, 5);
                    break;
                }
                case "dog":   // the yard's dog, a spiked collar
                {
                    Color coat = new Color(0.32f, 0.2f, 0.12f);
                    Blob(m, V(0, 0.4, -0.06), V(0.18, 0.19, 0.34), coat, coat * 0.7f);
                    Blob(m, V(0, 0.44, 0.16), V(0.2, 0.21, 0.2), coat);
                    Blob(m, V(0, 0.58, 0.34), V(0.16, 0.15, 0.15), coat * 1.1f);
                    m.Box(V(0, 0.52, 0.47), V(0.19, 0.14, 0.16), coat * 0.55f, 0.05f);
                    m.Box(V(0, 0.45, 0.49), V(0.17, 0.05, 0.14), Black, 0.02f);
                    foreach (float s in Two)
                    {
                        Horn(m, V(s * 0.06, 0.45, 0.555), V(s * 0.06, 0.53, 0.56), 0.016f, 0.004f, Bone, 5);
                        Horn(m, V(s * 0.12, 0.68, 0.3), V(s * 0.19, 0.76, 0.27), 0.055f, 0.012f, coat * 0.6f, 5);
                        foreach (float z in new[] { 0.18f, -0.28f })
                            Horn(m, V(s * 0.13, 0.36, z), V(s * 0.14, 0.0, z + 0.02), 0.075f, 0.055f, coat * 0.8f);
                    }
                    for (int i = 0; i < 9; i++)
                    {
                        var d = Quaternion.Euler(0, 0, i * 40f) * Vector3.up;
                        Horn(m, V(0, 0.5, 0.24) + d * 0.17f, V(0, 0.5, 0.24) + d * 0.27f, 0.025f, 0.004f, Steel, 5);
                    }
                    Horn(m, V(0, 0.48, -0.36), V(0, 0.6, -0.46), 0.035f, 0.012f, coat);
                    Eyes(lit, 0.075, 0.62, 0.47, 0.018f);
                    break;
                }
                case "bat":
                    Blob(m, V(0, 0, 0), V(0.1, 0.13, 0.1), Black);
                    Blob(m, V(0, 0.15, 0.05), V(0.085, 0.08, 0.08), Black * 1.6f);
                    foreach (float s in Two)
                    {
                        Horn(m, V(s * 0.05, 0.2, 0.04), V(s * 0.085, 0.34, 0.03), 0.035f, 0.005f, Black, 5);
                        foreach (float f in Two)
                        {
                            m.Quad(V(s * 0.07, 0.08, 0), V(s * 0.3, 0.2, -0.02), V(s * 0.27, -0.1, -0.04), V(s * 0.07, -0.08, -0.01), V(0, 0, f), new Color(0.13f, 0.06f, 0.07f));
                            m.Quad(V(s * 0.3, 0.2, -0.02), V(s * 0.52, 0.08, -0.05), V(s * 0.44, -0.12, -0.06), V(s * 0.27, -0.1, -0.04), V(0, 0, f), new Color(0.10f, 0.05f, 0.055f));
                        }
                        Horn(m, V(s * 0.07, 0.09, 0.005), V(s * 0.3, 0.21, -0.015), 0.014f, 0.01f, Black * 2f, 5); Horn(m, V(s * 0.3, 0.21, -0.015), V(s * 0.52, 0.08, -0.05), 0.01f, 0.004f, Black * 2f, 5);
                    }
                    Eyes(lit, 0.035, 0.17, 0.12, 0.016f);
                    break;
                case "spider":
                    Blob(m, V(0, 0.2, -0.12), V(0.15, 0.13, 0.17), Black * 1.4f);
                    Blob(m, V(0, 0.16, 0.07), V(0.09, 0.07, 0.1), Black * 2.2f);
                    for (int i = 0; i < 4; i++)
                        foreach (float s in Two)
                        {
                            float a = (55f - i * 37f) * Mathf.Deg2Rad;
                            Vector3 hip = V(s * 0.06, 0.16, 0.07), knee = V(s * 0.27 * Mathf.Cos(a), 0.33, 0.05 + 0.27 * Mathf.Sin(a)), foot = V(s * 0.5 * Mathf.Cos(a), 0, 0.05 + 0.46 * Mathf.Sin(a));
                            Horn(m, hip, knee, 0.02f, 0.017f, Black * 1.6f, 5); Horn(m, knee, foot, 0.017f, 0.005f, Rust, 5);
                        }
                    Eyes(lit, 0.03, 0.2, 0.155, 0.014f); Eyes(lit, 0.06, 0.185, 0.14, 0.01f);
                    break;
            }
        }

        static readonly Dictionary<string, (Mesh? Body, Mesh? Lit)> _made = new Dictionary<string, (Mesh?, Mesh?)>();
        static Material? _eyes;

        static Mesh? Take(SetMesh m, string name, bool raw)
        {
            if (m.Done(null!, "pest " + name, null, true, raw) is not { } g)
                return null;
            Object.DontDestroyOnLoad(g);   // (the mesh goes with its object: kept, switched off)
            g.SetActive(false);
            return g.GetComponent<MeshFilter>().sharedMesh;
        }

        /// <summary>A kind's looks under t, s metres in its longest; false when there is no such kind (the plain shape then).</summary>
        public static bool Draw(Transform t, string kind, float s)
        {
            if (!_made.TryGetValue(kind, out var p) || p.Body == null)
            {
                SetMesh m = new SetMesh(), lit = new SetMesh();
                Make(kind, m, lit);
                if (m.Triangles == 0)
                    return false;
                _made[kind] = p = (Take(m, kind, false), Take(lit, kind + " eyes", true));
            }
            if (_eyes == null)
                _eyes = Mats.VertexUnlit(Color.white, "pest eyes");
            foreach (var (mesh, mat) in new[] { (p.Body, Mats.VertexLit()), (p.Lit, _eyes) })
            {
                if (mesh == null)
                    continue;
                var g = new GameObject("look");
                g.transform.SetParent(t, false);
                g.transform.localScale = Vector3.one * s;
                g.AddComponent<MeshFilter>().sharedMesh = mesh;
                g.AddComponent<MeshRenderer>().sharedMaterial = mat;
            }
            return true;
        }
    }
}
