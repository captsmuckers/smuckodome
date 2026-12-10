using System;
using System.Collections.Generic;
using SmuckoDome.Core.CritterCourt;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.World;
using UnityEngine;
using Pg = SmuckoDome.Core.CritterCourt.CritterCourtProcgen;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.CritterCourt
{
    /// <summary>
    /// games/critter_court/game.gd (CRITTER COURT, teams) on RoundModeBase, card P4-CC-13 (E1): META, _init, build_static
    /// (the lawn, the sport court in all three sizes with team-tinted halves and lines, the net with its player-only
    /// barrier, each size's hedges with their player-only walls, the Pen: mud, fence, the shrinking platform), _apply_size,
    /// the seed (the shared LevelSeed message) and the Tab card with the court's name. Layout numbers are Core
    /// CritterCourtProcgen's (game.gd's copies).
    /// NOT YET (Core CC-02..12): the rules, rockets, animals, the Pen's Pete, balls, events, bots, cover props; the server
    /// wiring and messages (CC-14), client fx / court visuals / UI (CC-15, 16, 18), labs. TODO-L2: models (the fence
    /// line is boxes), the CRITTER COURT paint (a board), _build_client_fx (CC-16).
    /// </summary>
    public sealed partial class CritterCourtMode : RoundModeBase, ILevelSeedReceiver
    {
        public static readonly ModeMeta MetaTable = new ModeMeta
        {
            Id = "critter_court",
            Name = "CRITTER COURT",
            Type = MatchFormat.Teams,
            Quick = true,
            MinPlayers = 2,
            MaxPlayers = 16,
            Author = "Claude",
            Card = new ModeCard
            {
                Goal = "Rocket the other team until every one of them is an animal.",
                How = new[]
                {
                    "{slap} fires a rocket where you look: 4 in the launcher, one comes back every 2 s by itself. {use} dives.",
                    "{grab} just before a rocket hits you CATCHES it: the shooter turns into the animal instead.",
                    "Hit = you're an animal in the Pen: shove an enemy animal (the arrow) off the glowing edge to come back human, once a round.",
                    "Ends when a team has nobody human left. At 75 s: more humans wins, then NEXT HIT WINS.",
                },
                Tip = "Hold your teammate up as a shield. They'll understand.",
                Team = "Teams",
            },
            ShotCam = "-22,15,14,0,0,-6",
            Settings = new[]
            {
                new GdDict<string, object?> { ["use"] = "level" },
                new GdDict<string, object?> { ["use"] = "rounds" },
                new GdDict<string, object?> { ["use"] = "bots" },
            },
            Labs = new[] { "critter_rocket", "critter_pen", "critter_reload", "critter_ui", "critter_balance", "critter_match", "critter_match_2",
                "critter_match_3", "critter_match_16", "cc_procgen", "cc_seed_net", "critter_court_settings" },
        };

        public override ModeMeta Meta => MetaTable;

        /// <summary>game.gd:131-133</summary>
        public const double PenY = 1.4, RoundTime_ = 75.0;
        public const string SeedPrefix = "critter";
        static readonly string[] SeedLabs = { "cc_procgen", "cc_seed_net", "cc_seed_client" };
        static readonly Rgba[] CourtColors = { new Rgba(0.78f, 0.42f, 0.36f), new Rgba(0.38f, 0.52f, 0.78f) };
        static readonly Rgba Line = new Rgba(0.96f, 0.96f, 0.92f), Grass = new Rgba(0.36f, 0.62f, 0.28f), White = new Rgba(0.95f, 0.95f, 0.95f);

        /// <summary>Labs: Net.lab for this mode (tests set it; a build reads --lab through the roster).</summary>
        public static string LabOverride = "";
        public string Lab => LabOverride != "" ? LabOverride : (Game != null ? Game.Roster.Lab : "");

        public long LevelSeed = -1;
        public int SizeI = 2;
        readonly List<GameObject>[] _sizeNodes = { new List<GameObject>(), new List<GameObject>(), new List<GameObject>() };
        readonly List<Collider>[] _sizeBars = { new List<Collider>(), new List<Collider>(), new List<Collider>() };
        public Transform Platform = null!;
        public double PenR = 6.0;
        readonly List<IDisposable> _subs = new List<IDisposable>();

        /// <summary>game.gd:259-266 _init.</summary>
        public override void Configure()
        {
            base.Configure();
            RoundTime = RoundTime_;
            CamDist = 8.5;
            FeelOff = new List<string> { "upright" };   // the mode owns the axis lock (animals stay on their feet)
            CamPitch = -24.0;
            KillY = -8.0;
            SpawnCenter = new Vec3(-6, 1, 0);
            _subs.Add(LevelSeedSync.Hook((GameSession)Game));
        }

        void OnDestroy()
        {
            foreach (var s in _subs) s.Dispose();
            _subs.Clear();
        }

        /// <summary>game.gd:271-285 size_of / court_cz / side / _size_for.</summary>
        public static CcSize SizeOf(int i) => Pg.Sizes[Math.Clamp(i, 0, Pg.Sizes.Length - 1)];
        public static double CourtCz(int i) => Pg.EdgeZ + SizeOf(i).Hz;
        public static double Side(int t) => t == 0 ? -1.0 : 1.0;
        public static int SizeFor(int n) => n <= 4 ? 0 : n <= 8 ? 1 : 2;

        GameObject Box(Vec3 size, Vec3 pos, Rgba c, bool collide = true) => Build.Box(transform, size, pos, c, default, collide);

        /// <summary>game.gd:291-327 build_static.</summary>
        public override void BuildStatic()
        {
            Box(new Vec3(80, 1, 80), new Vec3(0, -0.5f, -8), Grass);
            Build.Surround(transform, new Vec3(0, 0, -6), new Vec2(24, 24), 7);
            var big = SizeOf(2);
            float hx = (float)big.Hx, hz = (float)big.Hz, cz = (float)CourtCz(2);
            for (int t = 0; t < 2; t++)
                Box(new Vec3(hx, 0.06f, hz * 2.0f), new Vec3((float)Side(t) * hx * 0.5f, 0.03f, cz), CourtColors[t]);
            Box(new Vec3(0.12f, 0.07f, hz * 2.0f), new Vec3(0, 0.04f, cz), Line, false);
            var dim = new Rgba(Line.R * 0.85f, Line.G * 0.85f, Line.B * 0.85f);
            for (int i = 0; i < 2; i++)
            {
                var s = SizeOf(i);
                float z0 = (float)CourtCz(i);
                for (int t = 0; t < 2; t++)
                    Box(new Vec3(0.08f, 0.065f, (float)s.Hz * 2.0f), new Vec3((float)(Side(t) * s.Hx), 0.035f, z0), dim, false);
                Box(new Vec3((float)s.Hx * 2.0f, 0.065f, 0.08f), new Vec3(0, 0.035f, (float)(Pg.EdgeZ + s.Hz * 2.0)), dim, false);
            }
            foreach (float z in new[] { (float)Pg.EdgeZ, (float)Pg.EdgeZ + hz * 2.0f })
                Build.Cyl(transform, 0.07, 1.3, new Vec3(0, 0.65f, z), new Rgba(0.3f, 0.3f, 0.32f), Vec3.Zero, true);
            Box(new Vec3(0.05f, 0.55f, hz * 2.0f), new Vec3(0, 0.95f, cz), new Rgba(0.95f, 0.95f, 0.95f, 0.45f), false);
            Box(new Vec3(0.07f, 0.07f, hz * 2.0f), new Vec3(0, 1.24f, cz), White, false);
            Build.Barrier(transform, new Vec3(1.0f, 10.0f, hz * 2.0f + 2.0f), new Vec3(0, 5.0f, cz));
            Build.Board(transform, "CRITTER COURT", new Vec3(0, 0.08f, cz + hz - 1.6f), 0.0, 60);   // (Build.paint: TODO-L2)
            for (int i = 0; i < 3; i++)
                BuildHedges(i);
            BuildPen();
            ApplySize(2);
            if (Game.IsServer)
            {
                SetSeed(LevelSeedFor(SeedPrefix, new GdDict<string, object?> { ["seeded_labs"] = new List<object?>(SeedLabs) }, Lab));
                LevelSeedSync.SendAll(Game, LevelSeed);
            }
        }

        /// <summary>game.gd:330-339 _c_seed / _set_seed: once per match.</summary>
        public void OnLevelSeed(string method, long seed) => SetSeed(seed);

        void SetSeed(long s)
        {
            if (LevelSeed >= 0)
                return;
            LevelSeed = s;
        }

        public override string LevelKey() => LevelSeedSync.LevelKey(SeedPrefix, LevelSeed);
        public string CourtName() => LevelSeedSync.Label(LevelSeed, "Court");

        /// <summary>game.gd:356-363 tab_card: the court's number in the corner chip.</summary>
        public override TabCardData? TabCard()
        {
            if (LevelSeed < 0)
                return null;
            var c = TabCardData.FromMeta(GdFormat.F("critter_court:%d", LevelSeed), Title != "" && Title != "MODE" ? Title : MetaTable.Name, MetaTable.Card);
            c.Team = MetaTable.Card.Team + "  ·  " + CourtName();
            return c;
        }

        /// <summary>game.gd:554 on_player_spawned (the seed part): late joiners learn the seed.</summary>
        public override void OnPlayerSpawned(IPlayer p)
        {
            base.OnPlayerSpawned(p);
            if (Game.Roster.Players.Has(p.PeerId))
                LevelSeedSync.Send(Game, p.PeerId, LevelSeed);
        }

        /// <summary>game.gd:366-386 _build_hedges: four hedges round court size i, each with a tall player-only wall.</summary>
        void BuildHedges(int i)
        {
            var s = SizeOf(i);
            float hx = (float)s.Hx, hz = (float)s.Hz, cz = (float)CourtCz(i);
            const float h = 1.1f;
            var hedge = new Rgba(0.22f, 0.48f, 0.2f);
            var walls = new[]
            {
                (new Vec3(0.7f, h, hz * 2.0f + 0.7f), new Vec3(-hx - 0.35f, h * 0.5f, cz)),
                (new Vec3(0.7f, h, hz * 2.0f + 0.7f), new Vec3(hx + 0.35f, h * 0.5f, cz)),
                (new Vec3(hx * 2.0f + 1.4f, h, 0.7f), new Vec3(0, h * 0.5f, (float)Pg.EdgeZ - 0.35f)),
                (new Vec3(hx * 2.0f + 1.4f, h, 0.7f), new Vec3(0, h * 0.5f, (float)Pg.EdgeZ + hz * 2.0f + 0.35f)),
            };
            foreach (var (size, pos) in walls)
            {
                _sizeNodes[i].Add(Box(size, pos, hedge, false));
                var bar = Build.Barrier(transform, new Vec3(size.X, 7.0f, size.Z), new Vec3(pos.X, 3.5f, pos.Z));
                bar.name = GdFormat.F("hedge_bar%d", (long)i);
                _sizeBars[i].Add(bar.GetComponent<Collider>());
            }
        }

        /// <summary>game.gd:389-424 _build_pen: the mud moat, a ring of player-only bars, the fence, the platform (a
        /// cylinder whose radius shrinks during the round: <see cref="SetPenRadius"/>).</summary>
        void BuildPen()
        {
            var pen = Pg.Pen;
            float mud = (float)Pg.MudR;
            Box(new Vec3(mud * 2.0f, 0.08f, mud * 2.0f), pen + new Vec3(0, 0.04f, 0), new Rgba(0.36f, 0.24f, 0.13f), false);
            for (int a = 0; a < 12; a++)
            {
                double ang = Math.PI * 2.0 * a / 12.0;
                var p = pen + new Vec3((float)Math.Cos(ang), 0, (float)Math.Sin(ang)) * (mud + 0.3f);
                var bar = Build.Barrier(transform, new Vec3(5.2f, 8.0f, 0.6f), p + new Vec3(0, 4.0f, 0));
                bar.transform.localRotation = SmuckoDome.Game.Space.GdSpace.YawToUnity(-ang + Math.PI * 0.5);
            }
            var fence = new Rgba(0.92f, 0.92f, 0.88f);
            float f = mud + 0.3f;
            FenceLine(pen + new Vec3(-f, 0, -f), pen + new Vec3(f, 0, -f), fence);
            FenceLine(pen + new Vec3(-f, 0, -f), pen + new Vec3(-f, 0, f), fence);
            FenceLine(pen + new Vec3(f, 0, -f), pen + new Vec3(f, 0, f), fence);
            var plat = new GameObject("PenPlatform");
            plat.transform.SetParent(transform, false);
            plat.transform.localPosition = new Vector3(pen.X, (float)(PenY * 0.5), -pen.Z);
            Platform = plat.transform;
            var cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cyl.name = "platform";
            UnityEngine.Object.DestroyImmediate(cyl.GetComponent<Collider>());
            cyl.transform.SetParent(plat.transform, false);
            var mc = cyl.AddComponent<MeshCollider>();
            mc.sharedMesh = cyl.GetComponent<MeshFilter>().sharedMesh;
            mc.convex = true;
            cyl.GetComponent<MeshRenderer>().enabled = Looks.Draws;
            if (Looks.Draws)
                cyl.GetComponent<MeshRenderer>().material.color = new Color(0.66f, 0.5f, 0.32f);
            cyl.layer = gameObject.layer;
            SetPenRadius(6.0);
        }

        /// <summary>The platform's radius (game.gd _plat_shape.radius / _plat_mesh radii; the round shrinks it: CC-10).</summary>
        public void SetPenRadius(double r)
        {
            PenR = r;
            var c = Platform.Find("platform");
            c.localScale = new Vector3((float)(r * 2.0), (float)(PenY * 0.5), (float)(r * 2.0));
        }

        /// <summary>build.gd:305-313 fence_line (models: boxes here, visual only).</summary>
        void FenceLine(Vec3 a, Vec3 b, Rgba c)
        {
            var d = b - a;
            int n = Math.Max(1, (int)Math.Round(d.Length() / 1.75));
            for (int i = 0; i < n; i++)
            {
                var p = a + d * ((i + 0.5f) / n);
                var size = Math.Abs(d.X) > Math.Abs(d.Z) ? new Vec3(d.Length() / n, 1.0f, 0.1f) : new Vec3(0.1f, 1.0f, d.Length() / n);
                Box(size, p + new Vec3(0, 0.5f, 0), c, false);
            }
        }

        /// <summary>game.gd:465-472 _apply_size: only court size i's hedges show and block.</summary>
        public void ApplySize(int i)
        {
            SizeI = i;
            for (int k = 0; k < 3; k++)
            {
                foreach (var n in _sizeNodes[k])
                    if (n != null) n.SetActive(k == i);
                foreach (var b in _sizeBars[k])
                    if (b != null) b.enabled = k == i;
            }
        }
    }
}
