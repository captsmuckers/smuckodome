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
            VBox(m, new Vec3(0.15f, 0.7f, (float)L.SlotGap * SlotN - 0.3f), C + new Vec3(-L.Half.X + 0.08f, 2.75f, SlotMid), new Rgba(0.08f, 0.05f, 0.1f));
            CasinoSigns.Pic(m, "bandit", C + new Vec3(-L.Half.X + 0.06f, 3.95f, SlotMid), 1.25f, 90f);
        }
    }
}
