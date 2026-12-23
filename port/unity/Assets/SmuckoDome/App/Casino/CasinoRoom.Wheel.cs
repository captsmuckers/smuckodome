using System;
using SmuckoDome.Core.Gd;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>The roulette wheel's platform (split from CasinoRoom.cs, 2026-12-23).</summary>
    public static partial class CasinoRoom
    {
        /// <summary>layout.gd:447-452 _roulette: the wheel's raised platform (solid) and its brass edge (roulette.gd: the
        /// wheel, the betting table and its consoles).</summary>
        static void Roulette(Transform m)
        {
            var body = Bld.Cyl(m, PlatformR, PlatformH, C + Wheel + new Vec3(0, PlatformH * 0.5f, 0), Panel);   // (solid; the kit's drum is what's seen)
            if (!Bld.Draws)
                return;
            UnityEngine.Object.Destroy(body.GetComponent<Renderer>());
            const float r = PlatformR, h = PlatformH;
            var b = new KitBuilder(m, C + Wheel, default, "wheel platform");
            b.Turn(CasinoKit.OldBrass, new[] { new Vector2(r + 0.03f, 0f), new Vector2(r + 0.03f, 0.045f), new Vector2(r, 0.055f) }, default, default, 72);
            b.Turn(CasinoKit.Walnut, new[] { new Vector2(r, 0.05f), new Vector2(r, h - 0.10f), new Vector2(r + 0.03f, h - 0.07f), new Vector2(r + 0.045f, h - 0.03f), new Vector2(r + 0.02f, h), new Vector2(r - 0.20f, h) }, default, default, 72);
            b.Turn(CasinoKit.Felt(CasinoKit.FeltRed), new[] { new Vector2(r - 0.20f, h - 0.001f), new Vector2(1.9f, h - 0.001f) }, default, default, 72);
            b.Bar(CasinoKit.Brass, KitBuilder.Circle(new Vec3(0, h, 0), r - 0.20f, 96), 0.016f, 0.010f, true, 6);
            b.Bar(CasinoKit.Brass, KitBuilder.Circle(new Vec3(0, h - 0.035f, 0), r + 0.047f, 96), 0.020f, 0.020f, true, 8);
            for (int i = 0; i < 18; i++)
                b.At(default, new Vec3(0, i * 20f, 0)).Panel(CasinoKit.Lacquer(CasinoKit.Oxblood), 0.72f, h - 0.24f, new Vec3(r - 0.022f, h * 0.5f - 0.015f, 0), new Vec3(0, 90, 0));
            b.Done();
        }
    }
}
