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
            Bld.Cyl(m, PlatformR, PlatformH, C + Wheel + new Vec3(0, PlatformH * 0.5f, 0), Panel);
            VCyl(m, PlatformR + 0.05f, 0.06f, C + Wheel + new Vec3(0, PlatformH - 0.02f, 0), Brass);
        }
    }
}
