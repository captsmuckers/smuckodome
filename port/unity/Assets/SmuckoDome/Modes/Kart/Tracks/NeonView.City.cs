using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game.World;
using SmuckoDome.Game.World.Signs;
using UnityEngine;
using C = SmuckoDome.Modes.Kart.Tracks.ToyMesh.C;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>NEON CITY's streets: buildings shoulder to shoulder along every open stretch and all round the plaza (solid boxes, the same
    /// on every peer), drawn as dark fronts with lit windows, balconies, tubes of light and pictures built into them; walkways and cables
    /// over the road, flying cars, people on the pavements, steam. No packs needed.</summary>
    public sealed partial class NeonView
    {
        /// <summary>One building: its middle, which way its front looks, across, deep, high.</summary>
        struct House { public Vec2 P, Face; public double Wide, Deep, High; public bool Front; }
        readonly List<House> _houses = new List<House>();

        const double FrontAt = Clear + 1.4;   // (a building's front, from the road's edge)

        /// <summary>Is a box free: off the road (by off), the shortcut, the halls, the arcade machine, the grid and the other houses?</summary>
        bool HouseOk(House h, double off)
        {
            // (the cheap questions first: this is asked some thousands of times as the track loads, on the server too)
            float reach = new Vec2((float)h.Wide, (float)h.Deep).Length() * 0.5f;
            foreach (var o in _houses)
                if (Vec2.Distance(o.P, h.P) < reach + new Vec2((float)o.Wide, (float)o.Deep).Length() * 0.5f && Overlap(h, o))
                    return false;
            foreach (var r in NoScenery)
                if (r.Grow(1.4f).HasPoint(h.P))
                    return false;
            if (RoadDist(h.P) < W * 0.5 + off + Math.Min(h.Wide, h.Deep) * 0.5)
                return false;
            var across = new Vec2(-h.Face.Y, h.Face.X);
            int nx = Math.Max(1, (int)Math.Ceiling(h.Wide / 2.0)), nz = Math.Max(1, (int)Math.Ceiling(h.Deep / 2.0));
            for (int i = 0; i <= nx; i++)
                for (int j = 0; j <= nz; j++)
                {
                    var p = h.P + across * (float)(h.Wide * ((double)i / nx - 0.5)) + h.Face * (float)(h.Deep * ((double)j / nz - 0.5));
                    if (RoadDist(p) < W * 0.5 + off || ByArcade(p, 0.4))
                        return false;
                    foreach (var sc in T.Shortcuts)
                        for (int k = 0; k < sc.Pts.Count - 1; k++)
                            if (Seg(p, sc.Pts[k], sc.Pts[k + 1]).D < LoungeHalf + 1.2)
                                return false;
                    foreach (var r in NoScenery)
                        if (r.Grow(1.4f).HasPoint(p))
                            return false;
                    if (Math.Abs(p.X) < W * 0.5 + 9.0 && p.Y > -6.0f && p.Y < 50.0f || p.Y > 128.0f)
                        return false;
                }
            return true;
        }

        static bool Overlap(House a, House b)
        {
            var d = b.P - a.P;
            foreach (var h in new[] { a, b })
                foreach (var ax in new[] { h.Face, new Vec2(-h.Face.Y, h.Face.X) })
                {
                    double R(House q) => Math.Abs(Vec2.Dot(q.Face, ax)) * q.Deep * 0.5 + Math.Abs(Vec2.Dot(new Vec2(-q.Face.Y, q.Face.X), ax)) * q.Wide * 0.5;
                    if (Math.Abs(Vec2.Dot(d, ax)) > R(a) + R(b) - 0.05)
                        return false;
                }
            return true;
        }

        /// <summary>Every building of the town, solid: the fronts first, then rows behind them wherever there's room.</summary>
        void Town()
        {
            var rng = new GodotRng(7201);
            bool Try(Vec2 foot, Vec2 face, double wide, double deep, double high, bool front, double off)
            {
                var h = new House { P = foot - face * (float)(deep * 0.5), Face = face, Wide = wide, Deep = deep, High = high, Front = front };
                if (!HouseOk(h, off))
                    return false;
                _houses.Add(h);
                Collider(V3(wide, high, deep), W3(h.P, high * 0.5), YawDeg(face));
                for (double x = -wide * 0.5 + 2.0; x <= wide * 0.5 - 1.0; x += 3.0)
                    Claim(h.P + new Vec2(-face.Y, face.X) * (float)x, Math.Min(deep * 0.5, 4.0));
                return true;
            }
            // round the plaza, shoulder to shoulder, looking in
            for (double a = -40.0; a < 215.0; a += 2.0)
            {
                var d = V(Math.Sin(a * Math.PI / 180.0), -Math.Cos(a * Math.PI / 180.0));
                double wide = 11.0 + 3.0 * RockMesh.Hash((int)a, 1, 7341), high = 17.0 + 26.0 * RockMesh.Hash((int)a, 2, 7341);
                if (Try(NeonTrack.RingC + d * (float)(NeonTrack.RingR + W * 0.5 + FrontAt + 1.2), -d, wide, 10.0, high, true, Clear + 0.6))
                    a += 14.0;
            }
            // along both sides of every stretch: wide and deep if there's room, else thinner
            foreach (double side in new[] { -1.0, 1.0 })
                for (double s = 2.0; s < T.LapLen; s += 1.0)
                {
                    Vec2 p = T.AtLap(s), f = Vec2.Normalize(T.AtLap(Math.Min(T.LapLen - 0.01, s + 0.5)) - T.AtLap(s - 0.5)), n = new Vec2(-f.Y, f.X) * (float)side;
                    if (Vec2.Distance(p, NeonTrack.RingC) < NeonTrack.RingR + 5.0)
                        continue;
                    if (Math.Abs(p.X) < 1.0f && p.Y < (n.X > 0f ? -52.0f : -66.0f) && p.Y > -80.0f)
                        continue;   // (the last of the boulevard stays open: the casino's name and Lilith's screen are seen from the grid)
                    double wide = rng.RandfRange(10.0f, 14.0f), high = rng.RandfRange(15.0f, 40.0f);
                    // (each begins where the last one ended, so a wide one isn't beaten to its place by a thin one)
                    foreach (var (w, d) in new[] { (wide, 9.0), (wide, 6.0), (8.0, 6.0), (6.4, 4.0) })
                        if (s + w < T.LapLen && Try(T.AtLap(s) + f * (float)(w * 0.5) + n * (float)(W * 0.5 + FrontAt), -n, w, d, high, true, Clear + 0.3))
                        {
                            s += w - 0.9;
                            break;
                        }
                }
            // behind them: taller, two more rows deep
            foreach (double off in new[] { 24.0, 38.0, 54.0 })
                foreach (double side in new[] { -1.0, 1.0 })
                    for (double s = 2.0; s < T.LapLen; s += 3.0)
                    {
                        Vec2 p = T.AtLap(s), f = Vec2.Normalize(T.AtLap(Math.Min(T.LapLen - 0.01, s + 0.5)) - T.AtLap(s - 0.5)), n = new Vec2(-f.Y, f.X) * (float)side;
                        Try(p + n * (float)off, -n, rng.RandfRange(11.0f, 16.0f), 11.0, rng.RandfRange(30.0f, 66.0f), false, 14.0);
                    }
        }

        // ------------------------------------------------------------------ the fronts

        static readonly Material?[] _fronts = new Material?[3];

        static NeonView() => Pics.Dropped += () =>
        {
            _made.Clear();
            Array.Clear(_fronts, 0, _fronts.Length);
        };

        /// <summary>A front's picture, 8 x 8 windows of 3 x 3.2 m: dark wall, some of them lit, blinds half down, somebody standing there. Its own
        /// light (unlit): the look of a wall at night is its windows.</summary>
        static Material Front(int style)
        {
            if (_fronts[style] != null)
                return _fronts[style]!;
            const int N = 512, Cell = 64;
            Color wall = new[] { new Color(0.115f, 0.085f, 0.2f), new Color(0.17f, 0.075f, 0.15f), new Color(0.07f, 0.12f, 0.2f) }[style];
            Color[] lamps = { new Color(1f, 0.66f, 0.3f), new Color(1f, 0.5f, 0.24f), new Color(0.95f, 0.25f, 0.5f), new Color(0.35f, 0.75f, 0.95f), new Color(0.6f, 0.32f, 0.95f) };
            float x0 = new[] { 0.16f, 0.06f, 0.3f }[style], y0 = new[] { 0.2f, 0.3f, 0.08f }[style], y1 = new[] { 0.84f, 0.8f, 0.94f }[style];
            var t = Pic("neon_front" + style, N, (x, y) =>
            {
                int i = x / Cell, j = y / Cell;
                float u = (x % Cell + 0.5f) / Cell, v = (y % Cell + 0.5f) / Cell;
                float grain = 0.85f + 0.3f * RockMesh.Hash(x / 2, y / 2, 7351);
                bool pane = u > x0 && u < 1f - x0 && v > y0 && v < y1;
                if (!pane)
                    return Solid(wall * grain * (v < 0.06f ? 1.9f : u < 0.03f ? 0.5f : 1f));
                if (Mathf.Abs(u - 0.5f) < 0.02f || Mathf.Abs(v - Mathf.Lerp(y0, y1, 0.7f)) < 0.015f || u < x0 + 0.03f || u > 1f - x0 - 0.03f)
                    return Solid(wall * 0.4f);
                float on = RockMesh.Hash(i, j, 7352 + style);
                if (on > 0.66f)
                    return Solid(Color.Lerp(new Color(0.06f, 0.06f, 0.14f), new Color(0.24f, 0.11f, 0.32f), v));   // (dark: the sky in the glass)
                var lamp = lamps[(int)(RockMesh.Hash(i, j, 7360 + style) * 4.99f)];
                float k = 0.6f + 0.6f * (v - y0) / (y1 - y0);
                if (v > Mathf.Lerp(y1, y0, RockMesh.Hash(i, j, 7371) * 0.8f))
                    k *= 0.55f + 0.2f * (Mathf.Repeat(v * 26f, 1f) < 0.5f ? 1f : 0f);   // (a blind)
                // somebody at the window
                float px = u - 0.35f - 0.3f * RockMesh.Hash(i, j, 7372), py = v - y0;
                if (RockMesh.Hash(i, j, 7373) < 0.3f && (px * px + (py - 0.36f) * (py - 0.36f) < 0.0035f || Mathf.Abs(px) < 0.085f - 0.1f * Mathf.Max(0f, py - 0.2f) && py < 0.3f))
                    k *= 0.12f;
                return Solid(lamp * k);
            });
            var m = Mats.Unlit(Color.white, "neon_front" + style);
            m.SetTexture("_BaseMap", t);
            return _fronts[style] = m;
        }

        static Color Solid(Color c) => new Color(c.r, c.g, c.b, 1f);

        const float CellW = 3f, CellH = 3.2f, ShopHigh = 5.4f;

        /// <summary>A wall of windows w x h on a plane, whole windows, its picture begun at a cell of its own.</summary>
        static void Windows(RockMesh m, Vector3 foot, Vector3 right, Vector3 n, float w, float h, int seed)
        {
            float u0 = (int)(RockMesh.Hash(seed, 1, 7381) * 8f), v0 = (int)(RockMesh.Hash(seed, 2, 7381) * 8f), cols = Mathf.Max(1f, Mathf.Round(w / CellW)), rows = h / CellH;
            int a = m.Vertex(foot - right * w * 0.5f, n, new Vector2(u0, v0) / 8f, 1f), b = m.Vertex(foot + right * w * 0.5f, n, new Vector2(u0 + cols, v0) / 8f, 1f);
            int c = m.Vertex(foot + right * w * 0.5f + Vector3.up * h, n, new Vector2(u0 + cols, v0 + rows) / 8f, 1f), d = m.Vertex(foot - right * w * 0.5f + Vector3.up * h, n, new Vector2(u0, v0 + rows) / 8f, 1f);
            if (Vector3.Dot(Vector3.Cross(right, Vector3.up), n) > 0f)
            {
                m.Index(a, b, c);
                m.Index(a, c, d);
            }
            else
            {
                m.Index(a, c, b);
                m.Index(a, d, c);
            }
        }

        readonly Dictionary<string, List<(Vec2 P, int K)>> _used = new Dictionary<string, List<(Vec2, int)>>();

        /// <summary>One of n of a kind for the house at p: the one whose last like is furthest off (from `first` on, if they're all new).</summary>
        int Fresh(string kind, int n, Vec2 p, int first)
        {
            if (!_used.TryGetValue(kind, out var l))
                _used[kind] = l = new List<(Vec2, int)>();
            int best = first % n;
            float far = -1f;
            for (int q = 0; q < n; q++)
            {
                int k = (first + q) % n;
                float d = 1e9f;
                foreach (var o in l)
                    if (o.K == k)
                        d = Mathf.Min(d, Vec2.Distance(o.P, p));
                if (d > far)
                    (far, best) = (d, k);
            }
            l.Add((p, best));
            return best;
        }

        static readonly string[] Clips = { "vw_cocktail", "vw_cat", "vw_kart" };

        void TownLooks()
        {
            if (!Draws)
                return;
            _kit ??= new SignKit(Root, 7203);
            var stone = Lit("ledge", new Color(0.24f, 0.2f, 0.33f), 0.35f);
            var iron = Lit("balcony", new Color(0.05f, 0.05f, 0.07f), 0.5f, 0.4f);
            var warm = Glows("room", 1.5f, 0.75f, 0.28f);
            var h = new Heap();
            int k = 0, shops = 0;
            foreach (var b in _houses)
            {
                k++;
                float H(int q) => RockMesh.Hash(k, q, 7391);
                Vector3 f = Dir(b.Face), r = Vector3.Cross(Vector3.up, f), foot = U(b.P);
                float w = (float)b.Wide, d = (float)b.Deep, hi = (float)b.High, low = b.Front ? ShopHigh : 0f;
                var rot = Quaternion.LookRotation(f, Vector3.up);
                Vector3 L(float x, float y, float z) => foot + r * x + Vector3.up * y + f * (d * 0.5f + z);
                var glass = h.Of(Front(k % 3));
                // some step back near the top
                float body = H(1) < 0.45f && hi > 24f ? hi * 0.72f : hi;
                void Tower_(float y0, float y1, float grow)
                {
                    float w1 = w + grow * 2f, d1 = d + grow * 2f;
                    Windows(glass, foot + f * d1 * 0.5f + Vector3.up * y0, r, f, w1, y1 - y0, k * 5);
                    Windows(glass, foot - f * d1 * 0.5f + Vector3.up * y0, r, -f, w1, y1 - y0, k * 5 + 1);
                    Windows(glass, foot + r * w1 * 0.5f + Vector3.up * y0, f, r, d1, y1 - y0, k * 5 + 2);
                    Windows(glass, foot - r * w1 * 0.5f + Vector3.up * y0, f, -r, d1, y1 - y0, k * 5 + 3);
                    h.Box(stone, foot + Vector3.up * (y1 + 0.25f), new Vector3(w1 + 0.5f, 0.5f, d1 + 0.5f), rot);
                }
                Tower_(low, body, 0f);
                if (body < hi)
                    Tower_(body + 0.5f, hi, -Mathf.Min(1.6f, d * 0.2f));
                // on the roof: tanks, a mast with a red light, a ring of light round the top of some
                var top = foot + Vector3.up * (hi + 0.5f);
                h.Box(iron, top + r * (w * 0.2f) + Vector3.up * 0.9f, new Vector3(2.4f, 1.8f, 2.0f), rot);
                if (H(2) < 0.4f)
                {
                    h.Box(iron, top - r * (w * 0.2f) + Vector3.up * 3f, new Vector3(0.16f, 6f, 0.16f));
                    h.Box(Tube(0), top - r * (w * 0.2f) + Vector3.up * 6.1f, Vector3.one * 0.3f);
                }
                var tube = Tube((int)(H(3) * 5.99f));
                if (H(4) < 0.5f)
                    foreach (float s in new[] { -1f, 1f })
                    {
                        h.Box(tube, foot + r * s * (w * 0.5f + 0.06f) + f * (d * 0.5f + 0.06f) + Vector3.up * ((low + body) * 0.5f), new Vector3(0.14f, body - low, 0.14f), rot);
                        h.Box(tube, foot + Vector3.up * (body - 0.4f) + f * s * (d * 0.5f + 0.06f), new Vector3(w, 0.14f, 0.14f), rot);
                    }
                if (!b.Front)
                    continue;
                // the ground floor: a wall, and a bar or a shop let into it
                h.Box(stone, foot + Vector3.up * (low * 0.5f), new Vector3(w, low, d), rot);
                h.Box(stone, L(0, low, 0.35f), new Vector3(w + 0.1f, 0.3f, 0.8f), rot);
                shops++;
                if (w > 6f)
                    _kit.ShopFront(SignKit.Shops[Fresh("shop", SignKit.Shops.Length, b.P, shops * 3)], L(0, 0, 0), f, w - 0.6f, shops % 3 != 1);
                else
                    h.Box(warm, L(0, 1.9f, 0.03f), new Vector3(w * 0.6f, 2.4f, 0.06f), rot).Box(iron, L(0, 1.9f, 0.08f), new Vector3(0.12f, 2.4f, 0.1f), rot);
                // (its back is on a road of its own: a front there too)
                if (w > 6f && RoadDist(b.P - b.Face * (float)(b.Deep * 0.5)) < W * 0.5 + 6.0)
                    _kit.ShopFront(SignKit.Shops[Fresh("shop", SignKit.Shops.Length, b.P, shops * 3 + 5)], foot - f * (d * 0.5f), -f, w - 0.6f);
                // what the front carries: one lit picture in the wall, sized to it, in a frame of its own; or balconies
                float wide = w - 1.6f, y = low + 1.0f;
                int kind = w < 6f ? 4 : shops % 5;
                switch (kind)
                {
                    case 0:   // a screen as wide as the house
                        float sw = Mathf.Min(wide, body - low - 2.5f);
                        h.Box(iron, L(0, y + sw * 0.5f, 0.25f), new Vector3(sw + 0.9f, sw + 0.9f, 0.5f), rot);
                        string clip = Clips[Fresh("clip", Clips.Length, b.P, shops)];
                        _kit.Video(clip, L(0, y, 0.42f), f, sw, sw);
                        break;
                    case 1:   // one big neon picture on a dark panel, up the front
                        float ph = Mathf.Min(wide * 0.8f, body - low - 3f);
                        h.Box(iron, L(0, y + ph * 0.55f, 0.12f), new Vector3(wide * 0.92f, ph * 1.15f, 0.24f), rot);
                        h.Box(tube, L(0, y + ph * 1.13f, 0.2f), new Vector3(wide * 0.92f, 0.12f, 0.2f), rot).Box(tube, L(0, y - ph * 0.03f, 0.2f), new Vector3(wide * 0.92f, 0.12f, 0.2f), rot);
                        _kit.Neon(Pictures[Fresh("picture", Pictures.Length, b.P, shops * 5)], L(0, y + ph * 0.05f, 0.2f), f, ph);
                        break;
                    case 2:   // a painted board, lit, between two rows of windows
                        float bw = Mathf.Min(wide, 11f);
                        h.Box(iron, L(0, y + bw * 0.27f, 0.12f), new Vector3(bw + 0.6f, bw * 0.55f + 0.6f, 0.24f), rot);
                        _kit.Billboard(SignKit.Billboards[Fresh("board", SignKit.Billboards.Length, b.P, shops)], L(0, y, 0.1f), f, bw, 0f);
                        break;
                    case 3:   // a board of big lamps with one of the machine's own pictures on it
                        int art = new[] { 0, 1, 2, 3, 4, 8, 9 }[Fresh("lamps", 7, b.P, shops)];
                        float bh = Mathf.Min(wide, body - low - 3f), cube = bh / 15.5f;
                        h.Box(iron, L(0, y + bh * 0.5f, 0.12f), new Vector3(bh, bh, 0.24f), rot);
                        var lamps = PixelArt(Root, art, cube);
                        lamps.localPosition = L(0, y + bh * 0.5f, 0.3f);
                        lamps.localRotation = rot;
                        break;
                    default:   // balconies: a slab, a rail, a door with the light on, somebody's drink on the ledge
                        for (int q = 0; q < 6; q++)
                            for (float x = -w * 0.5f + 2f; x <= w * 0.5f - 1.5f; x += 3.6f)
                            {
                                float yb = low + 0.8f + CellH * q;
                                if (yb > body - 4f || RockMesh.Hash(k * 16 + q, (int)(x * 4f), 7401) < 0.3f)
                                    continue;
                                h.Box(stone, L(x, yb, 0.55f), new Vector3(2.8f, 0.18f, 1.1f), rot);
                                h.Box(warm, L(x, yb + 1.2f, 0.04f), new Vector3(1.0f, 2.2f, 0.06f), rot);
                                h.Box(iron, L(x, yb + 1.05f, 1.08f), new Vector3(2.8f, 0.08f, 0.08f), rot);
                                for (float bx = -1.3f; bx < 1.4f; bx += 0.43f)
                                    h.Box(iron, L(x + bx, yb + 0.55f, 1.08f), new Vector3(0.05f, 0.95f, 0.05f), rot);
                            }
                        break;
                }
                // its colour lies on the wet ground in front of it
                Smear(L(0, 0, (float)FrontAt + 1.5f), f, w * 0.38f, 6.5f, Neons[(int)(H(3) * 5.99f)], 0.34f);
                if (k % 24 == 0)
                    h.Put(Root, "town");   // (so what's behind isn't drawn)
            }
            h.Put(Root, "town");
            Overhead();
            Crowds();
            FlyingCars();
        }

        // ------------------------------------------------------------------ reflections

        readonly Dictionary<int, Material> _smears = new Dictionary<int, Material>();

        /// <summary>A soft pool of colour on wet ground at p, long toward `way`: what a sign or a lamp leaves on it.</summary>
        void Smear(Vector3 p, Vector3 way, float half, float len, Rgba c, float a)
        {
            if (!Draws)
                return;
            int key = ((int)(c.R * 15f) << 12) + ((int)(c.G * 15f) << 8) + ((int)(c.B * 15f) << 4) + (int)(a * 15f);
            if (!_smears.TryGetValue(key, out var m))
            {
                m = Mats.Unlit(new Color(c.R, c.G, c.B, a), "neon_smear", true, true);
                m.SetTexture("_BaseMap", Soft());
                _smears[key] = m;
            }
            var g = RockMesh.Put(Root, "smear", SoftPuff.Quad, m, false);
            if (g == null)
                return;
            g.transform.localPosition = new Vector3(p.x, p.y + 0.075f, p.z);
            g.transform.localRotation = Quaternion.LookRotation(Vector3.down, way);
            g.transform.localScale = new Vector3(half, len, 1f);
        }

        /// <summary>A soft round spot, white, its light in alpha and colour both.</summary>
        static Texture2D Soft() => Pics.Find("neon_soft") ?? Pic("neon_soft", 64, (x, y) =>
        {
            float r = new Vector2((x + 0.5f) / 32f - 1f, (y + 0.5f) / 32f - 1f).magnitude, k = Mathf.Clamp01(1f - r);
            k = k * k * (3f - 2f * k);
            return new Color(1f, 1f, 1f, k);
        });

        // ------------------------------------------------------------------ over the road

        /// <summary>Walkways from house to house with people's light in them, cables, and lamps on wires.</summary>
        void Overhead()
        {
            var iron = Lit("balcony", new Color(0.05f, 0.05f, 0.07f), 0.5f, 0.4f);
            var glass = Glows("walkway", 0.35f, 0.75f, 1.0f);
            var h = new Heap();
            float reach = (float)(W * 0.5 + FrontAt) + 0.4f;
            // (off the dancer's stretch of the boulevard: she's thirty metres tall)
            foreach (var (s, y, wide) in new[] { (17.0, 14f, 3.2f), (57.0, 23f, 3.6f), (T.LapLen - 24.0, 14f, 3.2f) })
            {
                Vec2 p = T.AtLap(s), f = Vec2.Normalize(T.AtLap(s + 0.5) - T.AtLap(s - 0.5));
                if (Math.Abs(p.X) < 1.0f && p.Y > -6.0f && p.Y < 50.0f)
                    continue;
                var q = Turned(f);
                Vector3 o = U(p) + Vector3.up * y;
                h.Box(iron, o, new Vector3(reach * 2f, 0.4f, wide), q).Box(iron, o + Vector3.up * 3f, new Vector3(reach * 2f, 0.3f, wide + 0.4f), q);
                foreach (float z in new[] { -0.5f, 0.5f })
                {
                    h.Box(glass, o + q * new Vector3(0, 2.7f, z * wide), new Vector3(reach * 2f, 0.12f, 0.1f), q).Box(Tube(z < 0 ? 0 : 1), o + q * new Vector3(0, -0.1f, z * (wide + 0.1f)), new Vector3(reach * 2f, 0.16f, 0.08f), q);
                    for (float x = -reach; x <= reach; x += reach / 5f)
                        h.Box(iron, o + q * new Vector3(x, 1.5f, z * wide), new Vector3(0.12f, 3f, 0.12f), q);
                }
            }
            // cables: sagging lines across, every one with a few lamps
            int k = 0;
            for (double s = 8.0; s < T.LapLen - 4.0; s += 8.5)
            {
                k++;
                Vec2 p = T.AtLap(s), f = Vec2.Normalize(T.AtLap(s + 0.5) - T.AtLap(s - 0.5)), n = new Vec2(-f.Y, f.X);
                bool indoors = ByArcade(p, 1.0) || Vec2.Distance(p, NeonTrack.RingC) < NeonTrack.RingR + 4.0 || T.DipAt(p).Dip != null || Math.Abs(p.X) < 1.0f && (p.Y > -8.0f && p.Y < 50.0f || p.Y < -26.0f && p.Y > -82.0f);
                foreach (var r in NoScenery)
                    indoors |= r.Grow(2f).HasPoint(p);
                if (indoors)
                    continue;
                float y = 9f + 3f * RockMesh.Hash(k, 1, 7411), skew = 5f * (RockMesh.Hash(k, 2, 7411) - 0.5f);
                Vector3 a = U(p + n * reach + f * skew) + Vector3.up * y, b = U(p - n * reach - f * skew) + Vector3.up * (y + 1.5f);
                var was = a;
                for (int j = 1; j <= 8; j++)
                {
                    float u = j / 8f;
                    var at = Vector3.Lerp(a, b, u) + Vector3.down * (1.6f * 4f * u * (1f - u));
                    h.Box(iron, (was + at) * 0.5f, new Vector3(0.05f, 0.05f, (at - was).magnitude), Quaternion.LookRotation(at - was));
                    if (k % 2 == 0 && j < 8)
                        h.Box(Tube(k + j % 2), at + Vector3.down * 0.25f, new Vector3(0.22f, 0.32f, 0.22f));
                    was = at;
                }
            }
            h.Put(Root, "overhead");
        }

        // ------------------------------------------------------------------ people

        /// <summary>People out for the night, close to the fronts, clear of where a kart can go: smokers, drinkers, umbrellas.</summary>
        void Crowds()
        {
            var brolly = Mats.Unlit(new Color(0.6f, 0.85f, 1f, 0.22f), "neon_brolly", true);
            var phone = Glows("phone", 0.8f, 1.3f, 1.6f);
            var iron = Lit("balcony", new Color(0.05f, 0.05f, 0.07f), 0.5f, 0.4f);
            var h = new Heap();
            var crowd = new CrowdMesh();
            Color[] coats = { new Color(0.12f, 0.1f, 0.16f), new Color(0.35f, 0.04f, 0.1f), new Color(0.1f, 0.14f, 0.3f), new Color(0.3f, 0.1f, 0.34f), new Color(0.05f, 0.24f, 0.26f), new Color(0.42f, 0.28f, 0.1f) };
            int k = 0;
            foreach (var b in _houses)
            {
                if (!b.Front)
                    continue;
                var r = new Vec2(-b.Face.Y, b.Face.X);
                for (double x = -b.Wide * 0.5 + 1.0; x < b.Wide * 0.5 - 0.6; x += 1.15)
                {
                    k++;
                    if (RockMesh.Hash(k, 1, 7421) < 0.45f)
                        continue;
                    var p = b.P + b.Face * (float)(b.Deep * 0.5 + 1.15 + 0.25 * RockMesh.Hash(k, 2, 7421)) + r * (float)x;
                    if (RoadDist(p) < W * 0.5 + 2.6 || AtTheMachine(p))
                        continue;
                    var turn = Quaternion.Euler(0, 220f * (RockMesh.Hash(k, 3, 7421) - 0.5f), 0) * Dir(b.Face);
                    crowd.Person(U(p), turn, k * 7 + 3, false, coats[k % coats.Length], null, 0, true);
                    if (k % 4 == 0)
                    {
                        var m = h.Of(brolly);
                        var top = U(p) + Vector3.up * 2.35f;
                        for (int q = 0; q < 8; q++)
                        {
                            float a0 = q * Mathf.PI / 4f, a1 = a0 + Mathf.PI / 4f;
                            Vector3 A = new Vector3(Mathf.Cos(a0) * 0.75f, -0.32f, Mathf.Sin(a0) * 0.75f), B = new Vector3(Mathf.Cos(a1) * 0.75f, -0.32f, Mathf.Sin(a1) * 0.75f);
                            m.Tri(top, top + A, top + B, Vector3.up);
                            h.Box(Tube(k / 4), top + (A + B) * 0.5f, new Vector3(0.03f, 0.03f, 0.58f), Quaternion.LookRotation(B - A));
                        }
                        h.Box(iron, top + Vector3.down * 0.6f, new Vector3(0.03f, 1.2f, 0.03f));
                    }
                    else if (k % 4 == 1)
                        h.Box(phone, U(p) + turn * 0.32f + Vector3.up * 1.28f, new Vector3(0.09f, 0.15f, 0.02f), Quaternion.LookRotation(turn) * Quaternion.Euler(-30f, 0, 0));
                }
                if (k > 60 && crowd.People > 60)
                {
                    crowd.Commit(Root, "street crowd");
                    crowd = new CrowdMesh();
                }
            }
            crowd.Commit(Root, "street crowd");
            h.Put(Root, "umbrellas");
        }

        // ------------------------------------------------------------------ traffic overhead

        readonly List<(Transform T, Vector3 A, Vector3 B, float Speed, float Phase)> _flyers = new List<(Transform, Vector3, Vector3, float, float)>();

        /// <summary>Cars in the air, in lanes between the roofs, and a few parked on the ground by the fronts.</summary>
        void FlyingCars()
        {
            Transform Car(int k, Transform? parent)
            {
                var g = new GameObject("flying car").transform;
                g.SetParent(parent ?? Root, false);
                C c = new[] { C.Wine, C.Navy, C.Purple, C.Teal, C.Dark, C.Gold }[k % 6];
                new ToyMesh().Box(new Vector3(0, 0.55f, 0), new Vector3(2.0f, 0.6f, 4.6f), c).Box(new Vector3(0, 1.05f, -0.3f), new Vector3(1.6f, 0.5f, 2.2f), C.Glass).Box(new Vector3(0, 1.34f, -0.35f), new Vector3(1.5f, 0.1f, 1.7f), c)
                    .Box(new Vector3(-1.1f, 0.4f, -1.5f), new Vector3(0.5f, 0.5f, 1.3f), C.Dark).Box(new Vector3(1.1f, 0.4f, -1.5f), new Vector3(0.5f, 0.5f, 1.3f), C.Dark).Put(g, "body", false);
                new Heap().Box(Glows("car_front", 2.6f, 2.5f, 2.0f), new Vector3(0, 0.6f, 2.32f), new Vector3(1.7f, 0.12f, 0.06f)).Box(Tube(0), new Vector3(0, 0.65f, -2.32f), new Vector3(1.8f, 0.12f, 0.06f))
                    .Box(Tube(k), new Vector3(0, 0.2f, 0), new Vector3(1.5f, 0.06f, 3.8f)).Put(g, "lights");
                return g;
            }
            for (int k = 0; k < 18; k++)
            {
                int lane = k % 6;
                float y = 24f + 5f * lane, off = 5f * (lane % 2 == 0 ? 1f : -1f);
                bool ns = lane < 3;
                float at = ns ? new[] { 0f, 27f, 122f }[lane] : new[] { -36f, 20f, -9f }[lane - 3];
                Vector3 a = ns ? U(V(at + off, 170), y) : U(V(-90, at + off), y), b = ns ? U(V(at + off, -190), y) : U(V(210, at + off), y);
                if (k % 2 == 1)
                    (a, b) = (b, a);
                var car = Car(k, null);
                car.localRotation = Quaternion.LookRotation(b - a);
                _flyers.Add((car, a, b, 17f + 6f * RockMesh.Hash(k, 1, 7431), RockMesh.Hash(k, 2, 7431)));
            }
        }

        void CityFrame(double t)
        {
            foreach (var (car, a, b, v, ph) in _flyers)
                car.localPosition = Vector3.Lerp(a, b, (float)((t * v / (b - a).magnitude + ph) % 1.0)) + Vector3.up * Mathf.Sin((float)t * 1.3f + ph * 20f) * 0.25f;
        }
    }
}
