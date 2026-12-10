using System;
using System.Collections.Generic;
using SmuckoDome.Core.Artillery;
using SmuckoDome.Core.Bots;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;
using Terrain = SmuckoDome.Core.Artillery.Terrain;

namespace SmuckoDome.Modes.Artillery
{
    /// <summary>
    /// games/artillery/game.gd (ARTILLERY, working title) on RoundModeBase over Core <see cref="Match"/> + <see cref="Bot"/>
    /// (P4-ART-08): META and the settings schema, _init's round machine settings (one round, no clock: the rising sea
    /// ends every match), the parked bodies' box (PARK), the level (lab_cfg, the seed, the terrain), round_tick ->
    /// Match.RoundTick, the results, and <see cref="IMatchHost"/>. One round decides the match (_match_decided = true):
    /// the machine's "rounds" setting is pinned to 1 for this mode load.
    /// Not here yet (cards ART-09..14, after ART-04/05 land in Core): the 11 messages (_c_level/_c_grid/_c_reset/_c_roster/
    /// _c_ev/_c_st/_c_chunks, _s_ctl/_s_pick/_s_fix/_s_lab), the client view (terrain meshes, units, shots, scenery,
    /// camera, input, the weapons case), so OnEmit / OnRoster / OnPracticeReset / SendState are no-ops and only bots (and
    /// lab-driven turns) play. TODO-L2: music "tense", the level.png tile, Tab card, filler bots (bots.gd fill).
    /// </summary>
    public sealed partial class ArtilleryMode : RoundModeBase, IMatchHost
    {
        public static readonly ModeMeta MetaTable = new ModeMeta
        {
            Id = "artillery",
            Name = "ARTILLERY (working title)",
            Type = "Free-for-all",
            Length = "LONG",
            Music = "tense",
            MinPlayers = 2,
            MaxPlayers = 6,
            Author = "Claude",
            Card = new ModeCard
            {
                Goal = "Turn-based artillery. Blow up every other squad: the last squad standing wins.",
                How = new[]
                {
                    "Your turn: {move} walks, {jump} jumps (twice quickly: a backflip). Aim with the mouse.",
                    "Hold {grab} to charge, let go to fire. {slap} opens your weapons case (and a grenade's fuse).",
                    "Wind bends rockets: watch the windsock. Water kills, and the sea rises after a few rounds.",
                },
                Tip = "A grenade rolling back downhill is still your grenade, and still your fault.",
                Team = "Free-for-all",
            },
            Settings = SettingsRows(),
            Labs = new[] { "art_terrain", "art_human", "art_weapons", "art_sudden", "art_net", "art_ffa_2", "art_ffa_4", "art_ffa_6", "art_guard", "art_practice", "art_empty", "artillery_settings" },
        };

        public override ModeMeta Meta => MetaTable;

        static List<object?> Ch(params (object V, string L)[] c)
        {
            var o = new List<object?>();
            foreach (var (v, l) in c) o.Add(new List<object?> { v, l });
            return o;
        }

        static GdDict<string, object?> Row(string id, string label, object dflt, List<object?> choices, bool advanced = false, string help = "", string applies = "")
        {
            var r = new GdDict<string, object?> { ["id"] = id, ["label"] = label, ["type"] = "choice", ["default"] = dflt, ["choices"] = choices };
            if (advanced) r["advanced"] = true;
            if (help != "") r["help"] = help;
            if (applies != "") r["applies"] = applies;
            return r;
        }

        /// <summary>game.gd:52-71 META.settings (the pre-match schema).</summary>
        static GdDict<string, object?>[] SettingsRows()
        {
            var map = Row("map", "MAP", "island", Ch(("island", "ISLANDS (GENERATED)"), ("test", "TEST RANGE")), applies: "level");
            map["votable"] = true;
            return new[]
            {
                map,
                Row("turn_time", "TURN TIME", 30L, Ch((15L, "15 S"), (30L, "30 S"), (45L, "45 S"), (60L, "60 S"))),
                Row("units", "SQUAD SIZE", 0L, Ch((0L, "AUTO"), (2L, "2"), (3L, "3"), (4L, "4")), true, "AUTO: 4 each for 2-3 squads, 3 for 4-6."),
                Row("hp", "HEALTH", 100L, Ch((50L, "50"), (100L, "100"), (150L, "150"), (200L, "200")), true),
                Row("sd_rotations", "SUDDEN DEATH", 6L, Ch((3L, "AFTER 3 ROUNDS"), (6L, "AFTER 6 ROUNDS"), (10L, "AFTER 10 ROUNDS")), true),
                Row("retreat", "RETREAT TIME", 3L, Ch((2L, "2 S"), (3L, "3 S"), (5L, "5 S")), true),
                Row("hazards", "MINES & DRUMS", "normal", Ch(("off", "NONE"), ("normal", "NORMAL"), ("lots", "LOTS")), true),
                Row("wind", "WIND", "normal", Ch(("off", "NONE"), ("normal", "NORMAL"), ("strong", "STRONG")), true),
                new GdDict<string, object?> { ["use"] = "bots", ["help"] = "Bot squads fill the match up to 4." },
            };
        }

