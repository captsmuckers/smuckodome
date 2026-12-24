using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Input;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.UI;
using SmuckoDome.Game.World;
using UnityEngine;
using Bld = SmuckoDome.Game.World.Build;
using PS = SmuckoDome.Core.Casino.PinballSim;
using Vec3 = System.Numerics.Vector3;
using WText = SmuckoDome.Game.World.WorldText;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// MOONSHINE RUN as it's seen (2026-12-23): the walls, posts, rubbers, bumpers, targets and the wireform ramp are made from the simulation's own geometry
    /// (<see cref="PS.Segs"/>, <see cref="PS.Circs"/>, <see cref="PS.Lamps"/>), so what a ball bounces off is what you see. The two pictures are our own
    /// (Resources/Casino/Pinball): the road over the ridges at night, the still, the coupe.
    /// </summary>
    public sealed partial class PinballTable
    {
        /// <summary>The view (held here: the casino's batch leaves what a table holds alone).</summary>
        PinballView? _look;

        void BuildLooks()
        {
            if (!Bld.Draws)
                return;
            var g = new GameObject("pinball");
            g.transform.SetParent(Root, false);
            g.transform.localPosition = W(Vec3.Zero).ToUnity();
            g.transform.localRotation = Bld.EulerDeg(new Vec3(0, (float)Yaw, 0));
            _look = g.AddComponent<PinballView>();
            _look.Setup(this);
        }

        void ShowLooks(double dt) => _look?.Show((float)dt);

        /// <summary>What's shown right now comes in whole ticks of the game (not a watcher's view, which is between two already).</summary>
        internal bool InTicks => Src != null && Src != _view;

        /// <summary>The ramp's wireform: its corners in field space (u, v, height).</summary>
        internal static double[][] RampLine => RampPts;
    }

    /// <summary>A place between the last two ticks of a 60 Hz game, for a screen that's faster: a ball stood still in every second picture at 120. It lags less than one tick.</summary>
    public struct TickBetween
    {
        Vector3 _a, _b;
        long _tick;
        float _t;
        bool _has;

        /// <summary>The place in this picture: `now` is where it is at `tick`; dt since the last picture. A leap of more than `far` isn't drawn as a way.</summary>
        public Vector3 At(long tick, Vector3 now, float dt, float far = 0.12f)
        {
            if (!_has || (now - _b).sqrMagnitude > far * far)
            {
                (_a, _b, _tick, _t, _has) = (now, now, tick, 0f, true);
                return now;
            }
            const float one = 1f / 60f;
            if (tick != _tick)
            {
                // (what's over of the last tick counts for this one, or the steps come out uneven at 144 Hz; a tick that comes early goes on from where it's drawn)
                float over = Mathf.Min(_t, one) + dt - one;
                _a = over < 0f ? Vector3.Lerp(_a, _b, (_t + dt) / one) : _b;
                (_b, _tick, _t) = (now, tick, Mathf.Clamp(over, 0f, one));
            }
            else
                _t += dt;
            return Vector3.Lerp(_a, _b, _t / one);
        }

        public void Forget() => _has = false;
    }

    /// <summary>The machine and what moves on it. It reads what the table shows (Src, LampLit, BallAt ...) and changes nothing.</summary>
    public sealed class PinballView : MonoBehaviour
    {
        PinballTable _t = null!;
        Transform _field = null!, _knob = null!, _tip = null!;
        readonly Transform[] _ball = new Transform[PS.MaxBalls], _flip = new Transform[2], _drop = new Transform[3];
        readonly TickBetween[] _way = new TickBetween[PS.MaxBalls];
        readonly TickBetween[] _angle = new TickBetween[2];
        readonly float[] _down = new float[3];
        float _pull;
        float _flashed;
        CalmLamp _flash;
        readonly CalmLamp[] _calm = new CalmLamp[LampN];
        WText? _dmd, _hint, _pay, _hs;
        string _hintFor = "";

        // ---- every lamp is one dot of a small picture: they all light in one draw

        /// <summary>The table's lamps, the 26 bulbs round the glass, the two flashers.</summary>
        public static readonly int LampN = PS.Lamps.Length, BulbN = 26, Dots = PS.Lamps.Length + 26 + 1;
        Texture2D _lit = null!, _unlit = null!;
        Material _lamps = null!, _field2 = null!, _glass = null!;
        readonly Color[] _col = new Color[PS.Lamps.Length + 27], _now = new Color[PS.Lamps.Length + 27];
        readonly float[] _on = new float[PS.Lamps.Length + 27];

        /// <summary>Lamps, caps and lenses in one mesh; each part's colour is a dot of the lamps' picture.</summary>
        sealed class Lenses
        {
            readonly List<Vector3> _v = new List<Vector3>(), _n = new List<Vector3>();
            readonly List<Vector2> _u = new List<Vector2>();
            readonly List<int> _i = new List<int>();

            void Tri(int a, int b, int c)
            {
                if (Vector3.Dot(Vector3.Cross(_v[b] - _v[a], _v[c] - _v[a]), _n[a] + _n[b] + _n[c]) < 0f)
                    (b, c) = (c, b);
                _i.Add(a); _i.Add(b); _i.Add(c);
            }

            int Put(Vector3 p, Vector3 n, int dot)
            {
                _v.Add(p);
                _n.Add(n.normalized);
                _u.Add(new Vector2((dot + 0.5f) / Dots, 0.5f));
                return _v.Count - 1;
            }

            /// <summary>A turned lens: (radius, height) from the outside in, standing on `at` along `up`.</summary>
            public void Turn(int dot, Vector3 at, Vector3 up, Vector2[] prof, int sides = 20)
            {
                var q = Quaternion.FromToRotation(Vector3.up, up);
                for (int k = 0; k + 1 < prof.Length; k++)
                {
                    Vector2 a = prof[k], b = prof[k + 1], d = (b - a).normalized;
                    int o = _v.Count;
                    for (int s = 0; s <= sides; s++)
                    {
                        float g = s * Mathf.PI * 2f / sides;
                        var r = new Vector3(Mathf.Cos(g), 0f, Mathf.Sin(g));
                        var n = q * (r * d.y - Vector3.up * d.x);   // (outside in: the normal is on the left of the way)
                        if (n.sqrMagnitude < 1e-6f || Vector3.Dot(n, up) < -0.01f)
                            n = -n;
                        Put(at + q * (r * a.x + Vector3.up * a.y), n, dot);
                        Put(at + q * (r * b.x + Vector3.up * b.y), n, dot);
                    }
                    for (int s = 0; s < sides; s++)
                    {
                        int c = o + s * 2;
                        Tri(c, c + 1, c + 2);
                        Tri(c + 1, c + 3, c + 2);
                    }
                }
            }

            /// <summary>A flat lens with these corners (turning one way), `thick` deep under them.</summary>
            public void Slab(int dot, Vector3[] top, Vector3 up, float thick)
            {
                int o = _v.Count;
                foreach (var p in top)
                    Put(p, up, dot);
                for (int k = 1; k + 1 < top.Length; k++)
                    Tri(o, o + k, o + k + 1);
                var mid = Vector3.zero;
                foreach (var p in top)
                    mid += p / top.Length;
                for (int k = 0; k < top.Length; k++)
                {
                    Vector3 a = top[k], b = top[(k + 1) % top.Length], n = Vector3.Cross(b - a, up);
                    if (Vector3.Dot(n, (a + b) * 0.5f - mid) < 0f)
                        n = -n;
                    int c = Put(a, n, dot);
                    Put(b, n, dot);
                    Put(a - up * thick, n, dot);
                    Put(b - up * thick, n, dot);
                    Tri(c, c + 1, c + 2);
                    Tri(c + 1, c + 3, c + 2);
                }
            }

            public void Done(Transform parent, Material m, string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(_v);
                mesh.SetNormals(_n);
                mesh.SetUVs(0, _u);
                mesh.SetTriangles(_i, 0);
                mesh.RecalculateBounds();
                Leaf(parent, mesh, m, name);
            }
        }

        static void Leaf(Transform parent, Mesh mesh, Material m, string name)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>A picture on four corners: bottom left, bottom right, top left, top right.</summary>
        static void Picture(Transform parent, Vec3 a, Vec3 b, Vec3 c, Vec3 d, Vector3 n, Material m, string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(new[] { a.ToUnity(), b.ToUnity(), c.ToUnity(), d.ToUnity() });
            mesh.SetNormals(new[] { n, n, n, n });
            mesh.SetUVs(0, new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) });
            bool up = Vector3.Dot(Vector3.Cross(c.ToUnity() - a.ToUnity(), b.ToUnity() - a.ToUnity()), n) > 0f;
            mesh.SetTriangles(up ? new[] { 0, 2, 1, 1, 2, 3 } : new[] { 0, 1, 2, 1, 3, 2 }, 0);
            mesh.RecalculateBounds();
            Leaf(parent, mesh, m, name);
        }

        static Material? _steel;

        /// <summary>The ball: polished, and a little lighter than pachinko's, for it's small and far from your eyes.</summary>
        static Material Steel
        {
            get
            {
                if (_steel == null)
                {
                    _steel = new Material(PachinkoView.Balls) { name = "pinball steel" };
                    _steel.SetColor("_EmissionColor", new Color(0.26f, 0.28f, 0.32f));
                }
                return _steel;
            }
        }

        static Material Painting(string file, float light)
        {
            var tex = Resources.Load<Texture2D>("Casino/Pinball/" + file);
            var m = Mats.Glowing(new Color(0.32f, 0.32f, 0.32f), new Color(light, light, light), "pinball " + file);
            m.SetTexture("_BaseMap", tex);
            m.SetTexture("_EmissionMap", tex);
            m.SetFloat("_Smoothness", 0.08f);
            return m;
        }

        /// <summary>How big a lamp's lens is: the picture has a ring round each (tools: the ring is 4 mm wider).</summary>
        static float LensR(string n) => n.Length == 2 && n[0] == 'r' ? 0.0056f : n.Length > 2 ? 0.0105f : 0.009f;

        // ------------------------------------------------------------------ build

        internal void Setup(PinballTable t)
        {
            _t = t;
            _field = new GameObject("field").transform;
            _field.SetParent(transform, false);
            _field.localPosition = PinballTable.FieldO.ToUnity();
            _field.localRotation = Bld.EulerDeg(new Vec3((float)PinballTable.TiltDeg, 0, 0));
            Dyes();
            Field();
            Moving();
            Cabinet();
            Backbox();
            CasinoKit.GameLight(transform, new Vec3(0, 1.95f, 0.55f), 0.75f, 2.3f);
            Show(0f);
        }

        void Dyes()
        {
            for (int i = 0; i < LampN; i++)
            {
                var c = PS.LampCols[PS.Lamps[i].Col].ToUnity();
                _col[i] = PS.Lamps[i].Col == 5 ? new Color(1f, 0.80f, 0.55f) * 0.9f : new Color(Mathf.Pow(c.r, 2.2f), Mathf.Pow(c.g, 2.2f), Mathf.Pow(c.b, 2.2f)) * 1.9f;   // (deeper than the list's: they glow, and a pale glow is white)
            }
            for (int i = 0; i < BulbN; i++)
                _col[LampN + i] = new Color(1f, 0.62f, 0.22f) * 3.2f;
            _col[LampN + BulbN] = new Color(1f, 0.30f, 0.08f) * 3.5f;
            _unlit = new Texture2D(Dots, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "pinball lamps off" };
            _lit = new Texture2D(Dots, 1, TextureFormat.RGBAHalf, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "pinball lamps on" };
            for (int i = 0; i < Dots; i++)
            {
                var c = _col[i] / Mathf.Max(0.01f, _col[i].maxColorComponent);
                _unlit.SetPixel(i, 0, new Color(c.r * 0.42f + 0.03f, c.g * 0.42f + 0.03f, c.b * 0.42f + 0.03f));
            }
            _unlit.Apply(false, true);
            _lamps = Mats.Glowing(Color.white, Color.white, "pinball lamps");
            _lamps.SetTexture("_BaseMap", _unlit);
            _lamps.SetTexture("_EmissionMap", _lit);
            _lamps.SetFloat("_Smoothness", 0.7f);
        }

        static Vec3 F(double u, double v, double h = 0.0) => PinballTable.Fp(u, v, h);

        void Field()
        {
            _field2 = Painting("field", 1.25f);
            Picture(_field, F(0, -0.07), F(0.51, -0.07), F(0, 1.10), F(0.51, 1.10), Vector3.up, _field2, "pinball picture");
            var k = new KitBuilder(_field, default, default, "pinball field");
            Material wall = CasinoKit.Steel, ivory = CasinoKit.Lacquer(CasinoKit.Ivory), red = CasinoKit.Lacquer(new Rgba(0.62f, 0.03f, 0.04f)), ink = CasinoKit.Lacquer(CasinoKit.Ink), brass = CasinoKit.Brass;
            k.Box(ink, new Vec3(0.63f, 0.016f, 1.21f), F(PS.W * 0.5, 0.520, -0.0095), 0.003f);
            // what a ball bounces off, from the game's own list
            var arch = new List<Vec3>();
            for (int o = 0; o + 6 < PS.Segs.Count; o += 7)
            {
                double ax = PS.Segs[o], ay = Math.Max(-0.065, PS.Segs[o + 1]), bx = PS.Segs[o + 2], by = Math.Max(-0.065, PS.Segs[o + 3]);
                int kind = (int)PS.Segs[o + 5];
                double len = Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
                if (len < 0.001)
                    continue;
                if (kind == 0 && ay >= 0.8399 && by >= 0.8399)   // (the arch: one bent strip)
                {
                    if (arch.Count == 0)
                        arch.Add(F(ax, ay, 0.015));
                    arch.Add(F(bx, by, 0.015));
                    continue;
                }
                var mid = F((ax + bx) * 0.5, (ay + by) * 0.5);
                float turn = (float)(Math.Atan2(by - ay, bx - ax) * 180.0 / Math.PI);
                if (kind == 3)
                    k.Bar(wall, new[] { F(ax, ay, 0.030), F(bx, by, 0.030) }, 0.0028f, 0.0028f, false, 8);   // (a one-way gate: a wire over the way)
                else if (kind == 0)
                {
                    float h = Math.Abs(ay - 0.70) < 0.001 && ax > 0.3 && by >= 0.69 ? 0.012f : ay > 0.89 ? 0.024f : 0.030f;   // (the ramp's ball goes over these two)
                    k.Box(wall, new Vec3((float)len + 0.003f, h, 0.004f), mid + new Vec3(0, h * 0.5f, 0), 0.0012f, new Vec3(0, turn, 0));
                }
                else
                    k.Bar(kind == 2 ? red : ivory, new[] { F(ax, ay, 0.0135), F(bx, by, 0.0135) }, 0.0075f, 0.0075f, false, 10);
            }
            k.Bar(wall, arch, 0.004f, 0.030f, false, 6);
            for (int o = 0; o + 4 < PS.Circs.Count; o += 5)
            {
                double x = PS.Circs[o], y = PS.Circs[o + 1];
                float r = (float)PS.Circs[o + 2];
                if ((int)PS.Circs[o + 4] >= 0)
                {
                    k.Turn(ivory, new[] { new Vector2(r, 0f), new Vector2(r, 0.004f), new Vector2(r * 0.93f, 0.0065f), new Vector2(r * 0.72f, 0.0075f) }, F(x, y), default, 32);
                    k.Rod(red, r * 0.74f, 0.026f, F(x, y, 0.016), default, 0.001f, 28);
                    k.Bar(brass, KitBuilder.Circle(F(x, y, 0.019), r * 0.90f, 32), 0.0045f, 0.0045f, true, 8);
                    continue;
                }
                if (r < 0.004f)
                    continue;
                k.Rod(brass, r * 0.62f, 0.030f, F(x, y, 0.015), default, 0.0015f, 14);
                k.Rod(ivory, r, 0.008f, F(x, y, 0.0135), default, 0.003f, 16);
            }
            // round the outside: black lacquer up to the cabinet, with the arch cut out of it
            foreach (float s in new[] { -1f, 1f })
                k.Box(ink, new Vec3(s < 0 ? 0.062f : 0.074f, 0.030f, 0.92f), F(s < 0 ? -0.023 : 0.539, 0.38, 0.015), 0.003f);
            var o2 = new List<Vector2> { new Vector2(-0.054f, 0.838f) };
            var arcPts = new List<Vector2>();
            foreach (var p in arch)
                arcPts.Add(new Vector2(p.X + (float)(PS.W * 0.5), -p.Z));
            if (arcPts[0].x > arcPts[arcPts.Count - 1].x)
                arcPts.Reverse();
            o2.AddRange(arcPts);
            o2.AddRange(new[] { new Vector2(0.576f, 0.838f), new Vector2(0.576f, 1.125f), new Vector2(-0.054f, 1.125f) });
            for (int i = 0; i < o2.Count; i++)
                o2[i] -= new Vector2((float)(PS.W * 0.5), 0f);
            k.Board(ink, o2, 0.004f, new Vec3(0, 0.030f, 0), new Vec3(-90, 0, 0));
            // the still's cup
            k.Rod(ink, 0.0165f, 0.002f, F(PS.Saucer.X, PS.Saucer.Y, 0.0012), default, 0.0005f, 28);
            // the ridge ramp: two rails and one under them, held by hoops on thin posts
            var rail = new[] { new List<Vec3>(), new List<Vec3>(), new List<Vec3>() };
            var line = PinballTable.RampLine;
            for (int i = 0; i < line.Length; i++)
            {
                var c = F(line[i][0], line[i][1], line[i][2]);
                var a = F(line[Math.Max(0, i - 1)][0], line[Math.Max(0, i - 1)][1]);
                var b = F(line[Math.Min(line.Length - 1, i + 1)][0], line[Math.Min(line.Length - 1, i + 1)][1]);
                var side = Vec3.Normalize(Vec3.Cross(b - a, Vec3.UnitY)) * 0.0170f;
                rail[0].Add(c + side + new Vec3(0, 0.013f, 0));
                rail[1].Add(c - side + new Vec3(0, 0.013f, 0));
                rail[2].Add(c + new Vec3(0, 0.0015f, 0));
            }
            foreach (var r in rail)
                k.Bar(wall, r, 0.0036f, 0.0036f, false, 8);
            const int hoops = 26;
            for (int i = 1; i < hoops; i++)
            {
                double f = i / (double)hoops;
                Vec3 c = PinballTable.RampAt(f), d = PinballTable.RampAt(Math.Min(1.0, f + 0.01)) - PinballTable.RampAt(Math.Max(0.0, f - 0.01));
                d.Y = 0;
                var side = Vec3.Normalize(Vec3.Cross(d, Vec3.UnitY));
                var hoop = new List<Vec3>();
                for (int q = 0; q <= 6; q++)
                {
                    float g = Mathf.PI * q / 6f;
                    hoop.Add(c + side * (0.0185f * Mathf.Cos(g)) + new Vec3(0, 0.0125f - 0.0135f * Mathf.Sin(g), 0));
                }
                k.Bar(wall, hoop, 0.0024f, 0.0024f, false, 6);
                if (i % 5 == 0 && c.Y > 0.035f)
                    k.Rod(brass, 0.0026f, c.Y - 0.002f, new Vec3(c.X, c.Y * 0.5f - 0.001f, c.Z), default, 0.0005f, 8);
            }
            k.Box(wall, new Vec3(0.070f, 0.0016f, 0.035f), F(0.395, 0.628, 0.0012), 0.0005f);   // (its lip)
            // the apron over the drain, with the two cards
            k.Board(ink, new[]
            {
                new Vector2(-0.212f, -0.075f), new Vector2(0.164f, -0.075f), new Vector2(0.164f, 0.046f), new Vector2(0.060f, 0.046f), new Vector2(0.022f, 0.030f), new Vector2(-0.070f, 0.030f),
                new Vector2(-0.108f, 0.046f), new Vector2(-0.212f, 0.046f),
            }, 0.003f, new Vec3(0, 0.0315f, 0), new Vec3(-90, 0, 0));
            k.Bar(brass, new[] { F(0.050, 0.046, 0.0325), F(0.152, 0.046, 0.0325), F(0.190, 0.030, 0.0325), F(0.282, 0.030, 0.0325), F(0.320, 0.046, 0.0325), F(0.424, 0.046, 0.0325) }, 0.004f, 0.003f, false, 8);
            k.Done();
            // the lamps
            var l = new Lenses();
            for (int i = 0; i < LampN; i++)
            {
                var (n, u, v, _) = PS.Lamps[i];
                var at = F(u, v, 0.0006).ToUnity();
                if (n[0] == 'b' && n.Length == 2)
                    l.Turn(i, F(u, v, 0.0275).ToUnity(), Vector3.up, new[] { new Vector2(0.0275f, 0f), new Vector2(0.0275f, 0.004f), new Vector2(0.0235f, 0.010f), new Vector2(0.014f, 0.0145f), new Vector2(0f, 0.016f) }, 32);
                else if (n == "sl" || n == "sr")
                {
                    double M(double x) => n == "sl" ? x : PS.Mx(x);
                    l.Slab(i, new[] { F(M(0.078), 0.316, 0.031).ToUnity(), F(M(0.078), 0.234, 0.031).ToUnity(), F(M(0.128), 0.203, 0.031).ToUnity() }, Vector3.up, 0.003f);
                }
                else if (n == "grill")
                    l.Turn(i, at, Vector3.up, new[] { new Vector2(0.0200f, 0f), new Vector2(0.0195f, 0.0022f), new Vector2(0.0172f, 0.0022f), new Vector2(0.0165f, 0f) }, 32);
                else if (n.StartsWith("arrow", StringComparison.Ordinal))
                {
                    double a = n == "arrow_c" ? Math.PI * 0.75 : n == "arrow_l" ? Math.PI * 0.55 : Math.PI * 0.5;   // (pinball.gd: where each points)
                    Vector3 At(double along, double across) => F(u + Math.Cos(a) * along - Math.Sin(a) * across, v + Math.Sin(a) * along + Math.Cos(a) * across, 0.0018).ToUnity();
                    l.Slab(i, new[] { At(0.018, 0), At(-0.010, 0.013), At(-0.010, -0.013) }, Vector3.up, 0.0015f);
                }
                else
                {
                    float r = LensR(n);
                    l.Turn(i, at, Vector3.up, new[] { new Vector2(r, 0f), new Vector2(r * 0.90f, 0.0010f), new Vector2(r * 0.5f, 0.0016f), new Vector2(0f, 0.0018f) }, 20);
                }
            }
            foreach (double u in new[] { -0.018, 0.532 })   // (the flashers, in the far corners)
                l.Turn(LampN + BulbN, F(u, 1.065, 0.032).ToUnity(), Vector3.up, new[] { new Vector2(0.019f, 0f), new Vector2(0.019f, 0.012f), new Vector2(0.014f, 0.024f), new Vector2(0.006f, 0.030f), new Vector2(0f, 0.031f) }, 24);
            l.Done(_field, _lamps, "pinball lamps");
        }

        void Moving()
        {
            // the balls
            for (int i = 0; i < PS.MaxBalls; i++)
            {
                _ball[i] = new KitBuilder(_field, default, default, "pinball ball").Ball(Steel, (float)PS.R, default, 1f, 24).Done()!.transform;
                _ball[i].gameObject.SetActive(false);
            }
            // the flippers, lying along +x from their pivot: exactly as long and thick as the game's
            Material ivory = CasinoKit.Lacquer(CasinoKit.Ivory), red = CasinoKit.Lacquer(new Rgba(0.70f, 0.03f, 0.04f));
            for (int s = 0; s < 2; s++)
            {
                List<Vector2> Shape(float a, float b)
                {
                    var o = new List<Vector2>();
                    float lean = Mathf.Asin((float)((PS.FlRp - PS.FlRt) / PS.FlLen));
                    for (int q = 0; q <= 8; q++)
                    {
                        float g = -Mathf.PI * 0.5f + lean + (Mathf.PI - lean * 2f) * q / 8f;
                        o.Add(new Vector2((float)PS.FlLen + b * Mathf.Cos(g), b * Mathf.Sin(g)));
                    }
                    for (int q = 0; q <= 8; q++)
                    {
                        float g = Mathf.PI * 0.5f - lean + (Mathf.PI + lean * 2f) * q / 8f;
                        o.Add(new Vector2(a * Mathf.Cos(g), a * Mathf.Sin(g)));
                    }
                    return o;
                }
                var k = new KitBuilder(_field, F(PS.Pivots[s].X, PS.Pivots[s].Y), default, "pinball flipper");
                k.Board(red, Shape((float)PS.FlRp, (float)PS.FlRt), 0.011f, new Vec3(0, 0.0125f, 0), new Vec3(-90, 0, 0));
                k.Board(ivory, Shape((float)PS.FlRp - 0.0022f, (float)PS.FlRt - 0.0022f), 0.021f, new Vec3(0, 0.0135f, 0), new Vec3(-90, 0, 0));
                k.Rod(CasinoKit.Brass, 0.0048f, 0.003f, new Vec3(0, 0.0250f, 0), default, 0.001f, 16);
                _flip[s] = k.Done()!.transform;
            }
            // the three crates to load
            for (int i = 0; i < 3; i++)
            {
                const float w = (float)PS.DropHw * 2f - 0.002f;
                var k = new KitBuilder(_field, F(PS.Drops[i], PS.DropY), default, "pinball crate");
                k.Box(CasinoKit.Lacquer(new Rgba(0.80f, 0.50f, 0.20f)), new Vec3(w, 0.030f, 0.0065f), new Vec3(0, 0.015f, 0), 0.0012f);
                foreach (float y in new[] { 0.0055f, 0.0245f })
                    k.Box(CasinoKit.Lacquer(new Rgba(0.30f, 0.13f, 0.05f)), new Vec3(w + 0.0008f, 0.0045f, 0.0078f), new Vec3(0, y, 0), 0.0008f);
                _drop[i] = k.Done()!.transform;
            }
            // the plunger: its tip in the lane, its knob outside
            var tip = new KitBuilder(_field, F(PS.LaneCx, PS.PlungerY), default, "pinball plunger");
            tip.Rod(CasinoKit.Steel, 0.0045f, 0.10f, new Vec3(0, 0.0135f, 0.056f), new Vec3(90, 0, 0), 0.001f, 14);
            tip.Rod(ivory, 0.0085f, 0.010f, new Vec3(0, 0.0135f, 0.005f), new Vec3(90, 0, 0), 0.002f, 18);
            _tip = tip.Done()!.transform;
            var knob = new KitBuilder(transform, new Vec3(0.292f, 0.862f, 0.036f), default, "pinball knob");
            knob.Rod(CasinoKit.Steel, 0.006f, 0.17f, new Vec3(0, 0, -0.045f), new Vec3(90, 0, 0), 0.001f, 14);
            knob.Turn(CasinoKit.Lacquer(new Rgba(0.62f, 0.02f, 0.03f)), new[] { new Vector2(0.007f, 0.030f), new Vector2(0.011f, 0.036f), new Vector2(0.021f, 0.048f), new Vector2(0.023f, 0.058f), new Vector2(0.018f, 0.068f), new Vector2(0f, 0.072f) }, default, new Vec3(90, 0, 0), 28);
            _knob = knob.Done()!.transform;
        }

        const float GlassFront = -0.028f, GlassBack = -1.185f;

        /// <summary>How high the glass is, z along the machine (its own space).</summary>
        public static float GlassY(float z) => 0.926f + (GlassFront - z) / (GlassFront - GlassBack) * 0.226f;

        void Cabinet()
        {
            var coat = CasinoKit.Lacquer(CasinoKit.Midnight);
            var k = new KitBuilder(transform, default, default, "pinball cabinet");
            // the sides (depth, height), rising to the back
            var side = KitBuilder.Rounded(new[] { new Vector2(-0.030f, 0.585f), new Vector2(-0.030f, 0.918f), new Vector2(1.19f, 1.150f), new Vector2(1.43f, 1.190f), new Vector2(1.43f, 0.690f) }, 0.02f);
            foreach (float s in new[] { -1f, 1f })
            {
                float x = s * 0.3475f;
                k.Board(coat, side, 0.045f, new Vec3(x, 0, 0), new Vec3(0, 90, 0));
                k.Bar(CasinoKit.Steel, new[] { new Vec3(x, 0.922f, 0.030f), new Vec3(x, 1.155f, -1.19f) }, 0.050f, 0.014f, false, 12);
                var line = new List<Vec3>();
                foreach (var p in KitBuilder.Rounded(new[] { new Vector2(0.05f, 0.640f), new Vector2(0.05f, 0.870f), new Vector2(1.36f, 1.120f), new Vector2(1.36f, 0.735f) }, 0.05f))
                    line.Add(new Vec3(s * 0.370f, p.y, -p.x));
                k.Bar(CasinoKit.Brass, line, 0.010f, 0.012f, true, 6);
                k.Rod(CasinoKit.Brass, 0.023f, 0.010f, new Vec3(s * 0.374f, 0.850f, -0.11f), new Vec3(0, 0, 90), 0.003f, 24);
                k.Rod(CasinoKit.Lacquer(new Rgba(0.62f, 0.02f, 0.03f)), 0.0155f, 0.016f, new Vec3(s * 0.381f, 0.850f, -0.11f), new Vec3(0, 0, 90), 0.005f, 24);
                foreach (float z in new[] { -0.045f, -1.36f })
                {
                    float top = z < -1f ? 0.72f : 0.62f;
                    k.Turn(CasinoKit.Brass, new[] { new Vector2(0.034f, 0f), new Vector2(0.034f, 0.010f), new Vector2(0.014f, 0.022f), new Vector2(0.013f, 0.050f), new Vector2(0.021f, 0.075f), new Vector2(0.031f, top - 0.03f), new Vector2(0.031f, top) }, new Vec3(s * 0.318f, 0, z), default, 20);
                }
            }
            // front, bottom, back
            k.Box(coat, new Vec3(0.655f, 0.335f, 0.048f), new Vec3(0, 0.752f, 0.006f), 0.004f);
            k.Box(CasinoKit.Lacquer(CasinoKit.Ink), new Vec3(0.655f, 0.018f, 1.40f), new Vec3(0, 0.655f, -0.70f), 0.003f, new Vec3(4.2f, 0, 0));
            k.Box(coat, new Vec3(0.655f, 0.50f, 0.03f), new Vec3(0, 0.94f, -1.415f), 0.004f);
            k.Bar(CasinoKit.Steel, new[] { new Vec3(-0.374f, 0.921f, 0.006f), new Vec3(0.374f, 0.921f, 0.006f) }, 0.066f, 0.020f, false, 16);   // (the bar over the front)
            // the coin door
            k.Panel(CasinoKit.Steel, 0.27f, 0.150f, new Vec3(-0.02f, 0.695f, 0.028f));
            foreach (float x in new[] { -0.075f, 0.035f })
            {
                k.Box(CasinoKit.Lacquer(CasinoKit.Ink), new Vec3(0.060f, 0.075f, 0.010f), new Vec3(x, 0.700f, 0.044f), 0.004f);
                k.Box(CasinoKit.Lit(new Rgba(1f, 0.30f, 0.08f), 1.5f), new Vec3(0.034f, 0.022f, 0.006f), new Vec3(x, 0.714f, 0.049f), 0.002f);
                k.Box(CasinoKit.Brass, new Vec3(0.005f, 0.022f, 0.004f), new Vec3(x, 0.682f, 0.049f), 0.001f);
            }
            k.Rod(CasinoKit.Brass, 0.018f, 0.010f, new Vec3(0.292f, 0.862f, 0.034f), new Vec3(90, 0, 0), 0.003f, 24);
            k.Done();
            // the glass
            const float z0 = GlassFront, z1 = GlassBack;
            float y0 = GlassY(z0), y1 = GlassY(z1);
            float ang = Mathf.Atan2(y1 - y0, z0 - z1) * Mathf.Rad2Deg, len = Mathf.Sqrt((y1 - y0) * (y1 - y0) + (z0 - z1) * (z0 - z1));
            new KitBuilder(transform, default, default, "pinball glass").Box(SlotsView.Pane, new Vec3(0.648f, 0.003f, len), new Vec3(0, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f), 0.001f, new Vec3(ang, 0, 0)).Done();
        }

        void Backbox()
        {
            var bb = new GameObject("Backbox").transform;
            bb.SetParent(transform, false);
            bb.localPosition = new Vec3(0, 1.06f, -1.32f).ToUnity();
            bb.localRotation = Bld.EulerDeg(new Vec3(-8f, 0, 0));   // (leans back a little, toward the wall)
            var coat = CasinoKit.Lacquer(CasinoKit.Midnight);
            var k = new KitBuilder(bb, default, default, "pinball back box");
            k.Box(coat, new Vec3(0.78f, 0.80f, 0.23f), new Vec3(0, 0.41f, -0.10f), 0.012f);
            k.Box(CasinoKit.Walnut, new Vec3(0.84f, 0.045f, 0.29f), new Vec3(0, 0.825f, -0.085f), 0.012f);
            k.Bar(CasinoKit.Brass, new[] { new Vec3(-0.41f, 0.806f, 0.055f), new Vec3(0.41f, 0.806f, 0.055f) }, 0.014f, 0.014f, false, 10);
            var o = new List<Vec3>();
            foreach (var p in KitBuilder.Rounded(new[] { new Vector2(-0.372f, 0.012f), new Vector2(0.372f, 0.012f), new Vector2(0.372f, 0.792f), new Vector2(-0.372f, 0.792f) }, 0.02f))
                o.Add(new Vec3(p.x, p.y, 0.018f));
            k.Bar(CasinoKit.Brass, o, 0.016f, 0.020f, true, 10);
            k.Box(CasinoKit.BlackGlass, new Vec3(0.60f, 0.135f, 0.016f), new Vec3(0, 0.100f, 0.024f), 0.003f);
            var d = new List<Vec3>();
            foreach (var p in KitBuilder.Rounded(new[] { new Vector2(-0.304f, 0.030f), new Vector2(0.304f, 0.030f), new Vector2(0.304f, 0.170f), new Vector2(-0.304f, 0.170f) }, 0.012f))
                d.Add(new Vec3(p.x, p.y, 0.030f));
            k.Bar(CasinoKit.Brass, d, 0.009f, 0.010f, true, 8);
            // the regulars' card, on the side that looks at the door
            k.Box(CasinoKit.BlackGlass, new Vec3(0.006f, 0.50f, 0.20f), new Vec3(-0.392f, 0.45f, -0.10f), 0.002f);
            var h = new List<Vec3>();
            foreach (var p in KitBuilder.Rounded(new[] { new Vector2(-0.205f, 0.195f), new Vector2(0.005f, 0.195f), new Vector2(0.005f, 0.705f), new Vector2(-0.205f, 0.705f) }, 0.012f))
                h.Add(new Vec3(-0.394f, p.y, p.x));
            k.Bar(CasinoKit.Brass, h, 0.009f, 0.010f, true, 8);
            var l = new Lenses();
            for (int i = 0; i < BulbN; i++)
            {
                var at = BulbAt(i);
                k.At(at, new Vec3(90, 0, 0)).Turn(CasinoKit.Brass, new[] { new Vector2(0.0145f, 0f), new Vector2(0.0140f, 0.004f), new Vector2(0.0110f, 0.006f), new Vector2(0.0085f, 0.004f) }, default, default, 14).At();
                l.Turn(LampN + i, (at + new Vec3(0, 0, 0.002f)).ToUnity(), Vector3.back, new[] { new Vector2(0.0092f, 0f), new Vector2(0.0092f, 0.004f), new Vector2(0.0070f, 0.0095f), new Vector2(0.0035f, 0.0120f), new Vector2(0f, 0.0126f) }, 12);   // (Unity's back = Godot's +z)
            }
            k.Done();
            l.Done(bb, _lamps, "pinball bulbs");
            _glass = Painting("glass", 1.7f);
            Picture(bb, new Vec3(-0.34f, 0.18f, 0.019f), new Vec3(0.34f, 0.18f, 0.019f), new Vec3(-0.34f, 0.78f, 0.019f), new Vec3(0.34f, 0.78f, 0.019f), Vector3.back, _glass, "pinball backglass");
            CasinoSigns.Pic(bb, "moonshine", new Vec3(0, 0.50f, -0.045f), 0.44f, 0f, false);
            _dmd = Bld.LabelText(bb, _t.Dmd, new Vec3(0, 0.1f, 0.036f), 64, new Rgba(1.5f, 0.75f, 0.12f), false, 0.0008, 0, null, 0.0, false);
            if (_dmd != null)
                _dmd.LineSpacing = -6f / 64f * 100f;
            _hs = Bld.LabelText(bb, "", new Vec3(-0.397f, 0.45f, -0.10f), 40, new Rgba(1f, 0.86f, 0.55f), false, 0.00042, 0, null, -90.0, false);
            // the two cards on the apron
            string pay = "";
            for (int i = PinballTable.Pay.Length - 1; i >= 0; i--)
                pay += PS.Fmt(PinballTable.Pay[i].Score) + "  x" + PinballTable.Pay[i].Mult + (i > 0 ? "\n" : "");
            _pay = Card(pay, F(0.372, 0.010, 0.0336));
            _hint = Card("", F(0.118, 0.008, 0.0336));
        }

        WText? Card(string text, Vec3 at)
        {
            var w = Bld.LabelText(_field, text, at, 40, new Rgba(1f, 0.90f, 0.68f), false, 0.00026, 0, null, 0.0, false);
            if (w != null)
                w.transform.localRotation = WText.Facing(Vector3.up, Vector3.forward);   // (lying, its top to the back of the table: Unity +z = Godot -z)
            return w;
        }

        /// <summary>Bulb k's place round the backglass (pinball.gd:598-608).</summary>
        static Vec3 BulbAt(int k)
        {
            float u = k / 26f;
            const float x = 0.352f, top = 0.772f, low = 0.196f, z = 0.022f;
            return u < 0.3f ? new Vec3(-x + u / 0.3f * 2f * x, top, z) : u < 0.5f ? new Vec3(x, top - (u - 0.3f) / 0.2f * (top - low), z)
                : u < 0.8f ? new Vec3(x - (u - 0.5f) / 0.3f * 2f * x, low, z) : new Vec3(-x, low + (u - 0.8f) / 0.2f * (top - low), z);
        }

        // ------------------------------------------------------------------ every picture

        internal void Show(float dt)
        {
            bool ticks = _t.InTicks;
            long tick = ticks ? _t.Src!.Tick : 0;
            for (int i = 0; i < PS.MaxBalls; i++)
            {
                bool on = _t.BallOn[i];
                if (_ball[i].gameObject.activeSelf != on)
                    _ball[i].gameObject.SetActive(on);
                if (!on)
                {
                    _way[i].Forget();
                    continue;
                }
                var at = _t.BallAt[i].ToUnity();
                _ball[i].position = ticks ? _way[i].At(tick, at, dt) : at;
            }
            for (int s = 0; s < 2; s++)
            {
                float a = (float)_t.FlipA[s];
                if (ticks)
                    a = _angle[s].At(tick, new Vector3(a, 0f, 0f), dt, 9f).x;
                else
                    _angle[s].Forget();
                _flip[s].localRotation = Turn(s, a);
            }
            for (int i = 0; i < 3; i++)
            {
                _down[i] = Mathf.MoveTowards(_down[i], (_t.DropsDown & (1 << i)) != 0 ? 1f : 0f, dt * 9f);
                _drop[i].localPosition = (F(PS.Drops[i], PS.DropY, -0.0315 * _down[i])).ToUnity();
            }
            float pull = (float)_t.PullShown;
            _pull = pull < _pull ? Mathf.MoveTowards(_pull, pull, dt * 14f) : pull;   // (let go: it snaps back)
            _tip.localPosition = F(PS.LaneCx, PS.PlungerY - 0.034 * _pull).ToUnity();
            _knob.localPosition = new Vec3(0.292f, 0.862f, 0.036f + 0.055f * _pull).ToUnity();
            Lamps(dt);
            if (_dmd != null)
                _dmd.Text = _t.Dmd;
            if (_hs != null)
                _hs.Text = _t.HsText;
            if (_hint != null)
            {
                bool pad = InputDevices.UsingPad;
                string want = _t.HintText(pad);
                if (want + pad != _hintFor)
                {
                    _hintFor = want + pad;
                    _hint.Text = PromptText.FillPrompt(want, pad).Replace("   ", "\n");
                }
            }
        }

        /// <summary>Flipper s at angle a (the game's: the right one is mirrored), about its pivot in the field.</summary>
        public static Quaternion Turn(int s, float a) => Quaternion.Euler(0f, -(s == 0 ? a * Mathf.Rad2Deg : 180f - a * Mathf.Rad2Deg), 0f);

        void Lamps(float dt)
        {
            // (they come and go like bulbs, not like switches; the flashers glow up over a tenth of a second and fade)
            bool calm = SmuckoDome.Game.Feel.Flashing.Reduced;   // (CalmLamp: a lamp the game blinks is steadily lit then, and every one fades up and away slowly)
            _flashed = Mathf.MoveTowards(_flashed, Mathf.Clamp01((float)_t.FlashLight / 6f), dt * (_t.FlashLight / 6.0 > _flashed ? 8f : 1.2f));
            float soft = 0.5f * _flash.Step(_t.FlashLight > 2.0, dt);
            bool changed = false;
            for (int i = 0; i < Dots; i++)
            {
                float was = _on[i];
                float still = i < LampN ? _calm[i].Step(_t.LampLit[i], dt) : i < LampN + BulbN ? 0.75f : soft;
                float want = i < LampN ? (_t.LampLit[i] ? 1f : 0f) : i < LampN + BulbN ? (_t.Bulbs[i - LampN] ? 1f : 0.10f) : _flashed;
                _on[i] = calm ? still : dt <= 0f ? want : Mathf.MoveTowards(was, want, dt * (want > was ? 22f : 9f));
                if (_on[i] != was || dt <= 0f)
                {
                    _now[i] = _col[i] * (_on[i] * _on[i]);
                    changed = true;
                }
            }
            if (!changed)
                return;
            _lit.SetPixels(_now);
            _lit.Apply(false, false);
        }

        void OnDestroy()
        {
            foreach (var x in new UnityEngine.Object[] { _lit, _unlit, _lamps, _field2, _glass })
                if (x != null)
                    Destroy(x);
        }
    }
}
