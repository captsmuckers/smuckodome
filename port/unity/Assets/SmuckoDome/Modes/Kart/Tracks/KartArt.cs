using System;
using System.Collections.Generic;
using SmuckoDome.Game.World;
using UnityEngine;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// Flat artwork painted in code (port-only): the start gate's banner and the speedway's sponsor boards, flags and screens.
    /// Shapes and stripes, no words, no real brands (the owner's word: designed boards, not big text). A picture is a function
    /// from a point (x 0..aspect, y 0..1 up) to a colour, drawn from soft-edged shapes; each is painted once per run.
    /// </summary>
    public static class KartArt
    {
        /// <summary>One picture being painted at one point: shapes go over what's there.</summary>
        public struct Pen
        {
            public float X, Y, Aspect, Soft;
            public Color C;

            /// <summary>Colour c where d (a distance to the shape's edge, inside negative) is below 0.</summary>
            public void Fill(float d, Color c) => C = Color.Lerp(C, c, Mathf.Clamp01(0.5f - d / Soft));
            public float Disc(float x, float y, float r) => Mathf.Sqrt((X - x) * (X - x) + (Y - y) * (Y - y)) - r;
            public float Box(float x, float y, float hw, float hh, float round = 0f)
            {
                float dx = Mathf.Abs(X - x) - hw + round, dy = Mathf.Abs(Y - y) - hh + round;
                return Mathf.Sqrt(Mathf.Max(dx, 0f) * Mathf.Max(dx, 0f) + Mathf.Max(dy, 0f) * Mathf.Max(dy, 0f)) + Mathf.Min(Mathf.Max(dx, dy), 0f) - round;
            }
            /// <summary>A line from a to b, w thick.</summary>
            public float Line(float ax, float ay, float bx, float by, float w)
            {
                float vx = bx - ax, vy = by - ay, t = Mathf.Clamp01(((X - ax) * vx + (Y - ay) * vy) / (vx * vx + vy * vy));
                float dx = X - ax - vx * t, dy = Y - ay - vy * t;
                return Mathf.Sqrt(dx * dx + dy * dy) - w * 0.5f;
            }
            /// <summary>A polygon (x, y, x, y...), three corners to six. (A picture asks this some million times: nothing here leaves garbage.)</summary>
            public float Poly(float x0, float y0, float x1, float y1, float x2, float y2) => Shape(stackalloc[] { x0, y0, x1, y1, x2, y2 });
            public float Poly(float x0, float y0, float x1, float y1, float x2, float y2, float x3, float y3) => Shape(stackalloc[] { x0, y0, x1, y1, x2, y2, x3, y3 });
            public float Poly(float x0, float y0, float x1, float y1, float x2, float y2, float x3, float y3, float x4, float y4) => Shape(stackalloc[] { x0, y0, x1, y1, x2, y2, x3, y3, x4, y4 });
            public float Poly(float x0, float y0, float x1, float y1, float x2, float y2, float x3, float y3, float x4, float y4, float x5, float y5) => Shape(stackalloc[] { x0, y0, x1, y1, x2, y2, x3, y3, x4, y4, x5, y5 });

            float Shape(ReadOnlySpan<float> p)
            {
                float d = float.MaxValue;   // (squared: one root at the end)
                bool inside = false;
                int n = p.Length / 2;
                for (int i = 0, j = n - 1; i < n; j = i++)
                {
                    float ax = p[j * 2], ay = p[j * 2 + 1], bx = p[i * 2], by = p[i * 2 + 1];
                    float vx = bx - ax, vy = by - ay, t = Mathf.Clamp01(((X - ax) * vx + (Y - ay) * vy) / (vx * vx + vy * vy));
                    float dx = X - ax - vx * t, dy = Y - ay - vy * t, dd = dx * dx + dy * dy;
                    if (dd < d)
                        d = dd;
                    if ((ay > Y) != (by > Y) && X < (bx - ax) * (Y - ay) / (by - ay) + ax)
                        inside = !inside;
                }
                d = Mathf.Sqrt(d);
                return inside ? -d : d;
            }
            public float Star(float x, float y, float r, int points = 5, float inner = 0.45f, float turn = 0f)
            {
                // (well outside its points, or well inside its notches, only that matters: further off than any soft edge)
                float far = Mathf.Sqrt((X - x) * (X - x) + (Y - y) * (Y - y)), out_ = far - Mathf.Max(r, r * inner), in_ = Mathf.Min(r, r * inner) * Mathf.Cos(Mathf.PI / points) - far;
                if (out_ > Soft * 2f)
                    return out_;
                if (in_ > Soft * 2f)
                    return -in_;
                var way = Ways(points, turn);
                Span<float> p = stackalloc float[points * 4];
                for (int i = 0; i < points * 2; i++)
                {
                    float q = i % 2 == 0 ? r : r * inner;
                    p[i * 2] = x + way[i * 2] * q;
                    p[i * 2 + 1] = y + way[i * 2 + 1] * q;
                }
                return Shape(p);
            }
            /// <summary>Which way a star's corners lie: the same for every point of a picture.</summary>
            static float[] Ways(int points, float turn)
            {
                if (_ways != null && _waysOf == (points, turn))
                    return _ways;
                var w = new float[points * 4];
                for (int i = 0; i < points * 2; i++)
                {
                    float a = Mathf.PI * i / points + turn + Mathf.PI * 0.5f;
                    w[i * 2] = Mathf.Cos(a);
                    w[i * 2 + 1] = Mathf.Sin(a);
                }
                _waysOf = (points, turn);
                return _ways = w;
            }
            [ThreadStatic] static float[]? _ways;
            [ThreadStatic] static (int, float) _waysOf;
            /// <summary>The chequered flag, cells of size s from (x0, y0).</summary>
            public Color Chequer(float s, float x0, float y0, Color a, Color b)
                => ((Mathf.FloorToInt((X - x0) / s) + Mathf.FloorToInt((Y - y0) / s)) & 1) == 0 ? a : b;
        }

        public delegate void Painter(ref Pen p);

        static readonly float[] Sides = { -1f, 1f }, Arms = { -0.6f, 0.6f };

        static readonly Dictionary<string, Material> _mats = new Dictionary<string, Material>();

        static KartArt() => Pics.Dropped += _mats.Clear;

        /// <summary>The picture called key, painted if it hasn't been (w x h pixels).</summary>
        public static Texture2D Picture(string key, int w, int h, Painter paint)
        {
            if (Pics.Find("art " + key) is { } had)
                return had;
            var sheet = new Pics.Sheet<Color32>(w * h, px =>
            {
                Pics.Rows(h, y =>
                {
                    for (int x = 0; x < w; x++)
                    {
                        var p = new Pen { X = (x + 0.5f) / h, Y = (y + 0.5f) / h, Aspect = (float)w / h, Soft = 1.4f / h, C = Color.white };
                        paint(ref p);
                        px[y * w + x] = p.C;
                    }
                });
            });
            return Pics.Of("art " + key, sheet, () => new Texture2D(w, h, TextureFormat.RGBA32, true) { anisoLevel = 6, wrapMode = TextureWrapMode.Clamp });
        }

        /// <summary>A board's material: the picture, lit like the rest of the scene.</summary>
        public static Material Board(string key, Texture2D pic)
        {
            if (_mats.TryGetValue(key, out var m) && m != null)
                return m;
            m = Mats.Lit(Color.white, "art " + key);
            m.SetTexture("_BaseMap", pic);
            return _mats[key] = m;
        }

        public static readonly Color Ink = new Color(0.07f, 0.07f, 0.1f), Paper = new Color(0.95f, 0.95f, 0.92f), Racing = new Color(0.85f, 0.1f, 0.12f), Gold = new Color(1f, 0.75f, 0.12f);

        /// <summary>The start gate's banner (5.75 : 1): chequers running out from a crest in the track's two colours, the track's
        /// emblem on it.</summary>
        public static Texture2D Banner(string track, Color a, Color b) => Picture("banner " + track, 920, 160, (ref Pen p) =>
        {
            float mid = p.Aspect * 0.5f, dx = Mathf.Abs(p.X - mid), lean = (p.Y - 0.5f) * 0.6f;
            p.C = new Color(a.r * 0.6f, a.g * 0.6f, a.b * 0.6f, 1f);
            p.Fill(1.15f + lean - dx, p.Chequer(0.25f, mid, 0f, Ink, Paper));
            p.Fill(Mathf.Abs(dx - 1.1f - lean) - 0.07f, b);
            p.Fill(0.45f - Mathf.Abs(p.Y - 0.5f), Ink);
            Crest(ref p, track, mid, 0.5f, 0.47f, a, b);
        });

        /// <summary>The crest cut out, to stick on things.</summary>
        public static Material Sticker(string track, Color a, Color b)
        {
            string key = "sticker " + track;
            if (_mats.TryGetValue(key, out var m) && m != null)
                return m;
            m = Mats.UnlitCutout(Color.white, key);
            m.SetTexture("_BaseMap", CrestPic(track, a, b));
            return _mats[key] = m;
        }

        /// <summary>The crest alone, nothing round it.</summary>
        public static Texture2D CrestPic(string track, Color a, Color b) => Picture("crest " + track, 256, 256, (ref Pen p) =>
        {
            p.C = new Color(0.07f, 0.07f, 0.1f, 0f);
            Crest(ref p, track, 0.5f, 0.5f, 0.49f, a, b);
        });

        /// <summary>The crest big enough to stand in the middle of a screen (KartFlag.cs), by its name in <see cref="Pics"/>.</summary>
        public static string CrestName(string track) => "art big crest " + track;
        public static Texture2D BigCrest(string track, Color a, Color b) => Picture("big crest " + track, 640, 640, (ref Pen p) =>
        {
            p.C = new Color(0.07f, 0.07f, 0.1f, 0f);
            Crest(ref p, track, 0.5f, 0.5f, 0.49f, a, b);
        });

        /// <summary>The track's emblem on a cogged badge, r across the badge's teeth.</summary>
        public static void Crest(ref Pen p, string track, float x, float y, float r, Color a, Color b)
        {
            p.Fill(p.Star(x, y, r, 14, 0.88f), Ink);
            p.Fill(p.Disc(x, y, r * 0.82f), b);
            p.Fill(p.Disc(x, y, r * 0.73f), a);
            Emblem(ref p, track, x, y, r * 0.56f, b);
        }

        /// <summary>What the track is about, in a drawing r in size (light on the badge, b its accent).</summary>
        static void Emblem(ref Pen p, string track, float x, float y, float r, Color b)
        {
            switch (track)
            {
                case "beach":   // the sun over a wave
                    p.Fill(p.Star(x, y + r * 0.15f, r, 12, 0.72f), b);
                    p.Fill(p.Disc(x, y + r * 0.15f, r * 0.6f), Paper);
                    p.Fill(Mathf.Max(p.Disc(x, y, r * 1.2f), p.Y - (y - r * 0.3f + Mathf.Sin((p.X - x) / r * 5f) * r * 0.14f)), new Color(0.1f, 0.45f, 0.85f));
                    break;
                case "jungle":  // a leaf
                    p.Fill(Mathf.Max(p.Disc(x - r * 0.75f, y, r * 1.2f), p.Disc(x + r * 0.75f, y, r * 1.2f)), Paper);
                    p.Fill(p.Line(x, y - r * 1.05f, x, y + r * 0.75f, r * 0.1f), Ink);
                    for (int k = -2; k <= 1; k++)
                        foreach (float s in Sides)
                            p.Fill(p.Line(x, y + k * r * 0.3f, x + s * r * 0.32f, y + k * r * 0.3f + r * 0.28f, r * 0.07f), Ink);
                    break;
                case "factory": // a bomb, its fuse lit
                    p.Fill(p.Line(x + r * 0.32f, y + r * 0.5f, x + r * 0.62f, y + r * 0.86f, r * 0.13f), Paper);
                    p.Fill(p.Star(x + r * 0.74f, y + r * 0.92f, r * 0.36f, 7, 0.42f), new Color(1f, 0.45f, 0.08f));
                    p.Fill(p.Disc(x - r * 0.08f, y - r * 0.16f, r * 0.8f), Paper);
                    p.Fill(p.Disc(x - r * 0.08f, y - r * 0.16f, r * 0.66f), Ink);
                    p.Fill(p.Disc(x - r * 0.32f, y + r * 0.12f, r * 0.14f), Paper);
                    break;
                case "park":    // a pine
                    for (int k = 0; k < 3; k++)
                        p.Fill(p.Poly(x - r * (0.85f - k * 0.2f), y - r * 0.55f + k * r * 0.45f, x + r * (0.85f - k * 0.2f), y - r * 0.55f + k * r * 0.45f, x, y + r * 0.2f + k * r * 0.42f), Paper);
                    p.Fill(p.Box(x, y - r * 0.75f, r * 0.13f, r * 0.25f), Paper);
                    break;
                case "harbour": // an anchor
                    p.Fill(Mathf.Abs(p.Disc(x, y + r * 0.75f, r * 0.2f)) - r * 0.07f, Paper);
                    p.Fill(p.Line(x, y + r * 0.55f, x, y - r * 0.85f, r * 0.17f), Paper);
                    p.Fill(p.Line(x - r * 0.45f, y + r * 0.3f, x + r * 0.45f, y + r * 0.3f, r * 0.15f), Paper);
                    p.Fill(Mathf.Max(Mathf.Abs(p.Disc(x, y - r * 0.1f, r * 0.75f)) - r * 0.09f, p.Y - (y - r * 0.25f)), Paper);
                    break;
                case "snow":    // a snowflake
                    for (int k = 0; k < 6; k++)
                    {
                        float t = k * Mathf.PI / 3f + Mathf.PI / 6f, c = Mathf.Cos(t), s = Mathf.Sin(t);
                        p.Fill(p.Line(x, y, x + c * r, y + s * r, r * 0.13f), Paper);
                        foreach (float g in Arms)
                            p.Fill(p.Line(x + c * r * 0.55f, y + s * r * 0.55f, x + c * r * 0.55f + Mathf.Cos(t + g) * r * 0.35f, y + s * r * 0.55f + Mathf.Sin(t + g) * r * 0.35f, r * 0.1f), Paper);
                    }
                    break;
                case "neon":    // a bolt
                    p.Fill(p.Poly(x + r * 0.3f, y + r, x - r * 0.6f, y - r * 0.15f, x - r * 0.05f, y - r * 0.1f, x - r * 0.3f, y - r, x + r * 0.6f, y + r * 0.2f, x + r * 0.05f, y + r * 0.15f), b);
                    break;
                case "alley":   // a cone
                    p.Fill(p.Poly(x - r * 0.55f, y - r * 0.6f, x + r * 0.55f, y - r * 0.6f, x + r * 0.1f, y + r * 0.95f, x - r * 0.1f, y + r * 0.95f), new Color(1f, 0.42f, 0.08f));
                    p.Fill(Mathf.Max(p.Poly(x - r * 0.55f, y - r * 0.6f, x + r * 0.55f, y - r * 0.6f, x + r * 0.1f, y + r * 0.95f, x - r * 0.1f, y + r * 0.95f), Mathf.Abs(p.Y - y - r * 0.12f) - r * 0.17f), Paper);
                    p.Fill(p.Box(x, y - r * 0.7f, r * 0.85f, r * 0.13f, r * 0.05f), new Color(1f, 0.42f, 0.08f));
                    break;
                case "haunted": // a ghost
                    p.Fill(Mathf.Min(p.Disc(x, y + r * 0.25f, r * 0.7f), p.Box(x, y - r * 0.3f, r * 0.7f, r * 0.55f)), Paper);
                    for (int k = -1; k <= 1; k++)
                        p.Fill(p.Disc(x + k * r * 0.47f, y - r * 0.9f, r * 0.17f), Ink);
                    foreach (float s in Sides)
                        p.Fill(p.Disc(x + s * r * 0.26f, y + r * 0.3f, r * 0.14f), Ink);
                    break;
                case "volcano": // it blows
                    p.Fill(p.Poly(x - r, y - r * 0.75f, x + r, y - r * 0.75f, x + r * 0.32f, y + r * 0.25f, x - r * 0.32f, y + r * 0.25f), Paper);
                    p.Fill(p.Star(x, y + r * 0.55f, r * 0.5f, 7, 0.5f), b);
                    p.Fill(p.Poly(x - r * 0.3f, y + r * 0.25f, x + r * 0.3f, y + r * 0.25f, x + r * 0.12f, y - r * 0.1f, x, y - r * 0.4f, x - r * 0.14f, y), b);
                    break;
                case "space":   // a ringed planet
                    p.Fill(p.Disc(x, y, r * 0.62f), Paper);
                    {
                        float u = (p.X - x) * 0.92f + (p.Y - y) * 0.39f, w = (p.Y - y) * 0.92f - (p.X - x) * 0.39f;
                        float ring = (Mathf.Sqrt(u * u + w * w * 11f) - r) * 0.5f;
                        if (w < 0f || p.Disc(x, y, r * 0.62f) > 0f)
                            p.Fill(Mathf.Abs(ring) - r * 0.07f, b);
                    }
                    break;
                default:        // the speedway: a racing helmet
                    Helmet(ref p, x, y - r * 0.05f, r, Paper, b);
                    break;
            }
        }

        /// <summary>A racing helmet, side on.</summary>
        public static void Helmet(ref Pen p, float x, float y, float r, Color shell, Color stripe)
        {
            float shellD = Mathf.Max(p.Disc(x, y, r), y - r * 0.72f - p.Y);
            p.Fill(shellD, shell);
            p.Fill(Mathf.Max(shellD, Mathf.Abs(p.Disc(x - r * 0.1f, y - r * 0.55f, r * 1.2f)) - r * 0.12f), stripe);
            p.Fill(p.Box(x + r * 0.5f, y + r * 0.02f, r * 0.55f, r * 0.27f, r * 0.1f), Ink);
            p.Fill(p.Line(x + r * 0.35f, y + r * 0.12f, x + r * 0.85f, y + r * 0.12f, r * 0.08f), new Color(0.45f, 0.75f, 1f));
        }

        /// <summary>A sponsor's board is this many times wider than high.</summary>
        public const float SponsorAspect = 6f;
        public const int Sponsors = 8;

        /// <summary>The speedway's made-up sponsors: a mark each and their colours, no names.</summary>
        public static Material Sponsor(int which)
        {
            which = ((which % Sponsors) + Sponsors) % Sponsors;
            string key = "sponsor " + which;
            return Board(key, Picture(key, 768, 128, (ref Pen p) =>
            {
                float mid = p.Aspect * 0.5f, dx = p.X - mid, y = p.Y - 0.5f;
                switch (which)
                {
                    case 0:     // the bolt: yellow, black slants
                        p.C = Gold;
                        for (int k = 0; k < 4; k++)
                            foreach (float s in Sides)
                                p.Fill(Mathf.Abs(dx - s * (1.15f + k * 0.5f) + y * 0.5f) - 0.13f, Ink);
                        p.Fill(p.Disc(mid, 0.5f, 0.42f), Ink);
                        p.Fill(p.Poly(mid + 0.12f, 0.88f, mid - 0.23f, 0.46f, mid - 0.02f, 0.47f, mid - 0.12f, 0.12f, mid + 0.23f, 0.56f, mid + 0.02f, 0.54f), Gold);
                        break;
                    case 1:     // the tyre maker: rings and a chevron tread
                        p.C = Ink;
                        for (float x = 0.5f; x < p.Aspect; x += 1f)
                        {
                            p.Fill(Mathf.Abs(p.Disc(x, 0.5f, 0.31f)) - 0.075f, Paper);
                            p.Fill(p.Disc(x, 0.5f, 0.11f), Racing);
                        }
                        p.Fill(0.45f - Mathf.Abs(y), Racing);
                        break;
                    case 2:     // the soda: a white wave through red, bubbles
                        p.C = Racing;
                        p.Fill(Mathf.Abs(y - Mathf.Sin(p.X * 1.6f) * 0.2f) - 0.12f, Paper);
                        p.Fill(Mathf.Abs(y + 0.24f - Mathf.Sin(p.X * 1.6f + 0.35f) * 0.2f) - 0.025f, Paper);
                        for (int k = 0; k < 9; k++)
                            p.Fill(p.Disc(0.4f + k * 0.67f, 0.5f + 0.3f * Mathf.Sin(k * 2.4f), 0.05f + 0.02f * (k % 3)), Gold);
                        break;
                    case 3:     // the oil company: a drop in a sun, blue bands
                        p.C = new Color(0.06f, 0.2f, 0.5f);
                        p.Fill(Mathf.Abs(y) - 0.1f, new Color(0.25f, 0.65f, 0.95f));
                        p.Fill(p.Star(mid, 0.5f, 0.5f, 16, 0.78f), Gold);
                        p.Fill(p.Disc(mid, 0.5f, 0.33f), Paper);
                        p.Fill(Mathf.Min(p.Disc(mid, 0.42f, 0.16f), p.Poly(mid - 0.14f, 0.48f, mid + 0.14f, 0.48f, mid, 0.78f)), Ink);
                        break;
                    case 4:     // the night club: a crescent moon and stars
                        p.C = new Color(0.22f, 0.08f, 0.38f);
                        p.Fill(Mathf.Max(p.Disc(mid, 0.5f, 0.4f), -p.Disc(mid + 0.18f, 0.58f, 0.34f)), new Color(1f, 0.5f, 0.75f));
                        for (int k = 0; k < 4; k++)
                            foreach (float s in Sides)
                                p.Fill(p.Star(mid + s * (0.8f + k * 0.58f), 0.5f + ((k & 1) == 0 ? 0.12f : -0.12f), 0.24f - k * 0.03f), Gold);
                        break;
                    case 5:     // the toolmaker: hex nuts on green
                        p.C = new Color(0.06f, 0.4f, 0.24f);
                        for (int k = -2; k <= 2; k++)
                        {
                            float d = p.Star(mid + k * 1.1f, 0.5f, 0.4f, 3, 1f, k * 0.35f);
                            p.Fill(Mathf.Max(d, -p.Disc(mid + k * 1.1f, 0.5f, 0.17f)), k == 0 ? Gold : Paper);
                        }
                        break;
                    case 6:     // the airline: wings out of a chequered circle
                        p.C = Paper;
                        for (int k = 0; k < 4; k++)
                            foreach (float s in Sides)
                                p.Fill(p.Line(mid + s * 0.35f, 0.42f + k * 0.07f, mid + s * (2.6f - k * 0.45f), 0.8f - k * 0.17f, 0.085f), k % 2 == 0 ? new Color(0.1f, 0.3f, 0.75f) : Racing);
                        p.Fill(p.Disc(mid, 0.5f, 0.42f), p.Chequer(0.14f, mid, 0.5f, Ink, Paper));
                        p.Fill(Mathf.Abs(p.Disc(mid, 0.5f, 0.41f)) - 0.035f, Ink);
                        break;
                    default:    // the helmet maker: helmets on orange, speed lines
                        p.C = new Color(1f, 0.45f, 0.06f);
                        for (int k = 0; k < 3; k++)
                        {
                            float x = mid + (k - 1) * 1.9f;
                            for (int l = 0; l < 3; l++)
                                p.Fill(p.Line(x - 1.05f + l * 0.12f, 0.3f + l * 0.2f, x - 0.4f, 0.3f + l * 0.2f, 0.06f), Paper);
                            Helmet(ref p, x, 0.46f, 0.36f, k == 1 ? Paper : Ink, k == 1 ? Racing : Gold);
                        }
                        break;
                }
            }));
        }
    }
}