        public const string SeedPrefix = "artillery";
        static readonly string[] SeededLabs = { "art_ffa_4", "art_ffa_6", "art_net" };
        /// <summary>game.gd:87 the players' bodies wait here (out of sight; the units play).</summary>
        public static readonly Vec3 Park = new Vec3(0, -300, 40);

        /// <summary>Labs: Net.lab for this mode (tests set it; a build reads --lab through the roster).</summary>
        public static string LabOverride = "";
        public string Lab => LabOverride != "" ? LabOverride : (Game != null ? Game.Roster.Lab : "");

        public Match M = null!;
        GameSession Gs => (GameSession)Game;
        readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();

        public override void Configure()
        {
            base.Configure();
            M = new Match(this);
            RoundTime = 36000.0;   // no clock: the rising sea ends every match
            TieRound = false;
            QuietGo = true;
            CountdownFreeze = false;
            KillY = -1000.0;
            CamDist = 60.0;
            SpawnCenter = Park;
            // game.gd:282-283 _match_decided() = true: one round is the match
            SettingOverride ??= new GdDict<string, object?>();
            SettingOverride["rounds"] = 1L;
        }

        // ------------------------------------------------------------------ the level (game.gd:190-236)

        public override void BuildStatic()
        {
            // The players' bodies wait in a closed box far below, frozen and spread out (they don't play: the units do).
            WallIn(Park - new Vec3(20, 0, 20), Park + new Vec3(20, 0, 20), 45.0, true, true);
            Build.Box(transform, new Vec3(42, 1, 42), Park + new Vec3(0, 45.5f, 0), new Rgba(0.2f, 0.2f, 0.2f));
            // (TODO ART-10..13: the View node on drawing peers)
        }

        /// <summary>game.gd:200-221 the server half of build_static: lab_cfg, the seed, the terrain (run at the start
        /// of ServerStart: Unity's BuildStatic runs before the round machine exists).</summary>
        void BuildLevel()
        {
            string lab = Lab;
            if (lab.StartsWith("art_", StringComparison.Ordinal) && !lab.EndsWith("_client", StringComparison.Ordinal))
            {
                LabCfgure();
                M.Lab = this;
            }
            M.LevelSeed = PickSeed();
            if (M.LabCfg.Has("seed"))
                M.LevelSeed = GdVar.Int(M.LabCfg["seed"]);
            M.Terrain = new Terrain();
            M.Terrain.Generate(GdVar.Str(M.Opt("map")), M.LevelSeed, ExpectedSquads());
            M.Sea = Terrain.Sea0;
        }

        /// <summary>scripts/procgen/level_seed.gd pick (rules 0, 4, 5; the replay / --level-seed rules are TODO-L2):
        /// the LEVEL row (none here), a lab's classic 0 unless it is a seeded lab, else a random seed 1..999999.</summary>
        long PickSeed()
        {
            string lab = Lab;
            if (lab != "" && Array.IndexOf(SeededLabs, lab) < 0)
                return 0;
            return 1 + (long)(Game.Rng.Randi() % 999999);
        }

        /// <summary>game.gd:226-236 _expected_squads (bots.gd filling: TODO-L2).</summary>
        int ExpectedSquads()
        {
            if (M.LabCfg.Has("squads"))
                return (int)GdVar.Int(M.LabCfg["squads"]);
            return Math.Clamp(Game.Roster.Players.Count, 2, 6);
        }

        public override string LevelKey() => M.LevelSeed >= 0 ? GdFormat.F("%s:%d", SeedPrefix, M.LevelSeed) : "";

        static string SeedLabel(long s) => s < 0 ? "" : s == 0 ? "Test range" : GdFormat.F("Islands %d", s);

        public override Vec3 RoundSpawn(int pid, int i) => Park + new Vec3((i % 4) * 8.0f - 12.0f, 0.5f, ((i / 4) % 4) * 8.0f - 12.0f);
        public override Vec3 SpawnPoint(int pid, int idx) => RoundSpawn(pid, idx);
        public override Vec3 UnstuckPoint(IPlayer p) => RoundSpawn(p.PeerId, 0);
        public override string PromptFor(IPlayer p) => "";
        public override HudData Hud() => new HudData { Title = Title, Timer = -1.0 };
        public override string RoundBanner() => MetaTable.Name;
        public override InputFrame? BotInput(int pid, double t) => null;   // (bodies are parked; squads are driven by Bot)

        public override void ServerStart()
        {
            BuildLevel();
            base.ServerStart();
            if (M.Lab != null)
                LabStart();
        }

