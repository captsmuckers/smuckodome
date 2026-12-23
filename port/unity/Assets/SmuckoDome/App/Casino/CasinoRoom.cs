using System;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Bld = SmuckoDome.Game.World.Build;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// scripts/lobby/casino/layout.gd:201-487 (P4-CAS-12): SMUCKO'S static room, built on every peer by <see cref="Casino.Build"/>.
    /// A closed box far from the yard at <c>L.C</c> (walls up to a ceiling at <see cref="CeilH"/>, so the orbit camera stays
    /// inside), the stairs up to the exit landing, the slot bank's colliders, the roulette platform, the stage, the prize
    /// cage and the High Rollers board. The annexes (the Rec Room, the Back Room) and EARL'S bar are CAS-13
    /// (CasinoRoom.Wing / .BackRoom / .Decor).
    /// Every collider is built on every peer (the server's physics needs them); the visual-only parts (trim, neon, glow,
    /// lamps, lights) are built only when something draws (<see cref="Bld.Draws"/>: Godot skips them on the dedicated
    /// server). Adult theme: the text is the casino's own (SMUCKO'S, EARL'S, KARAOKE, PRIZES); no floor pads, every
    /// game is played on its machine's buttons (S-CBTN).
    /// Positions are Godot space relative to L.C (as layout.gd), passed to Build with L.C added.
    /// </summary>
    public static partial class CasinoRoom
    {
        // ------------------------------------------------------------------ layout.gd constants the room uses (room space)

        public const float WallH = 3.2f;              // :28 the panelled + papered part of the walls
        public const float CeilH = 10.6f;             // :29
        public const float RampX = 1.5f, RampZ0 = 5.4f, RampZ1 = 10.4f;   // :37-39
        public const int SlotN = 4;                   // :48
        public static readonly float SlotMid = (float)(L.SlotZ0 + L.SlotGap * (SlotN - 1) * 0.5);   // :49
        public static readonly float[] PachZ = { -10.2f, -8.6f, -7.0f };   // :57
        public static readonly Vec3 Cage = new Vec3(-8.5f, 0, -10.6f);     // :59
        public static readonly Vec3 Cashier = new Vec3(-5.1f, 0, -11.5f);  // :61
        public static readonly Vec3 Stage = new Vec3(-1.0f, 0, -10.6f);    // :63
        public static readonly Vec3 StageSize = new Vec3(6.0f, 0.4f, 2.6f);
        public static readonly Vec3 HighRollers = new Vec3(5.0f, 0, -11.75f);
        public static readonly Vec3 Peg = new Vec3(11.7f, 0, -10.6f);      // :69
        public static readonly Vec3 Wheel = new Vec3(0, 0, -4.6f);         // :71
        public const float PlatformR = 2.7f, PlatformH = 0.6f, WheelR = 2.0f;
        public static readonly Vec3 RouTable = new Vec3(0, 0, 0.6f);       // :77
        public static readonly Vec2 RouSize = new Vec2(6.2f, 1.5f);
        public static readonly Vec3 Spin = new Vec3(-14.55f, 2.0f, 8.9f);  // :80
        public const float SpinR = 1.75f;
        // LILITH'S (2026-12-20, the owner: "her bar is a gothic vampire lounge... move it into its own room"): EARL'S old bar
        // (layout.gd:88-100, against the main room's east wall) moved LoungeDx east into THE LOUNGE (CasinoRoom.Lounge.cs), its
        // back bar on the lounge's east wall, smaller (5 stools, no return) and narrower, Lilith in the same place behind it
        /// <summary>How far east (+x) the bar moved from EARL'S spot by the main room's east wall.</summary>
        public const float LoungeDx = 10f;
        /// <summary>THE LOUNGE (room space): its floor x LoungeX0..LoungeX1 (east of the main room's east wall), z LoungeZ0..LoungeZ1,
        /// its ceiling; the doorway from the casino floor in the main room's east wall (z LdoorZ0..LdoorZ1, LdoorH high).</summary>
        public const float LoungeX0 = 15.4f, LoungeX1 = 25.0f, LoungeZ0 = -5.0f, LoungeZ1 = 9.0f, LoungeCeil = 5.0f, LdoorZ0 = 0.8f, LdoorZ1 = 3.2f, LdoorH = 3.0f;
        /// <summary>The counter (its middle x BarX, BarD deep, from BarZ0 to BarZ1, BarH high), the back cabinets' middle (ShelfX)
        /// and their run (BackZ0..BackZ1), where a customer stands at the counter (PatronX), Earl's stand-in (EarlX). The
        /// counter's back face is BarX + BarD / 2 = 22.0, 0.45 m in front of Lilith's feet, as before.</summary>
        public const float BarX = 21.75f, BarZ0 = -0.5f, BarZ1 = 4.5f, BarH = 1.1f, BarD = 0.5f, EarlX = 12.9f + LoungeDx,
            ShelfX = 14.65f + LoungeDx, BackZ0 = -0.35f, BackZ1 = 4.35f, PatronX = 20.8f;
        /// <summary>The bartender's feet: just behind the counter (its back is BarX + BarD / 2 = 22.0), facing the customers.</summary>
        public const float LilithX = 12.3f + LoungeDx;
        /// <summary>The back bar's wall (the lounge's east wall, room x).</summary>
        public const float BackWallX = LoungeX1;
        public static readonly Vec3 Pit = new Vec3(-9.4f, 0, 16.9f);       // :103 (the Back Room's craps pit)
        public static readonly Vec2 PitSize = new Vec2(6.0f, 3.0f);
        public static readonly Vec3 Bj = new Vec3(-7.4f, 0, 7.0f);         // :106
        public const float BjR = 1.5f;
        // THE REC ROOM (:111-121)
        public const float ArchX0 = 4.5f, ArchX1 = 10.0f, ArchH = 3.0f;
        public static readonly Vec3 Hilo = new Vec3(3.0f, 0, 15.8f), Keno = new Vec3(3.0f, 0, 21.2f), Climb = new Vec3(14.6f, 0, 15.8f),
            Cross = new Vec3(14.6f, 0, 21.2f), Balloon = new Vec3(8.8f, 0, 27.1f);
        // THE BACK ROOM (:123-133)
        public const float BdoorX0 = -6.6f, BdoorX1 = -3.0f, BdoorH = 3.0f;
        public const float TrackZ = 26.0f, TrackX0 = -4.4f, TrackX1 = -13.4f, TrackH = 0.95f;

        public static readonly Rgba Carpet = new Rgba(0.52f, 0.15f, 0.2f), CarpetGold = new Rgba(0.78f, 0.6f, 0.25f),
            Panel = new Rgba(0.46f, 0.28f, 0.17f), Wallpaper = new Rgba(0.27f, 0.43f, 0.36f), Felt = new Rgba(0.08f, 0.42f, 0.36f),
            Brass = new Rgba(0.85f, 0.65f, 0.3f), Counter = new Rgba(0.55f, 0.38f, 0.22f);
        static readonly Rgba Earth = new Rgba(0.3f, 0.22f, 0.16f), Plaster = new Rgba(0.36f, 0.25f, 0.23f), Ceiling = new Rgba(0.23f, 0.16f, 0.14f),
            Tin = new Rgba(0.42f, 0.3f, 0.2f), Cable = new Rgba(0.1f, 0.1f, 0.1f);

        static Vec3 C => L.C;

        // ------------------------------------------------------------------ build

        /// <summary>layout.gd:256-268 build / build_steps: the main room, the stairs, EARL'S, the slot bank, the roulette
        /// platform, the corners, then THE REC ROOM and THE BACK ROOM (CAS-13).</summary>
        public static void BuildAll(Transform m)
        {
            foreach (var st in BuildSteps(m))   // (the same parts a client builds a frame at a time: Casino.Throttle.cs)
                st.Run();
        }

        /// <summary>layout.gd:303-363 _room: the carpet on its slab, the panelled walls (the south one with the Rec Room's
        /// archway and the Back Room's doorway left open), the upper walls and the ceiling (a closed box), the lamps.</summary>
        static void Room(Transform m)
        {
            float hx = L.Half.X, hz = L.Half.Y, t = 0.4f;
            Solid(m, new Vec3(hx * 2 + 0.8f, 1.0f, hz * 2 + 0.8f), C + new Vec3(0, -0.5f, 0), Carpet);
            VBox(m, new Vec3(hx * 2 + 8.0f, 0.4f, hz * 2 + 8.0f), C + new Vec3(0, -1.25f, 0), Earth);
            // walls: wood panelling below, green wallpaper above, dark plaster up to the ceiling
            foreach (float s in new[] { -1f, 1f })
            {
                XWall(m, new Vec3(hx * 2 + t * 2, 1.1f, t), C + new Vec3(0, 0.55f, s * (hz + t * 0.5f)), Panel);
                XWall(m, new Vec3(hx * 2 + t * 2, WallH - 1.1f, t), C + new Vec3(0, 1.1f + (WallH - 1.1f) * 0.5f, s * (hz + t * 0.5f)), Wallpaper);
                ZWall(m, s, new Vec3(t, 1.1f, hz * 2), C + new Vec3(s * (hx + t * 0.5f), 0.55f, 0), Panel);
                ZWall(m, s, new Vec3(t, WallH - 1.1f, hz * 2), C + new Vec3(s * (hx + t * 0.5f), 1.1f + (WallH - 1.1f) * 0.5f, 0), Wallpaper);
            }
            float up = CeilH - WallH;
            foreach (float s in new[] { -1f, 1f })
            {
                Solid(m, new Vec3(hx * 2 + t * 2, up + 0.2f, t), C + new Vec3(0, WallH + up * 0.5f, s * (hz + t * 0.5f)), Plaster);
                ZWall(m, s, new Vec3(t, up + 0.2f, hz * 2 + t * 2), C + new Vec3(s * (hx + t * 0.5f), WallH + up * 0.5f, 0), Plaster);
            }
            Solid(m, new Vec3(hx * 2 + t * 4, t, hz * 2 + t * 4), C + new Vec3(0, CeilH + t * 0.5f, 0), Ceiling);
            if (!Bld.Draws)
                return;
            RoomSight.Watch(m);
            CarpetFloor(m, MainLook, -hx, hx, -hz, hz);
            Fuse(m, 12f, t => Coffers(t, MainLook, -hx, hx, -hz, hz));
            Fuse(m, 6.4f, MainWalls);
            CeilingFan(m);
            foreach (var (pl, yaw) in new[] { (new Vec3(-11.0f, 0, 11.3f), 20f), (new Vec3(-14.3f, 0, -11.3f), 140f), (new Vec3(8.5f, 0, -11.3f), 250f), (new Vec3(14.2f, 0, 11.2f), 75f), (new Vec3(-14.3f, 0, 0.6f), 310f) })
                Palm(m, pl, yaw);
            CasinoSigns.Pic(m, "smuckos", C + new Vec3(-1.0f, 3.2f, -hz + 0.17f), 1.25f, 0f);
            Pools(m, MainPools);   // (CasinoRoom.Light.cs)
        }

        /// <summary>A wall piece along z on the west (s -1) or east (s 1) side: on the east wall it leaves THE LOUNGE's doorway
        /// open (z LdoorZ0..LdoorZ1, LdoorH high; CasinoRoom.Lounge.cs).</summary>
        static void ZWall(Transform m, float s, Vec3 size, Vec3 pos, Rgba col)
        {
            void Piece(Vec3 sz, Vec3 at)
            {
                Solid(m, sz, at, col);
            }
            var d = pos - C;
            float bot = pos.Y - size.Y * 0.5f, top = pos.Y + size.Y * 0.5f;
            if (s < 0 || bot >= LdoorH)
            {
                Piece(size, pos);
                return;
            }
            float z0 = d.Z - size.Z * 0.5f, z1 = d.Z + size.Z * 0.5f;
            if (LdoorZ0 - z0 > 0.01f)
                Piece(new Vec3(size.X, size.Y, LdoorZ0 - z0), C + new Vec3(d.X, pos.Y - C.Y, (z0 + LdoorZ0) * 0.5f));
            if (top > LdoorH)   // (over the opening)
                Piece(new Vec3(size.X, top - LdoorH, LdoorZ1 - LdoorZ0), C + new Vec3(d.X, (LdoorH + top) * 0.5f, (LdoorZ0 + LdoorZ1) * 0.5f));
            if (z1 - LdoorZ1 > 0.01f)
                Piece(new Vec3(size.X, size.Y, z1 - LdoorZ1), C + new Vec3(d.X, pos.Y - C.Y, (LdoorZ1 + z1) * 0.5f));
        }

        /// <summary>In the casino: CasinoLayout.Inside (the main room, the Rec Room, the Back Room) or THE LOUNGE. Core's zones are
        /// the Godot layout's (golden-tested); the lounge is the port's own room, so every Unity check of "inside" asks here.</summary>
        public static bool InCasino(Vec3 pos) => L.Inside(pos) || InLounge(pos);

        /// <summary>In THE LOUNGE (world position): its floor plus half a metre into the walls (as Core's rooms), from its
        /// doorway in the main room's east wall in.</summary>
        public static bool InLounge(Vec3 pos)
        {
            var d = pos - C;
            return d.X > L.Half.X + 0.3f && d.X < LoungeX1 + 0.5f && d.Z > LoungeZ0 - 0.5f && d.Z < LoungeZ1 + 0.5f && d.Y > -3.0f && d.Y < 14.0f;
        }

        /// <summary>What gets through between THE LOUNGE and the rest of the casino, from the floor (its doorway hangs in heavy drapes) and from the
        /// Back Room (two walls away: its derby bell rings every minute).</summary>
        public const float FloorThrough = 0.10f, BackThrough = 0.02f;

        /// <summary>How much of a sound made at pos reaches somebody who is this far into the lounge (0 outside it, 1 inside), by the
        /// rooms' own boxes.</summary>
        public static float SoundThrough(Vec3 pos, float inLounge)
        {
            if (InLounge(pos))
                return FloorThrough + (1f - FloorThrough) * inLounge;
            if (!L.Inside(pos))
                return 1f;
            float w = L.InBack(pos) ? BackThrough : FloorThrough;
            return 1f - (1f - w) * inLounge;
        }

        /// <summary>layout.gd:367-389 _xwall: a wall piece along x; on the south wall it leaves the Back Room's doorway and the
        /// Rec Room's archway open.</summary>
        static void XWall(Transform m, Vec3 size, Vec3 pos, Rgba col)
        {
            var d = pos - C;
            float bot = pos.Y - size.Y * 0.5f, top = pos.Y + size.Y * 0.5f;
            var gaps = new[] { (BdoorX0, BdoorX1, BdoorH), (ArchX0, ArchX1, ArchH) };
            void Piece(Vec3 sz, Vec3 at)
            {
                Solid(m, sz, at, col);
            }
            if (d.Z < L.Half.Y - 0.5f || bot >= MathF.Max(ArchH, BdoorH))
            {
                Piece(size, pos);
                return;
            }
            float x = d.X - size.X * 0.5f, x1 = d.X + size.X * 0.5f;
            foreach (var (g0, g1, gh) in gaps)
            {
                if (g0 - x > 0.01f)
                    Piece(new Vec3(g0 - x, size.Y, size.Z), C + new Vec3((x + g0) * 0.5f, pos.Y, d.Z));
                if (top > gh)   // (over the opening)
                    Piece(new Vec3(g1 - g0, top - gh, size.Z), C + new Vec3((g0 + g1) * 0.5f, (gh + top) * 0.5f, d.Z));
                x = g1;
            }
            if (x1 - x > 0.01f)
                Piece(new Vec3(x1 - x, size.Y, size.Z), C + new Vec3((x + x1) * 0.5f, pos.Y, d.Z));
        }

        /// <summary>layout.gd:392-415 _stairs: the ramp up to the landing (Build.ramp as a slanted slab), its painted
        /// steps, the brass hand rails and the solid side walls, the landing, the exit door and its EXIT light.</summary>
        static void Stairs(Transform m)
        {
            float ln = RampZ1 - RampZ0, rise = (float)L.LandingY;
            float ang = MathF.Atan2(rise, ln), slope = MathF.Sqrt(ln * ln + rise * rise), th = 0.2f, angD = -ang * 180f / MathF.PI;
            var mid = C + new Vec3(0, rise * 0.5f, (RampZ0 + RampZ1) * 0.5f) - new Vec3(0, MathF.Cos(ang), -MathF.Sin(ang)) * (th * 0.5f);
            Bld.Box(m, new Vec3(RampX * 2, th, slope), mid, Panel, new Vec3(angD, 0, 0)).Named("Ramp").Unseen();
            Bld.Box(m, new Vec3(RampX * 2 + 1.0f, rise, L.Half.Y - RampZ1), C + new Vec3(0, rise * 0.5f, (RampZ1 + L.Half.Y) * 0.5f), Panel).Unseen();
            Fuse(m, 100f, StairsLook);   // (CasinoRoom.Dressing.cs: treads, runner, rails)
            foreach (float sx in new[] { -1f, 1f })
            {
                Bld.Collider(m, new Vec3(0.15f, 1.2f, ln), C + new Vec3(sx * (RampX + 0.1f), rise * 0.5f + 0.4f, (RampZ0 + RampZ1) * 0.5f));
            }
            VBox(m, new Vec3(1.6f, 2.4f, 0.12f), C + new Vec3(0, rise + 1.2f, L.Half.Y - 0.05f), new Rgba(0.35f, 0.16f, 0.1f));
            CasinoSigns.Exit(m, C + new Vec3(0, rise + 2.75f, L.Half.Y - 0.08f), 0.95f, 180f);
        }

        /// <summary>layout.gd:455-487 _corners: the karaoke stage (mic, disco ball), the prize cage, the High Rollers board.
        /// (The standing cast is gone, 2026-12-04, the owner; only Earl stays, behind his bar.)</summary>
        static void Corners(Transform m)
        {
            Bld.Box(m, StageSize, C + Stage + new Vec3(0, StageSize.Y * 0.5f, 0), new Rgba(0.15f, 0.12f, 0.2f)).Unseen();
            StageLook(m);   // (CasinoRoom.Dressing.cs)
            CasinoSigns.Pic(m, "karaoke", C + Stage + new Vec3(0, 1.7f, -StageSize.Z * 0.5f + 0.05f), 0.85f, 0f);
            CageFront(m);   // (CasinoRoom.Cage.cs)
            BoardLook(m);   // (casino.gd fills its text: CAS-24)
        }

        // ------------------------------------------------------------------ helpers (layout.gd glow / neon / npc; decor.gd mesh helpers)

        /// <summary>A visual-only box (no collider; nothing on a server that doesn't draw).</summary>
        public static GameObject? VBox(Transform p, Vec3 size, Vec3 pos, Rgba col, Vec3 rotDeg = default)
            => Bld.Draws ? Bld.Box(p, size, pos, col, rotDeg, false) : null;

        /// <summary>A visual-only cylinder (radius, height as Build.cyl).</summary>
        public static GameObject? VCyl(Transform p, float r, float h, Vec3 pos, Rgba col, Vec3 rotDeg = default)
            => Bld.Draws ? Bld.Cyl(p, r, h, pos, col, rotDeg, false) : null;

        /// <summary>decor.gd cyl(r_top, r_bot, h): a tapered cylinder, drawn as a straight one of the mean radius.</summary>
        public static GameObject? Taper(Transform p, float rTop, float rBot, float h, Vec3 pos, Rgba col, Vec3 rotDeg = default)
            => VCyl(p, (rTop + rBot) * 0.5f, h, pos, col, rotDeg);

        /// <summary>decor.gd ball: a sphere (squash: its height / its width).</summary>
        public static GameObject? Ball(Transform p, float r, Vec3 pos, Rgba col, float squash = 1f)
        {
            if (!Bld.Draws)
                return null;
            var g = SmuckoDome.Game.World.Mats.Prim(PrimitiveType.Sphere);
            g.name = "ball";
            UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(p, false);
            g.transform.localPosition = pos.ToUnity();
            g.transform.localScale = new Vector3(r * 2f, r * 2f * squash, r * 2f);
            SmuckoDome.Game.World.Mats.SetColor(g.GetComponent<Renderer>(), col.ToUnity());
            return g;
        }

        /// <summary>decor.gd ring (a torus): drawn as a thin flat disc of the outer radius.</summary>
        public static GameObject? Ring(Transform p, float rIn, float rOut, Vec3 pos, Rgba col, Vec3 rotDeg = default)
            => VCyl(p, rOut, Math.Max(0.01f, rOut - rIn), pos, col, rotDeg);

        /// <summary>layout.gd:220-231 glow: a box that glows (neon tubes, bulbs, screens). No shadow.</summary>
        public static GameObject? Glow(Transform p, Vec3 size, Vec3 pos, Rgba col, float energy = 2f, Vec3 rotDeg = default)
        {
            var g = VBox(p, size, pos, col, rotDeg);
            if (g != null)
                Shade(g, 0.6f, 0f, energy);
            return g;
        }

        /// <summary>decor.gd mat: shade a drawn part like the thing it is (rough leather, shiny brass, a bit of glow).
        /// (Alpha: drawn opaque for now.)</summary>
        public static void Shade(GameObject? g, float rough, float metal = 0f, float emit = 0f)
        {
            if (g == null)
                return;
            var r = g.GetComponent<Renderer>();
            if (r == null)
                return;
            var mt = r.material;
            if (mt.HasProperty("_Smoothness"))
                mt.SetFloat("_Smoothness", 1f - rough);
            if (mt.HasProperty("_Metallic"))
                mt.SetFloat("_Metallic", metal);
            if (emit > 0f)
            {
                mt.EnableKeyword("_EMISSION");
                mt.SetColor("_EmissionColor", mt.color * emit);
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        /// <summary>layout.gd:247-253 neon: bright text on the wall (yaw: Godot degrees): colour x 1.5, outline 6 in the
        /// colour x 0.3, one-sided, and a glow round the letters (Godot's bloom on the unshaded label).</summary>
        public static GameObject? Neon(Transform p, string text, Vec3 pos, int size, Rgba col, float yaw = 0f)
        {
            var l = Bld.LabelText(p, text, pos, size, new Rgba(col.R * 1.5f, col.G * 1.5f, col.B * 1.5f), false, SmuckoDome.Game.World.WorldText.DefaultPx,
                6, new Rgba(col.R * 0.3f, col.G * 0.3f, col.B * 0.3f), yaw, false);
            if (l == null)
                return null;
            l.Glow = 1;
            return l.gameObject;
        }

        /// <summary>layout.gd:257-263 npc: a standing character (visual only).</summary>
        public static GameObject? Npc(Transform p, string look, Vec3 pos, float yaw, float h = 1.6f)
            => Bld.Draws ? Bld.Model(p, "characters/" + look, pos, new Vec3(0, h, 0), yaw) : null;

        /// <summary>A warm pool of light, no shadows (the rooms' OmniLight3Ds; none on a headless peer).</summary>
        /// <param name="notHer">Leaves Lilith out: an object takes eight lights at most, and with more in reach they swap from one
        /// frame to the next as she walks (her face went dark for good parts of the bar).</param>
        public static void PointLight(Transform p, Vec3 pos, Rgba col, float energy, float range, bool notHer = false)
        {
            if (!Bld.Draws)
                return;
            var g = new GameObject("light");
            g.transform.SetParent(p, false);
            g.transform.localPosition = pos.ToUnity();
            var l = g.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col.ToUnity();
            l.intensity = energy;
            l.range = range;
            l.shadows = LightShadows.None;
            if (notHer)
                l.cullingMask = ~(1 << SmuckoDome.Game.World.PlanarMirror.HiddenLayer);
        }

        /// <summary>A collider whose look is another's: its own box isn't drawn.</summary>
        public static void Unseen(this GameObject? g)
        {
            if (g != null && Bld.Draws)
                g.GetComponent<Renderer>().enabled = false;
        }

        static GameObject? Named(this GameObject? g, string name)
        {
            if (g != null)
                g.name = name;
            return g;
        }
    }
}
