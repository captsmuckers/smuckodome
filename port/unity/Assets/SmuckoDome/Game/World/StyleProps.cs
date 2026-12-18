using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;

namespace SmuckoDome.Game.World
{
    /// <summary>
    /// The art style test's prop corner (ArtLook): a handful of chunky, code-made adult props (weapons crate, ammo boxes,
    /// oil drums, a whiskey barrel, sandbags, a bar table with a bottle, bar stools, a neon sign) set in the yard while
    /// any <c>--art=</c> flag is given (<c>--art=0</c>: the props in the normal look), at <c>--art-props=x,z</c> (Godot
    /// metres; default <see cref="DefaultAt"/>). Materials come from Mats, so each look shades them its own way.
    /// Visual only, client side; gone when the yard goes.
    /// Also <c>--shot-cam=T:x,y,z,tx,ty,tz;T2:...</c> (Unity metres; "-" = the game's camera): from T seconds after
    /// start the drawing client's camera is pinned there, so the looks are shot from the same spot.
    /// </summary>
    public static class StyleProps
    {
        public static readonly Vector2 DefaultAt = new Vector2(11f, 5f);
        static GameObject? _root;

        static string? Arg(string key)
        {
            foreach (var a in Environment.GetCommandLineArgs())
                if (a.StartsWith("--" + key + "=", StringComparison.Ordinal))
                    return a.Substring(key.Length + 3);
            return null;
        }

        public static bool Wanted => Arg("art") != null && !Mats.NoGraphics;

        /// <summary>GameSession.ModeLoaded on a drawing client: the corner in the yard, gone elsewhere.</summary>
        public static void OnMode(string id)
        {
            if (_root != null)
                UnityEngine.Object.Destroy(_root);
            _root = null;
            if (!Wanted || id != "lobby")
                return;
            var at = DefaultAt;
            var s = Arg("art-props");
            if (s != null)
            {
                var p = s.Split(',');
                if (p.Length == 2)
                    at = new Vector2(float.Parse(p[0], CultureInfo.InvariantCulture), float.Parse(p[1], CultureInfo.InvariantCulture));
            }
            _root = Build(new Vector3(at.x, 0, -at.y));   // (Godot z = Unity -z)
        }

        static readonly Color Olive = new Color(0.33f, 0.37f, 0.2f), OliveDark = new Color(0.22f, 0.25f, 0.14f), Steel = new Color(0.32f, 0.33f, 0.36f),
            Stencil = new Color(0.95f, 0.78f, 0.2f), Wood = new Color(0.55f, 0.33f, 0.17f), WoodDark = new Color(0.3f, 0.18f, 0.1f),
            DrumRed = new Color(0.72f, 0.14f, 0.1f), DrumBlue = new Color(0.12f, 0.3f, 0.62f), Sand = new Color(0.7f, 0.6f, 0.4f),
            Leather = new Color(0.55f, 0.08f, 0.1f), Chrome = new Color(0.8f, 0.82f, 0.86f), Glass = new Color(0.15f, 0.45f, 0.22f, 0.7f),
            Amber = new Color(0.85f, 0.5f, 0.12f), Neon = new Color(1f, 0.25f, 0.6f), Board = new Color(0.08f, 0.08f, 0.1f);

        static readonly Dictionary<Color, Material> _mats = new Dictionary<Color, Material>();

        static Material Mat(Color c)
        {
            if (!_mats.TryGetValue(c, out var m) || m == null)
            {
                m = _mats[c] = Mats.Lit(c, "style prop");
                if (c == Chrome || c == Steel)
                {
                    m.SetFloat("_Metallic", c == Chrome ? 0.9f : 0.6f);
                    m.SetFloat("_Smoothness", c == Chrome ? 0.75f : 0.45f);
                }
            }
            return m;
        }

        static GameObject Part(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos, Vector3 scale, Vector3 euler = default)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localRotation = Quaternion.Euler(euler);
            g.transform.localScale = scale;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            if (mat.renderQueue >= (int)RenderQueue.Transparent)
                r.shadowCastingMode = ShadowCastingMode.Off;
            return g;
        }

        static GameObject Box(Transform p, Vector3 size, Vector3 pos, Color c, Vector3 euler = default, float bevel = 0.05f)
            => Part(p, "box", ArtMesh.Box(size, bevel), Mat(c), pos, size, euler);