        public override void ServerTick(double dt)
        {
            base.ServerTick(dt);
            // game.gd:250-254 _bench_tick: parked bodies stay frozen (the machine unfreezes everyone after its countdown)
            foreach (var kv in Game.PlayersByPeer)
                if (kv.Value is PlayerBody pb && pb.Valid)
                    pb.Frozen = true;
        }

        public override void RoundTick(double dt) => M.RoundTick(dt);

        /// <summary>game.gd:316-363 practice_reset (the pure half is Match.PracticeReset; the view/rpc half is
        /// OnPracticeReset).</summary>
        public override void PracticeReset() => M.PracticeReset(ExpectedSquads());

        // ------------------------------------------------------------------ results (game.gd:1146-1190)

        public override List<string> ExtraResults()
        {
            var lines = new List<string>();
            var win = new List<string>();
            var last = new List<int>(Rounds.LastWinners);
            foreach (var sq in M.Squads)
                if (last.Contains(sq.Pid))
                    win.Add(GdFormat.F("%s (%s)", sq.Name, PNameOf(sq.Pid)));
            if (win.Count > 0)
                lines.Add("Last squad standing: " + string.Join(", ", win));
            lines.Add(GdFormat.F("%d turns, %d rounds%s", (long)M.TurnN, (long)M.RotationN, M.Sudden ? ", the sea came up" : ""));
            var dmg = new GdDict<int, double>();
            var selfd = new GdDict<int, double>();
            var drown = new GdDict<int, double>();
            foreach (var kv in M.Stats)
            {
                int pid = M.Squads[kv.Key].Pid;
                if (kv.Value.Dmg > 0) dmg[pid] = kv.Value.Dmg;
                if (kv.Value.Self > 0) selfd[pid] = kv.Value.Self;
                if (kv.Value.Drowned > 0) drown[pid] = kv.Value.Drowned;
            }
            Award(lines, dmg, "Demolition: %s (%d damage)");
            Award(lines, selfd, "Friendly Fire: %s (%d to own squad)", AwardKind.Shame);
            Award(lines, drown, "Swimming Lessons: %s (%d drowned)", AwardKind.Shame);
            lines.Add(SeedLabel(M.LevelSeed));
            return lines;
        }

        public override GdDict<int, double> ResultsRank()
        {
            var d = new GdDict<int, double>();
            foreach (var sq in M.Squads)
            {
                int hp = 0;
                foreach (int id in sq.Units)
                    if (M.UnitById(id) is Unit u && u.Alive)
                        hp += u.Hp;
                d[sq.Pid] = hp;
            }
            return d;
        }

        public override string ResultsUnit() => "HP";

        public override string DebugSummary(IPlayer p) =>
            GdFormat.F("turn %d (%s), rotation %d, sea %.1f, squads %d alive", (long)M.TurnN, M.TPhase, (long)M.RotationN, M.Sea, (long)M.AliveSquads().Count);

        // ------------------------------------------------------------------ IMatchHost

        List<int> IMatchHost.Everyone() => Everyone();
        string IMatchHost.PNameOf(int pid) => PNameOf(pid);
        bool IMatchHost.IsBotId(int pid) => IsBotId(pid);
        bool IMatchHost.IsAway(int pid) => IsAway(pid);
        void IMatchHost.ClearAway(int pid) => Gs.PrematchN?.Clock.Away.Remove(pid);
        bool IMatchHost.HasBody(int pid) => Game.PlayersByPeer.Has(pid);
        string? IMatchHost.BodyLook(int pid) => Game.PlayersByPeer.TryGetValue(pid, out var p) && p is PlayerBody pb && pb.Valid ? pb.Look : null;
        GdDict<string, object?>? IMatchHost.PlayerInfo(int pid) =>
            Game.Roster.Players.TryGetValue(pid, out var e) ? new GdDict<string, object?> { ["name"] = e.Name } : null;
        string IMatchHost.LabName => Lab;
        object? IMatchHost.Setting(string id) => Setting(id);
        void IMatchHost.Announce(string text, bool big) => Game.Announce(text, big);
        void IMatchHost.LogLine(string s) => Debug.Log(s);
        void IMatchHost.EndRound(List<int> ids) => EndRound(ids);
        void IMatchHost.OnEmit(object?[] ev) { }          // TODO ART-09/11: view.on_ev + _c_ev
        void IMatchHost.OnRoster() { }                     // TODO ART-09/11: _c_roster + view.set_roster
        void IMatchHost.OnPracticeReset() { }              // TODO ART-09/10: view.reset_match + _c_reset
        void IMatchHost.SendState() { }                    // TODO ART-09 (packing: ART-04)
        long IMatchHost.TicksUsec() => _clock.ElapsedTicks * 1_000_000L / System.Diagnostics.Stopwatch.Frequency;
        double IMatchHost.BotSkill(int pid) =>
            BotRules.Skill(pid, Game.Roster.Players.TryGetValue(pid, out var e) ? e.Name : "", null, Game.Rng);
        GodotGlobalRandom IMatchHost.Random => Game.Rng;
    }
}
