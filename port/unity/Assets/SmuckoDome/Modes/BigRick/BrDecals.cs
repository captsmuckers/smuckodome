using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.BigRick
{
    /// <summary>
    /// games/big_rick/game.gd:1679-1828 (card P4-BR-18): the ground marks from the decal events (red = he's about to hit
    /// there, an inner fill growing until it lands; yellow = food landing; dark = his hand coming down; blue = the
    /// cannonball wave), and the dizzy stars over everyone DOWN. Each mark is computed exactly as _draw_decals does (mesh
    /// kind, position, yaw, scale, the fill's scale / offset, both colours) and kept as data (<see cref="Marks"/>: what the
    /// labs read); the meshes are drawn only where Looks.Draws (a human client). Stars: a placeholder ring of yellow dots
    /// (Build.label "*  *  *" is TODO-L2 3D text).
    /// </summary>
    public sealed class BrDecals
    {
        public sealed class Mark
        {
            public bool Visible;
            public string Kind = "", Mesh = "";
            public double HalfDeg;
            public Vec3 Pos;
            public double Yaw;
            public Vec3 Scale = Vec3.One, FillScale = Vec3.One;
            public double FillZ;
            public bool FillVisible;
            public Rgba Color, FillColor;
            public GameObject? Node, Fill;
        }

        public readonly List<Mark> Marks = new List<Mark>();
        public readonly Dictionary<int, (Vec3 Pos, double RotZ, GameObject? Node)> Stars = new Dictionary<int, (Vec3, double, GameObject?)>();
        readonly Transform _root;
        readonly Dictionary<string, Mesh> _meshes = new Dictionary<string, Mesh>();

        public BrDecals(Transform parent)
        {
            _root = new GameObject("BrDecals").transform;
            _root.SetParent(parent, false);
        }

        /// <summary>game.gd:1679-1761 _draw_decals. decs: (kind, pos, yaw, a, b, seconds, age); clT: the client clock.</summary>
        public void Draw(List<(BrDecalMsg D, double Age)> decs, double clT)
        {
            while (Marks.Count < decs.Count)
                Marks.Add(new Mark());
            for (int i = 0; i < Marks.Count; i++)
            {
                var mk = Marks[i];
                if (i >= decs.Count)
                {
                    mk.Visible = false;
                    continue;
                }
                var d = decs[i].D;
                double prog = GdMath.Clamp(decs[i].Age / Math.Max(d.T, 0.01), 0.0, 1.0);
                double a = d.A, b = d.B;
                mk.Visible = true;
                mk.Kind = d.K;
                mk.Pos = new Vec3(d.P.X, (float)(Math.Max(d.P.Y, 0.0) + 0.05 + i * 0.003), d.P.Z);
                mk.Yaw = d.Yaw;
                mk.Scale = Vec3.One;
                mk.FillScale = Vec3.One;
                mk.FillZ = 0.0;
                mk.FillVisible = true;
                var red = new Rgba(1.0f, 0.12f, 0.08f, 0.34f);
                var redFill = new Rgba(1.0f, 0.2f, 0.1f, 0.45f);
                switch (d.K)
                {
                    case "land":
                        mk.Mesh = "disc";
                        mk.Scale = Vec3.One * (float)(a * (1.6 - prog * 0.6));
                        mk.Color = new Rgba(1.0f, 0.85f, 0.3f, (float)(0.3 + 0.3 * prog));
                        mk.FillVisible = false;
                        break;
                    case "wedge":
                        mk.Mesh = "fan";
                        mk.HalfDeg = b;
                        mk.Scale = new Vec3((float)a, 1, (float)a);
                        mk.FillScale = Vec3.One * (float)prog;
                        mk.Color = red;
                        mk.FillColor = redFill;
                        break;
                    case "circle":
                    case "hand":
                        mk.Mesh = "disc";
                        mk.Scale = new Vec3((float)a, 1, (float)a);
                        mk.FillScale = Vec3.One * (float)prog;
                        mk.Color = d.K == "circle" ? red : new Rgba(0.1f, 0.03f, 0.03f, 0.45f);
                        mk.FillColor = d.K == "circle" ? redFill : new Rgba(0.05f, 0.0f, 0.0f, 0.55f);
                        break;
                    case "rect":
                        mk.Mesh = "rect";
                        mk.Scale = new Vec3((float)a, 1, (float)b);
                        mk.FillScale = new Vec3(1, 1, (float)prog);
                        mk.FillZ = -(1.0 - prog) * 0.5;
                        mk.Color = red;
                        mk.FillColor = redFill;
                        break;
                    case "ring":
                        mk.Mesh = "ring";
                        double r = Math.Max(0.1, a + b * decs[i].Age);
                        mk.Scale = new Vec3((float)r, 1, (float)r);
                        mk.Color = new Rgba(0.35f, 0.65f, 1.0f, 0.55f);
                        mk.FillVisible = false;
                        break;
                }
                Show(mk, decs[i].D, (float)decs[i].Age);
            }
            _done.Clear();
            foreach (var v in _views)
                if (!v.Value.Seen)
                    _done.Add(v.Key);
                else
                    v.Value.Seen = false;
            foreach (var d in _done)
            {
                if (_views[d].Node != null)
                    UnityEngine.Object.Destroy(_views[d].Node);
                _views.Remove(d);
            }
        }

        /// <summary>The meshes of one mark on the ground: they stay its own for as long as it lies there (they used to be handed on
        /// down the list whenever one ended, and changed colour with that).</summary>
        sealed class View { public GameObject Node = null!, Fill = null!; public bool Seen; }
        readonly Dictionary<BrDecalMsg, View> _views = new Dictionary<BrDecalMsg, View>();
        readonly List<BrDecalMsg> _done = new List<BrDecalMsg>();

        // ------------------------------------------------------------------ drawing (a human client only)

        void Show(Mark mk, BrDecalMsg d, float age)
        {
            if (!Looks.Draws)
                return;
            if (!_views.TryGetValue(d, out var v))
            {
                _views[d] = v = new View { Node = NewMesh("Decal"), Fill = NewMesh("Fill") };
                v.Node.transform.SetParent(_root, false);
                v.Fill.transform.SetParent(v.Node.transform, false);
            }
            v.Seen = true;
            mk.Node = v.Node;
            mk.Fill = v.Fill;
            float up = Mathf.Lerp(0.5f, 1f, Mathf.Clamp01(age / 0.5f));   // (there at once, and coming up for half a second)
            var mesh = MeshFor(mk.Mesh, mk.HalfDeg);
            mk.Node.GetComponent<MeshFilter>().sharedMesh = mesh;
            mk.Node.transform.localPosition = mk.Pos.ToUnity();
            mk.Node.transform.localRotation = Quat.CreateFromAxisAngle(Vec3.UnitY, (float)mk.Yaw).ToUnity();
            mk.Node.transform.localScale = new Vector3(mk.Scale.X, mk.Scale.Y, mk.Scale.Z);
            mk.Node.GetComponent<MeshRenderer>().material.color = Up(mk.Color.ToUnity(), up);
            mk.Fill!.SetActive(mk.FillVisible);
            mk.Fill.GetComponent<MeshFilter>().sharedMesh = mesh;
            mk.Fill.transform.localPosition = new Vector3(0, 0.01f, (float)-mk.FillZ);
            mk.Fill.transform.localScale = new Vector3(mk.FillScale.X, mk.FillScale.Y, mk.FillScale.Z);
            mk.Fill.GetComponent<MeshRenderer>().material.color = Up(mk.FillColor.ToUnity(), up);
        }

        static Color Up(Color c, float k) => new Color(c.r, c.g, c.b, c.a * k);

        static GameObject NewMesh(string name)
        {
            var g = new GameObject(name);
            g.AddComponent<MeshFilter>();
            var mr = g.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.material = SmuckoDome.Game.World.Mats.VertexUnlit(Color.white);
            return g;
        }

        /// <summary>game.gd:1772-1807 _mesh_for: a fan of half_deg (16 slices, unit radius, toward Godot +Z), a 1 x 1 slab,
        /// an open ring 0.8 m high, a unit disc (32 sides).</summary>
        Mesh MeshFor(string kind, double halfDeg)
        {
            string key = kind + (int)halfDeg;
            if (_meshes.TryGetValue(key, out var m))
                return m;
            var v = new List<Vector3>();
            var tris = new List<int>();
            void Tri(Vec3 a, Vec3 b, Vec3 c)
            {
                int n = v.Count;
                v.Add(a.ToUnity()); v.Add(b.ToUnity()); v.Add(c.ToUnity());
                tris.Add(n); tris.Add(n + 2); tris.Add(n + 1);   // (the z flip mirrors: keep the face up)
            }
            switch (kind)
            {
                case "fan":
                    for (int k = 0; k < 16; k++)
                    {
                        double a0 = GdMath.DegToRad(-halfDeg + 2.0 * halfDeg * k / 16);
                        double a1 = GdMath.DegToRad(-halfDeg + 2.0 * halfDeg * (k + 1) / 16);
                        Tri(Vec3.Zero, new Vec3((float)Math.Sin(a0), 0, (float)Math.Cos(a0)), new Vec3((float)Math.Sin(a1), 0, (float)Math.Cos(a1)));
                    }
                    break;
                case "rect":
                    Tri(new Vec3(-0.5f, 0, -0.5f), new Vec3(-0.5f, 0, 0.5f), new Vec3(0.5f, 0, 0.5f));
                    Tri(new Vec3(-0.5f, 0, -0.5f), new Vec3(0.5f, 0, 0.5f), new Vec3(0.5f, 0, -0.5f));
                    break;
                case "ring":
                    for (int k = 0; k < 48; k++)
                    {
                        double a0 = Math.PI * 2.0 * k / 48, a1 = Math.PI * 2.0 * (k + 1) / 48;
                        var p0 = new Vec3((float)Math.Cos(a0), -0.4f, (float)Math.Sin(a0));
                        var p1 = new Vec3((float)Math.Cos(a1), -0.4f, (float)Math.Sin(a1));
                        var up = new Vec3(0, 0.8f, 0);
                        Tri(p0, p1, p1 + up);
                        Tri(p0, p1 + up, p0 + up);
                    }
                    break;
                default:
                    for (int k = 0; k < 32; k++)
                    {
                        double a0 = Math.PI * 2.0 * k / 32, a1 = Math.PI * 2.0 * (k + 1) / 32;
                        Tri(Vec3.Zero, new Vec3((float)Math.Cos(a1), 0, (float)Math.Sin(a1)), new Vec3((float)Math.Cos(a0), 0, (float)Math.Sin(a0)));
                    }
                    break;
            }
            m = new Mesh { name = key };
            m.SetVertices(v);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            _meshes[key] = m;
            return m;
        }

        /// <summary>game.gd:1810-1826 _draw_stars: over everyone DOWN, bobbing and rocking.</summary>
        public void DrawStars(List<int> dn, Func<int, Vec3?> drawnPos, double clT)
        {
            foreach (int pid in new List<int>(Stars.Keys))
                if (!dn.Contains(pid))
                {
                    if (Stars[pid].Node != null) UnityEngine.Object.Destroy(Stars[pid].Node);
                    Stars.Remove(pid);
                }
            foreach (int pid in dn)
            {
                if (!(drawnPos(pid) is Vec3 p))
                    continue;
                Stars.TryGetValue(pid, out var st);
                if (st.Node == null && Looks.Draws)
                {
                    st.Node = new GameObject("Stars");
                    st.Node.transform.SetParent(_root, false);
                    for (int k = 0; k < 3; k++)
                        Looks.Part(st.Node.transform, PrimitiveType.Sphere, new Vector3((k - 1) * 0.25f, 0, 0), Vector3.one * 0.12f, new Rgba(1, 0.9f, 0.2f));
                }
                st.Pos = p + new Vec3(0, (float)(1.2 + 0.05 * Math.Sin(clT * 2.0)), 0);
                st.RotZ = Math.Sin(clT * 1.5) * 12.0;
                if (st.Node != null)
                {
                    st.Node.transform.localPosition = st.Pos.ToUnity();
                    st.Node.transform.localRotation = Quaternion.Euler(0, 0, (float)-st.RotZ);
                }
                Stars[pid] = st;
            }
        }

        public void Cleanup()
        {
            if (_root != null) UnityEngine.Object.Destroy(_root.gameObject);
        }
    }

    /// <summary>
    /// games/big_rick/boss_bar.gd (card P4-BR-18): under the kit's timer, "BIG RICK", a thick orange AWAKE bar with
    /// notches at 66% and 33% (a notch turns yellow for a while when the bar passes it; a refill shows as a green sliver), the course on the
    /// right, a thin yellow WOBBLE bar from MAIN COURSE (orange when nearly full) and, only when it's you, a red MAD AT
    /// YOU pill. The state is boss_bar.gd's; the drawing is IMGUI (S-UI-MODE placeholder for the Control's _draw).
    /// </summary>
    public sealed class BossBar
    {
        public static readonly double[] Notches = { 0.66, 0.33 };
        public double Aw = 1.0, AwTarget = 1.0, Wb, Refill, RefillT, T;
        public readonly double[] Flash = { 0.0, 0.0 };
        readonly SmuckoDome.Game.World.CalmLamp[] _lit = new SmuckoDome.Game.World.CalmLamp[2];
        SmuckoDome.Game.World.CalmLamp _wobble;
        /// <summary>How lit each notch and the nearly full wobble bar are, 0..1 (slow fades, nothing blinks).</summary>
        public readonly float[] Lit = { 0f, 0f };
        public float WobbleLit;
        public int Course;
        public bool Mad, ShowWobble;
        public string Phase = "";
        public int Flashes;

        /// <summary>boss_bar.gd:31-45 feed.</summary>
        public void Feed(BrStatusMsg d, int me)
        {
            double a = d.Aw;
            if (a > AwTarget + 0.004)
            {
                Refill = a - AwTarget;
                RefillT = 1.6;
            }
            for (int i = 0; i < 2; i++)
                if (AwTarget > Notches[i] && a <= Notches[i])
                {
                    Flash[i] = 1.5;
                    Flashes++;
                }
            AwTarget = a;
            Wb = d.Wb;
            Course = d.C;
            ShowWobble = Course >= 1;
            Mad = d.Ag == me && me != 0;
            Phase = d.Ph;
        }

        /// <summary>boss_bar.gd:48-54 _process.</summary>
        public void Tick(double dt)
        {
            T += dt;
            double step = dt * Math.Max(0.15, Math.Abs(Aw - AwTarget) * 3.0);
            Aw = Math.Abs(AwTarget - Aw) <= step ? AwTarget : Aw + Math.Sign(AwTarget - Aw) * step;
            RefillT = Math.Max(0.0, RefillT - dt);
            for (int i = 0; i < 2; i++)
            {
                Lit[i] = _lit[i].Step(Flash[i] > 0.0, (float)dt);
                Flash[i] = Math.Max(0.0, Flash[i] - dt);
            }
            WobbleLit = _wobble.Step(Wb > 0.8, (float)dt);
        }

        /// <summary>boss_bar.gd:57-93 _draw, as IMGUI.</summary>
        public void Draw()
        {
            // (the clock and the title above it are laid out for 1280 x 720 and scale with the screen, UiRoot; so does the bar: in plain pixels it lay across the clock on a big one)
            float k = Mathf.Max(0.01f, Screen.height / 720f), sw = Screen.width / k;
            var mat = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(k, k, 1f)) * mat;
            float w = Mathf.Min(620f, sw * 0.5f), x0 = (sw - w) * 0.5f, y0 = 108f, h = 26f;
            var old = GUI.color;
            GUI.color = new Color(1, 0.9f, 0.75f);
            GUI.Label(new Rect(x0, y0 - 31, w, 26), GdFormat.F("%s  %d/3", Core.Modes.BigRick.RickRules.Courses[Math.Clamp(Course, 0, 2)], (long)(Course + 1)),
                new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperRight, fontSize = 18 });
            Rect(x0 - 3, y0 - 3, w + 6, h + 6, new Color(0, 0, 0, 0.6f));
            Rect(x0, y0, w * Mathf.Clamp01((float)Aw), h, new Color(1.0f, 0.55f, 0.12f));
            if (RefillT > 0.0)
                Rect(x0 + w * Mathf.Clamp01((float)(Aw - Refill)), y0, w * (float)Refill, h, new Color(0.45f, 0.95f, 0.4f, Mathf.Clamp01((float)(RefillT / 1.6))));
            for (int i = 0; i < 2; i++)
            {
                var c = Color.Lerp(new Color(1, 1, 1, 0.9f), new Color(1, 0.9f, 0.3f), Lit[i]);
                Rect(x0 + w * (float)Notches[i] - 2, y0 - 6, 4, h + 12, c);
            }
            GUI.color = new Color(0.1f, 0.05f, 0f);
            GUI.Label(new Rect(x0, y0 + 3, w, h), GdFormat.F("  AWAKE %d%%", (long)Math.Ceiling(AwTarget * 100.0)));
            if (ShowWobble)
            {
                float wy = y0 + h + 8;
                Rect(x0 - 2, wy - 2, w + 4, 12, new Color(0, 0, 0, 0.55f));
                Rect(x0, wy, w * Mathf.Clamp01((float)Wb), 8, Color.Lerp(new Color(1.0f, 0.86f, 0.25f), new Color(1.0f, 0.5f, 0.1f), WobbleLit));
                GUI.color = new Color(1.0f, 0.86f, 0.25f, 0.9f);
                GUI.Label(new Rect(x0 + w + 8, wy - 4, 100, 20), "WOBBLE");
            }
            if (Mad && Phase == "play")
            {
                float px = x0 + w + 12f, py = y0 - 2f;   // (beside the bar: under it, it lay on whatever is announced)
                Rect(px, py, 140, 30, new Color(0.75f, 0.08f, 0.05f, 0.8f));
                GUI.color = new Color(1, 0.95f, 0.9f);
                GUI.Label(new Rect(px, py + 3, 140, 24), "MAD AT YOU", new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontSize = 20 });
            }
            GUI.color = old;
            GUI.matrix = mat;
        }

        static void Rect(float x, float y, float w, float h, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(new UnityEngine.Rect(x, y, w, h), Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
