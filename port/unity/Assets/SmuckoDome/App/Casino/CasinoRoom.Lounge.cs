using System;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// THE LOUNGE, LILITH'S own room (2026-12-20, the owner: "her bar is a gothic vampire lounge... move it into its own room in
    /// the casino, with darker lighting", its own music). East of the main room, through a doorway in its east wall (the old bar's
    /// spot, now casino floor): a gothic arch with heavy red drapes and the LILITH'S neon over it. Inside (room space x 15.4-25,
    /// z -5..9, a 5 m ceiling): red-gold Victorian wallpaper over dark wainscot, a dark wood floor with a blood-red runner to the
    /// bar, a chandelier and wall sconces, candles, paintings; the bar in its alcove on the east wall (CasinoRoom.Decor BuildBar:
    /// its back bar of three gothic bays, the bottle walls glowing red and amber, the mirror in the middle that shows everyone
    /// but her: Game/World/PlanarMirror), THE SNUG's red velvet booth and three velvet armchairs round a royal table (north),
    /// the pool table and a dartboard, a drink ledge under paintings, the lounge's own jukebox (south: LoungeTable), a Cheval
    /// mirror and a vanity by the north wall (both reflect). Every wall, the floor and the ceiling collide on every peer; the dressing is drawn only
    /// where something draws, from the gothic packs (Resources/Models/lounge, Editor/ThirdPartySetup.Lounge.cs) or, without
    /// them, from shapes.
    /// </summary>
    public static partial class CasinoRoom
    {
        static readonly Rgba Wainscot = new Rgba(0.09f, 0.045f, 0.035f), LoungePaper = new Rgba(0.26f, 0.04f, 0.06f), LoungeFloor = new Rgba(0.08f, 0.05f, 0.045f),
            LoungeCeilCol = new Rgba(0.045f, 0.03f, 0.035f), Gilt = new Rgba(0.62f, 0.45f, 0.2f);

        /// <summary>The longest wall panel (m) and floor tile: each lit by its own nearest lights.</summary>
        const float WallPanel = 2.4f;

        /// <summary>The lounge's chandelier (room space; it hangs from the ceiling over the middle of the floor).</summary>
        public static readonly Vec3 Chandelier = new Vec3(18.9f, 0, 2.0f);
        /// <summary>The lounge's light (2026-12-21, the owner: the sources glowed but didn't light the room): the chandelier,
        /// the floor's fills (<see cref="FloorFill"/>), the sconces' warm pools on the wallpaper, the low red ambient (Casino.Hud's
        /// LoungeEnv); the sources themselves are toned down (CasinoRoom.BarMood: no blown-out dots).</summary>
        public const float ChandelierLight = 5.0f, SconceLight = 2.4f;

        /// <summary>The room: the floor slab, the walls (the west one is the main room's east wall, with the doorway), the
        /// ceiling, then its look and its lights.</summary>
        public static void BuildLounge(Transform m)
        {
            float x0 = LoungeX0, x1 = LoungeX1, z0 = LoungeZ0, z1 = LoungeZ1, h = LoungeCeil, t = 0.4f;
            float w = x1 - x0, d = z1 - z0, xc = (x0 + x1) * 0.5f, zc = (z0 + z1) * 0.5f;
            var floor = Bld.Box(m, new Vec3(w + 0.8f, 1.0f, d + 0.8f), C + new Vec3(xc, -0.5f, zc), LoungeFloor);
            floor.name = "LoungeFloor";
            foreach (float s in new[] { -1f, 1f })
                Bld.Box(m, new Vec3(w + t * 2, h + 0.2f, t), C + new Vec3(xc, h * 0.5f, s < 0 ? z0 - t * 0.5f : z1 + t * 0.5f), LoungePaper).name = "LoungeWall";
            Bld.Box(m, new Vec3(t, h + 0.2f, d + t * 2), C + new Vec3(x1 + t * 0.5f, h * 0.5f, zc), LoungePaper).name = "LoungeWall";
            // the doorway's west side above the main room's 3.2 m panelling: the main room's wall carries on up there
            Bld.Box(m, new Vec3(w + t * 2, t, d + t * 2), C + new Vec3(xc, h + t * 0.5f, zc), LoungeCeilCol).name = "LoungeCeiling";
            if (!Bld.Draws)
                return;
            HookBarMood();   // (CasinoRoom.BarMood.cs: the gothic packs' candles, chandelier and sconces tuned for the room's bloom)
            // the floor drawn in 2 m tiles over the slab (lit per tile: see WallPanel), dark wood, warm
            foreach (var r in floor.GetComponentsInChildren<Renderer>())
                r.enabled = false;
            for (float fx = x0; fx < x1 - 0.01f; fx += 2.0f)
                for (float fz = z0; fz < z1 - 0.01f; fz += 2.0f)
                {
                    float tw = MathF.Min(2.0f, x1 - fx), td = MathF.Min(2.0f, z1 - fz);
                    var tile = VBox(m, new Vec3(tw, 0.01f, td), C + new Vec3(fx + tw * 0.5f, 0f, fz + td * 0.5f), LoungeFloor);
                    Shade(tile, 0.55f);
                    Dress.Skin(tile, "lounge_floor", 1.0f, new Color(0.9f, 0.62f, 0.5f) * 2.2f);   // (2.2: the pack's dark brown is near black under ACES)
                }
            LoungeWalls(m);
            LoungeDoorway(m);
            LoungeDecor(m);
            LoungeLights(m);
        }

        /// <summary>The walls' look: dark wainscot to 1.1 m with a gilt rail, Victorian wallpaper over it, a crown moulding; the
        /// lounge side of the main room's east wall gets the same (round the doorway). Beams across the dark ceiling.</summary>
        static void LoungeWalls(Transform m)
        {
            float x0 = LoungeX0, x1 = LoungeX1, z0 = LoungeZ0, z1 = LoungeZ1, h = LoungeCeil;
            // (each wall: from -> to along its face, the face's inward normal; the west one has the doorway)
            void Face(Vec3 a, Vec3 b, Vec3 inward, float gap0 = 0f, float gap1 = 0f)
            {
                var along = Vec3.Normalize(b - a);
                bool alongZ = MathF.Abs(along.Z) > 0.5f;
                float len = Vec3.Distance(a, b);
                void Span(float u0, float u1)
                {
                    if (u1 - u0 < 0.02f)
                        return;
                    // (in panels of at most WallPanel m: URP's forward path lights each renderer with its few nearest lights only,
                    // so one long wall box took 4 of the room's 20 lights and stayed black under the rest; two wallpaper tiles a
                    // panel, so the pattern runs on across the joins)
                    if (u1 - u0 > WallPanel + 0.05f)
                    {
                        Span(u0, u0 + WallPanel);
                        Span(u0 + WallPanel, u1);
                        return;
                    }
                    var mid = a + along * ((u0 + u1) * 0.5f);
                    float l = u1 - u0;
                    Vec3 Sz(float th, float hy) => alongZ ? new Vec3(th, hy, l) : new Vec3(l, hy, th);
                    var wain = VBox(m, Sz(0.05f, 1.1f), C + mid + inward * 0.025f + new Vec3(0, 0.55f, 0), Wainscot);
                    Shade(wain, 0.45f);
                    Dress.Skin(wain, "lounge_baseboard", 1.2f);
                    Shade(VBox(m, Sz(0.08f, 0.06f), C + mid + inward * 0.04f + new Vec3(0, 1.12f, 0), Gilt), 0.3f, 0.8f);
                    var paper = VBox(m, Sz(0.02f, h - 1.15f - 0.25f), C + mid + inward * 0.01f + new Vec3(0, 1.15f + (h - 1.4f) * 0.5f, 0), LoungePaper);
                    Dress.Skin(paper, "lounge_wallpaper", 1.2f);
                    Shade(VBox(m, Sz(0.12f, 0.25f), C + mid + inward * 0.06f + new Vec3(0, h - 0.125f, 0), Wainscot), 0.4f);
                    Shade(VBox(m, Sz(0.06f, 0.14f), C + mid + inward * 0.03f + new Vec3(0, 0.07f, 0), new Rgba(0.04f, 0.025f, 0.02f)), 0.4f);   // (the skirting)
                }
                if (gap1 > gap0)
                {
                    Span(0f, gap0);
                    Span(gap1, len);
                    // over the doorway: paper above the arch's height
                    var mid = a + along * ((gap0 + gap1) * 0.5f);
                    float l = gap1 - gap0, top = LdoorH;
                    var p = VBox(m, alongZ ? new Vec3(0.02f, h - top, l) : new Vec3(l, h - top, 0.02f), C + mid + inward * 0.01f + new Vec3(0, top + (h - top) * 0.5f, 0), LoungePaper);
                    Dress.Skin(p, "lounge_wallpaper", 1.2f);
                }
                else
                    Span(0f, len);
            }
            Face(new Vec3(x0, 0, z0), new Vec3(x0, 0, z1), new Vec3(1, 0, 0), LdoorZ0 - z0, LdoorZ1 - z0);
            Face(new Vec3(x0, 0, z0), new Vec3(x1, 0, z0), new Vec3(0, 0, 1));
            Face(new Vec3(x0, 0, z1), new Vec3(x1, 0, z1), new Vec3(0, 0, -1));
            // the east wall: north and south of the bar's alcove (the back bar covers the rest)
            Face(new Vec3(x1, 0, z0), new Vec3(x1, 0, AlcoveZ0 - AlcoveT), new Vec3(-1, 0, 0));
            Face(new Vec3(x1, 0, AlcoveZ1 + AlcoveT), new Vec3(x1, 0, z1), new Vec3(-1, 0, 0));
            // the ceiling's dark beams, across the room
            for (int i = 1; i < 5; i++)
                Shade(VBox(m, new Vec3(0.22f, 0.24f, z1 - z0), C + new Vec3(x0 + (x1 - x0) * i / 5f, h - 0.12f, (z0 + z1) * 0.5f), Wainscot), 0.5f);
            // a blood-red runner from the doorway to the bar, a gilt edge
            float rz = (LdoorZ0 + LdoorZ1) * 0.5f, rx0 = x0 + 0.1f, rx1 = BarX - BarD * 0.5f - 1.6f;
            Shade(VBox(m, new Vec3(rx1 - rx0, 0.012f, 1.5f), C + new Vec3((rx0 + rx1) * 0.5f, 0.006f, rz), Gilt.Darkened(0.4)), 0.8f);
            Shade(VBox(m, new Vec3(rx1 - rx0 - 0.1f, 0.014f, 1.36f), C + new Vec3((rx0 + rx1) * 0.5f, 0.007f, rz), BloodRed), 0.9f);
        }

        /// <summary>The gothic doorway (both faces of the main room's east wall): stone pilasters, a pointed arch over them, heavy
        /// red drapes tied back on the lounge side and a pelmet; the LILITH'S neon over the arch on the casino side.</summary>
        static void LoungeDoorway(Transform m)
        {
            float wx = L.Half.X, t = 0.4f, zc = (LdoorZ0 + LdoorZ1) * 0.5f, half = (LdoorZ1 - LdoorZ0) * 0.5f;
            foreach (float face in new[] { wx - 0.06f, wx + t + 0.06f })
            {
                float out_ = face < wx + 0.2f ? -1f : 1f;
                foreach (float s in new[] { -1f, 1f })
                {
                    float pz = zc + s * (half + 0.12f);
                    Shade(VBox(m, new Vec3(0.14f, 2.55f, 0.3f), C + new Vec3(face, 1.275f, pz), Stone), 0.85f);
                    Shade(VBox(m, new Vec3(0.2f, 0.16f, 0.4f), C + new Vec3(face + out_ * 0.02f, 0.08f, pz), Stone.Darkened(0.2)), 0.85f);
                    Shade(VBox(m, new Vec3(0.2f, 0.14f, 0.38f), C + new Vec3(face + out_ * 0.02f, 2.6f, pz), Stone.Darkened(0.1)), 0.85f);
                }
                PointedArch(m, new Vec3(face, 0, zc), half + 0.12f, 2.65f, 1.15f, 0.28f, 0.16f, Stone);
            }
            // the opening's square top corners, outside the arch's ribs: filled in stone (the doorway reads pointed)
            foreach (float s in new[] { -1f, 1f })
                for (int k = 0; k < 3; k++)
                {
                    float bz = zc + s * (half - 0.08f - k * 0.13f), bh = 0.42f - k * 0.13f;
                    Shade(VBox(m, new Vec3(t + 0.1f, bh, 0.16f), C + new Vec3(wx + t * 0.5f, LdoorH - bh * 0.5f, bz), Stone), 0.85f);
                }
            // the casino side: her signature in red neon over the arch (CasinoRoom.LilithSign.cs)
            LilithSign(m, C + new Vec3(wx - 0.02f, 4.2f, zc));
            // the lounge side: heavy red velvet drapes either side of the opening, tied back, and a pelmet across
            float lx = wx + t + 0.12f;
            foreach (float s in new[] { -1f, 1f })
            {
                float pz = zc + s * (half + 0.42f);
                if (Bld.Model(m, "lounge/drape", C + new Vec3(lx, 0, pz), new Vec3(0, LdoorH + 0.1f, 0), -90.0) == null)
                    CodeDrape(m, C + new Vec3(lx, 0, pz), LdoorH + 0.1f, 0.62f);
                Shade(VBox(m, new Vec3(0.06f, 0.05f, 0.5f), C + new Vec3(lx + 0.02f, 1.1f, pz - s * 0.05f), Gilt), 0.3f, 0.8f);   // (the tie-back)
            }
            Shade(VBox(m, new Vec3(0.12f, 0.42f, LdoorZ1 - LdoorZ0 + 1.9f), C + new Vec3(lx, LdoorH + 0.42f, zc), BloodRed), 0.7f);
            // (only the bar's mirror sees this: the curtain drawn across, so the glass shows her room and not the casino's screens)
            var drawn = new GameObject("mirror_curtain");
            drawn.transform.SetParent(m, false);
            const int Folds = 16;
            for (int i = 0; i < Folds; i++)
                Shade(VCyl(drawn.transform, 0.11f, LdoorH + 0.1f, C + new Vec3(wx + t + (i % 2 == 0 ? 0.1f : 0.02f), (LdoorH + 0.1f) * 0.5f, LdoorZ0 - 0.1f + (LdoorZ1 - LdoorZ0 + 0.2f) * (i + 0.5f) / Folds), i % 2 == 0 ? BloodRed.Darkened(0.35) : BloodRed.Darkened(0.6)), 0.8f);
            PlanarMirror.OnlyInMirrors(drawn);
            Shade(VBox(m, new Vec3(0.13f, 0.05f, LdoorZ1 - LdoorZ0 + 1.92f), C + new Vec3(lx, LdoorH + 0.2f, zc), Gilt), 0.3f, 0.8f);
        }

        /// <summary>A pointed (gothic) arch drawn on a wall face along z: two slanted stone ribs from the springing points (z
        /// center ± half, at spring height) up to the apex rise metres higher; dark spandrel blocks fill the corners between the
        /// ribs and a square opening up to spring + rise. Visual only.</summary>
        public static void PointedArch(Transform m, Vec3 at, float half, float spring, float rise, float rib, float depth, Rgba col, bool alongX = false)
        {
            float len = MathF.Sqrt(half * half + rise * rise), ang = MathF.Atan2(rise, half) * 180f / MathF.PI;
            foreach (float s in new[] { -1f, 1f })
            {
                var mid = new Vec3(at.X, spring + rise * 0.5f, at.Z + s * half * 0.5f);
                if (alongX)
                    mid = new Vec3(at.X + s * half * 0.5f, spring + rise * 0.5f, at.Z);
                var rot = alongX ? new Vec3(0, 0, -s * ang) : new Vec3(s * ang, 0, 0);
                Shade(VBox(m, alongX ? new Vec3(len + rib * 0.5f, rib, depth) : new Vec3(depth, rib, len + rib * 0.5f), C + mid, col, rot), 0.85f);
            }
            Shade(VBox(m, alongX ? new Vec3(rib * 0.9f, rib * 1.4f, depth + 0.02f) : new Vec3(depth + 0.02f, rib * 1.4f, rib * 0.9f), C + new Vec3(at.X, spring + rise, at.Z), col.Darkened(0.15)), 0.85f);   // (the keystone)
        }

        /// <summary>A code-made drape: a velvet sheet in deep folds (a row of half-round pleats), visual only.</summary>
        static void CodeDrape(Transform m, Vec3 at, float h, float w)
        {
            int n = 6;
            for (int i = 0; i < n; i++)
            {
                float z = -w * 0.5f + w * (i + 0.5f) / n;
                Shade(VCyl(m, w / n * 0.62f, h, at + new Vec3(i % 2 == 0 ? 0.02f : -0.02f, h * 0.5f, z), i % 2 == 0 ? BloodRed : BloodRed.Darkened(0.35)), 0.75f);
            }
        }

        /// <summary>The back bar's three bays on the east wall (the bar's alcove): stone pilasters with pointed arches over the
        /// bays; the side bays' bottle walls glowing red (north) and amber (south) from behind; in the middle bay the mirror over a
        /// low console. Without the bar kit the side bays get code-made glass shelves of bottles.</summary>
        public static void BackBarBays(Transform m)
        {
            float wallX = BackWallX, bw = BayW;
            bool kit = Models.Load("bar/back_cabinet") != null;
            for (int i = 0; i < BackBays; i++)
            {
                float zb = BayZ0(i) + bw * 0.5f;
                PointedArch(m, new Vec3(wallX - 0.12f, 0, zb), bw * 0.5f - 0.08f, 2.95f, 0.55f, 0.14f, 0.14f, Stone);
                if (i == MirrorBay)
                {
                    // the mirror: old silver in a gilt frame (Game/World/PlanarMirror: everyone but the vampire)
                    float my = 1.95f, mh = 1.6f, mw = bw - 0.42f;
                    Shade(VBox(m, new Vec3(0.05f, mh + 0.16f, mw + 0.16f), C + new Vec3(wallX - 0.04f, my, zb), Gilt), 0.35f, 0.85f);
                    var q = SmuckoDome.Game.World.Mats.Prim(PrimitiveType.Quad);
                    q.name = "LoungeMirror";
                    UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>());
                    q.transform.SetParent(m, false);
                    q.transform.localPosition = (C + new Vec3(wallX - 0.075f, my, zb)).ToUnity();
                    q.transform.localRotation = Quaternion.LookRotation(Vector3.right, Vector3.up);   // (its glass faces -x: the room; Unity's +x is Godot's +x)
                    q.transform.localScale = new Vector3(mw, mh, 1f);
                    if (PlanarMirror.Make(q, MirrorRes) is PlanarMirror pm)
                        pm.Lamp = m.TransformPoint((C + Chandelier + new Vec3(0, LoungeCeil - 1.2f, 0)).ToUnity());
                    else
                        SmuckoDome.Game.World.Mats.SetColor(q.GetComponent<Renderer>(), new Color(0.04f, 0.035f, 0.04f));
                    continue;
                }
                // a bottle wall: a glowing panel behind (red to the north, amber to the south), seen through the shelves
                var glow = i == 0 ? BottleRed : BottleAmber;
                Glow(m, new Vec3(0.02f, 1.75f, bw - 0.3f), C + new Vec3(wallX - 0.02f, 1.95f, zb), new Rgba(glow.R * 0.22f, glow.G * 0.22f, glow.B * 0.22f), 0.45f);   // (a low glow behind the bottles, under the bloom: not a lamp)
                if (kit)
                    continue;
                foreach (float sy in new[] { 1.4f, 1.85f, 2.3f })
                {
                    Shade(VBox(m, new Vec3(0.3f, 0.025f, bw - 0.3f), C + new Vec3(wallX - 0.2f, sy, zb), new Rgba(0.6f, 0.55f, 0.5f)), 0.05f);
                    Bottles(m, wallX - 0.2f, sy + 0.0125f, BayZ0(i) + 0.18f, BayZ0(i) + bw - 0.18f, (int)(sy * 10) + i * 7);
                }
                Bottles(m, ShelfX + 0.05f, 1.0f, BayZ0(i) + 0.15f, BayZ0(i) + bw - 0.15f, 91 + i);
            }
            for (int i = 0; i <= BackBays; i++)
                Shade(VBox(m, new Vec3(0.18f, 1.95f, 0.16f), C + new Vec3(wallX - 0.09f, 1.0f + 0.975f, BayZ0(i)), Stone), 0.85f);
            // the alcove's own arch over the counter (the bar framed like a stage), stone on the alcove walls' fronts
            float az = (AlcoveZ0 + AlcoveZ1) * 0.5f, ah = (AlcoveZ1 - AlcoveZ0) * 0.5f + AlcoveT * 0.5f, ax = BarX - BarD * 0.5f - 0.15f;
            PointedArch(m, new Vec3(ax, 0, az), ah, 3.2f, 1.2f, 0.3f, 0.3f, Stone);
            Shade(VBox(m, new Vec3(0.3f, LoungeCeil - 3.2f, ah * 2 + 0.3f), C + new Vec3(ax - 0.05f, 3.2f + (LoungeCeil - 3.2f) * 0.5f, az), Stone.Darkened(0.35)), 0.9f);
        }

        /// <summary>The mirror's reflection size (a share of the screen's).</summary>
        public const float MirrorRes = 0.75f;

        /// <summary>The lounge's furniture and dressing (the seats' colliders and the jukebox are LoungeTable's; the pool table
        /// is PoolCorner's).</summary>
        static void LoungeDecor(Transform m)
        {
            float x0 = LoungeX0, z0 = LoungeZ0, z1 = LoungeZ1;
            // the chandelier over the middle of the floor (Elegant Interior Decor), else a ring of candles on chains
            var ch = C + Chandelier;
            if (Bld.Model(m, "lounge/chandelier", ch + new Vec3(0, LoungeCeil - 1.7f, 0), new Vec3(0, 1.7f, 0), 0.0) == null)
            {
                Shade(VBox(m, new Vec3(0.012f, 1.2f, 0.012f), ch + new Vec3(0, LoungeCeil - 0.6f, 0), Iron), 0.35f, 0.6f);
                Shade(Ring(m, 0.5f, 0.56f, ch + new Vec3(0, LoungeCeil - 1.25f, 0), Iron), 0.35f, 0.6f);
                for (int k = 0; k < 8; k++)
                {
                    float a = k * MathF.PI / 4f;
                    CodeCandle(m, ch + new Vec3(MathF.Cos(a) * 0.53f, LoungeCeil - 1.22f, MathF.Sin(a) * 0.53f), 0.12f, new Rgba(0.85f, 0.8f, 0.7f));
                }
            }
            // wall sconces (a warm pool each): the north and south walls, the west wall either side of the doorway, the east wall
            // over the snug and by the dartboard
            foreach (var (at, yaw) in Sconces)
                if (Bld.Model(m, "lounge/sconce", C + at, new Vec3(0, 0.6f, 0), yaw) == null)
                {
                    var face = new Vec3(-MathF.Sin(yaw * MathF.PI / 180f), 0, -MathF.Cos(yaw * MathF.PI / 180f));
                    Shade(VBox(m, new Vec3(0.12f, 0.22f, 0.12f), C + at + new Vec3(0, 0.1f, 0) - face * 0.04f, Gilt), 0.3f, 0.85f);
                    CodeCandle(m, C + at + new Vec3(0, 0.2f, 0) + face * 0.1f, 0.12f, new Rgba(0.85f, 0.8f, 0.7f));
                }
            // paintings in gilt frames: portraits of the family (she's outlived them all), painted by us; the pack's rose
            foreach (var (name, at, yaw, size) in Paintings)
                if (!(name.StartsWith("portrait_", StringComparison.Ordinal) ? Portrait(m, name, C + at, size, yaw + 180f) : Bld.Model(m, "lounge/" + name, C + at, new Vec3(0, size, 0), yaw + 180f) != null))   // (the pack's painting faces the other way: they hung with their backs to the room, black slabs)
                {
                    var face = new Vec3(-MathF.Sin(yaw * MathF.PI / 180f), 0, -MathF.Cos(yaw * MathF.PI / 180f));
                    bool alongZ = MathF.Abs(face.X) > 0.5f;
                    var fr = alongZ ? new Vec3(0.05f, size, size * 0.8f) : new Vec3(size * 0.8f, size, 0.05f);
                    Shade(VBox(m, fr, C + at + new Vec3(0, size * 0.5f, 0) + face * 0.025f, Gilt), 0.35f, 0.8f);
                    var cv = alongZ ? new Vec3(0.06f, size - 0.14f, size * 0.8f - 0.14f) : new Vec3(size * 0.8f - 0.14f, size - 0.14f, 0.06f);
                    Shade(VBox(m, cv, C + at + new Vec3(0, size * 0.5f, 0) + face * 0.03f, new Rgba(0.12f, 0.07f, 0.06f)), 0.8f);
                    if (name.StartsWith("portrait_", StringComparison.Ordinal))
                    {
                        var q = SmuckoDome.Game.World.Mats.Prim(PrimitiveType.Quad);
                        q.name = name;
                        UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>());
                        q.transform.SetParent(m, false);
                        q.transform.localPosition = (C + at + new Vec3(0, size * 0.5f, 0) + face * 0.065f).ToUnity();
                        q.transform.localRotation = Quaternion.LookRotation(-face.ToUnity(), Vector3.up);
                        q.transform.localScale = new Vector3(size * 0.8f - 0.14f, size * 0.8f - 0.14f, 1f);
                        q.GetComponent<Renderer>().sharedMaterial = Canvas(name);
                    }
                }
            // a candelabra on the snug's table, candles on the royal table and the ledge
            float tz = (LoungeTable.SnugN + LoungeTable.SnugS) * 0.5f;
            if (Bld.Model(m, "lounge/candelabra3", C + new Vec3(LoungeTable.SnugX + 0.1f, 0.76f, tz), new Vec3(0, 0.42f, 0), 0.0) == null)
                CodeCandle(m, C + new Vec3(LoungeTable.SnugX + 0.1f, 0.76f, tz), 0.2f, BloodRed);
            if (Bld.Model(m, "lounge/candle_set", C + LoungeTable.Royal + new Vec3(0, 0.62f, 0), new Vec3(0, 0.32f, 0), 0.0) == null)
                CodeCandle(m, C + LoungeTable.Royal + new Vec3(0, 0.62f, 0), 0.2f, BloodRed);
            foreach (float lx in new[] { LoungeTable.LedgeX0 + 0.25f, LoungeTable.LedgeX1 - 0.25f })
                if (Bld.Model(m, "lounge/candle_short", C + new Vec3(lx, LoungeTable.LedgeH, z1 - 0.22f), new Vec3(0, 0.18f, 0), 0.0) == null)
                    CodeCandle(m, C + new Vec3(lx, LoungeTable.LedgeH, z1 - 0.22f), 0.12f, BloodRed);
            // the corners: a Cheval mirror (north-west, its glass into the room), a tall candelabra, the vanity (north wall), a
            // pillar lamp by the jukebox
            // (2026-12-21, the owner: "the mirror in the corner has no reflections": it was old dark glass; both the small mirrors
            // reflect now, PlanarMirror, everyone but the vampire)
            var lampAt = m.TransformPoint((C + Chandelier + new Vec3(0, LoungeCeil - 1.2f, 0)).ToUnity());
            if (Bld.Model(m, "lounge/cheval", C + new Vec3(x0 + 0.55f, 0, z0 + 0.6f), new Vec3(0, 1.75f, 0), ChevalYaw) is GameObject cheval)
                foreach (var r in cheval.GetComponentsInChildren<MeshRenderer>())
                    if (r.name == "Mirror")   // (the tilting part: frame and glass in one mesh)
                    {
                        r.transform.localRotation = Quaternion.Euler(ChevalTilt, 0f, 0f);
                        PlanarMirror.Standing(r, lampAt);
                        break;
                    }
            Bld.Collider(m, new Vec3(0.6f, 1.75f, 0.5f), C + new Vec3(x0 + 0.55f, 0.875f, z0 + 0.6f), 45.0);
            if (Bld.Model(m, "lounge/candelabra", C + new Vec3(x0 + 0.5f, 0, z1 - 0.5f), new Vec3(0, 1.6f, 0), -135.0) == null)
            {
                Shade(VCyl(m, 0.03f, 1.4f, C + new Vec3(x0 + 0.5f, 0.7f, z1 - 0.5f), Iron), 0.35f, 0.6f);
                CodeCandle(m, C + new Vec3(x0 + 0.5f, 1.4f, z1 - 0.5f), 0.2f, BloodRed);
            }
            // the vanity: its back to the wall (clear of the wainscot's rail), its mirror and stool to the room (2026-12-21, the owner:
            // "this piece of furniture is backwards"); its colliders on every peer: the desk, the stool tucked under it
            var vt = new Vec3(20.6f, 0, z0 + 0.53f);
            Bld.Collider(m, new Vec3(1.2f, 0.96f, 0.52f), C + vt + new Vec3(0, 0.48f, -0.17f));
            Bld.Collider(m, new Vec3(0.42f, 0.56f, 0.42f), C + vt + new Vec3(0, 0.28f, 0.22f));
            if (Bld.Model(m, "lounge/vanity", C + vt, new Vec3(0, 1.85f, 0), 180.0) is GameObject vanity)
            {
                foreach (var r in vanity.GetComponentsInChildren<MeshRenderer>())
                    if (r.name == "frontmirror")
                    {
                        PlanarMirror.Shaped(r, lampAt);
                        break;
                    }
            }
            else
                CodeVanity(m, C + vt);
            Bld.Model(m, "lounge/pillar_lamp", C + LoungeTable.Juke2 + new Vec3(0, 0, -0.85f), new Vec3(0, 1.6f, 0), -90.0);
        }

        /// <summary>The standing mirror's yaw (Build.Model's convention): its glass looks out of the north-west corner.</summary>
        const double ChevalYaw = 225.0;
        /// <summary>Its glass leans back this much (degrees; the pack's 15 showed you the ceiling).</summary>
        const float ChevalTilt = -2f;

        /// <summary>The vanity without the pack: a plain dark desk on four legs, a stool, a gilt-framed mirror (its glass reflects).</summary>
        static void CodeVanity(Transform m, Vec3 at)
        {
            Shade(VBox(m, new Vec3(1.2f, 0.24f, 0.5f), at + new Vec3(0, 0.84f, -0.17f), Wainscot), 0.4f);
            foreach (float sx in new[] { -1f, 1f })
            {
                foreach (float z in new[] { -0.38f, 0.04f })
                    Shade(VBox(m, new Vec3(0.05f, 0.72f, 0.05f), at + new Vec3(sx * 0.56f, 0.36f, z), Wainscot), 0.4f);
                Shade(VBox(m, new Vec3(0.04f, 0.5f, 0.04f), at + new Vec3(sx * 0.15f, 0.25f, 0.22f), Wainscot), 0.4f);
            }
            Shade(VBox(m, new Vec3(0.42f, 0.08f, 0.42f), at + new Vec3(0, 0.52f, 0.22f), BloodRed), 0.8f);
            Shade(VBox(m, new Vec3(0.7f, 0.84f, 0.04f), at + new Vec3(0, 1.4f, -0.36f), Gilt), 0.35f, 0.8f);
            var q = SmuckoDome.Game.World.Mats.Prim(PrimitiveType.Quad);
            q.name = "VanityMirror";
            UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(m, false);
            q.transform.localPosition = (at + new Vec3(0, 1.4f, -0.335f)).ToUnity();
            q.transform.localRotation = Quaternion.LookRotation(new Vec3(0, 0, -1).ToUnity(), Vector3.up);
            q.transform.localScale = new Vector3(0.6f, 0.74f, 1f);
            if (PlanarMirror.Make(q, PlanarMirror.SmallRes) is PlanarMirror pm)
                pm.Range = PlanarMirror.SmallRange;
        }

        /// <summary>The sconces (room space, the yaw that faces them into the room: Build.Model's convention, -Z forward).</summary>
        static readonly (Vec3 At, float Yaw)[] Sconces =
        {
            (new Vec3(17.4f, 2.0f, LoungeZ0 + 0.06f), 180f), (new Vec3(19.6f, 2.0f, LoungeZ0 + 0.06f), 180f),
            (new Vec3(17.4f, 2.0f, LoungeZ1 - 0.06f), 0f), (new Vec3(20.6f, 2.0f, LoungeZ1 - 0.06f), 0f),
            (new Vec3(LoungeX0 + 0.06f, 2.0f, LdoorZ0 - 0.9f), -90f), (new Vec3(LoungeX0 + 0.06f, 2.0f, LdoorZ1 + 0.9f), -90f),
            (new Vec3(LoungeX1 - 0.06f, 2.15f, -2.0f), 90f), (new Vec3(LoungeX1 - 0.06f, 2.15f, 6.0f), 90f),
        };

        /// <summary>The paintings (model, room point of its bottom centre on the wall, yaw facing into the room, height).</summary>
        static readonly (string Name, Vec3 At, float Yaw, float Size)[] Paintings =
        {
            ("portrait_lady", new Vec3(18.3f, 1.65f, LoungeZ0 + 0.03f), 180f, 1.05f),
            ("portrait_count", new Vec3(LoungeX0 + 0.03f, 1.55f, -2.6f), -90f, 0.9f),
            ("painting_rose", new Vec3(LoungeX0 + 0.03f, 1.55f, 6.4f), -90f, 0.8f),
            ("portrait_wedding", new Vec3(23.6f, 1.55f, LoungeZ1 - 0.03f), 0f, 0.95f),
            ("portrait_cat", new Vec3(LoungeX1 - 0.03f, 1.6f, -3.0f), 90f, 0.85f),
        };

        /// <summary>The floor's fills (2026-12-21, second pass on a real GPU: the walls glowed round the sconces, the floor, the
        /// furniture and the bar's flanks stayed black): wide spots from the ceiling, straight down, so nothing visible gets
        /// brighter: no source, no hot spot on the ceiling or the wallpaper. (room x, z; its share of <see cref="FloorFill"/>)</summary>
        public const float FloorFill = 26f;
        static readonly (Vec3 At, float K, float Range)[] FloorFills =
        {
            (new Vec3(17.4f, LoungeCeil - 0.3f, -2.8f), 1f, 6f), (new Vec3(17.4f, LoungeCeil - 0.3f, 2.0f), 0.8f, 6f), (new Vec3(17.8f, LoungeCeil - 0.3f, 6.4f), 1f, 6f),
            // (the snug and the drink ledge, lower and shorter: out of reach of Lilith and the beer taps. An object takes 8 lights
            // only, and a fill that reaches them pushes out the bar's own candles and bottle glow: they went dark)
            (new Vec3(22.9f, 3.6f, -4.0f), 0.55f, 4.6f), (new Vec3(22.9f, 3.6f, 8.0f), 0.55f, 4.6f),
        };

        static void DownFill(Transform m, Vec3 at, float energy, float range)
        {
            var g = new GameObject("floor_fill");
            g.transform.SetParent(m, false);
            g.transform.localPosition = (C + at).ToUnity();
            g.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var l = g.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = new Color(1.0f, 0.55f, 0.42f);
            l.intensity = energy;
            l.range = range;
            l.spotAngle = 125f;
            l.innerSpotAngle = 30f;
            l.shadows = LightShadows.None;
            l.cullingMask = ~(1 << SmuckoDome.Game.World.PlanarMirror.HiddenLayer);   // (PointLight: her eight lights)
        }

        /// <summary>The lounge's lights (dim; no shadows): the chandelier's warm pool, each sconce's, the drink ledge's candles.</summary>
        static void LoungeLights(Transform m)
        {
            foreach (var (at, k, range) in FloorFills)
                DownFill(m, at, FloorFill * k, range);
            PointLight(m, C + Chandelier + new Vec3(0, LoungeCeil - 1.9f, 0), new Rgba(1.0f, 0.7f, 0.45f), ChandelierLight, 10f);
            foreach (var (at, yaw) in Sconces)
            {
                // half a metre out from the wall, just over the sconce: a warm pool on the wallpaper round it and a reach into the room
                var face = new Vec3(-MathF.Sin(yaw * MathF.PI / 180f), 0, -MathF.Cos(yaw * MathF.PI / 180f));
                PointLight(m, C + at + new Vec3(0, 0.25f, 0) + face * 0.5f, new Rgba(1.0f, 0.62f, 0.34f), SconceLight, 5f, true);
            }
            PointLight(m, C + new Vec3((LoungeTable.LedgeX0 + LoungeTable.LedgeX1) * 0.5f, LoungeTable.LedgeH + 0.6f, LoungeZ1 - 0.6f), new Rgba(1.0f, 0.55f, 0.3f), 1.0f, 3.0f, true);
            PointLight(m, C + new Vec3(LoungeTable.SnugX, 1.5f, (LoungeTable.SnugN + LoungeTable.SnugS) * 0.5f), new Rgba(1.0f, 0.55f, 0.3f), 1.2f, 3.2f, true);
        }
    }
}
