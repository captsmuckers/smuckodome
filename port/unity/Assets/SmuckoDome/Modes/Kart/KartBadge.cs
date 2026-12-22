using System;
using System.Collections.Generic;
using System.Globalization;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace SmuckoDome.Modes.Kart
{
    /// <summary>What the kart race shows on the glass, all of it (2026-12-21, the owner: no boards over the kart, no title and no clock at
    /// the top): my place, my laps as lamps; the seconds left once someone is home; the track's name while the grid waits.</summary>
    public sealed class KartHudModel
    {
        /// <summary>1.., 0 = nothing to show; laps done and in all; home.</summary>
        public int Place, Done, Laps;
        public bool Home;
        /// <summary>Whole seconds left to get home, -1 = no hurry.</summary>
        public int Left = -1;
        /// <summary>The track's name now ("" = no) and how far it is in (0..1) and out (0..1).</summary>
        public string Track = "";
        public float In, Out;
        public Color Accent = Color.white;
    }

    /// <summary>Chunky, leaning race lettering, drawn as fat round strokes: a drop shadow, a dark rim, the color, a shine. The letters are the
    /// street signs' (Resources/Signs/lettering.txt); the figures are here. 100 high, y down.</summary>
    public static class RaceLetters
    {
        public sealed class Glyph
        {
            public float Wide;
            /// <summary>Per stroke: its points; a curve comes as three (Kind 'C').</summary>
            public readonly List<List<(char Kind, Vector2 P)>> Strokes = new List<List<(char, Vector2)>>();
        }

        static Dictionary<char, Glyph>? _all;
        const string Figures = @"0	66	M32,0 C8,0 3,20 3,50 C3,80 8,100 32,100 C56,100 61,80 61,50 C61,20 56,0 32,0 Z
1	42	M6,20 L30,0 L30,100
2	62	M4,24 C6,-8 58,-8 58,26 C58,50 4,72 4,100 L60,100
3	64	M6,12 C18,-8 56,-4 56,24 C56,42 40,48 28,48 C44,48 60,54 60,74 C60,106 16,108 4,84
4	68	M48,100 L48,0 L4,68 L64,68
5	64	M56,0 L14,0 L9,46 C24,34 60,38 60,70 C60,106 16,106 4,86
6	66	M54,10 C38,-8 4,-2 4,56 C4,84 12,100 32,100 C52,100 60,86 60,71 C60,54 50,43 33,43 C16,43 7,54 4,68
7	60	M4,0 L58,0 C38,30 26,60 24,100
8	66	M32,47 C12,47 6,36 6,24 C6,8 18,0 32,0 C46,0 58,8 58,24 C58,36 52,47 32,47 C12,47 3,59 3,74 C3,92 16,100 32,100 C48,100 61,92 61,74 C61,59 52,47 32,47
9	66	M12,90 C28,108 62,102 62,44 C62,16 54,0 34,0 C14,0 6,14 6,29 C6,46 16,57 33,57 C50,57 59,46 62,32";

        static Dictionary<char, Glyph> All
        {
            get
            {
                if (_all != null)
                    return _all;
                _all = new Dictionary<char, Glyph> { [' '] = new Glyph { Wide = 40f } };
                Read(Resources.Load<TextAsset>("Signs/lettering")?.text ?? "");
                Read(Figures);
                return _all;
            }
        }

        static void Read(string text)
        {
            foreach (var line in text.Split('\n'))
            {
                var p = line.TrimEnd('\r').Split('\t');
                if (p.Length < 3 || p[0].Length != 1)
                    continue;
                var g = new Glyph { Wide = F(p[1]) };
                foreach (var stroke in p[2].Split('|'))
                {
                    var o = new List<(char, Vector2)>();
                    char kind = 'M';
                    foreach (var w in stroke.Split(' '))
                    {
                        if (w == "Z")
                        {
                            o.Add(('L', o[0].Item2));
                            continue;
                        }
                        string xy = w;
                        if (w.Length > 0 && char.IsLetter(w[0]))
                        {
                            kind = w[0];
                            xy = w.Substring(1);
                        }
                        var c = xy.Split(',');
                        if (c.Length == 2)
                            o.Add((kind, new Vector2(F(c[0]), F(c[1]))));
                    }
                    g.Strokes.Add(o);
                }
                _all![p[0][0]] = g;
            }
        }

        /// <summary>(tests) can it be written?</summary>
        public static bool Has(char c) => All.ContainsKey(char.ToUpperInvariant(c));

        static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

        const float Gap = 15f, Lean = 0.2f;

        /// <summary>How wide text is, h high.</summary>
        public static float Width(string text, float h)
        {
            float w = 0f;
            foreach (char c in text)
                w += (All.TryGetValue(char.ToUpperInvariant(c), out var g) ? g.Wide : 40f) + Gap;
            return Mathf.Max(0f, w - Gap) * h / 100f;
        }

        /// <summary>text with its top left corner at `at`, h high, in this color; rim: the dark edge's width against the stroke's.</summary>
        public static void Draw(Painter2D p, string text, Vector2 at, float h, Color c, Color? drop = null, float fat = 21f, float rim = 15f)
        {
            float k = h / 100f;
            var ink = new Color(0.07f, 0.05f, 0.12f, 1f);
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            foreach (var (off, wide, col) in new[]
            {
                (new Vector2(7f, 9f), fat + rim, drop ?? new Color(0.02f, 0.01f, 0.05f, 0.55f)), (Vector2.zero, fat + rim, ink),
                (Vector2.zero, fat, c), (new Vector2(-2.5f, -4f), fat * 0.2f, Color.Lerp(c, Color.white, 0.75f)),
            })
            {
                p.lineWidth = wide * k;
                p.strokeColor = col;
                float x = 0f;
                foreach (char ch in text)
                {
                    if (!All.TryGetValue(char.ToUpperInvariant(ch), out var g))
                        g = All[' '];
                    Vector2 P(Vector2 q) => at + (new Vector2(q.x + x + (100f - q.y) * Lean, q.y) + off) * k;
                    foreach (var s in g.Strokes)
                    {
                        p.BeginPath();
                        for (int i = 0; i < s.Count; i++)
                            if (s[i].Kind == 'M')
                                p.MoveTo(P(s[i].P));
                            else if (s[i].Kind == 'C' && i + 2 < s.Count)
                            {
                                p.BezierCurveTo(P(s[i].P), P(s[i + 1].P), P(s[i + 2].P));
                                i += 2;
                            }
                            else
                                p.LineTo(P(s[i].P));
                        p.Stroke();
                    }
                    x += g.Wide + Gap;
                }
            }
        }
    }

    /// <summary>The badge in the corner: my place, big, with a punch when it changes; a lamp for every lap (lit: done; blinking: the one I'm
    /// on); over them the seconds left, once that matters. No panel, no words.</summary>
    public sealed class KartBadge : VisualElement
    {
        public const float W = 250f, H = 190f;
        KartHudModel _m = new KartHudModel();
        float _punch;
        bool _blink;

        public KartBadge()
        {
            name = "kart badge";
            pickingMode = PickingMode.Ignore;
            style.transformOrigin = new TransformOrigin(Length.Percent(80), Length.Percent(75), 0);
            generateVisualContent += Paint;
        }

        /// <summary>(tests) what it shows.</summary>
        public KartHudModel Shown => _m;

        static Color Of(int place) => place switch
        {
            1 => new Color(1f, 0.8f, 0.16f), 2 => new Color(0.86f, 0.91f, 0.98f), 3 => new Color(0.97f, 0.6f, 0.32f), _ => new Color(1f, 0.97f, 0.9f),
        };

        public void Set(KartHudModel m, float dt)
        {
            bool blink = Mathf.Repeat(Time.unscaledTime, 0.9f) < 0.5f;
            bool changed = m.Place != _m.Place;
            if (changed && _m.Place > 0)
                _punch = 1f;
            if (changed || blink != _blink || m.Left != _m.Left || m.Done != _m.Done || m.Laps != _m.Laps || m.Home != _m.Home)
                MarkDirtyRepaint();
            _blink = blink;
            _m = m;
            _punch = Mathf.Max(0f, _punch - dt * 2.8f);
            float k = 1f + 0.42f * _punch * _punch;
            style.scale = new Scale(new Vector3(k, k, 1f));
            style.rotate = new Rotate(-7f * _punch * _punch);
        }

        void Paint(MeshGenerationContext ctx)
        {
            if (_m.Place <= 0)
                return;
            var p = ctx.painter2D;
            string ord = KartRace.Ord(_m.Place), n = ord.Substring(0, ord.Length - 2), suf = ord.Substring(ord.Length - 2);
            const float Big = 92f, Small = 42f;
            float sw = RaceLetters.Width(suf, Small), nw = RaceLetters.Width(n, Big), right = W - 26f, top = H - 142f;
            var c = Of(_m.Place);
            RaceLetters.Draw(p, suf, new Vector2(right - sw, top + 2f), Small, c, null, 19f, 13f);
            RaceLetters.Draw(p, n, new Vector2(right - sw - 16f - nw, top), Big, c, null, 24f);
            // the laps
            for (int i = 0; i < _m.Laps; i++)
            {
                var at = new Vector2(right - 6f - (_m.Laps - 1 - i) * 33f, H - 24f);
                bool done = i < _m.Done, now = i == _m.Done && !_m.Home, last = i == _m.Laps - 1;
                Dot(p, at + new Vector2(2f, 3f), 15f, new Color(0.02f, 0.01f, 0.05f, 0.5f));
                Dot(p, at, 14.5f, new Color(0.07f, 0.05f, 0.12f));
                var lit = now && last ? new Color(1f, 0.25f, 0.16f) : now ? new Color(1f, 0.78f, 0.12f) : new Color(0.25f, 0.95f, 0.4f);
                Dot(p, at, 10.5f, done || (now && _blink) ? lit : now ? lit * new Color(0.45f, 0.45f, 0.45f) : new Color(0.25f, 0.23f, 0.32f));
                if (done || (now && _blink))
                    Dot(p, at + new Vector2(-2.5f, -3f), 3f, Color.Lerp(lit, Color.white, 0.7f));
            }
            if (_m.Left >= 0)
            {
                string s = _m.Left.ToString(CultureInfo.InvariantCulture);
                RaceLetters.Draw(p, s, new Vector2(right - RaceLetters.Width(s, 36f) - 6f, 8f), 36f, _m.Left <= 10 ? new Color(1f, 0.3f, 0.2f) : new Color(1f, 0.97f, 0.9f), null, 24f);
            }
        }

        static void Dot(Painter2D p, Vector2 at, float r, Color c)
        {
            p.fillColor = c;
            p.BeginPath();
            p.Arc(at, r, 0f, 360f);
            p.Fill();
        }
    }

    /// <summary>The track's name across the grid: it rushes in, stands there while the lights are dark, and is gone before the green.</summary>
    public sealed class KartTitle : VisualElement
    {
        string _text = "";
        Color _accent;

        public KartTitle()
        {
            name = "kart title";
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Paint;
        }

        public string Shown => _text;

        public void Set(KartHudModel m)
        {
            if (_text != m.Track || _accent != m.Accent)
            {
                (_text, _accent) = (m.Track, m.Accent);
                MarkDirtyRepaint();
            }
            float i = 1f - m.In, slide = -1500f * i * i * i + 1500f * m.Out * m.Out * m.Out;
            style.translate = new Translate(slide, 0f);
            style.opacity = Mathf.Clamp01(m.In * 3f) * Mathf.Clamp01((1f - m.Out) * 3f);
        }

        void Paint(MeshGenerationContext ctx)
        {
            if (_text == "")
                return;
            var p = ctx.painter2D;
            float w = contentRect.width, h = 86f, tw = RaceLetters.Width(_text, h);
            if (tw > w * 0.86f)
            {
                h *= w * 0.86f / tw;
                tw = w * 0.86f;
            }
            float x = (w - tw) * 0.5f, y = 24f;
            // two rows of a chequered flag, running out to a point, under the name
            const float Sq = 13f;
            int n = Mathf.CeilToInt(tw / Sq) + 5;
            for (int i = 0; i < n; i++)
                for (int j = 0; j < 2; j++)
                {
                    float k = Mathf.Clamp01((n - i) / 9f), sx = x - 24f + i * Sq, sy = y + h + 22f + j * Sq;
                    p.fillColor = (i + j) % 2 == 0 ? new Color(0.07f, 0.05f, 0.12f, k) : new Color(1f, 0.97f, 0.9f, k);
                    p.BeginPath();
                    p.MoveTo(new Vector2(sx + 4f, sy));
                    p.LineTo(new Vector2(sx + Sq + 4f, sy));
                    p.LineTo(new Vector2(sx + Sq, sy + Sq));
                    p.LineTo(new Vector2(sx, sy + Sq));
                    p.ClosePath();
                    p.Fill();
                }
            RaceLetters.Draw(p, _text, new Vector2(x, y), h, new Color(1f, 0.97f, 0.9f), _accent, 23f);
        }
    }
}
