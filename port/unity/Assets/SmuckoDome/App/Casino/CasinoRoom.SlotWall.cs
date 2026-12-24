using System;
using SmuckoDome.Core.Gd;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>The slot bank's wall and colliders (split from CasinoRoom.cs, 2026-12-23).</summary>
    public static partial class CasinoRoom
    {
        /// <summary>layout.gd:423-430 _slots: the four machines' colliders (slots.gd draws them), the jackpot board and its
        /// neon over the row.</summary>
        static void Slots(Transform m)
        {
            for (int i = 0; i < SlotN; i++)
                Bld.Collider(m, new Vec3(0.8f, 2.1f, 1.05f), L.SlotPos(i) + new Vec3(0, 1.05f, 0));
            // the jackpot's board: walnut, a brass line, dark glass behind the number, bulbs round it
            float w = (float)L.SlotGap * SlotN - 0.3f;
            var k = new KitBuilder(m, C + new Vec3(-L.Half.X + 0.06f, 2.86f, SlotMid), default, "jackpot board");
            k.Box(CasinoKit.Walnut, new Vec3(0.12f, 0.62f, w), default, 0.03f);
            k.Window(w - 0.30f, 0.36f, new Vec3(0.058f, 0, 0), CasinoKit.BlackGlass, 0.026f);
            var b = new System.Collections.Generic.List<Vec3>();
            int n = (int)(w / 0.145f);
            for (int i = 0; i <= n; i++)
                foreach (float y in new[] { -0.245f, 0.245f })
                    b.Add(new Vec3(0.060f, y, (i / (float)n - 0.5f) * (w - 0.14f)));
            k.Bulbs(b, new Vec3(1, 0, 0), 0.019f, CasinoKit.Amber).Done();
            CasinoSigns.Pic(m, "bandit", C + new Vec3(-L.Half.X + 0.06f, 3.95f, SlotMid), 1.25f, 90f);
        }
    }
}
