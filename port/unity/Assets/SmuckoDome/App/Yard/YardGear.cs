using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using Y = SmuckoDome.Core.Yard.YardGames;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Yard
{
    /// <summary>
    /// How the yard's toy corner looks (2026-12-23): what bored, drunk regulars dragged out of the roadhouse or welded together. The
    /// bench is planks on whatever was lying about, the trampoline a mat laced into a tractor's tyre, the pool the foot of an oil
    /// tank. Drawing only: the colliders are YardLayout's and YardProps' as ever, and nothing here is made where nothing draws.
    /// The free models (yard/*) dress it where they're installed; what the player handles is made in code and always there.
    /// </summary>
    public sealed class YardGear
    {
        readonly Transform _root;
        readonly HashSet<int> _done = new HashSet<int>();
        readonly List<(Transform T, float Phase, float Size)> _flames = new List<(Transform, float, float)>();
        Transform? _mat, _water;
        Light? _fire;
        float _fireI, _dip, _dipV, _t;

        YardGear(Transform root) => _root = root;

        static readonly Color Pink = new Color(1f, 0.4f, 0.75f), Orange = new Color(0.95f, 0.42f, 0.08f), Olive = new Color(0.3f, 0.36f, 0.2f), Red = new Color(0.72f, 0.1f, 0.08f), Cream = new Color(0.86f, 0.78f, 0.62f);
        static Material Bulb => GearMats.Glow("bulb", new Color(1f, 0.8f, 0.5f), new Color(4.2f, 2.5f, 1.1f));

        static Vector3 V(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);
        static float H(int i, int k) => Mathf.Repeat(Mathf.Sin(i * 127.1f + k * 311.7f) * 43758.55f, 1f);

        // ------------------------------------------------------------------ the set pieces

        /// <summary>Everything that stands still. The boxes that were drawn before keep their colliders and stop drawing.</summary>
        public static YardGear? Build(Transform t, IEnumerable<GameObject> old)
        {
            if (!Game.World.Build.Draws)
                return null;
            foreach (var g in old)
                YardLot.Off(g);
            var y = new YardGear(t);
            y.Bench();
            y.Post();
            y.Tramp();
            y.Barrel();
            y.Pool();
            return y;
        }

        GameObject? Put(string model, double x, double y, double z, double high, double yaw = 0.0)
            => Models.Place(_root, "yard/" + model, new Vec3((float)x, (float)y, (float)z), new Vec3(0, (float)high, 0), yaw);

        void Bench()
        {
            var at = Y.Rack.ToUnity();
            float top = (float)Y.BenchH + 0.05f;
            var k = new GearKit { At = Matrix4x4.Translate(at) };
            // five scaffolding boards, no two cut alike
            for (int i = 0; i < 5; i++)
            {
                float len = 7.2f - 0.28f * H(i, 1), z = -0.44f + i * 0.22f;
                k.Box(i % 2 == 0 ? GearMats.Wood : GearMats.OldWood, V((H(i, 2) - 0.5f) * 0.12f, top - 0.026f, z), V(len, 0.05f, 0.205f), Quaternion.Euler(0, (H(i, 3) - 0.5f) * 0.5f, 0), 0.008f);
                foreach (float e in GearKit.Two)
                    foreach (float q in GearKit.Two)
                        k.Turn(GearMats.Dark, V(e * 3.1f, top - 0.002f, z + q * 0.055f), Vector3.up, 6, 0.012f, 0f, 0.011f, 0.004f, 0f, 0.005f);
            }
            // what it lies on: a crate, an oil drum, a stack of pallets, a beer keg
            void Crate(float x, float z, float w, float h, float d, float turn)
            {
                var was = k.At;
                k.At = was * Matrix4x4.TRS(V(x, 0, z), Quaternion.Euler(0, turn, 0), Vector3.one);
                int n = 4;
                for (int i = 0; i < n; i++)
                    foreach (float s in GearKit.Two)
                    {
                        float yy = h * (i + 0.5f) / n;
                        k.Box(GearMats.Wood, V(0, yy, s * d * 0.5f), V(w, h / n - 0.02f, 0.025f), null, 0.006f);
                        k.Box(GearMats.Wood, V(s * w * 0.5f, yy, 0), V(0.025f, h / n - 0.02f, d), null, 0.006f);
                    }
                foreach (float a in GearKit.Two)
                    foreach (float b in GearKit.Two)
                        k.Box(GearMats.OldWood, V(a * (w * 0.5f + 0.015f), h * 0.5f, b * (d * 0.5f + 0.015f)), V(0.07f, h, 0.07f), null, 0.008f);
                k.At = was;
            }
            float under = top - 0.055f;
            Crate(-2.95f, 0.02f, 0.95f, under, 0.8f, 4f);
            k.Turn(GearMats.Paint(new Color(0.12f, 0.24f, 0.36f), 0.4f), V(-0.95f, 0, 0), Vector3.up, 20, 0.27f, 0f, 0.29f, 0.02f, 0.28f, 0.05f, 0.28f, under * 0.32f, 0.295f, under * 0.34f, 0.28f, under * 0.36f,
                0.28f, under * 0.64f, 0.295f, under * 0.66f, 0.28f, under * 0.68f, 0.28f, under - 0.04f, 0.29f, under - 0.02f, 0.27f, under);
            for (int i = 0; i < 5; i++)
            {   // pallets
                var was = k.At;
                k.At = was * Matrix4x4.TRS(V(1.05f + 0.05f * (H(i, 7) - 0.5f), i * under / 5f, 0), Quaternion.Euler(0, 5f * (H(i, 8) - 0.5f), 0), Vector3.one);
                float h = under / 5f;
                for (int b = 0; b < 5; b++)
                {
                    k.Box(GearMats.OldWood, V(-0.44f + b * 0.22f, h - 0.012f, 0), V(0.14f, 0.022f, 0.92f), null, 0.004f);
                    if (b % 2 == 0)
                        k.Box(GearMats.OldWood, V(0, h * 0.45f, -0.4f + b * 0.2f), V(1.02f, h - 0.03f, 0.09f), null, 0.006f);
                }
                k.At = was;
            }
            k.Turn(GearMats.Steel, V(3.05f, 0, 0), Vector3.up, 20, 0.2f, 0f, 0.235f, 0.02f, 0.235f, 0.1f, 0.2f, 0.13f, 0.25f, 0.2f, 0.262f, under * 0.5f, 0.25f, under - 0.2f, 0.2f, under - 0.13f, 0.235f, under - 0.1f, 0.235f, under - 0.02f, 0.2f, under);
            // the mats the gear lies on, so nothing scratches (they do care); pale, so that you see from the spawn what lies there
            k.Box(GearMats.Canvas, V(-2.05f, top + 0.004f, -0.14f), V(3.3f, 0.008f, 0.86f), Quaternion.Euler(0, 1.2f, 0), 0.003f);
            k.Box(GearMats.Canvas, V(1.85f, top + 0.004f, -0.13f), V(2.9f, 0.008f, 0.8f), Quaternion.Euler(0, -1.6f, 0), 0.003f);
            // the back: roofing tin on three pipes
            float z0 = 0.62f, y0 = top + 0.16f, high = 1.66f;
            for (int p = 0; p < 4; p++)
                k.Tube(GearMats.Dark, 0.035f, 8, V(-3.5f + p * 2.333f, 0, z0 + 0.05f), V(-3.5f + p * 2.333f, top + 1.9f, z0 + 0.05f));
            for (int s = 0; s < 4; s++)
            {
                var mat = GearMats.Tin(s % 2);
                float x0 = -3.6f + s * 1.8f, drop = 0.06f * (H(s, 11) - 0.5f);
                var was = k.At;
                k.At = was * Matrix4x4.TRS(V(x0 + 0.9f, y0 + high * 0.5f + drop, z0 - 0.012f * (s % 2)), Quaternion.Euler(0, 0, 1.2f * (H(s, 12) - 0.5f)), Vector3.one);
                for (int i = 0; i < 12; i++)
                {   // (each wave two slanted strips)
                    float x = -0.9f + (i + 0.5f) * 0.1525f;
                    foreach (float q in GearKit.Two)
                        k.Box(mat, V(x + q * 0.038f, 0, 0), V(0.082f, high, 0.008f), Quaternion.Euler(0, q * 24f, 0), 0.002f);
                }
                k.At = was;
            }
            // hung on it, out at the ends: hubcaps, a length of hose
            foreach (var (x, h, r) in new[] { (-3.1f, 1.2f, 0.2f), (-2.62f, 1.36f, 0.16f) })
            {
                var c = V(x, top + h, z0 - 0.05f);
                k.Turn(GearMats.Steel, c, Vector3.back, 20, r, 0f, r * 0.96f, 0.03f, r * 0.7f, 0.022f, r * 0.62f, 0.045f, r * 0.3f, 0.05f, r * 0.24f, 0.075f, 0f, 0.085f);
                for (int i = 0; i < 6; i++)
                    k.Ball(GearMats.Dark, c + Quaternion.Euler(0, 0, i * 60f) * V(0, r * 0.82f, -0.03f), Vector3.one * 0.013f, 6, 4);
            }
            var hose = new Vector3[34];
            for (int i = 0; i < hose.Length; i++)
            {
                float a = i * 0.56f, r = 0.2f + 0.012f * Mathf.Sin(i * 1.7f);
                hose[i] = V(2.95f + Mathf.Cos(a) * r, top + 1.12f + Mathf.Sin(a) * r * 1.12f, z0 - 0.07f - 0.0035f * i);
            }
            k.Tube(GearMats.Paint(new Color(0.12f, 0.32f, 0.16f)), 0.016f, 6, hose);
            // what's lying about at the ends: a coffee can of brushes, two bottles
            k.Turn(GearMats.Rust, V(3.42f, top, 0.3f), Vector3.up, 14, 0.055f, 0f, 0.055f, 0.13f, 0.05f, 0.13f, 0.05f, 0.03f);
            for (int i = 0; i < 4; i++)
                k.Tube(i % 2 == 0 ? GearMats.Wood : GearMats.Steel, 0.007f, 5, V(3.42f, top + 0.03f, 0.3f), V(3.42f + 0.06f * (H(i, 21) - 0.5f) * 2f, top + 0.26f + 0.05f * H(i, 22), 0.3f + 0.05f * (H(i, 23) - 0.5f) * 2f));
            Bottle(k, V(3.28f, top, 0.42f), Quaternion.identity);
            Bottle(k, V(-3.4f, top, 0.36f), Quaternion.identity);
            Bottle(k, V(-3.28f, top, 0.44f), Quaternion.identity);
            k.Done(_root, "toy bench");
            Sign(at + V(0, top + 2.02f, z0 - 0.02f));
            Lamps(at, top, z0);
        }

        static void Bottle(GearKit k, Vector3 foot, Quaternion lie)
        {
            var up = lie * Vector3.up;
            k.Turn(GearMats.Glass, foot, up, 10, 0.031f, 0f, 0.033f, 0.01f, 0.033f, 0.13f, 0.03f, 0.15f, 0.014f, 0.185f, 0.0125f, 0.225f, 0.015f, 0.238f, 0f, 0.238f);
            k.Turn(GearMats.Paint(Cream, 0.2f), foot, up, 10, 0.0338f, 0.045f, 0.0338f, 0.11f);
            k.Turn(GearMats.Paint(Red, 0.2f), foot, up, 10, 0.0342f, 0.066f, 0.0342f, 0.09f);
        }

        /// <summary>No words: a rocket cut from sheet tin, bulbs round its edge. (It says what lies there from the other end of the lot.)</summary>
        void Sign(Vector3 at)
        {
            var k = new GearKit { At = Matrix4x4.TRS(at + V(0, 0.36f, 0), Quaternion.Euler(0, 0, 9f), Vector3.one) };
            Vector2 P(float x, float y) => new Vector2(x, y);
            var red = GearMats.Paint(new Color(0.78f, 0.12f, 0.08f), 0.4f);
            var body = new[] { P(1.25f, 0f), P(1.0f, 0.17f), P(0.66f, 0.25f), P(-0.62f, 0.25f), P(-0.62f, -0.25f), P(0.66f, -0.25f), P(1.0f, -0.17f) };
            k.Plate(red, GearMats.Dark, Vector3.zero, 0.05f, P(0.1f, 0f), body);
            k.Plate(GearMats.Paint(Cream, 0.3f), GearMats.Dark, V(0, 0, -0.012f), 0.05f, P(0.9f, 0f), P(1.21f, 0f), P(0.98f, 0.145f), P(0.72f, 0.21f), P(0.72f, -0.21f), P(0.98f, -0.145f));
            k.Plate(GearMats.Paint(Cream, 0.3f), GearMats.Dark, V(0, 0, -0.012f), 0.05f, P(-0.2f, 0f), P(-0.12f, 0.22f), P(-0.28f, 0.22f), P(-0.28f, -0.22f), P(-0.12f, -0.22f));
            foreach (float s in GearKit.Two)
                k.Plate(red, GearMats.Dark, V(0, 0, 0.01f), 0.04f, P(-0.72f, s * 0.3f), P(-0.32f, s * 0.24f), P(-0.62f, s * 0.24f), P(-0.98f, s * 0.36f), P(-1.0f, s * 0.56f), P(-0.7f, s * 0.5f));
            k.Plate(GearMats.Paint(new Color(1f, 0.62f, 0.12f), 0.3f), GearMats.Dark, V(0, 0, 0.012f), 0.03f, P(-0.75f, 0f), P(-0.62f, 0.17f), P(-1.0f, 0.13f), P(-0.92f, 0.04f), P(-1.3f, 0f), P(-0.92f, -0.04f), P(-1.0f, -0.13f), P(-0.62f, -0.17f));
            foreach (float x in new[] { -0.45f, 0.6f })
                k.Tube(GearMats.Dark, 0.022f, 6, V(x, 0, 0.05f), V(x * 0.98f, -0.62f, 0.05f));
            // bulbs along the edge
            float left = 0f;
            for (int i = 0; i < body.Length; i++)
            {
                Vector2 a = body[i] * 0.93f, b = body[(i + 1) % body.Length] * 0.93f;
                float len = Vector2.Distance(a, b);
                for (float d = left; d < len; d += 0.17f)
                {
                    var p = Vector2.Lerp(a, b, d / len);
                    k.Turn(GearMats.Dark, V(p.x, p.y, -0.024f), Vector3.back, 8, 0.024f, 0f, 0.02f, 0.02f);
                    k.Ball(Bulb, V(p.x, p.y, -0.058f), V(0.024f, 0.024f, 0.028f), 8, 6);
                }
                left = 0.17f - Mathf.Repeat(len - left, 0.17f);
            }
            k.Done(_root, "rocket sign", false);
        }

        /// <summary>Two work lamps on bent pipe over the bench, and the light they give.</summary>
        void Lamps(Vector3 at, float top, float z0)
        {
            var k = new GearKit { At = Matrix4x4.Translate(at) };
            foreach (float x in new[] { -1.9f, 1.9f })
            {
                k.Tube(GearMats.Dark, 0.02f, 8, V(x, top + 1.5f, z0 + 0.05f), V(x, top + 1.98f, z0 + 0.04f), V(x, top + 2.1f, z0 - 0.06f), V(x, top + 2.12f, z0 - 0.3f), V(x, top + 2.06f, z0 - 0.52f), V(x, top + 1.96f, z0 - 0.58f));
                k.Turn(GearMats.Paint(new Color(0.1f, 0.26f, 0.2f), 0.6f), V(x, top + 1.99f, z0 - 0.585f), Vector3.down, 18, 0.03f, -0.02f, 0.045f, 0.02f, 0.06f, 0.05f, 0.17f, 0.13f, 0.215f, 0.2f, 0.22f, 0.205f, 0.205f, 0.2f, 0.16f, 0.135f, 0.05f, 0.06f);
                k.Ball(Bulb, V(x, top + 1.86f, z0 - 0.585f), V(0.042f, 0.055f, 0.042f), 10, 8);
            }
            k.Done(_root, "bench lamps", false);
            Lights.Omni(_root, new Vec3(Y.Rack.X, top + 1.95f, -(at.z + z0 - 1.6f)), new Rgba(1f, 0.78f, 0.52f), 7.0, 10.0);   // (over the bench's front edge: on the gear, not on the tin)
        }

        /// <summary>The balloons' post: a pipe stood in a tyre, the gas bottle chained to it.</summary>
        void Post()
        {
            var at = Y.BalloonPost.ToUnity();
            var k = new GearKit { At = Matrix4x4.Translate(at) };
            k.Tube(GearMats.Rust, 0.045f, 10, V(0, 0, 0), V(0, 1.46f, 0));
            k.Turn(GearMats.Steel, V(0, 1.44f, 0), Vector3.up, 12, 0.06f, 0f, 0.07f, 0.02f, 0.07f, 0.06f, 0.05f, 0.08f, 0f, 0.085f);
            for (int i = 0; i < 4; i++)
                k.Tube(GearMats.Steel, 0.008f, 6, V(0, 1.5f, 0), Quaternion.Euler(0, i * 90f + 40f, 0) * V(0.12f, 1.52f, 0), Quaternion.Euler(0, i * 90f + 40f, 0) * V(0.14f, 1.57f, 0));
            k.Turn(GearMats.Rubber, V(0, 0, 0), Vector3.up, 24, 0.2f, 0.03f, 0.23f, 0f, 0.34f, 0f, 0.38f, 0.03f, 0.385f, 0.12f, 0.34f, 0.16f, 0.23f, 0.16f, 0.2f, 0.13f, 0.19f, 0.05f);
            k.Turn(GearMats.OldWood, V(0, 0.02f, 0), Vector3.up, 16, 0.2f, 0f, 0.2f, 0.06f, 0f, 0.065f);
            k.Turn(GearMats.Paint(Red), V(0.44f, 0, 0.12f), Vector3.up, 16, 0.12f, 0f, 0.12f, 0.03f, 0.15f, 0.05f, 0.16f, 0.1f, 0.16f, 0.36f, 0.14f, 0.43f, 0.08f, 0.48f, 0.035f, 0.49f, 0.035f, 0.52f);
            k.Turn(GearMats.Steel, V(0.44f, 0.5f, 0.12f), Vector3.up, 10, 0.02f, 0f, 0.02f, 0.05f, 0.04f, 0.055f, 0.04f, 0.075f, 0f, 0.08f);
            for (int i = 0; i < 3; i++)
                k.Box(GearMats.Paint(Red), V(0.44f, 0.51f, 0.12f) + Quaternion.Euler(0, i * 120f, 0) * V(0.1f, 0, 0), V(0.012f, 0.13f, 0.07f), Quaternion.Euler(0, i * 120f, 0), 0.004f);
            k.Tube(GearMats.Rubber, 0.01f, 6, V(0.42f, 0.56f, 0.12f), V(0.3f, 0.75f, 0.02f), V(0.16f, 0.92f, -0.08f), V(0.05f, 1.16f, -0.055f));
            k.Done(_root, "balloon post");
        }

        /// <summary>A tractor's tyre lying on its side, a mat laced into it with springs off a dead bed.</summary>
        void Tramp()
        {
            var at = Y.Tramp.ToUnity();
            float R = (float)Y.TrampR, h = (float)Y.TrampTop;
            var k = new GearKit { At = Matrix4x4.Translate(at) };
            k.Turn(GearMats.Rubber, Vector3.zero, Vector3.up, 44, 1.16f, 0.1f, 1.14f, 0.02f, 1.24f, 0f, 1.38f, 0.03f, 1.43f, 0.1f, 1.44f, h * 0.5f, 1.43f, h - 0.1f, 1.38f, h - 0.03f, 1.24f, h, 1.14f, h - 0.02f, 1.12f, h - 0.08f, 1.16f, h - 0.16f);
            for (int i = 0; i < 26; i++)
                foreach (float s in GearKit.Two)
                {   // the tread: slanting bars from either shoulder
                    var q = Quaternion.Euler(0, (i + (s > 0 ? 0.5f : 0f)) * 360f / 26f, 0);
                    k.Box(GearMats.Rubber, q * V(R - 0.055f, h * 0.5f + s * 0.13f, 0), V(0.09f, 0.3f, 0.1f), q * Quaternion.Euler(s * 28f, 0, 0), 0.015f);
                }
            for (int i = 0; i < 2; i++)   // rings pressed into the wall
                k.Turn(GearMats.Rubber, V(0, h - 0.012f, 0), Vector3.up, 44, 1.22f + i * 0.09f, 0f, 1.23f + i * 0.09f, 0.018f, 1.245f + i * 0.09f, 0.018f, 1.255f + i * 0.09f, 0f);
            // a steel hoop inside, the hooks on it
            var hoop = new Vector3[41];
            for (int i = 0; i <= 40; i++)
                hoop[i] = Quaternion.Euler(0, i * 9f, 0) * V(1.12f, h - 0.035f, 0);
            k.Tube(GearMats.Rust, 0.022f, 8, hoop);
            for (int i = 0; i < 30; i++)
            {
                var q = Quaternion.Euler(0, i * 12f, 0);
                var sp = new Vector3[9];
                for (int j = 0; j < sp.Length; j++)
                    sp[j] = q * V(Mathf.Lerp(1.11f, 0.965f, j / 8f), h - 0.035f + 0.013f * Mathf.Sin(j * 2.1f), 0.013f * Mathf.Cos(j * 2.1f));
                k.Tube(GearMats.Steel, 0.006f, 3, sp);
            }
            k.Done(_root, "tyre trampoline");
            // a string of bulbs nailed round the shoulder: in the evening it's a black tyre on black ground
            var b = new GearKit { At = Matrix4x4.Translate(at) };
            var wire = new Vector3[61];
            for (int i = 0; i <= 60; i++)
                wire[i] = Quaternion.Euler(0, i * 6f, 0) * V(1.405f, h - 0.005f - 0.03f * Mathf.Abs(Mathf.Sin(i * 0.9425f)), 0);
            b.Tube(GearMats.Dark, 0.006f, 4, wire);
            for (int i = 0; i < 18; i++)
            {
                var p = Quaternion.Euler(0, i * 20f, 0) * V(1.405f, h - 0.004f, 0);
                b.Turn(GearMats.Dark, p, Vector3.up, 8, 0.018f, 0f, 0.016f, 0.022f);
                b.Ball(Bulb, p + V(0, 0.044f, 0), V(0.027f, 0.032f, 0.027f), 8, 6);
            }
            b.Done(_root, "trampoline bulbs", false);
            // the mat dips: a bowl, squashed nearly flat till somebody lands
            var m = new GearKit();
            var prof = new List<float>();
            for (int i = 0; i <= 10; i++)
            {
                float r = 0.97f * i / 10f;
                prof.Add(r);
                prof.Add(-(1f - (r / 0.97f) * (r / 0.97f)));
            }
            prof.Reverse();   // (outside to the middle, height and radius swapped back)
            var rh = new float[prof.Count];
            for (int i = 0; i < prof.Count; i += 2)
                (rh[i], rh[i + 1]) = (prof[i + 1], prof[i]);
            m.Turn(GearMats.Mat, Vector3.zero, Vector3.up, 36, rh);
            // (somebody painted a target on it)
            var ring = GearMats.Paint(new Color(0.62f, 0.16f, 0.1f), 0.1f);
            float Dip(float r) => -(1f - (r / 0.97f) * (r / 0.97f)) + 0.1f;
            foreach (var (r0, r1) in new[] { (0.62f, 0.5f), (0.26f, 0.12f) })
                m.Turn(ring, Vector3.zero, Vector3.up, 36, r0, Dip(r0), (r0 + r1) * 0.5f, Dip((r0 + r1) * 0.5f), r1, Dip(r1));
            _mat = m.Done(_root, "trampoline mat").transform;
            _mat.localPosition = at + V(0, h - 0.03f, 0);
            _mat.localScale = V(1, 0.04f, 1);
        }

        /// <summary>The fire: a rusty barrel, people's chairs round it, what they drink, what they listen to.</summary>
        void Barrel()
        {
            var at = V(-12, 0, -6);
            var k = new GearKit { At = Matrix4x4.Translate(at) };
            k.Turn(GearMats.Rust, Vector3.zero, Vector3.up, 26, 0.44f, 0f, 0.46f, 0.02f, 0.44f, 0.05f, 0.44f, 0.28f, 0.465f, 0.3f, 0.44f, 0.32f, 0.44f, 0.58f, 0.465f, 0.6f, 0.44f, 0.62f, 0.44f, 0.86f, 0.465f, 0.88f, 0.45f, 0.9f, 0.42f, 0.89f, 0.415f, 0.5f);
            k.Turn(GearMats.Glow("coals", new Color(0.12f, 0.03f, 0.01f), new Color(1.7f, 0.42f, 0.06f)), V(0, 0.66f, 0), Vector3.up, 20, 0.415f, 0f, 0.3f, 0.05f, 0f, 0.09f);
            for (int i = 0; i < 9; i++)
            {   // holes shot into it, the glow in them
                var q = Quaternion.Euler(0, i * 40f + 13f * H(i, 1), 0);
                k.Turn(GearMats.Glow("embers", new Color(0.3f, 0.08f, 0.02f), new Color(3.2f, 0.95f, 0.16f)), q * V(0.437f, 0.12f + 0.12f * (i % 2), 0), q * Vector3.right, 8, 0.028f, 0f, 0.024f, 0.006f, 0f, 0.006f);
            }
            for (int i = 0; i < 4; i++)
            {   // planks stood in it
                var q = Quaternion.Euler(0, i * 97f + 20f, 0);
                k.Box(GearMats.OldWood, q * V(0.17f, 0.88f + 0.06f * H(i, 4), 0), V(0.09f, 0.62f, 0.035f), q * Quaternion.Euler(0, 0, -17f - 6f * H(i, 5)), 0.006f);
            }
            k.Done(_root, "fire barrel");
            var glow = new[] { GearMats.Glow("flame deep", new Color(1f, 0.28f, 0.04f), new Color(3.0f, 0.62f, 0.06f)), GearMats.Glow("flame", new Color(1f, 0.5f, 0.1f), new Color(3.8f, 1.5f, 0.2f)), GearMats.Glow("flame heart", new Color(1f, 0.8f, 0.35f), new Color(4.4f, 2.9f, 0.9f)) };
            for (int i = 0; i < 9; i++)
            {
                int c = i % 3;
                float r = c == 2 ? 0.07f : 0.2f, s = c == 0 ? 1f : c == 1 ? 0.8f : 0.5f;
                var f = new GearKit();
                f.Turn(glow[c], Vector3.zero, Vector3.up, 9, 0f, 0f, 0.075f, 0.05f, 0.1f, 0.14f, 0.085f, 0.26f, 0.05f, 0.4f, 0.02f, 0.52f, 0f, 0.6f);
                var g = f.Done(_root, "flame", false).transform;
                g.localPosition = at + Quaternion.Euler(0, i * 137f, 0) * V(r, 0.68f, 0);
                _flames.Add((g, i * 1.9f, s));
            }
            _fire = Lights.Omni(_root, new Vec3(-12, 1.55f, 6), new Rgba(1f, 0.5f, 0.18f), 9.0, 9.0);
            _fireI = _fire != null ? _fire.intensity : 0f;
            // (well off the barrel, and nobody runs through here: the pool is ahead, the track to the left)
            Put("plastic_chair", -13.75, 0, 7.0, 0.86, 125);
            Put("plastic_chair", -13.5, 0, 4.7, 0.86, 48);
            Put("folding_chair", -11.9, 0, 8.15, 0.88, 186);
            Put("trashbag", -14.7, 0, 7.5, 0.55, 0);
            var b = new GearKit();
            BeerCrate(b, V(-14.1, 0, -5.85), 12f, new Color(0.62f, 0.1f, 0.08f), 5);
            BeerCrate(b, V(-14.08, 0.27, -5.87), -9f, new Color(0.1f, 0.24f, 0.4f), 0);
            Boombox(b, V(-14.08, 0.54, -5.87), 98f);
            BeerCrate(b, V(-12.95, 0, -8.35), 30f, new Color(0.62f, 0.1f, 0.08f), 7);
            Bottle(b, V(-13.45, 0.03, -6.1), Quaternion.Euler(90, 40, 0));
            Bottle(b, V(-11.3, 0, -8.25), Quaternion.identity);
            Bottle(b, V(-11.12, 0.03, -8.1), Quaternion.Euler(90, 130, 0));
            Bottle(b, V(-13.05, 0, -4.55), Quaternion.identity);
            b.Done(_root, "crates and empties");
        }

        /// <summary>A plastic crate for twelve, with what's left in it.</summary>
        static void BeerCrate(GearKit k, Vector3 at, float turn, Color c, int full)
        {
            var was = k.At;
            k.At = was * Matrix4x4.TRS(at, Quaternion.Euler(0, turn, 0), Vector3.one);
            var m = GearMats.Paint(c, 0.45f);
            const float W = 0.42f, D = 0.32f, H0 = 0.265f;
            k.Box(m, V(0, 0.012f, 0), V(W - 0.02f, 0.02f, D - 0.02f), null, 0.004f);
            foreach (float s in GearKit.Two)
            {
                foreach (var (y, h) in new[] { (0.06f, 0.1f), (0.228f, 0.07f) })   // (a slot to carry it by between them)
                {
                    k.Box(m, V(0, y, s * (D * 0.5f - 0.008f)), V(W, h, 0.016f), null, 0.004f);
                    k.Box(m, V(s * (W * 0.5f - 0.008f), y, 0), V(0.016f, h, D - 0.03f), null, 0.004f);
                }
                foreach (float q in GearKit.Two)
                    k.Box(m, V(s * (W * 0.5f - 0.012f), H0 * 0.5f, q * (D * 0.5f - 0.012f)), V(0.036f, H0, 0.036f), null, 0.008f);
            }
            for (int i = 0; i < full; i++)
                Bottle(k, V(-0.14f + 0.093f * (i * 5 % 12 % 4), 0.022f, -0.095f + 0.095f * (i * 5 % 12 / 4)), Quaternion.identity);
            k.At = was;
        }

        static void Boombox(GearKit k, Vector3 at, float turn)
        {
            var was = k.At;
            k.At = was * Matrix4x4.TRS(at, Quaternion.Euler(0, turn, 0), Vector3.one);
            k.Box(GearMats.Dark, V(0, 0.115f, 0), V(0.52f, 0.23f, 0.13f), null, 0.022f);
            k.Box(GearMats.Steel, V(0, 0.115f, 0.064f), V(0.48f, 0.19f, 0.012f), null, 0.004f);
            foreach (float s in GearKit.Two)
            {
                k.Turn(GearMats.Dark, V(s * 0.155f, 0.1f, 0.07f), Vector3.forward, 18, 0.078f, 0f, 0.078f, 0.012f, 0.066f, 0.014f, 0.05f, 0.002f, 0.022f, 0.004f, 0f, 0.012f);
                k.Tube(GearMats.Steel, 0.008f, 6, V(s * 0.2f, 0.22f, 0), V(s * 0.19f, 0.275f, 0), V(0, 0.285f, 0));
            }
            k.Box(GearMats.Dark, V(0, 0.085f, 0.072f), V(0.12f, 0.08f, 0.008f), null, 0.003f);
            k.Box(GearMats.Glow("radio dial", new Color(0.3f, 0.2f, 0.05f), new Color(1.6f, 0.95f, 0.3f)), V(0, 0.178f, 0.072f), V(0.3f, 0.022f, 0.006f), null, 0.002f);
            k.Tube(GearMats.Steel, 0.003f, 4, V(-0.22f, 0.23f, -0.05f), V(-0.42f, 0.62f, -0.07f));
            k.At = was;
        }

        /// <summary>The pool: the foot of an oil tank, sawn off by hand. Clean water, whatever it looks like: it washes the paint off.</summary>
        void Pool()
        {
            var at = V(-11, 0, 1);
            var k = new GearKit { At = Matrix4x4.Translate(at) };
            k.Turn(GearMats.Rust, Vector3.zero, Vector3.up, 40, 1.76f, 0f, 1.8f, 0.02f, 1.77f, 0.05f, 1.77f, 0.15f, 1.8f, 0.17f, 1.77f, 0.19f, 1.77f, 0.3f);
            for (int i = 0; i < 40; i++)
            {   // the saw went up and down
                float a0 = i * 9f, h0 = 0.335f + 0.03f * H(i % 40, 31), h1 = 0.335f + 0.03f * H((i + 1) % 40, 31);
                Vector3 A = Quaternion.Euler(0, a0, 0) * V(1.77f, 0, 0), B = Quaternion.Euler(0, a0 + 9f, 0) * V(1.77f, 0, 0);
                var mid = (A + B) * 0.5f;
                k.Box(GearMats.Rust, mid + V(0, 0.15f + (h0 + h1) * 0.25f, 0), V(0.012f, (h0 + h1) * 0.5f - 0.28f, 0.285f), Quaternion.Euler(0, a0 + 4.5f, 0), 0.002f);
                if (i % 4 == 0)
                    k.Turn(GearMats.Dark, Quaternion.Euler(0, a0 + 2f, 0) * V(1.77f, 0.1f, 0), Quaternion.Euler(0, a0 + 2f, 0) * Vector3.right, 6, 0.028f, 0f, 0.022f, 0.014f, 0f, 0.018f);
            }
            k.Turn(GearMats.Dark, V(0, 0.03f, 0), Vector3.up, 32, 1.76f, 0f, 0f, 0.001f);
            // a hose over the edge, a tyre and two bottles afloat
            k.Tube(GearMats.Paint(new Color(0.12f, 0.32f, 0.16f)), 0.02f, 8, V(2.6f, 0.02f, 1.5f), V(2.2f, 0.02f, 1.2f), V(1.75f, 0.1f, 0.85f), V(1.52f, 0.37f, 0.76f), V(1.38f, 0.4f, 0.68f), V(1.25f, 0.27f, 0.6f));
            k.Done(_root, "tank pool");
            var w = new GearKit();
            w.Sheet(GearMats.Water, 1.755f, 40);
            var suds = GearMats.Shiny(new Color(0.82f, 0.88f, 0.9f));
            for (int i = 0; i < 26; i++)
            {
                var c = Quaternion.Euler(0, 200f + 70f * H(i, 41), 0) * V(1.35f + 0.33f * H(i, 42), 0, 0);
                float r = 0.03f + 0.06f * H(i, 43);
                w.Ball(suds, c, V(r, r * 0.7f, r), 8, 5);
            }
            Bottle(w, V(0.5f, 0.0f, 0.55f), Quaternion.Euler(84, 60, 0));
            Bottle(w, V(-0.7f, 0.0f, -0.2f), Quaternion.Euler(82, 200, 0));
            _water = w.Done(_root, "pool water", false).transform;
            _water.localPosition = at + V(0, 0.27f, 0);
        }

        // ------------------------------------------------------------------ what moves

        /// <summary>Every drawn frame: fresh toys get their looks, the fire burns, the mat gives.</summary>
        public void Frame(IGame g, float dt)
        {
            _t += dt;
            foreach (var kv in g.Entities)
                if (kv.Value is PropBody p && p.Valid && _done.Add(kv.Key))
                    Dress(p);
            if (_done.Count > 400)
                _done.RemoveWhere(id => !g.Entities.TryGetValue(id, out _));
            float q = SmuckoDome.Game.Feel.Flashing.Reduced ? 0.25f : 1f;   // (calm: the flames move at a quarter of their speed)
            for (int i = 0; i < _flames.Count; i++)
            {
                var (f, ph, s) = _flames[i];
                float a = Mathf.Sin(_t * q * 5.1f + ph) * 0.5f + Mathf.Sin(_t * q * 8.3f + ph * 2.3f) * 0.3f + Mathf.Sin(_t * q * 2.2f + ph * 0.7f) * 0.2f;
                f.localScale = new Vector3(s * (1f - 0.12f * a), s * (1f + 0.26f * a), s * (1f - 0.12f * a));
                f.localRotation = Quaternion.Euler(7f * Mathf.Sin(_t * q * 2.7f + ph), _t * 24f + ph * 57f, 7f * Mathf.Cos(_t * q * 2.1f + ph));
            }
            if (_fire != null)   // (it breathes, it doesn't flash)
                _fire.intensity = _fireI * (1f + 0.07f * Mathf.Sin(_t * q * 4.3f) + 0.05f * Mathf.Sin(_t * q * 7.1f + 1f));
            if (_water != null)
            {
                _water.localRotation = Quaternion.Euler(0.35f * Mathf.Sin(_t * 0.9f), _t * 1.5f, 0.35f * Mathf.Cos(_t * 0.7f));
                var off = new Vector2(0.06f * Mathf.Sin(_t * 0.31f), 0.012f * _t);
                GearMats.Water.SetTextureOffset("_BaseMap", off);
                GearMats.Water.SetTextureOffset("_EmissionMap", off);
            }
            Bounce(g, dt);
        }

        /// <summary>Who is over the tyre: how high they were, and how fast they rose.</summary>
        readonly Dictionary<int, (float Y, float Up)> _over = new Dictionary<int, (float, float)>();

        void Bounce(IGame g, float dt)
        {
            if (dt <= 0f)
                return;
            var tp = Y.Tramp;
            foreach (var kv in g.Entities)
            {
                if (!(kv.Value is EntityBase e) || !e.Valid)
                    continue;
                var p = e.Position;
                float dx = p.X - tp.X, dz = p.Z - tp.Z;
                if (dx * dx + dz * dz > Y.TrampR * Y.TrampR || p.Y > Y.TrampTop + 3.0)
                {
                    _over.Remove(kv.Key);
                    continue;
                }
                float up = _over.TryGetValue(kv.Key, out var was) ? (p.Y - was.Y) / dt : 0f;
                if (up > 4f && was.Up < 2f && p.Y < Y.TrampTop + 1.8)   // (up all of a sudden: that was the mat)
                    _dipV = -Mathf.Clamp(2.4f + 0.02f * (float)e.Mass, 2.6f, 4.4f);
                _over[kv.Key] = (p.Y, up);
            }
            for (float left = Mathf.Min(dt, 0.1f); left > 0f; left -= 0.008f)
            {
                float h = Mathf.Min(left, 0.008f);
                _dipV += (-260f * _dip - 9f * _dipV) * h;
                _dip += _dipV * h;
            }
            if (_mat != null)
                _mat.localScale = new Vector3(1f, 0.04f + Mathf.Clamp(-_dip, -0.02f, 0.32f), 1f);
        }

        // ------------------------------------------------------------------ the things you pick up

        static Color ColorOf(PropBody p, Color or)
        {
            if (p.Data.TryGetValue("parts", out var ps) && ps is List<object?> l && l.Count > 0 && l[0] is GdDict<string, object?> d && d.TryGetValue("color", out var c) && c is List<object?> rgb && rgb.Count > 2)
                return new Color((float)GdVar.Float(rgb[0]), (float)GdVar.Float(rgb[1]), (float)GdVar.Float(rgb[2]));
            return or;
        }

        static void Dress(PropBody p)
        {
            string what = p.Data.TryGetValue("gear", out var gv) && gv is string gs ? gs : p.Data.TryGetValue("toy", out var tv) && tv is string ts ? ts : "";
            var k = new GearKit();
            switch (what)
            {
                // (drawn a little larger than the box you hold: told apart from across the lot)
                case "paintgun": k.At = Matrix4x4.TRS(V(0, 0.02f, -0.05f), Quaternion.identity, Vector3.one * 1.3f); PaintGun(k, ColorOf(p, Pink)); break;
                case "rpg": k.At = Matrix4x4.Scale(Vector3.one * 1.15f); Launcher(k); break;
                case "rocket": Rocket(k, V(0, 0, -0.22f), 1f); break;
                case "blower": k.At = Matrix4x4.TRS(V(0, 0.03f, -0.08f), Quaternion.identity, Vector3.one * 1.25f); Blower(k); break;
                case "frisbee": Tray(k); break;
                case "balloon": Balloon(k, ColorOf(p, Red)); break;
                case "ball_red": k.Ball(GearMats.Panels("ball red", new Color(0.78f, 0.13f, 0.1f)), Vector3.zero, Vector3.one * 0.45f, 28, 18); break;
                case "ball_blue": k.Ball(GearMats.Panels("ball blue", new Color(0.1f, 0.3f, 0.5f)), Vector3.zero, Vector3.one * 0.45f, 28, 18); break;
                case "dummy": Dummy(k, p.Eid); break;
                case "carton": Carton(k, p.Eid); break;
                default: return;
            }
            var old = p.GetComponentsInChildren<MeshRenderer>();
            k.Done(p.transform, what);
            foreach (var r in old)
                r.enabled = false;
        }

        /// <summary>A paint marker: a hopper of balls on top, the air bottle for a stock. Forward is +z here.</summary>
        static void PaintGun(GearKit k, Color c)
        {
            var body = GearMats.Paint(c, 0.6f);
            k.Box(GearMats.Dark, V(0, 0.0f, 0.02f), V(0.055f, 0.07f, 0.26f), null, 0.014f);
            k.Box(body, V(0, 0.036f, 0.0f), V(0.062f, 0.04f, 0.2f), null, 0.012f);
            k.Turn(GearMats.Dark, V(0, 0.018f, 0.14f), Vector3.forward, 14, 0.021f, 0f, 0.021f, 0.04f, 0.0165f, 0.045f, 0.0165f, 0.2f, 0.021f, 0.205f, 0.021f, 0.235f, 0.012f, 0.235f, 0.012f, 0.15f);
            for (int i = 0; i < 3; i++)
                k.Turn(body, V(0, 0.018f, 0.2f + i * 0.028f), Vector3.forward, 14, 0.0165f, 0f, 0.0205f, 0.003f, 0.0205f, 0.011f, 0.0165f, 0.014f);
            k.Box(GearMats.Rubber, V(0, -0.065f, -0.045f), V(0.034f, 0.1f, 0.05f), Quaternion.Euler(-14f, 0, 0), 0.012f);
            k.Box(GearMats.Rubber, V(0, -0.055f, 0.095f), V(0.034f, 0.08f, 0.04f), Quaternion.Euler(6f, 0, 0), 0.012f);
            k.Tube(GearMats.Dark, 0.005f, 6, V(0, -0.034f, 0.045f), V(0, -0.066f, 0.035f), V(0, -0.072f, 0.005f), V(0, -0.05f, -0.018f));
            k.Tube(GearMats.Steel, 0.004f, 5, V(0, -0.034f, 0.018f), V(0, -0.056f, 0.02f));
            // the air bottle, its hose
            k.Turn(GearMats.Steel, V(0, -0.035f, -0.1f), new Vector3(0, -0.1f, -1f).normalized, 16, 0.014f, 0f, 0.018f, 0.02f, 0.034f, 0.04f, 0.036f, 0.055f, 0.036f, 0.15f, 0.03f, 0.17f, 0f, 0.178f);
            k.Turn(GearMats.Tape, V(0, -0.035f, -0.1f), new Vector3(0, -0.1f, -1f).normalized, 16, 0.0368f, 0.085f, 0.0368f, 0.125f);
            // the hopper: see-through once; paint all over it by now
            k.Turn(GearMats.Dark, V(0.0f, 0.05f, 0.03f), Vector3.up, 12, 0.017f, 0f, 0.017f, 0.02f);
            k.Ball(GearMats.Shiny(new Color(0.2f, 0.2f, 0.23f)), V(0, 0.088f, 0.0f), V(0.047f, 0.038f, 0.095f), 16, 10);
            k.Turn(body, V(0, 0.116f, 0.045f), new Vector3(0, 1f, 0.35f).normalized, 14, 0.03f, 0f, 0.03f, 0.008f, 0f, 0.012f);
            var paint = GearMats.Shiny(c);
            for (int i = 0; i < 9; i++)
            {
                var d = Quaternion.Euler(-30f + 100f * H(i, 51), 360f * H(i, 52), 0) * Vector3.forward;
                float r = 0.007f + 0.009f * H(i, 53);
                k.Ball(paint, V(0, 0.088f, 0) + Vector3.Scale(d, V(0.046f, 0.037f, 0.094f)), V(r, r * 0.6f, r), 7, 5);
            }
        }

        /// <summary>The launcher: a length of drainpipe, a funnel, tape, a door handle. What's in it is foam.</summary>
        static void Launcher(GearKit k)
        {
            var green = GearMats.Paint(Olive, 0.35f);
            k.Turn(green, V(0, 0.02f, -0.46f), Vector3.forward, 20, 0.1f, 0f, 0.106f, 0.012f, 0.1f, 0.02f, 0.062f, 0.12f, 0.058f, 0.14f, 0.058f, 0.8f, 0.066f, 0.81f, 0.066f, 0.86f, 0.05f, 0.86f, 0.05f, 0.7f);
            k.Turn(GearMats.Dark, V(0, 0.02f, -0.455f), Vector3.forward, 20, 0.0f, 0.03f, 0.075f, 0.025f, 0.092f, 0.004f);
            foreach (var (z, w, m) in new[] { (-0.2f, 0.05f, GearMats.Tape), (0.06f, 0.09f, GearMats.Tape), (0.2f, 0.03f, GearMats.Paint(new Color(0.86f, 0.62f, 0.1f), 0.3f)), (0.25f, 0.03f, GearMats.Paint(new Color(0.86f, 0.62f, 0.1f), 0.3f)) })
                k.Turn(m, V(0, 0.02f, z), Vector3.forward, 20, 0.058f, 0f, 0.0605f, 0.003f, 0.0605f, w, 0.058f, w + 0.003f);
            k.Box(GearMats.Wood, V(0, -0.085f, -0.02f), V(0.036f, 0.12f, 0.05f), Quaternion.Euler(-12f, 0, 0), 0.012f);
            k.Box(GearMats.Wood, V(0, -0.075f, 0.2f), V(0.036f, 0.1f, 0.045f), Quaternion.Euler(5f, 0, 0), 0.012f);
            k.Tube(GearMats.Steel, 0.006f, 6, V(0, -0.04f, 0.075f), V(0, -0.085f, 0.065f), V(0, -0.09f, 0.03f), V(0, -0.075f, 0.005f));
            // the shoulder rest is a piece of a tyre; the sight is a bottle's neck
            k.Box(GearMats.Rubber, V(0, -0.05f, -0.22f), V(0.09f, 0.03f, 0.13f), null, 0.012f);
            k.Box(GearMats.Dark, V(-0.045f, 0.09f, 0.04f), V(0.012f, 0.05f, 0.02f), null, 0.004f);
            k.Turn(GearMats.Glass, V(-0.045f, 0.125f, 0.0f), Vector3.forward, 12, 0.017f, 0f, 0.02f, 0.01f, 0.02f, 0.06f, 0.012f, 0.085f, 0.012f, 0.11f);
            Rocket(k, V(0, 0.02f, 0.19f), 0.82f);
        }

        /// <summary>A foam rocket, its nose forward; `tail` its back end.</summary>
        static void Rocket(GearKit k, Vector3 tail, float s)
        {
            var foam = GearMats.Paint(new Color(0.95f, 0.45f, 0.1f), 0.12f);
            k.Turn(GearMats.Paint(new Color(0.34f, 0.5f, 0.2f), 0.12f), tail, Vector3.forward, 16, 0f, 0f, 0.05f * s, 0.004f, 0.055f * s, 0.02f, 0.055f * s, 0.3f * s, 0.05f * s, 0.31f * s);
            k.Turn(foam, tail + V(0, 0, 0.3f * s), Vector3.forward, 16, 0.05f * s, 0f, 0.075f * s, 0.01f, 0.078f * s, 0.03f * s, 0.066f * s, 0.085f * s, 0.036f * s, 0.135f * s, 0f, 0.155f * s);
            if (s < 1f)
                return;
            for (int i = 0; i < 4; i++)
            {
                var q = Quaternion.Euler(0, 0, 45f + i * 90f);
                k.Box(foam, tail + q * V(0.085f, 0, 0.05f), V(0.08f, 0.014f, 0.09f), q * Quaternion.Euler(0, 24f, 0), 0.005f);
            }
        }

        /// <summary>A leaf blower that has had a longer pipe put on it.</summary>
        static void Blower(GearKit k)
        {
            var shell = GearMats.Paint(Orange, 0.55f);
            k.Turn(shell, V(-0.085f, -0.02f, -0.04f), Vector3.right, 22, 0.07f, 0f, 0.12f, 0.012f, 0.128f, 0.03f, 0.128f, 0.11f, 0.12f, 0.13f, 0.06f, 0.14f);
            for (int i = 0; i < 4; i++)   // the grille
                k.Turn(GearMats.Dark, V(0.053f, -0.02f, -0.04f), Vector3.right, 22, 0.032f + i * 0.02f, 0f, 0.034f + i * 0.02f, 0.008f, 0.04f + i * 0.02f, 0.008f, 0.042f + i * 0.02f, 0f);
            k.Box(GearMats.Dark, V(0, 0.0f, -0.135f), V(0.13f, 0.13f, 0.1f), null, 0.02f);
            for (int i = 0; i < 5; i++)   // cooling fins
                k.Box(GearMats.Steel, V(0, -0.04f + i * 0.02f, -0.19f), V(0.1f, 0.006f, 0.03f), null, 0.002f);
            k.Turn(GearMats.Rust, V(0.045f, 0.05f, -0.17f), new Vector3(0.5f, 0.6f, -0.6f).normalized, 10, 0.016f, 0f, 0.016f, 0.07f, 0.011f, 0.07f, 0.011f, 0.03f);
            // the handle over the top, the trigger, the starter's cord
            k.Tube(GearMats.Rubber, 0.017f, 10, V(0, 0.05f, -0.16f), V(0, 0.115f, -0.15f), V(0, 0.14f, -0.1f), V(0, 0.14f, 0.0f), V(0, 0.11f, 0.05f), V(0, 0.06f, 0.06f));
            k.Box(GearMats.Paint(Red), V(0, 0.118f, 0.0f), V(0.014f, 0.02f, 0.035f), null, 0.004f);
            k.Tube(GearMats.Tape, 0.004f, 5, V(-0.07f, 0.03f, -0.14f), V(-0.1f, 0.01f, -0.15f), V(-0.105f, -0.05f, -0.14f));
            k.Tube(GearMats.Dark, 0.009f, 6, V(-0.105f, -0.055f, -0.165f), V(-0.105f, -0.055f, -0.115f));
            // the pipe, and the pipe taped to the pipe
            k.Turn(GearMats.Dark, V(0, -0.075f, 0.04f), new Vector3(0, -0.03f, 1f).normalized, 18, 0.06f, 0f, 0.055f, 0.04f, 0.046f, 0.06f, 0.046f, 0.22f);
            k.Turn(GearMats.Tape, V(0, -0.081f, 0.235f), new Vector3(0, -0.03f, 1f).normalized, 18, 0.046f, 0f, 0.051f, 0.004f, 0.051f, 0.055f, 0.046f, 0.06f);
            k.Turn(GearMats.Paint(new Color(0.5f, 0.5f, 0.52f), 0.4f), V(0, -0.083f, 0.27f), new Vector3(0, -0.03f, 1f).normalized, 18, 0.042f, 0f, 0.042f, 0.2f, 0.05f, 0.27f, 0.054f, 0.275f, 0.046f, 0.27f, 0.036f, 0.18f);
        }

        /// <summary>It flies like a frisbee and was a bar tray.</summary>
        static void Tray(GearKit k)
        {
            var red = GearMats.Paint(new Color(0.75f, 0.1f, 0.09f), 0.6f);
            k.Turn(red, Vector3.zero, Vector3.up, 32, 0f, -0.02f, 0.22f, -0.02f, 0.25f, -0.012f, 0.272f, 0.014f, 0.28f, 0.02f, 0.28f, 0.026f, 0.268f, 0.026f, 0.246f, 0.0f, 0.215f, -0.008f);
            k.Turn(GearMats.Sack, V(0, -0.009f, 0), Vector3.up, 32, 0.216f, 0f, 0f, 0.001f);   // cork
            k.Turn(GearMats.Paint(Cream, 0.2f), V(0, -0.0075f, 0), Vector3.up, 32, 0.19f, 0f, 0.165f, 0.0005f);
            // a star in the middle, rings where glasses stood
            var star = new Vector2[10];
            for (int i = 0; i < 10; i++)
                star[i] = new Vector2(Mathf.Sin(i * 0.6283f), Mathf.Cos(i * 0.6283f)) * (i % 2 == 0 ? 0.13f : 0.055f);
            var was = k.At;
            k.At = was * Matrix4x4.TRS(V(0, -0.0065f, 0), Quaternion.Euler(90, 0, 0), Vector3.one);
            k.Plate(red, red, Vector3.zero, 0.003f, Vector2.zero, star);
            k.At = was;
            foreach (var (x, z) in new[] { (0.1f, 0.07f), (-0.06f, -0.11f) })
                k.Turn(GearMats.OldWood, V(x, -0.0062f, z), Vector3.up, 18, 0.042f, 0f, 0.037f, 0.0004f);
        }

        static void Balloon(GearKit k, Color c)
        {
            var skin = GearMats.Shiny(new Color(c.r * 0.86f, c.g * 0.72f, c.b * 0.8f));
            k.Turn(skin, Vector3.zero, Vector3.up, 24, 0.012f, -0.41f, 0.03f, -0.385f, 0.1f, -0.33f, 0.19f, -0.24f, 0.27f, -0.12f, 0.315f, 0.01f, 0.32f, 0.1f, 0.3f, 0.2f, 0.24f, 0.29f, 0.15f, 0.345f, 0.06f, 0.362f, 0f, 0.365f);
            k.Turn(skin, V(0, -0.41f, 0), Vector3.down, 10, 0.012f, 0f, 0.016f, 0.008f, 0.034f, 0.026f, 0.036f, 0.03f, 0f, 0.022f);
            var s = new Vector3[15];
            for (int i = 0; i < s.Length; i++)
                s[i] = V(0.018f * Mathf.Sin(i * 0.9f) * i / 14f, -0.42f - i * 0.0875f, 0.014f * Mathf.Cos(i * 0.7f) * i / 14f);
            k.Tube(GearMats.Paint(Cream, 0.1f), 0.005f, 5, s);
        }

        /// <summary>A bottle carton: taped, stained, somebody's fist through one.</summary>
        static void Carton(GearKit k, int n)
        {
            var card = GearMats.Cardboard;
            k.Box(card, V(0, -0.004f, 0), V(0.496f, 0.488f, 0.496f), null, 0.008f);
            float gap = 0.006f + 0.02f * H(n, 1);
            foreach (float s in GearKit.Two)   // the flaps don't quite meet
                k.Box(card, V(s * (0.124f + gap * 0.5f), 0.2445f, 0), V(0.248f - gap, 0.006f, 0.494f), Quaternion.Euler(0, 0, s * (1f + 5f * H(n, s > 0 ? 2 : 3))), 0.002f);
            var tape = GearMats.Paint(new Color(0.62f, 0.44f, 0.24f), 0.7f);
            if (n % 3 != 0)
                k.Box(tape, V(0, 0.2505f, 0), V(0.06f, 0.003f, 0.5f), null, 0.001f);
            foreach (float s in GearKit.Two)
            {
                k.Box(tape, V(0, 0.17f, s * 0.2492f), V(0.06f, 0.15f, 0.002f), null, 0.001f);
                k.Box(tape, V(0, -0.247f, s * 0.12f), V(0.06f, 0.003f, 0.24f), null, 0.001f);
                // a bottle stencilled on either side, and this way up
                var ink = GearMats.Paint(new Color(0.32f, 0.09f, 0.07f), 0.1f);
                var was = k.At;
                k.At = was * Matrix4x4.TRS(V(0.13f, -0.07f, s * 0.2488f), Quaternion.Euler(0, s < 0 ? 180f : 0f, 0), Vector3.one);
                Vector2 P(float x, float y) => new Vector2(x, y);
                k.Plate(ink, ink, Vector3.zero, 0.002f, P(0, -0.02f), P(-0.034f, -0.09f), P(0.034f, -0.09f), P(0.034f, 0.02f), P(0.012f, 0.055f), P(0.012f, 0.1f), P(-0.012f, 0.1f), P(-0.012f, 0.055f), P(-0.034f, 0.02f));
                k.At = was;
            }
        }

        /// <summary>A sandbag with a face painted on by somebody who couldn't, tape where it leaks, a traffic cone for a hat.</summary>
        static void Dummy(GearKit k, int n)
        {
            k.Turn(GearMats.Sack, Vector3.zero, Vector3.up, 18, 0f, -0.25f, 0.14f, -0.25f, 0.175f, -0.225f, 0.19f, -0.13f, 0.178f, -0.02f, 0.186f, 0.08f, 0.17f, 0.17f, 0.11f, 0.23f, 0.075f, 0.25f, 0.07f, 0.265f);
            k.Turn(GearMats.Tape, V(0, -0.06f, 0), Vector3.up, 18, 0.183f, 0f, 0.192f, 0.004f, 0.188f, 0.05f, 0.18f, 0.055f);
            k.Turn(GearMats.Tape, V(0.01f, 0.09f, 0), new Vector3(0.14f, 1f, 0.05f).normalized, 18, 0.184f, 0f, 0.192f, 0.004f, 0.188f, 0.036f, 0.178f, 0.04f);
            k.Tube(GearMats.OldWood, 0.012f, 6, V(-0.3f, 0.12f, 0), V(0.3f, 0.16f, 0));   // (a broom's arms)
            foreach (float s in GearKit.Two)
                k.Ball(GearMats.Rubber, V(s * 0.3f, 0.14f + s * 0.02f, 0), V(0.045f, 0.05f, 0.03f), 10, 7);
            k.Ball(GearMats.Sack, V(0, 0.36f, 0), V(0.145f, 0.155f, 0.145f), 18, 12);
            k.Turn(GearMats.Paint(Red, 0.1f), V(0, 0.245f, 0), Vector3.up, 14, 0.07f, 0f, 0.085f, 0.008f, 0.085f, 0.022f, 0.07f, 0.03f);
            // crossed-out eyes, a mouth sewn shut; forward is +z
            foreach (float s in GearKit.Two)
                foreach (float q in GearKit.Two)
                    k.Box(GearMats.Dark, V(s * 0.052f, 0.385f, 0.131f), V(0.075f, 0.016f, 0.016f), Quaternion.Euler(-10f, s * 20f, q * 45f), 0.003f);
            for (int i = 0; i < 6; i++)
            {
                float x = -0.05f + i * 0.02f;
                k.Box(GearMats.Dark, V(x, 0.31f + 0.06f * x * (n % 2 == 0 ? 1f : -1f), 0.138f - x * x * 6f), V(0.006f, 0.026f, 0.012f), null, 0.002f);
            }
            k.Tube(GearMats.Dark, 0.0035f, 5, V(-0.06f, 0.31f, 0.121f), V(0, 0.31f, 0.143f), V(0.06f, 0.31f, 0.121f));
            // the cone
            var was = k.At;
            k.At = was * Matrix4x4.TRS(V(0.012f, 0.475f, 0), Quaternion.Euler(4f, 0, -7f), Vector3.one);
            k.Box(GearMats.Rubber, V(0, 0.008f, 0), V(0.21f, 0.018f, 0.21f), null, 0.006f);
            k.Turn(GearMats.Paint(new Color(0.93f, 0.34f, 0.07f), 0.4f), Vector3.zero, Vector3.up, 16, 0.082f, 0.016f, 0.02f, 0.27f, 0.012f, 0.272f, 0f, 0.262f);
            k.Turn(GearMats.Paint(new Color(0.9f, 0.88f, 0.82f), 0.4f), Vector3.zero, Vector3.up, 16, 0.0625f, 0.1f, 0.0455f, 0.17f);
            k.At = was;
        }
    }
}