        static GameObject Lathe(Transform p, Mesh m, Vector3 pos, Color c, Vector3 euler = default)
            => Part(p, "lathe", m, Mat(c), pos, Vector3.one, euler);

        static Mesh? _drum, _drumRib, _barrel, _hoop, _seat, _base, _ring, _bottle, _glass;

        static List<Vector2> V(params float[] xy)
        {
            var l = new List<Vector2>();
            for (int i = 0; i + 1 < xy.Length; i += 2)
                l.Add(new Vector2(xy[i], xy[i + 1]));
            return l;
        }

        static void Meshes()
        {
            if (_drum != null)
                return;
            _drum = ArtMesh.Lathe(V(0.27f, 0, 0.3f, 0.03f, 0.3f, 0.86f, 0.27f, 0.89f, 0.24f, 0.885f), 16, "drum");
            _drumRib = ArtMesh.Lathe(V(0.3f, 0, 0.315f, 0.015f, 0.315f, 0.035f, 0.3f, 0.05f), 16, "rib");
            _barrel = ArtMesh.Lathe(V(0.29f, 0, 0.33f, 0.18f, 0.36f, 0.47f, 0.33f, 0.76f, 0.29f, 0.94f, 0.27f, 0.95f), 14, "barrel");
            _hoop = ArtMesh.Lathe(V(0.0f, 0, 1.03f, 0, 1.03f, 0.05f, 0.0f, 0.05f), 14, "hoop");
            _seat = ArtMesh.Lathe(V(0.04f, 0, 0.2f, 0, 0.235f, 0.04f, 0.235f, 0.08f, 0.2f, 0.12f, 0.0f, 0.13f), 16, "seat");
            _base = ArtMesh.Lathe(V(0.24f, 0, 0.24f, 0.03f, 0.08f, 0.07f, 0.04f, 0.08f), 16, "base");
            _ring = ArtMesh.Lathe(V(0.17f, 0, 0.19f, 0, 0.19f, 0.025f, 0.17f, 0.025f, 0.17f, 0), 16, "ring");
            _bottle = ArtMesh.Lathe(V(0.0f, 0, 0.075f, 0, 0.08f, 0.02f, 0.08f, 0.2f, 0.065f, 0.25f, 0.025f, 0.29f, 0.025f, 0.36f, 0.03f, 0.37f, 0.0f, 0.375f), 12, "bottle");
            _glass = ArtMesh.Lathe(V(0.0f, 0, 0.045f, 0, 0.05f, 0.1f, 0.0f, 0.1f), 12, "glass");
        }

