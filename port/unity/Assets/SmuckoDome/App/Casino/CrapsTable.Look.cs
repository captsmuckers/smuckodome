using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// The craps tub's look (2026-12-23): walnut sides with a padded lip, felt inside, a back wall of rubber diamonds, the lettering inside the
    /// lines, a brass-ringed puck, round-edged dice (the pips where the physics has them), the table's stakes stacked on the rail. The boxes that
    /// stop the dice are CrapsTable.Build's, not drawn any more.
    /// </summary>
    public sealed partial class CrapsTable
    {
        Transform? _passPile, _dontPile;
        long _passShown = -1, _dontShown = -1;
        double _diceT;

        void TubLook()
        {
            if (!Bld.Draws)
                return;
            var c = CasinoRoom.Pit;
            float hx = CasinoRoom.PitSize.X * 0.5f, hz = CasinoRoom.PitSize.Y * 0.5f;
            var b = new KitBuilder(Root, L.At(c), default, "craps tub");
            var ox = CasinoKit.Lacquer(CasinoKit.Oxblood);
            var cloth = CasinoKit.Felt(CasinoKit.FeltGreen);
            var pad = CasinoKit.Leather(new Rgba(0.24f, 0.065f, 0.04f));
            b.Box(cloth, new Vec3(hx * 2f + 0.02f, 0.03f, hz * 2f + 0.02f), new Vec3(0, 0.015f, 0), 0.002f);
            // the long sides and the thrower's end: walnut outside, cloth inside, a pad on the inner edge, a brass foot
            foreach (float s in new[] { -1f, 1f })
            {
                float z = s * (hz + 0.1f);
                b.Box(CasinoKit.Walnut, new Vec3(hx * 2f + 0.42f, 0.47f, 0.20f), new Vec3(0, 0.265f, z), 0.016f);
                b.Box(CasinoKit.OldBrass, new Vec3(hx * 2f + 0.44f, 0.06f, 0.225f), new Vec3(0, 0.03f, z + s * 0.006f), 0.008f);
                b.Box(cloth, new Vec3(hx * 2f, 0.42f, 0.012f), new Vec3(0, 0.24f, s * (hz - 0.001f)), 0.003f);
                b.Bar(pad, new[] { new Vec3(-hx - 0.02f, 0.505f, s * (hz + 0.035f)), new Vec3(hx, 0.505f, s * (hz + 0.035f)) }, 0.085f, 0.065f, false, 14);
                b.Bar(CasinoKit.Brass, new[] { new Vec3(-hx - 0.19f, 0.50f, s * (hz + 0.185f)), new Vec3(hx + 0.19f, 0.50f, s * (hz + 0.185f)) }, 0.022f, 0.022f, false, 10);
                for (int i = 0; i < 6; i++)
                    b.Panel(ox, 0.86f, 0.27f, new Vec3(-hx + 0.5f + i * 1.0f, 0.275f, s * (hz + 0.196f)), new Vec3(0, s > 0 ? 0 : 180, 0));
            }
            b.Box(CasinoKit.Walnut, new Vec3(0.20f, 0.47f, hz * 2f), new Vec3(-hx - 0.1f, 0.265f, 0), 0.016f);
            b.Box(cloth, new Vec3(0.012f, 0.42f, hz * 2f), new Vec3(-hx + 0.001f, 0.24f, 0), 0.003f);
            b.Bar(pad, new[] { new Vec3(-hx - 0.035f, 0.505f, -hz), new Vec3(-hx - 0.035f, 0.505f, hz) }, 0.085f, 0.065f, false, 14);
            foreach (float s in new[] { -1f, 0f, 1f })
                b.Panel(ox, 0.86f, 0.27f, new Vec3(-hx - 0.196f, 0.275f, s * 1.0f), new Vec3(0, -90, 0));
            // the back wall: a tall board, rubber diamonds in rows
            b.Box(CasinoKit.Walnut, new Vec3(0.28f, 1.08f, hz * 2f + 0.42f), new Vec3(hx + 0.16f, 0.55f, 0), 0.03f);
            b.Bar(pad, new[] { new Vec3(hx + 0.13f, 1.10f, -hz - 0.18f), new Vec3(hx + 0.13f, 1.10f, hz + 0.18f) }, 0.30f, 0.09f, false, 16);
            b.Box(CasinoKit.Brass, new Vec3(0.012f, 0.86f, hz * 2f - 0.02f), new Vec3(hx + 0.016f, 0.53f, 0), 0.004f);
            var rubber = CasinoKit.Leather(new Rgba(0.10f, 0.095f, 0.10f));
            b.Box(rubber, new Vec3(0.02f, 0.82f, hz * 2f - 0.06f), new Vec3(hx + 0.012f, 0.53f, 0), 0.004f);
            for (int j = 0; j < 5; j++)
                for (int i = 0; i < 19 - j % 2; i++)
                    b.Turn(rubber, new[] { new Vector2(0.088f, 0f), new Vector2(0.022f, 0.045f), new Vector2(0f, 0.050f) }, new Vec3(hx + 0.004f, 0.20f + j * 0.165f, -1.395f + (i + (j % 2) * 0.5f) * 0.155f), new Vec3(0, 0, 90), 4);
            for (int i = 0; i < 3; i++)
                b.Panel(ox, 0.92f, 0.78f, new Vec3(hx + 0.302f, 0.55f, (i - 1) * 1.08f), new Vec3(0, 90, 0));
            // lines on the cloth: a double border, the pass line's bend at the far end
            void Line(float x0, float z0, float x1, float z1, float w) => b.Box(CasinoKit.Lacquer(CasinoKit.Ivory), new Vec3(Mathf.Abs(x1 - x0) + w, 0.002f, Mathf.Abs(z1 - z0) + w), new Vec3((x0 + x1) * 0.5f, 0.0305f, (z0 + z1) * 0.5f), 0.0005f);
            foreach (var (m, w) in new[] { (0.16f, 0.022f), (0.215f, 0.008f), (0.52f, 0.012f) })
            {
                Line(-hx + m, -hz + m, hx - m, -hz + m, w);
                Line(-hx + m, hz - m, hx - m, hz - m, w);
                Line(-hx + m, -hz + m, -hx + m, hz - m, w);
                Line(hx - m, -hz + m, hx - m, hz - m, w);
            }
            // the dice's stand by the thrower's end: a pedestal with a felt tray
            b.At(new Vec3(-hx - 0.45f, 0, hz - 0.5f));
            b.Pedestal(new Vec3(0.46f, 0.90f, 0.86f), default, ox);
            b.Box(CasinoKit.Walnut, new Vec3(0.52f, 0.05f, 0.92f), new Vec3(0, 0.915f, 0), 0.016f);
            b.Box(cloth, new Vec3(0.44f, 0.012f, 0.84f), new Vec3(0, 0.944f, 0), 0.003f);
            b.Bar(CasinoKit.Brass, new[] { new Vec3(-0.235f, 0.95f, -0.435f), new Vec3(0.235f, 0.95f, -0.435f), new Vec3(0.235f, 0.95f, 0.435f), new Vec3(-0.235f, 0.95f, 0.435f) }, 0.016f, 0.024f, true, 8);
            b.At();
            // the puck
            b.At(new Vec3(1.6f, 0.030f, -hz + 0.6f));
            b.Rod(CasinoKit.Lacquer(CasinoKit.Ink), 0.21f, 0.045f, new Vec3(0, 0.0225f, 0), default, 0.012f, 40);
            b.Bar(CasinoKit.Brass, KitBuilder.Circle(new Vec3(0, 0.043f, 0), 0.185f, 40), 0.012f, 0.008f, true, 6);
            b.At();
            b.Done();
            // the table's stakes, on the rail between the two desks: PASS towards the back wall, DON'T PASS towards the thrower
            foreach (bool pass in new[] { true, false })
            {
                var at = L.At(c) + new Vec3(pass ? 0.28f : -0.28f, 0.502f, -hz - 0.120f);
                var g = new GameObject(pass ? "pass stakes" : "dont stakes").transform;
                g.SetParent(Root, false);
                g.localPosition = at.ToUnity();
                g.localRotation = Quaternion.Euler(0, 180f, 0);
                if (pass) _passPile = g; else _dontPile = g;
                LoungeKit.Letters(Root, at + new Vec3(pass ? 0.33f : -0.36f, 0.002f, 0), Vec3.UnitY, Vec3.UnitZ, 0.038f, new Color(0.93f, 0.87f, 0.72f))?.SetText(pass ? "PASS" : "DON'T PASS");
            }
        }

        void ConsoleLook(Vec3 cc)
        {
            var b = new KitBuilder(Root, new Vec3(cc.X, L.C.Y, cc.Z + 0.02f), new Vec3(0, 90, 0), "craps desk");
            b.Pedestal(new Vec3(0.28f, 0.80f, ConW - 0.10f), default, CasinoKit.Lacquer(CasinoKit.Oxblood));
            b.Done();
            new KitBuilder(Root).Desk(cc, DeskN(), DeskD(), ConW, ConD).Done();
        }

        /// <summary>The stakes on the rail, and round edges on any die that hasn't got them yet (a new one after it was lost).</summary>
        void LookTick(double dt)
        {
            if (_passPile == null || _dontPile == null)
                return;
            var bets = Cs.Get("bets", null) as GdDict<string, object?>;
            long p = bets != null ? I(bets.Get("pass", 0L)) : 0, d = bets != null ? I(bets.Get("dont", 0L)) : 0;
            Stake(_passPile, p, MinePass, ref _passShown);
            Stake(_dontPile, d, MineDont, ref _dontShown);
            _diceT -= dt;
            if (_diceT > 0)
                return;
            _diceT = 0.25;
            foreach (var kv in Casino.Session.Entities)
                if (kv.Value is PropBody pb && pb.Valid && pb.Data.TryGetValue("toy", out var toy) && toy as string == "die" && pb.transform.Find("kit die") == null)
                    DieLook(pb.transform);
        }

        /// <summary>All that lies on a side of the bet: mine in my colour, the others' beside it in the house's (whose they are isn't sent).</summary>
        void Stake(Transform at, long all, long mine, ref long shown)
        {
            long key = all * 1000003L + mine;
            if (key == shown)
                return;
            shown = key;
            for (int k = at.childCount - 1; k >= 0; k--)
                UnityEngine.Object.Destroy(at.GetChild(k).gameObject);
            const float r = 0.040f;
            mine = Math.Min(mine, all);
            foreach (var (n, x, own) in new[] { (mine, 0.14f, true), (all - mine, -0.14f, false) })
            {
                if (n <= 0)
                    continue;
                var g = new GameObject("pile").transform;
                g.SetParent(at, false);
                g.localPosition = new Vector3(x, 0, 0);
                CasinoKit.Pile(g, n, r, 14, own ? ColourOf(MeId) : null);
            }
        }

        static void DieLook(Transform body)
        {
            foreach (var r in body.GetComponentsInChildren<Renderer>())
                r.forceRenderingOff = true;   // (not enabled = false: whoever shows and hides the room's things turns that back on)
            var b = new KitBuilder(body, default, default, "kit die");
            b.Box(CasinoKit.Lacquer(CasinoKit.Ivory), new Vec3(Die, Die, Die), default, 0.035f);
            var ink = CasinoKit.Lacquer(CasinoKit.Ink);
            var one = CasinoKit.Lacquer(new Rgba(0.62f, 0.03f, 0.05f));
            foreach (var (nv, f, u, v) in Faces())
                foreach (var (px, py) in Pips[f])
                {
                    b.On_(nv * (Die * 0.5f) + (u * px + v * py) * (Die * 0.25f), nv, v);
                    b.Ball(f == 1 ? one : ink, f == 1 ? 0.040f : 0.029f, default, 0.12f, 18);
                }
            b.At();
            b.Done();
        }
    }
}
