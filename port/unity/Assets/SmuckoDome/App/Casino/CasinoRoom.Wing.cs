using System;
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
        
        /// <summary>wing.gd:19-64 build.</summary>
        public static void BuildWing(Transform m)
        {
            Annex(m, L.WingLo.X, L.WingHi.X, L.WingLo.Y, L.WingHi.Y, RecLook);
            Arch(m);
            WingDecor(m);
            Pools(m, WingPools);   // (CasinoRoom.Light.cs)
        }

        /// <summary>wing.gd:24-63 / back_room.gd:52-90, the shared part: the carpet on its slab (it runs under the opening into
        /// the main room's floor), the west, east and south walls (panelling, paper, plaster; the main room's south wall is
        /// the north one), the brass rails, the ceiling and its tin grid (`zBeams` cross beams).</summary>
        static void Annex(Transform m, float x0, float x1, float z0, float z1, Dressing look)
        {
            float t = 0.4f, cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f, w = x1 - x0, d = z1 - z0;
            Solid(m, new Vec3(w + 0.8f, 1.0f, d + 0.8f), C + new Vec3(cx, -0.5f, cz - 0.2f), Carpet);
            VBox(m, new Vec3(w + 6.0f, 0.4f, d + 6.0f), C + new Vec3(cx, -1.25f, cz), Earth);
            float up = CeilH - WallH;
            foreach (var (p, alongZ) in new[] { (x0 - t * 0.5f, true), (x1 + t * 0.5f, true), (z1 + t * 0.5f, false) })
            {
                // (the side walls start inside the main room's south wall, z 12..12.4, not out in the main room)
                float zs = L.Half.Y + 0.2f;
                float ln = alongZ ? (z1 + t - zs) : (w + t * 2.0f);
                var mid = alongZ ? new Vec3(p, 0, (zs + z1 + t) * 0.5f) : new Vec3(cx, 0, p);
                Vec3 Sz(float h) => alongZ ? new Vec3(t, h, ln) : new Vec3(ln, h, t);
                Solid(m, Sz(1.1f), C + mid + new Vec3(0, 0.55f, 0), Panel);
                Solid(m, Sz(WallH - 1.1f), C + mid + new Vec3(0, 1.1f + (WallH - 1.1f) * 0.5f, 0), Panel);
                Solid(m, Sz(up + 0.2f), C + mid + new Vec3(0, WallH + up * 0.5f, 0), Panel);
            }
            Solid(m, new Vec3(w + t * 4, t, d + t * 4), C + new Vec3(cx, CeilH + t * 0.5f, cz), Ceiling);
            // what's seen: the carpet runs on under the opening to the main room's
            float zn = L.Half.Y + 0.4f;
            CarpetFloor(m, look, x0, x1, zn, z1);
            Fuse(m, 12f, into => Coffers(into, look, x0, x1, z0, z1));
            Fuse(m, 6.4f, into =>
            {
                var glow = new WallGlow();
                WallRun(into, glow, look, new Vec3(x0, 0, zn), new Vec3(x0, 0, z1), new Vec3(1, 0, 0));
                WallRun(into, glow, look, new Vec3(x1, 0, zn), new Vec3(x1, 0, z1), new Vec3(-1, 0, 0));
                WallRun(into, glow, look, new Vec3(x0, 0, z1), new Vec3(x1, 0, z1), new Vec3(0, 0, -1));
                var (g0, g1, gh) = look == RecLook ? (ArchX0, ArchX1, ArchH) : (BdoorX0, BdoorX1, BdoorH);
                WallRun(into, glow, look, new Vec3(x0, 0, zn), new Vec3(g0, 0, zn), new Vec3(0, 0, 1));
                WallRun(into, glow, look, new Vec3(g1, 0, zn), new Vec3(x1, 0, zn), new Vec3(0, 0, 1));
                WallRun(into, glow, look, new Vec3(g0, 0, zn), new Vec3(g1, 0, zn), new Vec3(0, 0, 1), false, true, gh);
                foreach (var (sx, sz) in look == RecLook ? new[] { (x0, 19.7f), (x1, 17.35f), (4.15f, z1), (13.45f, z1) } : new[] { (x0, 14.2f), (x0, 17.2f), (x0, 26.0f), (x1, 17.2f), (x1, 26.0f) })
                    Sconce(into, glow, sx, sz, sz == z1 ? new Vec3(0, 0, -1) : new Vec3(sx == x0 ? 1 : -1, 0, 0));
                glow.Done(into);
            });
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
            // a string of bulbs round the opening, on the main room's side: there's more in there
            var pts = new System.Collections.Generic.List<Vec3>();
            int up = (int)MathF.Round((h - 0.35f) / 0.29f), over = (int)MathF.Round(aw / 0.29f);
            for (int i = 0; i < up; i++)
                pts.Add(new Vec3(x0, 0.35f + (h - 0.35f) * i / up, z - 0.07f));
            for (int i = 0; i <= over; i++)
                pts.Add(new Vec3(x0 + aw * i / over, h, z - 0.07f));
            for (int i = up - 1; i >= 0; i--)
                pts.Add(new Vec3(x1, 0.35f + (h - 0.35f) * i / up, z - 0.07f));
            new KitBuilder(m, C, default, "door bulbs").Bulbs(pts, new Vec3(0, 0, -1), 0.027f, CasinoKit.Amber).Done();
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
            // framed prints between the machines (2026-12-23: the bunting went, it was a children's party)
            foreach (var (which, side, z) in new[] { (0, -1f, 17.1f), (1, -1f, 24.5f), (3, 1f, 19.3f), (2, 1f, 24.5f) })
                Print(m, which, new Vec3(side < 0 ? L.WingLo.X : L.WingHi.X, 2.1f, z), new Vec3(-side, 0, 0), 1.0f, RecLook);
            var db = new Vec3(L.WingLo.X + 0.05f, 1.75f, (Hilo.Z + Keno.Z) * 0.5f);
            var dcol = new[] { new Rgba(0.1f, 0.1f, 0.1f), new Rgba(0.85f, 0.15f, 0.15f), new Rgba(0.95f, 0.9f, 0.8f), new Rgba(0.15f, 0.6f, 0.25f) };
            if (!WingDartboard(m, db))   // (CasinoRoom.Billiards.cs: the real board when installed)
                for (int k = 0; k < 4; k++)
                    VCyl(m, 0.32f - k * 0.075f, 0.03f + k * 0.004f, C + db + new Vec3(0.02f + k * 0.004f, 0, 0), dcol[k], new Vec3(0, 0, 90));
            foreach (var (pl, yaw) in new[] { (new Vec3(L.WingLo.X + 0.65f, 0, L.WingHi.Y - 0.65f), 15f), (new Vec3(L.WingHi.X - 0.65f, 0, L.WingHi.Y - 0.65f), 200f),
                         (new Vec3(L.WingLo.X + 0.65f, 0, L.WingLo.Y + 0.7f), 110f), (new Vec3(L.WingHi.X - 0.65f, 0, L.WingLo.Y + 0.7f), 300f) })
                Palm(m, pl, yaw);
            Fuse(m, 100f, LampRail);
        }
    }
}
