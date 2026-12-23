using System;
using SmuckoDome.Core.Gd;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>The prize cage's fixed part (split from CasinoRoom.cs, 2026-12-23); CageTable has the prizes and the counter.</summary>
    public static partial class CasinoRoom
    {
        /// <summary>layout.gd:466-477: the cage's floor, its wire front (solid as one sheet) and the pegboard. Called by Corners.</summary>
        static void CageFront(Transform m)
        {
            // the prize cage: a wire front (bars, solid as one sheet) and a pegboard behind
            VBox(m, new Vec3(4.6f, 0.05f, 2.4f), C + Cage + new Vec3(0, 0.03f, 0), new Rgba(0.3f, 0.3f, 0.32f));
            for (int i = 0; i < 12; i++)
                VBox(m, new Vec3(0.03f, 2.6f, 0.03f), C + Cage + new Vec3(-2.3f + i * 0.42f, 1.3f, 1.2f), new Rgba(0.7f, 0.7f, 0.72f));
            Bld.Collider(m, new Vec3(4.6f, 2.6f, 0.1f), C + Cage + new Vec3(0, 1.3f, 1.2f));
            VBox(m, new Vec3(4.4f, 1.8f, 0.06f), C + Cage + new Vec3(0, 1.5f, -1.0f), new Rgba(0.78f, 0.62f, 0.42f));
            CasinoSigns.Pic(m, "gift", C + Cage + new Vec3(0, 3.2f, 1.2f), 1.05f, 0f);
        }
    }
}
