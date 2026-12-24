using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using D = SmuckoDome.Core.Casino.DerbyRules;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// What THE SNAIL DERBY looks like (2026-12-23): a little racecourse on a walnut table (turf lanes, white running rails, a starting
    /// gate whose doors lift, a chequered line under a lit arch) and six snails that crawl. Where a snail is comes from the table's curves
    /// (<see cref="DerbyTable.CCurves"/>, <see cref="DerbyTable.CT"/>), read again for every picture. The gate and the line stand at the
    /// snails' noses, so the first nose over the line is the winner. Looks only.
    /// </summary>
    public sealed class DerbyLook : MonoBehaviour
    {
        DerbyTable _t = null!;
        public readonly LookClock Clock = new LookClock();
        readonly SnailMesh[] _sn = new SnailMesh[D.N];
        readonly Transform[] _slime = new Transform[D.N];
        readonly float[] _d = new float[D.N], _tip = new float[D.N], _out = new float[D.N], _amp = new float[D.N];
        Transform? _doors;
        readonly Material[] _lamps = new Material[2];
        float _lampK;
        Light? _flash;
        float _open, _home = 1f;
        double _ct = -1.0;
        bool _racing;
        int _races;

        static float Y => CasinoRoom.TrackH;
        const float LineX = CasinoRoom.TrackX1 - SnailMesh.Nose, GateX = CasinoRoom.TrackX0 - SnailMesh.Nose - 0.05f;
        static readonly Rgba White = new Rgba(0.60f, 0.57f, 0.50f);

        public static DerbyLook? Make(DerbyTable t)
        {
            if (!Bld.Draws)
                return null;
            var g = new GameObject("derby look");
            g.transform.SetParent(t.Root, false);
            var k = g.AddComponent<DerbyLook>();
            k._t = t;
            k.Course();
            k.Gate();
            k.Finish();
            k.Snails();
            return k;
        }

        /// <summary>A console's body, under the kit's desk: its front to the player (-Z).</summary>
        public static void Console(Transform root, Vec3 c)
        {
            var b = new KitBuilder(root, new Vec3(c.X, L.C.Y, c.Z + 0.05f), new Vec3(0, 90, 0), "derby console");
            b.Pedestal(new Vec3(0.26f, 0.84f, DerbyTable.ConW - 0.10f), default, CasinoKit.Lacquer(CasinoKit.BottleGreen));
            b.Done();
        }

        void Course()
        {
            const float w = DerbyTable.LaneW * D.N;
            float xe = CasinoRoom.TrackX0 + 0.6f, xw = CasinoRoom.TrackX1 - 0.6f, ln = xe - xw, xm = (xe + xw) * 0.5f, tz = CasinoRoom.TrackZ;
            var b = new KitBuilder(transform, L.At(new Vec3(xm, 0, tz)), default, "course");
            b.At(default, new Vec3(0, 90, 0));
            b.Pedestal(new Vec3(w + 0.14f, Y - 0.05f, ln - 0.14f), default, CasinoKit.Lacquer(CasinoKit.BottleGreen));
            b.At();
            b.Box(CasinoKit.Walnut, new Vec3(ln, 0.07f, w + 0.30f), new Vec3(0, Y - 0.037f, 0), 0.02f);
            // turf, a lane of each cut, white lines between
            for (int i = 0; i < D.N; i++)
                b.Box(CasinoKit.Felt(i % 2 == 0 ? new Rgba(0.09f, 0.40f, 0.13f) : new Rgba(0.13f, 0.52f, 0.18f)), new Vec3(ln - 0.16f, 0.01f, DerbyTable.LaneW), new Vec3(0, Y + 0.002f, DerbyTable.LaneZ(i) - tz), 0.001f);
            for (int i = 1; i < D.N; i++)
                b.Box(CasinoKit.Lacquer(White), new Vec3(ln - 0.18f, 0.003f, 0.008f), new Vec3(0, Y + 0.0075f, DerbyTable.TrackLoZ() + i * DerbyTable.LaneW - tz), 0.001f);
            for (int q = 1; q < 4; q++)
                b.Box(CasinoKit.Lacquer(White), new Vec3(0.012f, 0.003f, w), new Vec3(Mathf.Lerp(CasinoRoom.TrackX0, CasinoRoom.TrackX1, q * 0.25f) - SnailMesh.Nose - xm, Y + 0.0078f, 0), 0.001f);
            // running rails
            foreach (float s in new[] { -1f, 1f })
            {
                float z = s * (w * 0.5f + 0.055f);
                const float top = 0.115f;
                b.Bar(CasinoKit.Lacquer(White), new[] { new Vec3(-ln * 0.5f + 0.09f, Y - 0.01f, z), new Vec3(-ln * 0.5f + 0.09f, Y + top - 0.03f, z), new Vec3(-ln * 0.5f + 0.12f, Y + top, z),
                    new Vec3(ln * 0.5f - 0.12f, Y + top, z), new Vec3(ln * 0.5f - 0.09f, Y + top - 0.03f, z), new Vec3(ln * 0.5f - 0.09f, Y - 0.01f, z) }, 0.022f, 0.022f, false, 10);
                for (int i = 1; i < 17; i++)
                    b.Rod(CasinoKit.Lacquer(White), 0.0085f, top, new Vec3(-ln * 0.5f + ln * i / 17f, Y + top * 0.5f, z), default, 0.002f, 10);
                b.Bar(CasinoKit.Brass, new[] { new Vec3(-ln * 0.5f + 0.01f, Y - 0.05f, s * (w * 0.5f + 0.152f)), new Vec3(ln * 0.5f - 0.01f, Y - 0.05f, s * (w * 0.5f + 0.152f)) }, 0.016f, 0.022f, false, 8);
            }
            // the distance posts on the far side: brass, an opal globe over each
            for (int q = 1; q < 4; q++)
            {
                float x = Mathf.Lerp(CasinoRoom.TrackX0, CasinoRoom.TrackX1, q * 0.25f) - SnailMesh.Nose - xm, z = w * 0.5f + 0.12f;
                b.Turn(CasinoKit.Brass, new[] { new Vector2(0.045f, 0f), new Vector2(0.045f, 0.015f), new Vector2(0.020f, 0.035f), new Vector2(0.012f, 0.06f), new Vector2(0.012f, 0.50f), new Vector2(0.028f, 0.53f), new Vector2(0.030f, 0.545f), new Vector2(0, 0.545f) },
                    new Vec3(x, Y, z), default, 18);
                b.Ball(CasinoKit.Lit(new Rgba(1f, 0.80f, 0.52f), 1.9f), 0.058f, new Vec3(x, Y + 0.595f, z), 1f, 20);
            }
            b.Done();
        }

        void Gate()
        {
            const float w = DerbyTable.LaneW * D.N, top = 0.46f;
            float tz = CasinoRoom.TrackZ;
            var b = new KitBuilder(transform, L.At(new Vec3(GateX, Y, tz)), default, "gate");
            foreach (float s in new[] { -1f, 1f })
            {
                b.Box(CasinoKit.Walnut, new Vec3(0.09f, top + 0.05f, 0.07f), new Vec3(0, top * 0.5f, s * (w * 0.5f + 0.09f)), 0.012f);
                b.Ball(CasinoKit.Brass, 0.036f, new Vec3(0, top + 0.05f, s * (w * 0.5f + 0.09f)));
            }
            b.Box(CasinoKit.Walnut, new Vec3(0.10f, 0.11f, w + 0.20f), new Vec3(0, top, 0), 0.018f);
            foreach (float y in new[] { top - 0.058f, top + 0.058f })
                b.Bar(CasinoKit.Brass, new[] { new Vec3(-0.05f, y, -w * 0.5f - 0.09f), new Vec3(-0.05f, y, w * 0.5f + 0.09f) }, 0.014f, 0.014f, false, 8);
            // low boards between the stalls (the snails stand behind the doors, towards +x)
            for (int i = 0; i <= D.N; i++)
            {
                b.Box(CasinoKit.Mahogany, new Vec3(0.40f, 0.13f, 0.016f), new Vec3(0.22f, 0.072f, -w * 0.5f + i * DerbyTable.LaneW), 0.005f);
                b.Bar(CasinoKit.Brass, new[] { new Vec3(0.02f, 0.14f, -w * 0.5f + i * DerbyTable.LaneW), new Vec3(0.42f, 0.14f, -w * 0.5f + i * DerbyTable.LaneW) }, 0.013f, 0.013f, false, 8);
            }
            _lamps[0] = Mats.Glowing(new Color(0.5f, 0.03f, 0.03f), Color.black, "gate lamp red");
            _lamps[1] = Mats.Glowing(new Color(0.03f, 0.4f, 0.08f), Color.black, "gate lamp green");
            for (int i = 0; i < D.N; i++)
                for (int k = 0; k < 2; k++)
                    foreach (float f in new[] { -1f, 1f })
                        b.Ball(_lamps[k], 0.021f, new Vec3(f * 0.052f, top, DerbyTable.LaneZ(i) - tz + (k * 2 - 1) * 0.045f), 1f, 14);
            b.Done();
            // the doors: brass bars, all on one hinge under the beam
            var d = new KitBuilder(transform, L.At(new Vec3(GateX, Y + top - 0.06f, tz)), default, "gate doors");
            const float dh = top - 0.09f;
            for (int i = 0; i < D.N; i++)
            {
                float z = DerbyTable.LaneZ(i) - tz;
                for (int k = 0; k < 5; k++)
                    d.Rod(CasinoKit.Brass, 0.0065f, dh, new Vec3(0, -dh * 0.5f, z - 0.112f + k * 0.056f), default, 0.002f, 8);
                foreach (float y in new[] { -0.02f, -dh + 0.02f })
                    d.Rod(CasinoKit.Brass, 0.008f, 0.25f, new Vec3(0, y, z), new Vec3(90, 0, 0), 0.002f, 8);
            }
            d.Done();
            _doors = d.Go!.transform;
        }

        void Finish()
        {
            const float w = DerbyTable.LaneW * D.N, top = 1.02f;
            float tz = CasinoRoom.TrackZ;
            var b = new KitBuilder(transform, L.At(new Vec3(LineX, Y, tz)), default, "finish");
            var ink = CasinoKit.Lacquer(CasinoKit.Ink);
            var white = CasinoKit.Lacquer(White);
            const float q = w / 24f;
            for (int i = 0; i < 24; i++)
                for (int k = 0; k < 3; k++)   // (its near edge, +x, is the line itself)
                    b.Box((i + k) % 2 == 0 ? ink : white, new Vec3(q, 0.004f, q), new Vec3(-q * (k + 0.5f), 0.008f, -w * 0.5f + q * (i + 0.5f)), 0.001f);
            // one stout post on the far side carries it, with a stay: a near one would stand in the finish camera's picture
            var foot = new Vec3(0, 0, w * 0.5f + 0.10f);
            b.Turn(CasinoKit.Brass, new[] { new Vector2(0.075f, 0f), new Vector2(0.075f, 0.022f), new Vector2(0.042f, 0.06f), new Vector2(0.026f, 0.11f), new Vector2(0.026f, top - 0.05f), new Vector2(0.042f, top - 0.02f), new Vector2(0.042f, top + 0.16f), new Vector2(0.026f, top + 0.18f),
                new Vector2(0.022f, top + 0.44f), new Vector2(0.036f, top + 0.47f), new Vector2(0f, top + 0.51f) }, foot, default, 20);
            b.Bar(CasinoKit.Brass, new[] { foot + new Vec3(0, top + 0.42f, 0), new Vec3(0, top + 0.15f, -w * 0.12f) }, 0.018f, 0.018f, false, 8);
            b.Ball(CasinoKit.Brass, 0.045f, new Vec3(0, top + 0.07f, -w * 0.5f - 0.10f));
            // the header: chequers in a brass frame, bulbs under it
            b.Box(CasinoKit.Walnut, new Vec3(0.07f, 0.17f, w + 0.18f), new Vec3(0, top + 0.07f, 0), 0.012f);
            for (int i = 0; i < 24; i++)
                for (int k = 0; k < 2; k++)
                    foreach (float f in new[] { -1f, 1f })
                        b.Box((i + k) % 2 == 0 ? ink : white, new Vec3(0.006f, 0.058f, q * 0.96f), new Vec3(f * 0.036f, top + 0.041f + k * 0.058f, (-w * 0.5f + q * (i + 0.5f)) * 0.98f), 0.001f);
            foreach (float y in new[] { top - 0.012f, top + 0.152f })
                b.Bar(CasinoKit.Brass, new[] { new Vec3(0, y, -w * 0.5f - 0.10f), new Vec3(0, y, w * 0.5f + 0.10f) }, 0.08f, 0.014f, false, 8);
            var bulbs = new List<Vec3>();
            for (int i = 0; i < 13; i++)
                bulbs.Add(new Vec3(0, top - 0.018f, -w * 0.5f + 0.06f + i * (w - 0.12f) / 12f));
            b.Bulbs(bulbs, new Vec3(0, -1, 0), 0.018f, CasinoKit.Amber);
            b.Done();
            CasinoRoom.PointLight(transform, L.At(new Vec3(LineX + 0.15f, Y + top - 0.16f, tz)), new Rgba(1f, 0.82f, 0.58f), 1.2f, 1.5f);
            var g = new GameObject("photo flash");
            g.transform.SetParent(transform, false);
            g.transform.localPosition = DerbyTable.FlashPos().ToUnity();
            _flash = g.AddComponent<Light>();
            _flash.type = LightType.Point;
            _flash.range = 5f;
            _flash.shadows = LightShadows.None;
            _flash.enabled = false;
        }

        void Snails()
        {
            var slime = Mats.Lit(new Color(0.75f, 0.90f, 0.80f, 0.10f), "snail slime");
            slime.SetFloat("_Smoothness", 0.95f);
            for (int i = 0; i < D.N; i++)
            {
                var s = _sn[i] = new SnailMesh(transform, DerbyTable.Cols[i], "snail " + (i + 1));
                _out[i] = 1f;
                // its number, on an ivory badge in the middle of the coil, towards the consoles
                var at = SnailMesh.Badge / SnailMesh.Size;
                var b = new KitBuilder(s.Root, new Vec3(at.x, at.y, -at.z), default, "badge");
                b.Rod(CasinoKit.Brass, 0.051f, 0.012f, new Vec3(0, 0, 0.002f), new Vec3(90, 0, 0), 0.004f, 28);
                b.Rod(CasinoKit.Lacquer(CasinoKit.Ivory), 0.045f, 0.012f, new Vec3(0, 0, 0), new Vec3(90, 0, 0), 0.003f, 28);
                b.Done();
                Bld.LabelText(b.Go!.transform, (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), new Vec3(0, 0, -0.0075f), 48, new Rgba(0.05f, 0.04f, 0.05f), false, 0.00165, 5,
                    new Rgba(0.05f, 0.04f, 0.05f), 180.0, false);
                var q = Mats.Prim(PrimitiveType.Quad);
                q.name = "slime";
                DestroyImmediate(q.GetComponent<Collider>());
                q.transform.SetParent(transform, false);
                q.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                var r = q.GetComponent<Renderer>();
                r.sharedMaterial = slime;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                q.SetActive(false);
                _slime[i] = q.transform;
            }
        }

        /// <summary>The tote board's frame, its face, a string of bulbs and an enamel disc a row (tb looks along its own +Z).</summary>
        public static void Board(Transform tb)
        {
            var b = new KitBuilder(tb, default, default, "tote frame");
            const float w = 7.2f, h = 2.9f;
            b.Box(CasinoKit.Walnut, new Vec3(w + 0.52f, h + 0.52f, 0.09f), new Vec3(0, 0, -0.03f), 0.03f);
            b.Box(LookClock.Satin(new Color(0.012f, 0.028f, 0.018f), 0.15f), new Vec3(w, h, 0.05f), new Vec3(0, 0, 0.03f), 0.006f);
            foreach (var (x, y, wide) in new[] { (w * 0.5f, h * 0.5f, 0.045f), (w * 0.5f + 0.235f, h * 0.5f + 0.235f, 0.035f) })
            {
                var o = KitBuilder.Rounded(new[] { new Vector2(-x, -y), new Vector2(x, -y), new Vector2(x, y), new Vector2(-x, y) }, 0.08f, 4);
                var p = new List<Vec3>();
                foreach (var v in o)
                    p.Add(new Vec3(v.x, v.y, wide > 0.04f ? 0.05f : 0.018f));
                b.Bar(CasinoKit.Brass, p, wide, wide, true, 10);
            }
            var bulbs = new List<Vec3>();
            const float bx = w * 0.5f + 0.12f, by = h * 0.5f + 0.12f;
            for (int i = 0; i <= 18; i++)
                foreach (float s in new[] { -1f, 1f })
                    if (s < 0 || Mathf.Abs(-bx + i * bx / 9f) > 1.9f)   // (the name plate hangs over the top edge's middle)
                        bulbs.Add(new Vec3(-bx + i * bx / 9f, s * by, 0.014f));
            for (int i = 1; i < 8; i++)
                foreach (float s in new[] { -1f, 1f })
                    bulbs.Add(new Vec3(s * bx, -by + i * by / 4f, 0.014f));
            b.Bulbs(bulbs, new Vec3(0, 0, 1), 0.026f, CasinoKit.Amber);
            for (int i = 0; i < D.N; i++)
            {
                var c = DerbyTable.Cols[i];
                var at = new Vec3(-3.32f, 0.66f - i * 0.33f, 0.058f);
                b.Rod(CasinoKit.Brass, 0.112f, 0.016f, at, new Vec3(90, 0, 0), 0.005f, 32);
                b.Rod(Enamel(c), 0.096f, 0.026f, at, new Vec3(90, 0, 0), 0.008f, 32);
            }
            b.Done();
        }

        static readonly Dictionary<Rgba, Material> _enamel = new Dictionary<Rgba, Material>();

        /// <summary>Enamel in a snail's colour that keeps its colour in the dark (it never burns out to white).</summary>
        static Material Enamel(Rgba c)
        {
            if (_enamel.TryGetValue(c, out var m) && m != null)
                return m;
            var deep = new Color(c.R * c.R * 0.9f, c.G * c.G * 0.9f, c.B * c.B * 0.9f);
            return _enamel[c] = Mats.Glowing(deep, deep * 0.55f, "derby enamel");
        }

        // ------------------------------------------------------------------ every picture

        void LateUpdate()
        {
            float dt = Time.deltaTime, since = Clock.Since();
            string ph = _t.Cs.Get("ph", "bets") as string ?? "bets";
            bool on = ph != "bets" && _t.CCurves.Count == D.N && _t.CT >= 0.0;
            if (on)
            {
                double want = _t.CT + since;
                if (!_racing || _races != _t.RacesSeen || Math.Abs(want - _ct) > 1.0)
                    _ct = want;
                else   // (our own even clock, drawn to the table's: its corrections don't show as a jump)
                    _ct += dt + (want - _ct - dt) * (1f - Mathf.Exp(-4f * dt));
                _races = _t.RacesSeen;
                _home = 1f;
            }
            else if (_racing)
                _home = 0f;   // (the next card: back to the gate)
            _racing = on;
            bool back = _home < 1f;
            if (back)
                _home = Mathf.Min(1f, _home + dt / 0.7f);
            _open = Mathf.MoveTowards(_open, on ? 1f : 0f, dt / (on ? 0.22f : 0.8f));
            _doors!.localRotation = Bld.EulerDeg(new Vec3(0, 0, -Mathf.SmoothStep(0f, 1f, _open) * 86f));
            bool calm = SmuckoDome.Game.Feel.Flashing.Reduced;
            _lampK = calm ? Mathf.MoveTowards(_lampK, on ? 1f : 0f, dt / 0.8f) : _open;   // (calm: red to green in one slow fade)
            float full = calm ? 2.4f : 3.2f;
            if (_flash!.enabled = !calm && _t.FlashE > 0.01)
                _flash.intensity = (float)_t.FlashE;
            _lamps[0].SetColor("_EmissionColor", new Color(1f, 0.10f, 0.06f) * Mathf.Lerp(full, 0.05f, _lampK));
            _lamps[1].SetColor("_EmissionColor", new Color(0.12f, 1f, 0.25f) * Mathf.Lerp(0.05f, full, _lampK));
            float track = Mathf.Abs(CasinoRoom.TrackX1 - CasinoRoom.TrackX0);
            for (int i = 0; i < D.N; i++)
            {
                bool rest = false;
                if (on)
                {
                    var c = _t.CCurves[i];
                    float d = (float)D.AtTime(c, _ct);
                    rest = ph == "race" && D.Resting(c, _ct);
                    float go = dt > 1e-5f ? (d - _d[i]) * track / dt : 0f;
                    _amp[i] = Mathf.Lerp(_amp[i], go > 0.01f ? 1f : 0f, 1f - Mathf.Exp(-7f * dt));
                    _d[i] = d;
                }
                else
                {
                    _amp[i] = Mathf.Lerp(_amp[i], 0f, 1f - Mathf.Exp(-7f * dt));
                    if (!back || _home > 0.5f)
                        _d[i] = 0f;
                }
                float k = 1f - Mathf.Exp(-6f * dt);
                _tip[i] = Mathf.Lerp(_tip[i], rest && i % 3 == 0 ? 1f : 0f, k);   // (as the table's SnailRest)
                _out[i] = Mathf.Lerp(_out[i], rest ? 0.12f : 1f, k);
                var s = _sn[i];
                float t = Time.time + i * 1.7f, size = SnailMesh.Size;
                if (back)   // (lifted off the line, set down in its stall)
                    size *= Mathf.SmoothStep(0f, 1f, Mathf.Abs(_home * 2f - 1f));
                s.Root.localScale = Vector3.one * Mathf.Max(0.001f, size);
                var at = DerbyTable.SnailPos(i, _d[i]);
                at.Y += _tip[i] * 0.055f;
                s.Root.localPosition = at.ToUnity();
                s.Root.localRotation = Bld.EulerDeg(new Vec3(_tip[i] * 70f, 0, 0));
                s.Crawl(_d[i] * track, _amp[i], _out[i], t);
                float len = _d[i] * track - 0.10f;
                bool wet = on && len > 0.02f;
                if (_slime[i].gameObject.activeSelf != wet)
                    _slime[i].gameObject.SetActive(wet);
                if (wet)
                {
                    float x0 = CasinoRoom.TrackX0 + 0.10f;
                    _slime[i].localPosition = L.At(new Vec3(x0 - len * 0.5f, Y + 0.0095f, DerbyTable.LaneZ(i))).ToUnity();
                    _slime[i].localScale = new Vector3(len, 0.075f, 1f);
                }
            }
        }
    }
}
