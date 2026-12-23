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
            // the prize cage: bars (solid as one sheet), the shelves behind them
            Bld.Collider(m, new Vec3(4.6f, 2.6f, 0.1f), C + Cage + new Vec3(0, 1.3f, 1.2f));
            CageLook.Room(m, C + Cage);
            CasinoSigns.Pic(m, "gift", C + Cage + new Vec3(0, 3.2f, 1.2f), 1.05f, 0f);
        }
    }
}
