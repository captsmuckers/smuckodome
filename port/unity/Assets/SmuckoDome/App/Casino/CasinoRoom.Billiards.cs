using SmuckoDome.Core.Gd;
using UnityEngine;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// LILITH'S pool corner (import pass 1, 2026-12-19; since 2026-12-20 in THE LOUNGE, its south end; to play since 2026-12-22: the
    /// table and its lamp are PoolTable's now): the table's collider, made on every peer, so walking round it plays the same with or
    /// without the pack, and a dartboard on the lounge's east wall. The models are Assets/ThirdParty's (ThirdPartySetup.Props: "Pool
    /// Table Traditional" by fizyman, CC BY 4.0; Poly Haven's dartboard, CC0).
    /// </summary>
    public static partial class CasinoRoom
    {
        /// <summary>The pool table's centre (room space; THE LOUNGE's south end, clear of the bar's stools, the jukebox and the
        /// drink ledge) and its footprint (long side along Z) and height.</summary>
        public static readonly Vec3 PoolAt = new Vec3(18.4f, 0, 6.55f);
        public static readonly Vec3 PoolSize = new Vec3(1.45f, 0.82f, 2.55f);
        /// <summary>The dartboard on the lounge's east wall between the bar's alcove and the humidor, facing the room (its centre,
        /// regulation 1.73 m up).</summary>
        public static readonly Vec3 DartsAt = new Vec3(LoungeX1 - 0.07f, 1.73f, 5.55f);
        const float DartR = 0.225f;

        public static void PoolCorner(Transform m)
        {
            Bld.Collider(m, PoolSize, C + PoolAt + new Vec3(0, PoolSize.Y * 0.5f, 0));
            if (Bld.Draws)
                Bld.Model(m, "bar/dartboard", C + DartsAt - new Vec3(0, DartR, 0), new Vec3(0, DartR * 2f, 0), -90.0);
        }

        /// <summary>The Rec Room's dartboard (wing.gd:110-114): the Poly Haven board on the west wall, facing the room, when it's
        /// installed (true); else the code-made rings are drawn.</summary>
        static bool WingDartboard(Transform m, Vec3 at)
            => Bld.Model(m, "bar/dartboard", C + at - new Vec3(0, DartR, 0), new Vec3(0, DartR * 2f, 0), 90.0) != null;
    }
}
