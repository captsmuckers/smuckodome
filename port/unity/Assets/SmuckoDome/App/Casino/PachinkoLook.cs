using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using Bld = SmuckoDome.Game.World.Build;
using P = SmuckoDome.Core.Casino.PachinkoRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using WText = SmuckoDome.Game.World.WorldText;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// STEEL RAIN as it's seen (2026-12-23): a lacquered cabinet, a lit night city behind the glass, brass pins exactly where <see cref="P.Pins"/> has them,
    /// steel balls that go up the rail and rain down, two cups that open in FEVER and the green one that starts it. The picture is our own
    /// (Resources/Casino/Pachinko/field).
    /// </summary>
    public sealed partial class PachinkoTable
    {
        /// <summary>The cabinet: how wide, where its front and its glass are, the field's bottom, top and half width.</summary>
        public const float CabW = 1.30f, FrontX = 0.475f, GlassX = 0.466f, FieldLow = 0.64f, FieldTop = 2.36f, FieldHalf = 0.50f, CupX = 0.446f;
        /// <summary>A cup's front plate, from its pocket's mouth: half its width, its top and its bottom. A ball that went in is behind it.</summary>
        public const float PlateHalf = 0.047f, PlateTop = -0.022f, PlateLow = -0.132f;

        static readonly Rgba[] Coats = { CasinoKit.Oxblood, CasinoKit.Midnight, CasinoKit.BottleGreen };

        /// <summary>The views (held here: the casino's batch leaves what a table holds alone).</summary>
        readonly List<PachinkoView> _views = new List<PachinkoView>();

        void BuildCabinet(int i)
        {
            if (!Bld.Draws)
                return;
            var g = new GameObject("pachinko " + i);
            g.transform.SetParent(Root, false);
            g.transform.localPosition = GdSpace.ToUnity(CabPos(i));
            var v = g.AddComponent<PachinkoView>();
            _views.Add(v);
            v.Setup(this, i, CasinoKit.Lacquer(Coats[i % Coats.Length]));
            _signT[i] = v.Sign;
        }

        /// <summary>How long a ball is on its way until it's in its pocket or out.</summary>
        public static double EndT(Ball b) => P.LaunchT + b.Path.Count / 30.0;

        /// <summary>Where a ball is at t (board u, v), its fall into the pocket or out of the bottom included.</summary>
        public static Vec2 Seen(Ball b, double t)
        {
            var uv = BallAt(b.Path, t);
            double end = EndT(b);
            if (t > end)
                uv.Y -= (float)((t - end) * (b.Pocket != "out" ? 0.25 : 0.8));
            return uv;
        }

        /// <summary>The pocket a ball lies in: 0 and 1 the cups, 2 the green one, -1 none.</summary>
        public static int CupOf(Ball b) => b.Pocket == "out" ? -1 : b.Pocket == "start" ? 2 : b.End.X < 0f ? 0 : 1;

        /// <summary>The mouth of pocket k (board u, v).</summary>
        public static Vec2 Mouth(int k) => k == 2 ? P.Start : P.Tulips[k];
    }

    /// <summary>One cabinet and what moves in it. It reads the table's state and changes nothing; a ball's pocket shows only once the ball is in it.</summary>
    public sealed class PachinkoView : MonoBehaviour
    {
        PachinkoTable _t = null!;
        int _i;
        internal WText? Sign;
        Transform _up = null!;   // (what a nudge shakes)
        readonly Transform[] _petal = new Transform[4];
        readonly Material[] _cup = new Material[3];
        readonly float[] _hit = { 9f, 9f, 9f };
        Material _field = null!;
        GameObject _ball = null!;
        readonly List<Transform> _pool = new List<Transform>();
        readonly Dictionary<PachinkoTable.Ball, (double Seen, double At)> _at = new Dictionary<PachinkoTable.Ball, (double, double)>();
        readonly List<PachinkoTable.Ball> _gone = new List<PachinkoTable.Ball>();
        double _shakeSeen, _shake;
        readonly CalmLamp[] _won = new CalmLamp[3];
        float _open, _fever, _dark;

        static Mesh? _quad;
        static Material? _pins, _heads, _steel;

        /// <summary>The pins' brass, lit a little by the picture behind them (plain brass had nothing to mirror in there and looked black).</summary>
        static Material Pins => _pins != null ? _pins : _pins = Lifted(CasinoKit.Brass, new Color(0.070f, 0.040f, 0.014f), "pachinko pins");
        static Material Heads => _heads != null ? _heads : _heads = Lifted(CasinoKit.Brass, new Color(0.50f, 0.30f, 0.11f), "pachinko pin heads");
        internal static Material Balls => _steel != null ? _steel : _steel = Lifted(CasinoKit.Surface("steel", new Rgba(0.95f, 0.97f, 1f), 0.4f, 1.3f), new Color(0.085f, 0.095f, 0.115f), "pachinko steel");

        static Material Lifted(Material of, Color by, string name)
        {
            var m = new Material(of) { name = name };
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.SetColor("_EmissionColor", by);
            return m;
        }

        /// <summary>The picture's sheet, looking along +x.</summary>
        static Mesh Sheet
        {
            get
            {
                if (_quad != null)
                    return _quad;
                const float z = PachinkoTable.FieldHalf, a = PachinkoTable.FieldLow, b = PachinkoTable.FieldTop;
                var m = new Mesh { name = "pachinko field" };
                m.SetVertices(new[] { new Vector3(0, a, -z), new Vector3(0, a, z), new Vector3(0, b, -z), new Vector3(0, b, z) });
                m.SetNormals(new[] { Vector3.right, Vector3.right, Vector3.right, Vector3.right });
                m.SetUVs(0, new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) });
                m.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0);
                m.RecalculateBounds();
                return _quad = m;
            }
        }

        internal void Setup(PachinkoTable t, int i, Material coat)
        {
            _t = t;
            _i = i;
            _up = new GameObject("cabinet").transform;
            _up.SetParent(transform, false);
            const float w = PachinkoTable.CabW, xb = -0.35f, xf = PachinkoTable.FrontX, h = 2.60f, th = 0.05f, half = PachinkoTable.FieldHalf, low = PachinkoTable.FieldLow, top = PachinkoTable.FieldTop;
            const float iw = w - th * 2f, bx = (float)P.BoardX, mid = (float)(P.BoardX + P.BallR);
            var k = new KitBuilder(_up, default, default, "pachinko cabinet");
            // the sides, cut to one outline, with a brass edge
            var side = KitBuilder.Rounded(new[] { new Vector2(xb, 0f), new Vector2(xf - 0.05f, 0f), new Vector2(xf + 0.015f, 0.60f), new Vector2(xf + 0.015f, h - 0.02f), new Vector2(xf - 0.05f, h), new Vector2(xb, h) }, 0.06f);
            foreach (float s in new[] { -1f, 1f })
            {
                float z = s * (w - th) * 0.5f;
                k.Board(coat, side, th, new Vec3(0, 0, z));
                var edge = new List<Vec3>();
                foreach (var p in side)
                    if (p.x > xb + 0.2f)
                        edge.Add(new Vec3(p.x, Mathf.Max(p.y, 0.012f), z));
                k.Bar(CasinoKit.Brass, edge, 0.032f, 0.032f, false, 10);
                var line = new List<Vec3>();
                foreach (var p in KitBuilder.Rounded(new[] { new Vector2(-0.24f, 0.20f), new Vector2(0.34f, 0.20f), new Vector2(0.34f, 2.44f), new Vector2(-0.24f, 2.44f) }, 0.08f))
                    line.Add(new Vec3(p.x, p.y, s * w * 0.5f));
                k.Bar(CasinoKit.Brass, line, 0.018f, 0.012f, true, 6);
                // beside the field: a lacquered post
                k.Box(coat, new Vec3(0.11f, top - low + 0.10f, iw * 0.5f - half + 0.004f), new Vec3(xf - 0.055f, (top + low) * 0.5f, s * (half + iw * 0.5f) * 0.5f), 0.008f);
                // and the field's upper corner, round
                var c = new List<Vector2> { new Vector2(s * (half + 0.02f), top + 0.02f) };
                for (int a = 0; a <= 10; a++)
                {
                    float g = a * 9f * Mathf.Deg2Rad;
                    c.Add(new Vector2(s * (half - 0.18f + 0.18f * Mathf.Cos(g)), top - 0.18f + 0.18f * Mathf.Sin(g)));
                }
                c.Insert(1, new Vector2(s * (half + 0.02f), top - 0.18f));
                c.Add(new Vector2(s * (half - 0.18f), top + 0.02f));
                k.Board(coat, c, 0.10f, new Vec3(xf - 0.055f, 0, 0), new Vec3(0, 90, 0));
            }
            k.Box(CasinoKit.Walnut, new Vec3(bx - xb - 0.02f, h - 0.02f, iw), new Vec3((bx + xb) * 0.5f - 0.01f, h * 0.5f - 0.01f, 0), 0.01f);
            k.Box(CasinoKit.Lacquer(CasinoKit.Ink), new Vec3(0.012f, top - low + 0.06f, half * 2f + 0.02f), new Vec3(bx - 0.007f, (top + low) * 0.5f, 0), 0.002f);
            // under the field: where the lost balls go
            k.Box(CasinoKit.Walnut, new Vec3(0.04f, 0.32f, iw), new Vec3(xf - 0.022f, 0.59f, 0), 0.006f);
            k.Bar(CasinoKit.Brass, new[] { new Vec3(xf + 0.002f, 0.748f, -half), new Vec3(xf + 0.002f, 0.748f, half) }, 0.016f, 0.016f, false, 8);
            // the head with the sign, bulbs over the field and down its sides
            k.Box(CasinoKit.Walnut, new Vec3(0.12f, h - top + 0.01f, iw), new Vec3(xf - 0.062f, (h + top) * 0.5f, 0), 0.010f);
            k.Window(iw - 0.16f, 0.135f, new Vec3(xf + 0.002f, 2.492f, 0), CasinoKit.BlackGlass, 0.018f);
            var bulbs = new List<Vec3>();
            for (int b = 0; b < 19; b++)
                bulbs.Add(new Vec3(xf - 0.002f, low + 0.16f + b * 0.0855f, half + 0.049f));
            for (int b = 1; b < 13; b++)
                bulbs.Add(new Vec3(xf - 0.002f, 2.392f, half + 0.02f - b * (half * 2f + 0.04f) / 13f));
            for (int b = 18; b >= 0; b--)
                bulbs.Add(new Vec3(xf - 0.002f, low + 0.16f + b * 0.0855f, -half - 0.049f));
            k.Bulbs(bulbs, new Vec3(1, 0, 0), 0.0125f, CasinoKit.Amber);
            // the brass line round the glass
            var frame = new List<Vec3> { new Vec3(xf, 0.75f, half) };
            for (int a = 0; a <= 8; a++)
            {
                float g = a * 11.25f * Mathf.Deg2Rad;
                frame.Add(new Vec3(xf, top - 0.18f + 0.18f * Mathf.Sin(g), half - 0.18f + 0.18f * Mathf.Cos(g)));
            }
            for (int a = 8; a >= 0; a--)
            {
                float g = a * 11.25f * Mathf.Deg2Rad;
                frame.Add(new Vec3(xf, top - 0.18f + 0.18f * Mathf.Sin(g), -(half - 0.18f + 0.18f * Mathf.Cos(g))));
            }
            frame.Add(new Vec3(xf, 0.75f, -half));
            k.Bar(CasinoKit.Brass, frame, 0.022f, 0.022f, false, 10);
            // the rail the balls come up on, at the player's right, and over the top: two steel wires on the field
            var wire = new List<Vec3>();
            foreach (var p in frame)
                wire.Add(new Vec3(bx + 0.008f, p.Y, p.Z * 0.992f));
            k.Bar(CasinoKit.Steel, wire, 0.009f, 0.009f, false, 8);
            k.Bar(CasinoKit.Steel, new[] { new Vec3(bx + 0.004f, 0.70f, -0.424f), new Vec3(bx + 0.004f, 2.10f, -0.424f) }, 0.006f, 0.006f, false, 8);
            // the pins: brass nails from the field to just short of the glass
            foreach (var p in P.Pins())
            {
                k.Rod(Pins, (float)P.PinR * 0.55f, 0.074f, new Vec3(bx + 0.037f, p.Y, p.X), new Vec3(0, 0, 90), 0.001f, 10);
                k.Ball(Heads, (float)P.PinR, new Vec3(bx + 0.074f, p.Y, p.X), 0.9f, 10);
            }
            // the cups: a lit plate in a brass rim, two petals that open; what's written on them is what they pay
            var plate = KitBuilder.Rounded(new[]
            {
                new Vector2(-PachinkoTable.PlateHalf, PachinkoTable.PlateTop), new Vector2(PachinkoTable.PlateHalf, PachinkoTable.PlateTop),
                new Vector2(PachinkoTable.PlateHalf * 0.80f, PachinkoTable.PlateLow + 0.02f), new Vector2(0.012f, PachinkoTable.PlateLow), new Vector2(-0.012f, PachinkoTable.PlateLow), new Vector2(-PachinkoTable.PlateHalf * 0.80f, PachinkoTable.PlateLow + 0.02f),
            }, 0.016f, 4);
            for (int c = 0; c < 3; c++)
            {
                var m = PachinkoTable.Mouth(c);
                _cup[c] = Mats.Glowing(c == 2 ? new Color(0.03f, 0.22f, 0.10f) : new Color(0.42f, 0.13f, 0.03f), Color.black, "pachinko cup");
                k.Board(_cup[c], plate, 0.010f, new Vec3(PachinkoTable.CupX, m.Y, m.X), new Vec3(0, 90, 0));
                var rim = new List<Vec3>();
                foreach (var p in plate)
                    rim.Add(new Vec3(PachinkoTable.CupX + 0.003f, m.Y + p.y, m.X - p.x));
                k.Bar(CasinoKit.Brass, rim, 0.008f, 0.010f, true, 8);
                if (c == 2)
                {
                    foreach (float s in new[] { -1f, 1f })   // (this one doesn't open: two brass cheeks)
                        k.Bar(CasinoKit.Brass, new[] { new Vec3(mid, m.Y + 0.018f, m.X + s * 0.054f), new Vec3(mid, m.Y - 0.05f, m.X + s * 0.050f), new Vec3(mid, m.Y - 0.12f, m.X + s * 0.026f) }, 0.007f, 0.062f, false, 8);
                    continue;
                }
                for (int q = 0; q < 2; q++)
                {
                    float s = q == 0 ? -1f : 1f;
                    var pk = new KitBuilder(_up, new Vec3(mid, m.Y - 0.125f, m.X + s * 0.018f), default, "pachinko petal");
                    pk.Bar(CasinoKit.Lacquer(new Rgba(0.62f, 0.03f, 0.05f)), new[] { new Vec3(0, 0, 0), new Vec3(0, 0.035f, s * 0.026f), new Vec3(0, 0.080f, s * 0.037f), new Vec3(0, 0.120f, s * 0.036f), new Vec3(0, 0.148f, s * 0.030f) }, 0.009f, 0.064f, false, 10);
                    _petal[c * 2 + q] = pk.Done()!.transform;
                }
            }
            k.Box(CasinoKit.Lit(CasinoKit.Amber, 1.6f), new Vec3(0.010f, 0.010f, iw - 0.36f), new Vec3(xf - 0.02f, top - 0.008f, 0), 0.003f);
            k.Done();
            // the lit picture
            var f = new GameObject("pachinko picture");
            f.transform.SetParent(_up, false);
            f.transform.localPosition = new Vector3(bx + 0.001f, 0f, 0f);
            f.AddComponent<MeshFilter>().sharedMesh = Sheet;
            var tex = Resources.Load<Texture2D>("Casino/Pachinko/field");
            _field = Mats.Glowing(new Color(0.22f, 0.22f, 0.22f), Color.white, "pachinko picture");
            _field.SetTexture("_BaseMap", tex);
            _field.SetTexture("_EmissionMap", tex);
            _field.SetFloat("_Smoothness", 0.1f);
            var fr = f.AddComponent<MeshRenderer>();
            fr.sharedMaterial = _field;
            fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // what it says
            for (int c = 0; c < 2; c++)
                Bld.LabelText(_up, "5", new Vec3(PachinkoTable.CupX + 0.009f, P.Tulips[c].Y - 0.072f, P.Tulips[c].X), 40, new Rgba(1f, 0.92f, 0.78f), false, 0.0015, 6, null, 90.0);
            Bld.LabelText(_up, "FEVER", new Vec3(bx + 0.004f, P.Start.Y + 0.088f, P.Start.X), 32, new Rgba(0.55f, 1f, 0.68f), false, 0.0015, 8, null, 90.0);
            Sign = Bld.LabelText(_up, _t.CabSign[i], new Vec3(xf + 0.012f, 2.492f, 0), 24, new Rgba(1f, 0.82f, 0.45f), false, 0.004, 8, null, 90.0);
            new KitBuilder(_up, default, default, "pachinko glass").Box(SlotsView.Pane, new Vec3(0.004f, top - 0.76f, half * 2f - 0.01f), new Vec3(PachinkoTable.GlassX, (top + 0.76f) * 0.5f, 0), 0.001f).Done();
            CasinoKit.GameLight(transform, new Vec3(0.72f, 1.98f, 0), 0.60f, 1.4f);
            // what stands still: the body under the player's desk
            new KitBuilder(transform, default, default, "pachinko stand").Pedestal(new Vec3(0.38f, 0.60f, w - 0.06f), new Vec3(0.585f, 0, 0), coat).Done();
            // a steel ball, and as many more as there are in the air
            _ball = new KitBuilder(_up, default, default, "pachinko ball").Ball(Balls, (float)P.BallR, default, 1f, 24).Done()!;
            _ball.SetActive(false);
            LateUpdate();
        }

        void LateUpdate()
        {
            if (_t == null)
                return;
            float dt = Time.deltaTime;
            // the table counts in its own steps (a far one every few pictures): in between the clock runs on here
            int n = 0;
            foreach (var b in _t.Balls)
            {
                if (b.Cab != _i)
                    continue;
                bool had = _at.TryGetValue(b, out var a);
                double at = !had || a.Seen != b.T ? had ? Math.Max(b.T, a.At) : b.T : a.At + dt, end = PachinkoTable.EndT(b);
                _at[b] = (b.T, at);
                int cup = PachinkoTable.CupOf(b);
                if (cup >= 0 && had && a.At < end && at >= end)
                    _hit[cup] = 0f;
                if (n >= _pool.Count)
                    _pool.Add(Instantiate(_ball, _up).transform);
                var uv = PachinkoTable.Seen(b, at);
                var o = _pool[n++];
                o.localPosition = new Vector3((float)(P.BoardX + P.BallR), uv.Y, -uv.X);
                if (!o.gameObject.activeSelf)
                    o.gameObject.SetActive(true);
            }
            for (int q = n; q < _pool.Count; q++)
                if (_pool[q].gameObject.activeSelf)
                    _pool[q].gameObject.SetActive(false);
            if (_at.Count > n)
            {
                _gone.Clear();
                foreach (var b in _at.Keys)
                    if (!_t.Balls.Contains(b))
                        _gone.Add(b);
                foreach (var b in _gone)
                    _at.Remove(b);
            }
            // a nudge
            double sh = _t.Shake[_i];
            _shake = sh != _shakeSeen ? sh : Math.Max(0.0, _shake - dt);
            _shakeSeen = sh;
            _up.localPosition = new Vector3(0f, 0f, -(float)PachinkoTable.ShakeAt(_shake));
            // FEVER: the cups open, everything glows warmer in a slow swell (Reduce flashing: steadily); TILT: the lights are out
            bool wide = _t.TulipWide[_i];
            _open = Mathf.MoveTowards(_open, wide ? 1f : 0f, dt * 3f);
            bool calm = SmuckoDome.Game.Feel.Flashing.Reduced;
            _fever = Mathf.MoveTowards(_fever, wide ? 1f : 0f, dt * (calm ? 1.2f : 1.5f));
            _dark = Mathf.MoveTowards(_dark, _t.TulipLit[_i] ? 0f : 1f, dt * (calm ? 1.2f : 2.5f));
            float swell = calm ? 0.5f : 0.5f - 0.5f * Mathf.Cos(Time.time * Mathf.PI * 2f * 0.6f);
            float lit = 1f - 0.85f * _dark, ease = Mathf.SmoothStep(0f, 1f, _open);
            for (int q = 0; q < 4; q++)
                _petal[q].localRotation = Quaternion.Euler((q % 2 == 0 ? 1f : -1f) * 24f * ease, 0f, 0f);
            float e = lit * (0.95f + _fever * (0.12f + 0.22f * swell));
            _field.SetColor("_EmissionColor", new Color(e * (1f + 0.35f * _fever), e, e * (1f - 0.15f * _fever)));
            for (int c = 0; c < 3; c++)
            {
                _hit[c] += dt;
                float flash = _hit[c] < 1.4f ? Mathf.SmoothStep(0f, 1f, _hit[c] / 0.12f) * Mathf.SmoothStep(1f, 0f, (_hit[c] - 0.35f) / 1.05f) : 0f;
                float won = _won[c].Step(_hit[c] < 0.2f, dt);   // (balls in a row: one steady glow)
                float p = lit * (0.55f + (c < 2 ? _fever * (0.5f + 0.6f * swell) : _fever * 0.8f) + (calm ? 0.9f * won : 2.6f * flash));
                _cup[c].SetColor("_EmissionColor", (c == 2 ? new Color(0.10f, 0.85f, 0.32f) : new Color(1f, 0.36f, 0.08f)) * p);
            }
        }

        void OnDestroy()
        {
            Destroy(_field);
            foreach (var m in _cup)
                if (m != null)
                    Destroy(m);
        }
    }
}
