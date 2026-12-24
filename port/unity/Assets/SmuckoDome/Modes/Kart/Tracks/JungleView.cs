using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;
using static SmuckoDome.Modes.Kart.Tracks.ParkView;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// JUNGLE RUINS (track id "jungle", the 2026-12-21 rework): a lost city the rainforest took back. Up the avenue of stone heads,
    /// under a colossal snake, through the river, round and behind the great fall, into the pyramid and down into its vault, along a
    /// flooded tunnel and up out of a sinkhole, home through the swamp. The course and its timed hazards are Core's
    /// <see cref="JungleTrack"/>. This file: the sky, the land, the road; .Solid what stops a kart; .Woods the forest; .River the
    /// water, the cliff and the fall; .Temple the pyramid and its chamber; .Under what's below it; .Snakes; .Places the heads,
    /// the camp, the swamp; .Beasts the animals and people (stand-ins by slot); .Hazards what moves. All of it is made in code.
    /// </summary>
    public sealed partial class JungleView : KitView
    {
        protected override void Define()
        {
            Look["top"] = Col(0.2, 0.5, 0.62);
            Look["horizon"] = Col(0.86, 0.9, 0.62);
            Look["haze"] = Col(0.86, 0.9, 0.62);
            Look["ground"] = Col(0.14, 0.24, 0.1);
            Look["clouds"] = 0.0;
            Look["ambient"] = 1.4;
            Look["sun"] = 2.7;
            Look["sun_color"] = Col(1.0, 0.92, 0.66);
            Look["sun_rot"] = new List<object?> { -48.0, 28.0, 0.0 };
            Look["fog"] = Col(0.7, 0.86, 0.52);
            Look["fog_begin"] = 46.0;
            Look["fog_end"] = 430.0;
            Look["exposure"] = 1.2;
        }

        protected override void BuildScene()
        {
            LandSolid();
            TempleSolid();
            CutSolid();
            CliffSolid();
            SnakeSolid();
            PlacesSolid();
            Woods();   // (its trunks are solid: on every peer)
            if (!Draws)
                return;
            Later(JungleMats);
            Later(Sky);
            Later(Land);
            Later(Country);
            Elsewhere(Road);
            Later(RiverLooks);
            Later(TempleLooks);
            Later(UnderLooks);
            Later(SnakeLooks);
            Later(Places);
            Elsewhere(Undergrowth);
            Later(Beasts);
            Later(HazardLooks);
            Later(Air);
        }

        // ------------------------------------------------------------------ the land

        /// <summary>The land's grid: 2 m cells from here.</summary>
        const float Cell = 2f;
        const int NX = 171, NZ = 191;
        static readonly Vec2 Origin = V(-160, -250);

        static bool Inside(Vec2 p, double by)
            => p.X > Origin.X + by && p.X < Origin.X + (NX - 1) * Cell - by && p.Y > Origin.Y + by && p.Y < Origin.Y + (NZ - 1) * Cell - by;

        double RiverDist(Vec2 p)
        {
            double d = 1e9;
            for (int k = 0; k < JungleTrack.River.Length - 1; k++)
                d = Math.Min(d, Seg(p, JungleTrack.River[k], JungleTrack.River[k + 1]).D);
            return d;
        }

        /// <summary>How deep into a rect p is (0 outside it).</summary>
        static double Within(Rect2 r, Vec2 p)
            => Math.Max(0.0, Math.Min(Math.Min(p.X - r.Position.X, r.End.X - p.X), Math.Min(p.Y - r.Position.Y, r.End.Y - p.Y)));

        /// <summary>Is p in the swamp's country? 0..1.</summary>
        static float Swampy(Vec2 p) => Soft(8, 24, p.Y) * Soft(-12, -22, p.X + 0.35 * (p.Y - 40.0)) + Soft(66, 74, p.Y) * Soft(6, -4, p.X);

        /// <summary>The surface, wherever there's anything on it: Core's river bed, its two deep places, the swamp's black pools (off the
        /// road), a little roll far from the road.</summary>
        double Surf(Vec2 p)
        {
            double y = JungleTrack.BedY * (1.0 - GdMath.SmoothStep(JungleTrack.RiverHalfW, JungleTrack.RiverHalfW + JungleTrack.BankW, RiverDist(p)));
            y -= 4.0 * Soft(0, 3.5, Math.Max(Within(JungleTrack.Pool, p), Within(JungleTrack.Deep, p)));
            float swamp = Swampy(p);   // (the road's distance is the slow part: only in the swamp)
            if (swamp > 0.02f && !JungleTrack.Camp.Grow(3f).HasPoint(p))
            {
                double road = RoadDist(p);
                if (road > 9.0)
                    y -= 0.42 * Soft(9.0, 11.5, road) * Soft(0.4, 0.52, Noise(p, 9f, 7001)) * Math.Min(1f, swamp);
            }
            return y;
        }

        /// <summary>What a kart stands on at p: the surface, or the road under it.</summary>
        double Lie(Vec2 p)
        {
            var (dip, s) = T.DipAt(p);
            return dip != null ? -dip.DepthAt(s) : Surf(p);
        }

        Vector3 L(Vec2 p, double lift = 0.0) => U(p, Lie(p) + lift);

        void LandSolid()
        {
            _cut = new Cut(T, T.Dips[0]);
            var h = new float[NX * NZ];
            for (int iz = 0; iz < NZ; iz++)
                for (int ix = 0; ix < NX; ix++)
                {
                    var p = Origin + V(ix * Cell, iz * Cell);
                    h[iz * NX + ix] = _cut.Dig.Grow(-0.1f).HasPoint(p) ? -14f : (float)Surf(p);
                }
            MeshBuild.HeightField(Root, h, NX, NZ, Cell, Origin);
            Collider(V3(900, 1, 900), V3(0, -18.0, -40));   // (nothing falls for ever)
        }

        // ------------------------------------------------------------------ paints

        Material _earth = null!, _pave = null!, _blocks = null!, _glyphs = null!, _gold = null!, _slab = null!, _goldPlate = null!, _flame = null!, _beam = null!, _beamOut = null!, _cave = null!;

        void JungleMats()
        {
            _earth = new Material(Mats.VertexLit()) { name = "jungle_earth" };
            _earth.SetTexture("_BaseMap", FloorPic());
            _earth.SetFloat("_Smoothness", 0f);
            _pave = Plain("jungle_pave", Color.white, 0.1f);
            _pave.SetTexture("_BaseMap", Paving());
            _slab = Plain("jungle_slab", new Color(0.78f, 0.74f, 0.66f), 0.22f);
            _slab.SetTexture("_BaseMap", Flags());
            _blocks = Plain("jungle_blocks", Color.white, 0.06f);
            _blocks.SetTexture("_BaseMap", BlockPic());
            _glyphs = Plain("jungle_glyphs", Color.white, 0.08f);
            _glyphs.SetTexture("_BaseMap", GlyphPic());
            _gold = Plain("jungle_gold", Color.white, 0.6f, 0.25f);
            _gold.SetTexture("_BaseMap", CoinPic());
            Mats.Glow(_gold, new Color(0.2f, 0.1f, 0.01f));
            _cave = Plain("jungle_cave", Color.white, 0.3f);
            _cave.SetTexture("_BaseMap", CavePic());
            _flame = Mats.Unlit(new Color(1.5f, 1.15f, 0.8f, 0.9f), "jungle_flame", true, true);
            _flame.SetTexture("_BaseMap", FlamePic());
            _goldPlate = Plain("jungle_gold_plate", new Color(1.25f, 0.82f, 0.24f), 0.6f, 0.25f);
            _goldPlate.SetTexture("_BaseMap", GlyphPic());
            Mats.Glow(_goldPlate, new Color(0.16f, 0.08f, 0.01f));
            _beam = Mats.Unlit(new Color(1f, 0.9f, 0.55f, 0.5f), "jungle_beam", true, true);
            _beam.SetTexture("_BaseMap", BeamPic());
            _beamOut = new Material(_beam) { name = "jungle_beam_out" };
        }

        /// <summary>Leaf litter and moss: soft dabs (the ground's own colours are its corners').</summary>
        static Texture2D FloorPic()
        {
            const int N = 512;
            var sheet = new Pics.Sheet<Color>(N * N, px =>
            {
                Pics.Rows(N, y =>
                {
                    for (int x = 0; x < N; x++)
                    {
                        int cx = x / 16, cy = y / 16;
                        float best = 1e9f, tone = 0f;
                        for (int j = -1; j <= 1; j++)
                            for (int i = -1; i <= 1; i++)
                            {
                                int gx = (cx + i + 32) % 32, gy = (cy + j + 32) % 32;
                                float dx = (cx + i + Hs(gx, gy, 7011)) * 16f - x, dy = (cy + j + Hs(gx, gy, 7012)) * 16f - y, d = dx * dx + dy * dy;
                                if (d < best) { best = d; tone = Hs(gx, gy, 7013); }
                            }
                        float g = 0.76f + 0.24f * tone;
                        px[y * N + x] = new Color(g, g, g * 0.96f, 1f);
                    }
                });
                for (int k = 0; k < 230; k++)
                {   // (long leaves lying about, their rib pale)
                    float a = Hs(k, 1, 7014) * 6.28f, l = 10f + 9f * Hs(k, 2, 7014), ca = Mathf.Cos(a), sa = Mathf.Sin(a), t = Hs(k, 5, 7014);
                    int ox = (int)(Hs(k, 3, 7014) * N), oy = (int)(Hs(k, 4, 7014) * N);
                    var c = t < 0.5f ? new Color(0.66f, 0.92f, 0.5f) : t < 0.8f ? new Color(1f, 0.9f, 0.5f) : new Color(0.72f, 0.56f, 0.4f);
                    for (int j = -19; j <= 19; j++)
                        for (int i = -19; i <= 19; i++)
                        {
                            float u = (i * ca + j * sa) / l, v = (-i * sa + j * ca) / (l * 0.34f);
                            if (u * u + Mathf.Abs(v) > 1f)
                                continue;
                            px[((oy + j + N) % N) * N + (ox + i + N) % N] = c * (Mathf.Abs(v) < 0.14f ? 1f : v > 0f ? 0.86f : 0.74f);
                        }
                }
            });
            return Picture_("jungle_floor", N, N, sheet);
        }

        /// <summary>Stones of every shape fitted together (nearest of scattered points), moss in the joints: the causeway.</summary>
        // LARGE: dark joints under the kart, two dozen a second
        static Texture2D Paving() => Stones("jungle_paving", 8, (Calm.On ? new Color(0.64f, 0.58f, 0.43f) : new Color(0.62f, 0.56f, 0.42f)), (Calm.On ? new Color(0.71f, 0.65f, 0.49f) : new Color(0.8f, 0.73f, 0.55f)), (Calm.On ? new Color(0.52f, 0.53f, 0.35f) : new Color(0.17f, 0.25f, 0.09f)), 0.085f, 7021);
        static Texture2D CavePic() => Stones("jungle_cave", 5, (Calm.On ? new Color(0.37f, 0.37f, 0.31f) : new Color(0.3f, 0.3f, 0.26f)), (Calm.On ? new Color(0.45f, 0.44f, 0.37f) : new Color(0.52f, 0.5f, 0.42f)), (Calm.On ? new Color(0.31f, 0.33f, 0.26f) : new Color(0.12f, 0.15f, 0.1f)), 0.05f, 7031);

        static Texture2D Stones(string name, int n, Color lo, Color hi, Color joint, float gap, int seed)
        {
            const int N = 512;
            var sheet = new Pics.Sheet<Color>(N * N, px =>
            {
                Pics.Rows(N, y =>
                {
                    var pts = new RockMesh.Scatter(stackalloc double[50], n, seed, 0.12f, 0.76f);
                    for (int x = 0; x < N; x++)
                    {
                        pts.At(x * (float)n / N, y * (float)n / N);
                        float d1 = pts.D1, d2 = pts.D2, tone = Hs(pts.Gx, pts.Gy, seed + 2);
                        float e = d2 - d1, grain = 0.93f + 0.1f * Hs(x / 3, y / 3, seed + 3);
                        var c = Color.Lerp(lo, hi, tone) * grain * ((Calm.On ? 0.94f : 0.82f) + (Calm.On ? 0.06f : 0.18f) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((e - gap) / 0.12f)));
                        c = Color.Lerp(joint * ((Calm.On ? 0.95f : 0.8f) + (Calm.On ? 0.1f : 0.5f) * Hs(x / 4, y / 4, seed + 4)), c, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((e - gap * 0.5f) / (gap * 0.6f))));
                        c.a = 1f;
                        px[y * N + x] = c;
                    }
                });
            });
            return Picture_(name, N, N, sheet);
        }

        /// <summary>Square flagstones worn at their edges, every fourth one carved: the chamber's floor.</summary>
        static Texture2D Flags()
        {
            const int N = 512;
            var sheet = new Pics.Sheet<Color>(N * N, px =>
            {
                Pics.Rows(N, y =>
                {
                    for (int x = 0; x < N; x++)
                    {
                        int cx = x / 128, cy = y / 128;
                        float u = (x % 128) / 64f - 1f, v = (y % 128) / 64f - 1f, m = Mathf.Max(Mathf.Abs(u), Mathf.Abs(v)), tone = Hs(cx, cy, 7041);
                        float g = (Calm.On ? 0.7f : 0.62f) + (Calm.On ? 0.1f : 0.26f) * tone + (Calm.On ? 0.04f : 0.07f) * Hs(x / 3, y / 3, 7042);
                        if ((cx + 2 * cy) % 4 == 0)
                        {   // (a ring of steps round a disc)
                            float r = Mathf.Sqrt(u * u + v * v);
                            if (r > 0.62f && r < 0.74f || r < 0.2f || m > 0.8f && m < 0.86f || r > 0.3f && r < 0.62f && Mathf.Repeat(Mathf.Atan2(v, u) * 8f / Mathf.PI, 2f) < 0.5f)
                                g *= (Calm.On ? 0.88f : 0.66f);
                        }
                        if (m > 0.955f)
                            g *= (Calm.On ? 0.85f : 0.4f);
                        else if (m > 0.91f)
                            g *= (Calm.On ? 0.95f : 0.85f);
                        px[y * N + x] = new Color(g, g * 0.93f, g * 0.76f, 1f);
                    }
                });
            });
            return Picture_("jungle_flags", N, N, sheet);
        }

        /// <summary>Great squared blocks in courses, stained from above, moss along the joints. 8 courses to the picture.</summary>
        static Texture2D BlockPic()
        {
            const int N = 512, R = 64;
            var sheet = new Pics.Sheet<Color>(N * N, px =>
            {
                Pics.Rows(N, y =>
                {
                    for (int x = 0; x < N; x++)
                    {
                        int row = y / R, off = row % 2 * 64 + (int)(20 * Hs(row, 0, 7051)), bx = (x + off) % N, col = bx / 128;
                        float u = bx % 128, v = y % R, e = Mathf.Min(Mathf.Min(u, 127 - u), Mathf.Min(v, R - 1 - v)), tone = Hs(col, row, 7052);
                        float g = 0.76f + 0.24f * tone + 0.08f * (Hs(x / 3, y / 3, 7053) - 0.5f) + 0.05f * (Hs(x / 10, y / 7, 7054) - 0.5f);
                        if (e < 2.5f) g *= 0.42f;
                        else if (e < 6f) g *= v > R - 8 ? 1.1f : 0.84f;
                        var c = new Color(0.86f * g, 0.77f * g, 0.57f * g, 1f);
                        float moss = Noise(V(x, y), 42f, 7055) * 0.7f + Hs(x / 4, y / 4, 7056) * 0.3f + (e < 7f ? 0.17f : 0f) + (v > R - 14 ? 0.07f : 0f);
                        if (moss > 0.66f)
                            c = Color.Lerp(c, new Color(0.3f, 0.42f, 0.14f) * (0.75f + 0.5f * Hs(x / 3, y / 3, 7057)), Mathf.Clamp01((moss - 0.66f) * 7f));
                        c.a = 1f;
                        px[y * N + x] = c;
                    }
                });
            });
            return Picture_("jungle_blocks", N, N, sheet);
        }

        /// <summary>Carved bands (ours, not anybody's writing): stepped frets, square spirals, rows of eyes, a snake that goes on for
        /// ever, some of the old paint still in them.</summary>
        static Texture2D GlyphPic()
        {
            const int N = 512, R = 128;
            var sheet = new Pics.Sheet<Color>(N * N, px =>
            {
                Pics.Rows(N, y =>
                {
                    for (int x = 0; x < N; x++)
                    {
                        int row = y / R;
                        float v = (y % R) / (float)R, u = (x % 128) / 128f, cut = 0f;
                        int cell = x / 128;
                        Color paint = Color.clear;
                        if (v < 0.07f || v > 0.93f)
                            cut = v < 0.03f || v > 0.97f ? 1f : 0f;
                        else if (row == 0)
                        {   // the stepped fret
                            float w = (v - 0.07f) / 0.86f;
                            int step = (int)(w * 5f);
                            cut = Mathf.Abs(u - 0.5f) * 10f < 5 - step ? 0f : 1f;
                            if (cut > 0f) paint = new Color(0.5f, 0.12f, 0.06f);
                        }
                        else if (row == 1)
                        {   // square spirals
                            float a = Mathf.Abs(u - 0.5f), b = Mathf.Abs(v - 0.5f), m = Mathf.Max(a, b) * 9.5f;
                            cut = (int)m % 2 == 1 && !(u > 0.5f && b < 0.06f + 0.05f * (cell % 2)) ? 1f : 0f;
                            if (cut > 0f && m < 2f) paint = new Color(0.08f, 0.36f, 0.34f);
                        }
                        else if (row == 2)
                        {   // faces: two eyes, a wide mouth full of teeth
                            float fx = Mathf.Abs(u - 0.5f), eye = Mathf.Sqrt((fx - 0.2f) * (fx - 0.2f) + (v - 0.62f) * (v - 0.62f));
                            cut = eye < 0.13f && eye > 0.055f || fx < 0.36f && v > 0.2f && v < 0.36f && (int)(fx * 22f) % 2 == 0 || fx < 0.05f && v > 0.42f && v < 0.56f || fx > 0.44f || v > 0.84f && (int)(u * 12f) % 2 == 0 ? 1f : 0f;
                            if (eye < 0.055f) paint = new Color(0.75f, 0.5f, 0.1f);
                        }
                        else
                        {   // the snake
                            float s = 0.5f + 0.24f * Mathf.Sin(x * Mathf.PI * 2f / 128f), d = Mathf.Abs(v - s);
                            cut = d > 0.13f && d < 0.17f || d < 0.09f && (int)(x / 8f + v * 6f) % 2 == 0 ? 1f : 0f;
                            if (d < 0.13f) paint = new Color(0.12f, 0.36f, 0.14f);
                        }
                        float g = 0.84f + 0.12f * Hs(x / 4, y / 4, 7061) - 0.18f * Noise(V(x, y), 60f, 7062);
                        var c = new Color(0.86f * g, 0.76f * g, 0.55f * g, 1f);
                        if (paint.a > 0f)
                            c = Color.Lerp(c, paint * (0.7f + 0.5f * g), 0.62f * Mathf.Clamp01(1.6f * Noise(V(x, y), 24f, 7063)));
                        c *= 1f - 0.5f * cut;
                        c.a = 1f;
                        px[y * N + x] = c;
                    }
                });
            });
            return Picture_("jungle_glyphs", N, N, sheet);
        }

        /// <summary>Coins on coins.</summary>
        static Texture2D CoinPic()
        {
            const int N = 256;
            var sheet = new Pics.Sheet<Color>(N * N, px =>
            {
                for (int i = 0; i < px.Length; i++)
                    px[i] = new Color(0.5f, 0.27f, 0.04f, 1f);
                for (int k = 0; k < 420; k++)
                {
                    float r = 11f + 5f * Hs(k, 1, 7091), sq = 0.45f + 0.55f * Hs(k, 2, 7091), a = Hs(k, 3, 7091) * 3.14f, ca = Mathf.Cos(a), sa = Mathf.Sin(a), tone = 0.78f + 0.3f * Hs(k, 4, 7091);
                    int ox = (int)(Hs(k, 5, 7091) * N), oy = (int)(Hs(k, 6, 7091) * N);
                    for (int j = -17; j <= 17; j++)
                        for (int i = -17; i <= 17; i++)
                        {
                            float u = (i * ca + j * sa) / r, v = (-i * sa + j * ca) / (r * sq), d = Mathf.Sqrt(u * u + v * v);
                            if (d > 1f)
                                continue;
                            float g = tone * (d > 0.86f ? 0.62f : d > 0.72f ? 1.12f : 0.92f + 0.18f * v);
                            px[((oy + j + N) % N) * N + (ox + i + N) % N] = new Color(Mathf.Min(1f, 1.05f * g), 0.7f * g, 0.17f * g, 1f);
                        }
                }
            });
            return Picture_("jungle_coins", N, N, sheet);
        }

        /// <summary>A tongue of flame: white gold inside, orange out, ragged at its top.</summary>
        static Texture2D FlamePic()
        {
            const int N = 128;
            var sheet = new Pics.Sheet<Color>(N * N, px =>
            {
                Pics.Rows(N, y =>
                {
                    for (int x = 0; x < N; x++)
                    {
                        float v = (y + 0.5f) / N, u = ((x + 0.5f) / N * 2f - 1f) + 0.12f * Mathf.Sin(v * 9f) * v, w = 0.74f * Mathf.Sin(Mathf.PI * Mathf.Pow(Mathf.Clamp01(v * 0.97f + 0.02f), 0.55f));
                        w += 0.16f * v * Mathf.Sin(u * 11f + v * 7f);
                        float d = Mathf.Clamp01(1f - Mathf.Abs(u) / Mathf.Max(0.02f, w)), a = Mathf.SmoothStep(0f, 1f, d * 1.7f) * (1f - 0.55f * v);
                        var c = Color.Lerp(new Color(0.9f, 0.16f, 0.01f), new Color(1f, 0.55f, 0.07f), Mathf.Clamp01(d * 1.8f));
                        c = Color.Lerp(c, new Color(1f, 0.93f, 0.55f), Mathf.Clamp01((d - 0.5f + 0.25f * (1f - v)) * 1.8f));
                        px[y * N + x] = new Color(c.r * a, c.g * a, c.b * a, a);
                    }
                });
            });
            return Picture_("jungle_flame", N, N, sheet, true);
        }

        /// <summary>A shaft of light: bright down its middle, gone at both sides, fading toward its foot (v = 0).</summary>
        static Texture2D BeamPic()
        {
            const int W0 = 64, H0 = 128;
            var sheet = new Pics.Sheet<Color>(W0 * H0, px =>
            {
                Pics.Rows(H0, y =>
                {
                    for (int x = 0; x < W0; x++)
                    {
                        float u = Mathf.Abs((x + 0.5f) / W0 * 2f - 1f), v = (y + 0.5f) / H0;
                        float a = Mathf.SmoothStep(0f, 1f, 1f - u) * Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, v * 2.2f)) * (0.75f + 0.25f * Mathf.Sin(u * 17f)) * Mathf.Min(1f, (1f - v) * 12f);
                        px[y * W0 + x] = new Color(a, a, a, a);
                    }
                });
            });
            return Picture_("jungle_beam", W0, H0, sheet, true);
        }

        // ------------------------------------------------------------------ the sky

        Transform? _sky;

        /// <summary>Our own, close round the camera: hot gold at the horizon through green haze to a deep teal, a few long clouds.</summary>
        void Sky()
        {
            const int Wd = 512, Hd = 256;
            var sheet = new Pics.Sheet<Color>(Wd * Hd, px =>
            {
                Pics.Rows(Hd, y =>
                {
                    for (int x = 0; x < Wd; x++)
                    {
                        float up = y / (Hd - 1f) * 2f - 1f;
                        var c = Color.Lerp(new Color(1.35f, 1.3f, 0.72f), new Color(0.42f, 1.0f, 0.98f), Mathf.Pow(Mathf.Clamp01(up / 0.4f), 0.7f));
                        c = Color.Lerp(c, new Color(0.08f, 0.5f, 0.95f), Mathf.Clamp01((up - 0.35f) / 0.6f));
                        // clouds: soft banks, flat below and lit on top
                        float a = x * Mathf.PI * 2f / Wd;
                        var q = V(Math.Cos(a) * 9.0, Math.Sin(a) * 9.0 + up * 34.0);
                        float n = 0.62f * Noise(q, 3.1f, 7071) + 0.38f * Noise(q, 1.2f, 7072), band = Mathf.Clamp01(1f - Mathf.Abs(up - 0.36f) / 0.26f);
                        c = Color.Lerp(c, Color.Lerp(new Color(0.95f, 1.1f, 0.95f), new Color(1.6f, 1.5f, 1.2f), Mathf.Clamp01((n - 0.5f) * 6f)), Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((n - 0.72f + 0.22f * band) * 9f)) * band);
                        c.a = 1f;
                        px[y * Wd + x] = c;
                    }
                });
            });
            var tex = Pics.Of("jungle_sky", sheet, () => new Texture2D(Wd, Hd, TextureFormat.RGBAHalf, false) { wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp });
            _skyM = new Material(Mats.Unlit(Color.white)) { name = "jungle_sky", renderQueue = 1000 };
            _skyM.SetTexture("_BaseMap", tex);
            _skyM.SetFloat("_ZWrite", 0f);
            _skyM.SetFloat("_Cull", 0f);
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            const int Nu = 32, Nv = 24;
            for (int j = 0; j <= Nv; j++)
                for (int i = 0; i <= Nu; i++)
                {
                    float a = Mathf.PI * j / Nv, b = Mathf.PI * 2f * i / Nu;
                    var p = new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b));
                    v.Add(p * 45f);
                    uv.Add(new Vector2((float)i / Nu, 0.5f + 0.5f * p.y));
                    if (i == Nu || j == Nv)
                        continue;
                    int q = j * (Nu + 1) + i;
                    t.AddRange(new[] { q, q + 1, q + Nu + 2, q, q + Nu + 2, q + Nu + 1 });
                }
            var mesh = new Mesh { name = "jungle sky" };
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals();
            SmuckoDome.Game.World.MeshCheck.Heal(mesh);
            _sky = RockMesh.Put(Root, "sky", mesh, _skyM, false)?.transform;
        }

        Material? _skyM;

        // ------------------------------------------------------------------ the ground

        /// <summary>The ground's colour: moss and litter, bare earth by the road, sand by the river and stones in it, black mud in the
        /// swamp.</summary>
        Color Earth(Vec2 p, double y)
        {
            float n = Noise(p, 8f, 7002), n2 = Noise(p, 21f, 7003), n3 = Noise(p, 2.7f, 7004);
            var c = Color.Lerp(new Color(0.2f, 0.42f, 0.11f), new Color(0.42f, 0.52f, 0.13f), n2);
            c = Color.Lerp(c, new Color(0.42f, 0.3f, 0.15f), Soft(0.5, 0.78, n));
            c *= 0.8f + 0.36f * n3;
            c = Color.Lerp(new Color(0.46f, 0.36f, 0.2f), c, Soft(0.1, 2.4, RoadDist(p) - W * 0.5 + 1.8 * (n3 - 0.5)));
            double r = RiverDist(p);
            c = Color.Lerp(new Color(0.76f, 0.66f, 0.42f) * (0.85f + 0.3f * n3), c, Soft(JungleTrack.RiverHalfW + 3.0, JungleTrack.RiverHalfW + 9.0, r + 4.0 * (n - 0.5)));
            c = Color.Lerp(c, new Color(0.24f, 0.36f, 0.26f), Soft(-0.9, -3.5, y));
            float sw = Swampy(p);
            c = Color.Lerp(c, new Color(0.17f, 0.19f, 0.08f) * (0.8f + 0.5f * n3), 0.75f * Mathf.Min(1f, sw) * Soft(0.4, 3.0, RoadDist(p) - W * 0.5));
            c.a = 1f;
            return c;
        }

        void Sheet(string name, int nu, int nv, Func<int, int, Vec2> at, Func<Vec2, double> high, Func<Vec2, double, Color> tint, float tile, float eps, Func<int, int, bool>? skip)
        {
            var mat = _earth;
            Elsewhere(() =>
            {
                var v = new List<Vector3>(nu * nv);
                var n = new List<Vector3>(nu * nv);
                var c = new List<Color>(nu * nv);
                var uv = new List<Vector2>(nu * nv);
                for (int j = 0; j < nv; j++)
                    for (int i = 0; i < nu; i++)
                    {
                        var p = at(i, j);
                        double y = high(p), gx = (high(p + V(eps, 0)) - high(p - V(eps, 0))) / (2.0 * eps), gz = (high(p + V(0, eps)) - high(p - V(0, eps))) / (2.0 * eps);
                        v.Add(U(p, y));
                        n.Add((U(V(-gx, -gz), 1.0) - U(Vec2.Zero)).normalized);
                        c.Add(tint(p, y));
                        uv.Add(new Vector2(p.X, p.Y) / tile);
                    }
                var t = new List<int>();
                for (int j = 0; j < nv - 1; j++)
                    for (int i = 0; i < nu - 1; i++)
                    {
                        if (skip != null && skip(i, j))
                            continue;
                        int a = j * nu + i, b = a + 1, d = a + nu, e = d + 1;   // (the collider's own diagonal)
                        t.Add(a); t.Add(b); t.Add(e);
                        t.Add(a); t.Add(e); t.Add(d);
                    }
                if (t.Count == 0)
                    return;
                Away.Post(() =>
                {
                    var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                    m.SetVertices(v);
                    m.SetNormals(n);
                    m.SetColors(c);
                    m.SetUVs(0, uv);
                    m.SetTriangles(t, 0);
                    m.RecalculateBounds();
                    RockMesh.Put(Root, name, m, mat, name == "land over the vault");
                });
            });
        }

        void Land()
        {
            const int B = 24;
            for (int z = 0; z < NZ - 1; z += B)
                for (int x = 0; x < NX - 1; x += B)
                {
                    int x0 = x, z0 = z;
                    Vec2 At(int i, int j) => Origin + V((x0 + i) * Cell, (z0 + j) * Cell);
                    Sheet("land", Math.Min(B, NX - 1 - x) + 1, Math.Min(B, NZ - 1 - z) + 1, At, Surf, Earth, 6f, 1f, (i, j) =>
                    {
                        var m = At(i, j) + V(1, 1);
                        return _cut.Dig.HasPoint(m) || JungleTrack.Pyramid.Grow(-4f).HasPoint(m);
                    });
                }
            // over the vault and round the sinkhole: metre by metre, with its hole
            var dig = _cut.Dig;
            Sheet("land over the vault", (int)dig.Size.X + 1, (int)dig.Size.Y + 1, (i, j) => dig.Position + V(i, j), p => Inside(p, 0) ? CutTop(p) : 0.0, Earth, 6f, 0.5f, (i, j) =>
                _cut.Hole[i, j] || _cut.Hole[i + 1, j] || _cut.Hole[i + 1, j + 1] || _cut.Hole[i, j + 1] || JungleTrack.Pyramid.Grow(-4f).HasPoint(dig.Position + V(i + 0.5, j + 0.5)));
        }

        // ------------------------------------------------------------------ the road

        /// <summary>Which way the road goes, s metres round the lap.</summary>
        Vec2 Going(double s) => Vec2.Normalize(T.AtLap((s + 0.6) % T.LapLen) - T.AtLap((s - 0.6 + T.LapLen) % T.LapLen));

        /// <summary>The point s metres round the lap, lat to the right of the middle.</summary>
        Vec2 By(double s, double lat)
        {
            var d = Going(s);
            return T.AtLap((s + T.LapLen) % T.LapLen) + new Vec2(-d.Y, d.X) * (float)lat;
        }

        /// <summary>The nearest point of the road's middle to p.</summary>
        Vec2 OnRoad(Vec2 p)
        {
            double best = 1e9;
            var o = p;
            for (int i = 0; i < Wp.Count; i++)
            {
                Vec2 a = Wp[i], b = Wp[(i + 1) % Wp.Count];
                var r = Seg(p, a, b);
                if (r.D < best)
                {
                    best = r.D;
                    o = Vec2.Lerp(a, b, (float)r.T);
                }
            }
            return o;
        }

        /// <summary>The causeway: fitted stones, broken at the edges, some gone.</summary>
        void Road()
        {
            int n = Wp.Count;
            float hw = (float)W * 0.5f;
            for (int i = 0; i < n; i++)
            {
                Vec2 a = Wp[i], b = Wp[(i + 1) % n], d = Vec2.Normalize(b - a), r = new Vec2(-d.Y, d.X);
                float len = Vec2.Distance(a, b);
                var road = new RockMesh();
                int ns = Math.Max(1, (int)Math.Ceiling(len));
                float Edge(float s, float side) => hw + 0.2f - 0.55f * Noise(a + d * s + r * (side * hw), 1.1f, 7081);
                for (int k = 0; k < ns; k++)
                {
                    float s0 = len * k / ns, s1 = len * (k + 1) / ns;
                    for (int q = 0; q < 8; q++)
                    {
                        float l0 = q == 0 ? -Edge(s0, -1f) : -hw + q * hw * 0.25f, l1 = q == 7 ? Edge(s0, 1f) : -hw + (q + 1) * hw * 0.25f;
                        float m0 = q == 0 ? -Edge(s1, -1f) : l0, m1 = q == 7 ? Edge(s1, 1f) : l1;
                        road.Quad(L(a + d * s0 + r * l0, 0.055), L(a + d * s0 + r * l1, 0.055), L(a + d * s1 + r * m1, 0.055), L(a + d * s1 + r * m0, 0.055), Vector3.up, 7f);
                    }
                }
                Vector3 At(int q, int k) => L(a + V(Math.Cos(q * Math.PI / 12), Math.Sin(q * Math.PI / 12)) * (hw * k / 4f), 0.05);
                for (int k = 0; k < 4; k++)
                    for (int q = 0; q < 24; q++)
                        road.Quad(At(q, k), At(q + 1, k), At(q + 1, k + 1), At(q, k + 1), Vector3.up, 7f);
                road.Commit(Root, "road", _pave, false);
            }
            // kerb stones, fallen every way (none in the river, or indoors)
            var kerb = new Blocks();
            for (double s = 1.0; s < T.LapLen; s += 1.7)
                foreach (float side in new[] { -1f, 1f })
                {
                    int id = (int)(s * 10) * 2 + (side > 0 ? 1 : 0);
                    var p = By(s, side * (W * 0.5 + 0.35 + 0.25 * Hs(id, 1, 7082)));
                    if (Hs(id, 2, 7082) < 0.4f || Indoors(p) || T.DipAt(p).Dip != null || Surf(p) < -0.05 || RoadDist(p) < W * 0.5 + 0.2 || Vec2.Distance(p, Vec2.Zero) < 8f)
                        continue;
                    kerb.At(p).Box(L(p, 0.03), new Vector3(0.5f, 0.22f, 0.9f + 0.6f * Hs(id, 3, 7082)), Hs(id, 4, 7082) < 0.45f ? WildMesh.S.Mossy : WildMesh.S.Ruin,
                        Along(Going(s)) * Quaternion.Euler(9f * (Hs(id, 5, 7082) - 0.5f), 26f * (Hs(id, 6, 7082) - 0.5f), 12f * (Hs(id, 7, 7082) - 0.5f)), 0.4f + 0.35f * Hs(id, 8, 7082));
                }
            kerb.Commit(Root, "kerb stones", false);
        }

        bool Indoors(Vec2 p, float m = 0f) => JungleTrack.Pyramid.Grow(m).HasPoint(p);
        KartShell Shell(string id) => T.Shells.Find(s => s.Id == id)!;
    }
}
