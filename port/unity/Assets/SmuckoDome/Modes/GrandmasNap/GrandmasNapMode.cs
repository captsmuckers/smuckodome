using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.GrandmasNap;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Modes.GrandmasNap;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.World;
using SmuckoDome.Net;
using UnityEngine;
using R = SmuckoDome.Core.Modes.GrandmasNap.NapRules;
using Pg = SmuckoDome.Core.GrandmasNap.GrandmasNapProcgen;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.GrandmasNap
{
    /// <summary>
    /// games/grandmas_nap/game.gd (GRANDMA'S NAP, 1 vs All) on RoundModeBase over Core <see cref="NapRules"/> (groups A-D)
    /// and <see cref="GrandmasNapProcgen"/>: cards P4-GN-07 (META, seed wiring), GN-08 (the house: rooms, walls, furniture
    /// as primitives + colliders, the seed's creaky boards and living-room cover), GN-09 (server wiring: the IT pick,
    /// recliners as frozen "chair" vehicles, noisy props, toys, cats, the jar, cookies, Grandma's inputs, the sight ray,
    /// the rules' calls, prop jolts / damage measured here) and GN-10 (the messages, prompts). Client visuals (eyelids,
    /// sight wedge, eye-level camera) are GrandmasNapMode.Visuals.cs (GN-11); labs in GrandmasNapMode.Labs.cs.
    /// Bots: Core NapBots (P4-GN-06) is still a stub, so bot_input isn't wired yet (gn_run, gn_win, gn_scale, gn_bots wait).
    /// TODO-L2: models, signs and hints, sounds (GnSoundMsg is sent; nothing plays it), the cat's "wander" walk model.
    /// </summary>
    public sealed partial class GrandmasNapMode : RoundModeBase, ILevelSeedReceiver
    {
        public static readonly ModeMeta MetaTable = new ModeMeta
        {
            Id = "grandmas_nap",
            Name = "GRANDMA'S NAP",
            Type = MatchFormat.OneVsAll,
            Music = "sneaky",
            Quick = true,
            MinPlayers = 3,
            MaxPlayers = 16,
            Author = "Claude",
            Card = new ModeCard
            {
                Goal = "Kids: steal cookies from the kitchen jar and bring them back to your FORT. Grandma: send them to bed.",
                How = new[]
                {
                    "Kids: you start at your FORT (the blanket tent in the bedroom). Sneak to the COOKIE JAR in the kitchen, at the far end of the house.",
                    "Hold {grab} at the jar for a cookie, carry it back and drop it in the FORT. Enough cookies in the FORT: the kids win.",
                    "Grandma naps in the living room in between. When she stirs, FREEZE: moving in her sight (12 m) sends you back to bed.",
                    "Grandma: you're blind but hear creaks, toys and crashes. {use} opens your eyes, {jump} fakes a snort, {slap} pokes the cane. The clock runs out: you win.",
                },
                Tip = "Standing perfectly still in front of Grandma is legal. Being slapped into motion by your cousin is not your fault. The hallway is long, but she can't see it.",
                Team = "1 vs All",
            },
            ShotCam = "0,34,14,0,0,-2",
            Settings = new[]
            {
                new GdDict<string, object?> { ["use"] = "level" },
                new GdDict<string, object?>
                {
                    ["use"] = "it", ["label"] = "GRANDMA", ["applies"] = "level", ["help"] = "Who plays Grandma: fewest turns first, or anyone.",
                    ["choices"] = new List<object?> { new List<object?> { "fair", "FAIR TURNS" }, new List<object?> { "random", "RANDOM" } },
                },
                new GdDict<string, object?>
                {
                    ["use"] = "rounds", ["help"] = "Every round has a new IT; points add up over all of them.",
                    ["choices"] = new List<object?> { new List<object?> { 1L, "1 ROUND" }, new List<object?> { 3L, "3 ROUNDS" }, new List<object?> { 5L, "5 ROUNDS" } },
                },
                new GdDict<string, object?> { ["use"] = "bots" },
            },
            Labs = new[] { "gn_seat", "gn_catch", "gn_noise", "gn_run", "gn_win", "gn_scale", "gn_rules", "gn_procgen", "gn_seed_net", "gn_bots", "grandmas_nap_settings" },
        };

        public override ModeMeta Meta => MetaTable;

        /// <summary>Labs: Net.lab for this mode (tests set it; a build reads --lab through the roster).</summary>
        public static string LabOverride = "";
        public string Lab => LabOverride != "" ? LabOverride : (Game != null ? Game.Roster.Lab : "");
        static readonly string[] ProcgenLabs = { "gn_procgen", "gn_seed_net", "gn_seed_client" };

        public readonly NapState S = new NapState();
        readonly NapRoster _r = new NapRoster();
        readonly NapEvents _ev = new NapEvents();
        public readonly GdDict<int, VehicleBody> Recliners = new GdDict<int, VehicleBody>();
        readonly GdDict<int, (double Value, double Fragility, double Health)> _dmg = new GdDict<int, (double, double, double)>();
        readonly GdDict<int, Vec3> _lastV = new GdDict<int, Vec3>();
        public readonly List<int> LabBots = new List<int>();
        public long LevelSeed = -1;
        public string LayoutHash = "";
        /// <summary>What was built from the seed (every creaky board and cover collider: position + size), for gn_seed_net.</summary>
        public string BuiltHash = "";
        readonly System.Text.StringBuilder _built = new System.Text.StringBuilder();
        double _now, _stT;
        GameSession Gs => (GameSession)Game;
        readonly List<IDisposable> _subs = new List<IDisposable>();

        static List<object?> L(params double[] v) { var o = new List<object?>(); foreach (var x in v) o.Add(x); return o; }
        static GdDict<string, object?> P(params (string K, object? V)[] kv) { var d = new GdDict<string, object?>(); foreach (var (k, v) in kv) d[k] = v; return d; }
        static readonly Rgba Cookie = new Rgba(0.78f, 0.55f, 0.3f);

        public override void Configure()
        {
            base.Configure();
            RoundTime = R.RoundTime;
            CamDist = 11.0;
            CamPitch = -55.0;
            SpawnCenter = R.SpawnCenter;
            KillY = -6.0;
            Rounds.PickItsAfter = PickItsAfter;
            Rounds.BeforeEndRound = w => { if (Phase == RoundPhase.Play) LabRoundEnd(w); };
            NetSetup();
        }

        void OnDestroy()
        {
            foreach (var s in _subs) s.Dispose();
            _subs.Clear();
            VisualsDispose();
        }

        // ================================================================== the level (every peer, game.gd:246-530)

        static readonly Rgba Wall = new Rgba(0.93f, 0.9f, 0.82f), WallSee = new Rgba(0.85f, 0.88f, 0.92f, 0.35f), Wood = new Rgba(0.55f, 0.36f, 0.2f),
            DarkWood = new Rgba(0.35f, 0.22f, 0.12f), Creaky = new Rgba(0.27f, 0.16f, 0.09f);

        void Box(Vec3 size, Vec3 pos, Rgba c, double yawDeg = 0.0, bool collide = true) => Build.Box(transform, size, pos, c, new Vec3(0, (float)yawDeg, 0), collide);

        /// <summary>_deco: a model (here a drawn box of its size) and an optional collider.</summary>
        void Deco(Vec3 pos, Vec3 fit, Rgba c, double yawDeg = 0.0, Vec3 solid = default)
        {
            Box(fit, pos + new Vec3(0, fit.Y * 0.5f, 0), c, yawDeg, false);
            if (solid != Vec3.Zero)
                Build.Collider(transform, solid, pos + new Vec3(0, solid.Y * 0.5f, 0));
        }

        public override void BuildStatic()
        {
            WallIn(new Vec3(-24.5f, -3, -18), new Vec3(23.5f, 0, 14));
            Box(new Vec3(50, 1, 34), new Vec3(-0.5f, -0.55f, -2), new Rgba(0.36f, 0.62f, 0.28f));
            // floors (top at y = 0)
            Box(new Vec3(8, 0.2f, 9), new Vec3(-15.0f, -0.1f, -3.5f), new Rgba(0.55f, 0.6f, 0.75f));
            Box(new Vec3(7, 0.2f, 9), new Vec3(-7.5f, -0.1f, -3.5f), new Rgba(0.55f, 0.78f, 0.62f));
            Box(new Vec3(8, 0.2f, 9), new Vec3(0, -0.1f, -3.5f), new Rgba(0.66f, 0.48f, 0.3f));
            Box(new Vec3(7, 0.2f, 9), new Vec3(7.5f, -0.1f, -3.5f), new Rgba(0.56f, 0.4f, 0.28f));
            Box(new Vec3(7, 0.2f, 9), new Vec3(14.5f, -0.1f, -3.5f), new Rgba(0.86f, 0.84f, 0.78f));
            Box(new Vec3(37, 0.2f, 3), new Vec3(-0.5f, -0.1f, 2.5f), new Rgba(0.6f, 0.43f, 0.27f));
            // walls (procgen.gd wall_rects: the validator walks the same ones); the outer ones see-through but solid
            var rects = Pg.WallRects();
            float h = (float)R.H;
            for (int i = 0; i < rects.Count; i++)
            {
                var rc = rects[i];
                var c = rc.GetCenter();
                if (i >= rects.Count - Pg.ArchPosts.Length)
                {
                    Box(new Vec3(rc.Size.X, 2.1f, rc.Size.Y), new Vec3(c.X, 1.05f, c.Y), Wood);
                    continue;
                }
                Box(new Vec3(rc.Size.X, h, rc.Size.Y), new Vec3(c.X, h * 0.5f, c.Y), i < 4 ? WallSee : Wall);
            }
            var hs = Pg.House;
            var hc = hs.GetCenter();
            Build.Barrier(transform, new Vec3(hs.Size.X + 0.4f, 6, 0.2f), new Vec3(hc.X, h + 3, hs.Position.Y));
            Build.Barrier(transform, new Vec3(hs.Size.X + 0.4f, 6, 0.2f), new Vec3(hc.X, h + 3, hs.End.Y));
            Build.Barrier(transform, new Vec3(0.2f, 6, hs.Size.Y + 0.4f), new Vec3(hs.Position.X, h + 3, hc.Y));
            Build.Barrier(transform, new Vec3(0.2f, 6, hs.Size.Y + 0.4f), new Vec3(hs.End.X, h + 3, hc.Y));
            for (int i = 1; i < Pg.RoomX.Length - 1; i++)   // lintels over the doors
            {
                double x = Pg.RoomX[i];
                var d = Math.Abs(x) < 5.0 ? Pg.WideDoor : Pg.SideDoor;
                Box(new Vec3(0.2f, 0.4f, d.Y - d.X), new Vec3((float)x, h - 0.2f, (d.X + d.Y) * 0.5f), Wall);
            }
            foreach (var gap in Pg.HallGaps)
            {
                if (gap[0] < 0.0 && gap[1] > 0.0)
                    continue;
                Box(new Vec3((float)(gap[1] - gap[0]), 0.4f, 0.2f), new Vec3((float)((gap[0] + gap[1]) * 0.5), h - 0.2f, 1.0f), Wall);
            }
            Box(new Vec3(2.0f, 0.5f, 0.3f), new Vec3(0, h - 0.25f, 1.0f), Wood);   // the arch
            BuildRooms();
            if (Game.IsServer)
            {
                BuildLevel(LevelSeedFor("gn", new GdDict<string, object?> { ["seeded_labs"] = new List<object?>(ProcgenLabs) }, Lab));
                LevelSeedSync.SendAll(Game, LevelSeed);
            }
            // (a client builds the seed's parts when the server says which seed: OnLevelSeed)
        }

        void BuildRooms()
        {
            // bedroom (game.gd:405-410) + the FORT (413-450)
            Deco(new Vec3(-12.0f, 0, -7.0f), new Vec3(1.0f, 0.55f, 2.0f), new Rgba(0.7f, 0.75f, 0.9f), 0, new Vec3(1.0f, 0.55f, 2.0f));
            Deco(new Vec3(-18.4f, 0, -1.0f), new Vec3(1.0f, 0.55f, 2.0f), new Rgba(0.7f, 0.75f, 0.9f), 180, new Vec3(1.0f, 0.55f, 2.0f));
            Deco(new Vec3(-11.4f, 0, -0.5f), new Vec3(1.4f, 2.0f, 0.5f), Wood, -90, new Vec3(0.5f, 2.0f, 1.4f));
            var lo = Pg.Fort.Position;
            var hi = Pg.Fort.End;
            var fc = Pg.FortC;
            Box(new Vec3(3.0f, 0.04f, 3.0f), new Vec3(fc.X, 0.02f, fc.Y), new Rgba(0.98f, 0.88f, 0.6f), 0, false);
            for (int k = 0; k < 4; k++)
            {
                float x = k % 2 == 0 ? lo.X + 0.25f : hi.X - 0.25f;
                float z = k < 2 ? lo.Y + 0.25f : hi.Y - 0.25f;
                Box(new Vec3(0.5f, 0.9f, 0.5f), new Vec3(x, 0.45f, z), Wood, 0, false);
                Build.Collider(transform, new Vec3(0.3f, 0.9f, 0.3f), new Vec3(x, 0.45f, z));
            }
            Box(new Vec3(3.3f, 0.04f, 1.75f), new Vec3(fc.X, 1.25f, fc.Y - 0.75f), new Rgba(0.85f, 0.3f, 0.4f), 0, false);
            Box(new Vec3(3.3f, 0.04f, 1.75f), new Vec3(fc.X, 1.25f, fc.Y + 0.75f), new Rgba(0.3f, 0.5f, 0.85f), 0, false);
            Box(new Vec3(0.04f, 1.0f, 3.1f), new Vec3(lo.X - 0.02f, 0.6f, fc.Y), new Rgba(0.3f, 0.5f, 0.85f), 0, false);
            Box(new Vec3(3.1f, 1.0f, 0.04f), new Vec3(fc.X, 0.6f, lo.Y - 0.02f), new Rgba(0.95f, 0.75f, 0.3f), 0, false);
            // playroom, living room, dining room (game.gd:455-478)
            Deco(new Vec3(-4.6f, 0, -6.6f), new Vec3(0.5f, 0.55f, 0.5f), Wood, 0, new Vec3(0.5f, 0.55f, 0.5f));
            Deco(new Vec3(0, 0, -7.6f), new Vec3(1.6f, 0.6f, 0.5f), DarkWood, 0, new Vec3(1.6f, 0.6f, 0.5f));
            Box(new Vec3(0.9f, 0.7f, 0.5f), new Vec3(0, 0.95f, -7.6f), new Rgba(0.25f, 0.25f, 0.28f), 0, false);
            Deco(new Vec3(7.0f, 0, -2.5f), new Vec3(1.6f, 0.75f, 1.0f), Wood, 0, new Vec3(1.6f, 0.75f, 1.0f));
            Deco(new Vec3(5.9f, 0, -2.5f), new Vec3(0.5f, 0.9f, 0.5f), Wood, -90, new Vec3(0.5f, 0.5f, 0.5f));
            Deco(new Vec3(8.1f, 0, -2.5f), new Vec3(0.5f, 0.9f, 0.5f), Wood, 90, new Vec3(0.5f, 0.5f, 0.5f));
            Deco(new Vec3(7.5f, 0, -7.6f), new Vec3(1.4f, 2.0f, 0.5f), Wood, 0, new Vec3(1.4f, 2.0f, 0.5f));
            // kitchen: counter, the jar (static: never grabbed), stove, fridge (game.gd:481-492)
            float kx = (float)R.KitchenX;
            Box(new Vec3(4.0f, 0.95f, 1.2f), new Vec3(kx + 2.0f, 0.475f, -7.4f), new Rgba(0.92f, 0.9f, 0.86f));
            Box(new Vec3(4.0f, 0.05f, 1.25f), new Vec3(kx + 2.0f, 0.97f, -7.4f), new Rgba(0.45f, 0.42f, 0.4f), 0, false);
            Build.Cyl(transform, 0.25, 0.4, R.Jar + new Vec3(0, 0.2f, 0), new Rgba(0.75f, 0.9f, 1.0f, 0.35f));
            Build.Cyl(transform, 0.27, 0.06, R.Jar + new Vec3(0, 0.43f, 0), new Rgba(0.85f, 0.25f, 0.2f), default, false);
            Deco(new Vec3(kx - 0.6f, 0, -7.45f), new Vec3(0.9f, 0.95f, 0.8f), new Rgba(0.85f, 0.85f, 0.85f), 0, new Vec3(0.9f, 0.95f, 0.8f));
            Deco(new Vec3(17.45f, 0, -5.4f), new Vec3(0.8f, 2.0f, 0.8f), new Rgba(0.95f, 0.95f, 0.95f), -90, new Vec3(0.8f, 2.0f, 0.8f));
        }

        /// <summary>game.gd:314-338 _build_level: the seed's parts (the creaky boards, the living room's cover), once.</summary>
        public void BuildLevel(long s)
        {
            if (LevelSeed >= 0)
                return;
            LevelSeed = s;
            var g = Pg.Generate(s);
            S.PathRows = new List<int>(g.Rows);
            S.KitchenSafe = g.Safe;
            S.Creaks = R.CreakRects(S.PathRows, S.KitchenSafe);
            var routes = new Vec3[R.Routes.Length][];
            for (int i = 0; i < routes.Length; i++)
                routes[i] = (Vec3[])R.Routes[i].Clone();
            var r0 = new List<Vec3>(R.Routes[0][..3]);
            foreach (var p in Pg.BotRoute(g.Cover))
                r0.Add(new Vec3(p.X, 0, p.Y));
            r0.AddRange(R.Routes[0][5..]);
            routes[0] = r0.ToArray();
            S.Routes = routes;
            foreach (var r in S.Creaks)
            {
                var c = r.GetCenter();
                Box(new Vec3(r.Size.X - 0.05f, 0.02f, r.Size.Y - 0.05f), new Vec3(c.X, 0.012f, c.Y), Creaky, 0, false);
                _built.Append(GdFormat.F("c%.2f,%.2f,%.2f,%.2f;", (double)r.Position.X, (double)r.Position.Y, (double)r.Size.X, (double)r.Size.Y));
            }
            foreach (var cv in g.Cover)
                BuildCover(cv);
            var lay = new System.Text.StringBuilder(GdFormat.F("%d:%s:%d:", s, string.Join("", g.Rows), (long)g.Safe));
            foreach (var cv in g.Cover)
                lay.Append(GdFormat.F("%s@%.2f,%.2f,%.0f;", cv.K, (double)cv.P.X, (double)cv.P.Y, cv.Yaw));
            LayoutHash = Hash(lay.ToString());
            BuiltHash = Hash(_built.ToString());
        }

        /// <summary>game.gd:341-375 _build_cover: a drawn piece + its collider.</summary>
        void BuildCover(GnCover c)
        {
            var p = new Vec3(c.P.X, 0, c.P.Y);
            var f = Pg.Foot(c);
            var sz = Pg.Kinds[c.K].S;
            var solid = new Vec3(f.Size.X, sz.Y, f.Size.Y);
            var col = c.K switch
            {
                "clock" => DarkWood,
                "bookcase" => Wood,
                "plant" => new Rgba(0.25f, 0.55f, 0.25f),
                "sofa" => new Rgba(0.55f, 0.35f, 0.4f),
                "toybox" => new Rgba(0.85f, 0.35f, 0.3f),
                _ => Wood,
            };
            Box(new Vec3(sz.X, sz.Y, sz.Z), p + new Vec3(0, sz.Y * 0.5f, 0), col, c.Yaw, false);
            Build.Collider(transform, solid, p + new Vec3(0, solid.Y * 0.5f, 0));
            _built.Append(GdFormat.F("k%.2f,%.2f,%.2f,%.2f,%.2f;", (double)p.X, (double)p.Z, (double)solid.X, (double)solid.Y, (double)solid.Z));
        }

        /// <summary>Seeded.layout_hash's role (md5 there): a short stable digest to compare peers.</summary>
        static string Hash(string s)
        {
            using var md5 = System.Security.Cryptography.MD5.Create();
            var b = md5.ComputeHash(System.Text.Encoding.UTF8.GetBytes(s));
            return BitConverter.ToString(b, 0, 6).Replace("-", "").ToLowerInvariant();
        }

        public override string LevelKey() => LevelSeedSync.LevelKey("gn", LevelSeed);
        public string HouseName() => LevelSeedSync.Label(LevelSeed, "House");

        /// <summary>game.gd:308-310 _c_seed (LevelSeedSync, card S-FW-05b).</summary>
        public void OnLevelSeed(string method, long seed) => BuildLevel(seed);

        // ================================================================== the rules' view (server)

        public PlayerBody? PlayerOf(int pid) => Game.PlayersByPeer.TryGetValue(pid, out var p) && p is PlayerBody pb && pb.Valid ? pb : null;
        static int GrabbersOf(EntityBase e) => e.Meta.TryGetValue("grabbers", out var g) ? (int)GdVar.Int(g) : 0;
        static int ToucherOf(EntityBase e) => e.Meta.TryGetValue("last_toucher", out var t) ? (int)GdVar.Int(t) : 0;

        public NapRoster Sync()
        {
            _r.Everyone = Everyone();
            _r.Names.Clear();
            foreach (var kv in Game.Roster.Players)
                _r.Names[kv.Key] = kv.Value.Name;
            _r.Bodies.Clear();
            foreach (var kv in Game.PlayersByPeer)
            {
                if (!(kv.Value is PlayerBody pb) || !pb.Valid)
                    continue;
                var g = pb.GrabTarget as EntityBase;
                _r.Bodies[kv.Key] = new NapBody
                {
                    Pid = kv.Key, PName = pb.PName, Pos = pb.Position, Vel = pb.Velocity, AimFlat = pb.AimFlat, Knocked = pb.Knocked, Mass = pb.Mass,
                    Grounded = pb.Ground() != null, GrabPlayer = g is PlayerBody gp ? gp.PeerId : 0,
                    GrabCookie = g != null && g.Meta.Has("cookie") ? g.Eid : 0,
                };
            }
            S.Its = new List<int>(Rounds.Its);
            S.Phase = Phase == RoundPhase.Play ? "play" : Phase == RoundPhase.Countdown ? "countdown" : Phase == RoundPhase.Post ? "post" : "done";
            S.RoundLeft = RoundLeft;
            S.Lab = Lab;
            S.Now = _now;
            S.Inputs.Clear();
            foreach (var kv in Game.Inputs)
                S.Inputs[kv.Key] = new NapInput { B = (int)kv.Value.Held, A = kv.Value.Aim == Vec3.Zero ? (Vec3?)null : kv.Value.Aim,
                    Gn = _gnWritten.TryGetValue(kv.Key, out var gw) && gw.Equals(kv.Value) };   // ("gn": the empty input we wrote last tick)
            S.CookieEnts.Clear();
            S.Props.Clear();
            foreach (var e in Game.Entities.Values())
            {
                if (!(e is PropBody pr) || !pr.Valid)
                    continue;
                bool cookie = pr.Meta.Has("cookie");
                bool cat = S.CatSt.Has(pr.Eid);
                if (cookie)
                    S.CookieEnts[pr.Eid] = new NapCookie { Eid = pr.Eid, Pos = pr.Position, Grabbers = GrabbersOf(pr), LastToucher = ToucherOf(pr) };
                if (cookie || cat || S.Noisy.Has(pr.Eid))
                    S.Props[pr.Eid] = new NapProp
                    {
                        Eid = pr.Eid, Pos = pr.Position, Vel = pr.Velocity, Up = Vec3.Transform(Vec3.UnitY, pr.Rotation).Y, Grabbers = GrabbersOf(pr),
                        LastToucher = ToucherOf(pr), IsCat = cat, IsCookie = cookie,
                    };
            }
            return _r;
        }

        /// <summary>The rules' calls and announcements, in order.</summary>
        void Apply()
        {
            var calls = new List<NapCall>(_ev.Calls);
            var said = new List<(string, bool)>(_ev.Said);
            _ev.Calls.Clear();
            _ev.Said.Clear();
            foreach (var (t, big) in said)
                Game.Announce(t, big);
            foreach (var c in calls)
            {
                var p = PlayerOf(c.Pid);
                switch (c.Kind)
                {
                    case NapCallKind.Respawn:
                        if (p != null) Respawn(p, c.Pos);
                        break;
                    case NapCallKind.End:
                        EndRound(c.Winners ?? new List<int>());
                        break;
                    case NapCallKind.Sound:
                        SendSound(c.Text, c.Pos, c.F, c.F2);
                        break;
                    case NapCallKind.Send:
                        SendTo(c.Pid, c.Text, c.Args ?? Array.Empty<object>());
                        break;
                    case NapCallKind.Knock:
                        p?.Knock(c.F);
                        break;
                    case NapCallKind.Impulse:
                        p?.ApplyCentralImpulse(c.Pos);
                        break;
                    case NapCallKind.Release:
                        p?.Release();
                        break;
                    case NapCallKind.Grab:
                        if (p != null && Game.Entities.TryGetValue(c.Eid, out var ge))
                            p.Grab(ge);
                        break;
                    case NapCallKind.Points:
                        AddPoints(c.Pid, c.F);
                        break;
                    case NapCallKind.Helper:
                        CreditHelper(c.Pid);
                        break;
                    case NapCallKind.Spawn:
                    {
                        var dark = L(0.3, 0.17, 0.1);
                        var ck = Gs.SpawnAs(c.Eid, "prop", c.Pos, Quat.Identity, P(("name", "Cookie"), ("parts", new List<object?>
                        {
                            P(("shape", "cyl"), ("radius", 0.22), ("height", 0.07), ("color", L(Cookie.R, Cookie.G, Cookie.B))),
                            P(("shape", "sphere"), ("radius", 0.04), ("offset", L(0.08, 0.04, 0.02)), ("color", dark), ("nocol", true)),
                            P(("shape", "sphere"), ("radius", 0.04), ("offset", L(-0.06, 0.04, 0.07)), ("color", dark), ("nocol", true)),
                            P(("shape", "sphere"), ("radius", 0.04), ("offset", L(-0.03, 0.04, -0.09)), ("color", dark), ("nocol", true)),
                        }), ("mass", 0.6), ("fragility", 0.0), ("bounce", 0.1), ("adamp", 6.0)));
                        ((EntityBase)ck).Meta["cookie"] = true;
                        break;
                    }
                    case NapCallKind.Despawn:
                        if (Game.Entities.ContainsKey(c.Eid)) Gs.Despawn(c.Eid);
                        break;
                    case NapCallKind.Fx:
                        Game.Fx(c.Text, c.Pos, c.F);
                        break;
                }
                OnLabCall(c);
            }
        }

        // ================================================================== the round machine (game.gd:625-760)

        public override void ServerStart()
        {
            switch (Lab)
            {
                case "gn_catch": SpawnLabBots(4); break;
                case "gn_noise": SpawnLabBots(3); break;
                case "gn_run": SpawnLabBots(1); break;
                case "gn_win": SpawnLabBots(3); break;
                case "gn_scale": SpawnLabBots(11); break;
                case "gn_bots": SpawnLabBots(5); break;
                case "gn_rules": SpawnLabBots(2); break;
            }
            base.ServerStart();
        }

        void SpawnLabBots(int n)
        {
            for (int k = 0; k < n; k++)
            {
                int pid = 900 + k;
                var col = Rgba.FromHsv(k * 0.27, 0.6, 0.9);
                Gs.SpawnAt("player", RoundSpawn(pid, k + 1), Quat.Identity,
                    P(("peer", (long)pid), ("name", "Bot" + "ABCDEFGHIJK"[k]), ("color", L(col.R, col.G, col.B))));
                LabBots.Add(pid);
            }
        }

        int ForcedIt() => Lab.StartsWith("gn_", StringComparison.Ordinal) && Lab != "gn_scale" && Lab != "gn_bots" ? 1 : 0;

        /// <summary>game.gd:654-659 _pick_its: a lab's forced Grandma first.</summary>
        List<int> PickItsAfter(List<int> its)
        {
            int f = ForcedIt();
            if (f == 0)
                return its;
            var other = its.FindAll(x => x != f);
            return its.Count < 2 || other.Count == 0 ? new List<int> { f } : new List<int> { f, other[0] };
        }

        public override List<int> TimeoutWinners() => R.TimeoutWinners(S, Sync());   // deliberate: Grandma wins on the clock

        public override Vec3 RoundSpawn(int pid, int i) => R.RoundSpawn(Rounds.Its, pid, i);
        public override Vec3 SpawnPoint(int pid, int idx) => RoundSpawn(pid, idx);
        public override Vec3? BenchSpot(IPlayer p) => R.BenchSpot;

        public override void OnPlayerSpawned(IPlayer p)
        {
            LevelSeedSync.Send(Game, p.PeerId, LevelSeed);   // late joiners build the same house (a second copy is ignored)
            if (IsIt(p.PeerId))
                Seat(p.PeerId);
            else if (InRound(p.PeerId))
                Respawn(p, RoundSpawn(p.PeerId, Players().Count));
        }

        /// <summary>game.gd:687-723 setup_round + _open_jar2 + _setup_its + _spawn_props.</summary>
        public override void SetupRound(int n)
        {
            foreach (var kv in Recliners)
                if (kv.Value.Valid) Gs.Despawn(kv.Value.Eid);
            Recliners.Clear();
            foreach (int id in new List<int>(S.Cats))
                if (Game.Entities.ContainsKey(id)) Gs.Despawn(id);
            foreach (int id in S.Noisy.Keys())
                if (Game.Entities.ContainsKey(id)) Gs.Despawn(id);
            S.Cats.Clear();
            S.CatSt.Clear();
            S.Noisy.Clear();
            S.JoltT.Clear();
            S.Bs.Clear();
            _dmg.Clear();
            _lastV.Clear();
            if (S.Jar2 >= 0 && Game.Entities.ContainsKey(S.Jar2))
                Gs.Despawn(S.Jar2);
            var ro = Sync();
            R.SetupRound(S, ro, SpawnJar2, _ev);
            SetupRecliners();
            Apply();
            SpawnProps();
        }

        int SpawnJar2()
        {
            var j = Gs.SpawnAt("prop", R.Jar2Pos + new Vec3(0, 0.2f, 0), Quat.Identity, P(("name", ""), ("parts", new List<object?>
            {
                P(("shape", "cyl"), ("radius", 0.25), ("height", 0.4), ("color", L(0.75, 0.9, 1.0, 0.35))),
                P(("shape", "cyl"), ("radius", 0.27), ("height", 0.06), ("offset", L(0, 0.23, 0)), ("color", L(0.85, 0.25, 0.2)), ("nocol", true)),
                P(("shape", "cyl"), ("radius", 0.17), ("height", 0.12), ("offset", L(0, -0.08, 0)), ("color", L(Cookie.R, Cookie.G, Cookie.B)), ("nocol", true)),
            }), ("frozen", true), ("nograb", true), ("mass", 1.0), ("fragility", 0.0)));
            return j.Eid;
        }

        /// <summary>game.gd:731-740 the recliners: frozen "chair" vehicles, no_exit.</summary>
        void SetupRecliners()
        {
            foreach (var kv in S.It)
            {
                int k = kv.Value.Idx;
                var v = (VehicleBody)Gs.SpawnAt("vehicle", R.Seats[k], Quat.CreateFromAxisAngle(Vec3.UnitY, (float)R.SeatYaw[k]),
                    P(("kind", "chair"), ("no_exit", true), ("color", k == 0 ? L(0.55, 0.3, 0.35) : L(0.3, 0.4, 0.3))));
                v.Freeze = true;
                v.Meta["nograb"] = true;
                Recliners[kv.Key] = v;
                Seat(kv.Key);
            }
        }

        /// <summary>game.gd:763-776 _seat</summary>
        void Seat(int pid)
        {
            var p = PlayerOf(pid);
            if (p == null || !Recliners.TryGetValue(pid, out var v) || !v.Valid)
                return;
            if (p.Vehicle == v)
                return;
            if (p.Vehicle is VehicleBody cur && cur.Valid)
                cur.Remove(p, false);
            if (v.Driver != null && v.Driver != p)
                v.Remove(v.Driver, false);
            v.Enter(p);
        }

        /// <summary>game.gd:779-806 _spawn_props (+ 809-822 the cats).</summary>
        void SpawnProps()
        {
            void Noisy(string name, Vec3 at, List<object?> parts, double mass, double frag, double value)
            {
                var e = Gs.SpawnAt("prop", at, Quat.Identity, P(("name", name), ("parts", parts), ("mass", mass), ("fragility", frag), ("value", value)));
                S.Noisy[e.Eid] = new NapNoisy();
                _dmg[e.Eid] = (value, frag, 1.0);
            }
            List<object?> Cyl(double r, double h, Rgba c, double oy = 0) => new List<object?> { P(("shape", "cyl"), ("radius", r), ("height", h), ("offset", L(0, oy, 0)), ("color", L(c.R, c.G, c.B))) };
            Noisy("Lamp", new Vec3(-1.6f, 0.81f, -1.2f), Cyl(0.18, 1.6, new Rgba(0.9f, 0.85f, 0.6f)), 6.0, 2.0, 80);
            var plates = new List<object?>();
            for (int k = 0; k < 3; k++)
                plates.Add(P(("shape", "cyl"), ("radius", 0.15), ("height", 0.03), ("offset", L(0, k * 0.035, 0)), ("color", L(1, 1, 1))));
            Noisy("Plates", new Vec3(7.55f, 0.82f, -2.25f), plates, 3.0, 4.0, 40);
            Noisy("Coat rack", new Vec3(-3.0f, 0.91f, 3.5f), Cyl(0.2, 1.8, Wood), 8.0, 1.0, 30);
            Noisy("Vase", new Vec3(-4.6f, 0.72f, -6.6f), Cyl(0.12, 0.32, new Rgba(0.4f, 0.6f, 0.9f)), 2.0, 5.0, 25);
            Noisy("Umbrellas", new Vec3(8.0f, 0.26f, 3.4f), Cyl(0.18, 0.5, new Rgba(0.5f, 0.5f, 0.55f)), 3.0, 0.0, 0);
            // the playroom's toys (game.gd:171-179)
            var toys = new (Vec3 At, string Name, List<object?> Parts)[]
            {
                (new Vec3(-8.0f, 0.3f, -5.6f), "Block tower", new List<object?>
                {
                    P(("shape", "box"), ("size", L(0.3, 0.3, 0.3)), ("color", L(0.9, 0.3, 0.3))),
                    P(("shape", "box"), ("size", L(0.25, 0.25, 0.25)), ("offset", L(0.02, 0.28, 0)), ("color", L(0.3, 0.6, 0.95))),
                    P(("shape", "box"), ("size", L(0.2, 0.2, 0.2)), ("offset", L(-0.02, 0.5, 0.01)), ("color", L(0.95, 0.85, 0.25))),
                }),
                (new Vec3(-6.0f, 0.2f, -4.6f), "Toy drum", new List<object?>
                {
                    P(("shape", "cyl"), ("radius", 0.2), ("height", 0.25), ("color", L(0.85, 0.25, 0.25))),
                    P(("shape", "cyl"), ("radius", 0.21), ("height", 0.03), ("offset", L(0, 0.13, 0)), ("color", L(0.96, 0.94, 0.88)), ("nocol", true)),
                }),
                (new Vec3(-9.6f, 0.2f, -3.0f), "Toy truck", new List<object?>
                {
                    P(("shape", "box"), ("size", L(0.45, 0.2, 0.25)), ("color", L(0.95, 0.75, 0.2))),
                    P(("shape", "box"), ("size", L(0.15, 0.15, 0.22)), ("offset", L(0.12, 0.17, 0)), ("color", L(0.3, 0.55, 0.9))),
                }),
            };
            foreach (var (at, name, parts) in toys)
            {
                var t = Gs.SpawnAt("prop", at, Quat.Identity, P(("name", name), ("parts", parts), ("mass", 1.0), ("fragility", 0.0), ("bounce", 0.4)));
                S.Noisy[t.Eid] = new NapNoisy();
            }
            if (Lab == "gn_catch" || Lab == "gn_noise" || Lab == "gn_seat" || Lab == "gn_win" || Lab == "gn_run")
                return;   // no cats: they would wander into the measurements
            SpawnCat("Biscuit", new Vec3(0, 0, -3.5f), new Rgba(0.95f, 0.55f, 0.2f));
            if (Everyone().Count >= 9)
                SpawnCat("Pickles", new Vec3(-2, 0, 2.5f), new Rgba(0.55f, 0.55f, 0.6f));
        }

        void SpawnCat(string name, Vec3 home, Rgba c)
        {
            var d = L(c.R * 0.7, c.G * 0.7, c.B * 0.7);
            var cat = Gs.SpawnAt("prop", home + Vec3.UnitY * 0.25f, Quat.Identity, P(("name", name), ("parts", new List<object?>
            {
                P(("shape", "box"), ("size", L(0.25, 0.25, 0.5)), ("color", L(c.R, c.G, c.B))),
                P(("shape", "sphere"), ("radius", 0.14), ("offset", L(0, 0.12, -0.3)), ("color", L(c.R, c.G, c.B))),
                P(("shape", "box"), ("size", L(0.06, 0.08, 0.03)), ("offset", L(-0.07, 0.27, -0.32)), ("color", d), ("nocol", true)),
                P(("shape", "box"), ("size", L(0.06, 0.08, 0.03)), ("offset", L(0.07, 0.27, -0.32)), ("color", d), ("nocol", true)),
            }), ("mass", 4.0), ("fragility", 0.0), ("bounce", 0.3)));
            ((EntityBase)cat).Meta["cat"] = true;
            S.Cats.Add(cat.Eid);
            S.CatSt[cat.Eid] = new NapCat();
            _catHome[cat.Eid] = home;
        }

        readonly GdDict<int, Vec3> _catHome = new GdDict<int, Vec3>();
        readonly GdDict<int, (double T, Vec3 Dir)> _catWander = new GdDict<int, (double, Vec3)>();

        /// <summary>prop.gd:322-336 ai "wander": mill about near home, stay upright unless launched.</summary>
        void CatsWander(double dt)
        {
            var g = Game.Rng;
            foreach (int id in S.Cats)
            {
                if (!(Game.Entities.TryGetValue(id, out var e) && e is PropBody cat && cat.Valid) || GrabbersOf(cat) > 0)
                    continue;
                var st = _catWander.Get(id, (0.0, Vec3.Zero));
                st.T -= dt;
                if (st.T <= 0.0)
                {
                    st.T = g.RandfRange(1.5, 3.5);
                    double a = g.Randf() * Math.PI * 2;
                    st.Dir = g.Randf() < 0.7 ? new Vec3((float)Math.Cos(a), 0, (float)Math.Sin(a)) : Vec3.Zero;
                }
                _catWander[id] = st;
                var dir = st.Dir;
                var toHome = _catHome.Get(id, Vec3.Zero) - cat.Position;
                toHome.Y = 0;
                if (toHome.Length() > 4.0f)
                    dir = Vec3.Normalize(toHome);
                var hv = new Vec3(cat.Velocity.X, 0, cat.Velocity.Z);
                var up = Vec3.Transform(Vec3.UnitY, cat.Rotation);
                if (up.Y > 0.3f || hv.Length() < 1.0f)
                    cat.ApplyCentralForce((dir * 1.4f - hv) * 3.0f * cat.Mass);
                cat.ApplyTorque(Vec3.Cross(up, Vec3.UnitY) * cat.Mass * 25.0f - cat.AngularVelocity * cat.Mass * 3.0f);
            }
        }

        /// <summary>game.gd:826-839 _ensure_its: round 1 picks before anyone has spawned; pick (and seat) Grandma once
        /// there are people.</summary>
        void EnsureIts()
        {
            if (Phase == RoundPhase.Done || Phase == RoundPhase.Post)
                return;
            bool need = Everyone().Count >= 2 || ForcedIt() != 0;
            if (Rounds.Its.Count == 0 && need && Everyone().Count > 0)
            {
                Rounds.PickIts();
                foreach (var kv in Recliners)
                    if (kv.Value.Valid) Gs.Despawn(kv.Value.Eid);
                Recliners.Clear();
                var ro = Sync();
                R.SetupIts(S, ro);
                SetupRecliners();
                int i = 0;
                foreach (var p in Players())
                    if (!IsIt(p.PeerId))
                        Respawn(p, RoundSpawn(p.PeerId, i++));
                var names = new List<string>();
                foreach (int pid in Rounds.Its) names.Add(PNameOf(pid));
                Game.Announce("GRANDMA: " + string.Join(" & ", names), true);
            }
            else if (Phase == RoundPhase.Play && Rounds.Its.Count > 0 && R.PresentIts(S, Sync()).Count == 0 && !Lab.StartsWith("gn_", StringComparison.Ordinal))
                EndRound(R.CrowdIds(S, Sync()));   // every IT left
        }

        // ================================================================== ticks (game.gd:842-950)

        public override void ServerTick(double dt)
        {
            _now += dt;
            if (Lab == "gn_seed_net")
                return;   // game.gd:846-849: the seed lab only builds and compares (no round)
            EnsureIts();
            if (Phase == RoundPhase.Countdown && S.It.Count > 0)
                R.CalcTarget(S, Sync());
            // _drive_bots (top of the tick, before the machine): bots, the labs' inputs, then Grandma's
            DriveBots(dt);
            LabDrive(dt);
            ItInputs(dt);
            base.ServerTick(dt);
            if (Phase == RoundPhase.Play)
                CatsWander(dt);
            _stT -= dt;
            if (_stT <= 0.0)
            {
                _stT = 0.1;
                BroadcastState();
            }
        }

        double _botT;

        double Skill(int pid) => Core.Bots.BotRules.Skill(pid, Game.Roster.Players.TryGetValue(pid, out var e) ? e.Name : PNameOf(pid), null, Game.Rng);

        /// <summary>The bots' brain (game.gd:1510-1717): NapBotsEngine until Core's P4-GN-06 NapBots.BotInput lands (same
        /// signature: swap this one call).</summary>
        InputFrame? NapBot(int pid, double t) =>
            NapBotsEngine.BotInput(S, Sync(), pid, t, Skill, pid2 => Core.Bots.BotRules.Reaction(Skill(pid2)), Game.Rng);

        /// <summary>round_mode.gd:694-700 _drive_bots: the lab's bot kids, and the host, play with bot_input.</summary>
        void DriveBots(double dt)
        {
            if (LabBots.Count == 0 || Phase == RoundPhase.Done)
                return;
            _botT += dt;
            foreach (int pid in LabBots)
                Game.Inputs[pid] = NapBot(pid, _botT) ?? new InputFrame { CamOrigin = GdVec.Inf };
            Game.Inputs[1] = NapBot(1, _botT) ?? new InputFrame { CamOrigin = GdVec.Inf };
        }

        public override InputFrame? BotInput(int pid, double t) => NapBot(pid, t);

        /// <summary>game.gd:876-912 _it_inputs (Core ItInputs; the engine then poses the recliner and hands the engine an
        /// empty input: the chair never drives).</summary>
        void ItInputs(double dt)
        {
            var ro = Sync();
            foreach (int pid in S.It.Keys())
                Seat(pid);
            R.ItInputs(S, ro, dt);
            foreach (var kv in S.It)
            {
                int pid = kv.Key;
                if (PlayerOf(pid) == null)
                    continue;
                var a = S.Inputs.TryGetValue(pid, out var ni) && ni.A is Vec3 av ? av : R.Fwd(kv.Value.Yaw);
                var gf = new InputFrame { Aim = a, CamOrigin = GdVec.Inf };
                Game.Inputs[pid] = gf;
                _gnWritten[pid] = gf;
                if (Lab == "gn_seat")
                    LabSwivel(kv.Value, dt);
                if (Recliners.TryGetValue(pid, out var v) && v.Valid)
                {
                    v.Position = kv.Value.Seat;
                    v.Rotation = Quat.CreateFromAxisAngle(Vec3.UnitY, (float)kv.Value.Yaw);
                    v.Velocity = Vec3.Zero;
                    v.AngularVelocity = Vec3.Zero;
                }
            }
        }

        public override void RoundTick(double dt)
        {
            var ro = Sync();
            PropShocks(ro);
            R.RoundTick(S, ro, dt, Clear, SpawnCookieEid, _ev);
            R.TickProps(S, ro, _ev);
            Apply();
            LabMeasure(dt);
        }

        int SpawnCookieEid(Vec3 at) => Gs.ReserveEid();

        /// <summary>game.gd:1075-1088 the sight ray: two rays from her eyes (0.7 m and 0.1 m up the kid), world layer,
        /// past every IT and recliner and the kid.</summary>
        bool Clear(int itPid, NapBody b)
        {
            if (!S.It.TryGetValue(itPid, out var it) || !(Game.Physics is SessionPhysics ph))
                return false;
            var eye = R.Eye(it);
            var excl = new List<int> { b.Pid };
            foreach (var kv in S.It)
            {
                if (PlayerOf(kv.Key) is PlayerBody q) excl.Add(q.Eid);
                if (Recliners.TryGetValue(kv.Key, out var v) && v.Valid) excl.Add(v.Eid);
            }
            if (PlayerOf(b.Pid) is PlayerBody kid) excl.Add(kid.Eid);
            foreach (var up in new[] { 0.7f, 0.1f })
                if (ph.Ray(eye, b.Pos + Vec3.UnitY * up, 1u, excl) == null)
                    return true;
            return false;
        }

        /// <summary>prop.gd:223-243 measured here for this mode's noisy props, cats and cookies (PropBody has no jolt /
        /// damage yet): a velocity change over 1.2 m/s is a jolt; past BREAK_DV (3.5, +2 while carried) a fragile one
        /// loses health and reports the damage in dollars.</summary>
        void PropShocks(NapRoster ro)
        {
            foreach (var kv in S.Props)
            {
                if (!(Game.Entities.TryGetValue(kv.Key, out var e) && e is PropBody pr && pr.Valid))
                    continue;
                var v = pr.Velocity;
                double dv = _lastV.TryGetValue(kv.Key, out var lv) ? Vec3.Distance(v, lv) : 0.0;
                _lastV[kv.Key] = v;
                if (dv > 1.2)
                    R.OnPropJolt(S, kv.Value, dv, _ev);
                if (_dmg.TryGetValue(kv.Key, out var dm) && dm.Fragility > 0.0)
                {
                    double limit = 3.5 + (kv.Value.Grabbers > 0 ? 2.0 : 0.0);
                    if (dv > limit)
                    {
                        double before = dm.Health;
                        double health = Math.Max(0.0, before - (dv - limit) * 0.07 * dm.Fragility);
                        _dmg[kv.Key] = (dm.Value, dm.Fragility, health);
                        if (dm.Value > 0.0)
                            R.OnPropDamaged(S, kv.Value, dm.Value * (before - health), _ev);
                    }
                }
            }
        }

        public override void OnSlap(IPlayer a, IEntity b)
        {
            if (b is PlayerBody pb)
                R.OnSlap(S, a.PeerId, pb.PeerId);
        }

        public override void OnShove(IPlayer a, IPlayer b) => R.OnSlap(S, a.PeerId, b.PeerId);

        public override void OnPropFell(IProp prop)
        {
            S.Cookies.Remove(prop.Eid);
            base.OnPropFell(prop);
        }

        // ================================================================== HUD, results, prompts

        public override List<string> RoundLines() => R.RoundLines(S);

        static GdDict<int, double> D(GdDict<int, int> d)
        {
            var o = new GdDict<int, double>();
            foreach (var kv in d) o[kv.Key] = kv.Value;
            return o;
        }

        public override List<string> ExtraResults()
        {
            var lines = new List<string>();
            Award(lines, D(S.Delivered), "Cookie Monster: %s (%d cookies)");
            Award(lines, D(S.Catches), "Eagle-Eyed Granny: %s (%d busted)");
            Award(lines, S.HiddenS, "Hiding in Plain Sight: %s (%d s)");
            Award(lines, D(S.Wrangler), "Cat Wrangler: %s (%d)");
            Award(lines, D(S.Busted), "Sent to Bed: %s (%d times)", AwardKind.Shame);
            Award(lines, D(S.Snitch), "Snitch: %s (%d)", AwardKind.Shame);
            Award(lines, D(S.Eaten), "Ate the Evidence: %s (%d)", AwardKind.Shame);
            Award(lines, D(S.Clumsy), "Clumsy: %s (%d crashes)", AwardKind.Shame);
            lines.Add(HouseName());
            return lines;
        }

        public override string UnstuckAllowed(IPlayer p) => R.UnstuckAllowed(S, p.PeerId, p is PlayerBody pb && pb.Vehicle != null);
        public override Vec3 UnstuckPoint(IPlayer p) => RoundSpawn(p.PeerId, 0);
    }
}
