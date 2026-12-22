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
    /// <summary>What people built up here: the grand hotel, the bar that never shut, the chalet the last avalanche went through, the
    /// cable car and its station, the ski jump, the race piste's gates and nets, the bobsleigh run, the boat sheds by the lake.</summary>
    public sealed partial class SnowView
    {
        static readonly Vec2 Bar = V(-19, -1), CableHut = V(-9, -67), JumpEnd = V(-51, -56), Tub = V(-13.5, 12.5);
        const float BarW = 12f, BarL = 15f;

        Vec2 ShedAt => By(Lap(26, 0.4), 13.6);

        static Vec2 HotelMid => SnowTrack.Hotel.Position + SnowTrack.Hotel.Size * 0.5f;
        static Vec2 ChaletMid => SnowTrack.Chalet.Position + SnowTrack.Chalet.Size * 0.5f;

        /// <summary>Where the cable goes into the station's south wall, and which way it comes up to it.</summary>
        Vec2 CableIn => By(Lap(11, 0.6), -13.0);

        /// <summary>Is something standing at p, or meant to be seen past?</summary>
        bool Taken(Vec2 p)
            => SnowTrack.Hotel.Grow(5f).HasPoint(p) || SnowTrack.Chalet.Grow(6f).HasPoint(p) || Vec2.Distance(p, Bar) < 17f || Vec2.Distance(p, Tub) < 7f || Vec2.Distance(p, ShedAt) < 12f
               || Seg(p, CableHut, CableIn).D < 7.0 || Vec2.Distance(p, CableHut) < 11f || Seg(p, SnowTrack.JumpTower, JumpEnd).D < 9.0;

        void VillageSolid()
        {
            void Block(Vec2 mid, double w, double l, double high, double yaw = 0.0) => Collider(V3(w, high + 6.0, l), W3(mid, Lie(mid) + high * 0.5 - 3.0), yaw);
            var h = SnowTrack.Hotel.Size;
            Block(HotelMid, h.X, h.Y, 20);
            Block(Bar, BarW, BarL, 8);
            Block(ChaletMid, 12, 11, 6, 20);
            Block(ShedAt, 9, 13, 7, YawDeg(Going(Lap(26, 0.4))));
            Block(SnowTrack.JumpTower, 6, 6, 30);
            Block(CableHut, 8, 8, 8);
            // the bobsleigh run's walls
            var c = Run(3.0);
            for (int i = 0; i < c.Count - 1; i++)
                foreach (float side in new[] { -1f, 1f })
                {
                    Vec2 a = c[i].P + c[i].N * (side * 3.45f), b = c[i + 1].P + c[i + 1].N * (side * 3.45f), m = (a + b) * 0.5f;
                    if (!RunWall(a) || !RunWall(b))
                        continue;
                    Collider(V3(0.8, 2.6, Vec2.Distance(a, b) + 0.25), W3(m, Lie(m) + 0.1), YawDeg(b - a));
                }
        }

        bool RunWall(Vec2 p) => RoadDist(p) > W * 0.5 + 2.6;

        /// <summary>The bobsleigh run's middle, step metres apart: where, and which way is right (its corners mitred).</summary>
        List<(Vec2 P, Vec2 N, double S)> Run(double step)
        {
            var pts = T.Shortcuts[0].Pts;
            Vec2 Nor(int i)
            {
                var a = Vec2.Normalize(pts[Math.Max(1, i)] - pts[Math.Max(1, i) - 1]);
                int j = Math.Min(i, pts.Count - 2);
                var b = Vec2.Normalize(pts[j + 1] - pts[j]);
                Vec2 n0 = new Vec2(-a.Y, a.X), n1 = new Vec2(-b.Y, b.X), m = Vec2.Normalize(n0 + n1);
                return m / Math.Max(0.5f, Vec2.Dot(m, n0));
            }
            var o = new List<(Vec2, Vec2, double)>();
            double s = 0.0;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                double len = Vec2.Distance(pts[i], pts[i + 1]);
                int n = Math.Max(1, (int)Math.Round(len / step));
                for (int k = i == 0 ? 0 : 1; k <= n; k++)
                    o.Add((Vec2.Lerp(pts[i], pts[i + 1], (float)k / n), Vec2.Lerp(Nor(i), Nor(i + 1), (float)k / n), s + len * k / n));
                s += len;
            }
            return o;
        }

        // ------------------------------------------------------------------ building

        Matrix4x4 Stand(Vec2 p, double yawDeg, double lift = 0.0) => Matrix4x4.TRS(L(p, lift), Quaternion.Euler(0, (float)yawDeg, 0), Vector3.one);

        RockMesh _lit = null!;

        /// <summary>A window, lit or not: n its way out, at the wall's face.</summary>
        void Window(WildMesh m, Vector3 c, Vector3 n, float w, float h, bool lit)
        {
            var u = Vector3.Cross(Vector3.up, n).normalized;
            var turn = Quaternion.LookRotation(n);
            m.Box(c, new Vector3(w + 0.36f, h + 0.36f, 0.16f), S.Plank, turn, 0.85f).Box(c + Vector3.down * (h * 0.5f + 0.22f) + n * 0.12f, new Vector3(w + 0.5f, 0.16f, 0.4f), S.Snow, turn, 0.95f);
            Vector3 P(float x, float y) => m.At.MultiplyPoint3x4(c + n * 0.1f + u * (x * w * 0.5f) + Vector3.up * (y * h * 0.5f));
            if (lit)
                _lit.Quad(P(-1, -1), P(1, -1), P(1, 1), P(-1, 1), m.At.MultiplyVector(n));
            else
                m.Box(c + n * 0.05f, new Vector3(w, h, 0.12f), S.Dark, turn, 0.5f);
            m.Box(c + n * 0.13f, new Vector3(0.09f, h, 0.05f), S.Plank, turn, 0.7f).Box(c + n * 0.13f, new Vector3(w, 0.09f, 0.05f), S.Plank, turn, 0.7f);
        }

        /// <summary>A timber house on a stone foot, w across, l along z, a steep roof along z with a winter's snow on it.</summary>
        void House(WildMesh m, float w, float l, float wall, float roof, float foot, int floors, int seed, bool balcony, float dark = 0.25f)
        {
            float hw = w * 0.5f, hl = l * 0.5f;
            m.Box(new Vector3(0, foot * 0.5f - 2.5f, 0), new Vector3(w + 0.5f, foot + 5f, l + 0.5f), S.Ruin, null, 0.5f);
            m.Box(new Vector3(0, (foot + wall) * 0.5f, 0), new Vector3(w, wall - foot, l), S.Plank, null, 0.5f);
            Vector3 top = new Vector3(0, wall + roof, 0);
            foreach (float s in new[] { -1f, 1f })
            {
                m.Tri(new Vector3(-hw, wall, s * hl), new Vector3(hw, wall, s * hl), top + Vector3.forward * (s * hl), Vector3.forward * s, S.Plank, 0.4f, 0.6f);
                // the roof: boards under, snow on top, thick at the eave
                float over = 1.5f, ey = wall - roof / hw * over, zl = hl + 1.4f;
                Vector3 E(float z, float up) => new Vector3(s * (hw + over), ey + up, z);
                Vector3 R(float z, float up) => new Vector3(0, wall + roof + 0.1f + up, z);
                var n = new Vector3(s * roof, hw, 0).normalized;
                m.Quad(E(-zl, 0), E(zl, 0), R(zl, 0), R(-zl, 0), -n, S.Bark, 0.3f, 0.5f);
                const int Nz = 7;
                for (int k = 0; k < Nz; k++)
                {
                    float z0 = Mathf.Lerp(-zl, zl, (float)k / Nz), z1 = Mathf.Lerp(-zl, zl, (k + 1f) / Nz), u0 = 0.75f + 0.35f * Hs(k, seed, 8501), u1 = 0.75f + 0.35f * Hs(k + 1, seed, 8501);
                    m.Quad(E(z0, u0), E(z1, u1), R(z1, 0.7f), R(z0, 0.7f), n, S.Snow, 0.8f, 1f).Quad(E(z0, -0.1f), E(z1, -0.1f), E(z1, u1), E(z0, u0), Vector3.right * s, S.Snow, 0.55f, 0.85f);
                }
                foreach (float z in new[] { -1f, 1f })
                    m.Quad(E(z * zl, -0.1f), R(z * zl, -0.1f), R(z * zl, 0.7f), E(z * zl, 0.8f), Vector3.forward * z, S.Snow, 0.6f, 0.9f).Limb(E(z * (zl - 0.1f), -0.3f), R(z * (zl - 0.1f), -0.3f), 0.2f, 0.2f, S.Bark, 5, 0, 0f, true);
            }
            float each = (wall - foot) / floors;
            for (int f = 0; f < floors; f++)
            {
                float y = foot + each * (f + 0.55f);
                int nz = Math.Max(2, (int)(l / 3.2f)), nx = Math.Max(2, (int)(w / 3.4f));
                foreach (float s in new[] { -1f, 1f })
                {
                    for (int k = 0; k < nz; k++)
                        Window(m, new Vector3(s * hw, y, Mathf.Lerp(-hl, hl, (k + 0.5f) / nz)), Vector3.right * s, 1.2f, 1.5f, Hs(k + 31 * f, (int)s + 3, seed) > dark);
                    for (int k = 0; k < nx; k++)
                        Window(m, new Vector3(Mathf.Lerp(-hw, hw, (k + 0.5f) / nx), y, s * hl), Vector3.forward * s, 1.2f, 1.5f, Hs(k + 31 * f, (int)s + 7, seed) > dark);
                    if (!balcony || f == 0)
                        continue;
                    var o = new Vector3(s * (hw + 0.7f), foot + each * f + 0.1f, 0);
                    m.Box(o, new Vector3(1.4f, 0.18f, l - 1f), S.Bark, null, 0.5f).Box(o + new Vector3(s * 0.6f, 1.0f, 0), new Vector3(0.1f, 0.1f, l - 1f), S.Bark, null, 0.6f).Box(o + new Vector3(s * 0.6f, 1.12f, 0), new Vector3(0.28f, 0.14f, l - 1f), S.Snow, null, 0.95f);
                    for (int k = 0; k <= nz * 3; k++)
                        m.Box(o + new Vector3(s * 0.6f, 0.55f, Mathf.Lerp(-hl + 0.6f, hl - 0.6f, k / (nz * 3f))), new Vector3(0.08f, 0.9f, 0.16f), S.Plank, null, 0.7f);
                }
            }
            var c = new Vector3(hw * 0.45f, wall + roof * 0.75f, -hl * 0.4f);
            m.Box(c, new Vector3(1.3f, 3.6f, 1.3f), S.Ruin, null, 0.45f).Blob(c + Vector3.up * 1.9f, new Vector3(0.85f, 0.4f, 0.85f), S.Snow, seed, 0.1f, 0.7f, 1f);
        }

        void VillageLooks()
        {
            _lit = new RockMesh();
            var m = new WildMesh();
            Hotel(m);
            BarLooks(m);
            Chalet(m);
            Jump(m);
            Sheds(m);
            m.At = Stand(CableHut, YawDeg(CableIn - CableHut) * -1.0);
            House(m, 8f, 8f, 5f, 3f, 1.2f, 1, 5, false, 0f);
            m.At = Matrix4x4.identity;
            Put(Root, "village", m, Bright(1.75f), true);
            _lit.Commit(Root, "lit windows", Mats.Glowing(new Color(1f, 0.75f, 0.35f), new Color(2.6f, 1.45f, 0.5f), "snow_window"), false);
        }

        void Hotel(WildMesh m)
        {
            m.At = Stand(HotelMid, 0);
            var h = SnowTrack.Hotel.Size;
            House(m, h.X - 3f, h.Y - 6f, 15f, 9.5f, 3.4f, 4, 1, true);
            // a tower at each end of the front, their caps like candle snuffers
            foreach (float z in new[] { -1f, 1f })
            {
                var o = new Vector3(-h.X * 0.5f + 3.2f, 0, z * (h.Y * 0.5f - 3.2f));
                float high = z < 0f ? 25f : 21f;
                m.Limb(o + Vector3.down * 4f, o + Vector3.up * 3.6f, 3.5f, 3.4f, S.Ruin, 10, 1, 0f, false, 0.35f, 0.6f).Limb(o + Vector3.up * 3.6f, o + Vector3.up * high, 3.1f, 3.1f, S.Plank, 10, 1, 0f, true, 0.45f, 0.65f);
                m.Skirt(o + Vector3.up * high, 4.2f, 10f, S.Bark, 3, 0.4f, 0.7f, 10).Skirt(o + Vector3.up * (high + 0.6f), 4.1f, 9.8f, S.Snow, 5, 0.75f, 1f, 10);
                m.Limb(o + Vector3.up * (high + 9.8f), o + Vector3.up * (high + 12.4f), 0.09f, 0.05f, S.Gold, 5);
                for (int f = 0; f < 5; f++)
                    for (int k = 0; k < 5; k++)
                    {
                        float a = (k * 72f + f * 14f) * Mathf.Deg2Rad;
                        var n = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                        if (5.6f + f * 3.6f < high - 1.5f)
                            Window(m, o + n * 3.06f + Vector3.up * (5.6f + f * 3.6f), n, 1.0f, 1.7f, Hs(k, f, 8511) > 0.3f);
                    }
            }
            // the way in: a canopy on posts, a strip of red carpet, two fires
            var d = new Vector3(-h.X * 0.5f + 1.2f, 0, 0);
            m.Box(d + new Vector3(-1.4f, 4.3f, 0), new Vector3(4.2f, 0.3f, 7f), S.Bark, null, 0.5f).Box(d + new Vector3(-1.4f, 4.75f, 0), new Vector3(4.5f, 0.6f, 7.3f), S.Snow, null, 0.95f).Box(d + new Vector3(-1.6f, 0.12f, 0), new Vector3(4.4f, 0.1f, 3f), S.Paint, null, 0.7f);
            foreach (float z in new[] { -3f, 3f })
                m.Limb(d + new Vector3(-3.1f, -1, z), d + new Vector3(-3.1f, 4.3f, z), 0.2f, 0.2f, S.Gold, 8);
            Window(m, d + new Vector3(0.42f, 1.9f, 0), Vector3.left, 2.6f, 3.2f, true);
        }

        readonly List<Transform> _beat = new List<Transform>();
        Renderer? _neon;

        /// <summary>The bar: its deck out over the shore, long tables, a wall of speakers that jump, lamps on strings, a tub of hot water, and a
        /// glass with an olive in it drawn in light (nothing here is written down).</summary>
        void BarLooks(WildMesh m)
        {
            m.At = Stand(Bar, 0);
            House(m, BarW, BarL, 5.2f, 3.6f, 1.0f, 1, 2, false, 0f);
            float y = 0.55f;
            m.Box(new Vector3(7.4f, y - 0.8f, 0), new Vector3(3.6f, 1.6f, BarL), S.Plank, null, 0.6f).Box(new Vector3(1.5f, y - 1.6f, 12.4f * -1f), new Vector3(15.4f, 3.2f, 10f), S.Plank, null, 0.6f);   // (z runs the other way in Unity: toward the lake)
            // the bar outside: bottles on lit shelves
            m.Box(new Vector3(6.4f, 1.6f, 2.6f), new Vector3(0.9f, 1.2f, 6f), S.Bark, null, 0.6f).Box(new Vector3(6.4f, 2.28f, 2.6f), new Vector3(1.2f, 0.14f, 6.2f), S.Gold, null, 0.7f);
            m.At = Matrix4x4.identity;
            var deck = L(Bar) + Vector3.up * y;
            var t = new ToyMesh();
            for (int k = 0; k < 22; k++)
                t.Rod(deck + new Vector3(6.15f, 2.2f + 0.7f * (k % 2), -0.1f + 0.25f * k), deck + new Vector3(6.15f, 2.62f + 0.7f * (k % 2), -0.1f + 0.25f * k), 0.07f, new[] { C.Green, C.Gold, C.Rust, C.Cold, C.Red }[k % 5]);
            foreach (var p in Tables)
            {
                t.Box(deck + p + new Vector3(0, 0.95f, 0), new Vector3(1.1f, 0.12f, 2.8f), C.Tan).Box(deck + p + new Vector3(0, 0.45f, 1.1f), new Vector3(0.8f, 0.9f, 0.12f), C.Brown).Box(deck + p + new Vector3(0, 0.45f, -1.1f), new Vector3(0.8f, 0.9f, 0.12f), C.Brown);
                for (int k = 0; k < 4; k++)
                    t.Rod(deck + p + new Vector3(0.38f * (k % 2 == 0 ? 1 : -1), 1.0f, -1.1f + 0.7f * k), deck + p + new Vector3(0.38f * (k % 2 == 0 ? 1 : -1), 1.26f, -1.1f + 0.7f * k), 0.09f, k % 2 == 0 ? C.Gold : C.Cream);
            }
            // lamps on strings from the eave to the deck's posts
            for (int q = 0; q < 6; q++)
            {
                Vector3 a = deck + new Vector3(5.6f, 4.6f, -6f + 2.4f * q), b = deck + new Vector3(9.1f, 3.9f, -7f + 2.8f * q);
                if (q >= 3)
                    (a, b) = (deck + new Vector3(-5f + 4.6f * (q - 3), 4.4f, -7.4f), deck + new Vector3(-6f + 5.4f * (q - 3), 3.9f, -17.2f));
                t.Rod(b + Vector3.down * 4.2f, b + Vector3.up * 0.2f, 0.09f, C.Brown);
                for (int k = 0; k <= 8; k++)
                    t.Ball(Vector3.Lerp(a, b, k / 8f) + Vector3.down * (0.8f * Mathf.Sin(Mathf.PI * k / 8f)), 0.11f, k % 3 == 0 ? C.TailLamp : k % 3 == 1 ? C.Lamp : C.Sign);
            }
            t.Put(Root, "bar things", false);
            // speakers, jumping on the beat
            foreach (var p in new[] { new Vector3(-5.4f, 0, -8.6f), new Vector3(-5.4f, 1.7f, -8.6f), new Vector3(7.6f, 0, -8.6f), new Vector3(7.6f, 1.7f, -8.6f) })
            {
                var g = Node("speaker");
                g.localPosition = deck + p;
                new ToyMesh().Box(new Vector3(0, 0.82f, 0), new Vector3(1.5f, 1.64f, 1.1f), C.Dark).Lathe(new Vector3(0, 0.62f, -0.56f), C.Grey, new[] { (0f, 0.12f), (0.2f, 0.02f), (0.52f, 0f), (0.56f, 0.06f) }, 14, Quaternion.Euler(-90, 0, 0)).Lathe(new Vector3(0, 1.32f, -0.56f), C.Gold, new[] { (0f, 0.08f), (0.22f, 0f), (0.24f, 0.04f) }, 12, Quaternion.Euler(-90, 0, 0)).Put(g, "speaker");
                _beat.Add(g);
            }
            // the glass, over the roof's front
            var n = new WildMesh();
            void Tube(params Vector3[] p)
            {
                for (int k = 0; k + 1 < p.Length; k++)
                    n.Limb(p[k], p[k + 1], 0.13f, 0.13f, S.Snow, 6, 0, 0f, true, 1f, 1f);
            }
            Tube(new Vector3(-1.9f, 3.6f, 0), new Vector3(1.9f, 3.6f, 0), new Vector3(0, 1.5f, 0), new Vector3(-1.9f, 3.6f, 0));
            Tube(new Vector3(0, 1.5f, 0), new Vector3(0, 0, 0));
            Tube(new Vector3(-1.1f, 0, 0), new Vector3(1.1f, 0, 0));
            Tube(new Vector3(-0.5f, 2.5f, 0), new Vector3(1.5f, 4.4f, 0));
            var sign = RockMesh.Put(Root, "a glass", n.ToMesh("glass"), Mats.Glowing(new Color(1f, 0.3f, 0.5f), new Color(5f, 0.7f, 1.9f), "snow_neon"), false);
            var olive = new WildMesh().Blob(new Vector3(0.12f, 3.05f, 0), new Vector3(0.36f, 0.3f, 0.3f), S.Snow, 0, 0f, 1f, 1f);
            if (sign == null)
                return;
            sign.transform.localPosition = L(Bar) + new Vector3(6.4f, 5.6f, -1.5f);
            sign.transform.localRotation = Quaternion.Euler(0, 14f, 0);
            sign.transform.localScale = Vector3.one * 1.15f;
            _neon = sign.GetComponent<Renderer>();
            RockMesh.Put(sign.transform, "olive", olive.ToMesh("olive"), Mats.Glowing(new Color(0.4f, 1f, 0.3f), new Color(1f, 4f, 0.6f), "snow_neon_green"), false);
            new WildMesh().Limb(L(Bar) + new Vector3(6.4f, 2f, -1.5f), L(Bar) + new Vector3(6.4f, 5.7f, -1.5f), 0.14f, 0.14f, S.Dark, 6).Commit(Root, "its post");
            // the tub
            var tub = L(Tub).WithY(deck.y + 0.1f);
            new ToyMesh().Lathe(tub + Vector3.down * 0.6f, C.Tan, new[] { (2.2f, 0f), (2.3f, 1.5f), (2.05f, 1.5f), (2.0f, 1.2f) }, 18).Lathe(tub, C.Cold, new[] { (2.05f, 0.66f), (0f, 0.68f) }, 18).Put(Root, "tub");
        }

        /// <summary>The tables on the bar's deck (from the deck's middle; Unity's own axes).</summary>
        static readonly Vector3[] Tables = { new Vector3(-3.2f, 0, -10.6f), new Vector3(0.4f, 0, -12.8f), new Vector3(4.2f, 0, -10.8f), new Vector3(-2.4f, 0, -14.8f) };

        /// <summary>Knocked over on its side and buried to the eaves, smoke still coming out of it.</summary>
        void Chalet(WildMesh m)
        {
            m.At = Matrix4x4.TRS(L(ChaletMid, -2.2), Quaternion.Euler(11f, -20f, 17f), Vector3.one);
            House(m, 11f, 12f, 5.4f, 4.2f, 1.2f, 1, 3, true, 0.75f);
            m.At = Matrix4x4.identity;
            for (int k = 0; k < 30; k++)   // (the snow that did it, and what it brought along)
            {
                float a = Hs(k, 1, 8521) * Mathf.PI * 2f, r = 6f + 4.5f * Hs(k, 2, 8521), b = 1.4f + 1.7f * Hs(k, 3, 8521);
                var p = ChaletMid + V(Math.Cos(a) * r * 1.1, Math.Sin(a) * r * 0.85);
                m.Blob(L(p, 0.1), new Vector3(b * 1.4f, b * 0.8f, b * 1.2f), S.Snow, k, 0.24f, 0.55f, 1f, null, 9, 5);
                if (k % 5 == 0)
                    m.Limb(L(p, 0.3), L(p, 1.0) + new Vector3(2.6f * Mathf.Cos(a * 3f), 1.6f, 2.6f * Mathf.Sin(a * 3f)), 0.3f, 0.16f, S.Bark, 6, k, 0.1f, true);
            }
        }

        /// <summary>The ski jump: a tower with a cabin on it and its long curved track down to the lip.</summary>
        void Jump(WildMesh m)
        {
            Vec2 a = SnowTrack.JumpTower, b = JumpEnd, d = Vec2.Normalize(b - a), n = new Vec2(-d.Y, d.X);
            double top = Lie(a) + 31.0, lip = Lie(b) + 4.0;
            foreach (float s in new[] { -1f, 1f })
                foreach (float q in new[] { -1f, 1f })
                    m.Limb(U(a + n * (s * 2.6f) + d * (q * 2.6f), Lie(a) - 3.0), U(a + n * (s * 1.8f) + d * (q * 1.8f), top), 0.4f, 0.3f, S.Dark, 6, 0, 0f, false, 0.5f, 0.8f);
            for (int k = 0; k < 7; k++)
                foreach (float s in new[] { -1f, 1f })
                {
                    double y0 = Lie(a) + 4.2 * k, y1 = y0 + 4.2;
                    float w0 = 2.6f - 0.11f * k;
                    m.Limb(U(a + n * (s * w0) - d * w0, y0), U(a + n * (s * w0) + d * w0, y1), 0.14f, 0.14f, S.Paint, 5).Limb(U(a + n * w0 + d * (s * w0), y1), U(a - n * w0 + d * (s * w0), y0), 0.14f, 0.14f, S.Paint, 5);
                }
            m.At = Matrix4x4.TRS(U(a - d * 1.5f, top), Along(d), Vector3.one);
            House(m, 5.4f, 5f, 3.4f, 2f, 0.4f, 1, 4, false, 0f);
            m.At = Matrix4x4.identity;
            const int N = 22;
            Vector3 P(int k, float side, double up)
            {
                float f = (float)k / N;
                double y = lip + (top - 0.6 - lip) * Math.Pow(1.0 - f, 1.75) - 1.2 * Math.Sin(Math.PI * f) * f;
                return U(Vec2.Lerp(a + d * 1.5f, b, f) + n * side, y + up);
            }
            for (int k = 0; k < N; k++)
            {
                m.Quad(P(k, -1.9f, 0), P(k + 1, -1.9f, 0), P(k + 1, 1.9f, 0), P(k, 1.9f, 0), Vector3.up, S.Snow, 0.9f, 0.9f).Quad(P(k, -2f, -0.5), P(k + 1, -2f, -0.5), P(k + 1, 2f, -0.5), P(k, 2f, -0.5), Vector3.down, S.Dark, 0.3f, 0.4f);
                foreach (float s in new[] { -1f, 1f })
                    m.Quad(P(k, 2f * s, -0.5), P(k + 1, 2f * s, -0.5), P(k + 1, 2f * s, 0.7), P(k, 2f * s, 0.7), U(n * s) - U(Vec2.Zero), S.Paint, 0.5f, 0.8f).Quad(P(k, 1.95f * s, -0.5), P(k + 1, 1.95f * s, -0.5), P(k + 1, 1.95f * s, 0.7), P(k, 1.95f * s, 0.7), U(n * -s) - U(Vec2.Zero), S.Paint, 0.5f, 0.8f);
                if (k % 5 == 3)
                    foreach (float s in new[] { -1f, 1f })
                    {
                        var foot = P(k, 1.6f * s, 0);
                        m.Limb(new Vector3(foot.x, (float)Lie(V(foot.x, -foot.z)) - 1f, foot.z), foot, 0.24f, 0.2f, S.Dark, 6, 0, 0f, false, 0.5f, 0.8f);
                    }
            }
        }

        /// <summary>Boat sheds on the shore, the near one's roof hanging over toward the road; a jetty frozen in.</summary>
        void Sheds(WildMesh m)
        {
            double yaw = -YawDeg(Going(Lap(26, 0.4)));
            m.At = Stand(ShedAt, yaw);
            House(m, 8.5f, 13f, 5.4f, 4.6f, 0.8f, 1, 6, false, 0.4f);
            m.At = Matrix4x4.identity;
            Vec2 a = By(Lap(25, 0.35), 9.5), o = Vec2.Normalize(V(-0.35, 1));
            for (int k = 0; k < 14; k++)
            {
                var p = a + o * (k * 1.05f);
                m.Box(U(p, 0.75), new Vector3(2.4f, 0.14f, 0.9f), S.Plank, Along(o), 0.55f + 0.3f * Hs(k, 1, 8531));
                if (k % 4 == 0)
                    foreach (float s in new[] { -1.1f, 1.1f })
                        m.Limb(U(p + new Vec2(-o.Y, o.X) * s, -1.0), U(p + new Vec2(-o.Y, o.X) * s, 1.7), 0.16f, 0.14f, S.Bark, 6, k, 0f, true).Blob(U(p + new Vec2(-o.Y, o.X) * s, 1.75), new Vector3(0.24f, 0.16f, 0.24f), S.Snow, k, 0.1f, 0.8f, 1f);
            }
            // a rink on the ice, its boards and goals
            Vec2 c = V(-103, 26);
            foreach (float s in new[] { -1f, 1f })
            {
                m.Box(U(c + V(0, 7.5 * s), 0.5), new Vector3(24f, 1.0f, 0.2f), S.Snow, null, 0.9f).Box(U(c + V(12 * s, 0), 0.5), new Vector3(0.2f, 1.0f, 15f), S.Snow, null, 0.9f).Box(U(c + V(0, 7.5 * s), 1.05), new Vector3(24f, 0.14f, 0.28f), S.Canvas1, null, 0.8f).Box(U(c + V(12 * s, 0), 1.05), new Vector3(0.28f, 0.14f, 15f), S.Canvas1, null, 0.8f);
                m.Limb(U(c + V(9.5 * s, -1.2), 0), U(c + V(9.5 * s, -1.2), 1.3), 0.07f, 0.07f, S.Paint, 6).Limb(U(c + V(9.5 * s, 1.2), 0), U(c + V(9.5 * s, 1.2), 1.3), 0.07f, 0.07f, S.Paint, 6).Limb(U(c + V(9.5 * s, -1.2), 1.3), U(c + V(9.5 * s, 1.2), 1.3), 0.07f, 0.07f, S.Paint, 6, 0, 0f, true);
                m.Box(U(c + V(5 * s, 0), 0.045), new Vector3(0.3f, 0.02f, 15f), S.Paint, null, 0.8f);
            }
        }

        // ------------------------------------------------------------------ the race piste and the bobsleigh run

        void RunLooks()
        {
            var ice = new RockMesh();
            var m = new WildMesh();
            var c = Run(1.5);
            // a trough of ice: flat where karts go, its sides curling up and over
            (float X, float Y)[] cut = { (-4.1f, 1.25f), (-3.75f, 1.5f), (-3.3f, 1.25f), (-3.0f, 0.55f), (-2.6f, 0.1f), (0f, 0.06f), (2.6f, 0.1f), (3.0f, 0.55f), (3.3f, 1.25f), (3.75f, 1.5f), (4.1f, 1.25f) };
            for (int i = 0; i < c.Count - 1; i++)
                for (int q = 0; q < cut.Length - 1; q++)
                {
                    Vec2 a = c[i].P + c[i].N * cut[q].X, b = c[i + 1].P + c[i + 1].N * cut[q].X, e = c[i + 1].P + c[i + 1].N * cut[q + 1].X, d = c[i].P + c[i].N * cut[q + 1].X;
                    bool wall = q < 4 || q > 5;
                    if (wall && !(RunWall(a) && RunWall(b) && RunWall(d) && RunWall(e)) || !wall && RoadDist((a + e) * 0.5f) < W * 0.5 + 0.2)
                        continue;
                    double g = Lie(c[i].P), h = Lie(c[i + 1].P);
                    double Y(Vec2 p, double mid, float up) => Math.Max(Lie(p), wall ? mid : -99.0) + up;
                    ice.Quad(U(a, Y(a, g, cut[q].Y)), U(b, Y(b, h, cut[q].Y)), U(e, Y(e, h, cut[q + 1].Y)), U(d, Y(d, g, cut[q + 1].Y)), new Vector3(0, 1, 0) + (U(c[i].N) - U(Vec2.Zero)) * (q < 2 ? -0.6f : q < 4 ? 1.5f : q < 6 ? 0f : q < 8 ? -1.5f : 0.6f), 22f);
                    if (q == 0 || q == cut.Length - 2)   // (its outside, down into the snow)
                    {
                        var (p0, p1, y0) = q == 0 ? (a, b, cut[0].Y) : (d, e, cut[^1].Y);
                        ice.Quad(U(p0, Lie(p0) - 1.0), U(p1, Lie(p1) - 1.0), U(p1, Y(p1, h, y0)), U(p0, Y(p0, g, y0)), (U(c[i].N) - U(Vec2.Zero)) * (q == 0 ? -1f : 1f), 22f);
                    }
                }
            ice.Commit(Root, "bobsleigh run", _ice, false);
            for (int i = 4; i < c.Count - 4; i += 7)
                foreach (float s in new[] { -1f, 1f })
                    if (RunWall(c[i].P + c[i].N * (s * 4.4f)))
                    {
                        var foot = L(c[i].P + c[i].N * (s * 4.5f));
                        m.Limb(foot, foot + Vector3.up * 3.4f, 0.07f, 0.07f, S.Dark, 5).Box(foot + Vector3.up * 3.0f, new Vector3(0.1f, 0.7f, 1.1f), i / 7 % 2 == 0 ? S.Paint : S.Canvas2, Along(new Vec2(c[i].N.Y, -c[i].N.X)), 0.8f);
                    }
            // the start huts, the finish
            _lit = new RockMesh();
            m.At = Stand(HutAt, -YawDeg(V(-0.55, 0.83)));
            House(m, 6f, 6f, 3.8f, 2.6f, 0.8f, 1, 7, false, 0f);
            m.At = Matrix4x4.identity;
            _lit.Commit(Root, "hut's windows", Mats.Glowing(new Color(1f, 0.75f, 0.35f), new Color(2.6f, 1.45f, 0.5f), "snow_window"), false);
            // gates down the piste, red then blue; a net along the outside of the bends
            int k = 0;
            for (double s = Lap(14, 0.75); s < Lap(20, 0.7); s += 13.0, k++)
                foreach (float side in new[] { -1f, 1f })
                {
                    var st = k % 2 == 0 ? S.Paint : S.Canvas2;
                    Vec2 a = By(s, side * 7.3), b = By(s, side * 8.6);
                    if (ShortcutDist(a) < 4.0 || ShortcutDist(b) < 4.0)
                        continue;
                    m.Limb(L(a), L(a, 2.2), 0.045f, 0.045f, st, 5, 0, 0f, true).Limb(L(b), L(b, 2.2), 0.045f, 0.045f, st, 5, 0, 0f, true);
                    foreach (float q in new[] { -1f, 1f })
                        m.Quad(L(a, 1.1), L(b, 1.1), L(b, 2.0), L(a, 2.0), (U(Going(s)) - U(Vec2.Zero)) * q, st, 0.7f, 0.9f);
                }
            for (double s = Lap(15, 0.0); s < Lap(19, 0.9); s += 2.4)
            {
                Vec2 a = By(s, 9.6), b = By(s + 2.4, 9.6);
                m.Limb(L(a, -0.3), L(a, 1.7), 0.06f, 0.06f, S.Canvas1, 5);
                for (int q = 0; q < 5; q++)
                    m.Limb(L(a, 0.3 + 0.32 * q), L(b, 0.3 + 0.32 * q), 0.022f, 0.022f, S.Canvas1, 3).Limb(L(Vec2.Lerp(a, b, q / 5f), 0.3), L(Vec2.Lerp(a, b, (q + 1f) / 5f), 1.6), 0.018f, 0.018f, S.Canvas1, 3).Limb(L(Vec2.Lerp(a, b, q / 5f), 1.6), L(Vec2.Lerp(a, b, (q + 1f) / 5f), 0.3), 0.018f, 0.018f, S.Canvas1, 3);
            }
            m.Commit(Root, "piste", true);
            // those who came to see it
            for (int q = 0; q < 34; q++)
            {
                double s = Lap(15, 0.1) + (Lap(19, 0.8) - Lap(15, 0.1)) * (q / 34.0 + 0.02 * Hs(q, 1, 8541));
                var p = By(s, 11.2 + 1.8 * Hs(q, 2, 8541));
                if (Vec2.Distance(p, T.Hazards.Find(h => h.Id == "ski_racer")!.B) < 5f || Vec2.Distance(p, T.Hazards.Find(h => h.Id == "giant_snowball")!.A) < 6f)
                    continue;
                var g = Node("fan");
                g.localPosition = L(p);
                g.localRotation = Along(Vec2.Normalize(T.AtLap(s) - p));
                GridlockView.Person(g, 700 + q, null, q % 3 == 0, q % 2 == 0 ? C.Red : C.Teal);
                _fans.Add(g);
            }
        }

        static readonly Vec2 HutAt = V(-70, -134);
        readonly List<Transform> _fans = new List<Transform>();
    }
}
