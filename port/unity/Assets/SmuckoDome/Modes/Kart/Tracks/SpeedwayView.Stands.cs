using System;
using SmuckoDome.Core.Gd;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>The grandstands and everyone in them. Each is one solid box; the rows, roof, seats and people are looks, a mesh or
    /// two a block, the people moved by their shader (CrowdMesh).</summary>
    public sealed partial class SpeedwayView
    {
        int _people;

        void Stands_()
        {
            Stand(Spot("grandstand"), V(1, 0), 14, 1.6, RedC, GoldC, 0.86, 1);
            Stand(Spot("hairpin stand"), V(-1, 0), 11, 1.6, new Color(0.1f, 0.35f, 0.75f), WhiteC, 0.8, 2);
            Stand(Spot("north stand"), V(0, 1), 10, 1.6, new Color(1f, 0.5f, 0.1f), WhiteC, 0.8, 3);
            Stand(Spot("sweeper stand"), V(-1, 0), 10, 1.6, new Color(0.1f, 0.55f, 0.45f), GoldC, 0.78, 4);
        }

        /// <summary>A roofed stand filling `at`, facing `face`: rows of seats in blocks between stairs, striped in two colours.</summary>
        void Stand(Rect2 at, Vec2 face, int rows, double front, Color a, Color b, double full, int seed)
        {
            bool alongX = Math.Abs(face.Y) > 0.5f;
            float wide = alongX ? at.Size.X : at.Size.Y, deep = alongX ? at.Size.Y : at.Size.X;
            var mid = at.GetCenter();
            float y0 = (float)front, rise = 0.58f, walk = 1.6f, tread = (deep - walk - 0.9f) / rows, top = y0 + rise * rows, roof = top + 4.2f;
            Collider(alongX ? V3(wide, top + 1.0, deep) : V3(deep, top + 1.0, wide), W3(mid, (top + 1.0) * 0.5));
            if (!Draws)
                return;
            var foot = U(mid + face * deep * 0.5f);
            var f = Dir(face);
            int blocks = Mathf.Max(2, Mathf.RoundToInt(wide / 14f));
            float bw = wide / blocks;
            var rt = Quaternion.LookRotation(f) * Vector3.right;
            Vector3 World(float x, float y, float z) => foot + rt * x + Vector3.up * y + f * z;
            for (int block = 0; block < blocks; block++)
            {
                int k = block;
                Later(() => Block(k));
            }
            void Block(int k)
            {
                float x0 = -wide * 0.5f + k * bw, x1 = x0 + bw, xs = x0 + 1.3f;   // (its stairs first, then its seats)
                var m = new PaintMesh().At(foot, f);
                var crowd = new CrowdMesh();
                // the front wall and the walk behind it
                m.Quad(new Vector3(x0, 0f, 0f), new Vector3(x1, 0f, 0f), new Vector3(x1, y0 + 0.9f, 0f), new Vector3(x0, y0 + 0.9f, 0f), Vector3.forward, ConcreteC);
                m.Quad(new Vector3(x0, y0 + 0.9f, 0f), new Vector3(x1, y0 + 0.9f, 0f), new Vector3(x1, y0 + 0.9f, -0.2f), new Vector3(x0, y0 + 0.9f, -0.2f), Vector3.up, a);
                m.Quad(new Vector3(x0, y0, -0.2f), new Vector3(x1, y0, -0.2f), new Vector3(x1, y0, -walk), new Vector3(x0, y0, -walk), Vector3.up, ConcreteC * 0.9f);
                for (int r = 0; r < rows; r++)
                {
                    float y = y0 + rise * r, z = -walk - tread * r;
                    m.Quad(new Vector3(x0, y, z), new Vector3(x1, y, z), new Vector3(x1, y + rise, z), new Vector3(x0, y + rise, z), Vector3.forward, ConcreteC * 0.82f);
                    m.Quad(new Vector3(x0, y + rise, z), new Vector3(x1, y + rise, z), new Vector3(x1, y + rise, z - tread), new Vector3(x0, y + rise, z - tread), Vector3.up, ConcreteC);
                    m.Quad(new Vector3(x0 + 0.1f, y + rise + 0.01f, z - 0.02f), new Vector3(xs - 0.1f, y + rise + 0.01f, z - 0.02f), new Vector3(xs - 0.1f, y + rise + 0.01f, z - 0.14f), new Vector3(x0 + 0.1f, y + rise + 0.01f, z - 0.14f), Vector3.up, GoldC);
                    // the seats: a bench and its back, the block's stripes running down the stand
                    var c = ((r / 3 + k) & 1) == 0 ? a : b;
                    float w = x1 - xs - 0.1f, sx = (xs + x1 - 0.1f) * 0.5f;
                    m.Box(new Vector3(sx, y + rise + 0.2f, z - tread * 0.62f), new Vector3(w, 0.4f, 0.36f), c);
                    m.Box(new Vector3(sx, y + rise + 0.58f, z - tread * 0.62f - 0.2f), new Vector3(w, 0.42f, 0.07f), c * 0.85f);
                    int seats = Mathf.FloorToInt(w / 0.74f);
                    for (int s = 0; s < seats; s++)
                    {
                        int id = seed * 100003 + k * 7919 + r * 211 + s;
                        if (RockMesh.Hash(id, 1, 5) > full)
                            continue;
                        float px = xs + (s + 0.5f) * w / seats + (RockMesh.Hash(id, 2, 5) - 0.5f) * 0.16f;
                        crowd.Person(World(px, y + rise + 0.12f, z - tread * 0.55f), f, id, true, RockMesh.Hash(id, 3, 5) < 0.35f ? a : (Color?)null, null, RockMesh.Hash(id, 4, 5) < 0.035f ? 1 : 0);
                    }
                }
                // the roof on its columns, a coloured lip, a pennant on each block
                float bz = -deep + 0.3f;
                foreach (float cx in k == blocks - 1 ? new[] { x0 + 0.2f, x1 - 0.2f } : new[] { x0 + 0.2f })
                {
                    m.Bar(new Vector3(cx, 0f, bz), new Vector3(cx, roof + 0.5f, bz), 0.22f, Steel);
                    m.Bar(new Vector3(cx, top + 0.6f, bz), new Vector3(cx, roof + 0.55f, -deep * 0.4f), 0.14f, Steel);
                    m.Bar(new Vector3(cx, roof + 0.35f, bz), new Vector3(cx, roof + 0.95f, -0.8f), 0.16f, Steel);
                }
                Vector3 R(float x, float z, float up) => new Vector3(x, roof + 0.6f * (1f + z / deep) + 0.5f + up, z);
                m.Quad(R(x0, 0.6f, 0f), R(x1, 0.6f, 0f), R(x1, -deep, 0f), R(x0, -deep, 0f), Vector3.up, WhiteC);
                m.Quad(R(x0, 0.6f, -0.22f), R(x1, 0.6f, -0.22f), R(x1, -deep, -0.22f), R(x0, -deep, -0.22f), Vector3.down, WhiteC * 0.8f);
                m.Quad(R(x0, 0.6f, -0.45f), R(x1, 0.6f, -0.45f), R(x1, 0.6f, 0.12f), R(x0, 0.6f, 0.12f), Vector3.forward, (k & 1) == 0 ? a : b);
                m.Quad(new Vector3(x0, 0f, -deep), new Vector3(x1, 0f, -deep), new Vector3(x1, top + 1f, -deep), new Vector3(x0, top + 1f, -deep), Vector3.back, a * 0.7f);
                m.Quad(new Vector3(x0, 0f, -deep + 0.05f), new Vector3(x1, 0f, -deep + 0.05f), new Vector3(x1, top + 1f, -deep + 0.05f), new Vector3(x0, top + 1f, -deep + 0.05f), Vector3.forward, a * 0.8f);
                if (k == 0 || k == blocks - 1)   // its end walls
                {
                    float ex = k == 0 ? x0 : x1;
                    for (int r = 0; r < rows; r++)
                    {
                        float z = -walk - tread * r, y = y0 + rise * (r + 1);
                        m.Quad(new Vector3(ex, 0f, z), new Vector3(ex, y, z), new Vector3(ex, y, z - tread), new Vector3(ex, 0f, z - tread), k == 0 ? Vector3.left : Vector3.right, ConcreteC * 0.9f);
                    }
                    m.Quad(new Vector3(ex, 0f, 0f), new Vector3(ex, y0 + 0.9f, 0f), new Vector3(ex, y0 + 0.9f, -walk), new Vector3(ex, 0f, -walk), k == 0 ? Vector3.left : Vector3.right, ConcreteC * 0.9f);
                }
                crowd.Flag(World(x0 + 0.4f, roof + 1.1f, 0.4f), 2.6f, rt, 0.9f, (k & 1) == 0 ? a : b, WhiteC, seed * 31 + k);
                m.Commit(Root, "stand");
                crowd.Commit(Root, "crowd");
                _people += crowd.People;
                // the boards along its front
                for (int q = 0; q < 2; q++)
                    Sponsor(World(x0 + bw * (q + 0.5f) / 2f, y0 * 0.5f + 0.3f, 0.03f), f, Mathf.Min(bw * 0.5f - 0.3f, 6.6f), k * 2 + q + seed);
            }
        }

        /// <summary>A sponsor's board w wide (its height goes with it) at `mid`, facing f.</summary>
        void Sponsor(Vector3 mid, Vector3 f, float w, int which)
        {
            var art = KartArt.Sponsor(which);
            Picture(mid, f, w, w / KartArt.SponsorAspect, art, "board");
        }
    }
}
