using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// The few huge pieces in each of the manor's rooms (<see cref="Giants"/>): what a kart could drive into is solid on every
    /// peer, clear of the road and the shortcut by <see cref="KitView.Clear"/> at least; their looks and the rooms' lights
    /// only where something draws.
    /// </summary>
    public sealed partial class HauntedView
    {
        static readonly Rgba Candle = new Rgba(1.0f, 0.68f, 0.36f), Moon = new Rgba(0.45f, 0.65f, 1.0f), Swamp = new Rgba(0.5f, 1.0f, 0.6f);

        /// <summary>Everything huge and solid: its middle, half size and height (tests look here).</summary>
        public readonly List<(string Name, Vec2 P, Vec2 Half, double High)> Huge = new List<(string, Vec2, Vec2, double)>();

        void Solid(string name, Vec2 p, double sx, double h, double sz)
        {
            Huge.Add((name, p, V(sx * 0.5, sz * 0.5), h));
            Claim(p, Math.Max(sx, sz) * 0.5);
            Collider(V3(sx, h, sz), W3(p, h * 0.5));
        }

        void Pillar(double x, double z, double r)
        {
            int k = RoomAt(V(x, z));
            Huge.Add(("column", V(x, z), V(r, r), High(k)));
            Column(V(x, z), r, High(k), Draws ? _marble : null, Draws ? _gold : null);
        }

        void Giants()
        {
            Hall();
            Ballroom();
            Conservatory();
            Library();
        }

        // ------------------------------------------------------------------ the hall: the clock, the staircase

        void Hall()
        {
            Pillar(-22, -62, 1.6);
            Pillar(-26, -106, 1.6);
            Solid("clock", V(-8, -109.2), 8.0, 24.0, 4.0);
            Solid("staircase", V(23.5, -84), 12.0, 14.0, 40.0);
            if (!Draws)
                return;
            // the grandfather clock, straight ahead of the front doors
            Vec2 c = V(-8, -109.2);
            Block(c, 1.5, V3(9, 3, 4.6), _panel);
            Block(c, 9.0, V3(6.4, 12, 3.6), _wood);
            Block(c, 18.6, V3(8.6, 8, 4.2), _panel);
            Block(c, 23.0, V3(9.6, 1.0, 4.8), _gold);
            Block(c, 14.7, V3(9.2, 0.7, 4.6), _gold);
            Block(c + V(0, 1.85), 9.0, V3(3.6, 10, 0.1), _dark);
            var face = Mats.Glowing(new Color(0.8f, 0.76f, 0.6f), new Color(0.75f, 0.66f, 0.4f), "manor_clock");
            var disc = RockMesh.Ring(0f);
            var plate = RockMesh.Put(Root, "clock face", disc, face, false)!;
            plate.transform.localPosition = U(c + V(0, 2.16), 18.6);
            plate.transform.localRotation = Facing(V(0, 1));
            plate.transform.localScale = new Vector3(3.3f, 1f, 3.3f);
            for (int k = 0; k < 12; k++)
            {
                double a = k * Math.PI / 6.0;
                Block(c + V(Math.Sin(a) * 2.8, 2.2), 18.6 + Math.Cos(a) * 2.8, V3(0.35, 0.35, 0.06), _dark);
            }
            _hourHand = Hand(c + V(0, 2.25), 18.6, 1.8f, 0.34f);
            _minuteHand = Hand(c + V(0, 2.28), 18.6, 2.7f, 0.22f);
            _pendulum = new GameObject("pendulum").transform;
            _pendulum.SetParent(Root, false);
            _pendulum.localPosition = U(c + V(0, 2.05), 13.6);
            var rod = new RockMesh();
            rod.Quad(new Vector3(-0.1f, 0, 0), new Vector3(0.1f, 0, 0), new Vector3(0.1f, -7f, 0), new Vector3(-0.1f, -7f, 0), U(V(0, 1)));
            rod.Commit(_pendulum, "rod", _gold, false);
            var bob = RockMesh.Put(_pendulum, "bob", disc, _gold, false)!;
            bob.transform.localPosition = new Vector3(0f, -7f, 0f) + U(V(0, 0.04));
            bob.transform.localRotation = Facing(V(0, 1));
            bob.transform.localScale = new Vector3(1.3f, 1f, 1.3f);
            // the staircase along the east wall, up to a gallery
            const int Steps = 20;
            for (int k = 0; k < Steps; k++)
            {
                double h = 14.0 * (k + 1) / Steps, z = -65.0 - 38.0 * k / Steps;
                Block(V(23.5, z), h * 0.5, V3(10.6, h, 38.0 / Steps), _marble);
                Block(V(23.5, z), h + 0.04, V3(5.0, 0.09, 38.0 / Steps + 0.05), _carpet);
                if (k % 2 == 0)
                    foreach (double x in new[] { 18.0, 29.0 })
                        Block(V(x, z), h + 0.9, V3(0.5, 1.8, 0.5), _gold);
            }
            foreach (double z in new[] { -64.0, -103.6 })
                Turned(V(17.8, z), new[] { (1.1f, 0f), (1.1f, z > -70 ? 3.5f : 15f), (0.7f, z > -70 ? 3.9f : 15.4f), (1.2f, z > -70 ? 5f : 16.6f), (0.05f, z > -70 ? 6.2f : 17.8f) }, _gold, 10, "newel");
            Portrait(V(30 - WallHalf, -84), V(-1, 0), 20.5, 9.0, 11.0, 0);
            Portrait(V(-21, -112 + WallHalf), V(0, 1), 15.0, 9.0, 13.0, 1);
            Window(V(-32 + WallHalf, -66), V(1, 0), 7.0, 6.0, 23.0, _window, _marble);
            Lustre(V(2, -76), 28.0, 15.0, 3.6f);
            HouseLight(V(-16, -76), 9.0, Candle, 34.0, 190.0);
            HouseLight(V(8, -62), 10.0, Candle, 32.0, 170.0);
            HouseLight(V(6, -100), 10.0, Candle, 32.0, 170.0);
            HouseLight(V(-8, -103), 16.0, Candle, 20.0, 90.0);
        }

        Transform? _hourHand, _minuteHand, _pendulum;

        /// <summary>A rotation that turns a flat, upward-facing thing to look along f.</summary>
        static Quaternion Facing(Vec2 f) => Quaternion.FromToRotation(Vector3.up, U(f) - U(Vec2.Zero));

        Transform Hand(Vec2 p, double y, float len, float w)
        {
            var g = new GameObject("clock hand").transform;
            g.SetParent(Root, false);
            g.localPosition = U(p, y);
            var m = new RockMesh();
            m.Quad(new Vector3(-w, -0.4f, 0), new Vector3(w, -0.4f, 0), new Vector3(w * 0.3f, len, 0), new Vector3(-w * 0.3f, len, 0), U(V(0, 1)));
            m.Commit(g, "hand", _dark, false);
            return g;
        }

        /// <summary>A chandelier that only hangs there: a gilt ring of candles on a chain (or the lounge pack's, blown up).</summary>
        void Lustre(Vec2 p, double ceiling, double y, float r)
        {
            Block(p, (ceiling + y) * 0.5, V3(0.25, ceiling - y, 0.25), _iron);
            var g = new GameObject("lustre").transform;
            g.SetParent(Root, false);
            g.localPosition = U(p, y);
            LustreBody(g, r);
        }

        void LustreBody(Transform parent, float r)
        {
            var hoop = new RockMesh();
            foreach (var (q, y, w) in new[] { (r, 0f, 0.3f), (r * 0.55f, 1.6f, 0.24f) })
                for (int i = 0; i < 20; i++)
                {
                    float a = i * Mathf.PI / 10f, b = (i + 1) * Mathf.PI / 10f;
                    Vector3 A = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)), B = new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b));
                    Vector3 u = Vector3.up * y, h = Vector3.up * w;
                    hoop.Quad(A * q + u - h, B * q + u - h, B * q + u + h, A * q + u + h, A + B);
                    hoop.Quad(A * (q - w) + u - h, B * (q - w) + u - h, B * (q - w) + u + h, A * (q - w) + u + h, -A - B);
                    hoop.Quad(A * (q - w) + u - h, B * (q - w) + u - h, B * q + u - h, A * q + u - h, Vector3.down);
                }
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var s = Vector3.Cross(d, Vector3.up) * 0.1f;
                hoop.Quad(d * r - s, d * r + s, Vector3.up * 3.4f + s, Vector3.up * 3.4f - s, d + Vector3.up);
                hoop.Quad(d * r - s, d * r + s, Vector3.up * 3.4f + s, Vector3.up * 3.4f - s, -d - Vector3.up);
            }
            hoop.Commit(parent, "lustre", _gold);
            var wax = new RockMesh();
            var fire = new RockMesh();
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6f;
                var c = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (r - 0.12f);
                wax.Spike(c + Vector3.up * 0.2f, 0.2f, 1.5f, 5, 5);
                fire.Spike(c + Vector3.up * 1.1f, 0.2f, 0.95f, 8, 5);
            }
            wax.Commit(parent, "candles", _marble, false);
            _flames.Add((fire.Commit(parent, "candle flames", _flame, false)!.GetComponent<Renderer>(), _flames.Count * 0.13f));
        }

        static readonly string[] Paintings = { "lounge/painting_old_man", "lounge/painting_women", "lounge/painting_family", "lounge/painting_young_man" };

        /// <summary>A giant painting (the lounge pack's, as tall as h; without it a dark canvas in a gilt frame).</summary>
        void Portrait(Vec2 wall, Vec2 face, double y, double w, double h, int kind)
        {
            double yaw = YawDeg(new Vec2(-face.Y, face.X));
            if (Build.Model(Root, Paintings[kind % Paintings.Length], W3(wall + face * 0.35f, y - h * 0.5), V3(0, h, 0), YawDeg(face) + 180.0) != null)
                return;
            Block(wall + face * 0.2f, y, V3(0.4, h + 1.4, w + 1.4), _gold, yaw);
            Block(wall + face * 0.42f, y, V3(0.1, h, w), _dark, yaw);
        }

        // ------------------------------------------------------------------ the ballroom: the organ, the windows

        void Ballroom()
        {
            foreach (double x in new[] { -46.0, -64.0, -82.0, -100.0 })
                Pillar(x, -62, 1.5);
            foreach (double x in new[] { -44.0, -62.0, -80.0 })
                Pillar(x, -106, 1.5);
            Solid("organ", V(-119.5, -76), 8.0, 24.0, 34.0);
            if (!Draws)
                return;
            // the organ, the whole of the west wall ahead: three banks of pipes over a case
            Block(V(-119.5, -76), 3.0, V3(8, 6, 34), _panel);
            Block(V(-115.2, -76), 6.2, V3(0.8, 0.5, 34.6), _gold);
            Block(V(-114.4, -76), 2.6, V3(2.4, 0.5, 9), _marble);
            Block(V(-116.6, -76), 24.2, V3(2.4, 1.0, 34.6), _gold);
            for (int i = 0; i < 17; i++)
            {
                double u = Math.Abs(i - 8) / 8.0, h = 10.0 + 7.4 * Math.Abs(Math.Cos(u * Math.PI));
                float r = i % 2 == 0 ? 0.9f : 0.66f, y = (float)(6.4 + h);
                Turned(V(-117.0, -76 + (i - 8) * 1.95), new[] { (r * 0.35f, 6.4f), (r, 8.6f), (r, y), (r * 0.8f, y + 0.1f) }, i % 2 == 0 ? _gold : _brass, 10, "organ pipe");
                Block(V(-117.0 + r + 0.02, -76 + (i - 8) * 1.95), 9.4, V3(0.06, 0.5, r), _dark);
            }
            foreach (double x in new[] { -55.0, -73.0, -91.0 })
                Window(V(x, -52 - WallHalf), V(0, -1), 8.0, 6.0, 22.0, _window, _marble);
            Portrait(V(-53, -112 + WallHalf), V(0, 1), 14.0, 10.0, 13.0, 2);
            Portrait(V(-71, -112 + WallHalf), V(0, 1), 14.0, 10.0, 13.0, 3);
            Lustre(V(-48, -76), 26.0, 14.0, 3.2f);
            Lustre(V(-104, -80), 26.0, 14.0, 3.2f);
            HouseLight(V(-46, -78), 9.0, Candle, 32.0, 170.0);
            HouseLight(V(-66, -98), 9.0, Candle, 32.0, 170.0);
            HouseLight(V(-84, -72), 9.0, Candle, 34.0, 190.0);
            HouseLight(V(-106, -78), 12.0, Candle, 30.0, 180.0);
            HouseLight(V(-110, -100), 9.0, Candle, 28.0, 140.0);
        }

        // ------------------------------------------------------------------ the conservatory: the fountain, the plants

        void Conservatory()
        {
            Solid("fountain", V(-58, -125), 13.0, 3.0, 13.0);
            var plants = new[] { V(-116, -146), V(-104, -166), V(-78, -164), V(-88, -120), V(-38, -122) };
            foreach (var p in plants)
                Solid("plant tub", p, 6.0, 3.0, 6.0);
            if (!Draws)
                return;
            Vec2 f = V(-58, -125);
            Turned(f, new[] { (7f, 0f), (7f, 2.2f), (6.4f, 2.4f), (6.2f, 1.7f), (1.6f, 1.6f), (1.1f, 5f), (4f, 6.6f), (3.7f, 6.5f), (0.8f, 6.2f), (0.7f, 9f), (2f, 10f), (0.1f, 9.9f) }, _marble, 18, "fountain");
            var slime = Mats.Glowing(new Color(0.12f, 0.4f, 0.16f), new Color(0.2f, 0.8f, 0.25f), "manor_slime");
            Turned(f, new[] { (6.3f, 1.9f), (0.1f, 1.95f) }, slime, 18, "slime");
            for (int k = 0; k < 6; k++)
            {
                double a = k * Math.PI / 3.0;
                Vec2 d = V(Math.Cos(a), Math.Sin(a)), s = V(-Math.Sin(a), Math.Cos(a)) * 0.4f;
                var m = new RockMesh();
                foreach (var way in new[] { 1f, -1f })
                    m.Quad(U(f + d * 3.9f - s, 6.4), U(f + d * 3.9f + s, 6.4), U(f + d * 4.6f + s, 1.9), U(f + d * 4.6f - s, 1.9), (U(d) - U(Vec2.Zero)) * way);
                m.Commit(Root, "slime fall", slime, false);
            }
            for (int k = 0; k < plants.Length; k++)
                Plant(plants[k], 13f + 2f * (k % 3), 40 + k);
            HouseLight(f, 8.0, Swamp, 34.0, 190.0);
            HouseLight(V(-104, -146), 10.0, Moon, 34.0, 200.0);
            HouseLight(V(-78, -150), 10.0, Moon, 34.0, 200.0);
            HouseLight(V(-50, -165), 9.0, Swamp, 30.0, 160.0);
            HouseLight(V(-108, -122), 9.0, Moon, 28.0, 150.0);
        }

        /// <summary>A plant as tall as a house, in a stone tub: arching leaves, a closed red flower.</summary>
        void Plant(Vec2 p, float h, int seed)
        {
            Turned(p, new[] { (2.4f, 0f), (3.1f, 2.6f), (3.3f, 3f), (2.8f, 3f), (0.1f, 2.7f) }, _brick, 12, "tub");
            var m = new RockMesh();
            for (int k = 0; k < 9; k++)
            {
                float a = k * 2.399f + seed, out_ = 4.5f + 3f * RockMesh.Hash(k, 1, seed), up = h * (0.45f + 0.45f * RockMesh.Hash(k, 2, seed));
                var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var s = new Vector3(-d.z, 0, d.x);
                Vector3 At(float t) => U(p, 2.8) + d * (out_ * t) + Vector3.up * (up * Mathf.Sin(t * 2.2f));
                for (int q = 0; q < 6; q++)
                {
                    float t0 = q / 6f, t1 = (q + 1) / 6f;
                    float w0 = 1.3f * Mathf.Sin((t0 * 0.9f + 0.1f) * Mathf.PI), w1 = 1.3f * Mathf.Sin((t1 * 0.9f + 0.1f) * Mathf.PI);
                    foreach (var way in new[] { 1f, -1f })
                    {
                        m.Quad(At(t0), At(t0) + s * w0 + Vector3.up * 0.3f * w0, At(t1) + s * w1 + Vector3.up * 0.3f * w1, At(t1), Vector3.up * way);
                        m.Quad(At(t0), At(t0) - s * w0 + Vector3.up * 0.3f * w0, At(t1) - s * w1 + Vector3.up * 0.3f * w1, At(t1), Vector3.up * way);
                    }
                }
            }
            m.Commit(Root, "leaves", _leaf);
            Turned(p, new[] { (0.7f, 2.6f), (0.45f, h * 0.7f), (0.5f, h - 1.5f) }, _leaf, 8, "stem");
            Turned(p, new[] { (0.5f, h - 1.6f), (2f, h), (2.1f, h + 1.4f), (0.9f, h + 3f), (0.05f, h + 3.6f) }, _flesh, 9, "flower");
        }

        // ------------------------------------------------------------------ the library: bookcases like cliffs, the globe

        void Library()
        {
            foreach (var (x, z, sx, sz) in new[] { (27.6, -142.0, 4.0, 52.0), (-1.0, -173.6, 50.0, 4.0), (-17.0, -114.6, 26.0, 4.0), (-18.0, -132.0, 14.0, 4.0) })
            {
                Solid("bookcase", V(x, z), sx, 20.0, sz);
                if (Draws)
                    Bookcase(V(x, z), sx, 20.0, sz);
            }
            Solid("globe", V(14, -158), 8.0, 13.0, 8.0);
            if (!Draws)
                return;
            Vec2 g = V(14, -158);
            Turned(g, new[] { (3.4f, 0f), (3f, 0.9f), (0.8f, 1.6f), (0.6f, 3.2f) }, _wood, 12, "globe foot");
            var sea = Mats.Lit(new Color(0.2f, 0.4f, 0.42f), "manor_globe");
            sea.SetTexture("_BaseMap", RockMesh.Basalt());
            var ball = RockMesh.Put(Root, "globe", RockMesh.Ball(2, 0f, true, 20, 12), sea, true)!;
            ball.transform.localPosition = U(g, 8.0);
            ball.transform.localScale = Vector3.one * 4.6f;
            _globe = ball.transform;
            Turned(g, new[] { (5.4f, 7.7f), (5.4f, 8.3f), (4.8f, 8.3f), (4.8f, 7.7f), (5.4f, 7.7f) }, _gold, 24, "globe ring");
            HouseLight(V(14, -122), 9.0, Candle, 30.0, 170.0);
            HouseLight(V(6, -145), 11.0, Candle, 32.0, 180.0);
            HouseLight(V(-16, -156), 9.0, Candle, 30.0, 170.0);
        }

        Transform? _globe;

        void Bookcase(Vec2 p, double sx, double h, double sz)
        {
            Vec2 a = p - V(sx, sz) * 0.5f, b = p + V(sx, sz) * 0.5f;
            Upright(a, V(b.X, a.Y), 1.0, h, V(0, -1), _books, 8f, "books");
            Upright(V(a.X, b.Y), b, 1.0, h, V(0, 1), _books, 8f, "books");
            Upright(a, V(a.X, b.Y), 1.0, h, V(-1, 0), _books, 8f, "books");
            Upright(V(b.X, a.Y), b, 1.0, h, V(1, 0), _books, 8f, "books");
            Block(p, 0.5, V3(sx + 0.6, 1, sz + 0.6), _panel);
            Block(p, h + 0.5, V3(sx + 1, 1, sz + 1), _panel);
        }
    }
}
