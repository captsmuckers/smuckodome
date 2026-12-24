using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using S = SmuckoDome.Core.Casino.SlotsRules;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;
using WText = SmuckoDome.Game.World.WorldText;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// The four slot machines as they're seen (2026-12-23): three thick lit drums behind glass, a lever that comes down, the pays as symbols, a lamp on top.
    /// The drums stand exactly where <see cref="SlotsTable.ReelP"/> has them: stop k of a strip is on the line when the reel is at k. The symbols are our own
    /// (modelled and rendered for this: Resources/Casino/Slots), in the order of <see cref="S.Syms"/>: cherries, horseshoe, dice, whiskey, diamond, skull.
    /// </summary>
    public sealed partial class SlotsTable
    {
        /// <summary>A drum: 20 stops round it, one 15.7 cm high. The line is level with its axle.</summary>
        public const float DrumR = 0.5f, DrumW = 0.262f, DrumX = -0.21f, LineY = 1.33f, DrumGap = 0.292f, WindowH = 0.50f;

        /// <summary>One colour each, strong and dark.</summary>
        static readonly Rgba[] Coats = { CasinoKit.Oxblood, CasinoKit.Midnight, CasinoKit.BottleGreen, new Rgba(0.20f, 0.05f, 0.24f) };

        /// <summary>The views (held here: the casino's batch leaves what a table holds alone).</summary>
        readonly List<SlotsView> _views = new List<SlotsView>();
        SlotsFloor? _floor;

        /// <summary>The whole look of every machine; <see cref="BuildLooks"/> calls it.</summary>
        void BuildCabinets()
        {
            if (!Bld.Draws)
                return;
            for (int i = 0; i < Roots.Count; i++)
            {
                var v = Roots[i].gameObject.AddComponent<SlotsView>();
                _views.Add(v);
                v.Setup(this, i, CasinoKit.Lacquer(Coats[i % Coats.Length]));
            }
            _floor = Root.gameObject.AddComponent<SlotsFloor>();
            _floor.Of = this;
        }
    }

    /// <summary>One machine's cabinet and what moves on it. It reads the table's state (<see cref="SlotsTable.Mc"/>) and changes nothing.</summary>
    public sealed class SlotsView : MonoBehaviour
    {
        SlotsTable _t = null!;
        int _i;
        readonly Transform[] _reel = new Transform[3];
        readonly Material[] _mat = new Material[3];
        readonly double[] _was = new double[3];
        readonly float[] _glow = { 1f, 1f, 1f };
        readonly bool[] _fast = new bool[3];
        Transform _lever = null!;
        Material _lamp = null!, _line = null!;
        SlotsTable.Anim? _anim;
        double _at, _seen = -1.0;
        float _pull = 99f, _win, _showK, _bigK;

        static Texture2D? _sharp, _blur;
        static Mesh?[] _drums = new Mesh?[3];
        static Texture2D Sharp => _sharp != null ? _sharp : _sharp = Resources.Load<Texture2D>("Casino/Slots/reel");
        static Texture2D Blur => _blur != null ? _blur : _blur = Resources.Load<Texture2D>("Casino/Slots/reel_fast");

        /// <summary>A symbol's place in the picture (2 across, 3 down).</summary>
        public static Rect Cell(int sym) => new Rect((sym % 2) * 0.5f, 1f - (sym / 2 + 1) / 3f, 0.5f, 1f / 3f);

        /// <summary>Strip r as a drum round Unity's z: stop k at k x 18 degrees up from +x, read from +x with the player's right at +z.</summary>
        public static Mesh Drum(int r)
        {
            if (_drums[r] != null)
                return _drums[r]!;
            const int seg = 5;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var u = new List<Vector2>();
            var t = new List<int>();
            float w = SlotsTable.DrumW * 0.5f, step = 360f / S.N;
            for (int k = 0; k < S.N; k++)
            {
                var c = Cell(S.Sym(r, k));
                int o = v.Count;
                for (int j = 0; j <= seg; j++)
                {
                    float f = j / (float)seg, a = (k - 0.5f + f) * step * Mathf.Deg2Rad;
                    var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    for (int s = 0; s < 2; s++)
                    {
                        v.Add(d * SlotsTable.DrumR + new Vector3(0f, 0f, s == 0 ? -w : w));
                        n.Add(d);
                        u.Add(new Vector2(c.x + c.width * (s == 0 ? 0.004f : 0.996f), c.y + c.height * Mathf.Lerp(0.003f, 0.997f, f)));
                    }
                }
                for (int j = 0; j < seg; j++)
                {
                    int a = o + j * 2;
                    t.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
                }
            }
            var m = new Mesh { name = "slot drum " + r };
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, u);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return _drums[r] = m;
        }

        /// <summary>The drum with stop p on the line (p between two stops while it turns).</summary>
        public static Quaternion Turned(double p) => Quaternion.Euler(0f, 0f, (float)(-(p % S.N) * (360.0 / S.N)));

        /// <summary>From a to b the short way round (a landed reel counts from 0 again: a whole turn that nobody sees).</summary>
        public static double Step(double a, double b) => (b - a) - Math.Round((b - a) / S.N) * S.N;

        static Material Strip(string name, float glow)
        {
            var m = Mats.Glowing(new Color(0.30f, 0.30f, 0.30f), new Color(glow, glow, glow), name);
            m.SetTexture("_BaseMap", Sharp);
            m.SetTexture("_EmissionMap", Sharp);
            m.SetFloat("_Smoothness", 0.2f);
            return m;
        }

        static Material? _small, _pane;

        /// <summary>The pane over the drums: only the lamps' glints. (The kit's clear glass mirrors the whole warm room, and lay over the lit drums like a grey veil.)</summary>
        internal static Material Pane
        {
            get
            {
                if (_pane != null)
                    return _pane;
                _pane = new Material(CasinoKit.Glass) { name = "slot pane" };
                _pane.SetColor("_BaseColor", new Color(0.8f, 0.9f, 1f, 0.015f));
                _pane.SetFloat("_EnvironmentReflections", 0f);
                _pane.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                return _pane;
            }
        }

        /// <summary>One symbol on its ivory tile, `w` across, looking along +x: for the pays.</summary>
        static void Tile(Transform p, int sym, Vec3 pos, float w)
        {
            var g = new GameObject("tile");
            g.transform.SetParent(p, false);
            g.transform.localPosition = pos.ToUnity();
            var c = Cell(sym);
            float h = w * 0.80f, cut = 0.24f;   // (the middle of the cell: the symbol without the wide margins)
            var m = new Mesh { name = "tile" };
            m.SetVertices(new[] { new Vector3(0, -h / 2, -w / 2), new Vector3(0, -h / 2, w / 2), new Vector3(0, h / 2, -w / 2), new Vector3(0, h / 2, w / 2) });
            m.SetNormals(new[] { Vector3.right, Vector3.right, Vector3.right, Vector3.right });
            m.SetUVs(0, new[] { new Vector2(c.x + c.width * cut, c.y + 0.004f), new Vector2(c.xMax - c.width * cut, c.y + 0.004f), new Vector2(c.x + c.width * cut, c.yMax - 0.004f), new Vector2(c.xMax - c.width * cut, c.yMax - 0.004f) });
            m.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0);
            m.RecalculateBounds();
            g.AddComponent<MeshFilter>().sharedMesh = m;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = _small != null ? _small : _small = Strip("slot tiles", 0.45f);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Where the paytable's lines are: the symbols of line k and the place of its number (the text's right end).</summary>
        public static Vec3 PayAt(int k) => new Vec3(HeadX + 0.012f, 2.185f - k / 2 * 0.118f, k % 2 == 0 ? 0.030f : -0.452f);

        /// <summary>How bright the lamps behind the drums are.</summary>
        const float HeadX = 0.398f, Lamp = 0.62f;

        internal void Setup(SlotsTable t, int i, Material coat)
        {
            _t = t;
            _i = i;
            var k = new KitBuilder(transform, default, default, "slot cabinet");
            const float xb = -0.76f, xf = 0.42f, w = 1.14f, h = 2.40f, th = 0.055f, iw = w - th * 2f;
            const float y0 = SlotsTable.LineY - SlotsTable.WindowH * 0.5f, y1 = SlotsTable.LineY + SlotsTable.WindowH * 0.5f, face = 0.335f;
            // the sides, cut to one outline, with a brass edge
            var side = KitBuilder.Rounded(new[]
            {
                new Vector2(xb, 0f), new Vector2(xf, 0f), new Vector2(xf, 0.80f), new Vector2(xf - 0.03f, 1.02f), new Vector2(xf - 0.03f, 1.70f), new Vector2(xf + 0.045f, 1.80f),
                new Vector2(xf + 0.045f, 2.26f), new Vector2(xf - 0.06f, h), new Vector2(xb, h),
            }, 0.08f);
            foreach (float s in new[] { -1f, 1f })
            {
                float z = s * (w - th) * 0.5f;
                k.Board(coat, side, th, new Vec3(0, 0, z));
                var edge = new List<Vec3>();
                foreach (var p in side)
                    if (p.x > xb + 0.2f)
                        edge.Add(new Vec3(p.x, Mathf.Max(p.y, 0.012f), z));
                k.Bar(CasinoKit.Brass, edge, 0.034f, 0.034f, false, 10);
                var line = new List<Vec3>();
                foreach (var p in KitBuilder.Rounded(new[] { new Vector2(-0.30f, 0.20f), new Vector2(0.32f, 0.20f), new Vector2(0.30f, 2.20f), new Vector2(-0.30f, 2.20f) }, 0.09f))
                    line.Add(new Vec3(p.x, p.y, s * w * 0.5f));
                k.Bar(CasinoKit.Brass, line, 0.018f, 0.012f, true, 6);
            }
            // the body, its panel and kick plate; the roof
            k.Box(CasinoKit.Walnut, new Vec3(xf - xb - 0.04f, 0.98f, iw), new Vec3((xb + xf) * 0.5f - 0.02f, 0.49f, 0), 0.01f);
            k.Box(CasinoKit.OldBrass, new Vec3(0.014f, 0.13f, iw - 0.02f), new Vec3(xf - 0.018f, 0.085f, 0), 0.004f);
            k.Box(CasinoKit.Walnut, new Vec3(xf - xb - 0.10f, 0.07f, iw), new Vec3((xb + xf) * 0.5f - 0.05f, h - 0.035f, 0), 0.014f);
            // round the window: black glass above and below, brass-edged posts between the drums
            k.Box(CasinoKit.Leather(CasinoKit.Ink), new Vec3(0.03f, 1.74f - y1, iw), new Vec3(face, (1.74f + y1) * 0.5f, 0), 0.004f);
            k.Box(CasinoKit.Leather(CasinoKit.Ink), new Vec3(0.03f, y0 - 0.96f, iw), new Vec3(face, (y0 + 0.96f) * 0.5f, 0), 0.004f);
            float half = SlotsTable.DrumGap + SlotsTable.DrumW * 0.5f + 0.012f;
            foreach (float s in new[] { -1f, 1f })
            {
                k.Box(coat, new Vec3(0.05f, SlotsTable.WindowH + 0.02f, iw * 0.5f - half), new Vec3(face, SlotsTable.LineY, s * (half + iw * 0.5f) * 0.5f), 0.008f);
                k.Box(CasinoKit.Steel, new Vec3(0.022f, SlotsTable.WindowH, SlotsTable.DrumGap - SlotsTable.DrumW - 0.004f), new Vec3(face - 0.012f, SlotsTable.LineY, s * SlotsTable.DrumGap * 0.5f), 0.006f);
            }
            var frame = new List<Vec3>();
            foreach (var p in KitBuilder.Rounded(new[] { new Vector2(-half, y0), new Vector2(half, y0), new Vector2(half, y1), new Vector2(-half, y1) }, 0.03f, 4))
                frame.Add(new Vec3(face + 0.022f, p.y, p.x));
            k.Bar(CasinoKit.Brass, frame, 0.030f, 0.030f, true, 12);
            // the line's two arrows
            foreach (float s in new[] { -1f, 1f })
                k.Board(CasinoKit.Lit(new Rgba(1f, 0.16f, 0.06f), 1.5f), new[] { new Vector2(0, 0), new Vector2(-s * 0.060f, 0.034f), new Vector2(-s * 0.060f, -0.034f) }, 0.012f, new Vec3(face + 0.040f, SlotsTable.LineY, s * (half - 0.040f)), new Vec3(0, 90, 0));
            // dark behind the drums, so nothing shows past them
            k.Box(CasinoKit.Lacquer(CasinoKit.Ink), new Vec3(0.03f, 0.86f, iw), new Vec3(-0.02f, 1.35f, 0), 0.002f);
            // the head: the pays behind dark glass in a brass frame, bulbs round it
            k.Box(CasinoKit.Walnut, new Vec3(xf - xb - 0.06f, h - 1.76f, iw), new Vec3((xb + xf) * 0.5f - 0.05f, (h + 1.72f) * 0.5f, 0), 0.012f);
            k.At(new Vec3(HeadX, 2.02f, 0)).Window(iw - 0.13f, 0.51f, default, CasinoKit.BlackGlass, 0.022f).At();
            var bulbs = new List<Vec3>();
            for (int b = 0; b < 13; b++)
                bulbs.Add(new Vec3(HeadX + 0.004f, 2.325f, (b - 6) * 0.078f));
            for (int b = 0; b < 6; b++)
            {
                bulbs.Add(new Vec3(HeadX + 0.004f, 2.235f - b * 0.085f, -(iw * 0.5f - 0.028f)));
                bulbs.Add(new Vec3(HeadX + 0.004f, 2.235f - b * 0.085f, iw * 0.5f - 0.028f));
            }
            k.Bulbs(bulbs, new Vec3(1, 0, 0), 0.0135f, CasinoKit.Amber);
            // the player's desk grows out of the front
            k.Pedestal(new Vec3(0.36f, 0.70f, w - 0.06f), new Vec3(0.60f, 0, 0), coat);
            k.Desk(SlotsTable.Desk, SlotsTable.DeskN(), SlotsTable.DeskD(), w - 0.02f, (float)SlotsTable.DeskDepth);
            // the lever's plate
            var piv = SlotsTable.Lever;
            k.Rod(CasinoKit.Brass, 0.105f, 0.02f, new Vec3(piv.X, piv.Y, -(w * 0.5f + 0.012f)), new Vec3(90, 0, 0), 0.006f, 36);
            k.Rod(CasinoKit.OldBrass, 0.062f, 0.15f, new Vec3(piv.X, piv.Y, -(w * 0.5f + 0.085f)), new Vec3(90, 0, 0), 0.012f, 28);
            k.Done();
            CasinoKit.GameLight(transform, new Vec3(0.70f, 1.72f, 0), 0.38f, 1.35f);
            // the clear pane, after everything
            var g = new KitBuilder(transform, default, default, "slot glass");
            g.Box(Pane, new Vec3(0.004f, SlotsTable.WindowH, half * 2f), new Vec3(face + 0.012f, SlotsTable.LineY, 0), 0.001f).Done();
            // the drums: reel 1 on the player's left
            for (int r = 0; r < 3; r++)
            {
                var d = new GameObject("drum " + r).transform;
                d.SetParent(transform, false);
                d.localPosition = new Vector3(SlotsTable.DrumX, SlotsTable.LineY, (r - 1) * SlotsTable.DrumGap);
                d.gameObject.AddComponent<MeshFilter>().sharedMesh = Drum(r);
                var mr = d.gameObject.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _mat[r] = Strip("slot strip", Lamp);
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _reel[r] = d;
            }
            // the line across the drums, lit when it pays
            _line = Mats.Glowing(new Color(0.5f, 0.02f, 0.02f), new Color(0.9f, 0.05f, 0.03f), "slot line");
            new KitBuilder(transform, default, default, "slot line").Box(_line, new Vec3(0.003f, 0.0035f, half * 2f - 0.13f), new Vec3(face + 0.004f, SlotsTable.LineY, 0), 0.001f).Done();
            // the lamp on top
            _lamp = Mats.Glowing(new Color(0.55f, 0.16f, 0.05f), new Color(0.35f, 0.08f, 0.02f), "slot lamp");
            var top = new KitBuilder(transform, new Vec3(0.12f, h, 0), default, "slot lamp");
            top.Turn(CasinoKit.Brass, new[] { new Vector2(0.10f, 0f), new Vector2(0.10f, 0.012f), new Vector2(0.075f, 0.03f), new Vector2(0.068f, 0.045f), new Vector2(0f, 0.045f) }, default);
            top.Turn(_lamp, new[] { new Vector2(0.062f, 0.045f), new Vector2(0.062f, 0.125f), new Vector2(0.050f, 0.155f), new Vector2(0.026f, 0.170f), new Vector2(0f, 0.173f) }, default, default, 28);
            top.Turn(CasinoKit.Brass, new[] { new Vector2(0.018f, 0.168f), new Vector2(0.014f, 0.185f), new Vector2(0f, 0.192f) }, default, default, 16);
            top.Done();
            // the lever: it turns about its pivot, the ball where the button is
            var arm = new KitBuilder(transform, piv, default, "slot lever");
            arm.Rod(CasinoKit.Steel, 0.017f, 0.56f, new Vec3(0, 0.29f, 0), default, 0.004f, 20);
            arm.Turn(CasinoKit.Brass, new[] { new Vector2(0.030f, 0.515f), new Vector2(0.032f, 0.535f), new Vector2(0.022f, 0.560f), new Vector2(0f, 0.565f) }, default, default, 20);
            arm.Ball(CasinoKit.Lacquer(new Rgba(0.62f, 0.02f, 0.03f)), 0.066f, new Vec3(0, 0.62f, 0), 1f, 32);
            arm.Rod(CasinoKit.Brass, 0.036f, 0.05f, default, new Vec3(90, 0, 0), 0.008f, 24);
            _lever = arm.Done()!.transform;
            // the pays
            for (int p = 0; p < SlotsTable.PayLines; p++)
            {
                var (sym, n) = SlotsTable.PayLine(p);
                var at = PayAt(p);
                float left = p % 2 == 0 ? 0.452f : -0.030f;
                for (int q = 0; q < n; q++)
                    Tile(transform, sym, new Vec3(HeadX + 0.008f, at.Y, left - 0.036f - q * 0.074f), 0.071f);
            }
            for (int r = 0; r < 3; r++)
                _was[r] = double.NaN;
            LateUpdate();
        }

        /// <summary>The lever's angle (degrees, towards the player) s seconds after the pull: down quickly, a moment there, back on its spring without swinging through.</summary>
        static float Pull(float s) => s < 0.16f ? 68f * Mathf.SmoothStep(0f, 1f, s / 0.16f) : s < 0.30f ? 68f : 68f * Mathf.Exp(-9f * (s - 0.30f)) * (1f + 9f * (s - 0.30f));

        void LateUpdate()
        {
            if (_t == null || _i >= _t.Mc.Count)
                return;
            float dt = Time.deltaTime;
            var mc = _t.Mc[_i];
            var a = mc.Anim;
            // the table counts in its own steps (a far one every few pictures): in between the clock runs on here
            if (a != _anim)
            {
                _anim = a;
                _seen = -1.0;
                if (a != null)
                    _pull = 0f;
            }
            if (a != null)
            {
                _at = a.T != _seen ? a.T : _at + dt;
                _seen = a.T;
                _pull = (float)_at;
            }
            else
                _pull += dt;
            var last = mc.Last;
            bool won = last != null && last.Lvl >= 0;
            _win = won ? _win + dt : 0f;
            bool show = won && _win < (last!.Lvl >= 2 ? 9f : 4.5f);
            bool calm = SmuckoDome.Game.Feel.Flashing.Reduced;
            float beat = 0.5f - 0.5f * Mathf.Cos(_win * Mathf.PI * 2f * 0.9f);   // (a slow swell)
            _showK = Mathf.MoveTowards(_showK, show ? 1f : 0f, dt / 0.8f);   // (calm: up once, steady, and away)
            _bigK = Mathf.MoveTowards(_bigK, show && last!.Lvl >= 1 ? 1f : 0f, dt / 0.8f);
            for (int r = 0; r < 3; r++)
            {
                double p = a != null ? SlotsTable.ReelP(a, r, _at) : mc.Pos[r];
                double speed = double.IsNaN(_was[r]) || dt <= 0f ? 0.0 : Math.Abs(Step(_was[r], p)) / dt;
                _was[r] = p;
                _reel[r].localRotation = Turned(p);
                bool fast = a != null && speed > (_fast[r] ? 6.0 : 8.5);
                if (fast != _fast[r])
                {
                    _fast[r] = fast;
                    _mat[r].SetTexture("_BaseMap", fast ? Blur : Sharp);
                    _mat[r].SetTexture("_EmissionMap", fast ? Blur : Sharp);
                }
                float want = !show ? 1f : last!.Win.Contains(r) ? (calm ? 1.4f : 1.25f + 0.5f * beat) : calm ? 0.55f : 0.45f;
                _glow[r] = Mathf.MoveTowards(_glow[r], want, dt * (calm ? 0.8f : 3f));
                float e = Lamp * _glow[r];
                _mat[r].SetColor("_EmissionColor", new Color(e, e * 0.97f, e * 0.90f));
            }
            _lever.localRotation = Quaternion.Euler(0f, 0f, _pull < 3f ? -Pull(_pull) : 0f);
            _line.SetColor("_EmissionColor", new Color(1f, 0.07f, 0.04f) * (calm ? Mathf.Lerp(0.8f, 3f, _showK) : show ? 2.2f + 2.5f * beat : 0.8f));
            var dim = new Color(0.30f, 0.07f, 0.02f);
            var amber = new Color(1f, 0.42f, 0.10f);
            _lamp.SetColor("_EmissionColor", calm ? Color.Lerp(dim, amber * 2.6f, _bigK) : show && last!.Lvl >= 1 ? amber * (1.2f + 3.2f * beat) : dim);
        }

        void OnDestroy()
        {
            foreach (var m in _mat)
                if (m != null)
                    Destroy(m);
            Destroy(_line);
            Destroy(_lamp);
        }
    }

    /// <summary>The jackpot's chips on the floor: a little spill of gold for each, there until somebody has walked over it.</summary>
    public sealed class SlotsFloor : MonoBehaviour
    {
        internal SlotsTable Of = null!;
        readonly List<GameObject> _piles = new List<GameObject>();
        string _key = "";

        GameObject Pile(int n)
        {
            var k = new KitBuilder(transform, default, default, "slot spill");
            var rng = new System.Random(n * 7 + 3);
            for (int c = 0; c < 9; c++)
            {
                float a = (float)rng.NextDouble() * 6.28f, d = c < 4 ? 0.02f : 0.05f + 0.09f * (float)rng.NextDouble(), lean = c < 4 ? 0f : (float)rng.NextDouble() * 16f - 8f;
                k.Rod(c % 3 == 0 ? CasinoKit.OldBrass : CasinoKit.Brass, 0.034f, 0.008f, new Vec3(Mathf.Cos(a) * d, 0.006f + (c < 4 ? c * 0.0085f : 0.003f), Mathf.Sin(a) * d), new Vec3(lean, 0, lean * 0.6f), 0.002f, 18);
            }
            return k.Done()!;
        }

        void Update()
        {
            var s = Of.SprayShown;
            string key = "";
            foreach (var c in s)
                key += c.X.ToString("0.00") + "," + c.Z.ToString("0.00") + ";";
            if (key == _key)
                return;
            _key = key;
            while (_piles.Count < s.Count)
                _piles.Add(Pile(_piles.Count));
            for (int i = 0; i < _piles.Count; i++)
            {
                _piles[i].SetActive(i < s.Count);
                if (i < s.Count)
                    _piles[i].transform.localPosition = new Vector3(s[i].X, L.SlotPos(0).Y + 0.004f, -s[i].Z);
            }
        }
    }
}
