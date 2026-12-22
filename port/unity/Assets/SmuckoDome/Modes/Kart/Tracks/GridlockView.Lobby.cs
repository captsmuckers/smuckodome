using System;
using System.Collections.Generic;
using SmuckoDome.Game.World;
using UnityEngine;
using C = SmuckoDome.Modes.Kart.Tracks.ToyMesh.C;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>The hotel lobby away from the way through: a wall of lifts that come and go, the reception's keys, clocks and clerks,
    /// a lounge, brass trolleys of luggage, guests who've seen worse. Looks only (the desk itself is solid: .Places).</summary>
    public sealed partial class GridlockView
    {
        /// <summary>A lift: its doors, the hand over it, where it is in its round.</summary>
        readonly List<(Transform L, Transform R, Transform Hand, float Phase)> _lifts = new List<(Transform, Transform, Transform, float)>();
        const float LiftHalf = 1.5f, LiftHigh = 3.9f;

        void LobbyLife()
        {
            var f = T.Rooms[0].Floor;
            var glow = Mats.Glowing(new Color(0.9f, 0.7f, 0.45f), new Color(1.7f, 1.15f, 0.6f), "city_lift");
            var wood = Paint("city_lift_wood", new Color(0.24f, 0.1f, 0.07f), 0.4f);

            // five lifts in the wall across from the desk, and two either side of it
            var lifts = new List<(Vec2 P, Vec2 In)>();
            for (int k = 0; k < 5; k++)
                lifts.Add((V(68.0 + 7.0 * k, f.End.Y - 0.5), V(0, -1)));
            foreach (double x in new[] { 63.5, 100.5 })
                lifts.Add((V(x, f.Position.Y + 0.5), V(0, 1)));
            for (int k = 0; k < lifts.Count; k++)
            {
                var (p, n) = lifts[k];
                var x = new Vec2(-n.Y, n.X);
                Vec2 At(double a, double o) => p + x * (float)a + n * (float)o;
                // a box out of the wall: stone jambs, a lit cage behind the doors, a gold fan over them
                foreach (float s in new[] { -1f, 1f })
                    Bar(Batch(_stone, p), At(s * (LiftHalf + 0.35) - 0.35, 0.65), At(s * (LiftHalf + 0.35) + 0.35, 0.65), 1.3f, 0.0, LiftHigh + 0.2);
                Bar(Batch(_stone, p), At(-LiftHalf - 0.9, 0.7), At(LiftHalf + 0.9, 0.7), 1.4f, LiftHigh, LiftHigh + 1.9);
                Bar(Batch(_brass, p), At(-LiftHalf - 1.0, 0.75), At(LiftHalf + 1.0, 0.75), 1.55f, LiftHigh + 1.9, LiftHigh + 2.1);
                Bar(Batch(glow, p), At(-LiftHalf, 0.16), At(LiftHalf, 0.16), 0.06f, 0.05, LiftHigh);
                var face = U(n) - U(Vec2.Zero);
                for (int q = 0; q < 10; q++)
                {
                    Vector3 Fan(double a, double r) => U(At(Math.Cos(a) * r, 1.42), LiftHigh + 0.45 + Math.Sin(a) * r);
                    double a0 = Math.PI * q / 10, a1 = Math.PI * (q + 1) / 10;
                    Batch(q % 2 == 0 ? _brass : wood, p).Tri(Fan(0, 0), Fan(a0, 1.15), Fan(a1, 1.15), face);
                }
                Transform Leaf(string name, Vector3 mid, Vector3 size, C c, Vector3 at)
                {
                    var m = new ToyMesh().Box(mid, size, c);
                    if (name == "lift door")
                        for (int q = 0; q < 3; q++)
                            m.Box(mid + new Vector3(0, -1.2f + 1.2f * q, 0.06f), new Vector3(size.x * 0.62f, 0.85f, 0.05f), C.Rust);
                    var t = m.Put(Root, name, false)!;
                    t.localPosition = at;
                    t.localRotation = Along(n);
                    return t;
                }
                var half = new Vector3(LiftHalf, LiftHigh, 0.1f);
                var l = Leaf("lift door", new Vector3(0, LiftHigh * 0.5f, 0), half, C.Gold, U(At(0, 0.85)));
                var r = Leaf("lift door", new Vector3(0, LiftHigh * 0.5f, 0), half, C.Gold, U(At(0, 0.85)));
                var hand = Leaf("lift hand", new Vector3(0, 0.45f, 0), new Vector3(0.09f, 0.95f, 0.05f), C.Red, U(At(0, 1.47), LiftHigh + 0.45));
                _lifts.Add((l, r, hand, 2.7f * k));
                // someone in it, bags and all
                Extra(At(-0.45, 0.45), 0.05, n, 400 + k * 5, k % 2 == 0);
            }
            CityLight(V(82, f.End.Y - 5.0), 5.5, Col(1.0, 0.8, 0.5), 18.0, 26.0);

            // reception: pigeonholes with keys, four clocks, three clerks
            var back = Desk + V(0, -3.4);
            Bar(Batch(wood, back), back - V(8.5, 0), back + V(8.5, 0), 0.5f, 0.0, 5.2);
            Bar(Batch(_brass, back), back - V(8.8, 0), back + V(8.8, 0), 0.8f, 5.2, 5.5);
            var keys = new ToyMesh();
            for (int i = 0; i < 26; i++)
                for (int j = 0; j < 5; j++)
                {
                    float x = -7.8f + 0.624f * i, y = 1.75f + 0.44f * j;
                    keys.Box(new Vector3(x, y, 0.27f), new Vector3(0.52f, 0.34f, 0.04f), C.Black);
                    if (RockMesh.Hash(i, j, 8921) < 0.6f)
                        keys.Box(new Vector3(x, y - 0.02f, 0.31f), new Vector3(0.1f, 0.2f, 0.04f), RockMesh.Hash(i, j, 8922) < 0.7f ? C.Gold : C.Red);
                }
            for (int i = 0; i < 4; i++)
            {
                var at = new Vector3(-5.4f + 3.6f * i, 4.55f, 0.27f);
                keys.Rod(at, at + Vector3.forward * 0.08f, 0.46f, C.Gold, 20).Rod(at, at + Vector3.forward * 0.11f, 0.39f, C.Cream, 20);
                foreach (var (len, w) in new[] { (0.3f, 0.04f), (0.2f, 0.06f) })
                {
                    var turn = Quaternion.Euler(0, 0, 360f * RockMesh.Hash(i, (int)(len * 100), 8923));
                    keys.Box(at + turn * new Vector3(0, len * 0.5f, 0) + Vector3.forward * 0.13f, new Vector3(w, len, 0.02f), C.Black, turn);
                }
            }
            var rack = keys.Put(Root, "keys", false)!;
            rack.localPosition = U(back);
            rack.localRotation = Along(V(0, 1));
            for (int k = 0; k < 3; k++)
                Extra(Desk + V(-6.0 + 6.0 * k, -1.9), 0.25, V(0, 1), 430 + k, k == 1);
            // the queue, and it isn't moving
            for (int k = 0; k < 7; k++)
                Extra(Desk + V(-5.4 + 0.5 * (k % 2) + 1.7 * k, 2.4 + 0.5 * (k % 3)), 0.03, V(0.15 * (k % 3 - 1), -1), 440 + k, k == 3);
            var ropes = new ToyMesh();
            for (int k = 0; k < 7; k++)
            {
                var a = new Vector3(-7.5f + 2.5f * k, 0, 0);
                ropes.Rod(a, a + Vector3.up * 1.0f, 0.05f, C.Gold).Ball(a + Vector3.up * 1.05f, 0.1f, C.Gold).Rod(a, a + Vector3.up * 0.06f, 0.24f, C.Gold, 12);
                if (k < 6)
                    for (int q = 0; q < 6; q++)
                    {
                        Vector3 R(int i) => a + new Vector3(2.5f * i / 6f, 0.92f - 0.32f * Mathf.Sin(Mathf.PI * i / 6f), 0);
                        ropes.Rod(R(q), R(q + 1), 0.045f, C.Wine, 6);
                    }
            }
            ropes.Put(Root, "ropes", false)!.localPosition = U(Desk + V(0, 5.2), 0.03);

            // the lounge on the lifts' side: rugs, sofas, lamps, people sunk in them
            int who = 460;
            foreach (var c in new[] { V(66, -66), V(80, -65), V(96, -66) })
            {
                Stripe(Batch(_cloth_(), c), c - V(3.6, 0), c + V(3.6, 0), 5.6f, 0.045, 0f);
                foreach (float e in new[] { -2.65f, 2.65f })
                    Stripe(Batch(_brass, c), c - V(3.4, 0), c + V(3.4, 0), 0.12f, 0.05, e);
                foreach (float s in new[] { -1f, 1f })
                {
                    var m = new ToyMesh();
                    var cloth = s < 0 ? C.Teal : C.Wine;
                    m.Box(new Vector3(0, 0.38f, 0), new Vector3(3.0f, 0.42f, 1.0f), cloth).Box(new Vector3(0, 0.82f, -0.48f), new Vector3(3.0f, 0.9f, 0.28f), cloth);
                    foreach (float x in new[] { -1.5f, 1.5f })
                        m.Rod(new Vector3(x, 0.68f, -0.5f), new Vector3(x, 0.68f, 0.55f), 0.2f, cloth, 12).Box(new Vector3(x, 0.32f, 0), new Vector3(0.3f, 0.5f, 1.0f), cloth);
                    foreach (float x in new[] { -0.7f, 0.7f })
                        m.Box(new Vector3(x, 0.64f, 0.04f), new Vector3(1.3f, 0.14f, 0.86f), C.Cream);
                    var sofa = m.Put(Root, "sofa")!;
                    sofa.localPosition = U(c + V(0, s * 1.9), 0.04);
                    sofa.localRotation = Along(V(0, -s));
                    // (standing behind it, elbows on its back: nobody here can sit)
                    Extra(c + V(-0.6 * s, s * 3.05), 0.03, V(0.1, -s), who++, false);
                }
                var table = new ToyMesh().Rod(Vector3.zero, new Vector3(0, 0.42f, 0), 0.12f, C.Gold).Rod(new Vector3(0, 0.42f, 0), new Vector3(0, 0.5f, 0), 0.7f, C.Brown, 18)
                    .Lathe(new Vector3(2.6f, 0, 0), C.Gold, new[] { (0f, 0f), (0.28f, 0f), (0.05f, 0.08f), (0.05f, 1.6f) }, 10).Lathe(new Vector3(2.6f, 1.5f, 0), C.Lamp, new[] { (0.42f, 0f), (0.24f, 0.5f), (0f, 0.5f) }, 14)
                    .Lathe(new Vector3(0.2f, 0.5f, 0.1f), C.Glass, new[] { (0f, 0f), (0.09f, 0f), (0.02f, 0.05f), (0.02f, 0.16f), (0.12f, 0.28f) }, 8).Box(new Vector3(-0.2f, 0.52f, -0.1f), new Vector3(0.4f, 0.03f, 0.3f), C.White, Quaternion.Euler(0, 25, 0));
                table.Put(Root, "low table")!.localPosition = U(c, 0.04);
            }

            // brass trolleys piled up, each with someone pushing
            var bags = new[] { C.Brown, C.Wine, C.Teal, C.Tan, C.Navy, C.Red };
            int t0 = 0;
            foreach (var (p, d) in new[] { (V(70, -72), V(1, 0.2)), (V(91, -71), V(-1, 0.3)), (V(69, -100), V(1, -0.2)), (V(95, -101), V(-1, 0.1)) })
            {
                var m = new ToyMesh().Box(new Vector3(0, 0.3f, 0), new Vector3(1.0f, 0.1f, 1.9f), C.Wine);
                foreach (float x in new[] { -0.45f, 0.45f })
                {
                    foreach (float z in new[] { -0.9f, 0.9f })
                        m.Rod(new Vector3(x, 0.3f, z), new Vector3(x, 1.75f, z), 0.04f, C.Gold).Rod(new Vector3(x - 0.05f, 0.13f, z * 0.8f), new Vector3(x + 0.05f, 0.13f, z * 0.8f), 0.13f, C.Black, 10);
                    m.Rod(new Vector3(x, 1.75f, -0.9f), new Vector3(x, 1.75f, 0.9f), 0.04f, C.Gold);
                }
                foreach (float z in new[] { -0.9f, 0.9f })
                    m.Rod(new Vector3(-0.45f, 1.75f, z), new Vector3(0.45f, 1.75f, z), 0.04f, C.Gold);
                for (int k = 0; k < 7; k++)
                    m.Box(new Vector3((k % 2 - 0.5f) * 0.36f, 0.53f + 0.36f * (k / 3), -0.6f + 0.58f * (k % 3)), new Vector3(0.62f, 0.33f, 0.5f), bags[(k + t0) % 6], Quaternion.Euler(0, 16f * (RockMesh.Hash(k, t0, 8924) - 0.5f), 0));
                var trolley = m.Put(Root, "trolley")!;
                trolley.localPosition = U(p, 0.03);
                trolley.localRotation = Along(d);
                Extra(p - Vec2.Normalize(d) * 1.45f, 0.03, d, 480 + t0++, false);
            }
            FlushBlocks("lobby things");
        }

        /// <summary>Each lift in its round of 13 s: its hand swings over as it comes, the doors open, wait, and shut.</summary>
        void LobbyFrame(float now)
        {
            foreach (var (l, r, hand, ph) in _lifts)
            {
                float c = Mathf.Repeat(now + ph, 13f);
                float open = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(6f, 7f, c)) * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(11f, 12f, c));
                float off = LiftHalf * (0.5f + 0.93f * open);
                var x = l.localRotation * Vector3.right;
                var mid = (l.localPosition + r.localPosition) * 0.5f;
                l.localPosition = mid - x * off;
                r.localPosition = mid + x * off;
                hand.localRotation = l.localRotation * Quaternion.Euler(0, 0, Mathf.Lerp(-82f, 82f, Mathf.SmoothStep(0f, 1f, c < 6f ? c / 6f : 1f - Mathf.InverseLerp(12f, 13f, c))));
            }
        }
    }
}
