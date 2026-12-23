using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using R = SmuckoDome.Core.Casino.RouletteRules;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// The roulette wheel and its betting table (2026-12-23). The wheel is two things now: a walnut bowl that stands still, with the track the ball
    /// runs on, and a rotor that turns in it (numbers, brass-walled pockets, cone and turret). Where a pocket is and where the ball runs come from
    /// RouletteTable.WheelFrame as before: pocket k at angle TAU * k / N, its middle 0.78 of the radius out, the ball's track at 0.92. The
    /// stacks everybody has bet lie on the felt's squares.
    /// </summary>
    public sealed partial class RouletteTable
    {
        const float BallR = 0.085f;
        readonly Dictionary<string, (Transform T, string Shown)> _stacksOn = new Dictionary<string, (Transform, string)>();

        /// <summary>The bowl (still) round the origin of the wheel.</summary>
        static void BowlLook(Transform root, Vec3 at)
        {
            float wr = CasinoRoom.WheelR;
            var b = new KitBuilder(root, at, default, "roulette bowl");
            b.Turn(CasinoKit.Walnut, new[] { new Vector2(wr + 0.02f, 0f), new Vector2(wr + 0.06f, 0.05f), new Vector2(wr + 0.03f, 0.14f), new Vector2(wr + 0.05f, 0.26f), new Vector2(wr + 0.08f, 0.33f), new Vector2(wr + 0.055f, 0.375f),
                new Vector2(wr + 0.01f, 0.385f), new Vector2(wr - 0.035f, 0.365f), new Vector2(wr - 0.06f, 0.31f) }, default, default, 96);
            // the track: a polished slope down to the rotor's edge, passing under the ball
            b.Turn(CasinoKit.Mahogany, new[] { new Vector2(wr - 0.06f, 0.31f), new Vector2(wr * 0.92f + 0.05f, 0.276f), new Vector2(wr * 0.92f, 0.264f), new Vector2(wr * 0.92f - 0.06f, 0.260f), new Vector2(1.745f, 0.256f), new Vector2(1.742f, 0.10f) }, default, default, 96);
            b.Bar(CasinoKit.Brass, KitBuilder.Circle(new Vec3(0, 0.312f, 0), wr - 0.058f, 96), 0.016f, 0.016f, true, 8);
            b.Bar(CasinoKit.Brass, KitBuilder.Circle(new Vec3(0, 0.257f, 0), 1.752f, 96), 0.018f, 0.012f, true, 8);
            b.Bar(CasinoKit.Brass, KitBuilder.Circle(new Vec3(0, 0.05f, 0), wr + 0.062f, 96), 0.026f, 0.026f, true, 8);
            b.Done();
        }

        /// <summary>What turns: everything inside the track. Under the wheel's own root.</summary>
        static void RotorLook(Transform w)
        {
            int nn = R.Order.Length;
            float wr = CasinoRoom.WheelR, mid = wr * 0.78f;
            const float rOut = 1.735f, rIn = 1.36f, rNum = 1.08f, floor = 0.262f;   // (floor: so that the ball's middle comes to rest where WheelFrame puts it)
            var b = new KitBuilder(w, default, default, "rotor");
            var red = CasinoKit.Lacquer(new Rgba(0.60f, 0.035f, 0.045f));
            var black = CasinoKit.Lacquer(new Rgba(0.03f, 0.03f, 0.036f));
            var green = CasinoKit.Lacquer(new Rgba(0.02f, 0.36f, 0.16f));
            for (int k = 0; k < nn; k++)
            {
                int n = R.Order[k];
                var mat = n == 0 ? green : R.IsRed(n) ? red : black;
                float half = Mathf.PI / nn, a = Mathf.PI * 2f * k / nn;
                // a wedge's outline seen from above: x out, y round; Board makes it a slab lying down
                List<Vector2> Wedge(float r0, float r1)
                {
                    var o = new List<Vector2>();
                    for (int i = 0; i <= 4; i++) { float t = -half + half * 2f * i / 4f; o.Add(new Vector2(Mathf.Cos(t) * r1, Mathf.Sin(t) * r1)); }
                    for (int i = 4; i >= 0; i--) { float t = -half + half * 2f * i / 4f; o.Add(new Vector2(Mathf.Cos(t) * r0, Mathf.Sin(t) * r0)); }
                    return o;
                }
                float deg = -a * Mathf.Rad2Deg;
                b.At(default, new Vec3(0, deg, 0));
                b.Board(mat, Wedge(rIn, rOut), 0.02f, new Vec3(0, floor - 0.010f, 0), new Vec3(-90, 0, 0));
                b.Board(mat, Wedge(rNum, rIn), 0.03f, new Vec3(0, floor + 0.045f, 0), new Vec3(-90, 0, 0));   // (the number's field, a step up)
                // the brass wall between this pocket and the next
                float ad = half;
                b.At(default, new Vec3(0, deg - ad * Mathf.Rad2Deg, 0));
                b.Box(CasinoKit.Brass, new Vec3(rOut - rIn - 0.01f, 0.085f, 0.020f), new Vec3((rOut + rIn) * 0.5f, floor + 0.030f, 0), 0.008f);
                b.Box(CasinoKit.Brass, new Vec3(rIn - rNum, 0.008f, 0.012f), new Vec3((rIn + rNum) * 0.5f, floor + 0.061f, 0), 0.003f);
            }
            b.At();
            b.Turn(CasinoKit.Brass, new[] { new Vector2(rOut, floor - 0.03f), new Vector2(rOut + 0.004f, floor + 0.01f), new Vector2(rOut - 0.006f, floor + 0.026f), new Vector2(rOut - 0.018f, floor + 0.01f) }, default, default, 96);
            b.Bar(CasinoKit.Brass, KitBuilder.Circle(new Vec3(0, floor + 0.062f, 0), rIn, 96), 0.022f, 0.016f, true, 8);
            b.Bar(CasinoKit.Brass, KitBuilder.Circle(new Vec3(0, floor + 0.062f, 0), rNum, 80), 0.022f, 0.016f, true, 8);
            // the cone, inlaid, and the turret with its four arms
            b.Turn(CasinoKit.Walnut, new[] { new Vector2(rNum, floor + 0.055f), new Vector2(0.80f, floor + 0.115f), new Vector2(0.45f, floor + 0.19f), new Vector2(0.26f, floor + 0.235f) }, default, default, 80);
            b.Bar(CasinoKit.Brass, KitBuilder.Circle(new Vec3(0, floor + 0.118f, 0), 0.80f, 72), 0.014f, 0.010f, true, 6);
            for (int i = 0; i < 8; i++)
            {
                b.At(default, new Vec3(0, i * 45f, 0));
                b.Box(CasinoKit.Brass, new Vec3(0.46f, 0.008f, 0.014f), new Vec3(0.55f, floor + 0.172f, 0), 0.003f, new Vec3(0, 0, -12.2f));
            }
            b.At();
            b.Turn(CasinoKit.Brass, new[] { new Vector2(0.28f, floor + 0.225f), new Vector2(0.285f, floor + 0.25f), new Vector2(0.19f, floor + 0.275f), new Vector2(0.105f, floor + 0.33f), new Vector2(0.085f, floor + 0.40f), new Vector2(0.125f, floor + 0.45f),
                new Vector2(0.135f, floor + 0.49f), new Vector2(0.09f, floor + 0.53f), new Vector2(0.055f, floor + 0.56f), new Vector2(0.075f, floor + 0.60f), new Vector2(0.05f, floor + 0.645f), new Vector2(0, floor + 0.66f) }, default, default, 40);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f;
                var d = new Vec3(Mathf.Cos(a), 0, Mathf.Sin(a));
                b.Bar(CasinoKit.Brass, new[] { new Vec3(0, floor + 0.47f, 0) + d * 0.10f, new Vec3(0, floor + 0.475f, 0) + d * 0.30f }, 0.030f, 0.030f, false, 10);
                b.Ball(CasinoKit.Brass, 0.036f, new Vec3(0, floor + 0.475f, 0) + d * 0.32f, 1f, 16);
            }
            b.Done();
            for (int k = 0; k < nn; k++)
            {
                double a = Math.PI * 2 * k / nn;
                var dir = new Vec3((float)Math.Cos(a), 0, (float)Math.Sin(a));
                var l = Bld.LabelText(w, R.Order[k].ToString(System.Globalization.CultureInfo.InvariantCulture), dir * ((rIn + rNum) * 0.5f) + new Vec3(0, floor + 0.064f, 0), 48, new Rgba(0.95f, 0.88f, 0.70f), false, 0.0046);
                if (l != null)
                    l.transform.localRotation = Bld.EulerDeg(new Vec3(-90f, -(float)(a * 180.0 / Math.PI) + 90f, 0));
            }
        }

        /// <summary>Everybody's bets as chips on the squares they lie on, each player's in their own colour.</summary>
        void StacksLook()
        {
            var sum = new Dictionary<string, SortedDictionary<int, long>>();
            foreach (var r in BetRows)
            {
                if (!sum.TryGetValue(r.Sq, out var by))
                    sum[r.Sq] = by = new SortedDictionary<int, long>();
                by[r.Pid] = (by.TryGetValue(r.Pid, out var x) ? x : 0) + r.Amt;
            }
            foreach (var sq in new List<string>(_stacksOn.Keys))
                if (!sum.ContainsKey(sq))
                {
                    UnityEngine.Object.Destroy(_stacksOn[sq].T.gameObject);
                    _stacksOn.Remove(sq);
                }
            foreach (var kv in sum)
            {
                string want = "";
                foreach (var p in kv.Value)
                    want += p.Key + ":" + p.Value + " ";
                if (_stacksOn.TryGetValue(kv.Key, out var on) && on.Shown == want)
                    continue;
                if (on.T != null)
                    UnityEngine.Object.Destroy(on.T.gameObject);
                var g = new GameObject("stacks " + kv.Key).transform;
                g.SetParent(Root, false);
                var rc = SquareRect(kv.Key);
                g.localPosition = (SquarePos(kv.Key) + new Vec3(0, 0.023f, -rc.H * 0.18f)).ToUnity();
                int i = 0, many = kv.Value.Count;
                float step = Mathf.Min(0.36f, (rc.W - 0.10f) / Mathf.Max(1, many)), r = Mathf.Min(0.052f, step / 6.8f);   // (three stacks abreast each)
                foreach (var p in kv.Value)   // (one pile a player, side by side)
                {
                    var q = new GameObject("pile").transform;
                    q.SetParent(g, false);
                    q.localPosition = new Vector3((i++ - (many - 1) * 0.5f) * step, 0, 0);
                    CasinoKit.Pile(q, p.Value, r, 14, ColourOf(p.Key));
                }
                _stacksOn[kv.Key] = (g, want);
            }
        }

        void TableLook(Vec3 tc, System.Numerics.Vector2 rs)
        {
            var b = new KitBuilder(Root, tc, default, "roulette table");
            var pts = new List<Vec3>();
            foreach (var p in KitBuilder.Rounded(new[] { new Vector2(-rs.X * 0.5f - 0.05f, -rs.Y * 0.5f - 0.05f), new Vector2(rs.X * 0.5f + 0.05f, -rs.Y * 0.5f - 0.05f), new Vector2(rs.X * 0.5f + 0.05f, rs.Y * 0.5f + 0.02f),
                new Vector2(-rs.X * 0.5f - 0.05f, rs.Y * 0.5f + 0.02f) }, 0.22f, 8))
                pts.Add(new Vec3(p.x, Top + 0.022f, p.y));
            b.Rail(pts, 0.11f, CasinoKit.Leather(new Rgba(0.24f, 0.065f, 0.04f)), true, 0.07f);
            b.Box(CasinoKit.Felt(CasinoKit.FeltGreen), new Vec3(rs.X + 0.02f, 0.02f, rs.Y + 0.02f), new Vec3(0, Top + 0.004f, 0), 0.004f);
            b.Done();
        }

        /// <summary>One square of the layout: coloured cloth with a fine brass edge.</summary>
        void SquareLook(string sq, Rgba col, Vec3 size, Vec3 at)
        {
            var cloth = col.R > 0.5f ? new Rgba(0.36f, 0.022f, 0.032f) : col.G > 0.45f ? new Rgba(0.025f, 0.30f, 0.12f) : col.G < 0.2f ? new Rgba(0.035f, 0.035f, 0.042f) : new Rgba(0.028f, 0.20f, 0.115f);
            var b = new KitBuilder(Root, at, default, "square " + sq);
            b.Box(CasinoKit.Brass, new Vec3(size.X + 0.008f, size.Y - 0.002f, size.Z + 0.008f), default, 0.002f);
            b.Box(CasinoKit.Felt(cloth), size, default, 0.003f);
            b.Done();
        }

        void ConsoleLook(Vec3 cc)
        {
            var b = new KitBuilder(Root, new Vec3(cc.X, L.C.Y, cc.Z), new Vec3(0, -90, 0), "roulette desk");
            b.Pedestal(new Vec3(0.26f, 0.80f, ConW - 0.10f), default, CasinoKit.Lacquer(CasinoKit.BottleGreen));
            b.Done();
            new KitBuilder(Root).Desk(cc, DeskN(), DeskD(), ConW, ConD).Done();
        }
    }
}
