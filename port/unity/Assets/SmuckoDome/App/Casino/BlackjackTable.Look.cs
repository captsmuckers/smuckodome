using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// The blackjack table's look beyond its model (2026-12-23): each place's desk on a slim leg, the dealer's shoe, discard rack and chip tray
    /// (nobody stands behind them: the house deals), and every bet lying in its circle as chips.
    /// </summary>
    public sealed partial class BlackjackTable
    {
        readonly (Transform? T, long Shown)[] _stakes = new (Transform?, long)[BjSeats.Seats];

        /// <summary>The half-moon: half an oval, MoonA to each side and MoonD deep from its straight edge at z = MoonEdge.</summary>
        const float MoonEdge = -0.96f, MoonA = 1.74f, MoonD = 2.30f;

        /// <summary>How far the felt's edge is from the table's middle in a direction.</summary>
        static float EdgeR(Vec3 o)
        {
            float p = o.X * o.X / (MoonA * MoonA) + o.Z * o.Z / (MoonD * MoonD), q = -2f * o.Z * MoonEdge / (MoonD * MoonD), w = MoonEdge * MoonEdge / (MoonD * MoonD) - 1f;
            return (-q + Mathf.Sqrt(q * q - 4f * p * w)) / (2f * p);
        }

        /// <summary>Place i's hand on this table: on the felt, its near edge just inside the rail (every corner of up to six cards, at every place: worked out on the oval; nothing stands over it, and my desk doesn't hide it
        /// from my seat). Two cards lie as always; a longer hand lies closer together, every rank and suit still showing.</summary>
        static Pose HandOnFelt(int i, int k, int n, Vec3 dir)
        {
            var x = Vec3.Normalize(Vec3.Cross(Vec3.UnitY, -dir));
            float step = Math.Min((float)Step, Math.Max(0.064f, 0.23f / Math.Max(1, n - 1)));
            var p = L.At(BjSeats.Bj) - dir * (Math.Min(1.32f, EdgeR(-dir) - 0.052f) - Card.H * 0.5f) + new Vec3(0, (float)BjSeats.Top + 0.002f + 0.003f * k, 0) + x * ((k - (n - 1) * 0.5f) * step);
            return Flat(p, dir);
        }

        /// <summary>Where hand i's total is printed: on the felt in front of its stake (it lay out of sight behind the desks).</summary>
        static Vec3 TotalAt(int i)
        {
            if (i >= BjSeats.Seats)
                return BjSeats.TotalPos(i);
            var o = BjSeats.Spot(i) - L.At(BjSeats.Bj);
            return L.At(BjSeats.Bj) + Vec3.Normalize(new Vec3(o.X, 0, o.Z)) * 0.585f + new Vec3(0, (float)BjSeats.Top + 0.004f, 0);
        }

        void DeskLook(BjConFrame f)
        {
            if (!Bld.Draws)
                return;
            var b = new KitBuilder(Root, default, default, "blackjack desk");
            b.Desk(f.C, f.N, f.D, 0.7f, 0.33f, thick: 0.04f);
            float far = Vec3.Distance(new Vec3(f.C.X, 0, f.C.Z), new Vec3(L.At(BjSeats.Bj).X, 0, L.At(BjSeats.Bj).Z));
            b.Arms(f.C - f.Out * (far - EdgeR(f.Out) - 0.048f) + new Vec3(0, (float)BjSeats.Top - 0.075f - 1.0f, 0), f.C - f.N * 0.043f - f.D * 0.03f, f.Out, f.Right, 0.40f);   // (f.C is 1 m up)
            b.Done();
        }

        void BuildLook()
        {
            if (!Bld.Draws)
                return;
            float top = (float)BjSeats.Top;
            var c = L.At(BjSeats.Bj) + new Vec3(0, top, 0);
            HalfMoon(L.At(BjSeats.Bj));
            // the shoe: a sloped lacquer box with a brass mouth, a deck showing in it
            var b = new KitBuilder(Root, c + new Vec3(0.92f, 0.002f, -0.66f), new Vec3(0, -20, 0), "shoe");
            var side = KitBuilder.Rounded(new[] { new Vector2(-0.20f, 0.0f), new Vector2(0.17f, 0.0f), new Vector2(0.17f, 0.055f), new Vector2(-0.12f, 0.20f), new Vector2(-0.20f, 0.20f) }, 0.02f);
            foreach (float s in new[] { -1f, 1f })
                b.Board(CasinoKit.Lacquer(CasinoKit.Ink), side, 0.014f, new Vec3(s * 0.125f, 0, 0), new Vec3(0, 90, 0));
            b.Box(CasinoKit.Lacquer(CasinoKit.Ink), new Vec3(0.24f, 0.012f, 0.36f), new Vec3(0, 0.008f, 0.012f), 0.003f);
            b.Box(CasinoKit.Lacquer(CasinoKit.Ink), new Vec3(0.24f, 0.18f, 0.012f), new Vec3(0, 0.10f, 0.194f), 0.003f);
            b.Box(CasinoKit.Lacquer(CasinoKit.Ivory), new Vec3(0.222f, 0.022f, 0.30f), new Vec3(0, 0.095f, -0.005f), 0.004f, new Vec3(26.5f, 0, 0));   // (the cards' edges)
            b.Box(CasinoKit.Brass, new Vec3(0.262f, 0.016f, 0.02f), new Vec3(0, 0.052f, -0.168f), 0.005f);
            b.Done();
            // the discard rack: clear sides on a dark foot
            b = new KitBuilder(Root, c + new Vec3(-0.92f, 0.002f, -0.66f), new Vec3(0, 20, 0), "discards");
            b.Box(CasinoKit.Lacquer(CasinoKit.Ink), new Vec3(0.27f, 0.016f, 0.37f), new Vec3(0, 0.008f, 0), 0.005f);
            b.Box(CasinoKit.Glass, new Vec3(0.006f, 0.16f, 0.35f), new Vec3(-0.128f, 0.095f, 0), 0.002f);
            b.Box(CasinoKit.Glass, new Vec3(0.006f, 0.16f, 0.35f), new Vec3(0.128f, 0.095f, 0), 0.002f);
            b.Box(CasinoKit.Glass, new Vec3(0.25f, 0.16f, 0.006f), new Vec3(0, 0.095f, -0.172f), 0.002f);
            b.Box(CasinoKit.Brass, new Vec3(0.27f, 0.01f, 0.012f), new Vec3(0, 0.178f, -0.172f), 0.004f);
            b.Done();
            // the house's tray at the straight edge, full
            b = new KitBuilder(Root, c + new Vec3(0, 0, -0.905f), default, "tray");
            b.Box(CasinoKit.Walnut, new Vec3(0.94f, 0.024f, 0.088f), new Vec3(0, 0.010f, 0), 0.008f);
            b.Box(CasinoKit.Brass, new Vec3(0.96f, 0.010f, 0.102f), new Vec3(0, 0.003f, 0), 0.004f);
            b.Done();
            if (b.Go != null)
                for (int i = 0; i < 14; i++)
                {
                    var p = new GameObject("house chips").transform;
                    p.SetParent(b.Go.transform, false);
                    p.localPosition = new Vector3(-0.41f + i * 0.063f, 0.022f, 0);
                    var v = CasinoKit.Chips[new[] { 0, 1, 1, 2, 2, 2, 3, 3, 3, 3, 4, 4, 4, 4 }[i]].V;
                    CasinoKit.Pile(p, v * (4 + i * 5 % 7), 0.027f);
                    foreach (Transform q in p)
                        q.localPosition = Vector3.zero;
                }
            for (int i = 0; i < BjSeats.Seats; i++)
            {
                var g = new GameObject("stake " + i).transform;
                g.SetParent(Root, false);
                g.localPosition = StakePos(i).ToUnity();
                var o = BjSeats.Spot(i) - L.At(BjSeats.Bj);
                g.localRotation = Quaternion.LookRotation(new Vec3(-o.X, 0, -o.Z).ToUnity(), Vector3.up);
                _stakes[i] = (g, 0);
            }
        }

        /// <summary>The half-moon: its straight edge just behind the dealer's cards, its curve inside the desks; felt with a brass arc and a ring for
        /// every stake, a leather rail round the curve, two pillars.</summary>
        void HalfMoon(Vec3 at)
        {
            const float edge = MoonEdge, a = MoonA, d = MoonD;
            float top = (float)BjSeats.Top;
            var b = new KitBuilder(Root, at, default, "blackjack table");
            List<Vector2> Moon(float grow)   // (x, -z: Board lies down with its y to the back)
            {
                var o = new List<Vector2>();
                for (int i = 0; i <= 48; i++)
                {
                    float t = Mathf.PI * i / 48f;
                    o.Add(new Vector2(Mathf.Cos(t) * (a + grow), -(edge - grow * 0.4f + Mathf.Sin(t) * (d + grow))));
                }
                return o;
            }
            b.Board(CasinoKit.Walnut, Moon(0.04f), 0.10f, new Vec3(0, top - 0.075f, 0), new Vec3(-90, 0, 0));
            b.Board(CasinoKit.Mahogany, Moon(-0.03f), 0.06f, new Vec3(0, top - 0.15f, 0), new Vec3(-90, 0, 0));
            b.Board(CasinoKit.Felt(CasinoKit.FeltGreen), Moon(0.01f), 0.024f, new Vec3(0, top - 0.0125f, 0), new Vec3(-90, 0, 0));
            List<Vec3> Curve(float grow, float y, float from = 0f, float to = 1f)
            {
                var o = new List<Vec3>();
                for (int i = 0; i <= 56; i++)
                {
                    float t = Mathf.PI * Mathf.Lerp(from, to, i / 56f);
                    o.Add(new Vec3(Mathf.Cos(t) * (a + grow), y, edge + Mathf.Sin(t) * (d + grow)));
                }
                return o;
            }
            b.Rail(Curve(0.045f, top + 0.020f), 0.12f, CasinoKit.Leather(new Rgba(0.24f, 0.065f, 0.04f)), false, 0.072f);
            b.Bar(CasinoKit.Brass, Curve(0.052f, top - 0.075f), 0.014f, 0.022f, false, 8);
            b.Box(CasinoKit.Walnut, new Vec3(a * 2f + 0.20f, 0.12f, 0.05f), new Vec3(0, top - 0.055f, edge - 0.03f), 0.014f);
            b.Bar(CasinoKit.Brass, new[] { new Vec3(-a - 0.08f, top + 0.006f, edge - 0.03f), new Vec3(a + 0.08f, top + 0.006f, edge - 0.03f) }, 0.020f, 0.012f, false, 8);
            b.Bar(CasinoKit.Brass, Curve(-0.34f, top + 0.0005f, 0.10f, 0.90f), 0.010f, 0.003f, false, 6);
            for (int i = 0; i < BjSeats.Seats; i++)
                b.Bar(CasinoKit.Brass, KitBuilder.Circle(StakePos(i) - at + new Vec3(0, -0.0015f, 0), 0.105f, 40), 0.008f, 0.003f, true, 6);
            foreach (float s in new[] { -1f, 1f })
            {
                var p = new Vec3(s * 0.72f, 0, -0.22f);
                b.Turn(CasinoKit.OldBrass, new[] { new Vector2(0.33f, 0f), new Vector2(0.33f, 0.03f), new Vector2(0.29f, 0.055f), new Vector2(0, 0.055f) }, p, default, 36);
                b.Turn(CasinoKit.Mahogany, new[] { new Vector2(0.28f, 0.05f), new Vector2(0.28f, 0.09f), new Vector2(0.18f, 0.14f), new Vector2(0.125f, 0.22f), new Vector2(0.115f, 0.30f), new Vector2(0.17f, 0.42f),
                    new Vector2(0.18f, 0.50f), new Vector2(0.14f, 0.59f), new Vector2(0.11f, 0.63f), new Vector2(0.16f, 0.67f), new Vector2(0.30f, top - 0.17f) }, p, default, 36);
            }
            b.Bar(CasinoKit.Mahogany, new[] { new Vec3(-0.62f, 0.30f, -0.22f), new Vec3(0.62f, 0.30f, -0.22f) }, 0.05f, 0.07f);
            b.Done();
        }

        /// <summary>Where place i's stake lies: between its cards and the middle.</summary>
        static Vec3 StakePos(int i)
        {
            var o = BjSeats.Spot(i);
            var to = L.At(BjSeats.Bj) + new Vec3(0, (float)BjSeats.Top, 0) - o;
            return o + Vec3.Normalize(new Vec3(to.X, 0, to.Z)) * 0.255f + new Vec3(0, 0.002f, 0);
        }

        void StakesLook()
        {
            for (int i = 0; i < _stakes.Length; i++)
            {
                var (t, was) = _stakes[i];
                long bet = Row(i).Bet;
                if (t == null || was == bet)
                    continue;
                CasinoKit.Pile(t, bet, 0.036f, 14, ColourOf((int)Row(i).Pid));
                _stakes[i] = (t, bet);
            }
        }
    }
}
