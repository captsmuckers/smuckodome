using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using UnityEngine;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// The Rec Room machines' cabinets (2026-12-23), apart from what plays in them (HiloLook, KenoLook, ClimbLook, CrossLook, BalloonLook):
    /// the bodies round the openings the little stages need. Looks only: the colliders are the tables'. Machine-local Unity space
    /// (+X to the player, +Z their right).
    /// </summary>
    internal static class WingCab
    {
        static Color C(Rgba c, float k) => new Color(c.R * k, c.G * k, c.B * k, 1f);

        /// <summary>A body with an opening in its front: size z0..z1, y0..y1, x0..x1; the hole hz0..hz1, hy0..hy1 goes in as far as hx.</summary>
        static void Body(WingPile p, Material m, float x0, float x1, float y0, float y1, float w, float hz0, float hz1, float hy0, float hy1, float hx)
        {
            void B(float ax, float bx, float ay, float by, float az, float bz, float r = 0.02f)
            {
                if (bx - ax > 0.004f && by - ay > 0.004f && bz - az > 0.004f)
                    p.Box(m, new Vector3(bx - ax, by - ay, bz - az), new Vector3((ax + bx) * 0.5f, (ay + by) * 0.5f, (az + bz) * 0.5f), Color.white, null, r);
            }
            B(x0, x1, y0, hy0, -w, w);
            B(x0, x1, hy0, y1, -w, hz0);
            B(x0, x1, hy0, y1, hz1, w);
            B(x1 - 0.05f, x1, hy1, y1, hz0 - 0.01f, hz1 + 0.01f, 0.002f);
            B(x0, x1, y1 - 0.03f, y1, -w, w);
            p.Box(WingMats.Dark, new Vector3(0.02f, y1 - hy0, hz1 - hz0), new Vector3(hx - 0.012f, (y1 + hy0) * 0.5f, (hz0 + hz1) * 0.5f), Color.white, null, 0.001f);
            // a brass moulding round the hole
            foreach (float z in new[] { hz0, hz1 })
                p.Rod(WingMats.Brass, new Vector3(x1, hy0, z), new Vector3(x1, hy1, z), 0.013f, 0.013f, Color.white, 10, true);
            foreach (float y in new[] { hy0, hy1 })
                p.Rod(WingMats.Brass, new Vector3(x1, y, hz0), new Vector3(x1, y, hz1), 0.013f, 0.013f, Color.white, 10, true);
        }

        public static void Hilo(Transform m, Rgba tint)
        {
            var p = new WingPile();
            float w = HiloLook.StageW * 0.5f;
            Body(p, WingMats.Lacquer(C(tint, 0.30f), "hilo cabinet"), -0.4f, 0.4f, 0f, 2.4f, 0.75f, -w, w, HiloLook.StageY0, HiloLook.StageY1, HiloLook.StageX);
            p.Put(m, "hilo cabinet", true);
        }

        public static void Keno(Transform m, Rgba tint)
        {
            var p = new WingPile();
            var l = WingMats.Lacquer(C(tint, 0.26f), "keno cabinet");
            p.Box(l, new Vector3(0.8f, 1.05f, 1.6f), new Vector3(0, 0.525f, 0), Color.white, null, 0.02f);
            float z = KenoLook.Cage.z, y = KenoLook.Cage.y;
            Body(p, l, -0.405f, 0.045f, 1.05f, 2.775f, 0.8f, z - 0.275f, z + 0.275f, y - 0.275f, y + 0.275f, -0.30f);
            p.Put(m, "keno cabinet", true);
        }

        public static void Climb(Transform m, Rgba tint)
        {
            var p = new WingPile();
            var l = WingMats.Lacquer(C(tint, 0.34f), "climb cabinet");
            float top = ClimbTable.RowY0 - ClimbTable.RowDy - 0.10f;
            p.Box(l, new Vector3(0.62f, top, 2.12f), new Vector3(0.0f, top * 0.5f, 0), Color.white, null, 0.02f);
            p.Box(l, new Vector3(0.06f, 5.6f, 2.2f), new Vector3(-0.36f, 2.8f, 0), Color.white, null, 0.01f);
            foreach (float s in new[] { -1f, 1f })
            {
                p.Box(l, new Vector3(0.36f, 5.6f - top, 0.06f), new Vector3(-0.17f, (5.6f + top) * 0.5f, s * 1.06f), Color.white, null, 0.012f);
                p.Rod(WingMats.Brass, new Vector3(0.012f, top, s * 1.06f), new Vector3(0.012f, 5.6f, s * 1.06f), 0.016f, 0.016f, Color.white, 10);
            }
            p.Box(l, new Vector3(0.38f, 0.07f, 2.2f), new Vector3(-0.18f, 5.57f, 0), Color.white, null, 0.012f);
            p.Box(WingMats.Wood, new Vector3(0.05f, 0.25f, 1.06f), new Vector3(0.355f, 1.17f, 0), Color.white, null, 0.008f);
            p.Put(m, "climb cabinet", true);
        }

        public static void Cross(Transform m, Rgba tint)
        {
            var p = new WingPile();
            var l = WingMats.Lacquer(C(tint, 0.28f), "cross cabinet");
            p.Box(l, new Vector3(0.9f, 1.0f, 1.9f), new Vector3(-0.15f, 0.5f, 0), Color.white, null, 0.02f);
            p.Box(l, new Vector3(0.05f, 1.6f, 1.9f), new Vector3(-0.625f, 1.8f, 0), Color.white, null, 0.008f);
            p.Box(l, new Vector3(0.30f, 0.80f, 1.9f), new Vector3(-0.50f, 2.20f, 0), Color.white, null, 0.02f);
            foreach (float s in new[] { -1f, 1f })
            {
                p.Box(l, new Vector3(0.40f, 1.62f, 0.115f), new Vector3(-0.45f, 1.79f, s * 0.8925f), Color.white, null, 0.018f);
                p.Rod(WingMats.Brass, new Vector3(-0.25f, 1.0f, s * 0.89f), new Vector3(-0.25f, 2.59f, s * 0.89f), 0.014f, 0.014f, Color.white, 10);
            }
            // the tray the street lies in
            var q = Quaternion.LookRotation(SmuckoDome.Game.Space.GdSpace.ToUnity(-CrossTable.StD()), SmuckoDome.Game.Space.GdSpace.ToUnity(CrossTable.StN()));
            p.Box(l, new Vector3(1.72f, 0.14f, 0.93f), SmuckoDome.Game.Space.GdSpace.ToUnity(CrossTable.OnStreet(0, 0, -0.084)), Color.white, q, 0.012f);
            foreach (float s in new[] { -1.0f, 1.0f })
                p.Box(WingMats.Wood, new Vector3(0.05f, 0.17f, 0.95f), SmuckoDome.Game.Space.GdSpace.ToUnity(CrossTable.OnStreet(s * 0.835, 0, -0.03)), Color.white, q, 0.010f);
            p.Box(l, new Vector3(0.50f, 0.42f, 1.70f), new Vector3(-0.02f, 1.02f, 0), Color.white, null, 0.02f);
            p.Put(m, "cross cabinet", true);
        }
    }
}
