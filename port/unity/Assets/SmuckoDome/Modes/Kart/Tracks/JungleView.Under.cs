using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using static SmuckoDome.Modes.Kart.Tracks.ParkView;
using S = SmuckoDome.Modes.Kart.Tracks.WildMesh.S;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>Under the pyramid: the stair's cut, the vault with its gold, the flooded tunnel with light playing over it, and the
    /// sinkhole it all comes up through.</summary>
    public sealed partial class JungleView
    {
        Material _caustic = null!;
        const double VaultRoof = -1.0;
        /// <summary>How deep the (looks-only) water over the tunnel's road is.</summary>
        const double TunnelWet = 0.1;

        /// <summary>The vault's pillars: how far round the lap, which side (solid; they stand against the walls).</summary>
        IEnumerable<(double S, double Side)> Pillars()
        {
            var sh = Shell("flooded_tunnel");
            for (double s = _cut.Roof0 + 5.0; s < sh.S0 - 3.0; s += 8.0)
                foreach (double side in new[] { -1.0, 1.0 })
                {
                    var p = By(s, side * 10.7);
                    bool lane = false;
                    foreach (var h in T.Hazards)
                        if (h.Id == "stone_wheel" && Seg(p, h.A - Vec2.Normalize(h.B - h.A) * 3f, h.B).D < 4.2)
                            lane = true;
                    if (!lane && RoadDist(p) > 9.6)
                        yield return (s, side);
                }
        }

        void UnderLooks()
        {
            var dip = _cut.Dip;
            var sh = Shell("flooded_tunnel");
            _caustic = Mats.Unlit(new Color(0.16f, 0.62f, 0.5f, 0.4f), "jungle_caustic", true, true);
            _caustic.SetTexture("_BaseMap", CausticPic());
            var m = new RockMesh();
            var cave = new RockMesh();
            var g = new RockMesh();
            var green = new WildMesh();
            // the walls: blocks in the stair and the vault, bare rock round the sinkhole
            foreach (var w in CutWalls())
            {
                if (w.S > sh.S0 + 0.5 && w.S < sh.S1 - 0.5)
                    continue;
                bool open = !dip.RoofedAt(w.S), hole = w.S > sh.S1 - 0.5;
                var n = U(-w.Out) - U(Vec2.Zero);
                double top = open ? hole ? 0.35 : 1.0 : VaultRoof;
                var q = hole ? cave : m;
                q.Quad(U(w.A, w.Bottom), U(w.B, w.Bottom), U(w.B, top), U(w.A, top), n, hole ? 9f : 11f);
                if (open && !hole)
                {
                    Vec2 a = w.A + w.Out * 1.6f, b = w.B + w.Out * 1.6f;
                    m.Quad(U(w.A, top), U(w.B, top), U(b, top), U(a, top), Vector3.up, 11f);
                    m.Quad(U(a, -0.1), U(b, -0.1), U(b, top), U(a, top), -n, 11f);
                }
                else if (!open && !hole)
                    Band(g, w.A - w.Out * 0.04f, w.B - w.Out * 0.04f, -3.6, -1.4, (int)(w.S / 6.0) % 2 == 0 ? 3 : 0, n);
                if (hole)
                    Rim(green, cave, w.A, w.B, w.Out, (int)(w.S * 10) + (w.Out.X > 0 ? 500 : 0));
            }
            // the floor, metre by metre, wall to wall (the road lies on it): flagstones, then bare rock
            var flags = new RockMesh();
            for (int j = 0; j < (int)_cut.Dig.Size.Y; j++)
                for (int i = 0; i < (int)_cut.Dig.Size.X; i++)
                {
                    var f = _cut.Floor;
                    if (Math.Min(Math.Min(f[i, j], f[i + 1, j]), Math.Min(f[i, j + 1], f[i + 1, j + 1])) >= -0.0001f)
                        continue;
                    var p = _cut.Dig.Position + V(i, j);
                    bool rock = T.DipAt(p + V(0.5, 0.5)).S > sh.S0;
                    (rock ? cave : flags).Quad(U(p, f[i, j] + 0.012), U(p + V(1, 0), f[i + 1, j] + 0.012), U(p + V(1, 1), f[i + 1, j + 1] + 0.012), U(p + V(0, 1), f[i, j + 1] + 0.012), Vector3.up, rock ? 9f : 16f);
                }
            flags.Commit(Root, "vault floor", _slab, false);
            // the vault's roof: slabs between beams
            var cuts = Breaks(3.0);
            for (int k = 0; k < cuts.Count - 1; k++)
            {
                double s0 = Math.Max(cuts[k], _cut.Roof0), s1 = Math.Min(cuts[k + 1], sh.S0);
                if (s1 - s0 < 0.05)
                    continue;
                double mid = (s0 + s1) * 0.5;
                m.Quad(U(Mitred(s0, -12, mid), VaultRoof), U(Mitred(s1, -12, mid), VaultRoof), U(Mitred(s1, 12, mid), VaultRoof), U(Mitred(s0, 12, mid), VaultRoof), Vector3.down, 11f);
            }
            var end = T.AtLap(_cut.Roof0);
            foreach (var (s, side) in Pillars())
            {
                var p = By(s, side * 10.7);
                double y = Lie(p);
                Brick(m, p.X - 1.15, p.X + 1.15, y, y + 0.9, p.Y - 1.15, p.Y + 1.15);
                Brick(m, p.X - 0.85, p.X + 0.85, y, VaultRoof, p.Y - 0.85, p.Y + 0.85);
                Brick(m, p.X - 1.3, p.X + 1.3, VaultRoof - 0.9, VaultRoof, p.Y - 1.3, p.Y + 1.3, 11f, true);
                foreach (var (n, t) in new[] { (V(1, 0), V(0, 1)), (V(-1, 0), V(0, 1)), (V(0, 1), V(1, 0)), (V(0, -1), V(1, 0)) })
                    Band(g, p + n * 0.88f - t * 0.85f, p + n * 0.88f + t * 0.85f, y + 2.6, y + 4.3, 2, Dir3(n.X, n.Y));
                if (side > 0)
                {   // a beam across to the other wall
                    Vec2 a = By(s, 12), b = By(s, -12), d = Going(s) * 0.55f;
                    foreach (float q in new[] { -1f, 1f })
                        m.Quad(U(a + d * q, VaultRoof - 0.6), U(b + d * q, VaultRoof - 0.6), U(b + d * q, VaultRoof), U(a + d * q, VaultRoof), U(d * q) - U(Vec2.Zero), 11f);
                    m.Quad(U(a - d, VaultRoof - 0.6), U(b - d, VaultRoof - 0.6), U(b + d, VaultRoof - 0.6), U(a + d, VaultRoof - 0.6), Vector3.down, 11f);
                }
            }
            // gold, against both walls, wherever nothing comes out of them
            int id = 0;
            for (double s = _cut.Roof0 + 9.0; s < sh.S0 - 2.0; s += 3.9)
                foreach (double side in new[] { -1.0, 1.0 })
                {
                    id++;
                    var p = By(s, side * (10.2 + 0.5 * Hs(id, 1, 7321)));
                    bool busy = RoadDist(p) < 9.2;
                    foreach (var h in T.Hazards)
                        busy |= h.Id == "stone_wheel" && Seg(p, h.A, h.B).D < 4.0;
                    foreach (var (ps, pside) in Pillars())
                        busy |= Vec2.Distance(By(ps, pside * 10.7), p) < 1.3f;
                    if (!busy)
                        Heap(p, Lie(p), 1.5f + 0.75f * Hs(id, 2, 7321), 40 + id);
                }
            int nth = 0;
            foreach (var (s, side) in Pillars())
                if (nth++ % 2 == 0 || side > 0)
                    Torch(By(s, side * 9.75), Lie(By(s, side * 9.7)) + 3.6, Vec2.Normalize(T.AtLap(s) - By(s, side * 10.7)), nth % 3 != 0, 18.0);
            _irons?.Commit(Root, "vault torches");
            _irons = null;
            Tunnel(cave, green, sh);
            m.Commit(Root, "vault", _blocks);
            g.Commit(Root, "vault carvings", _glyphs);
            cave.Commit(Root, "cave", _cave);
            green.Commit(Root, "cave green");
        }

        /// <summary>The tunnel: a rough arch, roots through its roof, knee-deep light on the walls; its water.</summary>
        void Tunnel(RockMesh cave, WildMesh green, KartShell sh)
        {
            var dip = _cut.Dip;
            const int N = 12;
            double Floor(double s) => -dip.DepthAt(s);
            double s1 = Math.Max(sh.S1, _cut.Roof1);
            Vec2 On_(double s, double lat) => By(s, lat);
            Vector3 P(double s, int k, float swell)
            {   // (k 0..N from the left wall's foot over to the right's; never nearer the road than Core's 8.5 m, or lower than 6.2)
                double a = Math.PI * k / N, c = Math.Cos(a), q = Math.Sin(a), y0 = Floor(s);
                double lat = -Math.Sign(c) * Math.Pow(Math.Abs(c), 0.45) * (8.5 + swell + 3.4 * GdMath.SmoothStep(sh.S1, s1, s)), high = Math.Pow(q, 0.5) * (Math.Min(VaultRoof - y0, 7.0) - 0.1);
                return U(On_(s, lat), y0 - (k == 0 || k == N ? 0.6 : 0.0) + high);
            }
            var light = new RockMesh();
            int id = 0;
            double step = 1.6;
            for (double s = sh.S0; s < s1 - 0.01; s += step, id++)
            {
                double e = Math.Min(s1, s + step);
                for (int k = 0; k < N; k++)
                {
                    float S0(int i, int kk) => kk == 0 || kk == N ? 0.2f : 0.55f * Hs(i, kk, 7331);
                    Vector3 a = P(s, k, S0(id, k)), b = P(s, k + 1, S0(id, k + 1)), c = P(e, k + 1, S0(id + 1, k + 1)), d = P(e, k, S0(id + 1, k));
                    var mid = U(On_((s + e) * 0.5, 0), Floor(s) + 2.5);
                    cave.Quad(a, b, c, d, mid - (a + c) * 0.5f, 9f);
                    Vector3 In(Vector3 v) => v + (mid - v).normalized * 0.06f;
                    int v0 = light.Vertex(In(a), Vector3.up, new Vector2((float)s / 7f, k * 0.24f), 1f);
                    light.Vertex(In(b), Vector3.up, new Vector2((float)s / 7f, (k + 1) * 0.24f), 1f);
                    light.Vertex(In(c), Vector3.up, new Vector2((float)e / 7f, (k + 1) * 0.24f), 1f);
                    light.Vertex(In(d), Vector3.up, new Vector2((float)e / 7f, k * 0.24f), 1f);
                    light.Index(v0, v0 + 1, v0 + 2);
                    light.Index(v0, v0 + 2, v0 + 3);
                }
                // roots
                for (int k = 0; k < 2; k++)
                    if (Hs(id, k, 7332) < 0.6f)
                    {
                        double lat = 14.0 * (Hs(id, k + 5, 7332) - 0.5);
                        var top = U(On_(s, lat), VaultRoof);
                        float l = Math.Abs(lat) > 5.7 ? 2.5f + 2f * Hs(id, k + 9, 7332) : 0.6f + 0.8f * Hs(id, k + 9, 7332);
                        green.Limb(top, top + new Vector3(0.4f * (Hs(id, k, 7333) - 0.5f), -l, 0.4f * (Hs(id, k, 7334) - 0.5f)), 0.13f, 0.02f, S.Bark, 5, id, 0.1f, false, 0.3f, 0.7f);
                    }
            }
            light.Commit(Root, "light on the walls", _caustic, false);
            // both ends: the rock round the mouths
            foreach (var (s, way) in new[] { (sh.S0, -1.0), (s1, 1.0) })
            {
                var o = Going(s) * (float)way;
                double y0 = Floor(s), y1 = way > 0 ? 0.3 : VaultRoof;
                for (int k = 0; k < N; k++)
                {
                    Vector3 a = P(s, k, 0.3f), b = P(s, k + 1, 0.3f);
                    Vector3 Outer(int i)
                    {
                        double t = (double)i / N * 2.0 - 1.0;
                        return U(On_(s, Math.Clamp(t * 1.9, -1.0, 1.0) * 12.0), Math.Abs(t) > 0.7 ? y0 + (y1 - y0) * Math.Min(1.0, (1.0 - Math.Abs(t)) / 0.3) : y1);
                    }
                    cave.Quad(a, b, Outer(k + 1), Outer(k), U(o) - U(Vec2.Zero), 9f);
                }
            }
            // the water
            var wet = new RockMesh();
            for (double s = sh.S0 - 1.5; s < sh.S1; s += 2.0)
            {
                double e = Math.Min(sh.S1, s + 2.0);
                double y0 = Math.Max(Floor(s), -dip.Depth) + TunnelWet, y1 = Math.Max(Floor(e), -dip.Depth) + TunnelWet;
                if (Floor(e) > -dip.Depth + 0.25)
                    break;
                int v = wet.Vertex(U(On_(s, -8.4), y0), Vector3.up, new Vector2(-8.4f, (float)s) / 6f, 1f);
                wet.Vertex(U(On_(s, 8.4), y0), Vector3.up, new Vector2(8.4f, (float)s) / 6f, 1f);
                wet.Vertex(U(On_(e, 8.4), y1), Vector3.up, new Vector2(8.4f, (float)e) / 6f, 1f);
                wet.Vertex(U(On_(e, -8.4), y1), Vector3.up, new Vector2(-8.4f, (float)e) / 6f, 1f);
                Face(wet, v, U(On_(s, -8.4)), U(On_(s, 8.4)), U(On_(e, 8.4)));
            }
            var tw = Mats.Lit(new Color(0.1f, 0.55f, 0.5f, 0.55f), "jungle_tunnel_water");
            tw.SetTexture("_BaseMap", WaterPic());
            tw.SetFloat("_Smoothness", 0.92f);
            Mats.Glow(tw, new Color(0.0f, 0.09f, 0.08f));
            wet.Commit(Root, "tunnel water", tw, false);
            for (double s = sh.S0 + 5.0; s < sh.S1; s += 9.5)
                Light(W3(T.AtLap(s), Floor(s) + 1.6), Col(0.25, 0.95, 0.75), 17.0, 22.0);
        }

        static Texture2D CausticPic()
        {
            const int N = 256;
            var sheet = new Pics.Sheet<Color>(N * N, px =>
            {
                Pics.Rows(N, y =>
                {
                    for (int x = 0; x < N; x++)
                    {
                        float d1 = 9f, d2 = 9f, fx = x * 5f / N, fy = y * 5f / N;
                        for (int j = -1; j <= 1; j++)
                            for (int i = -1; i <= 1; i++)
                            {
                                int cx = (int)fx + i, cy = (int)fy + j, gx = (cx + 5) % 5, gy = (cy + 5) % 5;
                                float dx = cx + Hs(gx, gy, 7341) - fx, dy = cy + Hs(gx, gy, 7342) - fy, d = dx * dx + dy * dy;
                                if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) d2 = d;
                            }
                        float k = Mathf.Pow(Mathf.Clamp01(1f - (Mathf.Sqrt(d2) - Mathf.Sqrt(d1)) * 1.9f), 2.4f);
                        px[y * N + x] = new Color(k, k, k, k);
                    }
                });
            });
            return Picture_("jungle_caustic", N, N, sheet);
        }

        /// <summary>The sinkhole's edge: broken rock and earth hanging over, vines down its sides.</summary>
        void Rim(WildMesh green, RockMesh cave, Vec2 a, Vec2 b, Vec2 o, int seed)
        {
            float len = Vec2.Distance(a, b);
            var d = Vec2.Normalize(b - a);
            for (float x = 0f; x < len; x += 1.5f)
            {
                int id = seed + (int)(x * 3f);
                var p = a + d * x;
                double y = CutTop(p + o * 2.2f);
                float r = 0.8f + 0.7f * Hs(id, 1, 7351);
                green.Crag(U(p + o * (r * 0.75f), y - 1.4), r, r, 1.6f + 0.8f * Hs(id, 2, 7351), id * 40f, id, Hs(id, 3, 7351) < 0.6f ? S.Mossy : S.Rock, 7, 0.7f, 0.1f, 0.8f);
                if (Lie(p - o * 1f) < -1.5 && Hs(id, 4, 7351) < 0.8f)
                    Vine(green, U(p - o * 0.25f, y + 0.4), Mathf.Min(7f, (float)-Lie(p - o) * (0.4f + 0.6f * Hs(id, 5, 7351))), id);
                if (Hs(id, 6, 7351) < 0.6f)
                    Fern(green, U(p + o * 1.2f, y + 0.4), 0.8f + 0.9f * Hs(id, 7, 7351), id);
            }
        }
    }
}