        /// <summary>The corner, its centre at `at` (Unity metres, on the ground).</summary>
        public static GameObject Build(Vector3 at)
        {
            Meshes();
            var root = new GameObject("art style props").transform;
            root.position = at;

            // weapons crate on a pallet, two ammo boxes on top
            var crate = new GameObject("crate").transform;
            crate.SetParent(root, false);
            crate.localPosition = new Vector3(-2.2f, 0, 0.6f);
            crate.localRotation = Quaternion.Euler(0, 12, 0);
            for (int i = 0; i < 3; i++)
                Box(crate, new Vector3(1.5f, 0.1f, 0.14f), new Vector3(0, 0.05f, -0.4f + i * 0.4f), Wood, default, 0.02f);
            for (int i = 0; i < 5; i++)
                Box(crate, new Vector3(0.14f, 0.04f, 1.0f), new Vector3(-0.66f + i * 0.33f, 0.12f, 0), Wood, default, 0.015f);
            Box(crate, new Vector3(1.3f, 0.55f, 0.7f), new Vector3(0, 0.42f, 0), Olive, default, 0.06f);
            Box(crate, new Vector3(1.34f, 0.1f, 0.74f), new Vector3(0, 0.66f, 0), OliveDark, default, 0.03f);
            Box(crate, new Vector3(0.5f, 0.07f, 0.02f), new Vector3(0, 0.42f, 0.355f), Stencil, default, 0.01f);
            foreach (var sx in new[] { -1f, 1f })
                foreach (var sz in new[] { -1f, 1f })
                    Box(crate, new Vector3(0.12f, 0.6f, 0.12f), new Vector3(sx * 0.62f, 0.42f, sz * 0.32f), Steel, default, 0.02f);
            Box(crate, new Vector3(0.5f, 0.3f, 0.28f), new Vector3(-0.3f, 0.86f, 0.05f), OliveDark, new Vector3(0, -8, 0), 0.04f);
            Box(crate, new Vector3(0.5f, 0.3f, 0.28f), new Vector3(0.32f, 0.86f, -0.04f), Olive, new Vector3(0, 15, 0), 0.04f);
            Box(crate, new Vector3(0.12f, 0.05f, 0.04f), new Vector3(-0.3f, 1.03f, 0.05f), Steel, new Vector3(0, -8, 0), 0.01f);

            // oil drums: one standing, one on its side
            Drum(root, new Vector3(-0.8f, 0, 1.4f), DrumRed, default);
            Drum(root, new Vector3(-1.1f, 0.3f, 2.3f), DrumBlue, new Vector3(0, 30, 90));

            // whiskey barrel with hoops
            var barrel = new GameObject("barrel").transform;
            barrel.SetParent(root, false);
            barrel.localPosition = new Vector3(0.5f, 0, 1.9f);
            Lathe(barrel, _barrel!, Vector3.zero, Wood);
            foreach (var (y, r) in new[] { (0.1f, 0.315f), (0.3f, 0.345f), (0.62f, 0.345f), (0.83f, 0.315f) })
                Part(barrel, "hoop", _hoop!, Mat(Steel), new Vector3(0, y, 0), new Vector3(r, 1, r));

            // sandbag wall: two staggered rows
            for (int row = 0; row < 2; row++)
                for (int i = 0; i < (row == 0 ? 5 : 4); i++)
                    Box(root, new Vector3(0.58f, 0.2f, 0.34f), new Vector3(-3.3f + i * 0.56f + row * 0.28f, 0.1f + row * 0.19f, 2.6f), Sand,
                        new Vector3(0, (i * 7 % 5) - 2, row * 2 - 1), 0.08f);

            // bar table with a bottle and two glasses
            var table = new GameObject("table").transform;
            table.SetParent(root, false);
            table.localPosition = new Vector3(2.0f, 0, 0.4f);
            Box(table, new Vector3(1.4f, 0.08f, 0.75f), new Vector3(0, 1.02f, 0), WoodDark, default, 0.03f);
            Box(table, new Vector3(0.12f, 1.0f, 0.12f), new Vector3(0, 0.5f, 0), Steel, default, 0.02f);
            Box(table, new Vector3(0.8f, 0.05f, 0.5f), new Vector3(0, 0.025f, 0), Steel, default, 0.02f);
            Lathe(table, _bottle!, new Vector3(-0.3f, 1.06f, 0.05f), Glass);
            Lathe(table, _glass!, new Vector3(0.1f, 1.06f, 0.12f), new Color(0.9f, 0.75f, 0.5f, 0.55f));
            Lathe(table, _glass!, new Vector3(0.35f, 1.06f, -0.1f), new Color(0.9f, 0.75f, 0.5f, 0.55f));

            // bar stools
            foreach (var x in new[] { 1.3f, 2.7f })
            {
                var st = new GameObject("stool").transform;
                st.SetParent(root, false);
                st.localPosition = new Vector3(x, 0, 1.1f);
                Lathe(st, _base!, Vector3.zero, Chrome);
                Box(st, new Vector3(0.06f, 0.68f, 0.06f), new Vector3(0, 0.4f, 0), Chrome, default, 0.012f);
                Lathe(st, _ring!, new Vector3(0, 0.32f, 0), Chrome);
                Lathe(st, _seat!, new Vector3(0, 0.72f, 0), Leather);
            }

            // neon sign on a dark board (the glow is what bloom works on)
            var sign = new GameObject("neon").transform;
            sign.SetParent(root, false);
            sign.localPosition = new Vector3(0.6f, 0, -0.6f);
            Box(sign, new Vector3(0.1f, 1.6f, 0.1f), new Vector3(-0.8f, 0.8f, 0), Steel, default, 0.02f);
            Box(sign, new Vector3(0.1f, 1.6f, 0.1f), new Vector3(0.8f, 0.8f, 0), Steel, default, 0.02f);
            Box(sign, new Vector3(1.9f, 0.9f, 0.08f), new Vector3(0, 1.95f, 0), Board, default, 0.03f);
            var neon = Mats.Glowing(Neon, Neon * 3.5f, "neon");
            var amber = Mats.Glowing(Amber, Amber * 3.0f, "neon amber");
            foreach (var (sz, p, m) in new[] {
                (new Vector3(1.6f, 0.05f, 0.05f), new Vector3(0, 2.3f, 0.06f), neon), (new Vector3(1.6f, 0.05f, 0.05f), new Vector3(0, 1.6f, 0.06f), neon),
                (new Vector3(0.05f, 0.7f, 0.05f), new Vector3(-0.8f, 1.95f, 0.06f), neon), (new Vector3(0.05f, 0.7f, 0.05f), new Vector3(0.8f, 1.95f, 0.06f), neon),
                (new Vector3(0.9f, 0.08f, 0.05f), new Vector3(0, 1.95f, 0.06f), amber) })
            {
                var g = Part(sign, "tube", ArtMesh.Box(sz, 0.02f), m, p, sz);
                g.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            var lg = new GameObject("neon light");
            lg.transform.SetParent(sign, false);
            lg.transform.localPosition = new Vector3(0, 1.95f, 0.5f);
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = Neon;
            l.range = 2.5f;
            l.intensity = 0.5f;
            return root.gameObject;
        }

        static void Drum(Transform root, Vector3 pos, Color c, Vector3 euler)
        {
            var d = new GameObject("drum").transform;
            d.SetParent(root, false);
            d.localPosition = pos;
            d.localRotation = Quaternion.Euler(euler);
            Lathe(d, _drum!, Vector3.zero, c);
            Lathe(d, _drumRib!, new Vector3(0, 0.28f, 0), c);
            Lathe(d, _drumRib!, new Vector3(0, 0.58f, 0), c);
            Box(d, new Vector3(0.08f, 0.02f, 0.08f), new Vector3(0.12f, 0.895f, 0.05f), Steel, default, 0.008f);
        }
    }

