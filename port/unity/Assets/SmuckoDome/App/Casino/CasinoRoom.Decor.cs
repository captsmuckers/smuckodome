using System;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Bld = SmuckoDome.Game.World.Build;
using Dress = SmuckoDome.Game.World.Dress;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// scripts/lobby/casino/decor.gd (P4-CAS-13): EARL'S bar (the 2026-12-04 redesign: an L counter, a mirrored back bar,
    /// Earl behind it) and the casino's furniture (stools, club chairs, booths, low tables, pendant lamps, bottles), built
    /// from shapes with their own shading (leather, brass, varnished wood). The counter, its return and the back bar's
    /// cabinet are solid on every peer; the rest is drawn only when something draws. The drink rail, the scratchers and
    /// the stools' seats are the bar's table (CAS-38); the lounge seats are CAS-40.
    /// </summary>
    public static partial class CasinoRoom
    {
        public static readonly Rgba Wood = new Rgba(0.26f, 0.12f, 0.07f), WoodTop = new Rgba(0.42f, 0.21f, 0.1f), Leather = new Rgba(0.3f, 0.075f, 0.06f),
            BarBrass = new Rgba(0.86f, 0.62f, 0.28f), Iron = new Rgba(0.07f, 0.07f, 0.08f);

        // decor.gd's materials: leather (rough 0.42), brass (0.28, metal 0.85), iron (0.35, 0.6)
        static GameObject? LeatherBox(Transform p, Vec3 size, Vec3 pos, Vec3 rot = default) { var g = VBox(p, size, pos, Leather, rot); Shade(g, 0.42f); return g; }
        static GameObject? BrassCyl(Transform p, float rTop, float rBot, float h, Vec3 pos, Vec3 rot = default) { var g = Taper(p, rTop, rBot, h, pos, BarBrass, rot); Shade(g, 0.28f, 0.85f); return g; }
        static GameObject? BrassBox(Transform p, Vec3 size, Vec3 pos, Vec3 rot = default) { var g = VBox(p, size, pos, BarBrass, rot); Shade(g, 0.28f, 0.85f); return g; }
        static GameObject? IronCyl(Transform p, float rTop, float rBot, float h, Vec3 pos) { var g = Taper(p, rTop, rBot, h, pos, Iron); Shade(g, 0.35f, 0.6f); return g; }
        static GameObject? LeatherCyl(Transform p, float r, float h, Vec3 pos, Vec3 rot = default) { var g = VCyl(p, r, h, pos, Leather, rot); Shade(g, 0.42f); return g; }

        /// <summary>decor.gd:155-160 root: a piece of furniture at a floor point, its local -Z facing `yaw` (Godot degrees).</summary>
        static Transform Root(Transform p, Vec3 pos, float yaw)
        {
            var r = new GameObject("furniture").transform;
            r.SetParent(p, false);
            r.localPosition = pos.ToUnity();
            r.localRotation = System.Numerics.Quaternion.CreateFromAxisAngle(Vec3.UnitY, yaw * MathF.PI / 180f).ToUnity();
            return r;
        }

        // ------------------------------------------------------------------ furniture (drawn only)

        /// <summary>decor.gd:166-181 stool: a cast-iron foot, a brass pole and foot ring, a buttoned leather seat (top at 0.8).</summary>
        public static void Stool(Transform p, Vec3 pos, float yaw = 0f)
        {
            if (!Bld.Draws)
                return;
            // the Bar Pub Tavern Kit's bar stool where it's installed (seat at about 0.8; its back away from yaw's front)
            if (Bld.Model(p, "bar/stool", pos, new Vec3(0, 1.3f, 0), yaw) != null)
                return;
            var r = Root(p, pos, 0f);
            IronCyl(r, 0.2f, 0.24f, 0.04f, new Vec3(0, 0.02f, 0));
            BrassCyl(r, 0.035f, 0.05f, 0.7f, new Vec3(0, 0.39f, 0));
            Shade(Ring(r, 0.15f, 0.18f, new Vec3(0, 0.3f, 0), BarBrass), 0.28f, 0.85f);
            IronCyl(r, 0.2f, 0.17f, 0.05f, new Vec3(0, 0.71f, 0));
            LeatherCyl(r, 0.21f, 0.07f, new Vec3(0, 0.76f, 0));
            Shade(Ball(r, 0.21f, new Vec3(0, 0.79f, 0), Leather, 0.18f), 0.42f);
            Ball(r, 0.015f, new Vec3(0, 0.81f, 0), Leather.Darkened(0.5));
        }

        /// <summary>decor.gd:185-207 club_chair: a chunky leather club chair (seat at 0.45).</summary>
        public static void ClubChair(Transform p, Vec3 pos, float yaw)
        {
            if (!Bld.Draws)
                return;
            var r = Root(p, pos, yaw);
            var dark = Leather.Darkened(0.4);
            foreach (float sx in new[] { -0.36f, 0.36f })
                foreach (float sz in new[] { -0.32f, 0.3f })
                    Taper(r, 0.035f, 0.025f, 0.09f, new Vec3(sx, 0.045f, sz), Wood);
            LeatherBox(r, new Vec3(0.9f, 0.24f, 0.82f), new Vec3(0, 0.21f, 0.02f));
            LeatherBox(r, new Vec3(0.58f, 0.13f, 0.62f), new Vec3(0, 0.39f, -0.03f));
            LeatherCyl(r, 0.065f, 0.58f, new Vec3(0, 0.385f, -0.34f), new Vec3(0, 0, 90));
            LeatherBox(r, new Vec3(0.9f, 0.6f, 0.2f), new Vec3(0, 0.6f, 0.34f), new Vec3(-8, 0, 0));
            LeatherCyl(r, 0.11f, 0.9f, new Vec3(0, 0.9f, 0.38f), new Vec3(0, 0, 90));
            foreach (float bx in new[] { -0.24f, 0.0f, 0.24f })
                foreach (float by in new[] { 0.55f, 0.75f })
                    Ball(r, 0.018f, new Vec3(bx, by, 0.235f + (by - 0.55f) * 0.12f), dark);
            foreach (float sx in new[] { -0.39f, 0.39f })
            {
                LeatherBox(r, new Vec3(0.15f, 0.3f, 0.8f), new Vec3(sx, 0.45f, 0.0f));
                LeatherCyl(r, 0.1f, 0.8f, new Vec3(sx * 1.03f, 0.6f, 0.0f), new Vec3(90, 0, 0));
                VCyl(r, 0.105f, 0.03f, new Vec3(sx * 1.03f, 0.6f, -0.4f), dark, new Vec3(90, 0, 0));
                for (int k = 0; k < 6; k++)
                    Shade(Ball(r, 0.012f, new Vec3(sx * 1.03f, 0.33f + k * 0.045f, -0.41f), BarBrass), 0.28f, 0.85f);
            }
        }

        /// <summary>decor.gd:212-227 booth: a bench `length` long along local x, a high channel-tufted back (seat at 0.48).</summary>
        public static void Booth(Transform p, Vec3 pos, float yaw, float length)
        {
            if (!Bld.Draws)
                return;
            var r = Root(p, pos, yaw);
            VBox(r, new Vec3(length, 0.34f, 0.52f), new Vec3(0, 0.17f, 0.02f), Wood);
            LeatherBox(r, new Vec3(length - 0.04f, 0.14f, 0.56f), new Vec3(0, 0.41f, -0.01f));
            LeatherCyl(r, 0.07f, length - 0.04f, new Vec3(0, 0.41f, -0.28f), new Vec3(0, 0, 90));
            VBox(r, new Vec3(length, 1.3f, 0.12f), new Vec3(0, 0.65f, 0.33f), Wood);
            int n = Math.Max(2, (int)(length / 0.2f));
            float w = (length - 0.1f) / n;
            for (int i = 0; i < n; i++)
            {
                float x = -length * 0.5f + 0.05f + w * (i + 0.5f);
                LeatherBox(r, new Vec3(w - 0.025f, 0.72f, 0.1f), new Vec3(x, 0.86f, 0.24f));
                LeatherCyl(r, w * 0.5f - 0.012f, 0.1f, new Vec3(x, 1.22f, 0.24f), new Vec3(90, 0, 0));
            }
            Shade(VBox(r, new Vec3(length + 0.04f, 0.06f, 0.22f), new Vec3(0, 1.32f, 0.31f), WoodTop), 0.35f);
        }

        /// <summary>decor.gd:231-246 table: a low table with a brass rim, round when len_ is 0, else a slab.</summary>
        public static void LowTable(Transform p, Vec3 pos, float h, float rad, float len = 0f, float yaw = 0f)
        {
            if (!Bld.Draws)
                return;
            var r = Root(p, pos, yaw);
            if (len <= 0f)
            {
                Shade(VCyl(r, rad, 0.05f, new Vec3(0, h - 0.025f, 0), WoodTop), 0.25f);
                Shade(Ring(r, rad - 0.015f, rad + 0.01f, new Vec3(0, h - 0.025f, 0), BarBrass), 0.28f, 0.85f);
                IronCyl(r, 0.05f, 0.06f, h - 0.05f, new Vec3(0, (h - 0.05f) * 0.5f, 0));
                IronCyl(r, rad * 0.55f, rad * 0.6f, 0.04f, new Vec3(0, 0.02f, 0));
                return;
            }
            Shade(VBox(r, new Vec3(len, 0.05f, rad * 2.0f), new Vec3(0, h - 0.025f, 0), WoodTop), 0.25f);
            BrassBox(r, new Vec3(len + 0.02f, 0.02f, rad * 2.0f + 0.02f), new Vec3(0, h - 0.055f, 0));
            foreach (float sx in new[] { -0.5f, 0.5f })
            {
                IronCyl(r, 0.05f, 0.06f, h - 0.05f, new Vec3(sx * (len - 0.5f), (h - 0.05f) * 0.5f, 0));
                Shade(VBox(r, new Vec3(0.1f, 0.04f, rad * 1.5f), new Vec3(sx * (len - 0.5f), 0.02f, 0), Iron), 0.35f, 0.6f);
            }
        }

        /// <summary>decor.gd:250-255 pendant: a lamp on a cable at height y, a brass dome and a warm bulb under it.</summary>
        public static void Pendant(Transform p, Vec3 pos, float y, float shade = 0.2f, Rgba? col = null)
        {
            if (!Bld.Draws)
                return;
            Shade(VBox(p, new Vec3(0.012f, CeilH - y, 0.012f), pos + new Vec3(0, (CeilH + y) * 0.5f, 0), Iron), 0.35f, 0.6f);
            BrassCyl(p, 0.035f, shade, shade * 0.9f, pos + new Vec3(0, y, 0));
            var b = Ball(p, 0.05f, pos + new Vec3(0, y - shade * 0.42f, 0), col ?? new Rgba(1.0f, 0.8f, 0.5f));
            Shade(b, 0.6f, 0f, 3.0f);
        }

        /// <summary>decor.gd:260-286 bottles: mixed bottles along a shelf at depth x, from z0 to z1 at height y (room space).</summary>
        public static void Bottles(Transform p, float x, float y, float z0, float z1, int seed)
        {
            if (!Bld.Draws)
                return;
            var cols = new[] { new Rgba(0.55f, 0.28f, 0.06f), new Rgba(0.1f, 0.3f, 0.14f), new Rgba(0.85f, 0.88f, 0.86f), new Rgba(0.28f, 0.12f, 0.05f),
                new Rgba(0.16f, 0.24f, 0.48f), new Rgba(0.62f, 0.42f, 0.12f) };
            var labels = new[] { new Rgba(0.92f, 0.86f, 0.7f), new Rgba(0.12f, 0.1f, 0.1f), new Rgba(0.75f, 0.15f, 0.12f), new Rgba(0.9f, 0.75f, 0.35f) };
            var rng = new System.Random(seed);   // (visual only: needn't match Godot's draw)
            float Rf(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            float z = z0 + 0.07f;
            while (z < z1 - 0.07f)
            {
                var col = cols[rng.Next(cols.Length)];
                int kind = rng.Next(3);
                float h = kind != 2 ? Rf(0.2f, 0.28f) : 0.14f;
                float rr = kind == 0 ? 0.042f : (kind == 1 ? 0.036f : 0.05f);
                float bx = x + Rf(-0.05f, 0.05f);
                if (kind == 2)
                    Shade(VBox(p, new Vec3(rr * 2, h, rr * 2), C + new Vec3(bx, y + h * 0.5f, z), col), 0.08f, 0f, 0.45f);
                else
                {
                    Shade(VCyl(p, rr, h, C + new Vec3(bx, y + h * 0.5f, z), col), 0.08f, 0f, 0.45f);
                    Shade(Taper(p, rr * 0.4f, rr, 0.04f, C + new Vec3(bx, y + h + 0.02f, z), col), 0.08f, 0f, 0.45f);
                }
                VCyl(p, 0.015f, kind != 2 ? 0.07f : 0.04f, C + new Vec3(bx, y + h + 0.06f, z), col);
                VCyl(p, 0.018f, 0.022f, C + new Vec3(bx, y + h + (kind != 2 ? 0.1f : 0.085f), z), labels[rng.Next(4)]);
                if (kind != 2)
                    VCyl(p, rr + 0.002f, h * 0.38f, C + new Vec3(bx, y + h * 0.45f, z), labels[rng.Next(4)]);
                else
                    VBox(p, new Vec3(0.004f, h * 0.5f, rr * 1.6f), C + new Vec3(bx - rr - 0.001f, y + h * 0.5f, z), labels[rng.Next(4)]);
                z += rr * 2.0f + Rf(0.03f, 0.06f);
            }
        }

        // ------------------------------------------------------------------ LILITH'S (the static bar, in THE LOUNGE)

        /// <summary>The back bar's three bays along the lounge's east wall (z), the middle one the mirror's.</summary>
        public const int BackBays = 3, MirrorBay = 1;
        public static float BayZ0(int i) => BackZ0 + (BackZ1 - BackZ0) / BackBays * i;
        public static float BayW => (BackZ1 - BackZ0) / BackBays;
        /// <summary>The alcove's end walls (room z of their inner faces): the aisle behind the counter is closed at both ends.</summary>
        public const float AlcoveZ0 = BarZ0, AlcoveZ1 = BarZ1, AlcoveT = 0.3f;

        /// <summary>LILITH'S (2026-12-20, decor.gd:291-410's bar made smaller, in its own room): a straight counter (solid, with a
        /// slick top: drinks slide), the alcove it closes (two end walls from the counter's front to the back wall), the back
        /// cabinet (solid), Lilith (or Earl); then the look: the Bar Pub Tavern Kit's (CasinoRoom.BarKit.cs) or the code-made
        /// one: a black counter with a blood-red runner, three gothic bays over the back cabinet (backlit bottle shelves glowing
        /// red and amber either side, the mirror in the middle: CasinoRoom.Lounge.cs), taps, the till. Its lights: BarLights.</summary>
        public static void BuildBar(Transform m)
        {
            float bh = BarH, front = BarX - BarD * 0.5f, ln = BarZ1 - BarZ0, zc = (BarZ0 + BarZ1) * 0.5f;
            var solid = new System.Collections.Generic.List<GameObject>
            {
                Bld.Box(m, new Vec3(BarD, bh - 0.06f, ln), C + new Vec3(BarX, (bh - 0.06f) * 0.5f, zc), Wood.Darkened(0.4)),
            };
            var slick = new PhysicsMaterial("bar_top") { dynamicFriction = 0.05f, staticFriction = 0.05f, frictionCombine = PhysicsMaterialCombine.Minimum };
            var top = Bld.Box(m, new Vec3(BarD + 0.2f, 0.06f, ln), C + new Vec3(BarX, bh - 0.03f, zc), WoodTop);
            top.name = "BarTop";
            solid.Add(top);
            var tc = top.GetComponent<Collider>();
            if (tc != null)
                tc.sharedMaterial = slick;   // (decor.gd: friction 0.05, meta "slippery": the bar's mugs slide, CAS-38)
            // the alcove's end walls (stone): from the counter's front to the back wall, floor to ceiling
            foreach (float ez in new[] { AlcoveZ0 - AlcoveT * 0.5f, AlcoveZ1 + AlcoveT * 0.5f })
            {
                float x0 = front - 0.15f;
                var w = Bld.Box(m, new Vec3(BackWallX - x0, LoungeCeil, AlcoveT), C + new Vec3((x0 + BackWallX) * 0.5f, LoungeCeil * 0.5f, ez), Stone);
                w.name = "AlcoveWall";
                if (!Bld.Draws)
                    continue;
                // (drawn in panels: one wall this size takes only 8 of the lights round it, and which 8 changed as she and her key
                // light walked past: it popped. One wallpaper tile a panel, so the pattern runs on)
                foreach (var r in w.GetComponentsInChildren<Renderer>())
                    r.enabled = false;
                float pw = (BackWallX - x0) / 3f;
                for (int i = 0; i < 3; i++)
                    for (float y = 0f; y < LoungeCeil - 0.01f; y += pw)
                    {
                        float ph = MathF.Min(pw, LoungeCeil - y);
                        Dress.Skin(VBox(m, new Vec3(pw, ph, AlcoveT), C + new Vec3(x0 + pw * (i + 0.5f), y + ph * 0.5f, ez), Stone), "lounge_wallpaper_dark", pw, new Color(0.55f, 0.45f, 0.45f) * 3.0f);
                    }
            }
            float bz0 = BackZ0, bz1 = BackZ1, bzc = (bz0 + bz1) * 0.5f, bl = bz1 - bz0;
            var cabinet = Bld.Box(m, new Vec3(0.7f, 0.95f, bl), C + new Vec3(ShelfX, 0.475f, bzc), Wood);
            // the bartender (Game/Entities/Lilith.cs; a licensed model, git-ignored) stands behind the counter; without the
            // pack, Earl (the one NPC the owner kept) is the stand-in. Either way the mirror doesn't show them (a vampire)
            var lilith = SmuckoDome.Game.Entities.Lilith.Place(m, C + new Vec3(LilithX, 0, 2.0f), -90f);
            var earl = lilith == null ? Npc(m, "character-male-c", C + new Vec3(EarlX, 0, 2.0f), -90f) : null;
            UnseenInMirrors(lilith ?? earl);
            if (!Bld.Draws)
                return;
            LilithPoints(m);
            lilith?.GetComponent<SmuckoDome.Game.Entities.Lilith>()?.UsePoints(m);
            BackBarBays(m);   // (the gothic bays, the bottle walls' glow and the mirror: CasinoRoom.Lounge.cs; with the kit or without)
            // the counter: black stone top, a blood-red runner on its front edge, dark panelled front with red velvet panels,
            // a brass foot rail (code-made either way: the kit's counter was the old pale-topped tavern one)
            foreach (var r in top.GetComponentsInChildren<Renderer>())
                r.enabled = false;
            Shade(VBox(m, new Vec3(BarD + 0.2f, 0.061f, ln + 0.01f), C + new Vec3(BarX, bh - 0.03f, zc), CounterTop), 0.65f);   // (honed black stone: not mirror-polished, it took the room's reflections and read pale)
            Shade(VBox(m, new Vec3(0.12f, 0.004f, ln - 0.3f), C + new Vec3(front - 0.02f, bh + 0.002f, zc), BloodRed), 0.5f);   // (on the front edge: the lane stays clear)
            var dark = Wood.Darkened(0.5);
            foreach (var r in solid[0].GetComponentsInChildren<Renderer>())
                Shade(r.gameObject, 0.3f);
            VBox(m, new Vec3(0.04f, 0.12f, ln), C + new Vec3(front - 0.02f, 0.06f, zc), dark);
            int n = Math.Max(2, (int)(ln / 0.95f));
            for (int i = 0; i <= n; i++)
            {
                float z = BarZ0 + ln * i / n;
                VBox(m, new Vec3(0.09f, bh - 0.2f, 0.06f), C + new Vec3(front - 0.03f, 0.12f + (bh - 0.2f) * 0.5f, z), dark);
                if (i < n)
                    Shade(VBox(m, new Vec3(0.03f, 0.6f, ln / n - 0.2f), C + new Vec3(front - 0.015f, 0.55f, z + ln / n * 0.5f), BloodRed.Darkened(0.3)), 0.6f);
            }
            BrassCyl(m, 0.028f, 0.028f, ln - 0.2f, C + new Vec3(front - 0.27f, 0.22f, zc), new Vec3(90, 0, 0));
            for (int i = 0; i < 4; i++)
                BrassBox(m, new Vec3(0.24f, 0.03f, 0.03f), C + new Vec3(front - 0.14f, 0.22f, BarZ0 + 0.3f + (ln - 0.6f) * i / 3f));
            // candles along the counter's front edge (the lane stays clear), the skull candle by her spot
            foreach (float cz in new[] { BarZ0 + 0.22f, 1.55f, 3.1f })
                if (Bld.Model(m, "lounge/candle_red", C + new Vec3(front + 0.07f, bh, cz), new Vec3(0, 0.26f, 0), 0.0) == null)
                    CodeCandle(m, C + new Vec3(front + 0.07f, bh, cz), 0.18f, BloodRed);
            if (Bld.Model(m, "lounge/skull_candle", C + new Vec3(front + 0.09f, bh, 2.45f), new Vec3(0, 0.26f, 0), 90.0) == null)
                CodeCandle(m, C + new Vec3(front + 0.08f, bh, 2.45f), 0.1f, new Rgba(0.85f, 0.8f, 0.7f), true);
            if (KitBar(m, cabinet))
                return;   // (the Bar Pub Tavern Kit's back bar, taps and glassware instead of the code-made ones below)
            MenuBoard(m, BackWallX - 0.16f, true);   // (the drinks and prices: players order by asking her)
            Shade(VBox(m, new Vec3(0.74f, 0.05f, bl + 0.04f), C + new Vec3(ShelfX - 0.02f, 0.975f, bzc), CounterTop), 0.2f);
            // the taps on the counter's back edge by her pouring spot, the till on the back cabinet by the register
            var tap = C + new Vec3(BarX + BarD * 0.5f + 0.02f, bh, 2.95f);
            Shade(VBox(m, new Vec3(0.12f, 0.02f, 0.5f), tap + new Vec3(0, 0.01f, 0), Iron), 0.35f, 0.6f);
            BrassCyl(m, 0.035f, 0.04f, 0.38f, tap + new Vec3(0, 0.19f, 0));
            BrassCyl(m, 0.03f, 0.03f, 0.46f, tap + new Vec3(0, 0.36f, 0), new Vec3(90, 0, 0));
            var handles = new[] { new Rgba(0.1f, 0.08f, 0.07f), new Rgba(0.5f, 0.06f, 0.08f), new Rgba(0.1f, 0.08f, 0.07f) };
            for (int k = 0; k < 3; k++)
            {
                float hz = -0.16f + k * 0.16f;
                Shade(Taper(m, 0.02f, 0.014f, 0.18f, tap + new Vec3(-0.04f, 0.47f, hz), handles[k]), 0.35f);
                BrassCyl(m, 0.008f, 0.01f, 0.06f, tap + new Vec3(-0.06f, 0.31f, hz));
            }
            var till = C + new Vec3(ShelfX - 0.05f, 1.0f, BarTable.StationAt("register").Z);
            BrassBox(m, new Vec3(0.38f, 0.16f, 0.4f), till + new Vec3(0, 0.08f, 0));
            BrassBox(m, new Vec3(0.3f, 0.14f, 0.34f), till + new Vec3(-0.04f, 0.23f, 0), new Vec3(0, 0, -25));
            Shade(Taper(m, 0.08f, 0.075f, 0.18f, C + new Vec3(front + 0.1f, bh + 0.09f, BarZ0 + 0.2f), new Rgba(0.8f, 0.92f, 1.0f)), 0.05f);   // the tip jar
        }

        /// <summary>The colours of LILITH'S: a black stone counter top, blood red (the runner, the velvet), old stone.</summary>
        public static readonly Rgba CounterTop = new Rgba(0.035f, 0.03f, 0.035f), BloodRed = new Rgba(0.38f, 0.02f, 0.04f), Stone = new Rgba(0.17f, 0.15f, 0.15f);

        /// <summary>The bartender's body on the layer no mirror shows (Game/World/PlanarMirror: a vampire has no reflection). What
        /// she picks up later hangs under her hand on its own layer: it floats in the glass.</summary>
        static void UnseenInMirrors(GameObject? g)
        {
            if (g == null)
                return;
            foreach (var t in g.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = SmuckoDome.Game.World.PlanarMirror.HiddenLayer;
            // (her own key light shines on her alone: it goes where she goes, and every wall and shelf it passed gave up one of its 8
            // lights for it: they popped dark behind her)
            foreach (var l in g.GetComponentsInChildren<Light>(true))
                l.cullingMask = 1 << SmuckoDome.Game.World.PlanarMirror.HiddenLayer;
        }

        /// <summary>A code-made candle (a wax stick, a tiny flame that glows; skull: a bone-white skull under it), visual only.</summary>
        public static void CodeCandle(Transform m, Vec3 at, float h, Rgba wax, bool skull = false)
        {
            if (!Bld.Draws)
                return;
            float y = 0f;
            if (skull)
            {
                Shade(Ball(m, 0.07f, at + new Vec3(0, 0.065f, 0), new Rgba(0.82f, 0.78f, 0.68f), 0.9f), 0.5f);
                y = 0.12f;
            }
            Shade(VCyl(m, 0.022f, h, at + new Vec3(0, y + h * 0.5f, 0), wax), 0.6f);
            Glow(m, new Vec3(0.014f, 0.035f, 0.014f), at + new Vec3(0, y + h + 0.025f, 0), new Rgba(1.0f, 0.62f, 0.25f), 0.9f);
        }

        /// <summary>LILITH'S lights (2026-12-20: much darker than the casino): the bottle walls' red and amber glow, a little
        /// candlelight on the counter; her own key light is Lilith's. The lounge's chandelier and sconces: CasinoRoom.Lounge.</summary>
        public static void BarLights(Transform m)
        {
            if (!Bld.Draws)
                return;
            foreach (int i in new[] { 0, BackBays - 1 })
            {
                float zc = BayZ0(i) + BayW * 0.5f;
                PointLight(m, C + new Vec3(BackWallX - 0.8f, 1.9f, zc), i == 0 ? BottleRed : BottleAmber, BottleLight, 3.6f);
            }
            foreach (float cz in new[] { 0.3f, 2.45f, 3.9f })
                PointLight(m, C + new Vec3(BarX - 0.1f, BarH + 0.45f, cz), new Rgba(1.0f, 0.6f, 0.3f), CandleLight, 2.6f);
            // a warm spot down from the alcove's arch onto the counter, its stools and her (2026-12-21: the bar read black
            // round its glowing bottles)
            var g = new GameObject("bar_spot");
            g.transform.SetParent(m, false);
            g.transform.localPosition = (C + new Vec3(BarX - 1.4f, 3.4f, 2.0f)).ToUnity();
            g.transform.LookAt(m.TransformPoint((C + new Vec3(BarX + 0.3f, 0.9f, 2.0f)).ToUnity()));
            var l = g.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = new Color(1.0f, 0.66f, 0.45f);
            l.intensity = BarSpotLight;
            l.range = 7f;
            l.spotAngle = 95f;
            l.innerSpotAngle = 40f;
            l.shadows = LightShadows.None;
        }

        /// <summary>The bottle walls' glow: blood red to the north, amber to the south.</summary>
        public static readonly Rgba BottleRed = new Rgba(1.0f, 0.12f, 0.1f), BottleAmber = new Rgba(1.0f, 0.5f, 0.15f);
        public const float BottleLight = 2.0f, CandleLight = 0.8f, BarSpotLight = 3.0f;
    }
}
