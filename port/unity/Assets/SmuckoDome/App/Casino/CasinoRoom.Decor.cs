using System;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Bld = SmuckoDome.Game.World.Build;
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

        // ------------------------------------------------------------------ EARL'S (the static bar)

        /// <summary>decor.gd:291-410 bar: the counter and its return (solid, with slick tops: mugs slide), the back bar's
        /// cabinet (solid), Earl; then the look: panelled faces and brass foot rails, the mirrored back bar with lit
        /// shelves of bottles, the EARL'S neon, the taps, the till, the tip jar, pendants over the bar; and its lights.</summary>
        public static void BuildBar(Transform m)
        {
            float bh = BarH, front = BarX - BarD * 0.5f, back = BarX + BarD * 0.5f, ln = BarZ1 - BarZ0, zc = (BarZ0 + BarZ1) * 0.5f;
            float rl = RetX1 - back, rx = (back + RetX1) * 0.5f, rz = BarZ0 + BarD * 0.5f;
            var solid = new System.Collections.Generic.List<GameObject>
            {
                Bld.Box(m, new Vec3(BarD, bh - 0.06f, ln), C + new Vec3(BarX, (bh - 0.06f) * 0.5f, zc), Wood),
                Bld.Box(m, new Vec3(rl, bh - 0.06f, BarD), C + new Vec3(rx, (bh - 0.06f) * 0.5f, rz), Wood),
            };
            // (the two tops meet without overlapping: coplanar faces would z-fight)
            float rx0 = back + 0.1f, rx1 = RetX1 + 0.05f;
            var slick = new PhysicsMaterial("bar_top") { dynamicFriction = 0.05f, staticFriction = 0.05f, frictionCombine = PhysicsMaterialCombine.Minimum };
            foreach (var (size, at, name) in new[] {
                         (new Vec3(BarD + 0.2f, 0.06f, ln + 0.2f), new Vec3(BarX, bh - 0.03f, zc - 0.05f), "BarTop"),
                         (new Vec3(rx1 - rx0, 0.06f, BarD + 0.25f), new Vec3((rx0 + rx1) * 0.5f, bh - 0.03f, BarZ0 + (BarD + 0.25f) * 0.5f - 0.15f), "BarTopReturn") })
            {
                var top = Bld.Box(m, size, C + at, WoodTop);
                top.name = name;
                solid.Add(top);
                var col = top.GetComponent<Collider>();
                if (col != null)
                    col.sharedMaterial = slick;   // (decor.gd: friction 0.05, meta "slippery": the bar's mugs slide, CAS-38)
            }
            float bz0 = BackZ0, bz1 = BackZ1, bzc = (bz0 + bz1) * 0.5f, bl = bz1 - bz0;
            solid.Add(Bld.Box(m, new Vec3(0.7f, 0.95f, bl), C + new Vec3(ShelfX, 0.475f, bzc), Wood));
            // the bartender (Game/Entities/Lilith.cs; a licensed model, git-ignored) stands behind the counter in
            // Earl's place; without the pack, Earl (the one NPC the owner kept) is the stand-in
            var lilith = SmuckoDome.Game.Entities.Lilith.Place(m, C + new Vec3(LilithX, 0, 2.0f), -90f);
            if (lilith == null)
                Npc(m, "character-male-c", C + new Vec3(EarlX, 0, 2.0f), -90f);
            if (!Bld.Draws)
                return;
            LilithPoints(m);
            lilith?.GetComponent<SmuckoDome.Game.Entities.Lilith>()?.UsePoints(m);
            if (KitBar(m, solid))
                return;   // (the Bar Pub Tavern Kit's bar instead of the code-made look below)
            MenuBoard(m, L.Half.X - 0.16f, true);   // (the drinks and prices: players order by asking her)
            var dark = Wood.Darkened(0.35);
            // the counter's faces: raised panels between pilasters, a dark kick plate, brass foot rails
            foreach (var (a, b, outv) in new[] {
                         (new Vec3(front - 0.01f, 0, BarZ0), new Vec3(front - 0.01f, 0, BarZ1), new Vec3(-1, 0, 0)),
                         (new Vec3(front, 0, BarZ0 - 0.01f), new Vec3(RetX1, 0, BarZ0 - 0.01f), new Vec3(0, 0, -1)) })
            {
                var along = Vec3.Normalize(b - a);
                float flen = Vec3.Distance(a, b);
                bool alongZ = MathF.Abs(along.Z) > 0.5f;
                var mid = (a + b) * 0.5f;
                VBox(m, alongZ ? new Vec3(0.04f, 0.12f, flen) : new Vec3(flen, 0.12f, 0.04f), C + mid + outv * 0.02f + new Vec3(0, 0.06f, 0), dark);
                int n = Math.Max(2, (int)(flen / 0.95f));
                for (int i = 0; i <= n; i++)
                {
                    var pp = a + along * (flen * i / n);
                    VBox(m, alongZ ? new Vec3(0.06f, bh - 0.2f, 0.09f) : new Vec3(0.09f, bh - 0.2f, 0.06f), C + pp + outv * 0.03f + new Vec3(0, 0.12f + (bh - 0.2f) * 0.5f, 0), Wood);
                    if (i < n)
                    {
                        var pm = a + along * (flen * (i + 0.5f) / n);
                        float pw = flen / n - 0.2f;
                        VBox(m, alongZ ? new Vec3(0.03f, 0.5f, pw) : new Vec3(pw, 0.5f, 0.03f), C + pm + outv * 0.015f + new Vec3(0, 0.5f, 0), Wood);
                    }
                }
                var railAt = mid + outv * 0.27f + new Vec3(0, 0.22f, 0);
                BrassCyl(m, 0.028f, 0.028f, flen - 0.2f, C + railAt, alongZ ? new Vec3(90, 0, 0) : new Vec3(0, 0, 90));
                for (int i = 0; i < 4; i++)
                {
                    var pp = a + along * (0.3f + (flen - 0.6f) * i / 3.0f);
                    BrassBox(m, alongZ ? new Vec3(0.24f, 0.03f, 0.03f) : new Vec3(0.03f, 0.03f, 0.24f), C + pp + outv * 0.14f + new Vec3(0, 0.22f, 0));
                }
            }
            LeatherCyl(m, 0.055f, RetX1 - front, C + new Vec3((front + RetX1) * 0.5f, bh - 0.01f, BarZ0 - 0.12f), new Vec3(0, 0, 90));
            // the back bar: cabinet doors, a varnished top, three mirrored bays between columns, lit glass shelves
            float faceX = ShelfX - 0.35f, hx = L.Half.X;
            const int bays = 3;
            float bw = bl / bays;
            Shade(VBox(m, new Vec3(0.74f, 0.05f, bl + 0.04f), C + new Vec3(ShelfX - 0.02f, 0.975f, bzc), WoodTop), 0.22f);
            for (int i = 0; i < bays; i++)
            {
                float z0 = bz0 + bw * i, zb = z0 + bw * 0.5f;
                for (int k = 0; k < 2; k++)
                {
                    float dz = z0 + bw * (0.25f + 0.5f * k);
                    VBox(m, new Vec3(0.03f, 0.66f, bw * 0.5f - 0.1f), C + new Vec3(faceX - 0.015f, 0.5f, dz), Wood);
                    BrassCyl(m, 0.012f, 0.012f, 0.12f, C + new Vec3(faceX - 0.045f, 0.62f, dz + (k == 0 ? 0.18f : -0.18f) * (bw / 2.4f)));
                }
                BrassBox(m, new Vec3(0.03f, 1.7f, bw - 0.24f), C + new Vec3(hx - 0.05f, 1.92f, zb));
                Shade(VBox(m, new Vec3(0.02f, 1.62f, bw - 0.32f), C + new Vec3(hx - 0.07f, 1.92f, zb), new Rgba(0.07f, 0.075f, 0.085f)), 0.06f, 0.4f);   // (a smoky old mirror)
                foreach (float sy in new[] { 1.4f, 1.95f, 2.5f })
                {
                    Shade(VBox(m, new Vec3(0.32f, 0.025f, bw - 0.3f), C + new Vec3(hx - 0.2f, sy, zb), new Rgba(0.8f, 0.95f, 0.95f)), 0.05f);
                    Glow(m, new Vec3(0.015f, 0.012f, bw - 0.36f), C + new Vec3(hx - 0.36f, sy - 0.02f, zb), new Rgba(1.0f, 0.72f, 0.4f), 2.2f);
                    Bottles(m, hx - 0.2f, sy + 0.0125f, z0 + 0.18f, z0 + bw - 0.18f, (int)(sy * 10) + i * 7);
                }
                Bottles(m, ShelfX + 0.05f, 1.0f, z0 + 0.15f, z0 + bw - 0.15f, 91 + i);
            }
            for (int i = 0; i <= bays; i++)
            {
                VBox(m, new Vec3(0.16f, 1.95f, 0.14f), C + new Vec3(hx - 0.1f, 1.0f + 0.975f, bz0 + bw * i), Wood);
                Shade(Ball(m, 0.05f, C + new Vec3(hx - 0.19f, 2.0f, bz0 + bw * i), BarBrass), 0.28f, 0.85f);
            }
            VBox(m, new Vec3(0.42f, 0.16f, bl + 0.2f), C + new Vec3(hx - 0.21f, 3.02f, bzc), Wood);
            Shade(VBox(m, new Vec3(0.46f, 0.04f, bl + 0.26f), C + new Vec3(hx - 0.23f, 3.12f, bzc), WoodTop), 0.22f);
            Glow(m, new Vec3(0.02f, 0.02f, bl), C + new Vec3(hx - 0.42f, 2.92f, bzc), new Rgba(1.0f, 0.7f, 0.4f), 2.0f);
            Neon(m, SmuckoDome.Core.Casino.BarRules.BarName, C + new Vec3(hx - 0.05f, 4.1f, bzc), 130, BarNeon, -90f).Named("EarlsSign");
            Glow(m, new Vec3(0.04f, 0.05f, 3.4f), C + new Vec3(hx - 0.06f, 3.42f, bzc), new Rgba(1.0f, 0.35f, 0.6f), 2.5f);
            // on the counter: the beer taps, the till, the tip jar, pendants
            var tap = C + new Vec3(BarX + 0.18f, bh, 2.8f);
            Shade(VBox(m, new Vec3(0.2f, 0.02f, 0.7f), tap + new Vec3(0, 0.01f, 0), Iron), 0.35f, 0.6f);
            foreach (float sz in new[] { -0.3f, 0.3f })
                BrassCyl(m, 0.035f, 0.045f, 0.34f, tap + new Vec3(0, 0.18f, sz));
            BrassCyl(m, 0.04f, 0.04f, 0.68f, tap + new Vec3(0, 0.36f, 0), new Vec3(90, 0, 0));
            var handles = new[] { new Rgba(0.92f, 0.88f, 0.78f), new Rgba(0.1f, 0.08f, 0.07f), new Rgba(0.6f, 0.12f, 0.1f), new Rgba(0.15f, 0.32f, 0.18f) };
            for (int k = 0; k < 4; k++)
            {
                float hz = -0.24f + k * 0.16f;
                BrassCyl(m, 0.012f, 0.012f, 0.06f, tap + new Vec3(0.05f, 0.36f, hz), new Vec3(0, 0, 90));
                Shade(Taper(m, 0.02f, 0.014f, 0.18f, tap + new Vec3(0.09f, 0.47f, hz), handles[k]), 0.35f);
                BrassCyl(m, 0.008f, 0.01f, 0.06f, tap + new Vec3(-0.03f, 0.31f, hz));
            }
            var till = C + new Vec3(ShelfX - 0.05f, 1.0f, bz1 - 0.55f);
            BrassBox(m, new Vec3(0.38f, 0.16f, 0.4f), till + new Vec3(0, 0.08f, 0));
            BrassBox(m, new Vec3(0.3f, 0.14f, 0.34f), till + new Vec3(0.04f, 0.23f, 0), new Vec3(0, 0, 25));
            Glow(m, new Vec3(0.02f, 0.08f, 0.2f), till + new Vec3(-0.08f, 0.34f, 0), new Rgba(0.5f, 1.0f, 0.6f), 1.2f);
            Shade(Taper(m, 0.08f, 0.075f, 0.18f, C + new Vec3(BarX + 0.22f, bh + 0.09f, BellZ + 0.42f), new Rgba(0.8f, 0.92f, 1.0f)), 0.05f);   // the tip jar
            foreach (float pz in new[] { 0.2f, 2.6f, 5.0f })
                Pendant(m, C + new Vec3(BarX, 0, pz), 2.45f);
            Pendant(m, C + new Vec3(BarX + 1.3f, 0, BarZ0 + 0.4f), 2.45f);   // (over the return)
        }

        /// <summary>decor.gd:386-397 lights: the bar's warm light (the back bar's glow, the counter, the snug, the jukebox
        /// corner). lounge.gd:139 calls it in Godot; until the lounge is ported (CAS-40) the room build does.</summary>
        public static void BarLights(Transform m)
        {
            if (!Bld.Draws)
                return;
            float k = SmuckoDome.Game.World.Models.Load("bar/counter") != null ? 0.6f : 1f;   // (LILITH'S kit bar: dimmer, its pendants carry it, 2026-12-19)
            foreach (var (lp, col, e, r) in new[] {
                         (new Vec3(13.6f, 2.2f, 3.0f), new Rgba(1.0f, 0.72f, 0.42f), 2.5f * k, 5.0f), (new Vec3(11.0f, 2.3f, 2.6f), new Rgba(1.0f, 0.8f, 0.55f), 2.5f * k, 6.0f),
                         (new Vec3(13.4f, 2.0f, -5.0f), new Rgba(1.0f, 0.78f, 0.5f), 2.5f, 4.5f), (new Vec3(12.9f, 2.2f, 9.8f), new Rgba(1.0f, 0.75f, 0.5f), 2.5f, 5.0f) })
                PointLight(m, C + lp, col, e, r);
        }
    }
}
