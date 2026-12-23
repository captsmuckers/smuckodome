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
    /// The hold'em table's look (2026-12-23, from the casino kit): a walnut oval on two turned pillars, green felt with a brass inlay for the
    /// betting line, a padded leather rail, a desk on two brass arms at every place. Sizes come from the table's rules (A, B, Top); the
    /// colliders, places and cards are HoldemTable.cs's.
    /// </summary>
    public sealed partial class HoldemTable
    {
        void BuildLook()
        {
            if (!Bld.Draws)
                return;
            var b = new KitBuilder(Root, L.At(PkAt), default, "poker table");
            const float t = Top;
            // the top: an apron with a brass band, the bed under the felt
            b.Oval(CasinoKit.Walnut, new[] { new Vector2(-0.30f, t - 0.19f), new Vector2(0.02f, t - 0.19f), new Vector2(0.065f, t - 0.165f), new Vector2(0.075f, t - 0.13f), new Vector2(0.060f, t - 0.10f),
                new Vector2(0.085f, t - 0.05f), new Vector2(0.105f, t - 0.015f), new Vector2(0.0f, t - 0.004f) }, A, B, default);
            b.Bar(CasinoKit.Brass, KitBuilder.OvalPath(A + 0.076f, B + 0.076f, t - 0.13f), 0.016f, 0.022f, true, 8);
            b.OvalTop(CasinoKit.Felt(CasinoKit.FeltGreen), A + 0.01f, B + 0.01f, new Vec3(0, t, 0));
            // the betting line where it always was (0.42 in from the edge), and a finer one inside it
            b.Oval(CasinoKit.Brass, new[] { new Vector2(-0.413f, t + 0.0015f), new Vector2(-0.431f, t + 0.0015f) }, A, B, default);
            b.Oval(CasinoKit.OldBrass, new[] { new Vector2(-0.452f, t + 0.0015f), new Vector2(-0.458f, t + 0.0015f) }, A, B, default);
            b.Rail(KitBuilder.OvalPath(A + 0.055f, B + 0.055f, t + 0.022f), 0.125f, CasinoKit.Leather(new Rgba(0.24f, 0.065f, 0.04f)), true, 0.075f);
            // two pillars on a plinth
            foreach (float s in new[] { -1f, 1f })
                b.Turn(CasinoKit.Mahogany, new[] { new Vector2(0.27f, 0.10f), new Vector2(0.27f, 0.13f), new Vector2(0.19f, 0.17f), new Vector2(0.13f, 0.23f), new Vector2(0.115f, 0.30f), new Vector2(0.17f, 0.42f),
                    new Vector2(0.18f, 0.50f), new Vector2(0.14f, 0.59f), new Vector2(0.11f, 0.63f), new Vector2(0.16f, 0.67f), new Vector2(0.30f, t - 0.19f) }, new Vec3(0, 0, s * 0.62f), default, 36);
            foreach (float s in new[] { -1f, 1f })
                b.Turn(CasinoKit.Brass, new[] { new Vector2(0.178f, 0.445f), new Vector2(0.190f, 0.460f), new Vector2(0.178f, 0.478f) }, new Vec3(0, 0, s * 0.62f), default, 32);
            b.Box(CasinoKit.Walnut, new Vec3(0.52f, 0.075f, 1.86f), new Vec3(0, 0.068f, 0), 0.03f);
            b.Box(CasinoKit.OldBrass, new Vec3(0.56f, 0.032f, 1.90f), new Vec3(0, 0.016f, 0), 0.012f);
            b.Bar(CasinoKit.Mahogany, new[] { new Vec3(0, 0.30f, -0.52f), new Vec3(0, 0.30f, 0.52f) }, 0.07f, 0.05f);
            b.Done();
        }

        /// <summary>Place i's desk, carried by the table: two brass arms out of its apron.</summary>
        void DeskLook(Frame f)
        {
            if (!Bld.Draws)
                return;
            var b = new KitBuilder(Root, default, default, "poker desk");
            b.Desk(f.C, f.N, f.D, 0.83f, 0.42f, thick: 0.04f);
            b.Arms(f.C - f.Out * 0.222f + new Vec3(0, Top - 0.115f - 1.0f, 0), f.C - f.N * 0.043f - f.D * 0.02f, f.Out, f.Right, 0.46f);   // (f.C: 0.3 out from the felt, 1 m up)
            b.Done();
        }
    }
}