    /// <summary>--shot-cam (see StyleProps): pins the camera just before it renders, after every rig update.</summary>
    public sealed class ShotCam : MonoBehaviour
    {
        readonly List<(float t, Vector3? pos, Vector3 target)> _poses = new List<(float, Vector3?, Vector3)>();
        UnityEngine.Camera _cam = null!;

        public static void Attach(UnityEngine.Camera cam)
        {
            string? arg = null;
            foreach (var a in Environment.GetCommandLineArgs())
                if (a.StartsWith("--shot-cam=", StringComparison.Ordinal))
                    arg = a.Substring(11);
            if (arg == null || cam.GetComponent<ShotCam>() != null)
                return;
            var sc = cam.gameObject.AddComponent<ShotCam>();
            sc._cam = cam;
            foreach (var e in arg.Split(';'))
            {
                int c = e.IndexOf(':');
                if (c < 0)
                    continue;
                float t = float.Parse(e.Substring(0, c), CultureInfo.InvariantCulture);
                var rest = e.Substring(c + 1);
                if (rest == "-")
                {
                    sc._poses.Add((t, null, default));
                    continue;
                }
                var f = Array.ConvertAll(rest.Split(','), x => float.Parse(x, CultureInfo.InvariantCulture));
                if (f.Length == 6)
                    sc._poses.Add((t, new Vector3(f[0], f[1], f[2]), new Vector3(f[3], f[4], f[5])));
            }
            sc._poses.Sort((a, b) => a.t.CompareTo(b.t));
        }

        void OnEnable() => RenderPipelineManager.beginCameraRendering += Pin;
        void OnDisable() => RenderPipelineManager.beginCameraRendering -= Pin;

        void Pin(ScriptableRenderContext ctx, UnityEngine.Camera cam)
        {
            if (cam != _cam)
                return;
            float now = Time.realtimeSinceStartup;
            Vector3? pos = null;
            Vector3 tgt = default;
            foreach (var p in _poses)
                if (p.t <= now)
                {
                    pos = p.pos;
                    tgt = p.target;
                }
            if (pos == null)
                return;
            cam.transform.position = pos.Value;
            cam.transform.rotation = Quaternion.LookRotation(tgt - pos.Value, Vector3.up);
        }
    }
}
