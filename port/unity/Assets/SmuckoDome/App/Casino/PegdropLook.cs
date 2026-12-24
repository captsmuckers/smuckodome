using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using P = SmuckoDome.Core.Casino.PegdropRules;
using Bld = SmuckoDome.Game.World.Build;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// What THE PEG DROP looks like (2026-12-23): a lacquered board with brass rays behind glass, brass pegs with a rose lens each that
    /// lights when a ball strikes it, steel balls with a band in their buyer's colour, the drop marker on its brass rail. Everything
    /// stands where <see cref="P"/> has it. Looks only: the table (<see cref="PegdropTable"/>) decides where a ball is, this draws it
    /// between the path's points (30 a second) and between the table's ticks.
    /// </summary>
    public sealed class PegdropLook : MonoBehaviour
    {
        const float Front = PegdropTable.Depth * 0.5f + 0.05f;   // the glass (board space z)
        const float HeadLo = 8.83f;                              // the header's lower edge: a ball waits behind it
        const float Hop = 0.75f;                                 // how far above the entry it waits
        const double HitAt = P.SimDt - P.Sample * P.SimDt;       // a hit's time on the drawn path (its first point is the 4th step)

        PegdropTable _t = null!;
        Vec3 _c;
        public readonly LookClock Clock = new LookClock();

        sealed class Shown
        {
            public GameObject Go = null!;
            public Renderer Band = null!;
            public PegdropTable.Ball? Of;
            public int Hits;
            public bool Down;
        }

        readonly List<Shown> _balls = new List<Shown>();
        GameObject? _ballProto;
        readonly Dictionary<Rgba, Material> _bands = new Dictionary<Rgba, Material>();

        sealed class Flash
        {
            public GameObject Go = null!;
            public Material Mat = null!;
            public float T = 9f;
        }

        readonly List<Flash> _flashes = new List<Flash>();
        int _nextFlash;
        readonly Material[] _slotLamps = new Material[7];
        readonly float[] _slotT = new float[7];
        readonly CalmLamp[] _slotLit = new CalmLamp[7];
        Transform? _carriage, _ghost;
        Renderer? _ghostBand;
        float _carX = float.NaN;

        static readonly Rgba Rose = new Rgba(1f, 0.30f, 0.38f), Violet = new Rgba(0.115f, 0.042f, 0.25f), Deep = new Rgba(0.036f, 0.048f, 0.21f);
        static readonly Rgba Gold = new Rgba(1f, 0.72f, 0.20f), Green = new Rgba(0.25f, 0.95f, 0.45f), Dim = new Rgba(0.55f, 0.55f, 0.65f);

        /// <summary>Builds the board, the glass, the pegs, the header and the marker under the table's root. Null where nothing draws.</summary>
        public static PegdropLook? Make(PegdropTable t)
        {
            if (!Bld.Draws)
                return null;
            var g = new GameObject("pegdrop look");
            g.transform.SetParent(t.Root, false);
            var k = g.AddComponent<PegdropLook>();
            k._t = t;
            k._c = L.At(new Vec3(CasinoRoom.Peg.X, 0, PegdropTable.BoardZ()));
            k.Board();
            k.Pegs();
            k.Slots();
            k.Marker();
            k.BallProto();
            return k;
        }

        /// <summary>The stand's body, under the kit's desk.</summary>
        public static void Stand(Transform root, Vec3 c)
        {
            var b = new KitBuilder(root, new Vec3(c.X, L.C.Y, c.Z - 0.03f), new Vec3(0, -90, 0), "pegdrop stand");
            b.Pedestal(new Vec3(0.24f, 0.86f, PegdropTable.StandW - 0.10f), default, CasinoKit.Lacquer(CasinoKit.Midnight));
            b.Done();
        }

        static Rgba SlotCol(int k) => P.Pays[k] >= 10 ? Gold : P.Pays[k] > 0 ? Green : Dim;

        void Board()
        {
            const float w = (float)P.W, h = (float)P.H, d = PegdropTable.Depth, top = h + 0.72f;
            var b = new KitBuilder(transform, _c, default, "board");
            // the back: rays in two lacquers from behind the best slot, a thin brass line between them
            const float zb = -d * 0.5f - 0.02f, y0 = 0.75f;
            const int rays = 18;
            b.Box(CasinoKit.Walnut, new Vec3(w + 0.3f, top, 0.05f), new Vec3(0, top * 0.5f, zb - 0.055f), 0.004f);
            // (more rays upwards, where the board is long: even steps along the board's edge, not even angles)
            var cuts = new List<Vector2>();
            float side = top - y0, run = side * 2f + w;
            for (int i = 0; i <= rays; i++)
            {
                float u = run * i / rays;
                cuts.Add(u < side ? new Vector2(w * 0.5f, y0 + u) : u < side + w ? new Vector2(w * 0.5f - (u - side), top) : new Vector2(-w * 0.5f, top - (u - side - w)));
            }
            var foot = new Vector2(0, y0);
            for (int i = 0; i < rays; i++)
            {
                var o = new List<Vector2> { foot, cuts[i] };
                foreach (var corner in new[] { new Vector2(w * 0.5f, top), new Vector2(-w * 0.5f, top) })
                    if (Mathf.Approximately(cuts[i].x, corner.x) != Mathf.Approximately(cuts[i + 1].x, corner.x) && Mathf.Approximately(cuts[i].y, top) != Mathf.Approximately(cuts[i + 1].y, top)
                        && (cuts[i] - corner).magnitude < run / rays && (cuts[i + 1] - corner).magnitude < run / rays)
                        o.Add(corner);
                o.Add(cuts[i + 1]);
                b.Board(LookClock.Satin((i % 2 == 0 ? Deep : Violet).ToUnity()), o, 0.02f, new Vec3(0, 0, zb - 0.02f));
                if (i > 0)
                    b.Bar(CasinoKit.Brass, new[] { new Vec3(foot.x, foot.y, zb - 0.008f), new Vec3(cuts[i].x, cuts[i].y, zb - 0.008f) }, 0.024f, 0.012f, false, 6);
            }
            b.Box(LookClock.Satin(Deep.ToUnity()), new Vec3(w, y0, 0.02f), new Vec3(0, y0 * 0.5f, zb - 0.02f), 0.002f);

            // the two uprights: their insides are the walls the balls bounce off (board u = 0 and W)
            foreach (float s in new[] { -1f, 1f })
            {
                float x = s * (w * 0.5f + 0.085f);
                b.Box(CasinoKit.Walnut, new Vec3(0.17f, top + 0.05f, d + 0.24f), new Vec3(x, (top + 0.05f) * 0.5f, 0), 0.018f);
                b.Panel(CasinoKit.Lacquer(CasinoKit.Midnight), 0.11f, h - 0.7f, new Vec3(x, h * 0.5f + 0.1f, d * 0.5f + 0.12f));
                b.Box(CasinoKit.OldBrass, new Vec3(0.20f, 0.16f, d + 0.27f), new Vec3(x, 0.08f, 0), 0.012f);
                b.Bar(CasinoKit.Brass, new[] { new Vec3(s * (w * 0.5f + 0.006f), 0.16f, Front + 0.02f), new Vec3(s * (w * 0.5f + 0.006f), HeadLo, Front + 0.02f) }, 0.03f, 0.03f, false, 10);
                b.Box(CasinoKit.Lit(new Rgba(1f, 0.55f, 0.26f), 1.5f), new Vec3(0.010f, HeadLo - 1.5f, 0.022f), new Vec3(s * (w * 0.5f - 0.004f), (HeadLo + 1.3f) * 0.5f, Front - 0.075f), 0.003f);
                var bulbs = new List<Vec3>();
                for (int i = 0; i < 15; i++)
                    bulbs.Add(new Vec3(x, 0.65f + i * 0.555f, d * 0.5f + 0.142f));
                b.Bulbs(bulbs, new Vec3(0, 0, 1), 0.026f, CasinoKit.Amber);
            }
            // the header the balls come out of, the sill
            b.Box(CasinoKit.Walnut, new Vec3(w + 0.34f, top - HeadLo, 0.05f), new Vec3(0, (top + HeadLo) * 0.5f, Front + 0.035f), 0.014f);
            b.Box(CasinoKit.Walnut, new Vec3(w + 0.40f, 0.09f, d + 0.34f), new Vec3(0, top + 0.045f, 0.01f), 0.02f);
            foreach (float y in new[] { HeadLo + 0.012f, top - 0.03f })
                b.Bar(CasinoKit.Brass, new[] { new Vec3(-w * 0.5f - 0.17f, y, Front + 0.064f), new Vec3(w * 0.5f + 0.17f, y, Front + 0.064f) }, 0.030f, 0.030f, false, 10);
            b.Box(CasinoKit.Lit(CasinoKit.Amber, 2.0f), new Vec3(w - 0.06f, 0.012f, 0.02f), new Vec3(0, HeadLo + 0.03f, Front - 0.02f), 0.003f);
            b.Box(CasinoKit.OldBrass, new Vec3(w, 0.05f, 0.03f), new Vec3(0, 0.025f, Front), 0.006f);
            // the glass
            b.Box(LookClock.Satin(new Color(0.75f, 0.85f, 0.95f, 0.035f), 0.55f), new Vec3(w, HeadLo - 0.05f, 0.012f), new Vec3(0, (HeadLo + 0.05f) * 0.5f, Front), 0.002f);
            b.Done();
            CasinoSigns.Plate(_t.Root, "pegs", "PEG DROP", 'c', _c + new Vec3(0, h + 0.5f, Front + 0.10f), 0.95f, 0f);
        }

        static Vec3 At(Vec2 uv, float z) => new Vec3(uv.X - (float)P.W * 0.5f, uv.Y, z);

        void Pegs()
        {
            const float r = (float)P.PegR, d = PegdropTable.Depth;
            var b = new KitBuilder(transform, _c, default, "pegs");
            var lens = Mats.Glowing(new Color(0.42f, 0.075f, 0.11f), Rose.ToUnity() * 0.16f, "peg lens");   // (dim: a struck one must stand out)
            foreach (var p in P.Pegs())
            {
                // a turned brass pin from the back to the glass, a collar at its foot, a lens in its end
                b.Turn(CasinoKit.Brass, new[]
                {
                    new Vector2(r + 0.045f, 0f), new Vector2(r + 0.045f, 0.018f), new Vector2(r + 0.02f, 0.035f), new Vector2(r, 0.04f),
                    new Vector2(r, d - 0.035f), new Vector2(r - 0.010f, d - 0.018f), new Vector2(r - 0.026f, d - 0.014f), new Vector2(r - 0.034f, d - 0.026f),
                }, At(p, -d * 0.5f), new Vec3(90, 0, 0), 22);
                b.Turn(lens, Dome(r - 0.034f, 0.026f), At(p, d * 0.5f - 0.028f), new Vec3(90, 0, 0), 18);
            }
            b.Done();
            // a struck peg's light: a few that go to whichever peg was struck (Reduce flashing: none)
            for (int i = 0; i < 14; i++)
            {
                var m = Mats.Glowing(Rose.ToUnity(), Color.black, "peg flash");
                var f = new KitBuilder(transform, _c, default, "peg flash");
                f.Turn(m, Dome(r - 0.030f, 0.034f), new Vec3(0, 0, 0), new Vec3(90, 0, 0), 18);
                f.Turn(m, new[] { new Vector2(r + 0.004f, 0f), new Vector2(r + 0.004f, 0.012f) }, new Vec3(0, 0, -0.045f), new Vec3(90, 0, 0), 22);   // (a ring round the pin)
                f.Done();
                f.Go!.SetActive(false);
                _flashes.Add(new Flash { Go = f.Go, Mat = m });
            }
        }

        static Vector2[] Dome(float r, float h)
        {
            var o = new Vector2[6];
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI * 0.5f / 5f;
                o[i] = new Vector2(Mathf.Max(0f, Mathf.Cos(a)) * r, Mathf.Sin(a) * h);
            }
            return o;
        }

        void Slots()
        {
            const float w = (float)P.W, d = PegdropTable.Depth, sw = w / 7f, sh = (float)P.SlotH, dr = (float)P.DivR;
            var b = new KitBuilder(transform, _c, default, "slots");
            for (int k = 0; k < 7; k++)
            {
                float x = -w * 0.5f + (k + 0.5f) * sw;
                var col = SlotCol(k);
                b.Box(CasinoKit.Felt(P.Pays[k] >= 10 ? new Rgba(0.75f, 0.48f, 0.08f) : P.Pays[k] > 0 ? CasinoKit.FeltGreen : new Rgba(0.10f, 0.10f, 0.13f)),
                    new Vec3(sw - dr * 2f, 0.02f, d), new Vec3(x, -0.003f, 0), 0.002f);
                // each slot's own lamp, along the back: it brightens when a ball has come to rest under it
                _slotLamps[k] = Mats.Glowing(col.ToUnity(), col.ToUnity() * 0.7f, "peg slot lamp");
                b.Box(_slotLamps[k], new Vec3(sw - 0.22f, 0.030f, 0.02f), new Vec3(x, sh - 0.10f, -d * 0.5f), 0.008f);
                b.Panel(CasinoKit.Lacquer(new Rgba(col.R * 0.22f, col.G * 0.22f, col.B * 0.22f)), sw - 0.16f, sh - 0.26f, new Vec3(x, (sh - 0.20f) * 0.5f + 0.04f, -d * 0.5f - 0.004f));
                // what it pays: on a small enamel plate on the glass (the ball is twice as high: it shows round it)
                var plate = new[] { new Vector2(-0.27f, -0.115f), new Vector2(0.27f, -0.115f), new Vector2(0.27f, 0.115f), new Vector2(-0.27f, 0.115f) };
                b.Board(CasinoKit.Brass, KitBuilder.Rounded(plate, 0.07f), 0.014f, new Vec3(x, sh + 0.25f, Front + 0.012f));
                for (int i = 0; i < 4; i++)
                    plate[i] *= new Vector2(0.94f, 0.87f);
                b.Board(CasinoKit.Lacquer(CasinoKit.Ink), KitBuilder.Rounded(plate, 0.06f), 0.014f, new Vec3(x, sh + 0.25f, Front + 0.016f));
                Bld.LabelText(transform, P.Pays[k] + "x", _c + new Vec3(x, sh + 0.25f, Front + 0.026f), 48, col.Lightened(0.25), false, 0.0046, 0, null, 0.0, false);
            }
            for (int k = 1; k < 7; k++)   // the dividers: walnut with a round brass top, as thick as the rules' (a ball rolls off the round)
            {
                float x = -w * 0.5f + k * sw;
                b.Box(CasinoKit.Mahogany, new Vec3(dr * 2f - 0.006f, sh, d), new Vec3(x, sh * 0.5f, 0), 0.003f);
                b.Rod(CasinoKit.Brass, dr, d, new Vec3(x, sh, 0), new Vec3(90, 0, 0), 0.006f, 20);
                b.Box(CasinoKit.Brass, new Vec3(dr * 2f + 0.004f, sh, 0.014f), new Vec3(x, sh * 0.5f, d * 0.5f), 0.004f);
            }
            b.Done();
        }

        void Marker()
        {
            const float w = (float)P.W;
            float zc = PegdropTable.Depth * 0.5f + 0.25f;
            var rail = new KitBuilder(transform, _c, default, "drop rail");
            rail.Rod(CasinoKit.Brass, 0.022f, w - 0.1f, new Vec3(0, 8.96f, zc), new Vec3(0, 0, 90), 0.006f, 16);
            foreach (float x in new[] { -w * 0.5f + 0.1f, 0f, w * 0.5f - 0.1f })
                rail.Rod(CasinoKit.OldBrass, 0.016f, zc - Front - 0.05f, new Vec3(x, 8.96f, (zc + Front + 0.05f) * 0.5f), new Vec3(90, 0, 0), 0.004f, 12);
            rail.Done();
            // the carriage: a saddle on the rail, two claws, a pointer; my ball in it while I'm at the stand
            var c = new KitBuilder(transform, _c, default, "drop carriage");
            c.Box(CasinoKit.Brass, new Vec3(0.24f, 0.085f, 0.085f), new Vec3(0, 8.96f, zc), 0.02f);
            foreach (float s in new[] { -1f, 1f })
                c.Bar(CasinoKit.Brass, new[] { new Vec3(s * 0.09f, 8.93f, zc), new Vec3(s * 0.20f, 8.80f, zc), new Vec3(s * 0.225f, 8.62f, zc), new Vec3(s * 0.17f, 8.47f, zc) }, 0.026f, 0.034f, false, 10);
            c.Board(CasinoKit.Lit(CasinoKit.Amber, 1.8f), new[] { new Vector2(-0.10f, 0f), new Vector2(0.10f, 0f), new Vector2(0f, -0.15f) }, 0.02f, new Vec3(0, 8.36f, zc));
            c.Done();
            _carriage = c.Go!.transform;
        }

        void BallProto()
        {
            const float r = (float)P.BallR;
            var b = new KitBuilder(transform, default, default, "ball");
            b.Ball(Steel, r, default, 1f, 40);
            b.Done();
            // the band: enamel let into the steel, round the ball so that its rolling shows
            var ring = new KitBuilder(b.Go!.transform, default, new Vec3(0, 0, 0), "band");
            ring.Turn(BandMat(CasinoKit.Oxblood), new[] { new Vector2(r * 0.985f, -0.062f), new Vector2(r * 1.004f, -0.030f), new Vector2(r * 1.006f, 0f), new Vector2(r * 1.004f, 0.030f), new Vector2(r * 0.985f, 0.062f) },
                default, new Vec3(24, 0, 0), 40);
            ring.Done();
            _ballProto = b.Go;
            _ballProto!.SetActive(false);
            var g = Instantiate(_ballProto, _carriage!, false);
            g.name = "my drop";
            g.transform.localPosition = new Vec3(0, (float)(P.EntryV + 0.15), PegdropTable.Depth * 0.5f + 0.25f).ToUnity();
            g.transform.localScale = Vector3.one * (0.19f / r);
            _ghost = g.transform;
            _ghostBand = g.transform.Find("band").GetComponentInChildren<Renderer>();
        }

        static Material? _steel;
        static Material Steel
        {
            get
            {
                if (_steel != null)
                    return _steel;
                _steel = new Material(CasinoKit.Surface("steel", new Rgba(0.86f, 0.88f, 0.92f), 0.6f)) { name = "ball steel" };
                _steel.SetFloat("_Smoothness", 0.93f);
                return _steel;
            }
        }

        Material BandMat(Rgba c)
        {
            if (_bands.TryGetValue(c, out var m) && m != null)
                return m;
            m = Mats.Glowing(c.ToUnity(), c.ToUnity() * 0.35f, "ball band");
            m.SetFloat("_Smoothness", 0.85f);
            return _bands[c] = m;
        }

        Rgba ColOf(int pid) => _t.Casino.PlayerOf(pid) is PlayerBody b ? b.Color : new Rgba(0.45f, 0.15f, 0.8f);

        // ------------------------------------------------------------------ where a ball is

        static Vec2 Fall(Vec2 a, Vec2 b, double u, double span)
        {
            var p = Vec2.Lerp(a, b, (float)u);
            if (Math.Min(a.Y, b.Y) > P.BallR + 0.01)
                p.Y += (float)(0.5 * P.G * span * span * u * (1.0 - u));   // (between two points it falls in a curve)
            return p;
        }

        /// <summary>Where a ball is t s after it was dropped, as BallAt, but with the bounce where it was: between two points of the path a
        /// strike bends it at the strike's own moment, the ball touching the peg.</summary>
        public static Vec2 Fine(List<Vec2> path, List<float> hits, double t)
        {
            var at = Between(path, hits, t);
            // (never inside a peg: where strikes follow each other closely the straight way between two points cut its edge)
            var p = P.Pegs()[Nearest(at)];
            var off = at - p;
            float len = off.Length();
            const float touch = (float)(P.BallR + P.PegR);
            return len < touch && len > 1e-3f ? p + off * (touch / len) : at;
        }

        static Vec2 Between(List<Vec2> path, List<float> hits, double t)
        {
            const double S = P.Sample * P.SimDt;
            int n = path.Count;
            if (n == 0)
                return PegdropTable.BallAt(path, t);
            if (t < P.DropT)
            {
                double up = 1.0 - Math.Max(0.0, t) / P.DropT;
                return path[0] + new Vec2(0, (float)(Hop * up * up));   // (out of the header, still at the entry)
            }
            double x = t - P.DropT;
            int i = (int)(x / S);
            if (i >= n - 1)
                return path[n - 1];
            double u = x / S - i;
            var a = path[i];
            var b = path[i + 1];
            foreach (float ht in hits)
            {
                double h = ht + HitAt - i * S;
                if (h <= 0.0)
                    continue;
                if (h >= S)
                    break;
                // where it struck: on from the points before, onto the peg's edge
                Vec2 at;
                if (i > 0)
                {
                    var v = (a - path[i - 1]) / (float)S;
                    at = a + v * (float)h - new Vec2(0, (float)(0.5 * P.G * h * (h + S)));
                }
                else
                    at = Vec2.Lerp(a, b, (float)(h / S));
                int k = Nearest(at);
                var p = P.Pegs()[k];
                var off = at - p;
                float len = off.Length();
                if (len < 1e-3f || Math.Abs(len - (P.BallR + P.PegR)) > 0.09)
                    return Fall(a, b, u, S);   // (two strikes in a row: the path's own line)
                at = p + off * (float)((P.BallR + P.PegR) / len);
                double s = u * S;
                return s < h ? Fall(a, at, s / h, h) : Fall(at, b, (s - h) / (S - h), S - h);
            }
            return Fall(a, b, u, S);
        }

        static int Nearest(Vec2 at)
        {
            var pl = P.Pegs();
            int k = 0;
            float d = 1e9f;
            for (int i = 0; i < pl.Count; i++)
            {
                float e = Vec2.DistanceSquared(pl[i], at);
                if (e < d)
                {
                    d = e;
                    k = i;
                }
            }
            return k;
        }

        // ------------------------------------------------------------------ every picture

        void LateUpdate()
        {
            double since = Clock.Since();
            foreach (var s in _balls)
                if (s.Of != null && !_t.Balls.Contains(s.Of))
                {
                    s.Of = null;
                    s.Go.SetActive(false);
                }
            foreach (var b in _t.Balls)
                Draw(b, b.T + since);
            bool calm = SmuckoDome.Game.Feel.Flashing.Reduced;
            foreach (var f in _flashes)
            {
                if (!f.Go.activeSelf)
                    continue;
                f.T += Time.deltaTime;
                float q = calm ? 0f : Mathf.Clamp01(1f - f.T / 0.55f);
                f.Mat.SetColor("_EmissionColor", Rose.ToUnity() * (q * q * 7f));
                if (q <= 0f)
                    f.Go.SetActive(false);
            }
            for (int k = 0; k < 7; k++)
            {
                _slotT[k] = Mathf.Max(0f, _slotT[k] - Time.deltaTime);
                float soft = _slotLit[k].Step(_slotT[k] > 0f, Time.deltaTime), e = calm ? soft : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_slotT[k] / 0.9f));
                _slotLamps[k].SetColor("_EmissionColor", SlotCol(k).ToUnity() * Mathf.Lerp(0.7f, P.Pays[k] > 0 ? (calm ? 2.6f : 7f) : calm ? 1.2f : 1.6f, e));
            }
            Carriage();
        }

        void Draw(PegdropTable.Ball b, double t)
        {
            var s = _balls.Find(x => x.Of == b) ?? _balls.Find(x => x.Of == null);
            if (s == null)
            {
                var g = Instantiate(_ballProto!, transform, false);
                s = new Shown { Go = g, Band = g.transform.Find("band").GetComponentInChildren<Renderer>() };
                _balls.Add(s);
            }
            if (s.Of != b)
            {
                s.Of = b;
                s.Down = false;
                s.Hits = 0;
                while (s.Hits < b.Hits.Count && t - P.DropT > b.Hits[s.Hits] + HitAt + 0.1)
                    s.Hits++;   // (joined while it was falling)
                s.Band.sharedMaterial = BandMat(ColOf(b.Pid));
                s.Go.SetActive(true);
            }
            var uv = Fine(b.Path, b.Hits, t);
            while (s.Hits < b.Hits.Count && t - P.DropT >= b.Hits[s.Hits] + HitAt)
                Strike(Fine(b.Path, b.Hits, P.DropT + b.Hits[s.Hits++] + HitAt));
            double over = t - PegdropTable.RideT(b);
            if (over >= 0.0 && !s.Down)
            {
                s.Down = true;
                _slotT[Mathf.Clamp(b.Slot, 0, 6)] = 1.6f;
            }
            var at = PegdropTable.BoardPoint(uv, b.Lane);
            if (over > 0.6)
                at.Y -= (float)Math.Min(1.0, Math.Pow((over - 0.6) / 0.6, 2) * 0.75);   // (down through the slot's floor)
            float roll = b.Path.Count > 0 ? -(uv.X - b.Path[0].X) / (float)P.BallR : 0f;
            s.Go.transform.localPosition = at.ToUnity();
            s.Go.transform.localRotation = Bld.EulerDeg(new Vec3(0, 0, roll * Mathf.Rad2Deg));
        }

        void Strike(Vec2 at)
        {
            if (SmuckoDome.Game.Feel.Flashing.Reduced)
                return;
            var p = P.Pegs()[Nearest(at)];
            var f = _flashes[_nextFlash++ % _flashes.Count];
            f.T = 0f;
            f.Go.transform.localPosition = (_c + At(p, PegdropTable.Depth * 0.5f - 0.026f)).ToUnity();
            f.Go.SetActive(true);
        }

        void Carriage()
        {
            if (_carriage == null)
                return;
            float want = (float)P.PosU[Mathf.Clamp(_t.Ppos, 0, P.PosU.Length - 1)] - (float)P.W * 0.5f;
            _carX = float.IsNaN(_carX) ? want : Mathf.Lerp(want, _carX, Mathf.Exp(-9f * Time.deltaTime));
            _carriage.localPosition = (_c + new Vec3(_carX, 0, 0)).ToUnity();
            if (_ghost!.gameObject.activeSelf != _t.MarkerOn)
            {
                _ghost.gameObject.SetActive(_t.MarkerOn);
                _ghostBand!.sharedMaterial = BandMat(ColOf(_t.Casino.Game.Net.MyId));
            }
        }
    }
}
