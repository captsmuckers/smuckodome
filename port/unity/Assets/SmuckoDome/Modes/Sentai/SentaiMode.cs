// TABLED by the owner, 2026-12-23. The owner's medical safety rule: nothing visible may blink, flash or tremble.
// Must be fixed before this game comes back (nothing of it has been seen on screen since the changes below):
//  - taken out on 2026-12-23, check them: the flash over the whole screen and the dark frame at every big hit (SentaiUi.Draw), the
//    camera's shake and FOV punch (CameraShake), the hero flickering 10 times a second while invulnerable (HeroAnim: the ring at
//    the feet instead), the throbbing beams, auras and emblem (SentaiView.Beam / Buster / Suit, RobotRig, SentaiLook.GlowKaiju),
//    the white starts of the booms, sparks and streaks (SentaiFx);
//  - still there: the models stop dead for up to 0.4 s at every hit (Hitstop), several times a second in a brawl; the beams come
//    on at once; hits, booms and coloured words follow each other faster than one in two seconds; the captions, the final cut-in
//    and the assembly of the robot haven't been read for it.
// NoBlinkTests leaves this folder out for that reason: take it back in when the game returns.
using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Procgen;
using SmuckoDome.Core.Modes.Sentai;
using SmuckoDome.Core.Sentai;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.World;
using UnityEngine;
using Pg = SmuckoDome.Core.Sentai.SentaiProcgen;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Sentai
{
    /// <summary>
    /// games/sentai/game.gd (SENTAI vs KAIJU) on RoundModeBase, card P4-SEN-16 (E1): META, _init, build_static (the TV studio
    /// stage, the city's base board, the painted backdrop), _build_city from the seed (Core <see cref="SentaiProcgen"/>; 0 =
    /// the classic city) with every building as a static collider + a drawn box with a roof cap (and a water tank on the
    /// tall ones) + its hidden rubble, the plaza / park / car-park blocks; _show_building (standing / flattened); the seed
    /// to clients and late joiners (the shared LevelSeed message, <see cref="LevelSeedSync"/>); level_key / city_name;
    /// look.gd window_tex / building_mat.
    /// NOT YET (Core SEN-02..15): the rules, roles and kaiju re-pick (SEN-03), heroes, robots, bots; the server wiring and
    /// messages (SEN-17), rigs (SEN-18..20), view / ui (SEN-21..23), labs (SEN-24..30). The Tab card: TabCard().
    /// </summary>
    public sealed partial class SentaiMode : RoundModeBase, ILevelSeedReceiver
    {
        public static readonly ModeMeta MetaTable = new ModeMeta
        {
            Id = "sentai",
            Name = "SENTAI vs KAIJU",
            Type = MatchFormat.OneVsAll,
            Quick = false,
            Music = "sporty",
            MinPlayers = 2,
            MaxPlayers = 12,
            Author = "Claude",
            Card = new ModeCard
            {
                Goal = "Kaiju: flatten the cardboard city. Squad: beat it in the street, as a giant, then in its FINAL FORM, and land the FINAL ATTACK.",
                How = new[]
                {
                    "Street: {slap} punch (4th hit = LAUNCHER; hold = HEAVY; in the air = DIVE KICK), {grab} blaster, {crouch} dodge roll, {jump} while flying = land on your feet. {use} POSE, then {slap} = your colour's SPECIAL.",
                    "It grows giant: everyone {use} on the beat TOGETHER to GATTAI. Legs {move}, arms {slap} punch / {grab} guard (just in time = PARRY), head and cannon {slap} fire. Gauge full: {use} EMBLEM BUSTER.",
                    "Hit at the same moment for a FULL BURST. Beat the giant and it rises as its FINAL FORM: SUPER GATTAI, then everyone {use} for the FINAL ATTACK.",
                    "Kaiju: {slap} claw, {use} tail sweep / sneeze / breath beam, {jump} body slam.",
                },
                Tip = "Every building DAI-YARDOH steps on counts for the kaiju. Legs, please talk to each other.",
                Team = "1 vs All",
            },
            ShotCam = "26,22,34,0,2,0",
            Settings = new[]
            {
                new GdDict<string, object?> { ["use"] = "level", ["label"] = "CITY", ["help"] = "GENERATED: a new city every match. CLASSIC: the hand-built one. SEED: replay one." },
                new GdDict<string, object?> { ["use"] = "bots", ["label"] = "FILL SQUAD", ["help"] = "Bots fill the squad up to 6 (1 kaiju + 5 heroes)." },
            },
            Labs = new[] { "sentai_city", "sentai_foot", "sentai_hits", "sentai_grow", "sentai_combine", "sentai_robot", "sentai_mech", "sentai_final",
                "sentai_super", "sentai_finish", "sentai_scale", "sentai_net", "sentai_voices", "sentai_procgen", "sentai_seed_net", "sentai_face", "sentai_settings" },
        };

        public override ModeMeta Meta => MetaTable;

        /// <summary>game.gd:78 the round machine's clock (never reached in practice).</summary>
        public const double HardCap = 540.0;
        public const double FloorHalf = 40.0, CityHalf = 30.0, Block = 12.0;
        public static readonly Vec3 Plaza = new Vec3(0, 1, 0);
        public const string SeedPrefix = "sentai";
        static readonly string[] ProcgenLabs = { "sentai_procgen", "sentai_seed_net" };

        /// <summary>Labs: Net.lab for this mode (tests set it; a build reads --lab through the roster).</summary>
        public static string LabOverride = "";
        public string Lab => LabOverride != "" ? LabOverride : (Game != null ? Game.Roster.Lab : "");

        /// <summary>One building (game.gd:509 the city entry): footprint centre at ground, size, value, hit points, standing.</summary>
        public sealed class Building
        {
            public Vec3 P, S;
            public double V;
            public int Hp, Hp0;
            public bool Up = true;
            public GameObject? Node, Rubble;
            public BoxCollider Body = null!;
        }

        public readonly List<Building> City = new List<Building>();
        public double CityTotal;
        public long LevelSeed = -1;
        public SentaiLayout? Layout;
        public string LayoutHash = "", BuiltHash = "";
        /// <summary>Flattened buildings a client heard about before the seed (game.gd _cl_flat).</summary>
        public readonly List<int> ClFlat = new List<int>();
        readonly List<IDisposable> _subs = new List<IDisposable>();
        bool Drawn => !Game.Roster.Dedicated;

        /// <summary>game.gd:297-305 _init.</summary>
        public override void Configure()
        {
            base.Configure();
            RoundTime = HardCap;
            CamDist = 9.0;
            CamPitch = -25.0;
            SpawnCenter = Plaza;
            CountdownFreeze = true;
            QuietGo = true;
            _subs.Add(LevelSeedSync.Hook((GameSession)Game));
            ServerConfigure();
            NetSetup();
        }

        void OnDestroy()
        {
            ViewCleanup();
            foreach (var s in _subs) s.Dispose();
            _subs.Clear();
        }

        // ================================================================== the level (every peer, game.gd:345-626)

        static Rgba Darkened(Rgba c, float k) => new Rgba(c.R * (1 - k), c.G * (1 - k), c.B * (1 - k), c.A);
        static Rgba Lightened(Rgba c, float k) => new Rgba(c.R + (1 - c.R) * k, c.G + (1 - c.G) * k, c.B + (1 - c.B) * k, c.A);
        GameObject Part(Vec3 size, Vec3 pos, Rgba c, Vec3 rotDeg = default, Transform? parent = null) =>
            Build.Box(parent ?? transform, size, pos, c, rotDeg, false);

        /// <summary>game.gd:345-356 build_static.</summary>
        public override void BuildStatic()
        {
            Build.Box(transform, new Vec3((float)(FloorHalf * 2 + 20), 1, (float)(FloorHalf * 2 + 20)), new Vec3(0, -0.5f, 0), new Rgba(0.18f, 0.18f, 0.2f));
            Build.Box(transform, new Vec3((float)(CityHalf * 2 + 6), 0.06f, (float)(CityHalf * 2 + 6)), new Vec3(0, 0.03f, 0), new Rgba(0.42f, 0.42f, 0.45f), default, false);
            if (Game.IsServer)
            {
                BuildCity(LevelSeedFor(SeedPrefix, new GdDict<string, object?> { ["classic_labs"] = "sentai_", ["seeded_labs"] = new List<object?>(ProcgenLabs) }, Lab));
                LevelSeedSync.SendAll(Game, LevelSeed);
            }
            Backdrop();
            WallIn(new Vec3((float)-FloorHalf, -1, (float)-FloorHalf), new Vec3((float)FloorHalf, 30, (float)FloorHalf));
        }

        /// <summary>game.gd:397-399 _c_seed (LevelSeedSync).</summary>
        public void OnLevelSeed(string method, long seed) => BuildCity(seed);

        /// <summary>game.gd:359-395 _build_city: once per peer; buildings in the layout's order (indices match everywhere).</summary>
        public void BuildCity(long s)
        {
            if (LevelSeed >= 0)
                return;
            LevelSeed = s;
            var L = Pg.Generate(s);
            Layout = L;
            SentaiRules.BuildCity(S, L);   // (the rules' copy of the same city: buildings come down through its Show calls)
            int n = 0;
            for (int bi = 0; bi < L.Blocks.Count; bi++)
            {
                var blk = L.Blocks[bi];
                var c = Pg.BlockCenter(blk.B);
                Part(new Vec3((float)(Block - 3.2), 0.12f, (float)(Block - 3.2)), c + new Vec3(0, 0.06f, 0), new Rgba(0.62f, 0.62f, 0.6f));
                switch (blk.T)
                {
                    case "plaza": PlazaBlock(c); break;
                    case "park": ParkBlock(c); break;
                    case "parking": LotBlock(c, blk.Lot); break;
                }
                while (n < L.Bld.Count && L.Bld[n].Blk == bi)
                {
                    var e = L.Bld[n];
                    AddBuilding(e.At, e.S, e.Tint, e.Hp);
                    if (e.Kind == "tower" && Drawn)
                        Build.Paint(transform, "SMUCKO TOWER", c + new Vec3(0, 0.15f, 3.9f), 64, new Rgba(1, 1, 1));   // (game.gd:382)
                    n++;
                }
            }
            LayoutHash = L.Hash;
            var built = new List<object?>();
            foreach (var b in City)
                built.Add(new List<object?> { b.P + new Vec3(0, b.S.Y * 0.5f, 0), b.S });
            BuiltHash = Seeded.LayoutHash(built);
            Debug.Log(GdFormat.F("SENTAI city %d (%s%s): layout %s built %s", s, s == 0 ? "classic" : "generated", L.Fallback ? ", fell back to classic" : "",
                LayoutHash.Substring(0, Math.Min(8, LayoutHash.Length)), BuiltHash.Substring(0, 8)));
            foreach (int i in ClFlat)
                if (i < City.Count)
                    ShowBuilding(i, false, false);
        }

        /// <summary>game.gd:479-517 _building.</summary>
        void AddBuilding(Vec3 at, Vec3 s, Rgba tint, int hp)
        {
            var b = new Building { P = at, S = s, Hp = hp, Hp0 = hp, V = s.Y * (s.X * s.Z) / 10.0 };
            var body = Build.Collider(transform, s, at + new Vec3(0, s.Y * 0.5f, 0));
            body.name = "building" + City.Count;
            b.Body = body.GetComponent<BoxCollider>();
            if (Drawn)
            {
                var node = new GameObject("bld" + City.Count);
                node.transform.SetParent(transform, false);
                node.transform.localPosition = at.ToUnityP();
                // map pass (2026-12-20): the kit building closest to the box's shape, stretched into it (ThirdPartySetup.MapsKart.cs);
                // without the kit the tinted box with windows, its roof cap and the water tank as before
                string? kit = Models.BestFit(CityKit, s, at.X * 0.37 + at.Z * 0.61);
                if (kit == null || Models.Place(node.transform, kit, Vec3.Zero, s, ((int)Math.Abs(at.X * 3 + at.Z) % 2) * 180.0, true) == null)
                {
                    var mi = Part(s, new Vec3(0, s.Y * 0.5f, 0), tint, default, node.transform);
                    WindowLook(mi, tint, s);
                    Part(new Vec3(s.X + 0.2f, 0.18f, s.Z + 0.2f), new Vec3(0, s.Y + 0.09f, 0), Darkened(tint, 0.25f), default, node.transform);
                    if (s.Y > 5.0f)
                        Build.Cyl(node.transform, 0.35, 0.7, new Vec3(s.X * 0.2f, s.Y + 0.5f, 0), new Rgba(0.55f, 0.4f, 0.3f), Vec3.Zero, false);
                }
                var rub = new GameObject("rubble" + City.Count);
                rub.transform.SetParent(transform, false);
                rub.transform.localPosition = at.ToUnityP();
                Part(new Vec3(s.X * 1.15f, 0.28f, s.Z * 1.1f), new Vec3(0, 0.14f, 0), Darkened(tint, 0.15f), new Vec3(0, 12, 3), rub.transform);
                Part(new Vec3(s.X * 0.7f, 0.2f, s.Z * 0.5f), new Vec3(0.3f, 0.38f, -0.2f), tint, new Vec3(8, -20, -6), rub.transform);
                Part(new Vec3(0.6f, 0.5f, 0.4f), new Vec3(-s.X * 0.3f, 0.3f, s.Z * 0.3f), Darkened(tint, 0.3f), new Vec3(20, 30, 10), rub.transform);
                rub.SetActive(false);
                b.Node = node;
                b.Rubble = rub;
            }
            City.Add(b);
            CityTotal += b.V;
        }

        /// <summary>The city's kit buildings (map pass; Cartoon City FREE and ANIMA PROXIMA, under Resources/Models/sentai/bld).</summary>
        static readonly string[] CityKit = { "sentai/bld/eco_grid", "sentai/bld/eco_slope", "sentai/bld/eco_terrace", "sentai/bld/twisted_tower",
            "sentai/bld/hotel_cream", "sentai/bld/hotel_pink", "sentai/bld/shop_mint", "sentai/bld/tower_deco", "sentai/bld/tower_glass", "sentai/bld/tower_round" };

        static Texture2D? _winTex;

        /// <summary>look.gd:671-691 window_tex: 4 x 4 windows (every fifth lit) on a faint noise.</summary>
        public static Texture2D WindowTex()
        {
            if (_winTex != null)
                return _winTex;
            var t = new Texture2D(64, 64, TextureFormat.RGB24, true) { name = "sentai_windows", wrapMode = TextureWrapMode.Repeat };
            var px = new Color[64 * 64];
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    float n = 0.93f + 0.07f * Mathf.Sin(x * 1.7f + y * 0.3f) * Mathf.Cos(y * 2.3f);
                    px[(63 - y) * 64 + x] = new Color(n, n, n);
                }
            for (int wy = 0; wy < 4; wy++)
                for (int wx = 0; wx < 4; wx++)
                {
                    bool lit = (wx * 7 + wy * 3) % 5 == 0;
                    var col = lit ? new Color(1.0f, 0.95f, 0.6f) : new Color(0.28f, 0.32f, 0.4f);
                    for (int y = 6 + wy * 15; y < 15 + wy * 15; y++)
                        for (int x = 5 + wx * 15; x < 13 + wx * 15; x++)
                            px[(63 - y) * 64 + x] = col;
                }
            t.SetPixels(px);
            t.Apply(true);
            _winTex = t;
            return t;
        }

        /// <summary>look.gd:694-703 building_mat: the tint over the window texture (Godot: triplanar at 0.28 / m; here the
        /// box's own UVs, tiled by its size).</summary>
        static void WindowLook(GameObject box, Rgba tint, Vec3 s)
        {
            if (!Looks.Draws)
                return;
            var r = box.GetComponentInChildren<Renderer>();
            if (r == null)
                return;
            var m = r.material;
            m.mainTexture = WindowTex();
            m.mainTextureScale = new Vector2(Math.Max(1f, s.X * 0.28f), Math.Max(1f, s.Y * 0.28f));
        }

        /// <summary>game.gd:518-525 _plaza.</summary>
        void PlazaBlock(Vec3 c)
        {
            if (!Drawn)
                return;
            Build.Cyl(transform, 2.3, 0.3, c + new Vec3(0, 0.2f, 0), new Rgba(0.75f, 0.75f, 0.72f), Vec3.Zero, false);
            Build.Cyl(transform, 1.8, 0.05, c + new Vec3(0, 0.37f, 0), new Rgba(0.35f, 0.65f, 0.9f), Vec3.Zero, false);
            Build.Board(transform, "YARDRANGER HQ", c + new Vec3(0, 0.15f, 4.0f), 0.0, 56);
        }

        /// <summary>game.gd:528-535 _park_block.</summary>
        void ParkBlock(Vec3 c)
        {
            if (!Drawn)
                return;
            Part(new Vec3((float)(Block - 3.6), 0.14f, (float)(Block - 3.6)), c + new Vec3(0, 0.13f, 0), new Rgba(0.35f, 0.65f, 0.3f));
            for (int k = 0; k < 5; k++)
            {
                var at = c + new Vec3((float)Math.Sin(k * 2.4) * 3.0f, 0, (float)Math.Cos(k * 1.7) * 3.0f);
                if (Build.Model(transform, k % 2 == 0 ? "sentai/tree" : "sentai/tree_b", at + new Vec3(0, 0.2f, 0), new Vec3(0, 2.6f, 0), k * 70.0) is GameObject t)
                {
                    t.name = "tree";   // (map pass: the kit's tree)
                    continue;
                }
                Build.Cyl(transform, 0.135, 1.0, at + new Vec3(0, 0.6f, 0), new Rgba(0.45f, 0.3f, 0.2f), Vec3.Zero, false);
                var crown = Build.Box(transform, new Vec3(1.6f, 1.6f, 1.6f), at + new Vec3(0, 1.5f, 0), new Rgba(0.25f, 0.55f, 0.25f), default, false);
                crown.name = "tree";
            }
        }

        static readonly string[] CarKit = { "sentai/car_a", "sentai/car_b", "sentai/car_c" };

        /// <summary>game.gd:539-549 _lot_block: tarmac and painted bays.</summary>
        void LotBlock(Vec3 c, bool alongX)
        {
            if (!Drawn)
                return;
            Part(new Vec3((float)(Block - 3.6), 0.14f, (float)(Block - 3.6)), c + new Vec3(0, 0.13f, 0), new Rgba(0.3f, 0.3f, 0.33f));
            foreach (int row in new[] { -1, 1 })
                for (int k = 0; k < 6; k++)
                {
                    float u = -3.4f + k * 1.36f;
                    var line = alongX ? new Vec3(0.08f, 0.02f, 2.4f) : new Vec3(2.4f, 0.02f, 0.08f);
                    var at = alongX ? new Vec3(u, 0.21f, row * 2.2f) : new Vec3(row * 2.2f, 0.21f, u);
                    Part(line, c + at, new Rgba(0.92f, 0.92f, 0.88f));
                    // map pass: a parked kit car in most bays (visual only)
                    if (k < 5 && (k * 3 + row + 7) % 4 != 0)
                    {
                        var bay = alongX ? new Vec3(u + 0.68f, 0.2f, row * 2.2f) : new Vec3(row * 2.2f, 0.2f, u + 0.68f);
                        Build.Model(transform, CarKit[(k + row + 2) % CarKit.Length], c + bay, new Vec3(0, 0, 1.9f), (alongX ? 0.0 : 90.0) + (row < 0 ? 180.0 : 0.0));
                    }
                }
        }

        /// <summary>The painted sky parts (the view repaints them per phase: SEN-22).</summary>
        public readonly List<GameObject> SkyParts = new List<GameObject>();

        /// <summary>game.gd:552-571 _backdrop: sky, mountains, the sun, side flats, light rigs.</summary>
        void Backdrop()
        {
            if (!Drawn)
                return;
            float fh = (float)FloorHalf;
            float z = -fh - 6.0f;
            var sky = new Rgba(0.55f, 0.78f, 0.95f);
            SkyParts.Clear();
            SkyParts.Add(Part(new Vec3(130, 40, 0.4f), new Vec3(0, 18, z), sky));
            for (int k = 0; k < 7; k++)
            {
                float w = 22.0f + (k % 3) * 6.0f;
                Part(new Vec3(w, w, 0.3f), new Vec3(-54 + k * 18, 2.0f, z + 0.5f), Lightened(new Rgba(0.35f, 0.45f, 0.55f), 0.05f * (k % 3)), new Vec3(0, 0, 45));
            }
            foreach (int side in new[] { -1, 1 })
            {
                SkyParts.Add(Part(new Vec3(0.4f, 40, 110), new Vec3(side * (fh + 7), 18, 4), sky));
                for (int k = 0; k < 5; k++)
                {
                    float w = 18.0f + (k % 2) * 7.0f;
                    Part(new Vec3(0.3f, w, w), new Vec3(side * (fh + 6.5f), 1.0f, -40 + k * 20), Lightened(new Rgba(0.38f, 0.5f, 0.42f), 0.06f * (k % 2)), new Vec3(45, 0, 0));
                }
            }
            Build.Cyl(transform, 5, 0.3, new Vec3(26, 24, z + 0.6f), new Rgba(1.0f, 0.6f, 0.25f), new Vec3(90, 0, 0), false);
            foreach (int side in new[] { -1, 1 })
            {
                Part(new Vec3(0.4f, 14, 0.4f), new Vec3(side * (fh + 2), 7, -fh + 4), new Rgba(0.15f, 0.15f, 0.15f));
                Part(new Vec3(1.6f, 1.0f, 1.0f), new Vec3(side * (fh + 2), 14.2f, -fh + 4), new Rgba(0.2f, 0.2f, 0.2f));
            }
        }

        /// <summary>game.gd:588-614 _show_building: standing or flattened (every peer). A flattened one stops colliding;
        /// TODO-L2: the squash tween, st_collapse and the poof.</summary>
        public void ShowBuilding(int i, bool up, bool anim = true)
        {
            var b = City[i];
            b.Up = up;
            b.Body.enabled = up;
            if (b.Node == null)
                return;
            if (!up && anim && b.Node.activeSelf)
                CountSound("st_collapse");   // (game.gd:605 _play st_collapse with the squash)
            b.Node.SetActive(up);
            b.Rubble!.SetActive(!up);
        }

        /// <summary>game.gd:576-586 _bhp / _bdist.</summary>
        public static int Bhp(double h) => Pg.Bhp(h);
        public double Bdist(int i, Vec3 at)
        {
            var b = City[i];
            double dx = Math.Max(0.0, Math.Abs(at.X - b.P.X) - b.S.X * 0.5);
            double dz = Math.Max(0.0, Math.Abs(at.Z - b.P.Z) - b.S.Z * 0.5);
            return Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>game.gd:401-408 level_key / city_name.</summary>
        public override string LevelKey() => LevelSeedSync.LevelKey(SeedPrefix, LevelSeed);
        public string CityName() => LevelSeedSync.Label(LevelSeed, "City");

        /// <summary>game.gd:469-478 tab_card: the META card with the city's number in its corner chip (no line on the screen).</summary>
        public override TabCardData? TabCard()
        {
            if (LevelSeed < 0)
                return null;
            var c = TabCardData.FromMeta(GdFormat.F("sentai:%d", LevelSeed), Title != "" && Title != "MODE" ? Title : MetaTable.Name, MetaTable.Card);
            c.Team = MetaTable.Card.Team + "  ·  " + CityName();
            return c;
        }

        /// <summary>game.gd:411-416 on_player_spawned: late joiners build the same city (a second copy is ignored). (The kaiju
        /// re-pick is SEN-03.)</summary>
        public override void OnPlayerSpawned(IPlayer p)
        {
            if (Game.Roster.Players.Has(p.PeerId))
                LevelSeedSync.Send(Game, p.PeerId, LevelSeed);
        }
    }

    static class SenSpace
    {
        public static Vector3 ToUnityP(this Vec3 v) => new Vector3(v.X, v.Y, -v.Z);
    }
}
