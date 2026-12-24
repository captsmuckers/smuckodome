using System;
using System.Collections.Generic;
using SmuckoDome.Game.World;
using UnityEngine;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>The surfaces of Boom &amp; Sons, painted in code: stained concrete, riveted plate, soot-black brick, tin, chipped machine paint, dirty
    /// windows with the cold day behind them, and the molten steel (the volcano's LavaFlow.shader, run hotter and cleaner).</summary>
    public sealed partial class FactoryView
    {
        Material _edgeLine = null!, _ember = null!, _dash = null!, _floor = null!, _plate = null!, _tar = null!, _stripe = null!, _white = null!, _hotLine = null!, _brick = null!, _tin = null!, _iron = null!, _steel = null!,
            _rust = null!, _conc = null!, _wood = null!, _pane = null!, _green = null!, _yellow = null!, _oxide = null!, _blue = null!, _cream = null!, _orange = null!, _black = null!, _brass = null!,
            _oil = null!, _glass = null!, _shaft = null!, _molten = null!, _pour = null!, _crust = null!, _hot = null!, _coal = null!, _warmLamp = null!, _coldLamp = null!, _redLamp = null!, _greenLamp = null!, _sand = null!;

        static readonly int EmitId = Shader.PropertyToID("_EmissionColor"), BaseId = Shader.PropertyToID("_BaseColor"), StId = Shader.PropertyToID("_BaseMap_ST"),
            CoverId = Shader.PropertyToID("_Cover"), GlowId = Shader.PropertyToID("_Glow");

        void Skins()
        {
            _floor = Skin("floor", FloorPic(), 0.16f);
            _plate = Skin("plate", PlatePic(), 0.3f, 0.1f);
            _tar = Skin("tar", TarPic(), 0.14f);
            _stripe = Skin("stripe", StripePic(), 0.25f);
            _edgeLine = Plain("edge line", new Color(0.56f, 0.4f, 0.09f));
            _dash = Plain("dash", new Color(0.4f, 0.39f, 0.37f));
            _white = Plain("white", new Color(0.82f, 0.81f, 0.76f));
            _brick = Skin("brick", BrickPic(), 0.06f);
            _tin = Skin("tin", TinPic(), 0.28f, 0.1f);
            _conc = Skin("conc", ConcPic(), 0.08f);
            _wood = Skin("wood", WoodPic(), 0.06f);
            var chips = ChipPic();
            _iron = Skin("iron", chips, 0.3f, 0.15f, new Color(0.24f, 0.24f, 0.27f));
            _steel = Skin("steel", chips, 0.34f, 0.2f, new Color(0.5f, 0.56f, 0.62f));
            _green = Skin("green", chips, 0.36f, 0f, new Color(0.3f, 0.5f, 0.4f));
            _yellow = Skin("yellow", chips, 0.4f, 0f, new Color(1f, 0.68f, 0.09f));
            _oxide = Skin("oxide", chips, 0.34f, 0f, new Color(0.7f, 0.2f, 0.13f));
            _blue = Skin("blue", chips, 0.36f, 0f, new Color(0.2f, 0.38f, 0.58f));
            _cream = Skin("cream", chips, 0.3f, 0f, new Color(0.86f, 0.79f, 0.62f));
            _orange = Skin("orange", chips, 0.4f, 0f, new Color(1f, 0.42f, 0.08f));
            _rust = Skin("rust", RustPic(), 0.08f);
            _black = Plain("black", new Color(0.05f, 0.05f, 0.06f), 0.2f);
            _brass = Plain("brass", new Color(0.86f, 0.62f, 0.25f), 0.6f, 0.35f);
            _sand = Skin("sand", RustPic(), 0.03f, 0f, new Color(1.5f, 1.55f, 1.4f));
            _oil = Plain("oil", new Color(0.06f, 0.1f, 0.09f), 0.92f);
            _glass = Mats.Lit(new Color(0.65f, 0.8f, 0.85f, 0.1f), "works_glass");
            _glass.SetFloat("_Smoothness", 0.8f);
            var (pane, glow) = PanePic();
            _pane = Mats.Glowing(Color.white, new Color(0.72f, 0.86f, 1f) * 1.25f, "works_pane");
            _pane.SetTexture("_BaseMap", pane);
            _pane.SetTexture("_EmissionMap", glow);
            _hotLine = Mats.Glowing(new Color(0.5f, 0.2f, 0.05f), new Color(2.2f, 0.85f, 0.15f), "works_hot_line");
            _hot = Mats.Glowing(new Color(1f, 0.5f, 0.12f), new Color(3f, 1.15f, 0.25f), "works_hot");
            _coal = Mats.Glowing(new Color(0.35f, 0.08f, 0.03f), new Color(0.9f, 0.22f, 0.04f), "works_coal");
            _ember = Mats.Glowing(new Color(0.35f, 0.1f, 0.04f), new Color(0.32f, 0.09f, 0.02f), "works_ember");   // (the furnace's row of doors: eight of them go by in a second)
            _warmLamp = Mats.Glowing(new Color(1f, 0.85f, 0.6f), new Color(1.7f, 1.2f, 0.6f), "works_warm_lamp");
            _coldLamp = Mats.Glowing(new Color(0.85f, 0.95f, 1f), new Color(1.3f, 1.55f, 1.8f), "works_cold_lamp");
            _redLamp = Mats.Glowing(new Color(0.4f, 0.04f, 0.03f), new Color(0.5f, 0.03f, 0.02f), "works_red_lamp");
            _greenLamp = Mats.Glowing(new Color(0.05f, 0.4f, 0.14f), new Color(0.3f, 2.4f, 0.7f), "works_green_lamp");
            _shaft = Mats.Unlit(new Color(0.75f, 0.88f, 1f, 0.17f), "works_shaft", true, true);
            _shaft.SetTexture("_BaseMap", ShaftPic());
            _molten = Flowing("works_molten", 1.6f, 0.1f, 1.75f, 0.8f, 2.4f);
            _pour = Flowing("works_pour", (Calm.On ? 2.2f : 11f), 0.0f, 2.2f, 1.6f, 7f);
            _pour.SetFloat("_Near", 2.4f);
            _crust = Flowing("works_crust", 0.12f, 0.75f, 1.35f, 0.7f, 1.4f);
        }

        /// <summary>The molten steel that runs along a mesh (LavaFlow.shader): flow m/s, crust 0..1, brightness.</summary>
        // (flow x scale / stretch = how many bright bands go by in a second: half of one at most, or the lava flickers)
        static Material Flowing(string name, float flow, float crust, float glow, float scale, float stretch)
        {
            var src = Resources.Load<Material>(Mats.Dir + "LavaFlow");
            var m = src != null ? new Material(src) : Mats.Unlit(new Color(1f, 0.5f, 0.1f), null, true);
            m.name = name;
            if (src != null)
            {
                m.SetFloat("_Flow", flow);
                m.SetFloat("_Crust", crust);
                m.SetFloat("_Glow", glow);
                m.SetFloat("_Scale", scale);
                m.SetFloat("_Stretch", stretch);
            }
            return m;
        }

        static Material Plain(string name, Color c, float smooth = 0.1f, float metal = 0f)
        {
            var m = Mats.Lit(c, "works_" + name);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            return m;
        }

        static Material Skin(string name, Texture2D pic, float smooth, float metal = 0f, Color? tint = null)
        {
            var m = Plain(name, tint ?? Color.white, smooth, metal);
            m.SetTexture("_BaseMap", pic);
            return m;
        }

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
            return Pic("works_" + name, w, h, sheet, clamp);
        }

        /// <summary>Noise 0..1 that wraps: `cells` bumps across the picture.</summary>
        static float Wn(int x, int y, int n, int cells, int seed, int ch = 0)
        {
            float fx = (float)x * cells / n, fy = (float)y * (ch > 0 ? ch : cells) / n;
            int x0 = (int)fx, y0 = (int)fy, cy = ch > 0 ? ch : cells;
            fx -= x0;
            fy -= y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int x1 = (x0 + 1) % cells, y1 = (y0 + 1) % cy;
            return Mathf.Lerp(Mathf.Lerp(RockMesh.Hash(x0, y0, seed), RockMesh.Hash(x1, y0, seed), fx), Mathf.Lerp(RockMesh.Hash(x0, y1, seed), RockMesh.Hash(x1, y1, seed), fx), fy);
        }

        static float Step(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));

        /// <summary>The hall's floor, 6 m to a repeat: poured concrete, pale, in 3 m slabs, oil drunk into it, tyre scuffs.</summary>
        static Texture2D FloorPic() => Paint("floor", 512, 512, (x, y) =>
        {
            const int N = 512;
            float g = 0.5f + 0.1f * (Wn(x, y, N, 5, 1) - 0.5f) + 0.07f * (Wn(x, y, N, 23, 2) - 0.5f) + 0.05f * (RockMesh.Hash(x, y, 3) - 0.5f);
            int u = x % 256, v = y % 256;
            if (u < 4 || v < 4) g *= 0.62f;
            float oil = Step(0.55f, 0.85f, Wn(x, y, N, 5, 4) * 0.7f + Wn(x, y, N, 14, 5) * 0.3f);
            var c = new Color(g * 1.03f, g, g * 0.94f);
            c = Color.Lerp(c, new Color(0.24f, 0.22f, 0.2f), oil * 0.7f);
            float scuff = Step(0.72f, 0.9f, Wn(x, y, N, 3, 6, 40));
            return Color.Lerp(c, c * 0.72f, scuff * 0.6f);
        });

        /// <summary>The road indoors, 6 m to a repeat: dark plate in 2 m sheets, seams, rivets, two worn wheel tracks' shine.</summary>
        static Texture2D PlatePic() => Paint("plate", 512, 512, (x, y) =>
        {
            const int N = 512;
            int cw = 170;
            int i = Math.Min(2, x / cw), j = Math.Min(2, y / cw), u = x - i * cw, v = y - j * cw;
            float g = 0.2f + 0.035f * RockMesh.Hash(i, j, 11) + 0.05f * (Wn(x, y, N, 9, 12) - 0.5f) + 0.025f * (RockMesh.Hash(x, y, 13) - 0.5f);
            // (a tread: little lozenges, leaning one way and then the other)
            int a = (x / 11 + y / 11) % 2, du = x % 11 - 5, dv = y % 11 - 5;
            if (Math.Abs(a == 0 ? du - dv : du + dv) < 2 && Math.Abs(du) < 4) g += 0.05f;
            if (u < 3 || v < 3) g = 0.09f;
            else if (u < 5 || v < 5) g += 0.07f;
            int ru = Math.Min(u, cw - u) - 11, rv = v % 34 - 17, su = u % 34 - 17, sv = Math.Min(v, cw - v) - 11;
            if (ru * ru + rv * rv < 12 || su * su + sv * sv < 12) g += 0.11f;
            float rust = Step(0.6f, 0.8f, Wn(x, y, N, 6, 14) * 0.6f + Wn(x, y, N, 31, 15) * 0.4f);
            return Color.Lerp(new Color(g * 0.97f, g, g * 1.09f), new Color(0.3f, 0.19f, 0.12f), rust * 0.45f);
        });

        static Texture2D TarPic() => Paint("tar", 512, 512, (x, y) =>
        {
            const int N = 512;
            float g = 0.24f + 0.05f * (Wn(x, y, N, 6, 21) - 0.5f) + 0.05f * RockMesh.Hash(x / 2, y / 2, 22) + 0.03f * RockMesh.Hash(x, y, 23);
            float patch = Step(0.6f, 0.62f, Wn(x, y, N, 4, 24));
            g = Mathf.Lerp(g, g * 0.84f, patch);
            float crack = Mathf.Abs(Wn(x, y, N, 9, 25) - 0.5f);
            if (crack < 0.014f && Wn(x, y, N, 3, 26) > 0.56f) g *= 0.62f;
            return new Color(g * 1.03f, g, g * 0.97f);
        });

        /// <summary>Yellow and black, two pairs to a repeat, scuffed down to the plate.</summary>
        static Texture2D StripePic() => Paint("stripe", 256, 64, (x, y) =>
        {
            bool yellow = ((x + y * 128 / 64) / 64) % 2 == 0;
            var c = yellow ? (Calm.On ? new Color(0.74f, 0.52f, 0.08f) : new Color(1f, 0.7f, 0.05f)) : (Calm.On ? new Color(0.4f, 0.29f, 0.09f) : new Color(0.09f, 0.085f, 0.09f));   // (two yellows, not yellow and black: along a road it goes by thirty times a second)
            float worn = Step(0.66f, 0.76f, Wn(x, y * 4, 256, 17, 31) * 0.6f + Wn(x, y * 4, 256, 41, 32) * 0.4f);
            return Color.Lerp(c, (Calm.On ? new Color(0.4f, 0.34f, 0.24f) : new Color(0.24f, 0.23f, 0.23f)), worn * (Calm.On ? 0.6f : 0.9f));
        });

        /// <summary>Works brick, 4 m to a repeat, black with a century of it, run with damp.</summary>
        static Texture2D BrickPic() => Paint("brick", 512, 512, (x, y) =>
        {
            const int N = 512, H = 32, Wd = 64;
            int row = y / H, xx = (x + (row % 2) * 32) % N, col = xx / Wd, u = xx % Wd, v = y % H;
            bool mortar = u < 4 || v < 4;
            float h = RockMesh.Hash(col, row, 41);
            var c = mortar ? new Color(0.3f, 0.28f, 0.27f) : Color.Lerp(new Color(0.47f, 0.24f, 0.18f), new Color(0.62f, 0.36f, 0.25f), h);
            if (!mortar && RockMesh.Hash(col, row, 42) < 0.12f) c = new Color(0.27f, 0.2f, 0.2f);
            c *= 0.84f + 0.2f * Wn(x, y, N, 60, 43);
            float soot = Step(0.35f, 0.8f, Wn(x, y, N, 4, 44, 2) * 0.6f + Wn(x, y, N, 26, 45, 3) * 0.4f);
            return Color.Lerp(c, new Color(0.15f, 0.135f, 0.14f), soot * 0.55f);
        });

        /// <summary>Corrugated iron, 4 m to a repeat, ribs upright, rust from the nails down.</summary>
        static Texture2D TinPic() => Paint("tin", 256, 256, (x, y) =>
        {
            const int N = 256;
            float rib = 0.5f + 0.5f * Mathf.Sin(x * Mathf.PI * 2f / 16f), g = 0.33f + 0.2f * rib;
            if (y % 128 < 3) g *= 0.55f;
            var c = new Color(g * 0.86f, g * 0.98f, g * 1.06f);
            float rust = Step(0.52f, 0.78f, Wn(x, y, N, 32, 51, 2) * 0.6f + Wn(x, y, N, 9, 52) * 0.4f);
            return Color.Lerp(c, new Color(0.5f, 0.28f, 0.15f) * (0.7f + 0.5f * rib), rust * 0.75f);
        });

        /// <summary>Machine paint, white (a material tints it), 4 m to a repeat: panel seams, rivets, chips down to dark iron, grease runs.</summary>
        static Texture2D ChipPic() => Paint("chips", 512, 512, (x, y) =>
        {
            const int N = 512;
            float g = 0.86f + 0.12f * (Wn(x, y, N, 6, 61) - 0.5f) + 0.05f * (RockMesh.Hash(x, y, 62) - 0.5f);
            int u = x % 256, v = y % 256;
            if (u < 3 || v < 3) g *= 0.45f;
            else if (u < 6 || v < 6) g *= 1.14f;
            int ru = Math.Min(u, 256 - u) - 15, rv = v % 32 - 16, su = u % 32 - 16, sv = Math.Min(v, 256 - v) - 15;
            int q = Math.Min(ru * ru + rv * rv, su * su + sv * sv);
            if (q < 20) g *= 1.13f;
            else if (q < 34) g *= 0.72f;
            var c = new Color(g, g, g);
            float worn = 1f - Mathf.Clamp01(Math.Min(Math.Min(u, 256 - u), Math.Min(v, 256 - v)) / 34f);   // (it goes at the edges first)
            float chip = Step(0.74f, 0.78f, Wn(x, y, N, 19, 63) * 0.5f + Wn(x, y, N, 57, 64) * 0.5f + 0.13f * worn);
            c = Color.Lerp(c, new Color(0.42f, 0.32f, 0.26f), chip * 0.85f);
            float run = Step(0.55f, 0.85f, Wn(x, y, N, 44, 65, 3)) * 0.45f;
            return Color.Lerp(c, c * 0.45f, run);
        });

        static Texture2D RustPic() => Paint("rust", 256, 256, (x, y) =>
        {
            const int N = 256;
            float a = Wn(x, y, N, 7, 71), b = Wn(x, y, N, 25, 72), g = 0.75f + 0.4f * (b - 0.5f) + 0.15f * (RockMesh.Hash(x, y, 73) - 0.5f);
            return Color.Lerp(new Color(0.5f, 0.28f, 0.16f), new Color(0.32f, 0.2f, 0.16f), Step(0.35f, 0.7f, a)) * g;
        });

        /// <summary>The cooling tower's concrete, 8 m to a repeat: its lifts' rings, rain streaks, green slime low down in the joints.</summary>
        static Texture2D ConcPic() => Paint("conc", 512, 512, (x, y) =>
        {
            const int N = 512;
            float g = 0.62f + 0.09f * (Wn(x, y, N, 5, 81) - 0.5f) + 0.05f * (Wn(x, y, N, 50, 82) - 0.5f) + 0.03f * RockMesh.Hash(x, y, 83);
            int v = y % 128, u = x % 256;
            if (v < 4) g *= 0.72f;
            if (u < 2) g *= 0.85f;
            var c = new Color(g, g * 0.98f, g * 0.92f);
            float wet = Step(0.45f, 0.85f, Wn(x, y, N, 52, 84, 2) * 0.65f + Wn(x, y, N, 13, 85, 3) * 0.35f);
            c = Color.Lerp(c, new Color(0.3f, 0.34f, 0.31f), wet * 0.62f);
            float slime = Step(0.3f, 0f, v / 128f) * Step(0.55f, 0.75f, Wn(x, y, N, 9, 86));
            return Color.Lerp(c, new Color(0.26f, 0.38f, 0.22f), slime * 0.6f);
        });

        static Texture2D WoodPic() => Paint("wood", 256, 256, (x, y) =>
        {
            const int N = 256;
            int p = y / 32;
            float g = 0.75f + 0.2f * RockMesh.Hash(p, 0, 91) + 0.22f * (Wn(x, y, N, 6, 92, 64) - 0.5f);
            if (y % 32 < 3) g *= 0.4f;
            if (((x + p * 90) % 128 - 9) * ((x + p * 90) % 128 - 9) + (y % 32 - 16) * (y % 32 - 16) < 8) g *= 0.45f;
            return new Color(0.68f, 0.47f, 0.27f) * g;
        });

        /// <summary>A works window, 4 m to a repeat: iron bars, sixteen dirty panes, a few boarded or gone. The second picture is what shines.</summary>
        static (Texture2D, Texture2D) PanePic()
        {
            float Pane(int x, int y)
            {
                int i = x / 64, j = y / 64, u = x % 64, v = y % 64;
                if (u < 6 || v < 6) return 0f;
                float h = RockMesh.Hash(i, j, 101);
                if (h < 0.09f) return 0.03f;
                float dirt = Wn(x, y, 256, 9, 102) * 0.5f + 0.5f * Mathf.Min(1f, (Math.Min(Math.Min(u - 6, 63 - u), Math.Min(v - 6, 63 - v)) + 5) / 18f);
                return (0.35f + 0.65f * RockMesh.Hash(i, j, 103)) * dirt;
            }
            return (Paint("pane", 256, 256, (x, y) => { float g = Pane(x, y); return g <= 0f ? new Color(0.13f, 0.13f, 0.14f) : new Color(0.25f + 0.3f * g, 0.3f + 0.35f * g, 0.34f + 0.38f * g); }),
                Paint("pane_glow", 256, 256, (x, y) => { float g = Pane(x, y); return new Color(g, g, g); }));
        }

        /// <summary>A shaft of daylight: bright at the top, gone at the bottom and the sides.</summary>
        static Texture2D ShaftPic() => Paint("shaft", 64, 128, (x, y) =>
        {
            float u = Mathf.Abs((x + 0.5f) / 64f * 2f - 1f), v = (y + 0.5f) / 128f;
            float a = Step(1f, 0.35f, u) * Step(0f, 0.75f, v) * (0.85f + 0.15f * Wn(x, 0, 64, 9, 111));
            return new Color(a, a, a, a);
        }, true);

        /// <summary>Colour per corner times cinders, gravel and bits of iron (vertex-lit: takes shadows, casts none).</summary>
        static Material EarthMat()
        {
            var m = new Material(Mats.VertexLit()) { name = "works_earth" };
            m.SetTexture("_BaseMap", Paint("earth", 512, 512, (x, y) =>
            {
                int cx = x / 10, cy = y / 10;
                float best = 1e9f, tone = 0f;
                for (int j = -1; j <= 1; j++)
                    for (int i = -1; i <= 1; i++)
                    {
                        int gx = (cx + i + 51) % 51, gy = (cy + j + 51) % 51;
                        float dx = (cx + i + RockMesh.Hash(gx, gy, 121)) * 10f - x, dy = (cy + j + RockMesh.Hash(gx, gy, 122)) * 10f - y, d = dx * dx + dy * dy;
                        if (d < best) { best = d; tone = RockMesh.Hash(gx, gy, 123); }
                    }
                float g = 0.78f + 0.2f * tone - (tone > 0.93f ? 0.4f : 0f) + 0.05f * RockMesh.Hash(x, y, 124);
                return new Color(g, g * 0.99f, g * 0.97f);
            }));
            m.SetFloat("_Smoothness", 0f);
            return m;
        }
    }
}
