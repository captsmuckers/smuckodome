using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Modes.PropHunt;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.PropHunt;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.World;
using SmuckoDome.Net;
using UnityEngine;
using R = SmuckoDome.Core.Modes.PropHunt.PhRules;
using Pg = SmuckoDome.Core.PropHunt.PropHuntProcgen;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.PropHunt
{
    /// <summary>
    /// games/prop_hunt/game.gd (JUST A LAMP, 1 vs All) on RoundModeBase over Core <see cref="PhRules"/> (groups A-C) and
    /// <see cref="PropHuntProcgen"/> (a new house every round): cards P4-PH-07 (the static level), PH-08 (the round's
    /// dressing from the plan, scenery and balls from the layout), PH-09 (server wiring: forced / picked hunters, the input
    /// filter, the rules' calls: the collider swap through PlayerBody.SetHull, turns, axis locks, knocks), PH-10 (the
    /// messages, prompt) and a first cut of PH-11 (client: the disguise look, the hunter's blind screen). Labs in
    /// PropHuntMode.Labs.cs.
    /// Bots: Core PhBots (P4-PH-05 hiders, PH-06 hunters).
    /// TODO-L2: models (boxes of the KINDS size / the _fitted sizes), the 8 .ogg sounds (PhSfxMsg is sent; nothing plays
    /// it), view cones, name-tag hiding, markers, the "kin" body's hull, voice (a lab hook stands in for talking).
    /// </summary>
    public sealed partial class PropHuntMode : RoundModeBase
    {
        public static readonly ModeMeta MetaTable = new ModeMeta
        {
            Id = "prop_hunt",
            Name = "EVIDENCE ROOM",
            Type = MatchFormat.OneVsAll,
            Music = "sneaky",
            Quick = false,
            MinPlayers = 3,
            MaxPlayers = 16,
            Author = "Claude",
            Card = new ModeCard
            {
                Goal = "Suspects: be evidence until the clock runs out. Hunter: grab every fake.",
                How = new[]
                {
                    "Suspects: look at a locker, a lamp, a safe... and {use} to become it; {grab} locks you in place.",
                    "Still and quiet is silent; moving or talking near a hunter scrapes, and every suspect taunts every 20 s ({slap}: now).",
                    "Hunter: {grab} a suspect: a fake is tagged and hunts with you; a real one stuns you, and so does a ball that hits it.",
                    "All found: the hunters win. Anyone hidden when the clock runs out wins. 3 rounds, IT points.",
                },
                Tip = "Three identical lamps in a corner is a haul. Four is a hiding spot.",
                Team = "1 vs All",
            },
            ShotCam = "2,24,20,-2,0,-4",
            Settings = new[]
            {
                new GdDict<string, object?> { ["use"] = "level" },
                new GdDict<string, object?>
                {
                    ["use"] = "it", ["label"] = "HUNTER", ["applies"] = "level", ["help"] = "Who hunts first: fewest turns first, or anyone.",
                    ["choices"] = new List<object?> { new List<object?> { "fair", "FAIR TURNS" }, new List<object?> { "random", "RANDOM" } },
                },
                new GdDict<string, object?>
                {
                    ["use"] = "rounds", ["help"] = "Every round has a new IT; points add up over all of them.",
                    ["choices"] = new List<object?> { new List<object?> { 1L, "1 ROUND" }, new List<object?> { 3L, "3 ROUNDS" }, new List<object?> { 5L, "5 ROUNDS" } },
                },
                new GdDict<string, object?>
                {
                    ["id"] = "round_time", ["label"] = "ROUND TIME", ["applies"] = "level", ["default"] = 90L,
                    ["choices"] = new List<object?> { new List<object?> { 90L, "90 S" }, new List<object?> { 120L, "120 S" } },
                    ["help"] = "Each round, with the hunter's head start.",
                },
                new GdDict<string, object?> { ["use"] = "bots", ["advanced"] = true },
            },
            Labs = new[] { "ph_disguise", "ph_wrong", "ph_tag", "ph_taunt", "ph_hide", "ph_match", "ph_rules", "ph_procgen", "ph_step", "ph_bots", "prop_hunt_settings" },
        };

        public override ModeMeta Meta => MetaTable;

        /// <summary>Labs: Net.lab for this mode (tests set it; a build reads --lab through the roster).</summary>
        public static string LabOverride = "";
        public string Lab => LabOverride != "" ? LabOverride : (Game != null ? Game.Roster.Lab : "");
        static readonly string[] ProcgenLabs = { "ph_procgen", "ph_bots" };   // (ph_bots: generated houses)

        /// <summary>game.gd:182-232 LAYOUT: the classic house's scenery (kind, x, z, yaw[, base y]); seed 0 is this.</summary>
        public static readonly double[][] Layout =
        {
            new[] { 0.0, -16.4, -7.0, -90.0 }, new[] { 0.0, -16.4, -6.2, -90.0 }, new[] { 0.0, -16.4, -5.4, -90.0 },
            new[] { 0.0, -15.4, -4.4, 180.0 }, new[] { 1.0, -16.5, -8.3, 0.0 }, new[] { 1.0, -7.6, -12.5, 0.0 },
            new[] { 1.0, -7.6, -1.6, 0.0 }, new[] { 1.0, -16.5, -1.6, 0.0 }, new[] { 1.0, -9.0, -12.5, 0.0 },
            new[] { 4.0, -14.3, -1.6, 0.0 }, new[] { 4.0, -9.7, -1.6, 0.0 }, new[] { 4.0, -7.6, -4.0, 0.0 },
            new[] { 4.0, -7.6, -9.6, 0.0 }, new[] { 9.0, -12.0, -12.55, 0.0, R.CabTop }, new[] { 9.0, -9.6, -10.9, 20.0 },
            new[] { 9.0, -10.5, -10.6, -15.0 }, new[] { 10.0, -13.5, -12.55, 0.0 }, new[] { 10.0, -10.5, -12.55, 0.0 },
            new[] { 10.0, -8.3, -12.5, 0.0 }, new[] { 5.0, -15.8, -3.2, 10.0 }, new[] { 5.0, -15.1, -2.9, -20.0 },
            new[] { 5.0, -15.6, -2.4, 40.0 }, new[] { 2.0, -16.45, -10.5, -90.0 }, new[] { 4.0, -13.5, -12.5, 0.0 },
            new[] { 3.0, -16.5, -9.55, 0.0 }, new[] { 7.0, -3.95, -12.5, 0.0 }, new[] { 7.0, -3.05, -12.5, 0.0 },
            new[] { 6.0, 0.05, -12.6, 0.0 }, new[] { 6.0, 0.95, -12.6, 0.0 }, new[] { 6.0, 1.85, -12.6, 0.0 },
            new[] { 18.0, -6.0, -12.5, 0.0, R.CounterTop }, new[] { 18.0, -5.2, -12.5, 0.0, R.CounterTop }, new[] { 18.0, -1.5, -12.5, 0.0, R.CounterTop },
            new[] { 0.0, -2.6, -5.55, 0.0 }, new[] { 0.0, -1.4, -5.55, 0.0 }, new[] { 0.0, -2.6, -7.45, 180.0 },
            new[] { 0.0, -1.4, -7.45, 180.0 }, new[] { 0.0, -3.45, -6.5, -90.0 }, new[] { 0.0, -0.55, -6.5, 90.0 },
            new[] { 3.0, -6.4, -2.0, 0.0 }, new[] { 3.0, -5.75, -1.9, 0.0 }, new[] { 4.0, 2.4, -1.8, 0.0 },
            new[] { 3.0, 2.5, -10.6, 0.0 }, new[] { 5.0, 4.6, -11.6, 0.0 }, new[] { 5.0, 5.25, -11.55, 15.0 },
            new[] { 5.0, 5.9, -11.65, -10.0 }, new[] { 5.0, 4.9, -10.9, 30.0 }, new[] { 5.0, 5.65, -10.85, 0.0 },
            new[] { 5.0, 6.5, -10.95, -25.0 }, new[] { 5.0, 7.4, -11.6, 5.0 }, new[] { 11.0, 15.9, -12.1, 0.0 },
            new[] { 11.0, 15.9, -11.3, 0.0 }, new[] { 11.0, 15.15, -12.15, 0.0 }, new[] { 11.0, 15.95, -10.5, 0.0 },
            new[] { 14.0, 8.6, -11.7, 0.0 }, new[] { 14.0, 9.25, -11.7, 0.0 }, new[] { 14.0, 8.7, -10.95, 80.0 },
            new[] { 14.0, 9.6, -10.9, 95.0 }, new[] { 12.0, 4.4, -3.0, 0.0 }, new[] { 12.0, 4.9, -2.6, 30.0 },
            new[] { 12.0, 4.3, -2.2, 0.0 }, new[] { 12.0, 5.4, -3.3, 60.0 }, new[] { 13.0, 15.6, -3.0, 0.0 },
            new[] { 13.0, 15.95, -2.2, 0.0 }, new[] { 13.0, 15.2, -2.35, 0.0 }, new[] { 8.0, 15.9, -7.6, -90.0 },
            new[] { 8.0, 15.9, -6.7, -90.0 }, new[] { 3.0, 15.9, -5.3, 0.0 }, new[] { 3.0, 15.9, -4.6, 0.0 },
            new[] { 2.0, 7.8, -4.0, 160.0 }, new[] { 1.0, 4.0, -9.2, 0.0 }, new[] { 0.0, 8.7, -3.3, 30.0 },
            new[] { 16.0, 0.6, 0.8, 0.0 }, new[] { 16.0, 1.7, 0.7, 0.0 }, new[] { 16.0, 2.5, 1.8, 0.0 },
            new[] { 17.0, -15.5, 2.6, 0.0 }, new[] { 17.0, -14.3, 2.6, 0.0 }, new[] { 17.0, -13.1, 2.6, 0.0 },
            new[] { 0.0, -6.6, 0.8, 0.0 }, new[] { 0.0, -5.4, 0.8, 0.0 }, new[] { 0.0, -6.6, 2.6, 180.0 },
            new[] { 0.0, -5.4, 2.6, 180.0 }, new[] { 4.0, -9.4, -0.2, 0.0 }, new[] { 4.0, -8.6, -0.2, 0.0 },
            new[] { 4.0, -16.4, -0.2, 0.0 }, new[] { 15.0, -10.2, 3.6, 20.0 }, new[] { 3.0, 2.6, 3.5, 0.0 },
            new[] { 15.0, -11.0, 8.2, 10.0 }, new[] { 15.0, -10.1, 9.6, -25.0 }, new[] { 15.0, -9.2, 8.4, 5.0 },
            new[] { 15.0, -8.3, 9.8, 30.0 }, new[] { 15.0, -7.4, 8.3, -10.0 }, new[] { 15.0, -10.7, 10.6, 15.0 },
            new[] { 15.0, -7.8, 10.7, -30.0 }, new[] { 15.0, -9.2, 11.2, 0.0 }, new[] { 4.0, -2.6, 6.2, 0.0 },
            new[] { 4.0, -1.9, 6.6, 0.0 }, new[] { 12.0, 2.8, 9.5, 0.0 }, new[] { 12.0, 3.3, 9.9, 40.0 },
            new[] { 13.0, 5.4, 4.0, 0.0 }, new[] { 13.0, 5.4, 7.0, 0.0 }, new[] { 13.0, 5.4, 10.0, 0.0 },
            new[] { 3.0, 15.8, 11.7, 0.0 }, new[] { 3.0, 15.05, 11.8, 0.0 }, new[] { 3.0, 16.0, 10.9, 0.0 },
        };

        public readonly PhState S = new PhState();
        readonly PhRoster _r = new PhRoster();
        readonly PhEvents _ev = new PhEvents();
        public readonly List<int> LabBots = new List<int>();
        public long PhSeed = -1;
        public List<int> Plan = new List<int>(Pg.ClassicPlan);
        PropHuntProcgen? _gen;
        double _stT, _botT;
        bool _coreEnd;
        public readonly GdDict<int, int> HelperTags = new GdDict<int, int>();
        readonly Dictionary<int, InputFrame> _written = new Dictionary<int, InputFrame>();
        GameSession Gs => (GameSession)Game;
        readonly List<IDisposable> _subs = new List<IDisposable>();

        static List<object?> L(params double[] v) { var o = new List<object?>(); foreach (var x in v) o.Add(x); return o; }
        static GdDict<string, object?> P(params (string K, object? V)[] kv) { var d = new GdDict<string, object?>(); foreach (var (k, v) in kv) d[k] = v; return d; }
        static Quat Yaw(double deg) => Quat.CreateFromAxisAngle(Vec3.UnitY, (float)GdMath.DegToRad(deg));

        public override void Configure()
        {
            base.Configure();
            RoundTime = R.RoundTime;
            CamDist = R.CamDist;
            CamPitch = R.CamPitch;
            SpawnCenter = R.SpawnCenter;
            KillY = R.KillY;
            Rounds.PickItsAfter = PickItsAfter;
            Rounds.BeforeEndRound = BeforeEnd;
            NetSetup();
            PropBody.DrawnBy = DrawThing;
        }

        /// <summary>A thing of kind k, drawn as what it is (EvidenceProps); the same call draws a player who hides as one.</summary>
        static bool DrawThing(PropBody b, GdDict<string, object?> d)
            => d.TryGetValue("kind", out var k) && EvidenceProps.Make((int)GdVar.Int(k), b.transform, Vector3.zero) != null;

        void OnDestroy()
        {
            if (PropBody.DrawnBy == DrawThing)
                PropBody.DrawnBy = null;
            foreach (var s in _subs) s.Dispose();
            _subs.Clear();
        }

        // ================================================================== the level (every peer, game.gd:300-438)

        static readonly Rgba Grass = new Rgba(0.36f, 0.62f, 0.28f), WallC = new Rgba(0.93f, 0.9f, 0.82f), WallSee = new Rgba(0.85f, 0.88f, 0.92f, 0.35f),
            Wood = new Rgba(0.55f, 0.36f, 0.2f), DarkWood = new Rgba(0.35f, 0.22f, 0.12f), White = new Rgba(0.95f, 0.95f, 0.95f),
            Concrete = new Rgba(0.6f, 0.6f, 0.62f), BathTile = new Rgba(0.7f, 0.82f, 0.88f), Stone = new Rgba(0.7f, 0.67f, 0.62f),
            Drive = new Rgba(0.42f, 0.42f, 0.44f), Counter = new Rgba(0.82f, 0.8f, 0.76f), Soil = new Rgba(0.38f, 0.27f, 0.18f),
            BallC = new Rgba(0.8f, 0.95f, 0.25f);
        static readonly Rgba[] Carpets = { new Rgba(0.62f, 0.48f, 0.42f), new Rgba(0.45f, 0.56f, 0.42f), new Rgba(0.33f, 0.39f, 0.6f), new Rgba(0.76f, 0.62f, 0.32f), new Rgba(0.56f, 0.36f, 0.47f) };
        static readonly Rgba[] Tiles = { new Rgba(0.86f, 0.86f, 0.82f), new Rgba(0.72f, 0.8f, 0.88f), new Rgba(0.94f, 0.82f, 0.62f), new Rgba(0.62f, 0.76f, 0.62f) };
        static readonly Rgba[] WallsC = { new Rgba(0.93f, 0.9f, 0.82f), new Rgba(0.96f, 0.8f, 0.6f), new Rgba(0.72f, 0.87f, 0.78f), new Rgba(0.94f, 0.75f, 0.76f), new Rgba(0.72f, 0.8f, 0.95f) };
        static readonly Rgba[] Umbrellas = { new Rgba(0.95f, 0.4f, 0.3f), new Rgba(0.3f, 0.6f, 0.9f), new Rgba(0.95f, 0.8f, 0.25f), new Rgba(0.4f, 0.75f, 0.4f), new Rgba(0.85f, 0.45f, 0.8f) };

        static void Box(Transform t, Vec3 size, Vec3 pos, Rgba c, double yawDeg = 0.0, bool collide = true) =>
            Build.Box(t, size, pos, c, new Vec3(0, (float)yawDeg, 0), collide);

        /// <summary>build.gd:514 wall: a box along an axis-aligned segment.</summary>
        static void Wall(Transform t, double x0, double z0, double x1, double z1, double h, Rgba c, double thick)
        {
            float sx = (float)Math.Max(Math.Abs(x1 - x0), thick), sz = (float)Math.Max(Math.Abs(z1 - z0), thick);
            Box(t, new Vec3(sx, (float)h, sz), new Vec3((float)((x0 + x1) * 0.5), (float)(h * 0.5), (float)((z0 + z1) * 0.5)), c);
        }

        /// <summary>_deco (a model; here a drawn box of its fit size, no collider) and _fitted / Build.collider (the
        /// solid box).</summary>
        static void Deco(Transform t, Vec3 pos, Vec3 fit, Rgba c, double yawDeg = 0.0) =>
            Box(t, fit, pos + new Vec3(0, fit.Y * 0.5f, 0), c, yawDeg, false);

        public override void BuildStatic()
        {
            WallIn(new Vec3(-20, -3, -16), new Vec3(20, 0, 16));
            var t = transform;
            Box(t, new Vec3((float)(R.X1 - R.X0 + 6.0), 1, (float)(R.ZY - R.ZB + 6.0)), new Vec3(0, -0.51f, 0), Grass);
            Build.Surround(t, Vec3.Zero, new Vec2((float)R.X1 + 0.5f, (float)R.ZY + 0.5f), 41, "swe");
            Box(t, new Vec3(20.0f, 0.1f, 5.0f), new Vec3(-7.0f, -0.05f, 1.5f), Stone);
            Box(t, new Vec3(8.0f, 0.1f, 14.0f), new Vec3(10.0f, -0.05f, 6.0f), Drive);
            BuildWalls();
            BuildFixtures();
            BuildYard();
            BuildDressing(new List<int>(Pg.ClassicPlan));
        }

        /// <summary>game.gd:327-339 _build_walls: the see-through front, player-only barriers, fences.</summary>
        void BuildWalls()
        {
            var t = transform;
            foreach (var seg in new[] { new[] { R.X0, -13.5 }, new[] { -10.5, -3.5 }, new[] { -0.5, 6.5 }, new[] { 13.5, R.X1 } })
                Wall(t, seg[0], R.ZF, seg[1], R.ZF, R.H, WallSee, 0.2);
            float w = (float)(R.X1 - R.X0), d = (float)(R.ZY - R.ZB);
            Build.Barrier(t, new Vec3(w, 6.0f, 0.3f), new Vec3(0, 3.0f, (float)R.ZB));
            Build.Barrier(t, new Vec3(w, 6.0f, 0.3f), new Vec3(0, 3.0f, (float)R.ZY));
            foreach (double sx in new[] { R.X0, R.X1 })
            {
                Build.Barrier(t, new Vec3(0.3f, 6.0f, d), new Vec3((float)sx, 3.0f, (float)((R.ZY + R.ZB) * 0.5)));
                Build.FenceWall(t, new Vec3(0.2f, 1.4f, (float)(R.ZY - R.ZF)), new Vec3((float)sx, 0.7f, (float)((R.ZY + R.ZF) * 0.5)));
            }
            Build.FenceWall(t, new Vec3(w, 1.4f, 0.2f), new Vec3(0, 0.7f, (float)R.ZY));
            Build.Board(t, "GARAGE", new Vec3(15.0f, 0, -0.4f), 0.0, 30);
        }

        /// <summary>game.gd:341-354 _build_fixtures.</summary>
        void BuildFixtures()
        {
            var t = transform;
            Deco(t, new Vec3(-16.6f, 0, -11.6f), new Vec3(0.6f, 2.0f, 1.0f), Wood);
            Build.Collider(t, new Vec3(0.6f, 2.0f, 1.0f), new Vec3(-16.6f, 1.0f, -11.6f));
            Deco(t, new Vec3(-15.0f, 0, -12.4f), new Vec3(2.2f, 0.8f, 1.05f), White);
            Build.Collider(t, new Vec3(2.2f, 0.8f, 1.05f), new Vec3(-15.0f, 0.4f, -12.4f));
            foreach (var c in new[] { new[] { -6.6, -4.45 }, new[] { -2.55, -0.45 } })
                Box(t, new Vec3((float)(c[1] - c[0]), (float)R.CounterTop, 0.9f), new Vec3((float)((c[0] + c[1]) * 0.5), (float)(R.CounterTop * 0.5), -12.5f), Counter);
            Box(t, new Vec3(5.0f, 2.0f, 0.5f), new Vec3(6.0f, 1.0f, -12.7f), DarkWood);
            foreach (float y in new[] { 0.6f, 1.3f })
                Box(t, new Vec3(5.0f, 0.06f, 0.55f), new Vec3(6.0f, y, -12.4f), Wood, 0, false);
            Box(t, new Vec3(2.4f, 0.9f, 0.8f), new Vec3(12.2f, 0.45f, -12.5f), Wood);
        }

        /// <summary>game.gd:423-438 _build_yard.</summary>
        void BuildYard()
        {
            var t = transform;
            Box(t, new Vec3(5.6f, 0.08f, 4.4f), new Vec3(-9.2f, -0.02f, 9.6f), Soil, 0, false);
            Build.Board(t, "GNOME GARDEN", new Vec3(-9.2f, 0, 7.0f), 0.0, 30);
            Deco(t, new Vec3(-14.5f, 0, 10.0f), new Vec3(3.0f, 6.0f, 3.0f), new Rgba(0.3f, 0.55f, 0.25f));
            Build.Cyl(t, 0.35, 3.0, new Vec3(-14.5f, 1.5f, 10.0f), DarkWood, Vec3.Zero, true);
            foreach (var b in new[] { new[] { -3.5f, 11.9f }, new[] { -1.5f, 12.0f }, new[] { 0.5f, 11.9f } })
            {
                Deco(t, new Vec3(b[0], 0, b[1]), new Vec3(1.6f, 1.2f, 1.4f), new Rgba(0.25f, 0.5f, 0.22f));
                Build.Collider(t, new Vec3(1.5f, 1.1f, 1.2f), new Vec3(b[0], 0.55f, b[1]));
            }
            Deco(t, R.BallsAt + new Vec3(1.0f, 0, 0.4f), new Vec3(0.4f, 0.5f, 0.4f), new Rgba(0.5f, 0.5f, 0.55f));
        }

        GameObject? _dress;
        string _dressKey = "";
        public int DressBuilds;

        /// <summary>game.gd:359-417 _build_dressing: the round's floors, solid walls with this plan's doorways, and the
        /// furniture groups (rebuilt only when the plan changes; the old one is switched off at once and freed).</summary>
        public void BuildDressing(List<int> pl)
        {
            if (!Pg.PlanOk(pl))
                return;
            string key = string.Join(",", pl);
            if (key == _dressKey)
                return;
            _dressKey = key;
            Plan = new List<int>(pl);
            DressBuilds += 1;
            if (_dress != null)
            {
                _dress.SetActive(false);
                Destroy(_dress);
            }
            var go = new GameObject("Dressing");
            go.transform.SetParent(transform, false);
            _dress = go;
            var d = go.transform;
            var wc = WallsC[pl[Pg.PColor + 2]];
            Box(d, new Vec3(10.0f, 0.1f, 12.0f), new Vec3(-12.0f, -0.05f, -7.0f), Carpets[pl[Pg.PColor]]);
            Box(d, new Vec3(4.0f, 0.12f, 4.0f), new Vec3(-15.0f, -0.04f, -11.0f), BathTile);
            Box(d, new Vec3(10.0f, 0.1f, 12.0f), new Vec3(-2.0f, -0.05f, -7.0f), Tiles[pl[Pg.PColor + 1]]);
            Box(d, new Vec3(14.0f, 0.1f, 12.0f), new Vec3(10.0f, -0.05f, -7.0f), Concrete);
            Wall(d, R.X0, R.ZB, R.X1, R.ZB, R.H, wc, 0.2);
            Wall(d, R.X0, R.ZB, R.X0, R.ZF, R.H, wc, 0.2);
            Wall(d, R.X1, R.ZB, R.X1, R.ZF, R.H, wc, 0.2);
            foreach (var w in Pg.InnerWalls(pl))
                Wall(d, w.X, w.Z0, w.X, w.Z1, R.H, wc, 0.2);
            Wall(d, R.X0, -9.0, -14.6, -9.0, R.H, wc, 0.2);
            Wall(d, -13.0, R.ZB, -13.0, -9.0, R.H, wc, 0.2);
            // Living room (group 0): TV cabinet, the sofa facing it, the rug.
            var xf = Pg.GroupXf(pl, 0);
            double tt = xf.Turn;
            var p = Gp(xf, -12.0, -12.6);
            Deco(d, p, new Vec3(2.0f, (float)R.CabTop, 0.62f), Wood, tt);
            Build.Collider(d, new Vec3(2.0f, (float)R.CabTop, 0.62f), p + new Vec3(0, (float)R.CabTop * 0.5f, 0), tt);
            p = Gp(xf, -12.0, -6.6);
            Deco(d, p, new Vec3(3.0f, 0.9f, 1.1f), new Rgba(0.4f, 0.55f, 0.7f), 180.0 + tt);
            Build.Collider(d, new Vec3(3.0f, 0.9f, 1.1f), p + new Vec3(0, 0.45f, 0), 180.0 + tt);
            Box(d, new Vec3(3.4f, 0.01f, 2.3f), Gp(xf, -12.0, -9.4, 0.01), new Rgba(0.75f, 0.68f, 0.55f), tt, false);
            // Kitchen table (group 1).
            xf = Pg.GroupXf(pl, 1);
            p = Gp(xf, R.KitchenTable.X, R.KitchenTable.Z);
            Deco(d, p, new Vec3(2.0f, 0.78f, 1.05f), Wood, xf.Turn);
            Build.Collider(d, new Vec3(2.0f, 0.78f, 1.05f), p + new Vec3(0, 0.39f, 0), xf.Turn);
            // Patio umbrella table (group 2).
            xf = Pg.GroupXf(pl, 2);
            p = Gp(xf, R.PatioTable.X, R.PatioTable.Z);
            Deco(d, p, new Vec3(1.4f, 0.75f, 1.4f), Wood, xf.Turn);
            Build.Collider(d, new Vec3(1.2f, 0.75f, 1.2f), p + new Vec3(0, 0.38f, 0), xf.Turn);
            Build.Cyl(d, 0.05, 2.4, p + new Vec3(0, 1.2f, 0), White, Vec3.Zero, false);
            Build.Cyl(d, 1.5, 0.1, p + new Vec3(0, 2.4f, 0), Umbrellas[pl[Pg.PColor] % Umbrellas.Length], Vec3.Zero, false);
            // The car (group 3).
            xf = Pg.GroupXf(pl, 3);
            p = Gp(xf, 11.5, -7.2);
            Deco(d, p, new Vec3(1.9f, 1.4f, 4.2f), new Rgba(0.7f, 0.2f, 0.2f), xf.Turn);
            Build.Collider(d, new Vec3(1.9f, 1.4f, 4.2f), p + new Vec3(0, 0.7f, 0), xf.Turn);
            SmuckoDome.Game.World.Sets.GameSets.Later("prop_hunt", d);
        }

        /// <summary>game.gd:418 _gp: a classic point of a group, where this plan puts it.</summary>
        static Vec3 Gp(GroupTransform xf, double x, double z, double y = 0.0)
        {
            var q = Pg.MovePt(xf, new Vec2((float)x, (float)z));
            return new Vec3(q.X, (float)y, q.Y);
        }

        // ================================================================== the rules' view (server)

        public PlayerBody? PlayerOf(int pid) => Game.PlayersByPeer.TryGetValue(pid, out var p) && p is PlayerBody pb && pb.Valid ? pb : null;
        static int GrabbersOf(EntityBase e) => e.Meta.TryGetValue("grabbers", out var g) ? (int)GdVar.Int(g) : 0;
        static int ToucherOf(EntityBase e) => e.Meta.TryGetValue("last_toucher", out var t) ? (int)GdVar.Int(t) : 0;
        /// <summary>game.gd:512 kind_of: the scenery kind in the spawn data (-1: not scenery).</summary>
        public static int KindOf(IEntity e) => e is PropBody pr && pr.Data != null && pr.Data.TryGetValue("kind", out var k) ? (int)GdVar.Int(k) : -1;
        /// <summary>Godot global_rotation.y of a yaw-only body (Basis(UP, y): z column = (sin y, 0, cos y)).</summary>
        static double YawOf(Quat q)
        {
            var z = Vec3.Transform(Vec3.UnitZ, q);
            return Math.Atan2(z.X, z.Z);
        }
        /// <summary>Lab hook: players "talking" (Godot: voice level over TALK_LEVEL; voice chat isn't in the port yet).</summary>
        public readonly GdDict<int, bool> LabTalk = new GdDict<int, bool>();

        public PhRoster Sync()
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
                _r.Bodies[kv.Key] = new PhBody
                {
                    Pid = kv.Key, PName = pb.PName, Pos = pb.Position, Vel = pb.Velocity, Aim = pb.Aim, Facing = pb.Facing, Knocked = pb.Knocked,
                    Mass = pb.Mass, Yaw = YawOf(pb.Rotation), Voice = LabTalk.Has(kv.Key) ? 1.0 : VoiceLevel(kv.Key), Eid = pb.Eid, AxisLock = pb.AxisLock,
                    GrabPlayer = g is PlayerBody gp ? gp.PeerId : 0, GrabEnt = g != null && !(g is PlayerBody) ? g.Eid : 0,
                };
            }
            S.Its = new List<int>(Rounds.Its);
            S.Phase = PhaseName();
            S.RoundLeft = RoundLeft;
            S.Lab = Lab;
            S.Inputs.Clear();
            foreach (var kv in Game.Inputs)
                S.Inputs[kv.Key] = new PhInput { B = (int)kv.Value.Held, M = kv.Value.Move, A = kv.Value.Aim == Vec3.Zero ? (Vec3?)null : kv.Value.Aim,
                    F = _written.TryGetValue(kv.Key, out var w) && w.Equals(kv.Value) };   // ("f": the filtered input we wrote)
            var old = S.Ents;
            S.Ents = new GdDict<int, PhEnt>();
            foreach (int id in Ids())
            {
                if (!(Game.Entities.TryGetValue(id, out var e) && e is PropBody pr && pr.Valid))
                    continue;
                S.Ents[id] = new PhEnt
                {
                    Eid = id, Kind = KindOf(pr), Pos = pr.Position, Yaw = YawOf(pr.Rotation), Vel = pr.Velocity, Grabbers = GrabbersOf(pr),
                    LastToucher = ToucherOf(pr), HitCd = old.TryGetValue(id, out var oe) ? oe.HitCd : 0.0,
                };
            }
            return _r;
        }

        IEnumerable<int> Ids()
        {
            foreach (int id in S.Decoys) yield return id;
            foreach (int id in S.Balls) yield return id;
        }

        string PhaseName() => Phase == RoundPhase.Play ? "play" : Phase == RoundPhase.Countdown ? "countdown" : Phase == RoundPhase.Post ? "post" : "done";

        /// <summary>The rules' state back on the bodies, then their calls and announcements, in order.</summary>
        void Apply()
        {
            foreach (var kv in _r.Bodies)
            {
                var pb = PlayerOf(kv.Key);
                if (pb == null)
                    continue;
                if (Math.Abs(pb.Mass - kv.Value.Mass) > 1e-6)
                    pb.Mass = (float)kv.Value.Mass;
                pb.Facing = kv.Value.Facing;
            }
            var calls = new List<PhCall>(_ev.Calls);
            var said = new List<(string, bool)>(_ev.Said);
            _ev.Calls.Clear();
            _ev.Said.Clear();
            foreach (var (t, big) in said)
                Game.Announce(t, big);
            bool state = false;
            foreach (var c in calls)
            {
                var p = PlayerOf(c.Pid);
                switch (c.Kind)
                {
                    case PhCallKind.Respawn:
                        if (p != null) Respawn(p, c.Pos);
                        break;
                    case PhCallKind.End:
                        _coreEnd = true;
                        try { EndRound(c.Winners ?? new List<int>()); }
                        finally { _coreEnd = false; }
                        break;
                    case PhCallKind.Knock:
                        p?.Knock(c.F);
                        break;
                    case PhCallKind.Impulse:
                        p?.ApplyCentralImpulse(c.Pos);
                        break;
                    case PhCallKind.Release:
                        p?.Release();
                        break;
                    case PhCallKind.Fx:
                        Fx(c);
                        break;
                    case PhCallKind.Tell:
                        Tell(c.Pid, c.Text);
                        break;
                    case PhCallKind.Shape:
                        if (p != null)
                        {
                            p.SetHull(R.DisguiseShape(R.Kinds[c.Index].Size), c.Pos);
                            p.AngularVelocity = Vec3.Zero;
                        }
                        state = true;
                        break;
                    case PhCallKind.ShapeRestore:
                        p?.RestoreHull();
                        state = true;
                        break;
                    case PhCallKind.Turn:
                        if (p != null)
                        {
                            p.Rotation = Quat.CreateFromAxisAngle(Vec3.UnitY, (float)c.F);
                            p.AngularVelocity = Vec3.Zero;
                        }
                        break;
                    case PhCallKind.Lock:
                        p?.SetAxisLock(c.Index == 1);
                        state = true;
                        break;
                    case PhCallKind.Helper:
                        HelperTags[c.Pid] = HelperTags.Get(c.Pid, 0) + 1;
                        CreditHelper(c.Pid);
                        break;
                    case PhCallKind.ThrowAt:
                        p?.ThrowAt(c.Pos);   // game.gd:1930 p.throw_at (Core counts bot_balls)
                        break;
                }
            }
            if (state)
                BroadcastState();   // (_disguise: the new look goes out at once)
        }

        /// <summary>Run a rules step on a fresh view and apply what it did.</summary>
        void Rules(Action<PhRoster> f)
        {
            var ro = Sync();
            f(ro);
            Apply();
        }

        public PhBody? BodyOf(int pid) => _r.Bodies.Get(pid, null!);

        // ================================================================== the round machine (game.gd:575-687)

        public override void ServerStart()
        {
            RoundTime = GdVar.Float(Setting("round_time") ?? 90L);
            switch (Lab)
            {
                case "ph_disguise": case "ph_wrong": case "ph_tag": case "ph_hide": case "ph_step": SpawnLabBots(1); break;
                case "ph_taunt": SpawnLabBots(2); break;
                case "ph_match": SpawnLabBots(7); break;
                case "ph_bots": SpawnLabBots(7); break;
                case "ph_rules": SpawnLabBots(2); break;
            }
            if (Array.IndexOf(new[] { "ph_disguise", "ph_wrong", "ph_tag", "ph_hide", "ph_taunt", "ph_rules", "ph_step" }, Lab) >= 0)
                S.Headstart = 3.0;
            if (Lab == "ph_hide")
                RoundTime = S.Headstart + 25.0;
            else if (Lab == "ph_taunt")
                RoundTime = S.Headstart + 66.0;
            base.ServerStart();
        }

        void SpawnLabBots(int n)
        {
            for (int k = 0; k < n; k++)
            {
                int pid = 900 + k;
                var col = Rgba.FromHsv(k * 0.27, 0.6, 0.9);
                Gs.SpawnAt("player", R.PropSpot(k + 1), Quat.Identity,
                    P(("peer", (long)pid), ("name", "Bot" + "ABCDEFGHIJK"[k]), ("color", L(col.R, col.G, col.B))));
                LabBots.Add(pid);
            }
        }

        /// <summary>game.gd:608-620 _forced_its.</summary>
        List<int> ForcedIts()
        {
            switch (Lab)
            {
                case "ph_wrong": case "ph_tag": case "ph_rules": return new List<int> { 1 };
                case "ph_disguise": case "ph_hide": case "ph_step": return new List<int> { 900 };
                case "ph_taunt": return new List<int> { 901 };
            }
            return new List<int>();
        }

        /// <summary>game.gd:623-628 _pick_its: a lab's forced hunter first.</summary>
        List<int> PickItsAfter(List<int> its)
        {
            var f = ForcedIts();
            if (f.Count == 0)
                return its;
            var other = its.FindAll(x => !f.Contains(x));
            return its.Count < 2 || other.Count == 0 ? f : new List<int> { f[0], other[0] };
        }

        public override List<int> TimeoutWinners() => R.TimeoutWinners(S, Sync());
        public override Vec3 RoundSpawn(int pid, int i) => R.RoundSpawn(Rounds.Its, pid, i);
        public override Vec3 SpawnPoint(int pid, int idx) => RoundSpawn(pid, idx);
        public override Vec3? BenchSpot(IPlayer p) => R.BenchSpot;
        public override bool FreezeInCountdown(int pid) => R.FreezeInCountdown(S, pid);

        public override void OnPlayerSpawned(IPlayer p)
        {
            if (InRound(p.PeerId))
                Rules(ro => R.OnPlayerSpawned(S, ro, p.PeerId, _ev));
            BroadcastState();
        }

        public override void OnPlayerFell(IPlayer p) => Rules(ro => R.OnPlayerFell(p.PeerId, Game.Rng, _ev));

        public override void OnPropFell(IProp prop)
        {
            if (S.Balls.Contains(prop.Eid))
            {
                var g = Game.Rng;
                ResetProp(prop, R.BallsAt + new Vec3((float)g.RandfRange(-0.6, 0.6), 0.4f, (float)g.RandfRange(-0.4, 0.4)));
                return;
            }
            base.OnPropFell(prop);
        }

        /// <summary>game.gd:665-684 setup_round: the rules' state, a new house, the scenery.</summary>
        public override void SetupRound(int n)
        {
            Rules(ro => R.SetupRound(S, ro, _ev));
            S.Bs.Clear();
            S.Slots.Clear();
            NewLayout(n);
            ResetScenery();
            BroadcastState();
        }

        PropHuntProcgen Procgen()
        {
            if (_gen == null)
            {
                var sizes = new List<Vec3>();
                foreach (var k in R.Kinds) sizes.Add(k.Size);
                _gen = new PropHuntProcgen(Layout, sizes, R.WalkPoints());
            }
            return _gen;
        }

        /// <summary>game.gd:715-725 _new_layout.</summary>
        void NewLayout(int n)
        {
            if (PhSeed < 0)
                PhSeed = LevelSeedFor("ph", new GdDict<string, object?> { ["seeded_labs"] = new List<object?>(ProcgenLabs) }, Lab);
            long s = R.RoundSeed(PhSeed, n);
            var g = Procgen().Generate(s);
            S.Layout.Clear();
            foreach (var row in g.Rows)
                S.Layout.Add(new[] { row.K, row.X, row.Z, row.Yaw, row.BaseY });
            S.RoundSeeds.Add(s);
            BuildDressing(g.Plan);
            Debug.Log(GdFormat.F("Just a Lamp round %d house %d (%s): plan %s, %d pieces, %d swaps, %d slides, %d moved, %d dropped, try %d%s", (long)n, s,
                s == 0 ? "classic" : "generated", "[" + string.Join(", ", g.Plan) + "]", (long)S.Layout.Count, (long)g.Swaps, (long)g.Slides, (long)g.Moves,
                (long)g.Drops, (long)g.Attempt, g.Fallback ? ", FALLBACK" : ""));
        }

        /// <summary>game.gd:731-776 _reset_scenery: real scenery where this round's layout puts it (a piece of another kind
        /// is respawned, extras removed), and the balls back on their pile.</summary>
        void ResetScenery()
        {
            var live = new List<int>();
            for (int i = 0; i < S.Layout.Count; i++)
            {
                var row = S.Layout[i];
                int k = (int)row[0];
                var kd = R.Kinds[k];
                var pos = new Vec3((float)row[1], (float)(row[4] + kd.Size.Y * 0.5 + 0.02), (float)row[2]);
                var rot = Yaw(row[3]);
                EntityBase? e = i < S.Decoys.Count && Game.Entities.TryGetValue(S.Decoys[i], out var ee) && ee is EntityBase eb && eb.Valid ? eb : null;
                if (e != null && KindOf(e) != k)
                {
                    Gs.Despawn(e.Eid);
                    e = null;
                }
                if (e == null)
                {
                    var c = Rgba.FromHsv(k * 0.137 % 1.0, 0.25, 0.8);
                    e = (EntityBase)Gs.SpawnAt("prop", pos, rot, P(("name", kd.Label), ("kind", (long)k), ("mass", kd.Mass), ("fragility", 0.0),
                        ("friction", 0.9), ("damp", 0.4), ("adamp", 1.5), ("bounce", 0.0), ("size", L(kd.Size.X, kd.Size.Y, kd.Size.Z)),
                        ("color", L(c.R, c.G, c.B))));
                    e.Meta["decoy"] = true;
                }
                else
                {
                    e.Position = pos;
                    e.Rotation = rot;
                    e.Velocity = Vec3.Zero;
                    e.AngularVelocity = Vec3.Zero;
                }
                live.Add(e.Eid);
            }
            for (int i = S.Layout.Count; i < S.Decoys.Count; i++)
                if (Game.Entities.ContainsKey(S.Decoys[i]))
                    Gs.Despawn(S.Decoys[i]);
            S.Decoys = live;
            var bl = new List<int>();
            for (int i = 0; i < R.NBalls; i++)
            {
                var at = R.BallsAt + new Vec3(-0.9f + (i % 3) * 0.45f, 0.2f, -0.3f + (i / 3) * 0.45f);
                IEntity? b = i < S.Balls.Count && Game.Entities.TryGetValue(S.Balls[i], out var be) && be is EntityBase bb && bb.Valid ? be : null;
                if (b == null)
                    b = Gs.SpawnAt("prop", at, Quat.Identity, P(("name", "Tennis ball"), ("parts", new List<object?>
                    {
                        P(("shape", "sphere"), ("radius", 0.12), ("color", L(BallC.R, BallC.G, BallC.B))),
                    }), ("mass", 0.6), ("fragility", 0.0), ("bounce", 0.55), ("ball", true)));
                else
                    ResetProp((IProp)b, at);
                bl.Add(b.Eid);
            }
            S.Balls = bl;
        }

        /// <summary>game.gd:781-795 _ensure_its: round 1 picks before anyone has spawned; pick once people are here.</summary>
        void EnsureIts()
        {
            if (Phase == RoundPhase.Done || Phase == RoundPhase.Post)
                return;
            if (Rounds.Its.Count == 0 && Everyone().Count >= 2)
            {
                Rounds.PickIts();
                int i = 0;
                foreach (var p in Players())
                    Respawn(p, RoundSpawn(p.PeerId, i++) + Vec3.UnitY * 0.3f);
                var names = new List<string>();
                foreach (int pid in Rounds.Its) names.Add(PNameOf(pid));
                Game.Announce("HUNTER: " + string.Join(" & ", names), true);
            }
            else if (Phase == RoundPhase.Play && Rounds.Its.Count > 0 && R.PresentIts(S, Sync()).Count == 0 && !Lab.StartsWith("ph_", StringComparison.Ordinal))
                EndRound(R.TimeoutWinners(S, Sync()));   // the hunter left
        }

        /// <summary>game.gd:1028-1037 end_round (any path: the rules' own, the clock, a leaver): the side and every prop
        /// who won survived (the rules' EndRound already counted its own), then the lab's round end.</summary>
        void BeforeEnd(List<int> winners)
        {
            if (Phase != RoundPhase.Play)
                return;
            bool itWon = winners.Count > 0 && IsIt(winners[0]);
            if (!_coreEnd)
            {
                if (itWon) S.SideIt += 1;
                else S.SideCrowd += 1;
                foreach (int pid in winners)
                    if (!IsIt(pid))
                        S.Survived[pid] = S.Survived.Get(pid, 0) + 1;
            }
            LabRoundEnd(winners, itWon);
        }

        // ================================================================== ticks (game.gd:798-917)

        public override void ServerTick(double dt)
        {
            S.Now += dt;
            if (Lab == "ph_procgen")
            {
                LabProcgen();
                return;
            }
            EnsureIts();
            // _drive_bots (the round machine's, then the lab's), _hold_hunters, _filter_inputs
            DriveBots(dt);
            LabDrive(dt);
            Rules(ro => R.HoldHunters(S, ro, _ev));
            FilterInputs();
            base.ServerTick(dt);
            _stT -= dt;
            if (_stT <= 0.0)
            {
                _stT = 0.1;
                BroadcastState();
            }
        }

        /// <summary>game.gd:871-917 _filter_inputs (Core) and the filtered inputs back to the engine.</summary>
        public void FilterInputs()
        {
            Rules(ro => R.FilterInputs(S, ro, Game.Rng, _ev));
            foreach (var kv in S.Inputs)
            {
                if (!kv.Value.F || !Game.Inputs.TryGetValue(kv.Key, out var f))
                    continue;
                f.Move = kv.Value.M;
                f.Held = (Buttons)kv.Value.B;
                if (kv.Value.A is Vec3 a)
                    f.Aim = a;
                Game.Inputs[kv.Key] = f;
                _written[kv.Key] = f;
            }
        }

        double Skill(int pid) => Core.Bots.BotRules.Skill(pid, Game.Roster.Players.TryGetValue(pid, out var e) ? e.Name : PNameOf(pid), null, Game.Rng);

        /// <summary>game.gd:1650-1656 bot_input: Core PhBots (P4-PH-05 prop / PH-06 hunter). Until they land (stubs), a
        /// bot stands still.</summary>
        InputFrame? PhBot(int pid, double t)
        {
            try
            {
                var ro = Sync();
                if (R.IsHunter(S, pid))
                {
                    var f = PhBots.HuntInput(S, ro, pid, Skill, Los, p2 => Core.Bots.BotRules.AimError(Skill(p2), Game.Rng, 0.8), Game.Rng, _ev);
                    Apply();
                    return f;
                }
                return PhBots.PropInput(S, ro, pid, Skill, Blocked, Game.Rng);
            }
            catch (NotImplementedException)
            {
                return new InputFrame { Aim = new Vec3(0, 0, -1), CamOrigin = GdVec.Inf };
            }
        }

        /// <summary>game.gd:1990-2004 _bot_look's sight ray (world layer) from the hunter's eyes to the prop.</summary>
        bool Los(PhBody h, PhBody p)
        {
            if (!(Game.Physics is SessionPhysics ph))
                return false;
            var excl = new List<int> { h.Eid, p.Eid };
            return ph.Ray(h.Pos + Vec3.UnitY * 0.6f, p.Pos, 1u, excl) == null;
        }

        /// <summary>find_slot's shape query (game.gd:1745-1754) for Core PhBots: a box of the kind at the spot hits something
        /// not a player. The gate fixes the signature to the spot alone, so the kind is found here: find_slot tries spots on a
        /// ring of radius max(size.x, size.z) + 0.25 around one decoy (game.gd:1738), so the decoy whose ring the spot lies on
        /// gives the kind (else the nearest decoy's).</summary>
        public bool Blocked(Vec3 at)
        {
            int kind = -1;
            double best = double.MaxValue;
            foreach (int id in S.Decoys)
            {
                if (!S.Ents.TryGetValue(id, out var e) || e.Kind < 0)
                    continue;
                var sz = R.Kinds[e.Kind].Size;
                double d = R.Flat(e.Pos, at);
                double off = Math.Abs(d - (Math.Max(sz.X, sz.Z) + 0.25));
                double score = off < 0.01 ? off : 1.0 + d;   // (on a ring beats merely near)
                if (score < best)
                {
                    best = score;
                    kind = e.Kind;
                }
            }
            return kind >= 0 && SlotBlocked(at, R.Kinds[kind].Size);
        }

        /// <summary>round_mode.gd:694-700 _drive_bots: the lab's bots play with bot_input.</summary>
        void DriveBots(double dt)
        {
            if (LabBots.Count == 0 || Phase == RoundPhase.Done)
                return;
            _botT += dt;
            foreach (int pid in LabBots)
                Game.Inputs[pid] = PhBot(pid, _botT) ?? new InputFrame { CamOrigin = GdVec.Inf };
        }

        public override InputFrame? BotInput(int pid, double t) => PhBot(pid, t);

        public override void RoundTick(double dt)
        {
            Rules(ro => R.RoundTick(S, ro, dt, Game.Rng, _ev));
            LabMeasure(dt);
        }

        // ================================================================== HUD, results, prompts

        public override List<string> RoundLines() => R.RoundLines(S, Sync());

        public override HudData Hud()
        {
            var d = base.Hud();
            if (Phase == RoundPhase.Play && !S.Released)
                d.Center = GdFormat.F("HIDE!  %d", (long)Math.Ceiling(S.Headstart - S.PlayT));
            return d;
        }

        static GdDict<int, double> D(GdDict<int, int> d)
        {
            var o = new GdDict<int, double>();
            foreach (var kv in d) o[kv.Key] = kv.Value;
            return o;
        }

        /// <summary>game.gd:1237-1248 extra_results.</summary>
        public override List<string> ExtraResults()
        {
            var lines = new List<string> { GdFormat.F("Hunter rounds: %d   Prop rounds: %d", (long)S.SideIt, (long)S.SideCrowd) };
            Award(lines, D(S.Survived), "Best in show: %s (%d rounds never found)");
            Award(lines, D(S.TagsBy), "Bloodhound: %s (%d tags)");
            Award(lines, D(S.TauntsBy), "Show-off: %s (%d taunts on purpose)");
            Award(lines, D(S.HitBy), "Good arm: %s (%d ball hits)");
            Award(lines, D(S.WrongBy), "Hands off the lamp: %s (%d wrong grabs)", AwardKind.Shame);
            if (S.RoundSeeds.Count > 0)
            {
                var hs = new List<string>();
                foreach (long s in S.RoundSeeds) hs.Add(LevelSeedSync.Label(s, "House"));
                lines.Add("Houses: " + string.Join(", ", hs));
            }
            return lines;
        }

        public override string UnstuckAllowed(IPlayer p) => R.UnstuckAllowed(S, p.PeerId);
        public override Vec3 UnstuckPoint(IPlayer p) => RoundSpawn(p.PeerId, 0);
    }
}
