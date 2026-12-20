using SmuckoDome.Core.Gd;
using UnityEngine;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// LILITH'S pool corner (import pass 1, 2026-12-19; set dressing, nothing to play): a pool table on the open floor
    /// south of the bar, its green-shaded lamp hanging over it, and a dartboard on the east wall beside it. The models are
    /// Assets/ThirdParty's (ThirdPartySetup.Props: "Pool Table Traditional" by fizyman, CC BY 4.0; Poly Haven's dartboard,
    /// CC0). The table's collider is made on every peer, so walking round it plays the same with or without the pack;
    /// without it a plain code-made table is drawn there and there's no dartboard.
    /// </summary>
    public static partial class CasinoRoom
    {
        /// <summary>The pool table's centre (room space; south of the bar, clear of the east walkway at x 7.5, the lane to the
        /// pegdrop (CasinoLabTests.Layout), the snug and the pachinko) and its footprint (long side along Z) and height.</summary>
        public static readonly Vec3 PoolAt = new Vec3(10.6f, 0, -4.9f);
        public static readonly Vec3 PoolSize = new Vec3(1.45f, 0.82f, 2.55f);
        /// <summary>The dartboard on the east wall south of the snug, facing the room (its centre, regulation 1.73 m up).</summary>
        public static readonly Vec3 DartsAt = new Vec3(14.93f, 1.73f, -8.2f);
        const float DartR = 0.225f;

        public static void PoolCorner(Transform m)
        {
            Bld.Collider(m, PoolSize, C + PoolAt + new Vec3(0, PoolSize.Y * 0.5f, 0));
            if (!Bld.Draws)
                return;
            if (Bld.Model(m, "bar/pool_table", C + PoolAt, new Vec3(PoolSize.X, 0, PoolSize.Z), 0.0) != null)
            {
                // the lamp at the height it was modelled at over the table (the same scale), on two cables up to the ceiling
                float k = PoolSize.Z / 2.49f;
                var lamp = Bld.Model(m, "bar/pool_lamp", C + PoolAt + new Vec3(0, 1.38f * k, 0), new Vec3(0, 0.86f * k, 0), 0.0);
                if (lamp != null)
                {
                    var b = Bounds(lamp);
                    float top = b.max.y - m.position.y;
                    foreach (float dz in new[] { -0.354f * k, 0.354f * k })   // (the lamp's two rods)
                        Shade(VBox(m, new Vec3(0.012f, CeilH - top, 0.012f), C + PoolAt + new Vec3(0, (CeilH + top) * 0.5f, dz), Cable), 0.35f, 0.6f);
                    PointLight(m, C + PoolAt + new Vec3(0, 1.3f, 0), new Rgba(1.0f, 0.82f, 0.55f), 1.4f, 3.2f);
                    PointLight(m, C + PoolAt + new Vec3(0, top + 0.5f, 0), new Rgba(1.0f, 0.82f, 0.55f), 0.35f, 1.6f);   // (spill on the shade's top)
                }
                Bld.Model(m, "bar/dartboard", C + DartsAt - new Vec3(0, DartR, 0), new Vec3(0, DartR * 2f, 0), -90.0);
                return;
            }
            // without the pack: a plain table (felt on a wooden body, four legs)
            var felt = new Rgba(0.1f, 0.38f, 0.22f);
            VBox(m, new Vec3(PoolSize.X, 0.14f, PoolSize.Z), C + PoolAt + new Vec3(0, PoolSize.Y - 0.07f, 0), Wood);
            VBox(m, new Vec3(PoolSize.X - 0.2f, 0.02f, PoolSize.Z - 0.2f), C + PoolAt + new Vec3(0, PoolSize.Y + 0.005f, 0), felt);
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    VBox(m, new Vec3(0.14f, PoolSize.Y - 0.14f, 0.14f), C + PoolAt + new Vec3(sx * (PoolSize.X * 0.5f - 0.12f), (PoolSize.Y - 0.14f) * 0.5f, sz * (PoolSize.Z * 0.5f - 0.15f)), Wood);
            PointLight(m, C + PoolAt + new Vec3(0, 1.3f, 0), new Rgba(1.0f, 0.82f, 0.55f), 1.4f, 3.2f);
        }

        /// <summary>The Rec Room's dartboard (wing.gd:110-114): the Poly Haven board on the west wall, facing the room, when it's
        /// installed (true); else the code-made rings are drawn.</summary>
        static bool WingDartboard(Transform m, Vec3 at)
            => Bld.Model(m, "bar/dartboard", C + at - new Vec3(0, DartR, 0), new Vec3(0, DartR * 2f, 0), 90.0) != null;
    }
}
