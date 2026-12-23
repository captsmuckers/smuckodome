using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using S = SmuckoDome.Modes.Kart.Tracks.WildMesh.S;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>Stampede Valley's trees (their trunks solid near the road, the same on every peer), what grows under them, the leaves
    /// coming down, and the country round it: a valley to the north, hills, mountains, a river.</summary>
    public sealed partial class ParkView
    {
        const float Block = 44f;

        /// <summary>Meshes by 44 m squares, so what's behind you isn't drawn.</summary>
        internal sealed class Blocks
        {
            /// <summary>A block's side (m).</summary>
            public const double Side = Block;
            readonly Dictionary<(int, int), WildMesh> _m = new Dictionary<(int, int), WildMesh>();

            public WildMesh At(Vec2 p)
            {
                var k = (Mathf.FloorToInt(p.X / Block), Mathf.FloorToInt(p.Y / Block));
                return _m.TryGetValue(k, out var m) ? m : _m[k] = new WildMesh();
            }

            /// <summary>leaves: what a camera may go through (<see cref="WildMesh.Leaves"/>).</summary>
            public void Commit(Transform root, string name, bool shadow, bool leaves = false)
            {
                foreach (var m in _m.Values)
                    if (!leaves)
                        m.Commit(root, name, shadow);
                    else if (m.Verts > 0 && Away.On)
                        Away.Post(() => RockMesh.Put(root, name, m.ToMesh(name), WildMesh.Leaves, shadow));
                    else if (m.Verts > 0 && Build.Draws)
                        RockMesh.Put(root, name, m.ToMesh(name), WildMesh.Leaves, shadow);
            }
        }

        internal static float Hs(int i, int k, int seed) => RockMesh.Hash(i, k, seed);

        // ------------------------------------------------------------------ the wood

        /// <summary>May a tree stand at p? Past the road's runoff, off the shortcuts, the water, the places, everything claimed, and out of
        /// the lanes the animals come and go by.</summary>
        bool TreeOk(Vec2 p, double rad)
        {
            if (p.DistanceTo(ParkTrack.Pond) < ParkTrack.PondR + 5.0 + rad || RiverDist(p) < 6.0 + rad || View(p) > 0.5f && !Below(p) || Math.Abs(Lie(p + V(2, 0)) - Lie(p - V(2, 0))) + Math.Abs(Lie(p + V(0, 2)) - Lie(p - V(0, 2))) > 4.5 || Vec2.Distance(p, Graze) < 8.0 + rad || Vec2.Distance(p, Meadow) < 12.0 + rad || !SpotOk(p, rad))
                return false;
            foreach (var h in T.Hazards)
            {
                if (h.R <= 0.0 || h.A == h.B)
                    continue;
                var d = Vec2.Normalize(h.B - h.A);
                if (Seg(p, h.A - d * 16f, h.B + d * 16f).D < 2.6 + rad)
                    return false;
            }
            return true;
        }

        /// <summary>The trees nearest the road (squirrels run up them).</summary>
        readonly List<Vec2> _trunks = new List<Vec2>();

        void Woods()
        {
            var trees = new List<Tree>();
            int id = 0;
            void Put(Sort kinds, int k, Vec2 p, float size)
            {
                if (Draws)
                    trees.Add(new Tree(kinds, k, p, Matrix4x4.TRS(U(p, High(p) - 0.1), Quaternion.Euler(0, Hs(id, 5, 9101) * 360f, 0), new Vector3(size, size * (0.92f + 0.2f * Hs(id, 6, 9101)), size))));
            }
            // the redwoods, round the hollow one
            for (int i = -6; i <= 6; i++)
                for (int j = -5; j <= 5; j++)
                {
                    id++;
                    var p = V(-34 + i * 10.5 + 6.0 * (Hs(id, 1, 9102) - 0.5), -104 + j * 10.5 + 6.0 * (Hs(id, 2, 9102) - 0.5));
                    if (Vec2.Distance(p, V(-34, -104)) > 56f || Hs(id, 3, 9102) < 0.25f || !TreeOk(p, 2.4))
                        continue;
                    Claim(p, 3.2);
                    Build.Collider(Root, V3(3.4, 9, 3.4), W3(p, Lie(p) + 4.0), id * 20.0);
                    Put(Sort.Giant, id, p, 0.85f + 0.3f * Hs(id, 4, 9102));
                }
            // the rest, on a shaken grid
            const float Step = 5.6f;
            for (float x = -160f; x < 190f; x += Step)
                for (float z = -232f; z < 146f; z += Step)
                {
                    id++;
                    var p = V(x + Step * (Hs(id, 1, 9103) - 0.5f) * 0.9f, z + Step * (Hs(id, 2, 9103) - 0.5f) * 0.9f);
                    bool map = Inside(p, 1.0);
                    if (!map && !Draws || Hs(id, 3, 9103) > Thick(p) * 0.92f)
                        continue;
                    double rad = 0.8;
                    if (map && !TreeOk(p, rad) || !map && Inside(p, -3.0))
                        continue;
                    if (map)
                    {
                        Claim(p, 1.5);
                        if (RoadDist(p) < 13.0)
                            _trunks.Add(p);
                        if (RoadDist(p) < 40.0)
                            Build.Collider(Root, V3(0.95, 6, 0.95), W3(p, Lie(p) + 2.5), 0.0);
                    }
                    float hue = Noise(p, 26f, 9104) + 0.35f * (Hs(id, 4, 9103) - 0.5f), kind = Hs(id, 7, 9103), size = 0.82f + 0.42f * Hs(id, 8, 9103);
                    if (kind < 0.16f)
                        Put(Sort.Pine, (int)(Hs(id, 9, 9103) * 9f), p, size);
                    else if (kind < 0.36f)
                        Put(Sort.Slim, id, p, size);
                    else
                        Put(Sort.Broad, hue < 0.25f ? 4 + id % 2 * 2 : hue < 0.42f ? 3 + id % 2 : hue < 0.58f ? 2 : hue < 0.8f ? id % 2 : 5 + id % 3 * 2 % 3, p, size);
                }
            Elsewhere(() => WoodLooks(trees));
        }

        enum Sort { Broad, Slim, Pine, Giant }

        /// <summary>A tree planted: of which sort, which one of them, where and how it stands.</summary>
        readonly struct Tree
        {
            public readonly Sort Of;
            public readonly int K;
            public readonly Vec2 P;
            public readonly Matrix4x4 M;
            public Tree(Sort of, int k, Vec2 p, Matrix4x4 m) => (Of, K, P, M) = (of, k, p, m);
        }

        void WoodLooks(List<Tree> trees)
        {
            var wood = new Grove(Blocks.Side);
            var broad = new[]
            {
                WildMesh.Broad(S.Gold, S.Yellow, 1, 14f), WildMesh.Broad(S.Gold, S.Orange, 2, 16f), WildMesh.Broad(S.Orange, S.Gold, 3, 15f), WildMesh.Broad(S.Orange, S.Red, 4, 13f),
                WildMesh.Broad(S.Red, S.Orange, 5, 14f), WildMesh.Broad(S.Yellow, S.Gold, 6, 15f), WildMesh.Broad(S.Russet, S.Orange, 7, 17f), WildMesh.Broad(S.Olive, S.Yellow, 8, 15f),
            };
            var slim = new[] { WildMesh.Slim(S.Yellow, 11, 14f), WildMesh.Slim(S.Gold, 12, 12f), WildMesh.Slim(S.Yellow, 13, 16f) };
            var pine = new[] { WildMesh.Conifer(S.Pine, 21, 19f), WildMesh.Conifer(S.Pine, 22, 15f), WildMesh.Conifer(S.Gold, 23, 18f) };
            var giant = new[] { WildMesh.Giant(31, 46f, 1.9f), WildMesh.Giant(32, 40f, 1.6f), WildMesh.Giant(33, 52f, 2.2f) };
            foreach (var t in trees)
            {
                var kinds = t.Of == Sort.Broad ? broad : t.Of == Sort.Slim ? slim : t.Of == Sort.Pine ? pine : giant;
                wood.Add(t.P, kinds[t.K % kinds.Length], t.M);
            }
            wood.Commit(Elsewhere, Root, "wood", () => WildMesh.Leaves, true);
        }

        static bool Inside(Vec2 p, double by)
            => p.X > ParkTrack.Origin.X + by && p.X < ParkTrack.Origin.X + (ParkTrack.NX - 1) * ParkTrack.Cell - by && p.Y > ParkTrack.Origin.Y + by && p.Y < ParkTrack.Origin.Y + (ParkTrack.NZ - 1) * ParkTrack.Cell - by;

        /// <summary>Grass, bushes, boulders, stumps, toadstools: looks only, off the road.</summary>
        void Undergrowth()
        {
            var b = new Blocks();
            var bushes = new[] { S.Russet, S.Orange, S.Olive, S.Red, S.Straw, S.Gold };
            // along the road: tall straw at its edge, thinning out
            for (double s = 0.0; s < T.LapLen; s += 0.42)
            {
                if (Under(s) != null)
                    continue;
                var c = T.AtLap(s);
                var d = Going(s);
                foreach (float side in new[] { -1f, 1f })
                {
                    int id = (int)(s * 100) * 2 + (side > 0 ? 1 : 0);
                    double off = W * 0.5 + 0.7 + 6.5 * Math.Pow(Hs(id, 1, 9110), 1.7);
                    var p = c + new Vec2(-d.Y, d.X) * (float)(side * off);
                    if (RoadDist(p) < W * 0.5 + 0.5 || ShortcutDist(p) < 3.2 || Lie(p) < -0.5 || Places_(p, 0.3))
                        continue;
                    if (Hs(id, 2, 9110) < 0.86f)
                        b.At(p).Tuft(L(p), 0.35f + 0.5f * Hs(id, 3, 9110), Hs(id, 4, 9110) < 0.75f ? S.Straw : S.Olive, id, 5);
                    else if (off > W * 0.5 + 2.2 && DressSpot(p, 0.6))
                    {
                        float r = 0.45f + 0.5f * Hs(id, 5, 9110);
                        Bush(b.At(p), p, r, bushes[id % bushes.Length], id);
                    }
                }
            }
            // everywhere else
            const float Step = 2.6f;
            int n = 0;
            for (float x = -112f; x < 139f; x += Step)
                for (float z = -184f; z < 97f; z += Step)
                {
                    n++;
                    var p = V(x + Step * Hs(n, 1, 9111), z + Step * Hs(n, 2, 9111));
                    double road = RoadDist(p) - W * 0.5;
                    if (road < 5.0 || road > 60.0 || ShortcutDist(p) < 3.4 || Lie(p) < P.GroundH(p) - 1.0 || Lie(p) < -0.45 || Places_(p, 0.3))
                        continue;
                    float w = Thick(p), k = Hs(n, 3, 9111);
                    if (k < 0.55f * (1.1f - w))
                        b.At(p).Tuft(L(p), 0.4f + 0.6f * Hs(n, 4, 9111), Hs(n, 5, 9111) < 0.8f ? S.Straw : S.Olive, n, 6);
                    else if (k > 0.93f && DressSpot(p, 0.9))
                    {
                        float r = 0.6f + 0.8f * Hs(n, 4, 9111);
                        Bush(b.At(p), p, r, bushes[(int)(Hs(n, 5, 9111) * 5.9f)], n);
                    }
                    else if (k > 0.91f && DressSpot(p, 1.2))
                    {
                        float r = 0.5f + 1.1f * Hs(n, 4, 9111) * Hs(n, 6, 9111);
                        b.At(p).Crag(L(p), r, r * 0.8f, r * 1.1f, n * 40f, n, S.Rock, 7, 0.55f).Blob(L(p, r * 0.98), new Vector3(r * 0.6f, r * 0.16f, r * 0.5f), S.Olive, n, 0.2f, 0.4f, 0.8f, null, 6, 3);
                    }
                    else if (k > 0.868f && w > 0.4f && DressSpot(p, 0.8))
                        b.At(p).Limb(L(p, -0.2), L(p, 0.55), 0.5f, 0.42f, S.Bark, 9, n, 0.15f, true, 0.2f, 0.7f);
                    else if (k > 0.855f && w > 0.5f)
                        for (int q = 0; q < 4; q++)
                        {   // (toadstools, red caps)
                            var t = p + V(Hs(n, q + 10, 9111) - 0.5, Hs(n, q + 20, 9111) - 0.5) * 1.1f;
                            float h = 0.16f + 0.2f * Hs(n, q + 30, 9111);
                            b.At(p).Limb(L(t), L(t, h), 0.05f, 0.04f, S.Birch, 5).Blob(L(t, h), new Vector3(h * 0.6f, h * 0.42f, h * 0.6f), S.Red, q, 0f, 0.3f, 1f, null, 7, 4);
                        }
                }
            b.Commit(Root, "undergrowth", false, true);
        }

        /// <summary>A bush: a few lumps leaning together over twigs, not one round one.</summary>
        void Bush(WildMesh m, Vec2 p, float r, WildMesh.S s, int id)
        {
            // a dark heart, and leaves standing out of it every way, bigger and brighter toward the top
            var c = L(p, r * 0.42);
            m.Blob(c, new Vector3(r * 0.66f, r * 0.52f, r * 0.66f), s, id, 0.3f, 0f, 0.4f, null, 6, 4);
            const int Leaves = 30;
            for (int k = 0; k < Leaves; k++)
            {
                float y = 1f - 1.35f * (k + 0.5f) / Leaves, a = k * 2.4f + id, w = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y)), l = r * (0.4f + 0.25f * Hs(id, k, 9112));
                var o = new Vector3(Mathf.Cos(a) * w, y * 0.85f, Mathf.Sin(a) * w);
                var up = (o + Vector3.up * (0.35f + 0.5f * Hs(id, k + 40, 9112))).normalized;
                var side = Vector3.Cross(up, o + Vector3.right * 0.01f).normalized;
                if (side.sqrMagnitude < 0.5f)
                    side = Vector3.right;
                var root = c + o * (r * 0.5f);
                float sh = 0.45f + 0.35f * y;
                m.Quad(root, root + up * (l * 0.5f) + side * (l * 0.3f), root + up * l, root + up * (l * 0.5f) - side * (l * 0.3f), o, s, sh, sh + 0.22f, k * 0.31f, k * 0.31f + 0.5f);
            }
        }

        /// <summary>Somewhere built (the gate, the campground, the lookout).</summary>
        bool Places_(Vec2 p, double grow) => K.NoScenery.Exists(r => r.Grow((float)grow).HasPoint(p));

        bool DressSpot(Vec2 p, double rad)
        {
            foreach (var h in T.Hazards)
                if (h.R > 0.0 && h.A != h.B && Seg(p, h.A, h.B).D < 2.0 + rad)
                    return false;
            foreach (var (q, r) in Solids)
                if (Vec2.Distance(p, q) < rad + Math.Min(r, 30.0))
                    return false;
            return p.DistanceTo(ParkTrack.Pond) > ParkTrack.PondR + 1.0 + rad;
        }

        // ------------------------------------------------------------------ the country round it

        static readonly Vec2[] RiverOn = { V(60, 96), V(64, 170), V(38, 260), V(80, 380), V(60, 620) };
        static readonly Vec2[] FarRiver = { V(-640, -500), V(-380, -400), V(-190, -430), V(-20, -360), V(130, -420), V(290, -350), V(470, -420), V(710, -330) };

        static double PathDist(Vec2[] pts, Vec2 p)
        {
            double d = 1e9;
            for (int k = 0; k < pts.Length - 1; k++)
                d = Math.Min(d, Seg(p, pts[k], pts[k + 1]).D);
            return d;
        }

        double High(Vec2 p) => Inside(p, 0.0) ? Lie(p) : Far(p);

        /// <summary>The country's height: the map's own edge carried out, into a deep valley to the north, meadows south and east, hills to the
        /// west, and mountains round it all.</summary>
        double Far(Vec2 p)
        {
            var hi = ParkTrack.Origin + V((ParkTrack.NX - 1) * ParkTrack.Cell, (ParkTrack.NZ - 1) * ParkTrack.Cell);
            var q = Vec2.Min(Vec2.Max(p, ParkTrack.Origin), hi);
            double e = Vec2.Distance(p, q), edge = Lie(q);
            double n = Soft(-150, -250, p.Y), w = Soft(-80, -190, p.X), o = Soft(120, 230, p.X), so = Soft(70, 170, p.Y), sum = n * 1.6 + w + o + so + 0.001;
            double roll = Noise(p, 70f, 9120) + 0.4 * Noise(p, 28f, 9121);
            double to = (n * 1.6 * (-34 + 9 * roll) + w * (22 + 26 * roll) + o * (-6 + 12 * roll) + so * (2 + 16 * roll)) / sum;
            double y = GdMath.Lerp(edge, to, Soft(0, 95, e));
            // the mountains
            double rd = Vec2.Distance(p, V(10, -60)), far = Soft(360, 660, rd);
            double ridge = Noise(p, 190f, 9122), sharp = 1.0 - Math.Abs(2.0 * Noise(p, 74f, 9123) - 1.0);
            y += far * (26 + 170 * ridge + 58 * sharp * (0.4 + ridge) + 16 * Noise(p, 26f, 9124));
            y = GdMath.Lerp(Math.Min(y, -5.0), y, Soft(8, 46, PathDist(RiverOn, p)));
            y = GdMath.Lerp(Math.Min(y, -39.0), y, Soft(10, 60, PathDist(FarRiver, p)));
            return y;
        }

        /// <summary>How wooded the country is there: patches, thicker down in the valley under the lookout.</summary>
        static float Wooded(Vec2 p) => Noise(p, 85f, 9132) + 0.3f * (Noise(p, 17f, 9131) - 0.5f) + 0.22f * Soft(-150, -200, p.Y) * Soft(-430, -380, p.Y);

        Color FarTint(Vec2 p, double y, float steep)
        {
            float a = Noise(p, 38f, 9130), b = Noise(p, 17f, 9131), wood = Wooded(p);
            var meadow = Color.Lerp(new Color(0.8f, 0.61f, 0.24f), new Color(0.66f, 0.6f, 0.25f), b);
            var trees = a < 0.3f ? new Color(0.7f, 0.22f, 0.08f) : a < 0.52f ? new Color(0.82f, 0.4f, 0.08f) : a < 0.75f ? new Color(0.87f, 0.58f, 0.12f) : new Color(0.24f, 0.33f, 0.17f);
            var c = Color.Lerp(meadow * 0.72f, trees * (0.55f + 0.25f * b), Soft(0.3, 0.42, wood));
            c = Color.Lerp(c, new Color(0.44f, 0.4f, 0.44f) * (0.75f + 0.5f * b), Soft(0.75, 1.15, steep + 0.004 * Math.Max(0.0, y - 40.0)));
            c = Color.Lerp(c, new Color(0.97f, 0.96f, 0.98f), Soft(128, 142, y + 34.0 * (b - 0.5) - 22.0 * steep));
            c.a = 1f;
            return c;
        }

        /// <summary>The country's grid (m).</summary>
        const float CountryCell = 15f;

        void Country()
        {
            const float Cell = CountryCell;
            const int X0 = -35, X1 = 55, Z0 = -42, Z1 = 54, B = 15;
            const int MapX = 17, MapZ = 19;
            for (int z = Z0; z < Z1; z += B)
                for (int x = X0; x < X1; x += B)
                {
                    int x0 = x, z0 = z;
                    Ground("country", Math.Min(B, X1 - x) + 1, Math.Min(B, Z1 - z) + 1, (i, j) => ParkTrack.Origin + V((x0 + i) * Cell, (z0 + j) * Cell),
                        p => Inside(p, -0.5) ? Lie(p) - 0.05 : Far(p), FarTint, 5f, 7f, (i, j) => x0 + i >= 0 && x0 + i < MapX && z0 + j >= 0 && z0 + j < MapZ);
                }
            // (a skirt under the map's edge: no slits where the two meet)
            var skirt = new WildMesh();
            Vec2 lo = ParkTrack.Origin, hi = lo + V(MapX * Cell, MapZ * Cell);
            void Edge(Vec2 a, Vec2 b, Vec2 o)
            {
                int n = (int)(Vec2.Distance(a, b) / 1.5f);
                for (int k = 0; k < n; k++)
                {
                    Vec2 p = Vec2.Lerp(a, b, (float)k / n), q = Vec2.Lerp(a, b, (k + 1f) / n);
                    skirt.Quad(L(p, -4), L(q, -4), L(q), L(p), U(o) - U(Vec2.Zero), S.Straw, 0.2f, 0.5f);
                }
            }
            Edge(lo, V(hi.X, lo.Y), V(0, -1)); Edge(V(lo.X, hi.Y), hi, V(0, 1)); Edge(lo, V(lo.X, hi.Y), V(-1, 0)); Edge(V(hi.X, lo.Y), hi, V(1, 0));
            skirt.Commit(Root, "map skirt", false);
            Elsewhere(FarTrees);
        }

        /// <summary>The country's trees: little ones, thousands, by the ground's own colours.</summary>
        void FarTrees()
        {
            const float Cell = CountryCell;
            // (seated on the ground as it's drawn, in Cell-sized pieces, not on Far itself: between the grid's points that's metres off)
            var grid = new Dictionary<(int, int), double>();
            double G(int i, int j)
            {
                if (!grid.TryGetValue((i, j), out double y))
                    grid[(i, j)] = y = Far(ParkTrack.Origin + V(i * Cell, j * Cell));
                return y;
            }
            double Seat(Vec2 p)
            {
                double u = (p.X - ParkTrack.Origin.X) / Cell, v = (p.Y - ParkTrack.Origin.Y) / Cell;
                int i = (int)Math.Floor(u), j = (int)Math.Floor(v);
                u -= i;
                v -= j;
                double a = G(i, j), b = G(i + 1, j), c = G(i, j + 1), d = G(i + 1, j + 1);
                double one = u > v ? a + (b - a) * u + (d - b) * v : a + (c - a) * v + (d - c) * u, two = u + v < 1.0 ? a + (b - a) * u + (c - a) * v : d + (c - d) * (1.0 - u) + (b - d) * (1.0 - v);
                return Math.Min(one, two);   // (whichever way the cell is cut)
            }
            WildMesh Trunk(float to) => new WildMesh().Limb(new Vector3(0, -3f, 0), new Vector3(0, to, 0), 0.75f, 0.55f, S.Bark, 5);
            var tpl = new WildMesh[5];
            foreach (var (k, s) in new[] { (0, S.Red), (1, S.Orange), (2, S.Gold) })
                tpl[k] = Trunk(3.6f).Blob(new Vector3(0, 6.8f, 0), new Vector3(4.6f, 4.9f, 4.6f), s, k, 0.3f, 0f, 0.9f, null, 6, 3);
            tpl[3] = Trunk(2.6f).Skirt(new Vector3(0, 2f, 0), 3.4f, 8f, S.Pine, 1, 0.05f, 0.5f, 6).Skirt(new Vector3(0, 6.5f, 0), 2.5f, 8f, S.Pine, 2, 0.3f, 0.9f, 6);
            tpl[4] = Trunk(3.6f).Blob(new Vector3(0, 7.6f, 0), new Vector3(3f, 5.6f, 3f), S.Yellow, 5, 0.3f, 0f, 1f, null, 6, 4);
            var far = new Grove(150.0);
            for (int k = 0; k < 17000; k++)
            {
                double ang = k * 2.39996, rr = 130.0 + 400.0 * Math.Sqrt((k + 0.5) / 17000.0);
                var p = V(14 + Math.Cos(ang) * rr + 9.0 * (Hs(k, 1, 9133) - 0.5), -44 + Math.Sin(ang) * rr + 9.0 * (Hs(k, 2, 9133) - 0.5));
                if (Inside(p, -44.0))
                    continue;
                float a = Noise(p, 38f, 9130), wood = Wooded(p);
                double y = Far(p);
                if (wood < 0.38f + 0.05f * Hs(k, 3, 9133) || y > 84.0 || PathDist(RiverOn, p) < 26.0 || PathDist(FarRiver, p) < 34.0 || Math.Abs(Far(p + V(4, 0)) - y) + Math.Abs(Far(p + V(0, 4)) - y) > 6.5)
                    continue;
                // (no loners at the woods' edges)
                if (Math.Min(Math.Min(Wooded(p + V(11, 0)), Wooded(p - V(11, 0))), Math.Min(Wooded(p + V(0, 11)), Wooded(p - V(0, 11)))) < 0.33f)
                    continue;
                float size = 0.9f + 0.7f * Hs(k, 5, 9133);
                far.Add(p, tpl[Hs(k, 6, 9133) < 0.14f ? 4 : a < 0.3f ? 0 : a < 0.52f ? 1 : a < 0.75f ? 2 : 3], Matrix4x4.TRS(U(p, Seat(p) - 0.3), Quaternion.Euler(0, k * 47f, 0), Vector3.one * size));
            }
            far.Commit(Elsewhere, Root, "far trees", () => WildMesh.Mat, false);
        }

        /// <summary>A strip of water along pts, half as wide as `half`, level at y.</summary>
        void Stream(RockMesh m, Vec2[] pts, float half, double y)
        {
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vec2 d0 = Vec2.Normalize(pts[i + 1] - pts[Math.Max(0, i - 1)]), d1 = Vec2.Normalize(pts[Math.Min(pts.Length - 1, i + 2)] - pts[i]);
                Vec2 r0 = new Vec2(-d0.Y, d0.X) * half, r1 = new Vec2(-d1.Y, d1.X) * half;
                int n = Math.Max(1, (int)(Vec2.Distance(pts[i], pts[i + 1]) / 12f));
                for (int k = 0; k < n; k++)
                {
                    float a = (float)k / n, b = (k + 1f) / n;
                    Vec2 p = Vec2.Lerp(pts[i], pts[i + 1], a), q = Vec2.Lerp(pts[i], pts[i + 1], b), rp = Vec2.Lerp(r0, r1, a), rq = Vec2.Lerp(r0, r1, b);
                    m.Quad(U(p - rp, y), U(p + rp, y), U(q + rq, y), U(q - rq, y), Vector3.up, 6f);
                }
            }
        }

        Material _water = null!;

        void Water_()
        {
            const int N = 256;
            var sheet = new Pics.Sheet<Color>(N * N, px =>
            {
                Pics.Rows(N, y =>
                {
                    for (int x = 0; x < N; x++)
                    {   // (long flat brush strokes)
                        float a = Mathf.Sin((y + 5f * Mathf.Sin(x * Mathf.PI * 4f / N)) * Mathf.PI * 16f / N), bb = Mathf.Sin((y * 3 + 11f * Mathf.Sin(x * Mathf.PI * 2f / N)) * Mathf.PI * 6f / N + 1f);
                        float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((a * bb - 0.55f) * 5f));
                        px[y * N + x] = Color.Lerp(new Color(0.07f, 0.27f, 0.33f), new Color(0.42f, 0.62f, 0.62f), k * 0.8f);
                    }
                });
            });
            _water = Plain("park_water", Color.white, 0.86f);
            _water.SetTexture("_BaseMap", Picture_("park_water", N, N, sheet));
            var m = new RockMesh();
            const double Y = ParkTrack.WaterY;
            for (int k = 0; k < 32; k++)
            {
                double a0 = k * Math.PI / 16, a1 = (k + 1) * Math.PI / 16;
                m.Tri(U(ParkTrack.Pond, Y + 0.004), U(ParkTrack.Pond + V(Math.Cos(a0), Math.Sin(a0)) * 13.5f, Y + 0.004), U(ParkTrack.Pond + V(Math.Cos(a1), Math.Sin(a1)) * 13.5f, Y + 0.004), Vector3.up, 6f);
            }
            Stream(m, ParkTrack.River, 6.5f, Y);
            Stream(m, RiverOn, 22f, Y - 0.02);
            m.Commit(Root, "water", _water, false);
            var f = new RockMesh();
            Stream(f, FarRiver, 34f, -35.5);
            f.Commit(Root, "far river", _water, false);
            // reeds, bulrushes, stones and leaves afloat
            var b = new WildMesh();
            for (int k = 0; k < 150; k++)
            {
                double a = Hs(k / 5, 1, 9140) * 6.283 + 0.12 * (k % 5);
                var p = ParkTrack.Pond + V(Math.Cos(a), Math.Sin(a)) * (float)(8.0 + 2.6 * Hs(k, 2, 9140));
                if (ShortcutDist(p) < 4.2)
                    continue;
                if (k % 7 == 0)
                    b.Crag(L(p, -0.2), 0.5f, 0.4f, 0.55f + 0.5f * Hs(k, 3, 9140), k * 50f, k, S.Rock, 6, 0.6f);
                else
                {
                    b.Tuft(L(p), 1.0f + 0.7f * Hs(k, 3, 9140), S.Olive, k, 6);
                    var t = L(p) + new Vector3(0.1f, 1.3f + 0.6f * Hs(k, 4, 9140), 0.05f);
                    b.Limb(L(p), t, 0.02f, 0.02f, S.Straw, 4).Limb(t - Vector3.up * 0.05f, t + Vector3.up * 0.3f, 0.07f, 0.06f, S.Bark, 6);
                }
            }
            b.Commit(Root, "reeds", false);
            var leaves = new RockMesh();
            for (int k = 0; k < 130; k++)
            {
                double a = Hs(k, 5, 9140) * 6.283, l = 0.13 + 0.12 * Hs(k, 6, 9140), t = Hs(k, 7, 9140) * 6.283;
                var p = ParkTrack.Pond + V(Math.Cos(a), Math.Sin(a)) * (float)(8.6 * Math.Sqrt(Hs(k, 8, 9140)));
                Vec2 u = V(Math.Cos(t), Math.Sin(t)) * (float)l, v = new Vec2(-u.Y, u.X) * 0.5f;
                leaves.Quad(U(p - u, Y + 0.03), U(p + v, Y + 0.03), U(p + u, Y + 0.03), U(p - v, Y + 0.03), Vector3.up, 1f);
            }
            leaves.Commit(Root, "leaves afloat", Plain("park_leaf", new Color(0.92f, 0.5f, 0.1f)), false);
        }

        /// <summary>Big slow cartoon clouds over the mountains.</summary>
        void Clouds()
        {
            var mat = SoftPuff.Mat(new Color(1.15f, 1.1f, 1.04f, 0.95f), "park_cloud");
            for (int k = 0; k < 13; k++)
            {
                float a = k * 0.483f + 0.25f * Hs(k, 1, 9150), far = 640f + 160f * Hs(k, 2, 9150), y = 190f + 130f * Hs(k, 3, 9150);
                var c = new Vector3(Mathf.Cos(a) * far, y, Mathf.Sin(a) * far + 60f);
                for (int q = 0; q < 5; q++)
                {
                    var g = RockMesh.Put(Root, "cloud", SoftPuff.Quad, mat, false)!.transform;
                    var side = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a));
                    float r = (q == 2 ? 46f : 30f) * (0.8f + 0.5f * Hs(k, q + 5, 9150));
                    g.localPosition = c + side * ((q - 2) * 34f) + Vector3.up * (q % 2 == 0 ? 0f : 9f) + new Vector3(0, r * 0.25f, 0);
                    g.localRotation = Quaternion.LookRotation(new Vector3(c.x, y * 0.6f, c.z));
                    g.localScale = new Vector3(r * 1.35f, r * 0.72f, 1f);
                }
            }
        }

        // ------------------------------------------------------------------ leaves coming down

        readonly List<Transform> _leaves = new List<Transform>();

        void LeafFall()
        {
            var mats = new[] { Plain("park_leaf_a", new Color(1f, 0.62f, 0.12f)), Plain("park_leaf_b", new Color(0.92f, 0.32f, 0.06f)), Plain("park_leaf_c", new Color(1f, 0.83f, 0.3f)) };
            foreach (var m in mats)
                m.SetFloat("_Cull", 0f);
            var leaf = new RockMesh();
            leaf.Quad(new Vector3(-1, 0, 0), new Vector3(0, 0.12f, 0.45f), new Vector3(1, 0, 0), new Vector3(0, 0.12f, -0.45f), Vector3.up, 1f);
            var mesh = leaf.ToMesh("leaf");
            for (int k = 0; k < 90; k++)
                _leaves.Add(RockMesh.Put(Root, "falling leaf", mesh, mats[k % 3], false)!.transform);
        }

        /// <summary>A box of them that goes with the camera (each keeps its place in the world till it leaves the box).</summary>
        void LeafFrame(float now)
        {
            var cam = Camera.main;
            if (cam == null)
                return;
            var c = Root.InverseTransformPoint(cam.transform.position);
            for (int k = 0; k < _leaves.Count; k++)
            {
                float fall = 1.1f + 0.8f * Hs(k, 4, 9160), sway = now * (1.2f + Hs(k, 5, 9160)) + k;
                float x = Hs(k, 1, 9160) * 56f + now * 1.5f + 0.7f * Mathf.Sin(sway), y = Hs(k, 2, 9160) * 15f - now * fall, z = Hs(k, 3, 9160) * 56f + 0.6f * Mathf.Cos(sway * 0.8f);
                var p = new Vector3(c.x + Mathf.Repeat(x - c.x, 56f) - 28f, c.y + Mathf.Repeat(y - c.y, 15f) - 6f, c.z + Mathf.Repeat(z - c.z, 56f) - 28f);
                Shown(_leaves[k], _dark < 0.5f);
                _leaves[k].localPosition = p;
                _leaves[k].localRotation = Quaternion.Euler(50f * Mathf.Sin(sway), k * 40f + now * 60f, 50f * Mathf.Cos(sway * 1.3f));
                _leaves[k].localScale = Vector3.one * (0.09f + 0.07f * Hs(k, 6, 9160));
            }
        }
    }
}
