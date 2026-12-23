using SmuckoDome.Core.Gd;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// scripts/lobby/casino/wing.gd (P4-CAS-13): THE REC ROOM, the annex behind the main room's south wall east of the
    /// stairs, through a wide open archway. The same closed box (knotty-pine panelling, wallpaper, dark plaster up to a
    /// tin ceiling at CeilH). Its five machines (hi-lo, keno, climb, cross, balloon) are their own tables (CAS-43..46).
    /// </summary>
    public static partial class CasinoRoom
    {
        public const string WingName = "THE REC ROOM";
        static readonly Rgba WingRug = new Rgba(0.2f, 0.36f, 0.3f), Knotty = new Rgba(0.56f, 0.38f, 0.22f);

        /// <summary>wing.gd:19-64 build.</summary>
        public static void BuildWing(Transform m)
        {
            Annex(m, L.WingLo.X, L.WingHi.X, L.WingLo.Y, L.WingHi.Y, Knotty, Wallpaper, Plaster, 8);
            float x0 = L.WingLo.X, x1 = L.WingHi.X, z0 = L.WingLo.Y, z1 = L.WingHi.Y, cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f, w = x1 - x0, d = z1 - z0;
            VBox(m, new Vec3(5.2f, 0.014f, d - 3.0f), C + new Vec3(cx, 0.007f, cz + 0.4f), WingRug);
            foreach (float s in new[] { -1f, 1f })
            {
                VBox(m, new Vec3(0.14f, 0.016f, d - 3.0f), C + new Vec3(cx + s * 2.6f, 0.008f, cz + 0.4f), CarpetGold);
                VBox(m, new Vec3(w - 1.0f, 0.012f, 0.16f), C + new Vec3(cx, 0.006f, cz + s * (d * 0.5f - 0.6f)), CarpetGold);
            }
            Arch(m);
            WingDecor(m);
            if (!Bld.Draws)
                return;
            foreach (var (lp, col, e, r) in new[] {
                         (new Vec3(cx, 3.2f, 14.2f), new Rgba(1, 0.85f, 0.6f), 4.0f, 8.0f), (new Vec3(cx, 3.2f, 20.5f), new Rgba(1, 0.85f, 0.65f), 4.0f, 9.0f),
                         (new Vec3(5.0f, 2.6f, Hilo.Z), new Rgba(1, 0.8f, 0.6f), 3.0f, 6.0f), (new Vec3(5.0f, 2.6f, Keno.Z), new Rgba(0.8f, 0.85f, 1.0f), 3.0f, 6.0f),
                         (new Vec3(12.4f, 2.8f, Climb.Z), new Rgba(0.85f, 1.0f, 0.7f), 3.0f, 7.0f), (new Vec3(12.4f, 2.6f, Cross.Z), new Rgba(1, 0.85f, 0.6f), 3.0f, 6.0f),
                         (new Vec3(Balloon.X, 3.6f, Balloon.Z - 2.6f), new Rgba(1, 0.75f, 0.85f), 4.5f, 8.0f) })
                PointLight(m, C + lp, col, e, r);
        }

        /// <summary>wing.gd:24-63 / back_room.gd:52-90, the shared part: the carpet on its slab (it runs under the opening into
        /// the main room's floor), the west, east and south walls (panelling, paper, plaster; the main room's south wall is
        /// the north one), the brass rails, the ceiling and its tin grid (`zBeams` cross beams).</summary>
        static void Annex(Transform m, float x0, float x1, float z0, float z1, Rgba panel, Rgba paper, Rgba upper, int zBeams)
        {
            float t = 0.4f, cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f, w = x1 - x0, d = z1 - z0;
            Bld.Box(m, new Vec3(w + 0.8f, 1.0f, d + 0.8f), C + new Vec3(cx, -0.5f, cz - 0.2f), Carpet);
            VBox(m, new Vec3(w + 6.0f, 0.4f, d + 6.0f), C + new Vec3(cx, -1.25f, cz), Earth);
            float up = CeilH - WallH;
            foreach (var (p, alongZ) in new[] { (x0 - t * 0.5f, true), (x1 + t * 0.5f, true), (z1 + t * 0.5f, false) })
            {
                // (the side walls start inside the main room's south wall, z 12..12.4, not out in the main room)
                float zs = L.Half.Y + 0.2f;
                float ln = alongZ ? (z1 + t - zs) : (w + t * 2.0f);
                var mid = alongZ ? new Vec3(p, 0, (zs + z1 + t) * 0.5f) : new Vec3(cx, 0, p);
                Vec3 Sz(float h) => alongZ ? new Vec3(t, h, ln) : new Vec3(ln, h, t);
                Bld.Box(m, Sz(1.1f), C + mid + new Vec3(0, 0.55f, 0), panel);
                Bld.Box(m, Sz(WallH - 1.1f), C + mid + new Vec3(0, 1.1f + (WallH - 1.1f) * 0.5f, 0), paper);
                Bld.Box(m, Sz(up + 0.2f), C + mid + new Vec3(0, WallH + up * 0.5f, 0), upper);
            }
            foreach (var (y, k) in new[] { (1.12f, 0.06f), (WallH, 0.1f) })
            {
                VBox(m, new Vec3(k, k, d), C + new Vec3(x0 + 0.03f, y, cz), Brass);
                VBox(m, new Vec3(k, k, d), C + new Vec3(x1 - 0.03f, y, cz), Brass);
                VBox(m, new Vec3(w, k, k), C + new Vec3(cx, y, z1 - 0.03f), Brass);
            }
            Bld.Box(m, new Vec3(w + t * 4, t, d + t * 4), C + new Vec3(cx, CeilH + t * 0.5f, cz), Ceiling);
            if (!Bld.Draws)
                return;
            for (int i = 1; i < 6; i++)
                VBox(m, new Vec3(0.12f, 0.1f, d), C + new Vec3(x0 + i * w / 6.0f, CeilH - 0.05f, cz), Tin);
            for (int i = 1; i < zBeams; i++)
                VBox(m, new Vec3(w, 0.1f, 0.12f), C + new Vec3(cx, CeilH - 0.05f, z0 + i * d / zBeams), Tin);
        }

        /// <summary>Brass posts and a lintel round an opening in the main room's south wall, on both faces (wing.gd:70-75,
        /// back_room.gd:98-103).</summary>
        static void Trim(Transform m, float x0, float x1, float h)
        {
            float z = L.Half.Y, ax = (x0 + x1) * 0.5f, aw = x1 - x0;
            foreach (float s in new[] { -0.03f, 0.43f })
            {
                foreach (float x in new[] { x0, x1 })
                    VBox(m, new Vec3(0.16f, h, 0.08f), C + new Vec3(x, h * 0.5f, z + s), Brass);
                VBox(m, new Vec3(aw + 0.16f, 0.16f, 0.08f), C + new Vec3(ax, h, z + s), Brass);
            }
        }

        /// <summary>wing.gd:67-94 _arch: the archway's trim and the neon sign over it (facing the main room), chaser bulbs,
        /// and a sign home on the Rec Room side.</summary>
        static void Arch(Transform m)
        {
            Trim(m, ArchX0, ArchX1, ArchH);
            if (!Bld.Draws)
                return;
            float z = L.Half.Y, ax = (ArchX0 + ArchX1) * 0.5f;
            VBox(m, new Vec3(5.2f, 1.0f, 0.1f), C + new Vec3(ax, 3.85f, z - 0.06f), new Rgba(0.1f, 0.06f, 0.1f));
            // (what's in there: the way in is under the arrows)
            int gi = 0;
            foreach (var g in new[] { "joystick", "balloon", "down", "keno", "jaywalk" })
                CasinoSigns.Pic(m, g, C + new Vec3(ax + 1.98f - 0.99f * gi++, 3.85f, z - 0.11f), g == "down" ? 0.66f : 0.68f, 180f, false);
            for (int i = 0; i < 16; i++)
            {
                float u = i / 15f;
                var p = new Vec3(ax - 2.5f + u * 5.0f, i % 2 == 0 ? 4.32f : 3.38f, z - 0.13f);
                Glow(m, new Vec3(0.09f, 0.09f, 0.05f), C + p, new Rgba(1, 0.85f, 0.4f), 3.0f).Named("RecChaser" + i);
            }
            BackToTheFloor(m, C + new Vec3(ax, 3.75f, z + 0.42f));
        }

        /// <summary>Over a side room's doorway, from inside it: the wheel, and the way to it.</summary>
        static void BackToTheFloor(Transform m, Vec3 at)
        {
            CasinoSigns.Pic(m, "roulette", at, 0.95f, 0f);
            CasinoSigns.Pic(m, "down", at + new Vec3(-0.95f, 0, 0), 0.5f, 0f);
            CasinoSigns.Pic(m, "down", at + new Vec3(0.95f, 0, 0), 0.5f, 0f);
        }

        /// <summary>wing.gd:98-120 _decor: pennants along the side walls, a dartboard between the west machines, plants in
        /// the corners, lamps on cables.</summary>
        static void WingDecor(Transform m)
        {
            if (!Bld.Draws)
                return;
            float cx = (L.WingLo.X + L.WingHi.X) * 0.5f;
            var pc = new[] { new Rgba(1, 0.35f, 0.3f), new Rgba(1, 0.85f, 0.3f), new Rgba(0.35f, 0.75f, 1.0f), new Rgba(0.5f, 0.95f, 0.45f) };
            foreach (float side in new[] { L.WingLo.X + 0.06f, L.WingHi.X - 0.06f })
                for (int i = 0; i < 18; i++)
                {
                    float z = L.WingLo.Y + 0.9f + i * 0.85f;
                    VBox(m, new Vec3(0.02f, 0.3f, 0.3f * 0.7f), C + new Vec3(side, 2.85f, z), pc[i % pc.Length], new Vec3(45, 0, 0));
                }
            var db = new Vec3(L.WingLo.X + 0.05f, 1.75f, (Hilo.Z + Keno.Z) * 0.5f);
            var dcol = new[] { new Rgba(0.1f, 0.1f, 0.1f), new Rgba(0.85f, 0.15f, 0.15f), new Rgba(0.95f, 0.9f, 0.8f), new Rgba(0.15f, 0.6f, 0.25f) };
            if (!WingDartboard(m, db))   // (CasinoRoom.Billiards.cs: the real board when installed)
                for (int k = 0; k < 4; k++)
                    VCyl(m, 0.32f - k * 0.075f, 0.03f + k * 0.004f, C + db + new Vec3(0.02f + k * 0.004f, 0, 0), dcol[k], new Vec3(0, 0, 90));
            foreach (var pl in new[] { new Vec3(L.WingLo.X + 0.5f, 0, L.WingHi.Y - 0.5f), new Vec3(L.WingHi.X - 0.5f, 0, L.WingHi.Y - 0.5f),
                         new Vec3(L.WingLo.X + 0.5f, 0, L.WingLo.Y + 0.6f), new Vec3(L.WingHi.X - 0.5f, 0, L.WingLo.Y + 0.6f) })
                Bld.Model(m, "furniture/pottedPlant", C + pl, new Vec3(0, 1.3f, 0));
            foreach (var lp in new[] { new Vec3(cx - 3.0f, 0, 17.5f), new Vec3(cx + 3.0f, 0, 17.5f), new Vec3(Hilo.X + 1.6f, 0, Hilo.Z), new Vec3(Keno.X + 1.6f, 0, Keno.Z),
                         new Vec3(Climb.X - 1.6f, 0, Climb.Z), new Vec3(Cross.X - 1.6f, 0, Cross.Z) })
                Lamp(m, lp, new Rgba(0.55f, 0.25f, 0.1f));
        }
    }
}
