using System;
using System.Collections.Generic;
using SmuckoDome.Game.World;
using UnityEngine;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>The surfaces of Sunny Boardwalk, painted in code: sixty summers of salt on all of them. Tarmac gone pink, white paint coming off grey boards,
    /// stucco in the colours of ice cream, hotel windows half of them lit.</summary>
    public sealed partial class BeachView
    {
        Material _prom = null!, _slabs = null!, _creamLine = null!, _whiteLine = null!, _redLine = null!, _goldLine = null!, _yellowLine = null!, _deck = null!, _deckEdge = null!, _fair = null!, _tongue = null!, _crooked = null!,
            _pierDeck = null!, _black = null!, _uvGreen = null!, _uvOrange = null!, _sandDeck = null!, _lino = null!, _wire = null!, _timber = null!, _oldWood = null!, _steel = null!, _brass = null!, _copper = null!,
            _windows = null!, _thatch = null!, _glass = null!, _slate = null!;
        /// <summary>Everything standing that's made of boxes and bars; committed by whoever filled it.</summary>
        Fab _fab = new Fab(Wide);
        /// <summary>Out of doors there's hardly a lamp: bigger pieces, fewer of them.</summary>
        const float Wide = 40f;

        static readonly int EmitId = Shader.PropertyToID("_EmissionColor"), BaseId = Shader.PropertyToID("_BaseColor"), StId = Shader.PropertyToID("_BaseMap_ST");

        static readonly Color Cream = new Color(0.95f, 0.86f, 0.7f), Mint = new Color(0.56f, 0.78f, 0.68f), Rose = new Color(0.9f, 0.56f, 0.52f), Butter = new Color(0.95f, 0.77f, 0.42f), Sky_ = new Color(0.5f, 0.69f, 0.78f),
            Lilac = new Color(0.68f, 0.56f, 0.72f), Coral = new Color(0.86f, 0.34f, 0.25f), Teal = new Color(0.1f, 0.42f, 0.44f), Navy = new Color(0.12f, 0.17f, 0.32f), WhiteP = new Color(0.94f, 0.91f, 0.85f);

        void Skins()
        {
            _earth = new Material(Mats.VertexLit()) { name = "beach_sand" };
            _earth.SetTexture("_BaseMap", SandPic());
            _earth.SetFloat("_Smoothness", 0f);
            _prom = Skin("prom", TarPic(), 0.05f, new Color(0.86f, 0.6f, 0.56f));
            _fair = Skin("fair", TarPic(), 0.14f, new Color(0.42f, 0.52f, 0.6f));
            _slabs = Skin("slabs", SlabPic(), 0.08f);
            _creamLine = Plain("cream", new Color(0.93f, 0.85f, 0.68f));
            _whiteLine = Plain("white", new Color(0.92f, 0.9f, 0.85f));
            _redLine = Plain("red", new Color(0.72f, 0.17f, 0.12f));
            _goldLine = Plain("gold", new Color(1f, 0.72f, 0.2f), 0.3f);
            _yellowLine = Plain("yellow", new Color(0.95f, 0.68f, 0.12f));
            _deck = Skin("deck", DeckPic("deck", 0.2f, 16, false), 0.05f, new Color(0.98f, 0.94f, 0.92f));
            _deckEdge = Skin("deck_edge", DeckPic("deck_edge", 0.6f, 16, false), 0.05f);
            _sandDeck = Skin("sand_deck", DeckPic("sand_deck", 0.12f, 14, true), 0.05f);
            _pierDeck = Skin("pier_deck", DeckPic("pier_deck", 0.05f, 16, false, true), 0.06f, new Color(1.02f, 0.94f, 0.88f));
            Mats.SetCutout(_pierDeck);
            _tongue = Plain("tongue", new Color(0.72f, 0.16f, 0.2f), 0.45f);
            _crooked = Skin("crooked", CrookedPic(), 0.32f);
            _lino = Skin("lino", LinoPic(), 0.35f);
            _black = Skin("black", TarPic(), 0.2f, new Color(0.24f, 0.2f, 0.32f));
            _uvGreen = Mats.Glowing(new Color(0.2f, 0.7f, 0.2f), new Color(0.35f, 2.2f, 0.4f), "beach_uv_green");
            _uvOrange = Mats.Glowing(new Color(0.8f, 0.35f, 0.05f), new Color(2.4f, 0.8f, 0.1f), "beach_uv_orange");
            _wire = Plain("wire", new Color(0.09f, 0.08f, 0.08f));
            _timber = Skin("timber", PeelPic(), 0.1f, new Color(0.97f, 0.94f, 0.88f));
            _oldWood = Skin("old_wood", DeckPic("old_wood", 0.0f, 12, false), 0.06f, new Color(0.8f, 0.7f, 0.62f));
            _steel = Plain("steel", new Color(0.6f, 0.6f, 0.62f), 0.62f, 0.55f);
            _brass = Plain("brass", new Color(0.93f, 0.66f, 0.26f), 0.6f, 0.35f);
            _copper = Skin("copper", PeelPic(), 0.2f, new Color(0.4f, 0.72f, 0.62f));
            _slate = Skin("slate", PeelPic(), 0.15f, new Color(0.34f, 0.32f, 0.4f));
            _thatch = Skin("thatch", ThatchPic(), 0.02f);
            _glass = Mats.Lit(new Color(0.75f, 0.85f, 0.9f, 0.16f), "beach_glass");
            _glass.SetFloat("_Smoothness", 0.92f);
            var (pane, glow) = WindowPics();
            _windows = Mats.Glowing(Color.white, new Color(1f, 0.78f, 0.45f) * 1.7f, "beach_windows");
            _windows.SetTexture("_BaseMap", pane);
            _windows.SetTexture("_EmissionMap", glow);
            _windows.SetFloat("_Smoothness", 0.55f);
            for (int k = 0; k < 6; k++)
                _bulbM[k] = PaintMesh.Glowing("beach_bulbs_" + k, k == 5 ? 0f : 3f);
        }

        static Material Plain(string name, Color c, float smooth = 0.1f, float metal = 0f)
        {
            var m = Mats.Lit(c, "beach_" + name);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            return m;
        }

        static Material Skin(string name, Texture2D pic, float smooth, Color? tint = null)
        {
            var m = Plain(name, tint ?? Color.white, smooth);
            m.SetTexture("_BaseMap", pic);
            return m;
        }

        readonly Dictionary<Color, Material> _paints = new Dictionary<Color, Material>(), _stuccos = new Dictionary<Color, Material>();

        /// <summary>Painted boards (or iron) in a colour, the paint coming off.</summary>
        Material Painted(Color c) => _paints.TryGetValue(c, out var m) ? m : _paints[c] = Skin("paint", PeelPic(), 0.16f, c);

        /// <summary>A hotel's stucco in a colour, streaked under its sills.</summary>
        Material Stucco(Color c) => _stuccos.TryGetValue(c, out var m) ? m : _stuccos[c] = Skin("stucco", StuccoPic(), 0.05f, c);

        // ------------------------------------------------------------------ the pictures (each painted once a run)

        static Texture2D Pic(string name, int w, int h, Pics.Sheet<Color> px, bool clamp)
            => Pics.Of(name, w, h, px, clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat, 8);

        static Texture2D Paint(string name, int w, int h, Func<int, int, Color> at, bool clamp = false)
        {
            var sheet = new Pics.Sheet<Color>(w * h, px =>
            {
                Pics.Rows(h, y =>
                {
                    for (int x = 0; x < w; x++)
                    {
                        var c = at(x, y);
                        px[y * w + x] = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), Mathf.Clamp01(c.a));
                    }
                });
            });
            return Pic("beach_" + name, w, h, sheet, clamp);
        }

        /// <summary>Noise 0..1 that wraps: `cells` bumps across the picture (ch up it).</summary>
        static float Wn(int x, int y, int n, int cells, int seed, int ch = 0)
        {
            int cy = ch > 0 ? ch : cells;
            float fx = (float)x * cells / n, fy = (float)y * cy / n;
            int x0 = (int)fx, y0 = (int)fy;
            fx -= x0;
            fy -= y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            x0 %= cells;
            y0 %= cy;
            int x1 = (x0 + 1) % cells, y1 = (y0 + 1) % cy;
            return Mathf.Lerp(Mathf.Lerp(Hs(x0, y0, seed), Hs(x1, y0, seed), fx), Mathf.Lerp(Hs(x0, y1, seed), Hs(x1, y1, seed), fx), fy);
        }

        static float Step(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));

        /// <summary>Sand (vertex colours tint it), 5 m to a repeat: wind ripples, grains, shells.</summary>
        static Texture2D SandPic() => Paint("sand", 512, 512, (x, y) =>
        {
            const int N = 512;
            float wob = Wn(x, y, N, 5, 1) * 2.4f, rip = Mathf.Sin((y / 512f * 26f + wob) * Mathf.PI * 2f);
            float g = 0.9f + 0.045f * rip * Wn(x, y, N, 4, 2) + 0.05f * (Wn(x, y, N, 40, 3) - 0.5f) + 0.05f * (Hs(x, y, 4) - 0.5f);
            if (Hs(x / 5, y / 5, 5) < 0.004f) g += 0.1f;
            return new Color(g, g, g * 0.99f);
        });

        /// <summary>Tarmac, light grey (a material tints it), 6 m to a repeat: patches, cracks with weeds and sand blown over it.</summary>
        static Texture2D TarPic() => Paint("tar", 512, 512, (x, y) =>
        {
            const int N = 512;
            float g = 0.72f + 0.1f * (Wn(x, y, N, 6, 21) - 0.5f) + 0.09f * (Hs(x / 2, y / 2, 22) - 0.5f) + 0.05f * (Hs(x, y, 23) - 0.5f);
            if (Wn(x, y, N, 4, 24) > 0.64f) g *= 0.9f;
            float crack = Mathf.Abs(Wn(x, y, N, 8, 25) - 0.5f);
            if (crack < 0.012f && Wn(x, y, N, 3, 26) > 0.52f) g *= 0.66f;
            var c = new Color(g, g, g);
            return Color.Lerp(c, new Color(1.05f, 0.95f, 0.82f) * 0.95f, 0.5f * Step(0.62f, 0.9f, Wn(x, y, N, 5, 27) * 0.7f + Wn(x, y, N, 29, 28) * 0.3f));
        });

        /// <summary>Promenade slabs, 4 m to a repeat: cream and rose in a chequer, a few cracked.</summary>
        static Texture2D SlabPic() => Paint("slabs", 512, 512, (x, y) =>
        {
            const int N = 512, S = 128;
            int i = x / S, j = y / S, u = x % S, v = y % S;
            var c = (i + j) % 2 == 0 ? new Color(0.84f, 0.75f, 0.62f) : new Color(0.72f, 0.54f, 0.48f);
            float g = 0.92f + 0.14f * (Hs(i, j, 31) - 0.5f) + 0.12f * (Wn(x, y, N, 14, 32) - 0.5f) + 0.05f * (Hs(x, y, 33) - 0.5f);
            if (u < 3 || v < 3) g = 0.6f;
            if (Hs(i, j, 34) < 0.2f && Mathf.Abs(u - v + 24f * (Wn(x, y, N, 9, 35) - 0.5f)) < 1.6f) g *= 0.6f;
            return c * g;
        });

        /// <summary>Boards laid across the way (u along each, 5 m to a repeat), `white` of them still painted; sand in the cracks; holes: real gaps.</summary>
        static Texture2D DeckPic(string name, float white, int boards, bool sandy, bool gaps = false) => Paint(name, 512, 512, (x, y) =>
        {
            const int N = 512;
            int h = N / boards, b = Math.Min(boards - 1, y / h), v = y - b * h, seed = name.Length * 7;
            int half = (x + (b % 3) * 170) % N / 256;
            float t = Hs(b, half, 41 + seed);
            float g = 0.8f + 0.2f * (t - 0.5f) + 0.14f * (Wn(x, y, N, 7, 42 + seed, 128) - 0.5f) + 0.06f * (Hs(x, y, 43) - 0.5f);
            var wood = Color.Lerp(new Color(0.68f, 0.56f, 0.46f), new Color(0.62f, 0.57f, 0.53f), Hs(b, half + 5, 44 + seed)) * g;
            float left = Step(0.5f, 0.54f, Wn(x, y, N, 9, 45 + seed, 64) * 0.6f + Wn(x, y, N, 34, 46 + seed) * 0.4f + (white - 0.5f) * 0.5f + 0.16f * (t - 0.5f));
            var c = Color.Lerp(wood, new Color(0.8f, 0.75f, 0.68f) * (0.94f + 0.14f * (t - 0.5f)), white > 0f ? left * 0.75f : 0f);
            int seam = (x + (b % 3) * 170) % 256;
            if (seam < 2) c *= 0.5f;
            int nx = Math.Min(seam, 256 - seam) - 9;
            if (nx * nx + (v - h / 3) * (v - h / 3) < 5 || nx * nx + (v - 2 * h / 3) * (v - 2 * h / 3) < 5) c *= 0.45f;
            bool gap = v < (gaps ? 3 : 2);
            if (sandy) c = Color.Lerp(c, new Color(0.9f, 0.73f, 0.52f), Step(0.45f, 0.75f, Wn(x, y, N, 6, 47) * 0.6f + Wn(x, y, N, 23, 48) * 0.4f) * 0.85f);
            if (gap) c = sandy ? c * 0.7f : new Color(0.16f, 0.12f, 0.12f);
            c.a = gap && gaps ? 0f : 1f;
            return c;
        });

        /// <summary>White paint on old wood or iron (a material tints it), 4 m to a repeat: boards' lines, blisters, bare grey patches, rust from the nails.</summary>
        static Texture2D PeelPic(bool low = false) => Paint(low ? "peel_low" : "peel", 512, 512, (x, y) =>
        {
            const int N = 512;
            float g = 0.93f + 0.07f * (Wn(x, y, N, 7, 61) - 0.5f) + 0.04f * (Wn(x, y, N, 60, 62, 5) - 0.5f);
            int v = x % 64;   // (boards on end)
            if (v < 2) g *= 0.76f;
            var c = new Color(g, g, g);
            // (it lets go at the joints and the ends first; low: where the sand and the boots get at it)
            float joint = 1f - Mathf.Clamp01(Math.Min(v, 64 - v) / 15f), n = Wn(x, y, N, 9, 63) * 0.72f + Wn(x, y, N, 43, 64) * 0.28f;
            float bare = low ? Step(0.62f, 0.66f, n + 0.14f * joint + 0.12f * (1f - y / 512f)) : Step(0.735f, 0.77f, n + 0.1f * joint);
            c = Color.Lerp(c, new Color(0.66f, 0.59f, 0.53f) * (0.9f + 0.2f * Hs(x / 3, y / 24, 65)), bare * (low ? 0.85f : 0.6f));
            float run = Step(0.72f, 0.95f, Wn(x, y, N, 42, 66, 3));
            return Color.Lerp(c, new Color(0.62f, 0.4f, 0.27f), run * (low ? 0.4f : 0.24f));
        });

        readonly Dictionary<Color, Material> _worn = new Dictionary<Color, Material>();

        /// <summary>The same paint low down on a wall, where most of it has gone.</summary>
        Material Worn(Color c) => _worn.TryGetValue(c, out var m) ? m : _worn[c] = Skin("paint_low", PeelPic(true), 0.1f, c);

        /// <summary>Stucco, white (tinted), 8 m to a repeat: damp climbing, streaks, a crack or two, a patch down to the brick.</summary>
        static Texture2D StuccoPic() => Paint("stucco", 512, 512, (x, y) =>
        {
            const int N = 512;
            float g = 0.93f + 0.08f * (Wn(x, y, N, 5, 71) - 0.5f) + 0.05f * (Wn(x, y, N, 45, 72) - 0.5f) + 0.03f * (Hs(x, y, 73) - 0.5f);
            var c = new Color(g, g, g);
            c = Color.Lerp(c, new Color(0.68f, 0.6f, 0.55f), 0.5f * Step(0.55f, 0.9f, Wn(x, y, N, 38, 74, 2) * 0.7f + Wn(x, y, N, 9, 75) * 0.3f));
            float off = Wn(x, y, N, 6, 76) * 0.7f + Wn(x, y, N, 31, 77) * 0.3f;
            if (off > 0.79f)
            {
                int row = y / 10, u = (x + row % 2 * 12) % 24;
                c = u < 2 || y % 10 < 2 ? new Color(0.6f, 0.55f, 0.5f) : new Color(0.68f, 0.36f, 0.27f);
            }
            else if (off > 0.775f) c *= 0.75f;
            return c;
        });

        /// <summary>The funhouse floor, a repeat to its width: chequers that bend and swell, wine red and cream, scuffed.</summary>
        static Texture2D CrookedPic() => Paint("crooked", 512, 512, (x, y) =>
        {
            const int N = 512;
            float u = x / 512f, v = y / 512f;
            float a = u + 0.055f * Mathf.Sin(v * Mathf.PI * 4f) + 0.03f * Mathf.Sin(v * Mathf.PI * 2f + 1f), b = v + 0.05f * Mathf.Sin(u * Mathf.PI * 4f);
            int i = Mathf.FloorToInt(a * 8f), j = Mathf.FloorToInt(b * 8f);
            float fu = Mathf.Repeat(a * 8f, 1f), fv = Mathf.Repeat(b * 8f, 1f), edge = Mathf.Min(Mathf.Min(fu, 1f - fu), Mathf.Min(fv, 1f - fv));
            // LARGE: red and cream chequers under the kart
            var c = ((i + j) & 1) == 0 ? (Calm.On ? new Color(0.5f, 0.3f, 0.27f) : new Color(0.5f, 0.16f, 0.2f)) : (Calm.On ? new Color(0.58f, 0.4f, 0.33f) : new Color(0.8f, 0.68f, 0.5f));   // (it bends and swells as ever; its contrast is small, it's driven over)
            c = Color.Lerp(c * (Calm.On ? 0.92f : 0.6f), c, Step(0.01f, 0.05f, edge));
            float worn = Step(0.5f, 0.85f, Wn(x, y, N, 6, 81) * 0.6f + Wn(x, y, N, 33, 82) * 0.4f);
            return Color.Lerp(c, new Color(0.5f, 0.42f, 0.38f), worn * 0.5f) * (0.94f + 0.1f * Hs(x, y, 83));
        });

        static Texture2D LinoPic() => Paint("lino", 256, 256, (x, y) =>
        {
            int i = x / 64, j = y / 64;
            float g = 0.8f + 0.14f * (Wn(x, y, 256, 9, 91) - 0.5f) - 0.3f * Step(0.7f, 0.9f, Wn(x, y, 256, 5, 92));
            if (x % 64 < 1 || y % 64 < 1) g *= 0.6f;
            return ((i + j) % 2 == 0 ? (Calm.On ? new Color(0.55f, 0.6f, 0.5f) : new Color(0.42f, 0.55f, 0.46f)) : (Calm.On ? new Color(0.66f, 0.66f, 0.55f) : new Color(0.76f, 0.72f, 0.58f))) * g;
        });

        static Texture2D ThatchPic() => Paint("thatch", 256, 256, (x, y) =>
        {
            float g = 0.62f + 0.45f * (Hs(x / 3, y / 40 + (x * 7 % 5), 95) - 0.5f) + 0.2f * (Hs(x, y / 6, 96) - 0.5f) - (y % 64 < 6 ? 0.25f : 0f);
            return new Color(0.86f, 0.64f, 0.36f) * g;
        });

        /// <summary>Eight hotel windows in a row, a bay each (across): lamplit with nets, dark, boarded, a blind half down, somebody's vest drying... The second picture is what shines.</summary>
        const int WinKinds = 8;

        static (Texture2D, Texture2D) WindowPics()
        {
            const int W0 = 96, H0 = 160;
            (Color, float) At(int x, int y)
            {
                int k = x / W0, u = x % W0, v = y;
                var frame = new Color(0.9f, 0.86f, 0.78f);
                if (u < 7 || u >= W0 - 7 || v < 7 || v >= H0 - 7) return (frame * (Hs(x / 3, y / 9, 101) < 0.12f ? 0.65f : 0.95f), 0f);
                if (Mathf.Abs(u - W0 / 2) < 3 || Mathf.Abs(v - 96) < 4) return (frame * 0.86f, 0f);
                float side = Mathf.Abs(u - W0 / 2f) / (W0 / 2f), n = Hs(x, y, 102) * 0.05f;
                bool curtain = side > 0.52f + 0.1f * Mathf.Sin(v * 0.05f);
                float fold = 0.8f + 0.2f * Mathf.Sin(u * 0.9f);
                switch (k)
                {
                    case 0: return curtain ? (new Color(0.72f, 0.24f, 0.2f) * fold, 0.35f * fold) : (new Color(1f, 0.82f, 0.52f), 0.9f - 0.3f * side);
                    case 1: return (new Color(0.17f, 0.2f, 0.3f) + Color.white * (0.12f * Step(0f, 1f, (u + v - 90) / 40f) * Step(1f, 0f, (u + v - 150) / 30f)), 0f);
                    case 2: return ((v / 26) % 2 == 0 ? new Color(0.55f, 0.42f, 0.32f) * (0.85f + n) : new Color(0.48f, 0.36f, 0.28f), 0f);   // (boarded up)
                    case 3: return v > 70 ? (new Color(0.9f, 0.8f, 0.6f) * (v % 9 < 1 ? 0.7f : 1f), 0.42f) : (new Color(1f, 0.8f, 0.5f), 0.85f);   // (a blind)
                    case 4: return curtain ? (new Color(0.4f, 0.55f, 0.5f) * fold, 0f) : (new Color(0.2f, 0.22f, 0.32f), 0f);
                    case 5:   // (someone's in, their back to the sea)
                    {
                        float hx = u - 50, hy = v - 74;
                        bool body = hx * hx + hy * hy < 170 || v < 62 && Mathf.Abs(hx) < 24 - Mathf.Max(0, v - 48);
                        return body ? (new Color(0.24f, 0.13f, 0.14f), 0.02f) : (new Color(1f, 0.76f, 0.46f), 0.8f);
                    }
                    case 6: return (new Color(0.95f, 0.9f, 0.82f) * (0.75f + 0.15f * Mathf.Sin(u * 0.7f + v * 0.1f)), 0.3f);   // (nets, and the telly's light)
                    default: return Hs(u / 14, v / 18, 103) < 0.22f ? (new Color(0.05f, 0.05f, 0.08f), 0f) : (new Color(0.24f, 0.27f, 0.36f), 0f);   // (broken)
                }
            }
            return (Paint("windows", W0 * WinKinds, H0, (x, y) => At(x, y).Item1, true), Paint("windows_glow", W0 * WinKinds, H0, (x, y) => { float g = At(x, y).Item2; return new Color(g, g, g); }, true));
        }
    }
}
