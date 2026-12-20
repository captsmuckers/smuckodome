using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using Bld = SmuckoDome.Game.World.Build;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// LILITH'S (once EARL'S) from the Bar Pub Tavern Kit (Brick Project Studio; Resources/Models/bar, git-ignored; Editor/ThirdPartySetup.BarKit):
    /// a moody basement bar. The counter, its return, the slick tops and the back cabinet stay the code-made boxes (they
    /// collide, the mugs slide on them: gameplay never depends on a pack); with the kit they stop drawing and the kit's
    /// pieces are fitted over them: the counter in segments, stools (CasinoRoom.Stool), the tall back shelves with rows of
    /// bottles on their own shelves, beer taps, a hanging glass rack, glassware, the register, standing menus, a chalk
    /// board, pendant lamps over the counter with warm light. Without the kit, BuildBar's code-made look is drawn.
    /// Lilith's work points (<see cref="LilithPoints"/>) are made either way.
    /// </summary>
    public static partial class CasinoRoom
    {
        /// <summary>The bar's neon: a deep blood red with a magenta lean.</summary>
        public static readonly Rgba BarNeon = new Rgba(0.95f, 0.08f, 0.28f);

        /// <summary>The kit's pieces face local -Z (as the Kenney models): Godot yaw -90 turns that to the customers (-X).</summary>
        public const float KitFaceCustomers = -90f, KitFaceStaff = 90f;

        /// <summary>Empty transforms "lilith_&lt;name&gt;" behind the counter (her feet, her facing as forward): home (where
        /// drinks go out), taps, shelf (the back bar), glasses, register, wipe / wipe2 (along the counter), spot_k (behind each drink
        /// button, facing its customer).</summary>
        public static void LilithPoints(Transform m)
        {
            void P(string name, float x, float z, Vec3 face)
            {
                var g = new GameObject("lilith_" + name).transform;
                g.SetParent(m, false);
                g.position = (C + new Vec3(x, 0, z)).ToUnity();
                g.rotation = Quaternion.LookRotation(face.ToUnity(), Vector3.up);
            }
            var cust = new Vec3(-1, 0, 0);
            foreach (var st in BarTable.Stations)   // (home, taps, shelf, glasses, register, wipe, wipe2: the server plans her walks between them)
                P(st.Name, st.X, st.Z, st.Face);
            for (int k = 0; k < BarTable.RailCount; k++)
                P("spot_" + k, BarTable.SpotX, Math.Clamp(BarTable.RailZ(k), BarTable.SpotZ0, BarTable.SpotZ1), cust);
        }

        static GameObject? Kit(Transform m, string name, Vec3 pos, Vec3 fit, float yaw, bool stretch = false)
            => Bld.Model(m, "bar/" + name, C + pos, fit, yaw, stretch);

        /// <summary>The kit bar over the code-made boxes (solid: they stop drawing). False when the kit isn't installed.</summary>
        static bool KitBar(Transform m, List<GameObject> solid)
        {
            if (Models.Load("bar/counter") == null)
                return false;
            HookBarMood();   // (CasinoRoom.BarMood.cs: the kit's glow and glassware tuned for the casino's bloom)
            foreach (var g in solid)
                foreach (var r in g.GetComponentsInChildren<Renderer>())
                    r.enabled = false;
            float bh = BarH, depth = BarD + 0.2f;
            // the counter: segments along its length, and its return
            const int segs = 4;
            float seg = (BarZ1 - BarZ0) / segs;
            for (int i = 0; i < segs; i++)
                Kit(m, "counter", new Vec3(BarX - 0.05f, 0, BarZ0 + seg * (i + 0.5f)), new Vec3(seg, bh, depth), KitFaceCustomers, true);
            float rl = RetX1 - (BarX + BarD * 0.5f);
            Kit(m, "counter", new Vec3(BarX + BarD * 0.5f + rl * 0.5f, 0, BarZ0 + BarD * 0.5f - 0.05f), new Vec3(rl, bh, depth), 180f, true);
            // the back bar: three shelf cabinets against the wall, rows of bottles on their upper shelves and on top
            float bz0 = BackZ0, bz1 = BackZ1, wallX = L.Half.X - 0.05f;
            const int units = 3;
            float unit = (bz1 - bz0) / units;
            string[] rows = { "liquor_shelf", "liquor_shelf2", "wine_shelf" };
            int row = 0;
            for (int i = 0; i < units; i++)
            {
                var sh = Kit(m, "back_cabinet", new Vec3(wallX - 0.32f, 0, bz0 + unit * (i + 0.5f)), new Vec3(unit - 0.04f, 0, 0), KitFaceCustomers);
                if (sh == null)
                    continue;
                var rot = Quaternion.Inverse(m.rotation) * sh.transform.rotation;
                var tops = new List<Vector3>();
                foreach (var t in sh.GetComponentsInChildren<Transform>())
                    if (t.name.StartsWith("slot_", System.StringComparison.Ordinal) && t.position.y - m.position.y > 1.3f)
                        tops.Add(t.position);
                var rb = Bounds(sh);
                tops.Add(new Vector3(rb.center.x, rb.max.y, rb.center.z));
                foreach (var at in tops)
                    Models.Place(m, "bar/" + rows[row++ % rows.Length], m.InverseTransformPoint(at), rot, new Vector3((unit - 0.04f) * 0.85f, 0f, 0f), false);
            }
            // on the counter: taps by the pouring spot, menus; over it: the hanging glass rack, pendants; behind: glassware,
            // the register on the return, a chalk board on the back wall above the shelves
            Kit(m, "taps", new Vec3(BarX + 0.27f, bh, 2.95f), new Vec3(0, 0.62f, 0), KitFaceStaff);
            // (the counter's front half is the mugs' lane: dressing stays on its back half)
            foreach (float mz in new[] { 0.6f, 4.3f, 6.3f })
                Kit(m, "menu", new Vec3(BarX + 0.25f, bh, mz), new Vec3(0, 0.26f, 0), KitFaceCustomers);
            // gothic touches for a vampire's bar: candles along the counter, a decanter of something very red by the taps
            foreach (float cz in new[] { -0.6f, 1.2f, 4.0f, 5.4f })   // (4.0: clear of the decanter, which its flame lit up white)
                Kit(m, "candle", new Vec3(BarX + 0.28f, bh, cz), new Vec3(0, 0.22f, 0), KitFaceCustomers);
            Kit(m, "decanter", new Vec3(BarX + 0.3f, bh, 3.45f), new Vec3(0, 0.28f, 0), KitFaceCustomers);
            Kit(m, "glass_rack", new Vec3(BarX + 0.1f, 2.05f, 5.0f), new Vec3(0, 1.45f, 0), KitFaceCustomers);
            Kit(m, "glassware", new Vec3(wallX - 0.4f, ShelfSlotY(m), 4.9f), new Vec3(0, 0.22f, 0), KitFaceCustomers);
            Kit(m, "register", new Vec3(RetX1 - 0.6f, bh, BarZ0 + 0.35f), new Vec3(0, 0.42f, 0), 0f);
            // the menu: the kit's chalk board on the back wall, bigger, with the drinks and prices chalked on (MenuBoard)
            Kit(m, "chalkboard", new Vec3(wallX - 0.02f, MenuY - MenuH * 0.5f, MenuZ), new Vec3(0, MenuH, 0), KitFaceCustomers);
            MenuBoard(m, wallX - 0.07f, false);
            Kit(m, "fridge", new Vec3(13.75f, 0, 6.15f), new Vec3(0, 0.95f, 0), KitFaceCustomers);
            foreach (float pz in new[] { -0.4f, 1.6f, 3.6f, 5.6f })
            {
                Kit(m, "pendant_long", new Vec3(BarX, 2.35f, pz), new Vec3(0, 3.4f, 0), 0f);
                PointLight(m, C + new Vec3(BarX, 1.75f, pz), new Rgba(1.0f, 0.7f, 0.42f), PendantLight, PendantRange);   // (below the shade: it lights the counter, not the shade; dim and warm, 2026-12-19)
            }
            Kit(m, "pendant_long", new Vec3(BarX + 1.4f, 2.35f, BarZ0 + 0.4f), new Vec3(0, 3.4f, 0), 0f);
            // the bar's name: LILITH'S in deep red neon (the casino's own neon; the kit has no fitting sign)
            float hx = L.Half.X;
            // the room's pool of light over the bar (CasinoRoom's _lights) gives way to the pendants: dim, warm, intimate
            var roomLight = (C + new Vec3(10.8f, 2.6f, 4.0f)).ToUnity();
            foreach (var l in m.GetComponentsInChildren<Light>(true))
                if (l.type == LightType.Point && (l.transform.localPosition - roomLight).sqrMagnitude < 0.01f)
                    l.intensity = BarRoomLight;
            Neon(m, SmuckoDome.Core.Casino.BarRules.BarName, C + new Vec3(hx - 0.05f, 4.1f, (bz0 + bz1) * 0.5f), 130, BarNeon, -90f).Named("EarlsSign");
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "--lilith-clearance") >= 0)
                KitClearance(m);
            return true;
        }

        /// <summary><c>--lilith-clearance</c> (a lab check with the kit drawn: its meshes only load where something draws): how
        /// close her walk paths (every pair of stations and spots, sampled every 5 cm) come to the kit's meshes that stand in
        /// her body's height (0.1-1.7 m), in plan: logs the worst clearance from her centre and the piece, "Lilith clearance:
        /// ... OK" when every sample keeps 0.25 m (her half-width).</summary>
        static void KitClearance(Transform m)
        {
            var boxes = new List<(string name, Bounds b)>();
            foreach (var r in m.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r is ParticleSystemRenderer || r.GetComponentInParent<SmuckoDome.Game.Entities.Lilith>() != null)
                    continue;
                var b = r.bounds;
                float y0 = b.min.y - m.position.y, y1 = b.max.y - m.position.y;
                if (y1 < 0.1f || y0 > 1.7f)
                    continue;
                var c = (b.center.ToGd() - C);
                if (c.X < 11.9f || c.X > 15.2f || c.Z < -1.8f || c.Z > 7.0f)
                    continue;   // (only the bar's own corner)
                boxes.Add((r.name, b));
            }
            var pts = new List<System.Numerics.Vector2>();
            foreach (var st in BarTable.Stations)
                pts.Add(new System.Numerics.Vector2(st.X, st.Z));
            for (float z = BarTable.SpotZ0; z <= BarTable.SpotZ1 + 1e-3f; z += 0.4f)
                pts.Add(new System.Numerics.Vector2(BarTable.SpotX, z));
            for (float x = 12.65f; x <= BarTable.AisleX1 + 1e-3f; x += 0.35f)
                pts.Add(new System.Numerics.Vector2(x, BarTable.SpotZ0));
            float worst = 9f;
            string at = "";
            int n = 0;
            foreach (var a in pts)
                foreach (var bb in pts)
                {
                    var path = BarTable.PathBetween(a, bb);
                    for (int k = 1; k < path.Count; k++)
                    {
                        int steps = System.Math.Max(1, (int)(System.Numerics.Vector2.Distance(path[k - 1], path[k]) / 0.05f));
                        for (int j = 0; j <= steps; j++)
                        {
                            var p = System.Numerics.Vector2.Lerp(path[k - 1], path[k], j / (float)steps);
                            var w = (C + new Vec3(p.X, 0, p.Y)).ToUnity();
                            n++;
                            foreach (var (name, b) in boxes)
                            {
                                float dx = Mathf.Max(0f, Mathf.Max(b.min.x - w.x, w.x - b.max.x));
                                float dz = Mathf.Max(0f, Mathf.Max(b.min.z - w.z, w.z - b.max.z));
                                float d = Mathf.Sqrt(dx * dx + dz * dz);
                                if (d < worst)
                                {
                                    worst = d;
                                    at = name + " at (" + p.X.ToString("0.00") + ", " + p.Y.ToString("0.00") + ")";
                                }
                            }
                        }
                    }
                }
            Debug.Log("Lilith clearance: " + n + " samples against " + boxes.Count + " kit meshes, worst " + worst.ToString("0.000") + " m (" + at + ") " + (worst >= 0.25f ? "OK" : "TOO CLOSE"));
        }

        /// <summary>The menu board on the back wall over the back bar (room space: its centre's height and z, its height).</summary>
        public const float MenuY = 3.05f, MenuZ = 3.05f, MenuH = 1.25f;

        /// <summary>The drinks and their prices on the back wall (2026-12-20: no drink buttons; players order by asking Lilith,
        /// and the board says what there is). Chalk on the kit's board, or on a code-made one (board: draw the board too).
        /// Visual only. The lines come from Core BarMenu.BoardLines.</summary>
        public static void MenuBoard(Transform m, float x, bool board)
        {
            if (!Bld.Draws)
                return;
            if (board)
            {
                Bld.Box(m, new Vec3(0.04f, MenuH, 1.15f), C + new Vec3(x + 0.04f, MenuY, MenuZ), new Rgba(0.08f, 0.09f, 0.08f), default, false);
                Bld.Box(m, new Vec3(0.05f, MenuH + 0.08f, 1.23f), C + new Vec3(x + 0.07f, MenuY, MenuZ), Wood.Darkened(0.3), default, false);
            }
            var n = new Vec3(-1, 0, 0);
            var chalk = new Rgba(0.93f, 0.9f, 0.82f);
            void Line(string text, float y, float z, double h, Rgba col)
            {
                var l = Bld.LabelText(m, text, C + new Vec3(x, y, z), 40, col, false, h / 40.0, 6, new Rgba(0.05f, 0.05f, 0.05f), 0.0, false);
                if (l != null)
                    l.transform.localRotation = WorldText.Facing(GdSpace.ToUnity(n), Vector3.up);
            }
            float top = MenuY + MenuH * 0.5f - 0.12f;
            Line(SmuckoDome.Core.Casino.BarRules.BarName + "  -  ASK LILITH", top, MenuZ, 0.075, new Rgba(1f, 0.45f, 0.5f));
            var rows = SmuckoDome.Core.Casino.BarRules.Drinks;
            float gap = (MenuH - 0.3f) / rows.Length;
            for (int i = 0; i < rows.Length; i++)
            {
                float y = top - 0.14f - i * gap;
                var d = rows[i];
                Line(d.Name, y, MenuZ - 0.18f, 0.058, chalk);
                Line(d.Price == 0 ? "FREE" : d.Price.ToString(), y, MenuZ + 0.42f, 0.058, new Rgba(1f, 0.82f, 0.4f));
            }
        }

        /// <summary>The back shelves' lowest shelf (their counter) height, from the first unit's slots; 1.0 without.</summary>
        static Bounds Bounds(GameObject g)
        {
            var rs = g.GetComponentsInChildren<Renderer>();
            var b = rs.Length > 0 ? rs[0].bounds : new Bounds(g.transform.position, Vector3.zero);
            foreach (var r in rs)
                b.Encapsulate(r.bounds);
            return b;
        }

        static float ShelfSlotY(Transform m)
        {
            foreach (var t in m.GetComponentsInChildren<Transform>())
                if (t.name == "slot_0")
                    return t.position.y - m.position.y;
            return 1.0f;
        }
    }
}
