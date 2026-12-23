using System;
using System.Collections.Generic;
using System.Globalization;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using SmuckoDome.Game.World.Signs;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// The casino's signs (2026-12-21, the owner: "I don't like these big text designs"): pictures bent in neon where words in plain
    /// letters were. Our own drawings (Resources/Casino/casino_shapes.txt, written by tools/signs/make_casino_signs.py) with the sign
    /// kit's glass, colours and motion (Game/World/Signs). Two kinds: a room's sign, a picture alone (<see cref="Pic"/>), and a game's
    /// name plate, all of one style (<see cref="Plate"/>): black lacquer, a brass rim, the game's picture and its name in thin tubes.
    /// Working displays stay text. Visual only.
    /// </summary>
    public static class CasinoSigns
    {
        sealed class Shape
        {
            public float Width;
            public readonly List<(char C, char A, string Path)> Tubes = new List<(char, char, string)>();
            public List<(char C, char A, Mesh Mesh)>? Made;
        }
        static Dictionary<string, Shape>? _shapes;
        static Material? _exit, _lacquer, _brass, _iron;

        /// <summary>The tube's radius in drawing units (of 100).</summary>
        const float Radius = 1.9f;

        public static IReadOnlyCollection<string> Names => Load().Keys;
        /// <summary>A drawing's width at height 1.</summary>
        public static float Width(string shape) => Load().TryGetValue(shape, out var s) ? s.Width / 100f : 0f;

        static Dictionary<string, Shape> Load()
        {
            if (_shapes != null)
                return _shapes;
            _shapes = new Dictionary<string, Shape>(StringComparer.Ordinal);
            var t = Resources.Load<TextAsset>("Casino/casino_shapes");
            Shape? cur = null;
            foreach (var raw in (t != null ? t.text : "").Split('\n'))
            {
                var l = raw.Trim();
                if (l == "" || l[0] == '#')
                    continue;
                if (l[0] == '=')
                {
                    var f = l.Substring(1).Trim().Split(' ');
                    _shapes[f[0]] = cur = new Shape { Width = float.Parse(f[1], CultureInfo.InvariantCulture) };
                }
                else
                    cur?.Tubes.Add((l[0], l[1], l.Substring(3)));
            }
            return _shapes;
        }

        /// <summary>A drawing's meshes, one a colour and behaviour: 1 unit high, centred, x to the viewer's right (-X: it faces +Z).</summary>
        static List<(char C, char A, Mesh Mesh)> Meshes(Shape s, string name)
        {
            if (s.Made != null && (s.Made.Count == 0 || s.Made[0].Mesh != null))
                return s.Made;
            s.Made = new List<(char, char, Mesh)>();
            foreach (var c in s.Tubes)
            {
                if (s.Made.Exists(m => m.C == c.C && m.A == c.A))
                    continue;
                var v = new List<Vector3>();
                var n = new List<Vector3>();
                var t = new List<int>();
                foreach (var d in s.Tubes)
                    if (d.C == c.C && d.A == c.A)
                        foreach (var line in NeonTubes.Flatten(d.Path))
                            CasinoRoom.Sweep(v, n, t, line, a => new Vector2(-(a.x - s.Width * 0.5f), 50f - a.y) / 100f, Radius / 100f, 0f, 6);
                var mesh = new Mesh { name = "casino_" + name + "_" + c.C + c.A };
                if (v.Count > 65000)
                    mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(v);
                mesh.SetNormals(n);
                mesh.SetTriangles(t, 0);
                mesh.RecalculateBounds();
                s.Made.Add((c.C, c.A, mesh));
            }
            return s.Made;
        }

        /// <summary>A holder centred at `at` in p's space (room axes), its front toward yaw as the room's labels count it (0: +Z, 90: +X).</summary>
        static Transform Holder(Transform p, string name, Vec3 at, float yaw)
        {
            var g = new GameObject(name).transform;
            g.SetParent(p, false);
            g.localPosition = at.ToUnity();
            float a = yaw * MathF.PI / 180f;
            g.localRotation = Quaternion.LookRotation(new Vec3(MathF.Sin(a), 0f, MathF.Cos(a)).ToUnity(), Vector3.up);
            return g;
        }

        static void Glass(Transform g, IEnumerable<(char C, char A, Mesh Mesh)> parts, Vector3 at, float h, Transform motionRoot)
        {
            var motion = SignMotion.On(motionRoot);
            foreach (var (c, act, mesh) in parts)
            {
                var o = new GameObject("tubes_" + c + act).transform;
                o.SetParent(g, false);
                o.localPosition = at;
                o.localScale = Vector3.one * h;
                o.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = o.gameObject.AddComponent<MeshRenderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                bool dead = act == 'd';
                r.sharedMaterial = dead ? NeonTubes.Off : NeonTubes.Lit(c);
                if (!dead && act != '0')
                    motion.Add(r, NeonTubes.Lit(c), NeonTubes.Off, act, 0f);
            }
        }

        static void Slab(Transform g, Vector3 at, Vector3 size, Material mat)
        {
            var o = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.DestroyImmediate(o.GetComponent<Collider>());
            o.transform.SetParent(g, false);
            o.transform.localPosition = at;
            o.transform.localScale = size;
            o.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        static Material Iron => _iron != null ? _iron : (_iron = Mats.Lit(new Color(0.07f, 0.07f, 0.08f), "casino_sign_iron"));
        static Material Lacquer
        {
            get
            {
                if (_lacquer != null)
                    return _lacquer;
                _lacquer = Mats.Lit(new Color(0.035f, 0.022f, 0.04f), "casino_sign_lacquer");
                _lacquer.SetFloat("_Smoothness", 0.35f);   // (not a mirror: a lamp's glint lay white over the name)
                return _lacquer;
            }
        }
        static Material Rim
        {
            get
            {
                if (_brass != null)
                    return _brass;
                _brass = Mats.Lit(new Color(0.72f, 0.52f, 0.2f), "casino_sign_brass");
                _brass.SetFloat("_Metallic", 0.6f);
                _brass.SetFloat("_Smoothness", 0.6f);
                return _brass;
            }
        }

        /// <summary>A picture in neon, h metres high, centred at `at`, held off the wall on two rails.</summary>
        public static Transform? Pic(Transform p, string shape, Vec3 at, float h, float yaw, bool rails = true)
        {
            if (!SmuckoDome.Game.World.Build.Draws || !Load().TryGetValue(shape, out var s))
                return null;
            var g = Holder(p, "sign_" + shape, at, yaw);
            float w = s.Width / 100f * h;
            if (rails)
                foreach (float y in new[] { -0.22f, 0.24f })
                    Slab(g, new Vector3(0f, y * h, 0.03f), new Vector3(w * 0.8f, 0.025f, 0.025f), Iron);
            Glass(g, Meshes(s, shape), new Vector3(0f, 0f, 0.09f), h, p);
            return g;
        }

        /// <summary>A game's name plate, h metres high, centred at `at`: every game in the house has one like it.</summary>
        public static Transform? Plate(Transform p, string shape, string name, char colour, Vec3 at, float h, float yaw)
        {
            if (!SmuckoDome.Game.World.Build.Draws || !Load().TryGetValue(shape, out var s))
                return null;
            var g = Holder(p, "plate_" + shape, at, yaw);
            float ph = h * 0.74f, pw = s.Width / 100f * ph, nh = h * 0.3f, pad = h * 0.16f;
            var (parts, nw) = NeonTubes.Word(name, colour, -1, -1, 5f);
            float w = pw + (name != "" ? nw * nh + pad : 0f) + pad * 2f;
            Slab(g, new Vector3(0f, 0f, 0f), new Vector3(w + 0.05f, h + 0.05f, 0.05f), Rim);
            Slab(g, new Vector3(0f, 0f, 0.015f), new Vector3(w, h, 0.05f), Lacquer);
            Glass(g, Meshes(s, shape), new Vector3(w * 0.5f - pad - pw * 0.5f, 0f, 0.07f), ph, p);
            if (name != "")
                Glass(g, parts.ConvertAll(x => (x.Colour, x.Act, x.Mesh)), new Vector3(-w * 0.5f + pad + nw * nh * 0.5f, 0f, 0.06f), nh, p);
            return g;
        }

        /// <summary>The way out: a lit exit box w metres wide, the running man.</summary>
        public static Transform? Exit(Transform p, Vec3 at, float w, float yaw)
        {
            if (!SmuckoDome.Game.World.Build.Draws)
                return null;
            var g = Holder(p, "sign_exit", at, yaw);
            Slab(g, Vector3.zero, new Vector3(w + 0.06f, w * 0.5f + 0.06f, 0.1f), Iron);
            if (_exit == null)
            {
                _exit = Mats.Unlit(new Color(1.5f, 1.5f, 1.5f), "casino_exit");
                _exit.SetTexture("_BaseMap", Resources.Load<Texture2D>("Casino/exit"));
            }
            var o = new GameObject("face").transform;
            o.SetParent(g, false);
            o.localPosition = new Vector3(0f, 0f, 0.056f);
            o.localScale = new Vector3(w, w * 0.5f, 1f);
            var m = new Mesh { name = "exit_face" };
            // (seen from +Z: the viewer's left is +X)
            m.SetVertices(new List<Vector3> { new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) });
            m.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
            m.SetNormals(new List<Vector3> { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward });
            m.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            o.gameObject.AddComponent<MeshFilter>().sharedMesh = m;
            var r = o.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = _exit;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }
    }
}
