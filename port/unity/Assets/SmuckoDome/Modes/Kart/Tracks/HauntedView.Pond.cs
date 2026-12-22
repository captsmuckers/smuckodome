using System;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>GHOUL MANOR's pond: black water in a ragged earth bank (the hole itself is a rectangle: Core's), the moon broken up on
    /// it, lily pads with pale flowers, reeds and mist. Visual only.</summary>
    public sealed partial class HauntedView
    {
        void Pond()
        {
            var r = K.Water[0];
            var c = r.GetCenter();
            float hx = r.Size.X * 0.5f, hz = r.Size.Y * 0.5f;
            const double Level = -1.5;
            var black = Mats.Lit(new Color(0.012f, 0.022f, 0.03f), "manor_pond");
            black.SetFloat("_Smoothness", 0.55f);
            var earth = Rock(new Color(0.52f, 0.45f, 0.36f), "manor_bank");
            var glint = Mats.Glowing(new Color(0.4f, 0.42f, 0.38f), new Color(0.5f, 0.56f, 0.52f), "manor_moonlit");
            var pad = Mats.Lit(new Color(0.09f, 0.24f, 0.13f), "manor_lily");
            var petal = Mats.Glowing(new Color(0.7f, 0.65f, 0.75f), new Color(0.35f, 0.3f, 0.45f), "manor_petal");
            var reed = Mats.Lit(new Color(0.16f, 0.2f, 0.1f), "manor_reed");
            var water = new RockMesh();
            water.Quad(U(r.Position, Level), U(V(r.End.X, r.Position.Y), Level), U(r.End, Level), U(V(r.Position.X, r.End.Y), Level), Vector3.up, 6f);
            water.Commit(Root, "pond", black, false);

            // the bank: from the hole's straight edge in and down to a ragged shore under the water
            const int N = 72;
            Vec2 Dir(int k) => V(Math.Cos(k * Math.PI * 2.0 / N), Math.Sin(k * Math.PI * 2.0 / N));
            Vec2 Rim(int k)
            {
                var d = Dir(k);
                return c + d * Math.Min(hx / Math.Max(1e-4f, Math.Abs(d.X)), hz / Math.Max(1e-4f, Math.Abs(d.Y)));
            }
            float Wave(int k) => 0.8f + 0.05f * Mathf.Sin(k * Mathf.PI * 6f / N) + 0.045f * Mathf.Sin(k * Mathf.PI * 14f / N + 1f) + 0.03f * RockMesh.Hash(k % N, 1, 7871);
            Vec2 Shore(int k)
            {
                var d = Dir(k);
                float round = 1f / Mathf.Pow(Mathf.Max(1e-4f, Mathf.Pow(Mathf.Abs(d.X) / hx, 3f) + Mathf.Pow(Mathf.Abs(d.Y) / hz, 3f)), 1f / 3f);
                return c + d * Math.Min(round * Wave(k), Vec2.Distance(Rim(k), c) * 0.94f);
            }
            for (int part = 0; part < 6; part++)
            {
                var bank = new RockMesh();
                for (int k = part * N / 6; k < (part + 1) * N / 6; k++)
                {
                    Vec2 a = Rim(k), b = Rim(k + 1), d = Shore(k + 1), e = Shore(k), m0 = Vec2.Lerp(a, e, 0.45f), m1 = Vec2.Lerp(b, d, 0.45f);
                    double h0 = -0.35 - 0.25 * RockMesh.Hash(k % N, 2, 7871), h1 = -0.35 - 0.25 * RockMesh.Hash((k + 1) % N, 2, 7871);
                    bool ax = Math.Abs(Math.Abs(a.X - c.X) - hx) < 0.01f, bx = Math.Abs(Math.Abs(b.X - c.X) - hx) < 0.01f;
                    if (ax != bx)   // (the hole's corner between them)
                        bank.Tri(U(a, 0.015), U(ax ? V(a.X, b.Y) : V(b.X, a.Y), 0.015), U(b, 0.015), Vector3.up, 4f);
                    bank.Quad(U(a, 0.015), U(b, 0.015), U(m1, h1), U(m0, h0), Vector3.up, 4f);
                    bank.Quad(U(m0, h0), U(m1, h1), U(d, Level - 0.15), U(e, Level - 0.15), Vector3.up, 4f);
                }
                bank.Commit(Root, "bank", earth, false);
            }

            float H(int k, int j) => RockMesh.Hash(k, j, 7872);
            Vec2 In(int k, float most)
            {
                double a = H(k, 1) * Math.PI * 2.0;
                var rim = Shore((int)(a / (Math.PI * 2.0) * N));
                return c + (rim - c) * (most * Mathf.Sqrt(H(k, 2)));
            }
            void Disc(RockMesh m, Vec2 p, Vec2 along, float l, float w, double y, float gap)
            {
                var side = new Vec2(-along.Y, along.X);
                const int S = 14;
                for (int k = 0; k < S; k++)
                {
                    float a0 = gap + (Mathf.PI * 2f - gap * 2f) * k / S, a1 = gap + (Mathf.PI * 2f - gap * 2f) * (k + 1) / S;
                    m.Tri(U(p, y), U(p + along * (Mathf.Cos(a0) * l) + side * (Mathf.Sin(a0) * w), y), U(p + along * (Mathf.Cos(a1) * l) + side * (Mathf.Sin(a1) * w), y), Vector3.up);
                }
            }

            // the moon on the water: a broken path of slivers that lie across the way to it
            var to = Vec2.Normalize(V(150, -330) - c);
            var light = new RockMesh();
            float reach = Math.Min(hx, hz) * 0.72f;
            for (int k = 0; k < 64; k++)
            {   // (thick in the middle, a few strays either side)
                float t = (H(k, 3) * 2f - 1f) * reach, off = (H(k, 4) + H(k, 13) + H(k, 14) - 1.5f) * (1.5f + 0.5f * t / reach);
                float w = (0.16f + 0.5f * H(k, 5)) * Mathf.Max(0.35f, 1f - Mathf.Abs(off) * 0.55f);
                Disc(light, c + to * t + new Vec2(-to.Y, to.X) * off, new Vec2(-to.Y, to.X), w, 0.035f + 0.045f * H(k, 15), Level + 0.02 + 0.0002 * k, 0f);
            }
            light.Commit(Root, "moon on the pond", glint, false);

            RockMesh pads = new RockMesh(), flowers = new RockMesh(), reeds = new RockMesh();
            for (int k = 0; k < 34; k++)
            {
                var p = In(k + 40, 0.93f);
                float a = H(k, 6) * 6.28f, l = 0.45f + 0.5f * H(k, 7);
                Disc(pads, p, V(Math.Cos(a), Math.Sin(a)), l, l, Level + 0.035 + 0.001 * k, 0.28f);
                if (k % 4 != 0)
                    continue;
                for (int q = 0; q < 8; q++)
                {   // (petals leaning out of its middle)
                    float b = q * Mathf.PI / 4f;
                    Vec2 d = V(Math.Cos(b), Math.Sin(b)), s = new Vec2(-d.Y, d.X) * 0.09f;
                    foreach (var f in new[] { Vector3.up, Vector3.down })
                        flowers.Quad(U(p, Level + 0.08), U(p + d * 0.2f + s, Level + 0.2), U(p + d * 0.38f, Level + 0.36), U(p + d * 0.2f - s, Level + 0.2), f);
                }
            }
            for (int k = 0; k < 90; k++)
            {
                int at = (int)(H(k / 6, 8) * N);   // (in clumps)
                var p = Vec2.Lerp(Shore(at), c, 0.03f + 0.08f * H(k, 9)) + V(H(k, 10) - 0.5, H(k, 11) - 0.5) * 1.5f;
                reeds.Spike(U(p, Level - 0.2), 0.06f, 1.5f + 1.1f * H(k, 12), 7873 + k, 4);
            }
            pads.Commit(Root, "lily pads", pad, false);
            flowers.Commit(Root, "lilies", petal, false);
            reeds.Commit(Root, "reeds", reed, false);
            Lights.Omni(Root, W3(c, 5.5), Col(0.5, 0.62, 1.0), 24.0, 42.0);
            Fx("mist", W3(c, Level + 0.4), 1.3f);
            Fx("mist", W3(c + to * (reach * 0.6f), Level + 0.4), 1.0f);
        }

        /// <summary>The outside of a grandstand's back wall: pointed windows with candlelight behind iron bars, buttresses between them, a
        /// torn banner over the middle one. p: a point that far out of the wall, along it, up; outw: which way the wall looks.</summary>
        void StandBack(Func<double, double, double, Vector3> p, Vector3 outw, RockMesh stone, RockMesh iron)
        {
            RockMesh glow = new RockMesh(), cloth = new RockMesh();
            void Slab(RockMesh m, double z, double a0, double a1, double y0, double y1, double top)
            {   // (a block on the wall, z deep at its foot and `top` deep at its head)
                m.Quad(p(z, a0, y0), p(z, a1, y0), p(top, a1, y1), p(top, a0, y1), outw, 4f);
                m.Quad(p(0, a0, y0), p(z, a0, y0), p(top, a0, y1), p(0, a0, y1), p(0, a0, y0) - p(0, a1, y0), 4f);
                m.Quad(p(0, a1, y0), p(z, a1, y0), p(top, a1, y1), p(0, a1, y1), p(0, a1, y0) - p(0, a0, y0), 4f);
                m.Quad(p(0, a0, y1), p(0, a1, y1), p(top, a1, y1), p(top, a0, y1), Vector3.up, 4f);
            }
            for (int k = 0; k <= 5; k++)
            {
                double a = -10.0 + 4.0 * k;
                Slab(stone, 1.1, a - 0.45, a + 0.45, 0.0, 3.2, 0.9);
                Slab(stone, 0.9, a - 0.38, a + 0.38, 3.2, 5.0, 0.1);
            }
            Slab(stone, 0.35, -10.4, 10.4, 0.0, 0.7, 0.25);
            Slab(stone, 0.3, -10.4, 10.4, 5.15, 5.5, 0.3);
            for (int k = 0; k < 5; k++)
            {
                double a = -8.0 + 4.0 * k;
                const int S = 8;
                double Head(double u) => 3.2 + 1.35 * Math.Sqrt(Math.Max(0.0, 1.0 - Math.Abs(u)));   // (a point at the top)
                for (int q = 0; q < S; q++)
                {
                    double u0 = -1.0 + 2.0 * q / S, u1 = u0 + 2.0 / S;
                    glow.Quad(p(0.03, a + u0, 1.3), p(0.03, a + u1, 1.3), p(0.03, a + u1, Head(u1)), p(0.03, a + u0, Head(u0)), outw);
                    stone.Quad(p(0.2, a + u0 * 1.0, Head(u0)), p(0.2, a + u1 * 1.0, Head(u1)), p(0.2, a + u1 * 1.22, Head(u1) + 0.25), p(0.2, a + u0 * 1.22, Head(u0) + 0.25), outw, 4f);
                }
                foreach (double u in new[] { -0.66, -0.22, 0.22, 0.66 })
                    Slab(iron, 0.12, a + u - 0.035, a + u + 0.035, 1.3, Head(u), 0.12);
                foreach (double y in new[] { 2.0, 2.9 })
                    Slab(iron, 0.14, a - 1.0, a + 1.0, y, y + 0.07, 0.14);
                Slab(stone, 0.45, a - 1.25, a + 1.25, 1.05, 1.3, 0.45);
            }
            for (int q = 0; q < 6; q++)
            {   // the banner, its foot in tatters
                double a0 = -1.3 + 2.6 * q / 6, a1 = a0 + 2.6 / 6;
                cloth.Quad(p(0.5, a0, 6.3), p(0.5, a1, 6.3), p(0.62, a1, 3.1 - 0.9 * RockMesh.Hash(q + 1, 1, 7881)), p(0.62, a0, 3.1 - 0.9 * RockMesh.Hash(q, 2, 7881)), outw);
            }
            Slab(iron, 0.55, -1.6, 1.6, 6.25, 6.37, 0.55);
            glow.Commit(Root, "stand windows", Mats.Glowing(new Color(0.35f, 0.2f, 0.08f), new Color(0.9f, 0.45f, 0.14f), "manor_stand_window"), false);
            cloth.Commit(Root, "stand banner", Mats.Lit(new Color(0.3f, 0.05f, 0.12f), "manor_banner"), false);
        }
    }
}
