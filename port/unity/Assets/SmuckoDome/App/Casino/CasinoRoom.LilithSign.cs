using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using SmuckoDome.Game.World.Signs;
using UnityEngine;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// The sign over THE LOUNGE's doorway (2026-12-21, the owner on plain text signs: "this looks cheap"): Lilith's signature, bent by
    /// hand in red neon in a wrought-iron frame: candle flames for the dots, a bad h, a drop that falls from the flourish, a bat on
    /// top. It borrows the sign kit's glass (Game/World/Signs/NeonTubes, SignMotion); the drawing is hers alone. Visual only.
    /// </summary>
    public static partial class CasinoRoom
    {
        /// <summary>Tubes of the signature: colour, behaviour (NeonTubes' letters), path (100 units = <see cref="SignUnit"/> m, y down).</summary>
        static readonly (char C, char Act, string Path)[] Signature =
        {
            ('r', '0', "M18,36 C36,32 58,16 53,3 C48,-7 37,6 33,25 C28,48 26,64 14,75 C4,82 -2,72 9,68 C26,64 40,88 64,78"),
            ('r', '0', "M64,78 C73,72 78,58 80,46 C77,60 75,79 86,79 C93,79 99,72 103,64"),
            ('w', '0', "M82,32 C79,28 82,23 84,19 C87,23 89,28 86,32 C85,34 83,34 82,32"),
            ('r', '0', "M103,64 C116,44 126,12 117,6 C108,3 106,40 108,62 C109,77 117,81 125,76 C131,72 135,66 138,58"),
            ('r', '0', "M138,58 C141,54 143,50 144,46 C141,60 139,79 150,79 C157,79 163,72 167,64"),
            ('w', '0', "M146,32 C143,28 146,23 148,19 C151,23 153,28 150,32 C149,34 147,34 146,32"),
            ('r', '0', "M167,64 C175,50 179,30 181,12 C176,40 171,79 184,79 C191,79 197,72 201,64"),
            ('r', '0', "M164,36 C174,31 190,33 206,26"),
            ('r', 'f', "M201,64 C214,44 223,12 214,6 C205,3 202,42 200,80 C203,60 214,46 222,49 C231,53 219,79 233,79 C240,79 246,72 250,64"),
            ('r', '0', "M252,8 C256,13 255,21 248,26"),
            ('r', '0', "M250,64 C259,54 264,48 266,40 C269,54 281,64 273,76 C266,84 254,81 253,73"),
            ('r', '0', "M273,76 C262,98 200,92 130,97 C90,100 54,104 30,110"),
            ('r', '1', "M30,115 C26,121 27,126 30,126 C33,126 34,121 30,115"),
            ('r', '2', "M30,132 C25,139 26,145 30,145 C34,145 35,139 30,132"),
        };

        static readonly string[] Ironwork =
        {
            "M-40,60 C-60,20 -30,-10 0,4 C22,16 6,42 -10,30 C-18,22 -8,14 -2,20", "M330,60 C350,20 320,-10 290,4 C268,16 284,42 300,30 C308,22 298,14 292,20",
            "M0,4 C50,-46 110,-52 145,-52 C180,-52 240,-46 290,4", "M-40,60 C-46,96 -14,124 18,122 C40,120 40,98 24,100 C14,102 16,112 24,110",
            "M330,60 C336,96 304,124 272,122 C250,120 250,98 266,100 C276,102 274,112 266,110", "M18,122 C70,132 110,130 145,142 C180,130 220,132 272,122", "M145,142 L145,158", "M145,-52 L145,-66",
        };
        const string BatPath = "M50,30 L44,20 L42,34 C30,26 14,28 2,46 C14,42 20,48 24,58 C32,50 38,54 42,64 Q46,58 50,78 Q54,58 58,64 C62,54 68,50 76,58 C80,48 86,42 98,46 C86,28 70,26 58,34 L56,20 Z";
        /// <summary>Metres to 100 units of the drawing; its middle (x) and foot (y) in units.</summary>
        const float SignUnit = 0.92f, SignMidX = 145f, SignFoot = 158f;

        /// <summary>The sign, its foot at `at` (room space), facing the casino floor (-x).</summary>
        static void LilithSign(Transform m, Vec3 at)
        {
            if (!Bld.Draws)
                return;
            var g = new GameObject("LilithsSign");
            g.transform.SetParent(m, false);
            g.transform.localPosition = at.ToUnity();
            g.transform.localRotation = Quaternion.LookRotation(Vector3.left, Vector3.up);
            var iron = Mats.Lit(new Color(0.24f, 0.21f, 0.22f), "wrought_iron");
            iron.SetFloat("_Metallic", 0.25f);
            iron.SetFloat("_Smoothness", 0.45f);
            foreach (var d in Ironwork)
                Bent(g.transform, d, iron, 0.024f, 0.09f, Vector2.zero, 1f);
            // (four pins to the wall)
            foreach (var p in new[] { new Vector2(-40, 60), new Vector2(330, 60), new Vector2(60, -36), new Vector2(230, -36) })
                Bent(g.transform, "M0,0 L0,1", iron, 0.05f, 0.03f, p, 1f);
            var motion = SignMotion.On(m);
            foreach (var (c, act, d) in Signature)
            {
                var on = NeonTubes.Lit(c);
                var r = Bent(g.transform, d, on, 0.017f, 0.17f, Vector2.zero, 1f);
                if (act != '0')
                    motion.Add(r, on, NeonTubes.Off, act, 0f);
            }
            Bent(g.transform, BatPath, NeonTubes.Lit('r'), 0.014f, 0.17f, new Vector2(145f - 33f, -106f), 0.66f);
            // (its glow on the arch and the floor before the door)
            PointLight(m, at + new Vec3(-0.9f, 0.6f, 0), new Rgba(1.0f, 0.1f, 0.08f), 5.0f, 5.0f);
        }

        /// <summary>One line swept into a round tube (radius r, z off the wall), added to a mesh's lists; map: the drawing's point to
        /// the mesh's plane.</summary>
        internal static void Sweep(List<Vector3> v, List<Vector3> n, List<int> t, List<Vector2> line, System.Func<Vector2, Vector2> map, float r, float z, int sides)
        {
            var q = new List<Vector2>();
            foreach (var a in line)
            {
                var u = map(a);
                if (q.Count == 0 || (u - q[q.Count - 1]).sqrMagnitude > 1e-6f)
                    q.Add(u);
            }
            for (int i = 0; i < q.Count && q.Count > 1; i++)
            {
                var d0 = i > 0 ? (q[i] - q[i - 1]).normalized : (q[1] - q[0]).normalized;
                var d1 = i < q.Count - 1 ? (q[i + 1] - q[i]).normalized : d0;
                var dir = (d0 + d1).sqrMagnitude > 1e-3f ? (d0 + d1).normalized : d1;
                var side = new Vector2(-dir.y, dir.x);
                for (int k = 0; k < sides; k++)
                {
                    float an = 2f * Mathf.PI * k / sides;
                    var nn = new Vector3(side.x * Mathf.Cos(an), side.y * Mathf.Cos(an), Mathf.Sin(an));
                    v.Add(new Vector3(q[i].x, q[i].y, z) + nn * r);
                    n.Add(nn);
                }
                if (i == 0)
                    continue;
                int c = v.Count - sides, l = c - sides;
                for (int k = 0; k < sides; k++)
                {
                    int w = (k + 1) % sides;
                    t.Add(l + k); t.Add(l + w); t.Add(c + k);
                    t.Add(l + w); t.Add(c + w); t.Add(c + k);
                }
            }
        }

        /// <summary>A path of the drawing swept into a round rod (radius r m, z m off the wall).</summary>
        static MeshRenderer Bent(Transform p, string path, Material mat, float r, float z, Vector2 move, float scale)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var t = new List<int>();
            foreach (var line in NeonTubes.Flatten(path))
            {
                // (x runs to the viewer's right: -X for a sign facing +Z)
                Sweep(v, n, t, line, a => new Vector2(-(a.x * scale + move.x - SignMidX), SignFoot - (a.y * scale + move.y)) * (SignUnit / 100f), r, z, 8);
            }
            var mesh = new Mesh { name = "bent" };
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            var g = new GameObject("bent");
            g.transform.SetParent(p, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = g.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return mr;
        }

        /// <summary>A portrait of ours (Resources/Lounge, tools/lounge_art/make_paintings.py) in the decor pack's frame, its canvas
        /// swapped; false without the pack.</summary>
        static bool Portrait(Transform m, string art, Vec3 at, float size, float yaw)
        {
            var g = Bld.Model(m, "lounge/painting", at, new Vec3(0, size, 0), yaw);
            if (g == null)
                return false;
            foreach (var r in g.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] == null || mats[i].name.StartsWith("Painting (", System.StringComparison.Ordinal))
                        mats[i] = Canvas(art);
                r.sharedMaterials = mats;
            }
            return true;
        }

        static readonly Dictionary<string, Material> _canvas = new Dictionary<string, Material>();

        static Material Canvas(string art)
        {
            if (_canvas.TryGetValue(art, out var c) && c != null)
                return c;
            c = Mats.Lit(Color.white, art);
            c.SetTexture("_BaseMap", Resources.Load<Texture2D>("Lounge/" + art));
            c.SetFloat("_Smoothness", 0.25f);
            return _canvas[art] = c;
        }
    }
}
