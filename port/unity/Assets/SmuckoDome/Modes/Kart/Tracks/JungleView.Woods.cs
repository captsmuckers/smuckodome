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
    /// <summary>The rainforest, in its layers: giants over everything on their buttress roots, the canopy, palms, great-leaved plants and
    /// ferns down to the road's edge; vines from all of it. Trunks near the road are solid, the same on every peer.</summary>
    public sealed partial class JungleView
    {
        // ------------------------------------------------------------------ plants (life size, their foot at 0; Unity's axes)

        /// <summary>A vine hanging from `top`, leaves all the way down.</summary>
        static void Vine(WildMesh m, Vector3 top, float len, int seed)
        {
            float a = Hs(seed, 1, 7201) * 6.28f;
            var sway = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (0.05f * len);
            Vector3 P(float f) => top + Vector3.down * (len * f) + sway * Mathf.Sin(f * 4f);
            int n = Mathf.Max(2, (int)(len / 2.2f));
            for (int k = 0; k < n; k++)
                m.Limb(P((float)k / n), P((k + 1f) / n), 0.05f, 0.045f, S.Deep, 4, 0, 0f, false, 0.5f, 0.8f);
            int leaves = Mathf.Min(26, (int)(len * 2.6f));
            for (int k = 0; k < leaves; k++)
            {
                float f = (k + Hs(seed, k, 7202)) / leaves, b = k * 2.4f + a, l = 0.3f + 0.28f * Hs(seed, k + 50, 7202);
                var o = new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b));
                var side = new Vector3(-o.z, 0, o.x) * (l * 0.42f);
                var p = P(f);
                m.Quad(p, p + o * (l * 0.6f) + side + Vector3.down * (l * 0.2f), p + o * l + Vector3.down * (l * 0.95f), p + o * (l * 0.6f) - side + Vector3.down * (l * 0.2f), o + Vector3.up * 0.6f, k % 4 == 0 ? S.Lime : S.Jungle, 0.45f, 0.85f, k * 0.3f, k * 0.3f + 0.5f);
            }
        }

        /// <summary>One great leaf: from `root` out along o and over, `len` long, folded a little along its rib.</summary>
        static void Leaf(WildMesh m, Vector3 root, Vector3 o, float len, float wide, float rise, float droop, S s, float sh)
        {
            var side = new Vector3(-o.z, 0, o.x);
            const int N = 4;
            Vector3 P(float f) => root + o * (len * f * (1f - 0.12f * f)) + Vector3.up * (rise * f - droop * f * f);
            for (int k = 0; k < N; k++)
            {
                float a = (float)k / N, b = (k + 1f) / N, wa = wide * Mathf.Sin(Mathf.PI * Mathf.Pow(Mathf.Clamp01(a * 0.95f + 0.03f), 0.75f)), wb = k == N - 1 ? 0f : wide * Mathf.Sin(Mathf.PI * Mathf.Pow(b * 0.95f + 0.03f, 0.75f));
                foreach (float q in new[] { -1f, 1f })
                {
                    Vector3 lift = Vector3.up * 0.16f;
                    m.Quad(P(a), P(b), P(b) + side * (q * wb) + lift * wb, P(a) + side * (q * wa) + lift * wa, Vector3.up + o * 0.2f, s, sh + 0.3f * a + (q > 0 ? 0.1f : 0f), sh + 0.3f * b + 0.12f, 0.05f, 0.95f);
                }
            }
        }

        /// <summary>A fern: long fronds arching out every way.</summary>
        static void Fern(WildMesh m, Vector3 p, float r, int seed)
        {
            int n = 7 + seed % 3;
            for (int k = 0; k < n; k++)
            {
                float a = (k + 0.6f * Hs(seed, k, 7203)) * Mathf.PI * 2f / n, l = r * (0.8f + 0.4f * Hs(seed, k + 20, 7203));
                Leaf(m, p, new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)), l, r * 0.13f, l * 1.15f, l * 0.95f, k % 3 == 0 ? S.Lime : S.Jungle, 0.3f + 0.2f * Hs(seed, k + 40, 7203));
            }
        }

        /// <summary>A plant of a few enormous leaves on stalks (taller than a kart).</summary>
        static WildMesh BigLeaf(int seed, float r)
        {
            var m = new WildMesh();
            for (int k = 0; k < 7; k++)
            {
                float a = k * 2.4f + seed, l = r * (0.85f + 0.4f * Hs(seed, k, 7204)), up = r * (0.35f + 0.55f * Hs(seed, k + 9, 7204));
                var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                m.Limb(Vector3.zero, o * (r * 0.18f) + Vector3.up * up, 0.05f * r, 0.035f * r, S.Lime, 5, k, 0f, false, 0.2f, 0.5f);
                Leaf(m, o * (r * 0.18f) + Vector3.up * up, o, l, r * 0.3f, l * 0.55f, l * 0.75f, S.Fern, 0.25f + 0.3f * Hs(seed, k + 18, 7204));
            }
            return m;
        }

        static WildMesh Palm(int seed, float tall)
        {
            var m = new WildMesh();
            float a0 = seed * 1.7f, lean = tall * (0.12f + 0.14f * Hs(seed, 1, 7205));
            var d = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0));
            Vector3 P(float f) => d * (lean * f * f) + Vector3.up * (tall * f - 0.4f);
            for (int k = 0; k < 6; k++)
                m.Limb(P(k / 6f), P((k + 1) / 6f), 0.3f - 0.018f * k + (k == 0 ? 0.14f : 0f), 0.25f - 0.018f * k, S.Bark, 7, seed, 0.05f, false, 0.25f + 0.1f * k, 0.55f + 0.08f * k);
            var top = P(1f);
            for (int k = 0; k < 13; k++)
            {
                float a = k * 2.4f + seed, l = tall * 0.16f + 2.6f + Hs(seed, k, 7206), up = 0.7f - 0.09f * k;
                var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Leaf(m, top, o, l, 0.62f, l * up, l * 0.85f, k % 3 == 0 ? S.Lime : S.Jungle, 0.55f - 0.028f * k);
            }
            for (int k = 0; k < 5; k++)
                m.Blob(top + new Vector3(Mathf.Cos(k * 1.26f), -0.25f, Mathf.Sin(k * 1.26f)) * 0.36f, Vector3.one * 0.2f, S.Orange, k, 0f, 0.2f, 0.8f, null, 6, 4);
            return m;
        }

        /// <summary>Fins of root standing out from a trunk.</summary>
        static void Buttress(WildMesh m, float r, float high, int n, int seed, S s)
        {
            for (int k = 0; k < n; k++)
            {
                float a = (k + 0.5f * Hs(seed, k, 7207)) * Mathf.PI * 2f / n, l = r * (1.9f + 0.9f * Hs(seed, k + 10, 7207));
                var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var side = new Vector3(-o.z, 0, o.x) * (r * 0.2f);
                Vector3 hi = o * (r * 0.5f) + Vector3.up * high, mid = o * (l * 0.55f) + Vector3.up * (high * 0.32f), lo = o * l + Vector3.down * 0.4f, inn = Vector3.down * 0.4f;
                foreach (float q in new[] { -1f, 1f })
                {
                    m.Quad(inn + side * q, lo + side * (q * 0.5f), mid + side * (q * 0.35f), hi + side * (q * 0.6f), side * q, s, 0.05f, 0.5f, k * 0.3f, k * 0.3f + 0.7f);
                }
                m.Quad(lo + side * 0.5f, lo - side * 0.5f, mid - side * 0.35f, mid + side * 0.35f, o + Vector3.up, s, 0.2f, 0.6f);
                m.Quad(mid + side * 0.35f, mid - side * 0.35f, hi - side * 0.6f, hi + side * 0.6f, o + Vector3.up, s, 0.6f, 0.75f);
            }
        }

        /// <summary>A tree of the canopy: straight and bare on buttress roots, boughs like spokes, flat shelves of leaves, vines.</summary>
        static WildMesh Canopy(int seed, float tall, float r, S leaf, S under)
        {
            var m = new WildMesh();
            Buttress(m, r, r * 4.2f, 5, seed, S.Bark);
            float bole = tall * 0.68f;
            m.Limb(Vector3.down * 0.5f, Vector3.up * bole, r, r * 0.62f, S.Bark, 9, seed, 0.12f, false, 0.12f, 0.75f);
            int spokes = 6;
            for (int k = 0; k < spokes; k++)
            {
                float a = (k + 0.5f * Hs(seed, k, 7208)) * Mathf.PI * 2f / spokes, l = tall * (0.2f + 0.08f * Hs(seed, k + 10, 7208)), y = bole + tall * (0.06f + 0.16f * Hs(seed, k + 20, 7208));
                var tip = new Vector3(Mathf.Cos(a) * l, y, Mathf.Sin(a) * l);
                m.Limb(Vector3.up * (bole * (0.9f + 0.02f * k)), tip, r * 0.4f, r * 0.13f, S.Bark, 5, k, 0f, false, 0.4f, 0.7f);
                float w = tall * (0.13f + 0.04f * Hs(seed, k + 30, 7208));
                var lf = k % 3 == 1 ? under : leaf;
                m.Blob(tip + Vector3.up * w * 0.16f, new Vector3(w, w * 0.5f, w), lf, seed + k * 7, 0.34f, 0.05f, 0.85f, Vector3.up * (y - w), 9, 5);
                var o2 = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                m.Blob(tip + o2 * (w * 0.62f) - Vector3.up * w * 0.08f + new Vector3(-o2.z, 0, o2.x) * (w * 0.5f), new Vector3(w * 0.6f, w * 0.36f, w * 0.6f), lf, seed + k * 7 + 3, 0.34f, 0.0f, 0.7f, Vector3.up * (y - w), 7, 4);
                for (int q = 0; q < 9; q++)
                {   // ragged sprays round its edge
                    float b = q * 0.698f + a;
                    var oo = new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b));
                    Leaf(m, tip + oo * (w * 0.8f) + Vector3.up * w * 0.1f, oo, w * 0.55f, w * 0.15f, w * 0.12f, w * 0.34f, q % 3 == 0 ? S.Lime : lf, 0.4f);
                }
                if (k % 2 == seed % 2)
                    Vine(m, tip + Vector3.down * w * 0.2f, tall * (0.18f + 0.26f * Hs(seed, k + 40, 7208)), seed * 10 + k);
            }
            m.Blob(Vector3.up * (tall * 0.95f), new Vector3(tall * 0.19f, tall * 0.085f, tall * 0.19f), leaf, seed + 70, 0.28f, 0.3f, 1f, Vector3.up * bole, 10, 5);
            // a creeper up its trunk
            for (int k = 0; k < 16; k++)
            {
                float f = k / 16f, a = f * 8f + seed;
                var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Leaf(m, o * r * 0.85f + Vector3.up * (bole * 0.62f * f + 1f), o, 0.9f, 0.34f, 0.15f, 0.7f, S.Fern, 0.3f + 0.3f * f);
            }
            return m;
        }

        // ------------------------------------------------------------------ where they stand

        /// <summary>May a tree stand at p? Off the road and its runoff, the river, the snakes' ground, the ways hazards come.</summary>
        bool TreeOk(Vec2 p, double rad, double road)
        {
            if (road < W * 0.5 + Clear + rad || Indoors(p, 5f) || p.Y > -168.0 && RiverDist(p) < 17.0 + rad || !SpotOk(p, rad))
                return false;
            if (_cut.Dig.HasPoint(p) && (road < 17.0 + rad || T.DipAt(p).Dip != null))   // (the dig is wider than the dip)
                return false;
            foreach (var q in _lair)
                if (Vec2.Distance(p, q) < 3.2 + rad)
                    return false;
            foreach (var h in T.Hazards)
                if (h.A != h.B && h.Shortcut < 0)
                {
                    var d = Vec2.Normalize(h.B - h.A);
                    if (Seg(p, h.A - d * 10f, h.B + d * 10f).D < 2.6 + rad)
                        return false;
                }
            return true;
        }

        /// <summary>The big tree at the river bend, and which way its bough goes (the python's).</summary>
        (Vec2 Foot, Vec2 Way) PythonTree()
        {
            var h = T.Hazards.Find(x => x.Id == "hanging_snake")!;
            var d = Vec2.Normalize(h.B - h.A);
            return (h.B + d * 7.5f, -d);
        }

        readonly List<Vec2> _trunks = new List<Vec2>();

        void Woods()
        {
            var trees = new List<Tree>();
            int id = 0;
            void Put(Sort kinds, int k, Vec2 p, float size)
            {
                if (Draws)
                    trees.Add(new Tree(kinds, k, p, Matrix4x4.TRS(U(p, Surf(p) - 0.1), Quaternion.Euler(0, Hs(id, 5, 7211) * 360f, 0), new Vector3(size, size * (0.9f + 0.2f * Hs(id, 6, 7211)), size))));
            }
            // the python's own tree
            var (foot, way) = PythonTree();
            Claim(foot, 4.5);
            Collider(V3(4.2, 14, 4.2), W3(foot, 6.0), 15.0);
            // jungle right up against the great snake: palms before and between its arches, their leaves over its body
            var gs = Shell("great_snake");
            foreach (var (ds, lat, k) in new[] { (-6.5, -11.5, 3), (-7.5, 11.8, 1), (-2.5, 17.5, 0), (-3.0, -17.0, 0), (7.3, 9.9, 2), (15.8, -9.9, 2), (15.6, 18.5, 1), (24.5, -12.5, 3) })
            {
                id++;
                var p = By(gs.S0 + ds, lat);
                if (Indoors(p, 1f) || RoadDist(p) < 9.2)
                    continue;
                Claim(p, 1.2);
                Collider(V3(0.9, 7, 0.9), W3(p, Surf(p) + 3.0), 0.0);
                Put(Sort.Palm, k, p, 1.05f);
            }
            // giants, few and far apart; then everything else on a shaken grid
            for (int pass = 0; pass < 2; pass++)
            {
                float step = pass == 0 ? 19f : 6.2f;
                for (float x = Origin.X; x < Origin.X + (NX - 1) * Cell; x += step)
                    for (float z = Origin.Y; z < Origin.Y + (NZ - 1) * Cell; z += step)
                    {
                        id++;
                        var p = V(x + step * Hs(id, 1, 7212), z + step * Hs(id, 2, 7212));
                        double rad = pass == 0 ? 2.6 : 0.9;
                        float kind = Hs(id, 7, 7212), size = 0.84f + 0.36f * Hs(id, 8, 7212), sw = Swampy(p);
                        if (!Inside(p, 1.0) || pass == 1 && sw > 0.6f && kind < 0.55f || Hs(id, 3, 7212) < (pass == 0 ? 0.3f : 0.2f))
                            continue;
                        double road = RoadDist(p);
                        if (pass == 1 && road > 34.0 && Hs(id, 3, 7212) < 0.35f || !TreeOk(p, rad, road))
                            continue;
                        Claim(p, pass == 0 ? 3.4 : 1.7);
                        if (road < 14.0)
                            _trunks.Add(p);
                        if (road < 40.0)
                            Collider(pass == 0 ? V3(3.2, 9, 3.2) : V3(1.1, 7, 1.1), W3(p, Surf(p) + 3.0), id * 20.0);
                        if (pass == 0) Put(Sort.Giant, id, p, size);
                        else if (kind < 0.4f) Put(Sort.Canopy, id, p, size);
                        else if (kind < 0.68f) Put(Sort.Palm, id, p, size);
                        else Put(Sort.Low, id, p, size);
                    }
            }
            Later(() => WoodLooks(foot, way, trees));
        }

        enum Sort { Giant, Canopy, Palm, Low }

        /// <summary>A tree planted: of which sort, which one of them, where and how it stands.</summary>
        readonly struct Tree
        {
            public readonly Sort Of;
            public readonly int K;
            public readonly Vec2 P;
            public readonly Matrix4x4 M;
            public Tree(Sort of, int k, Vec2 p, Matrix4x4 m) => (Of, K, P, M) = (of, k, p, m);
        }

        /// <summary>The python's own tree (at foot, its bough along way), then all the others.</summary>
        void WoodLooks(Vec2 foot, Vec2 way, List<Tree> trees)
        {
            var wood = new Blocks();
            var giant = new[] { Canopy(1, 40f, 1.7f, S.Jungle, S.Deep), Canopy(2, 46f, 2.0f, S.Jungle, S.Lime), Canopy(3, 36f, 1.5f, S.Deep, S.Jungle) };
            var canopy = new[] { Canopy(11, 23f, 0.8f, S.Jungle, S.Lime), Canopy(12, 27f, 0.95f, S.Lime, S.Jungle), Canopy(13, 21f, 0.75f, S.Deep, S.Jungle), Canopy(14, 25f, 0.85f, S.Jungle, S.Deep) };
            var palm = new[] { Palm(21, 9f), Palm(22, 12f), Palm(23, 7f), Palm(24, 14f) };
            var low = new[] { WildMesh.Broad(S.Jungle, S.Lime, 31, 10f), WildMesh.Broad(S.Lime, S.Jungle, 32, 8.5f), WildMesh.Broad(S.Jungle, S.Fern, 33, 9f), WildMesh.Broad(S.Deep, S.Jungle, 34, 11f) };
            var m = wood.At(foot);
            m.Add(Canopy(2, 38f, 2.2f, S.Jungle, S.Deep), Matrix4x4.TRS(L(foot), Quaternion.Euler(0, 40, 0), Vector3.one));
            Vector3 a = U(foot, PythonY - 2.6), b = U(foot + way * 7f, PythonY - 0.1), c = U(foot + way * 14f, PythonY), e = U(foot + way * 21f, PythonY + 1.6);
            m.Limb(a, b, 1.15f, 0.62f, S.Bark, 9, 5, 0.15f, false, 0.3f, 0.7f).Limb(b, c, 0.62f, 0.5f, S.Bark, 9, 6, 0.08f, false, 0.4f, 0.75f).Limb(c, e, 0.5f, 0.2f, S.Bark, 7, 7, 0.08f, false, 0.4f, 0.75f);
            for (int k = 0; k < 7; k++)
                m.Blob(e + new Vector3(2.2f * Mathf.Cos(k * 2.4f), 0.6f + 0.5f * (k % 3), 2.6f * Mathf.Sin(k * 2.4f)), new Vector3(2f, 1f, 2f), k % 2 == 0 ? S.Jungle : S.Lime, k, 0.3f, 0.1f, 0.9f, null, 8, 4);
            for (int k = 0; k < 9; k++)
                Vine(m, Vector3.Lerp(b, e, k / 8f), k % 3 == 1 ? 2.0f : 3.2f, 900 + k);
            foreach (var t in trees)
            {
                var kinds = t.Of == Sort.Giant ? giant : t.Of == Sort.Canopy ? canopy : t.Of == Sort.Palm ? palm : low;
                wood.At(t.P).Add(kinds[t.K % kinds.Length], t.M);
            }
            wood.Commit(Root, "jungle", true, true);
        }

        /// <summary>May looks-only things lie at p: off the road's edge, the shortcut, the snake, the pit, indoors.</summary>
        bool Bare(Vec2 p, double road = 0.6)
            => RoadDist(p) > W * 0.5 + road && ShortcutDist(p) > 3.4 && !Indoors(p, 1f) && T.DipAt(p).Dip == null && !JungleTrack.Camp.HasPoint(p) && !_lair.Exists(q => Vec2.Distance(p, q) < 1.6f)
               && !(p.Y < -143.0 && p.X > 44 && p.X < 112) && !(p.Y > -56 && p.Y < -4 && Math.Abs(p.X) > 5.5 && Math.Abs(p.X) < 9.5 && Array.Exists(JungleTrack.Heads, z => Math.Abs(p.Y + z) < 2.6));

        void Undergrowth()
        {
            var b = new Blocks();
            var big = new[] { BigLeaf(1, 1.5f), BigLeaf(2, 2.1f), BigLeaf(3, 2.7f), BigLeaf(4, 1.8f) };
            var reach = new[] { 1.5f, 2.1f, 2.7f, 1.8f };
            // (a great leaf stops short of the road, or it's in the chase camera on the inside of a bend)
            void Great(Vec2 p, int k, float turn, float size)
            {
                size = Mathf.Min(size, ((float)(RoadDist(p) - W * 0.5) - 0.5f) / (1.43f * reach[k]));
                if (size > 0.5f) b.At(p).Add(big[k], Matrix4x4.TRS(L(p, -0.05), Quaternion.Euler(0, turn, 0), Vector3.one * size));
                else Fern(b.At(p), L(p), 0.8f, k);
            }
            void Plant(Vec2 p, int id, double off)
            {
                float k = Hs(id, 2, 7221), wet = Swampy(p), y = (float)Surf(p);
                if (y < -0.24f)
                {   // (in shallow water: reeds)
                    if (k < 0.3f && y > -0.6f) b.At(p).Tuft(L(p), 1.3f + 1.2f * Hs(id, 3, 7221), S.Lime, id, 7);
                    return;
                }
                if (k < 0.42f) b.At(p).Tuft(L(p), 0.3f + 0.5f * Hs(id, 3, 7221), Hs(id, 4, 7221) < 0.6f ? S.Jungle : S.Lime, id, 6);
                else if (k < 0.72f || off < 2.0) Fern(b.At(p), L(p), 0.5f + 0.7f * Hs(id, 3, 7221), id);
                else if (k < 0.93f) Great(p, id % 4, id * 51f, 0.75f + 0.5f * Hs(id, 3, 7221));
                else if (k < 0.965f && wet < 0.4f)
                    for (int q = 0; q < 6; q++)
                    {   // flowers, red to gold
                        var t = p + V(Hs(id, q + 10, 7221) - 0.5, Hs(id, q + 20, 7221) - 0.5) * 1.3f;
                        float h = 0.4f + 0.5f * Hs(id, q + 30, 7221);
                        b.At(p).Limb(L(t), L(t, h), 0.02f, 0.02f, S.Lime, 3);
                        for (int w = 0; w < 5; w++)
                            Leaf(b.At(p), L(t, h), new Vector3(Mathf.Cos(w * 1.26f), 0, Mathf.Sin(w * 1.26f)), 0.24f, 0.09f, 0.16f, 0.14f, S.Bloom, 0.45f);
                    }
                else
                {   // a stone of the old city
                    float r = 0.5f + 0.7f * Hs(id, 3, 7221);
                    if (off > 2.0) b.At(p).Box(L(p, r * 0.25), new Vector3(r * 1.6f, r, r), S.Mossy, Quaternion.Euler(16f * Hs(id, 5, 7221), id * 47f, 14f * Hs(id, 6, 7221)), 0.5f);
                }
            }
            for (double s = 0.0; s < T.LapLen; s += 0.55)
                foreach (float side in new[] { -1f, 1f })
                {
                    int id = (int)(s * 100) * 2 + (side > 0 ? 1 : 0);
                    double off = 0.7 + 6.5 * Math.Pow(Hs(id, 1, 7221), 1.5);
                    var p = By(s, side * (W * 0.5 + off));
                    if (Bare(p))
                        Plant(p, id, off);
                }
            // great leaves and ferns against the snake's coils and arches, vines over its back
            var gs = Shell("great_snake");
            for (int k = 0; k < 70; k++)
            {
                var p = By(gs.S0 - 7.0 + 32.0 * Hs(k, 1, 7223), (k % 2 == 0 ? 1 : -1) * (7.6 + 5.5 * Hs(k, 2, 7223)));
                if (RoadDist(p) < 7.2 || Indoors(p, 0.5f))
                    continue;
                if (k % 3 == 0) Fern(b.At(p), L(p), 1.5f + 0.9f * Hs(k, 3, 7223), k);
                else Great(p, k % 4, k * 51f, 1.1f + 0.9f * Hs(k, 3, 7223));
            }
            for (int i = 20; i < _great.Count - 6; i += 3)
                if (_great[i].y > 5f && Hs(i, 4, 7223) < 0.8f)
                {
                    var o = new Vector3(_great[i].x, _great[i].y + 0.3f, _great[i].z);
                    Vine(b.At(V(o.x, 0)), o + new Vector3(GreatR * (Hs(i, 5, 7223) < 0.5f ? 1f : -1f), 0, 0.4f), 1.6f + 1.8f * Hs(i, 6, 7223), i);
                }
            const float Step = 2.7f;
            int n = 0;
            for (float x = Origin.X + 24; x < 150f; x += Step)
                for (float z = -236f; z < 104f; z += Step)
                {
                    n++;
                    var p = V(x + Step * Hs(n, 1, 7222), z + Step * Hs(n, 2, 7222));
                    double road = RoadDist(p) - W * 0.5;
                    if (road < 6.0 || road > 46.0 || Hs(n, 3, 7222) < 0.25f || RiverDist(p) < 17.0 || !Bare(p))
                        continue;
                    Plant(p, n + 100000, road);
                }
            b.Commit(Root, "undergrowth", false, true);
        }

        // ------------------------------------------------------------------ the country round it

        /// <summary>Unbroken forest over low hills, higher to the north, going off into the haze.</summary>
        double Far(Vec2 p)
        {
            Vec2 lo = Origin, hi = Origin + V((NX - 1) * Cell, (NZ - 1) * Cell), q = Vec2.Min(Vec2.Max(p, lo), hi);
            double e = Vec2.Distance(p, q), f = Soft(0, 90, e), y = GdMath.Lerp(Surf(q), -2.0 + 30.0 * Noise(p, 88f, 7231) + 10.0 * Noise(p, 34f, 7232), f);
            y += Soft(-260, -420, p.Y) * (30 + 90 * Noise(p, 120f, 7233)) + Soft(170, 420, Math.Abs(p.X)) * 60 * Noise(p, 105f, 7234);
            double river = 1e9;
            for (int k = 4; k < RiverLine.Length - 1; k++)
                river = Math.Min(river, Seg(p, RiverLine[k], RiverLine[k + 1]).D);
            return GdMath.Lerp(Math.Min(y, -3.0), y, Soft(20, 50, river));
        }

        void Country()
        {
            const float C2 = 20f;
            const int N = 48;   // (its own middle is the map's hole)
            var o = V(-160 - 16 * C2, -250 - 14 * C2);
            for (int z = 0; z < N; z += 16)
                for (int x = 0; x < N; x += 16)
                {
                    int x0 = x, z0 = z;
                    Sheet("country", 17, 17, (i, j) => o + V((x0 + i) * C2, (z0 + j) * C2), p => Inside(p, -0.5) ? Surf(p) - 0.6 : Far(p) - 0.2,
                        (p, y) => Color.Lerp(new Color(0.09f, 0.26f, 0.08f), new Color(0.26f, 0.42f, 0.1f), Noise(p, 40f, 7235)), 9f, 8f, (i, j) => x0 + i >= 16 && x0 + i < 33 && z0 + j >= 14 && z0 + j < 33);
                }
            var tpl = new WildMesh[4];
            foreach (var (k, s) in new[] { (0, S.Jungle), (1, S.Deep), (2, S.Lime), (3, S.Jungle) })
                tpl[k] = new WildMesh().Blob(new Vector3(0, 6f, 0), new Vector3(7f, 5f + k, 7f), s, k, 0.32f, 0f, 0.9f, null, 7, 4).Blob(new Vector3(4f, 9f, 1f), new Vector3(4.6f, 3.4f, 4.6f), k == 2 ? S.Jungle : s, k + 5, 0.3f, 0.2f, 1f, null, 6, 3);
            var far = new Dictionary<(int, int), WildMesh>();
            const int Count = 9000;
            for (int k = 0; k < Count; k++)
            {
                double a = k * 2.39996, rr = 150.0 + 330.0 * Math.Sqrt((k + 0.5) / Count);
                var p = V(10 + Math.Cos(a) * rr, -60 + Math.Sin(a) * rr);
                if (Inside(p, 6.0) || p.X > 20 && p.X < 140 && p.Y < -200 && p.Y > -250)
                    continue;
                double river = 1e9;
                for (int q = 4; q < RiverLine.Length - 1; q++)
                    river = Math.Min(river, Seg(p, RiverLine[q], RiverLine[q + 1]).D);
                if (river < 30.0)
                    continue;
                var at = ((int)Math.Floor(p.X / 140.0), (int)Math.Floor(p.Y / 140.0));
                if (!far.TryGetValue(at, out var m))
                    far[at] = m = new WildMesh();
                float size = 0.8f + 0.7f * Hs(k, 1, 7236);
                m.Add(tpl[(int)(Hs(k, 2, 7236) * 3.99f)], Matrix4x4.TRS(U(p, Far(p) + 5.0 * Hs(k, 3, 7236)), Quaternion.Euler(0, k * 47f, 0), Vector3.one * size));
            }
            foreach (var m in far.Values)
                m.Commit(Root, "far forest", false);
        }
    }
}
