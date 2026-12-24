using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using static SmuckoDome.Modes.Kart.Tracks.ParkView;
using C = SmuckoDome.Modes.Kart.Tracks.ToyMesh.C;
using S = SmuckoDome.Modes.Kart.Tracks.WildMesh.S;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>The avenue of stone heads, the treasure hunters' camp, the swamp (dead trees, roots over the road, black water), the
    /// traps' housings in the vault; butterflies, fireflies, mist and light through the leaves.</summary>
    public sealed partial class JungleView
    {
        /// <summary>The heads: where, and the road's point each looks at.</summary>
        IEnumerable<(Vec2 P, Vec2 To, int K)> StoneHeads()
        {
            int k = 0;
            foreach (double z in JungleTrack.Heads)
                foreach (double s in new[] { -1.0, 1.0 })
                    yield return (V(s * JungleTrack.HeadOff, -z), V(-s, 0), k++);
        }

        /// <summary>The camp's solid things: middle, size (x, high, z).</summary>
        static readonly (Vec2 P, Vector3 Size)[] CampBits =
        {
            (V(-31, 13), new Vector3(5f, 2.6f, 4.4f)), (V(-31, 20.5f), new Vector3(5f, 2.6f, 4.4f)), (V(-19.5f, 30), new Vector3(6.2f, 2.6f, 2.8f)), (V(-31, 29), new Vector3(3f, 1.6f, 3f)), (V(-18, 12.5f), new Vector3(2.4f, 1.2f, 2.4f)),
        };

        /// <summary>Roots right over the road: how far round the lap, how thick.</summary>
        IEnumerable<(double S, float R)> RootArches()
        {
            yield return (Lap(26, 0.35), 0.75f);
            yield return (Lap(28, 0.2), 0.6f);
            yield return (Lap(30, 0.45), 0.7f);
        }

        void PlacesSolid()
        {
            foreach (var (p, to, k) in StoneHeads())
            {
                Collider(V3(4.2, 8, 4.2), W3(p - to * 0.4f, 3.5), 0.0);
                Claim(p, 4.0);
            }
            foreach (var (p, z) in CampBits)
                Collider(V3(z.x, z.y, z.z), W3(p, z.y * 0.5), 0.0);
            foreach (var (s, r) in RootArches())
                foreach (double side in new[] { -1.0, 1.0 })
                {
                    var p = By(s, side * 9.6);
                    Collider(V3(2.0, 5, 2.0), W3(p, 2.3), 0.0);
                    Claim(p, 2.0);
                }
            var nest = NestTree();
            Collider(V3(1.6, 8, 1.6), W3(nest, 3.5), 0.0);
            Claim(nest, 2.0);
        }

        Vec2 NestTree()
        {
            var h = T.Hazards.Find(x => x.Id == "hornets")!;
            return h.A - Vec2.Normalize(h.B - h.A) * 2.2f;
        }

        /// <summary>Each head's mouth (its fire's root), and its glow.</summary>
        readonly List<(Vector3 At, Vec2 P, Renderer Glow)> _mouths = new List<(Vector3, Vec2, Renderer)>();

        void Places()
        {
            HeadLooks();
            CampLooks();
            Swamp();
            Traps();
        }

        void HeadLooks()
        {
            var m = new WildMesh();
            var glow = Mats.Glowing(new Color(0.15f, 0.04f, 0.01f), new Color(1.4f, 0.42f, 0.05f), "jungle_mouth_glow");
            foreach (var (p, to, k) in StoneHeads())
            {
                m.At = Matrix4x4.TRS(U(p, -0.35 - 0.3 * Hs(k, 1, 7401)), Along(to) * Quaternion.Euler(4f * (Hs(k, 2, 7401) - 0.5f), 7f * (Hs(k, 3, 7401) - 0.5f), 9f * (Hs(k, 4, 7401) - 0.5f)), Vector3.one * (0.95f + 0.12f * Hs(k, 5, 7401)));
                // a long heavy head: jaw, open mouth, broad nose, deep eyes under one brow, a flat crown
                m.Box(new Vector3(0, 0.75f, -0.1f), new Vector3(3.5f, 1.5f, 3.6f), S.Ruin, null, 0.4f);
                m.Box(new Vector3(0, 0.95f, 1.85f), new Vector3(2.7f, 0.9f, 0.7f), S.Ruin, Quaternion.Euler(-8, 0, 0), 0.6f);
                m.Box(new Vector3(0, 2.05f, -0.7f), new Vector3(3.2f, 1.6f, 2.4f), S.Mossy, null, 0.2f);
                foreach (float s in new[] { -1f, 1f })
                {
                    m.Box(new Vector3(s * 1.55f, 2.1f, 0.4f), new Vector3(0.75f, 1.7f, 2.9f), S.Ruin, null, 0.45f);
                    m.Box(new Vector3(s * 0.95f, 4.35f, 1.35f), new Vector3(1.15f, 0.9f, 0.4f), S.Dark, null, 0.2f);
                    m.Box(new Vector3(s * 2.05f, 3.6f, -0.3f), new Vector3(0.5f, 2.4f, 1.1f), k % 3 == 0 ? S.Mossy : S.Ruin, null, 0.5f);
                    m.Limb(new Vector3(s * 1.75f, 5.15f, 1.7f), new Vector3(s * 0.2f, 4.85f, 2.0f), 0.38f, 0.34f, S.Ruin, 6, k, 0.05f, true, 0.4f, 0.8f);
                    for (int q = 0; q < 2; q++)
                        m.Box(new Vector3(s * (0.4f + 0.7f * q), 2.75f - 0.25f * q, 1.85f), new Vector3(0.42f, 0.7f, 0.3f), S.Snow, null, 0.75f);
                }
                m.Box(new Vector3(0, 3.9f, 0), new Vector3(3.6f, 2.3f, 3.0f), S.Ruin, null, 0.55f);
                m.Box(new Vector3(0, 3.0f, 1.55f), new Vector3(3.1f, 0.5f, 0.8f), S.Ruin, null, 0.7f);
                m.Box(new Vector3(0, 3.85f, 1.9f), new Vector3(0.8f, 1.5f, 0.9f), S.Ruin, Quaternion.Euler(-12, 0, 0), 0.65f);
                m.Box(new Vector3(0, 5.5f, 0), new Vector3(4.1f, 0.8f, 3.5f), S.Ruin, null, 0.6f).Box(new Vector3(0, 6.15f, -0.1f), new Vector3(3.2f, 0.6f, 2.7f), S.Mossy, null, 0.6f);
                m.Blob(new Vector3(0.4f, 6.5f, -0.2f), new Vector3(1.7f, 0.5f, 1.4f), S.Jungle, k, 0.3f, 0.2f, 0.9f, null, 8, 4);
                for (int q = 0; q < 7; q++)
                    Vine(m, new Vector3(-2.05f + 0.68f * q, 5.9f, q % 2 == 0 ? 1.7f : -1.7f), 1f + 2.6f * Hs(k, q, 7402) * (q == 2 || q == 4 ? 0.3f : 1f), k * 9 + q);
                Fern(m, new Vector3(1.9f, 0.5f, 1.9f), 0.9f, k); Fern(m, new Vector3(-2.0f, 0.5f, 1.6f), 1.1f, k + 5);
                var at = m.At.MultiplyPoint3x4(new Vector3(0, 2.05f, 0.6f));
                var g = RockMesh.Put(Root, "mouth", RockMesh.Ball(1, 0f, true, 10, 7), glow, false)!;
                g.transform.localPosition = at;
                g.transform.localScale = new Vector3(1.0f, 0.62f, 1.0f);
                _mouths.Add((m.At.MultiplyPoint3x4(new Vector3(0, 2.05f, 2.0f)), p, g.GetComponent<Renderer>()));
                m.At = Matrix4x4.identity;
            }
            m.Commit(Root, "stone heads");
        }

        // ------------------------------------------------------------------ the camp

        void CampLooks()
        {
            var m = new WildMesh();
            foreach (var i in new[] { 0, 1 })
            {   // two wall tents, their flaps open to the fire
                var p = CampBits[i].P;
                var s = i == 0 ? S.Canvas1 : S.Canvas3;
                Vector3 A(float x, float y, float z) => U(p + V(x, z), y);
                foreach (float z in new[] { -1f, 1f })
                {
                    m.Quad(A(-2.5f, 0, z * 2.2f), A(2.5f, 0, z * 2.2f), A(2.5f, 1.3f, z * 2.1f), A(-2.5f, 1.3f, z * 2.1f), Dir3(0, z), s, 0.2f, 0.5f);
                    m.Quad(A(-2.7f, 1.2f, z * 2.4f), A(2.8f, 1.2f, z * 2.4f), A(2.8f, 2.8f, 0), A(-2.7f, 2.8f, 0), Dir3(0, z) + Vector3.up, s, 0.4f, 0.9f);
                    m.Limb(A(2.9f, 1.2f, z * 2.4f), A(4.0f, 0, z * 3.0f), 0.025f, 0.025f, S.Rope, 4);
                }
                m.Quad(A(-2.5f, 0, -2.2f), A(-2.5f, 0, 2.2f), A(-2.5f, 1.3f, 2.1f), A(-2.5f, 1.3f, -2.1f), Dir3(-1, 0), s, 0.1f, 0.4f).Tri(A(-2.5f, 1.3f, -2.1f), A(-2.5f, 1.3f, 2.1f), A(-2.5f, 2.8f, 0), Dir3(-1, 0), s);
                m.Quad(A(1.6f, 0, -2.1f), A(1.6f, 0, 2.1f), A(1.6f, 2.7f, 0.1f), A(1.6f, 2.7f, -0.1f), Dir3(1, 0), S.Dark, 0.1f, 0.3f);
                m.Limb(A(2.6f, 0, 0), A(2.6f, 2.9f, 0), 0.06f, 0.05f, S.Bark, 6);
            }
            // the truck, its bed full
            {
                var t = new ToyMesh();
                t.Box(new Vector3(0, 0.95f, 0), new Vector3(2.1f, 0.35f, 6f), C.Dark).Box(new Vector3(0, 1.75f, 1.35f), new Vector3(2.1f, 1.5f, 1.6f), C.Green).Box(new Vector3(0, 1.4f, 2.55f), new Vector3(1.7f, 0.85f, 1.0f), C.Green).Box(new Vector3(0, 2.02f, 1.6f), new Vector3(2.14f, 0.6f, 0.9f), C.Glass)
                    .Box(new Vector3(0, 1.35f, 3.08f), new Vector3(1.4f, 0.6f, 0.08f), C.Black).Box(new Vector3(0, 1.3f, -1.4f), new Vector3(2.4f, 0.12f, 3.2f), C.Brown);
                foreach (float s in new[] { -1f, 1f })
                {
                    t.Box(new Vector3(s * 1.18f, 1.75f, -1.4f), new Vector3(0.08f, 0.75f, 3.2f), C.Brown).Ball(new Vector3(s * 0.62f, 1.45f, 3.08f), 0.17f, C.Lamp);
                    foreach (float z in new[] { 2.0f, -0.8f, -2.1f })
                        t.Rod(new Vector3(s * 0.85f, 0.55f, z), new Vector3(s * 1.2f, 0.55f, z), 0.55f, C.Black, 14).Rod(new Vector3(s * 1.19f, 0.55f, z), new Vector3(s * 1.23f, 0.55f, z), 0.25f, C.Silver, 10);
                }
                var g = Node("camp truck");
                g.localPosition = U(CampBits[2].P);
                g.localRotation = Along(V(1, 0));
                t.Put(g, "truck");
                Heap(CampBits[2].P - V(1.5, 0), 1.35, 1.25f, 71);
            }
            foreach (var (p, y, r) in new[] { (V(-31.6f, 28.4f), 0f, 5f), (V(-30.2f, 29.8f), 0f, 40f), (V(-31, 29), 0.95f, 20f), (V(-18.5f, 12), 0f, 8f), (V(-17.4f, 13.2f), 0f, 65f) })
                m.Box(U(p, y + 0.47), new Vector3(1.3f, 0.92f, 0.95f), S.Plank, Quaternion.Euler(0, r, 0), 0.65f).Box(U(p, y + 0.47), new Vector3(1.36f, 0.12f, 1.0f), S.Dark, Quaternion.Euler(0, r, 0), 0.4f);
            Heap(V(-24.5f, 27.5f), 0.0, 1.5f, 72);
            // the fire, logs round it
            var f = V(-24.5f, 18.5f);
            for (int k = 0; k < 6; k++)
                m.Limb(U(f + V(Math.Cos(k * 1.05), Math.Sin(k * 1.05)) * 0.7f, 0.08), U(f, 0.55), 0.1f, 0.08f, S.Bark, 5, k, 0f, true);
            foreach (var (a, b) in new[] { (V(-26.8f, 16.6f), V(-26.8f, 19.4f)), (V(-23.2f, 21), V(-26, 21.2f)) })
                m.Limb(U(a, 0.25), U(b, 0.25), 0.27f, 0.25f, S.Bark, 9, 3, 0.05f, true, 0.3f, 0.7f);
            Flame(U(f, 1.05), 1.9f);
            m.Commit(Root, "camp");
        }

        // ------------------------------------------------------------------ the swamp

        const double SwampY = -0.21;

        void Swamp()
        {
            var m = new WildMesh();
            // roots right over the road, clear of it by 7 m
            foreach (var (s, r) in RootArches())
                for (int q = 0; q < 3; q++)
                {
                    double w = 10.0 + 0.5 * q, high = 8.6 + 0.9 * q;
                    Vector3 P(int k)
                    {
                        double a = Math.PI * k / 14.0;
                        var p = By(s + (q - 1) * 0.9 + 0.7 * Math.Sin(a * 2.0 + q), -Math.Cos(a) * w * (1.0 + 0.1 * Math.Sin(a)));
                        return U(p, -0.6 + (high + 0.6) * Math.Pow(Math.Sin(a), 0.6));
                    }
                    float R(int k) => r * (q == 1 ? 1f : 0.55f) * (1.25f - 0.45f * Mathf.Sin(Mathf.PI * k / 14f));
                    for (int k = 0; k < 14; k++)
                    {
                        m.Limb(P(k), P(k + 1), R(k), R(k + 1), k % 5 == 2 ? S.Mossy : S.Bark, 8, q, 0.12f, false, 0.2f, 0.7f);
                        if (q == 1 && k > 2 && k < 12)
                            Vine(m, P(k), k % 3 == 0 ? 1.4f : 0.9f, k + (int)s);
                        if (k > 2 && k < 11 && Hs(k, q, 7411) < 0.5f)
                            Fern(m, P(k) + Vector3.up * R(k) * 0.8f, 0.8f, k);
                    }
                }
            // dead trees, standing in the water
            for (int k = 0; k < 60; k++)
            {
                var p = V(Mathf.Lerp(-104, -8, Hs(k, 1, 7412)), Mathf.Lerp(18, 98, Hs(k, 2, 7412)));
                if (Swampy(p) < 0.5f || RoadDist(p) < 10.5 || !Bare(p, 5.0) || !SpotOk(p, 0.4))
                    continue;
                DeadTree(m, p, 5f + 7f * Hs(k, 3, 7412), k);
            }
            var nest = NestTree();
            var way = Vec2.Normalize(OnRoad(nest) - nest);
            DeadTree(m, nest, 11f, 201);
            {   // the nest, papery, on a bough
                Vector3 a = U(nest, 6.4), b = U(nest + way * 1.6f, 6.0);
                m.Limb(a, b, 0.2f, 0.12f, S.Bark, 6);
                for (int k = 0; k < 6; k++)
                    m.Blob(b + Vector3.down * (0.35f + 0.33f * k), Vector3.one * (0.3f + 0.34f * Mathf.Sin(0.5f + k * 0.5f)), S.Straw, k, 0.08f, 0.2f, 0.8f, null, 10, 5);
            }
            // lily pads and flowers on it
            for (int k = 0; k < 260; k++)
            {
                var p = V(Mathf.Lerp(-104, -8, Hs(k, 5, 7412)), Mathf.Lerp(16, 98, Hs(k, 6, 7412)));
                if (Surf(p) > SwampY - 0.08 || RoadDist(p) < 9.0)
                    continue;
                float r = 0.35f + 0.55f * Hs(k, 7, 7412), a0 = k * 1.3f;
                var c = U(p, SwampY + 0.035);
                for (int q = 0; q < 9; q++)
                    m.Tri(c, c + new Vector3(Mathf.Cos(a0 + q * 0.64f), 0.02f, Mathf.Sin(a0 + q * 0.64f)) * r, c + new Vector3(Mathf.Cos(a0 + q * 0.64f + 0.64f), 0.02f, Mathf.Sin(a0 + q * 0.64f + 0.64f)) * r, Vector3.up, q % 2 == 0 ? S.Fern : S.Lime, 0.4f, 0.7f);
                if (k % 6 == 0)
                    for (int q = 0; q < 6; q++)
                        Leaf(m, c, new Vector3(Mathf.Cos(q * 1.05f), 0, Mathf.Sin(q * 1.05f)), 0.35f, 0.12f, 0.3f, 0.12f, S.Bloom, 0.5f);
            }
            m.Commit(Root, "swamp");
            var mat = Mats.Lit(new Color(0.045f, 0.07f, 0.035f, 0.88f), "jungle_swamp_water");
            mat.SetFloat("_Smoothness", 0.6f);
            var wet = new RockMesh();
            wet.Quad(U(V(-120, 14), SwampY), U(V(0, 14), SwampY), U(V(0, 104), SwampY), U(V(-120, 104), SwampY), Vector3.up, 6f);
            wet.Commit(Root, "swamp water", mat, false);
        }

        void DeadTree(WildMesh m, Vec2 p, float tall, int seed)
        {
            var foot = L(p, -0.4);
            var lean = new Vector3(Hs(seed, 1, 7413) - 0.5f, 0, Hs(seed, 2, 7413) - 0.5f) * (tall * 0.22f);
            var top = foot + Vector3.up * tall + lean;
            m.Limb(foot, Vector3.Lerp(foot, top, 0.35f), 0.62f, 0.36f, S.Bark, 8, seed, 0.2f, false, 0.1f, 0.4f).Limb(Vector3.Lerp(foot, top, 0.35f), top, 0.36f, 0.07f, S.Bark, 7, seed, 0.15f, false, 0.4f, 0.65f);
            for (int k = 0; k < 6; k++)
            {
                float f = 0.42f + 0.09f * k, a = k * 2.4f + seed, l = tall * (0.3f - 0.03f * k);
                var b = Vector3.Lerp(foot, top, f);
                var e = b + new Vector3(Mathf.Cos(a) * l, l * 0.45f, Mathf.Sin(a) * l);
                m.Limb(b, e, 0.17f, 0.05f, S.Bark, 5, k, 0f, false, 0.4f, 0.6f).Limb(e, e + new Vector3(Mathf.Cos(a + 1f), 0.9f, Mathf.Sin(a + 1f)) * l * 0.4f, 0.05f, 0.015f, S.Bark, 4);
                if (k % 2 == 0)
                    for (int q = 0; q < 4; q++)   // (grey moss hanging off it)
                        m.Limb(Vector3.Lerp(b, e, 0.3f + 0.2f * q), Vector3.Lerp(b, e, 0.3f + 0.2f * q) + Vector3.down * (0.8f + Hs(seed, q, 7414)), 0.12f, 0.02f, S.Mossy, 4, q, 0f, false, 0.4f, 0.8f);
            }
        }

        // ------------------------------------------------------------------ the traps' housings

        void Traps()
        {
            var m = new RockMesh();
            var g = new RockMesh();
            var w = new WildMesh();
            foreach (var h in T.Hazards)
            {
                if (h.Id == "darts")
                {   // a great face on the wall it comes from, its mouth full of holes
                    var o = Vec2.Normalize(h.A - OnRoad(h.A));
                    var p = OnRoad(h.A) + o * 11.75f;
                    var side = new Vec2(-o.Y, o.X);
                    double y = Lie(OnRoad(h.A));
                    Band(g, p - side * 2.6f, p + side * 2.6f, y + 0.9, y + 6.1, 2, U(-o) - U(Vec2.Zero));
                    for (int j = 0; j < 2; j++)
                        for (int k = 0; k < 4; k++)
                            w.Limb(U(p + side * (0.55f * k - 0.83f), y + 1.35 + 0.75 * j), U(p - o * 0.12f + side * (0.55f * k - 0.83f), y + 1.35 + 0.75 * j), 0.17f, 0.17f, S.Dark, 8, 1, 0f, true, 0f, 0.05f);
                }
                else if (h.Id == "stone_wheel")
                {   // its slot
                    var o = Vec2.Normalize(h.A - h.B);
                    var p = OnRoad(h.A) + o * 11.9f;
                    var side = new Vec2(-o.Y, o.X);
                    double y = Lie(OnRoad(h.A));
                    var n = U(-o) - U(Vec2.Zero);
                    w.Quad(U(p - side * 1.0f, y), U(p + side * 1.0f, y), U(p + side * 1.0f, y + 4.2), U(p - side * 1.0f, y + 4.2), n, S.Dark, 0f, 0.05f);
                    foreach (float s in new[] { -1f, 1f })
                    {
                        Vec2 a = p + side * (s * 1.05f), b = p + side * (s * 1.9f);
                        m.Quad(U(a - o * 0.5f, y), U(b - o * 0.5f, y), U(b - o * 0.5f, y + 4.9), U(a - o * 0.5f, y + 4.9), n, 11f);
                        m.Quad(U(a, y), U(a - o * 0.5f, y), U(a - o * 0.5f, y + 4.9), U(a, y + 4.9), U(side * -s) - U(Vec2.Zero), 11f);
                        m.Quad(U(b, y), U(b - o * 0.5f, y), U(b - o * 0.5f, y + 4.9), U(b, y + 4.9), U(side * s) - U(Vec2.Zero), 11f);
                    }
                    Band(g, p - o * 0.52f - side * 1.9f, p - o * 0.52f + side * 1.9f, y + 4.1, y + 5.2, 1, n);
                    // the groove it runs in
                    Vec2 e = h.B - o * 1.6f;
                    w.Quad(U(p - side * 0.5f, y + 0.07), U(p + side * 0.5f, y + 0.07), U(e + side * 0.5f, y + 0.07), U(e - side * 0.5f, y + 0.07), Vector3.up, S.Dark, 0.1f, 0.3f);
                }
            }
            m.Commit(Root, "traps", _blocks);
            g.Commit(Root, "traps carved", _glyphs);
            w.Commit(Root, "trap holes", false);
        }

        // ------------------------------------------------------------------ the air

        sealed class Mote { public Transform T = null!; public Transform? L, R; public Vec2 Home; public float Seed; public int Kind; }
        readonly List<Mote> _motes = new List<Mote>();
        readonly List<Renderer> _haze = new List<Renderer>();
        Transform? _rain;
        Material _rainM = null!;

        void Air()
        {
            // light coming down through the leaves
            var sun = new Vector3(-0.42f, 1f, 0.52f);
            for (int k = 0; k < 26; k++)
            {
                double s = T.LapLen * (k + Hs(k, 1, 7421)) / 26.0;
                var p = By(s, (k % 2 == 0 ? 1 : -1) * (6.0 + 8.0 * Hs(k, 2, 7421)));
                if (Indoors(p, 4f) || T.DipAt(p).Dip != null || p.Y < -142 && p.X > 46)
                    continue;
                float w = 1.6f + 1.8f * Hs(k, 3, 7421);
                Beam(L(p), L(p) + sun * 19f, w, _beamOut);
            }
            // butterflies by the road, fireflies in the swamp
            var wing = new[] { new Color(0.15f, 0.55f, 1.2f), new Color(1.3f, 0.62f, 0.05f), new Color(1.2f, 1.1f, 0.2f), new Color(1.0f, 0.2f, 0.45f) };
            var mats = Array.ConvertAll(wing, c => Mats.Unlit(c, "jungle_wing", true));
            var fly = SoftPuff.Mat(new Color(1.5f, 1.8f, 0.4f, 0.95f), "jungle_firefly");
            for (int k = 0; k < 70; k++)
            {
                double s = T.LapLen * (k + 0.3) / 70.0;
                var p = By(s, (k % 2 == 0 ? 1 : -1) * (6.5 + 5.0 * Hs(k, 4, 7421)));
                if (Indoors(p, 2f) || T.DipAt(p).Dip != null)
                    continue;
                bool f = Swampy(p) > 0.5f;
                var o = new Mote { Home = p, Seed = k * 1.37f, Kind = f ? 1 : 0, T = Node(f ? "firefly" : "butterfly") };
                if (f)
                {
                    var q = RockMesh.Put(o.T, "glow", SoftPuff.Quad, fly, false)!.transform;
                    q.localScale = Vector3.one * 0.16f;
                    o.L = q;
                }
                else
                {
                    o.L = Node("l", o.T);
                    o.R = Node("r", o.T);
                    RockMesh.Put(o.L, "wing", WingMesh(1f), mats[k % 4], false);
                    RockMesh.Put(o.R, "wing", WingMesh(-1f), mats[k % 4], false);
                }
                _motes.Add(o);
            }
            // mist lying in the swamp and along the river
            var haze = SoftPuff.Mat(new Color(0.86f, 0.98f, 0.8f, 0.16f), "jungle_haze");
            for (int k = 0; k < 44; k++)
            {
                var p = k % 3 == 0 ? V(80 + 34 * (Hs(k, 5, 7421) - 0.5), Mathf.Lerp(-135, 40, Hs(k, 6, 7421))) : V(Mathf.Lerp(-98, -10, Hs(k, 5, 7421)), Mathf.Lerp(14, 92, Hs(k, 6, 7421)));
                if (RoadDist(p) < 10.0)
                    continue;
                var r = RockMesh.Put(Root, "haze", SoftPuff.Quad, haze, false)!.GetComponent<Renderer>();
                r.transform.localPosition = U(p, 0.9 + 0.8 * Hs(k, 7, 7421));
                r.transform.localScale = Vector3.one * (4f + 4f * Hs(k, 8, 7421));
                _haze.Add(r);
            }
            // rain, round the camera, only in the flood
            _rainM = Mats.Unlit(new Color(0.8f, 0.92f, 0.9f, 0.4f), "jungle_rain", true);
            var rain = new RockMesh();
            for (int k = 0; k < 420; k++)
            {
                float a = Hs(k, 1, 7422) * 6.28f, d = 2.5f + 15f * Hs(k, 2, 7422), y = 14f * Hs(k, 3, 7422) - 4f;
                var c = new Vector3(Mathf.Cos(a) * d, y, Mathf.Sin(a) * d);
                var side = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)) * (0.006f + 0.0009f * d);
                foreach (float q in new[] { 0f, 14f })   // (twice over, one on the other: it falls round and round)
                    rain.Quad(c + side + Vector3.up * q, c - side + Vector3.up * q, c - side + Vector3.up * (q + 0.75f), c + side + Vector3.up * (q + 0.75f), new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)));
            }
            _rain = rain.Commit(Root, "rain", _rainM, false)?.transform;
            if (_rain != null)
                Shown(_rain, false);
        }

        static Mesh WingMesh(float s)
        {
            var m = new RockMesh();
            m.Quad(Vector3.zero, new Vector3(s * 0.12f, 0, 0.2f), new Vector3(s * 0.3f, 0, 0.17f), new Vector3(s * 0.22f, 0, 0), Vector3.up);
            m.Quad(Vector3.zero, new Vector3(s * 0.22f, 0, 0), new Vector3(s * 0.2f, 0, -0.14f), new Vector3(s * 0.05f, 0, -0.12f), Vector3.up);
            return m.ToMesh("wing");
        }

        void AirFrame(float now)
        {
            foreach (var o in _motes)
            {
                float a = now * (o.Kind == 1 ? 0.35f : 0.8f) + o.Seed;
                var p = o.Home + V(Math.Cos(a) + 0.5 * Math.Sin(a * 2.3), Math.Sin(a * 1.3) + 0.4 * Math.Cos(a * 2.9)) * 1.6f;
                o.T.localPosition = U(p, 1.3 + 0.7 * Math.Sin(a * 1.9) + 0.12 * Math.Sin(now * 7.0 + o.Seed));
                if (o.Kind == 1)
                {
                    SoftPuff.Face(o.L!, 0f);
                    o.L!.localScale = Vector3.one * (0.05f + 0.16f * Mathf.Max(0f, Mathf.Sin(now * (Calm.On ? 1.2f : 1.7f) + o.Seed * 3f)));
                    continue;
                }
                o.T.localRotation = Quaternion.Euler(0, a * 57f + 90f * Mathf.Sin(a * 1.7f), 0);
                float f = 48f * Mathf.Sin(now * (Calm.On ? 7.5f : 15f) + o.Seed * 5f) + 14f;
                o.L!.localRotation = Quaternion.Euler(0, 0, f);
                o.R!.localRotation = Quaternion.Euler(0, 0, -f);
            }
            for (int k = 0; k < _haze.Count; k++)
                if (_haze[k].isVisible || Time.frameCount < 5)
                    SoftPuff.Face(_haze[k].transform, 5f * Mathf.Sin(now * 0.2f + k));
            float wet = _flood * (1f - Mathf.Clamp01(_dark * 2.4f));
            if (_rain == null)
                return;
            Shown(_rain, wet > 0.02f);
            var cam = Camera.main;
            if (wet <= 0.02f || cam == null)
                return;
            _rain.position = cam.transform.position - Vector3.up * (14f - Mathf.Repeat(-now * 17f, 14f));
            _rainM.SetColor(BaseId, new Color(0.8f, 0.92f, 0.9f, 0.42f * wet));
        }
    }
}
