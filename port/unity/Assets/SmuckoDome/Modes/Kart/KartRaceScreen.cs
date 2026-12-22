using System;
using System.Collections.Generic;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using SmuckoDome.Modes.Kart.Items;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart
{
    /// <summary>What the race screen shows besides my place (2026-12-21, the owner: "I want that info": my items, the lap, a small map with every
    /// kart on it; no coins, no words).</summary>
    public sealed class KartScreenModel
    {
        /// <summary>My two weapons ("" = none), their rounds, the kind still turning in the drum (-1 = none), firing now.</summary>
        public readonly string[] Item = { "", "" };
        public readonly int[] Ammo = new int[2];
        public readonly int[] Roll = { -1, -1 };
        public bool Firing;
        /// <summary>The lap I'm on and how many there are (0 = nothing to show).</summary>
        public int Lap, Laps;
        /// <summary>I'm facing the wrong way: turn left (-1) or right (1); 0 = all is well.</summary>
        public int Turn;
        /// <summary>Every kart: where (room space), which way it goes, its color, mine?</summary>
        public readonly List<(Vec2 At, Vec2 Way, Color Color, bool Me)> Karts = new List<(Vec2, Vec2, Color, bool)>();
        public KartTrack? Track;
    }

    /// <summary>The weapons as they look on the kart, one small picture each, taken once.</summary>
    static class KartIcons
    {
        static readonly Dictionary<string, RenderTexture> _all = new Dictionary<string, RenderTexture>();
        const int Px = 256;

        public static Texture? Of(string id)
        {
            if (id == "" || !Build.Draws || !KartWeaponArt.Rows.TryGetValue(id, out var row))
                return null;
            if (_all.TryGetValue(id, out var have) && have != null && have.IsCreated())
                return have;
            var rt = new RenderTexture(Px, Px, 24, RenderTextureFormat.ARGB32) { name = "icon " + id, antiAliasing = 4 };
            rt.Create();
            // (far under the world, out of every other camera's reach)
            var root = new GameObject("icon " + id).transform;
            root.position = new Vector3(0f, -4000f, 0f);
            if (row.Copies == null)
                KartWeaponArt.Make(root, id, 1f);
            else
                foreach (var at in row.Copies)
                    KartWeaponArt.Make(root, id, 0.62f).transform.localPosition = at * 0.62f;
            var b = new Bounds();
            bool first = true;
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                if (first) b = r.bounds; else b.Encapsulate(r.bounds);
                first = false;
            }
            var turn = row.Gun ? Quaternion.Euler(16f, -68f, 0f) : Quaternion.Euler(20f, -32f, 0f);
            var cam = new GameObject("icon camera").AddComponent<Camera>();
            cam.transform.SetParent(root, false);
            cam.transform.SetPositionAndRotation(b.center - turn * Vector3.forward * 8f, turn);
            cam.orthographic = true;
            float half = 0f;
            for (int i = 0; i < 8; i++)
            {
                var v = Quaternion.Inverse(turn) * Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, ((i & 4) >> 1) - 1));
                half = Mathf.Max(half, Mathf.Abs(v.x), Mathf.Abs(v.y));
            }
            cam.orthographicSize = half * 1.04f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 16f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.clear;
            cam.allowHDR = false;
            cam.enabled = false;
            var extra = cam.GetUniversalAdditionalCameraData();
            extra.renderPostProcessing = false;
            extra.renderShadows = false;
            // (its own light: a night track's icons are as bright as a day's)
            var lamp = new GameObject("icon lamp").AddComponent<Light>();
            lamp.transform.SetParent(root, false);
            lamp.transform.position = cam.transform.position + turn * new Vector3(-3f, 4f, 2f);
            lamp.type = LightType.Point;
            lamp.range = 30f;
            lamp.intensity = 60f;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;
            Object.Destroy(root.gameObject);
            return _all[id] = rt;
        }
    }

    static class KartInk
    {
        public static readonly Color Rim = new Color(0.07f, 0.05f, 0.12f), Drop = new Color(0.02f, 0.01f, 0.05f, 0.5f), Cream = new Color(1f, 0.97f, 0.9f);

        public static void Dot(Painter2D p, Vector2 at, float r, Color c)
        {
            p.fillColor = c;
            p.BeginPath();
            p.Arc(at, r, 0f, 360f);
            p.Fill();
        }

        public static void Arc(Painter2D p, Vector2 at, float r, float a, float b, float wide, Color c)
        {
            p.strokeColor = c;
            p.lineWidth = wide;
            p.lineCap = LineCap.Butt;
            p.BeginPath();
            p.Arc(at, r, a, b);
            p.Stroke();
        }
    }

    /// <summary>My two weapons, top left: two chambers of the revolver every kart has on its back. The big one is what LT fires, its rounds
    /// stand round it; the small one behind is next. A chamber's ring has its kind's color; while the drum turns it spins.</summary>
    public sealed class KartSlots : VisualElement
    {
        public const float W = 236f, H = 176f;
        static readonly Vector2 Front = new Vector2(142f, 96f), Next = new Vector2(48f, 52f);
        const float RF = 58f, RN = 34f;
        readonly Image _a = new Image(), _b = new Image();
        KartScreenModel _m = new KartScreenModel();
        readonly string[] _was = { "", "" };
        float _pop, _t;

        public KartSlots()
        {
            name = "kart slots";
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Paint;
            Place(_b, Next, RN * 0.86f);
            Place(_a, Front, RF * 0.88f);
        }

        void Place(Image i, Vector2 at, float r)
        {
            i.pickingMode = PickingMode.Ignore;
            i.scaleMode = ScaleMode.ScaleToFit;
            i.style.position = Position.Absolute;
            i.style.left = at.x - r;
            i.style.top = at.y - r;
            i.style.width = i.style.height = r * 2f;
            Add(i);
        }

        public void Set(KartScreenModel m, float dt)
        {
            _m = m;
            _t += dt;
            if (m.Item[0] != _was[0] && m.Item[0] != "")
                _pop = 1f;
            for (int i = 0; i < 2; i++)
                if (m.Item[i] != _was[i])
                {
                    var img = i == 0 ? _a : _b;
                    img.image = KartIcons.Of(m.Item[i]);
                    UiShow(img, img.image != null);
                    _was[i] = m.Item[i];
                }
            _pop = Mathf.Max(0f, _pop - dt * 3.4f);
            _a.style.scale = new Scale(Vector3.one * (1f + 0.5f * _pop * _pop + (m.Firing ? 0.06f * Mathf.Sin(_t * 60f) : 0f)));
            _b.style.opacity = 0.9f;
            MarkDirtyRepaint();
        }

        static void UiShow(VisualElement e, bool on) => e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;

        static Color Kind(string id) => KartRace.ItemOf(id) is { } d ? KartWeaponArt.Of(d.Class) : new Color(0.45f, 0.42f, 0.55f);

        void Paint(MeshGenerationContext c)
        {
            var p = c.painter2D;
            Chamber(p, Next, RN, 1);
            Chamber(p, Front, RF, 0);
        }

        void Chamber(Painter2D p, Vector2 at, float r, int k)
        {
            string id = _m.Item[k];
            bool turning = id == "" && _m.Roll[k] >= 0;
            var ring = turning ? KartWeaponArt.Of((KartClass)_m.Roll[k]) : id != "" ? Kind(id) : new Color(0.45f, 0.42f, 0.55f, 0.55f);
            KartInk.Dot(p, at + new Vector2(3f, 5f), r + 5f, KartInk.Drop);
            KartInk.Dot(p, at, r + 4f, KartInk.Rim);
            KartInk.Dot(p, at, r - 5f, new Color(0.13f, 0.11f, 0.2f, id == "" && !turning ? 0.55f : 0.9f));
            KartInk.Arc(p, at, r - 1.5f, 0f, 360f, 6f, id == "" && !turning ? ring : Color.Lerp(ring, KartInk.Rim, 0.35f));
            if (turning)
                for (int i = 0; i < 3; i++)
                    KartInk.Arc(p, at, r - 1.5f, _t * 620f + i * 120f, _t * 620f + i * 120f + 62f, 6f, Color.Lerp(ring, Color.white, 0.35f));
            else if (id != "")
                KartInk.Arc(p, at, r - 1.5f, 205f, 275f, 6f, Color.Lerp(ring, Color.white, 0.45f));   // (a shine)
            if (k == 0 && id != "")
                Rounds(p, at, r, _m.Ammo[0], ring);
        }

        /// <summary>The rounds left, as cartridges round the lower side (from ten up: a belt that shortens).</summary>
        static void Rounds(Painter2D p, Vector2 at, float r, int n, Color c)
        {
            if (n <= 1)
                return;
            var brass = new Color(1f, 0.78f, 0.24f);
            if (n > 9)
            {
                float a = Mathf.Lerp(8f, 150f, Mathf.Clamp01(n / 60f));
                KartInk.Arc(p, at, r + 11f, 90f - a * 0.5f - 3f, 90f + a * 0.5f + 3f, 13f, KartInk.Rim);
                for (float q = -a * 0.5f; q < a * 0.5f; q += 7f)
                    KartInk.Arc(p, at, r + 11f, 90f + q, 90f + q + 4.6f, 8f, brass);
                return;
            }
            for (int i = 0; i < n; i++)
            {
                float a = (90f + (i - (n - 1) * 0.5f) * 21f) * Mathf.Deg2Rad;
                var o = at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (r + 12f);
                KartInk.Dot(p, o, 9.5f, KartInk.Rim);
                KartInk.Dot(p, o, 6.4f, brass);
                KartInk.Dot(p, o, 2.4f, new Color(0.55f, 0.36f, 0.08f));
            }
            _ = c;
        }
    }

    /// <summary>The lap, bottom left: a chequered flag and 1/3 in the race's lettering; the last lap's is red.</summary>
    public sealed class KartLap : VisualElement
    {
        public const float W = 260f, H = 84f;
        int _lap, _laps;
        float _punch;

        public KartLap()
        {
            name = "kart lap";
            pickingMode = PickingMode.Ignore;
            style.transformOrigin = new TransformOrigin(Length.Percent(20), Length.Percent(80), 0);
            generateVisualContent += Paint;
        }

        public void Set(int lap, int laps, float dt)
        {
            if (lap != _lap || laps != _laps)
            {
                if (_lap > 0 && lap > _lap)
                    _punch = 1f;
                (_lap, _laps) = (lap, laps);
                MarkDirtyRepaint();
            }
            _punch = Mathf.Max(0f, _punch - dt * 2.4f);
            style.scale = new Scale(Vector3.one * (1f + 0.35f * _punch * _punch));
        }

        void Paint(MeshGenerationContext c)
        {
            if (_laps <= 0)
                return;
            var p = c.painter2D;
            // the flag, on its stick, flying a little
            Vector2 At(float u, float v) => new Vector2(24f + u * 46f + v * -4f, 20f + v * 32f + Mathf.Sin(u * 4.4f) * 3.4f);
            p.lineCap = LineCap.Round;
            p.strokeColor = KartInk.Rim;
            p.lineWidth = 11f;
            p.BeginPath(); p.MoveTo(new Vector2(24f, 16f)); p.LineTo(new Vector2(15f, 72f)); p.Stroke();
            void Quad(float u0, float v0, float u1, float v1, Color col, float grow)
            {
                p.fillColor = col;
                p.BeginPath();
                p.MoveTo(At(u0, v0) + new Vector2(-grow, -grow)); p.LineTo(At((u0 + u1) * 0.5f, v0) + new Vector2(0, -grow)); p.LineTo(At(u1, v0) + new Vector2(grow, -grow));
                p.LineTo(At(u1, v1) + new Vector2(grow, grow)); p.LineTo(At((u0 + u1) * 0.5f, v1) + new Vector2(0, grow)); p.LineTo(At(u0, v1) + new Vector2(-grow, grow));
                p.ClosePath();
                p.Fill();
            }
            Quad(0f, 0f, 1f, 1f, KartInk.Rim, 4f);
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 3; j++)
                    Quad(i / 4f, j / 3f, (i + 1) / 4f, (j + 1) / 3f, (i + j) % 2 == 0 ? KartInk.Cream : new Color(0.16f, 0.13f, 0.22f), 0f);
            p.strokeColor = new Color(0.85f, 0.62f, 0.28f);
            p.lineWidth = 5f;
            p.BeginPath(); p.MoveTo(new Vector2(24f, 16f)); p.LineTo(new Vector2(15f, 72f)); p.Stroke();
            bool last = _lap >= _laps;
            string a = _lap.ToString(), b = "/" + _laps;
            RaceLetters.Draw(p, a, new Vector2(86f, 18f), 46f, last ? new Color(1f, 0.3f, 0.2f) : new Color(1f, 0.8f, 0.16f), null, 24f);
            RaceLetters.Draw(p, b, new Vector2(86f + RaceLetters.Width(a, 46f) + 9f, 32f), 32f, KartInk.Cream, null, 22f);
        }
    }

    /// <summary>The wrong way: a big arrow that turns round, the shorter way, pulsing. No words.</summary>
    public sealed class KartWaySign : VisualElement
    {
        public const float W = 170f, H = 150f;
        int _turn = 1;
        float _t;

        public KartWaySign()
        {
            name = "kart way sign";
            style.opacity = 0.82f;
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Paint;
        }

        public void Set(int turn, float dt)
        {
            if (turn != 0 && turn != _turn)
            {
                _turn = turn;
                MarkDirtyRepaint();
            }
            _t += dt;
            style.scale = new Scale(Vector3.one * (1f + 0.08f * Mathf.Sin(_t * 7f)));
        }

        void Paint(MeshGenerationContext c)
        {
            var p = c.painter2D;
            // (drawn turning right: up on the left, over, down on the right with the head there; mirrored for left)
            Vector2 P(float x, float y) => new Vector2(W * 0.5f + (x - W * 0.5f) * _turn, y);
            void Arrow(float wide, float grow, Color col, Vector2 off)
            {
                p.strokeColor = col;
                p.lineWidth = wide;
                p.lineCap = LineCap.Round;
                p.lineJoin = LineJoin.Round;
                p.BeginPath();
                p.MoveTo(P(50f, 122f) + off);
                p.LineTo(P(50f, 66f) + off);
                p.BezierCurveTo(P(50f, 22f) + off, P(114f, 22f) + off, P(114f, 66f) + off);
                p.LineTo(P(114f, 78f) + off);
                p.Stroke();
                p.fillColor = col;
                p.lineWidth = grow * 2f;
                p.BeginPath();
                p.MoveTo(P(82f, 78f) + off);
                p.LineTo(P(146f, 78f) + off);
                p.LineTo(P(114f, 122f) + off);
                p.ClosePath();
                p.Fill();
                if (grow > 0f)
                    p.Stroke();
            }
            Arrow(40f, 9f, KartInk.Drop, new Vector2(4f, 6f));
            Arrow(40f, 9f, KartInk.Rim, Vector2.zero);
            Arrow(24f, 0f, new Color(1f, 0.3f, 0.2f), Vector2.zero);
        }
    }

    /// <summary>The map, on the right: the track's own line (from its waypoints: a new track has one for nothing), its shortcuts thin, the start
    /// line, and every kart in its color, pointing the way it goes. Mine is the big one with the white rim.</summary>
    public sealed class KartMap : VisualElement
    {
        public const float W = 226f, H = 226f;
        const float Pad = 20f;
        KartTrack? _track;
        readonly VisualElement _dots = new VisualElement { pickingMode = PickingMode.Ignore };
        KartScreenModel _m = new KartScreenModel();
        readonly List<Vector2> _line = new List<Vector2>();
        readonly List<List<Vector2>> _cuts = new List<List<Vector2>>();
        float _k = 1f, _wide = 11f;
        Vector2 _off;
        Vec2 _up = new Vec2(0, -1);

        public KartMap()
        {
            name = "kart map";
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Paint;
            _dots.style.position = Position.Absolute;
            _dots.style.left = _dots.style.top = _dots.style.right = _dots.style.bottom = 0;
            _dots.generateVisualContent += Dots;
            Add(_dots);
        }

        public void Set(KartScreenModel m)
        {
            _m = m;
            if (m.Track != _track)
            {
                _track = m.Track;
                Fit();
                MarkDirtyRepaint();
            }
            _dots.MarkDirtyRepaint();
        }

        /// <summary>Room space on the map: the start straight goes up.</summary>
        Vector2 Raw(Vec2 p) => new Vector2(p.X * -_up.Y + p.Y * _up.X, -(p.X * _up.X + p.Y * _up.Y));
        public Vector2 On(Vec2 p) => Raw(p) * _k + _off;

        void Fit()
        {
            _line.Clear();
            _cuts.Clear();
            var t = _track;
            if (t == null)
                return;
            var d = t.AtLap(6.0) - t.AtLap(0.0);
            _up = d.LengthSquared() > 0.01f ? Vec2.Normalize(d) : new Vec2(0, -1);
            _k = 1f;
            _off = Vector2.zero;
            Vector2 lo = Vector2.one * 1e9f, hi = -lo;
            void Grow(Vector2 q) { lo = Vector2.Min(lo, q); hi = Vector2.Max(hi, q); }
            for (double s = 0.0; s < t.LapLen; s += 2.5)
                Grow(Raw(t.AtLap(s)));
            foreach (var sc in t.Shortcuts)
                foreach (var q in sc.Pts)
                    Grow(Raw(q));
            var size = hi - lo;
            _k = Mathf.Min((W - Pad * 2f) / Mathf.Max(1f, size.x), (H - Pad * 2f) / Mathf.Max(1f, size.y));
            _off = new Vector2(W - Pad, H * 0.5f) - new Vector2(hi.x, (lo.y + hi.y) * 0.5f) * _k;   // (against the right edge)
            _wide = Mathf.Clamp((float)t.W * _k * 1.15f, 8f, 13f);
            // (its corners rounded, as one drives them)
            for (double s = 0.0; s < t.LapLen; s += 2.5)
            {
                var sum = Vector2.zero;
                for (int i = -2; i <= 2; i++)
                    sum += On(t.AtLap(((s + i * 2.0) % t.LapLen + t.LapLen) % t.LapLen));
                _line.Add(sum / 5f);
            }
            // (straight bits as one stroke: every joint of a thick line can leave a hair of a seam)
            for (int i = _line.Count - 2; i > 1; i--)
            {
                Vector2 u = _line[i] - _line[i - 1], v = _line[i + 1] - _line[i];
                if (Vector2.Angle(u, v) < 1.5f && u.magnitude + v.magnitude < 60f)
                    _line.RemoveAt(i);
            }
            foreach (var sc in t.Shortcuts)
                _cuts.Add(sc.Pts.ConvertAll(On));
        }

        void Paint(MeshGenerationContext c)
        {
            if (_line.Count < 3)
                return;
            var p = c.painter2D;
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;
            void Road(List<Vector2> l, bool closed, float wide, Color col, Vector2 off)
            {
                p.strokeColor = col;
                p.lineWidth = wide;
                p.BeginPath();
                p.MoveTo(l[0] + off);
                for (int i = 1; i < l.Count; i++)
                    p.LineTo(l[i] + off);
                if (closed)
                    p.ClosePath();
                p.Stroke();
            }
            foreach (var l in _cuts)
            {
                Road(l, false, _wide * 0.62f + 4f, new Color(0.07f, 0.05f, 0.12f, 0.55f), Vector2.zero);
                Road(l, false, _wide * 0.42f, new Color(1f, 0.97f, 0.9f, 0.5f), Vector2.zero);
            }
            Road(_line, true, _wide + 7f, new Color(0.02f, 0.01f, 0.05f, 0.35f), new Vector2(2f, 4f));
            Road(_line, true, _wide + 6f, new Color(0.07f, 0.05f, 0.12f, 0.85f), Vector2.zero);
            Road(_line, true, _wide, new Color(1f, 0.97f, 0.9f, 0.92f), Vector2.zero);
            // the start line
            Vector2 a = _line[0], w = (_line[1] - _line[_line.Count - 1]).normalized, n = new Vector2(-w.y, w.x);
            float half = _wide * 0.5f + 1f, cell = half * 2f / 4f;
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 2; j++)
                {
                    var o = a + n * (-half + cell * i) + w * (cell * (j - 1));
                    p.fillColor = (i + j) % 2 == 0 ? KartInk.Rim : Color.white;
                    p.BeginPath();
                    p.MoveTo(o); p.LineTo(o + n * cell); p.LineTo(o + n * cell + w * cell); p.LineTo(o + w * cell);
                    p.ClosePath();
                    p.Fill();
                }
        }

        void Dots(MeshGenerationContext c)
        {
            if (_line.Count < 3)
                return;
            var p = c.painter2D;
            foreach (bool mine in new[] { false, true })   // (mine over all of them)
            foreach (var k in _m.Karts)
            {
                if (k.Me != mine)
                    continue;
                var at = On(k.At);
                at = new Vector2(Mathf.Clamp(at.x, 8f, W - 8f), Mathf.Clamp(at.y, 8f, H - 8f));
                float r = k.Me ? 10.5f : 7f;
                var way = Raw(k.Way);
                way = way.sqrMagnitude > 1e-4f ? way.normalized : new Vector2(0, -1);
                Mark(p, at + new Vector2(1.5f, 2.5f), way, r + 3f, KartInk.Drop);
                Mark(p, at, way, r + (k.Me ? 4.5f : 3f), KartInk.Rim);
                if (k.Me)
                    Mark(p, at, way, r + 1.8f, Color.white);
                Mark(p, at, way, k.Me ? r - 0.8f : r, k.Color);
            }
        }

        /// <summary>A drop with its point ahead.</summary>
        static void Mark(Painter2D p, Vector2 at, Vector2 way, float r, Color c)
        {
            float a = Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg;
            p.fillColor = c;
            p.BeginPath();
            p.MoveTo(at + way * (r * 1.62f));
            p.Arc(at, r, a + 52f, a + 308f);
            p.ClosePath();
            p.Fill();
        }
    }
}
