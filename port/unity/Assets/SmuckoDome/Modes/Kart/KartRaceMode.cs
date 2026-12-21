using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Records;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.World;
using SmuckoDome.Modes.Kart.Tracks;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.Kart
{
    /// <summary>
    /// P4-KART-11: CUL-DE-SAC CUP (scripts/modes/kart_race.gd, base mode.gd): a 3-lap kart race round the neighbourhood on
    /// one of twelve tracks, or a cup of four. The rules are Core's <see cref="KartRace"/> (progress, laps, ranks, boosts,
    /// pads, slipstream, bumps, items, the CPU driver, the cup, the results); this class is the engine around them: the
    /// track build (Tracks/*), the karts (VehicleBody + <see cref="KartDrive"/>), the item props, the CPU fill, the cup flow
    /// between races, the wire and the labs. Partials: .Race (racer tick, respawn, controls, vehicle_step), .Items, .Cup,
    /// .Predict (own-kart prediction, S-VEH-PRED), .Net (messages), .Client (engine / skid sounds, flags), .Labs.
    /// </summary>
    public sealed partial class KartRaceMode : ModeBase, IKartRaceHost, IRosterView
    {
        public static readonly ModeMeta MetaTable = new ModeMeta
        {
            Id = "kart",
            Name = "CUL-DE-SAC CUP",
            Type = MatchFormat.FreeForAll,
            Length = "MEDIUM",
            Music = "racing",
            MinPlayers = 1,
            MaxPlayers = 16,
            Author = "Claude",
            Card = new ModeCard
            {
                Goal = "Race round the neighbourhood in a go-kart: the best-placed human across the line wins (alone with the CPU neighbours, only 1st place counts).",
                How = new[]
                {
                    "{drive}. Grass is slow; the shortcuts and the orange arrow pads aren't.",
                    "Hop into a turn with {sprint} or {jump} and hold it to DRIFT: blue, orange, purple sparks. Let go for a boost.",
                    "Floor it just as the 1 shows for a rocket start (too early floods it). Tuck in behind a kart to slipstream.",
                    "Drive through a YARD SALE box for an item, {slap} to use it. The further back you are, the better the item.",
                },
                Tip = "Ends 30 s after the first human finishes, or when the clock runs out: then the furthest along wins.",
                Team = "Free-for-all",
            },
            ShotCam = "8,6,30,0,1,0",
            Settings = SettingRows(),
            Labs = new[] { "kart", "kart_solo", "kart_drift", "kart_court", "kart_park", "kart_alley", "kart_jump", "kart_items", "kart_grid16",
                "kart_rules", "kart_feel", "kart_net", "kart_procgen", "kart_cup", "kart_track_beach", "kart_track_jungle", "kart_track_factory",
                "kart_track_harbour", "kart_track_snow", "kart_track_neon", "kart_track_haunted", "kart_track_volcano", "kart_track_space", "kart_offtrack",
                "bots_kart", "bots_off_kart", "unstuck_kart", "kart_settings" },
        };


        public const int Laps = KartRace.LapsDefault;
        public const double BaseSpeed = KartRace.BaseSpeed;
        public const int CpuFill = 4;          // CPU neighbours fill the grid up to this many karts
        public const double FinishWindow = KartRace.FinishWindow;
        /// <summary>kart_race.gd:23-26: the go-kart model (placeholder parts until the model library), its length and yaw.</summary>
        public const string KartModel = "car/gokart";
        public const double KartLen = 1.95, KartYaw = 90.0;
        public static readonly string[] CpuNames = { "Gary Next Door", "Mrs. Henderson", "Coach Dave", "Little Timmy", "Grandpa Lou", "The Paperboy",
            "Barb (HOA)", "Pool Guy Steve", "Dentist Ron", "Twins (both)", "Mail Carrier Jo" };

        /// <summary>kart_race.gd:85-101 settings (pre-match: CUP / TRACK is the map vote, YARD SALES the LEVEL row, CPU
        /// KARTS the BOTS row).</summary>
        static GdDict<string, object?>[] SettingRows() => new[]
        {
            new GdDict<string, object?> { ["use"] = "map", ["label"] = "CUP / TRACK" },
            new GdDict<string, object?>
            {
                ["id"] = "laps", ["label"] = "LAPS", ["default"] = (long)Laps, ["applies"] = "level",
                ["choices"] = new List<object?> { new List<object?> { 2L, "2 LAPS" }, new List<object?> { 3L, "3 LAPS" }, new List<object?> { 5L, "5 LAPS" } },
                ["help"] = "Laps per race. The race clock grows with them.",
            },
            new GdDict<string, object?> { ["use"] = "bots", ["label"] = "CPU KARTS", ["help"] = "CPU neighbours fill the grid." },
            new GdDict<string, object?> { ["use"] = "level", ["label"] = "YARD SALES", ["help"] = "GENERATED: new item box rows every race. CLASSIC: the hand-placed ones." },
            new GdDict<string, object?>
            {
                ["id"] = "cpu_fill", ["label"] = "CPU GRID", ["default"] = (long)CpuFill, ["applies"] = "level",
                ["choices"] = new List<object?> { new List<object?> { 4L, "FILL TO 4" }, new List<object?> { 8L, "FILL TO 8" } },
                ["advanced"] = true, ["help"] = "How many karts the CPU neighbours fill the grid up to.",
            },
            new GdDict<string, object?>
            {
                ["id"] = "items", ["label"] = "ITEMS", ["type"] = "toggle", ["default"] = true, ["applies"] = "level", ["advanced"] = true,
                ["help"] = "OFF: no yard sale boxes, just driving.",
            },
        };

        // ------------------------------------------------------------------ process-wide (kart_race.gd static vars)

        /// <summary>Tests: the lab this load runs (Godot --lab=).</summary>
        public static string LabOverride = "";
        /// <summary>Tests / the command line: --track=&lt;id&gt; and --cup=&lt;id&gt;.</summary>
        public static string TrackArg = CmdArg("track"), CupArg = CmdArg("cup");

        /// <summary>--name=value from the process's command line ("" when absent): --track / --cup pick the kart race (shots).</summary>
        static string CmdArg(string name)
        {
            string pre = "--" + name + "=";
            foreach (var a in Environment.GetCommandLineArgs())
                if (a.StartsWith(pre, StringComparison.Ordinal))
                    return a.Substring(pre.Length);
            return "";
        }
        /// <summary>--kart-bot-skill: skill shows in labs too.</summary>
        public static bool BotSkillArg;
        public static string LastTrack = "";
        public static string LastCup = "";
        public static long LastBoxSeed;
        /// <summary>kart_race.gd:58 static var cup: the cup in progress between races (null = a single race).</summary>
        public static KartCupState? CupState;

        public string Lab => LabOverride != "" ? LabOverride : (Game != null ? Game.Roster.Lab : "");
        GameSession Gs => (GameSession)Game;

        // ------------------------------------------------------------------ this load

        /// <summary>The race rules (Core); null on a client until the track message.</summary>
        public KartRace? Race;
        public KartTrack? T;
        public TrackView? View;
        public string TrackId = "";
        public long BoxSeed;
        public int RaceLaps = Laps;
        public readonly List<Racer> Racers = new List<Racer>();
        public readonly GdDict<int, Racer> ByPid = new GdDict<int, Racer>();
        /// <summary>kart_race.gd:61 quiet_go: races 2-4 of a cup (no GO! from the pre-match; the grid does its own).</summary>
        public bool QuietGo;
        int _cpuN;
        double _meT;
        readonly SceneLook _look = new SceneLook();

        /// <summary>kart_race.gd:113-121 _init.</summary>
        public override void Configure()
        {
            base.Configure();
            Title = "CUL-DE-SAC CUP";
            Blurb = "3 laps round the neighbourhood. Drift for boosts, grab yard-sale items.";
            KillY = -12.0;
            TimeLeft = 330.0;
            CamDist = 7.0;
            CamPitch = -14.0;
            CamOffset = new Vec3(0, 6, 9);
            CamFocus = new Vec3(0, 0, 8);
            Scoring = new ModeScoring(this);
            HandlesOwnFalls = false;
            NetSetup();
        }

        void OnDestroy()
        {
            NetCleanup();
            ClientCleanup();
            View?.Gone();
            _look.Restore();   // (kart_race.gd:324-345 _exit_tree)
        }

        // IRosterView (ModeScoring: who is a bot, names)
        public bool IsBotClient(int pid) => NetIsBot(pid);
        public bool InRoster(int pid) => Game.Roster.Players.Has(pid);
        public bool HasBody(int pid) => Game.PlayersByPeer.Has(pid);
        public bool InLab => Lab != "";
        public string NameOf(int pid) => PNameOf(pid);

        /// <summary>net.gd:419 is_bot: a --bot test client (the roster's flag; CPUs aren't in the roster).</summary>
        public bool NetIsBot(int pid) => Game.Roster.Players.TryGetValue(pid, out var e) && e.Bot;

        // ------------------------------------------------------------------ the track (server picks, every peer builds)

        /// <summary>kart_race.gd:139-157 _pick_track.</summary>
        string PickTrack()
        {
            if (TrackArg != "" && KartTracks.Make(TrackArg) != null)
                return TrackArg;
            switch (Lab)
            {
                case "kart": case "kart_solo": case "kart_drift": case "kart_items": case "kart_court": case "kart_grid16": case "kart_rules":
                case "kart_offtrack":
                    return "court";
                case "kart_park": case "kart_jump":
                    return "park";
                case "kart_alley":
                    return "alley";
            }
            if (Lab.StartsWith("kart_track_", StringComparison.Ordinal) && Array.IndexOf(KartTracks.Ids, Lab.Substring(11)) >= 0)
                return Lab.Substring(11);
            if (Lab.StartsWith("hitbox_fit_", StringComparison.Ordinal))
            {
                var parts = Lab.Split('_');
                return parts[parts.Length - 1];
            }
            var pool = new List<string>();
            foreach (var t in KartRace.TrackIds)
                if (t != LastTrack)
                    pool.Add(t);
            return pool[(int)(Game.Rng.Randi() % (uint)pool.Count)];
        }

        /// <summary>kart_race.gd:160-174 build_static: the server picks the track and the box seed, builds it and tells
        /// every client (KartTrackMsg); clients build when told.</summary>
        public override void BuildStatic()
        {
            if (!Game.IsServer)
                return;
            string t = ResolveLevel(Gs.ReplayLevel ?? "");
            long bs = LevelSeedSync.Pick(Game, "kart", null, Lab);
            if (Gs.ReplayLevel == t && t == LastTrack && Core.Procgen.LevelSeed.Forced("kart", LevelSeedSync.ContextOf(Game, "kart", Lab)) < 0
                    && Core.Procgen.LevelSeed.SettingSeed(LevelSeedSync.GameOf(Game)) < 0 && Lab == "")
                bs = LastBoxSeed;
            LastTrack = t;
            LastBoxSeed = bs;
            SetTrack(t, GridColsWanted(), bs);
            SendTrackToAll();
        }

        /// <summary>kart_race.gd:182-195 _resolve_level: a single track, a cup's first race, or the cup's next race
        /// ("&lt;cup&gt;@&lt;race&gt;"). Sets the cup and returns the track.</summary>
        string ResolveLevel(string want)
        {
            if (CupArg != "" && KartRace.CupOf(CupArg) != null && want == "")
                want = CupArg;
            if (Array.IndexOf(KartTracks.Ids, want) >= 0)
            {
                CupState = null;
                return want;
            }
            if (want.Contains("@"))
            {
                string cid = GdStrings.GetSlice(want, "@", 0);
                int k = (int)GdVar.Int(GdStrings.GetSlice(want, "@", 1));
                if (CupState != null && CupState.Id == cid && k > 0 && k < 4)
                {
                    CupState.Race = k;
                    QuietGo = true;
                    return KartRace.CupOf(cid)!.Tracks[k];
                }
                want = cid;   // (a stale key: start that cup over)
            }
            if (want == "" && Lab == "kart_cup")
                want = KartRace.Cups[0].Id;
            if (want == "" && ((Lab != "" && !Lab.StartsWith("prematch", StringComparison.Ordinal)) || TrackArg != ""))
            {
                CupState = null;
                return PickTrack();
            }
            var c = KartRace.CupOf(want);
            if (c == null)
            {
                var pool = new List<KartCupDef>();
                foreach (var x in KartRace.Cups)
                    if (x.Id != LastCup)
                        pool.Add(x);
                c = pool[(int)(Game.Rng.Randi() % (uint)pool.Count)];
            }
            CupState = new KartCupState { Id = c.Id, Race = 0 };
            LastCup = c.Id;
            return c.Tracks[0];
        }

        /// <summary>kart_race.gd:218-220 _grid_cols: four grid columns from 9 karts.</summary>
        int GridColsWanted()
        {
            int n = Math.Max(Game.Roster.Players.Count, CpuFillWanted());
            return n > 8 ? 4 : 2;
        }

        /// <summary>kart_race.gd:223-247 _cpu_fill.</summary>
        int CpuFillWanted()
        {
            switch (Lab)
            {
                case "kart": return 8;
                case "kart_grid16": return 16;
                case "kart_court": case "kart_park": case "kart_alley": return 6;
                case "kart_drift": return 0;
                case "kart_items": return 3;
                case "kart_jump": return 2;
                case "kart_rules": return 4;
                case "kart_feel": return 2;
                case "kart_net": return 0;
                case "kart_cup": return 6;
                case "kart_offtrack": return 3;
            }
            if (TrackLab())
                return 6;
            return BotsOn() ? (int)GdVar.Int(Setting("cpu_fill") ?? (long)CpuFill) : 0;   // BOTS OFF: no CPU karts
        }

        /// <summary>bots.gd on(): the pre-match BOTS row, else the session's BOTS box (bots_off_* labs: off).</summary>
        bool BotsOn()
        {
            if (Lab.StartsWith("bots_off", StringComparison.Ordinal))
                return false;
            var v = Setting("bots") as string;
            if (v == "on" || v == "off")
                return v == "on";
            return !(Game.Roster is Roster ro) || ro.BotsMode != "off";
        }

        /// <summary>kart_race.gd:252-253 track_lab: one lap on one track with 6 karts, everyone on autopilot.</summary>
        public bool TrackLab() => Lab == "kart_court" || Lab == "kart_park" || Lab == "kart_alley"
            || (Lab.StartsWith("kart_track_", StringComparison.Ordinal) && Array.IndexOf(KartTracks.Ids, Lab.Substring(11)) >= 0);

        /// <summary>kart_race.gd:256-266 _set_track: the track's data (Core), the box rows from the seed, the build (every
        /// peer), the look (a peer that draws), hard walls round the course.</summary>
        public void SetTrack(string t, int cols = 2, long bs = 0)
        {
            TrackId = t;
            BoxSeed = bs;
            T = KartTracks.Make(t)!;
            T.GridCols = cols;
            T.ApplyRows(bs);   // (before build: the YARD SALE signs stand by the rows)
            View = TrackView.Make(t)!;
            View.Attach(this, T);
            View.Build_();
            if (!Game.Roster.Dedicated)
                _look.Apply(View.Look);
            WallInCourse();
            Race = new KartRace(this, T, t) { BoxSeed = bs, Title = Title, TimeLeft = TimeLeft, TrackLabOn = TrackLab(), BotSkillArg = BotSkillArg };
            Race.State = "intro";   // intro -> grid -> race -> done (Core starts at "race": the mode's first tick moves it on)
            Race.Cup = CupState;
            Race.UseItem = r => { if (ByPid.TryGetValue(r.Pid, out var rr)) UseItem(rr); };
            if (View.HasLiveObstacles)
                T.LiveObstacles = () => View.LiveObstacles() ?? new List<(Vec2, double)>();
        }

        /// <summary>mode.gd:248-250 wall_in_level (hard walls round the whole course: nobody leaves the map), here round the
        /// course's extent (the waypoints and shortcuts) plus the margin the levels' ground gives.</summary>
        void WallInCourse()
        {
            var lo = new Vec2(1e9f, 1e9f);
            var hi = new Vec2(-1e9f, -1e9f);
            void Ex(Vec2 p) { lo = Vec2.Min(lo, p); hi = Vec2.Max(hi, p); }
            foreach (var p in T!.Wp) Ex(p);
            foreach (var sc in T.Shortcuts) foreach (var p in sc.Pts) Ex(p);
            float m = T is KitTrack kt ? (float)kt.Margin : 40f;
            WallIn(new Vec3(lo.X - m, -20f, lo.Y - m), new Vec3(hi.X + m, 25f, hi.Y + m), 45.0, false, true);
        }

        /// <summary>kart_race.gd:357-360 level_key: the cup's key ("cup_x" / "cup_x@2") or the track.</summary>
        public override string LevelKey()
        {
            if (CupState != null)
                return CupState.Race == 0 ? CupState.Id : GdFormat.F("%s@%d", CupState.Id, (long)CupState.Race);
            return TrackId;
        }

        /// <summary>kart_race.gd:364-371 flyover_path: one lap of the waypoints.</summary>
        public override List<Vec3> FlyoverPath()
        {
            var o = new List<Vec3>();
            if (T == null || T.Wp.Count == 0)
                return o;
            foreach (var p in T.Wp)
                o.Add(T.G3(p));
            o.Add(T.G3(T.Wp[0]));
            return o;
        }

        // ------------------------------------------------------------------ props (game.spawn("prop", ...))

        public static List<object?> ColorData(Rgba c) => new List<object?> { (double)c.R, (double)c.G, (double)c.B, (double)c.A };
        public static List<object?> VecData(Vec3 v) => new List<object?> { (double)v.X, (double)v.Y, (double)v.Z };

        /// <summary>game.spawn("prop", Transform3D(Basis(UP, yaw), pos), d). prop.gd's top-level "shape": "cyl" / "sphere"
        /// becomes a one-part list (PropBody builds boxes or parts); "vel" Vector3 -&gt; a list.</summary>
        public IEntity? SpawnProp(Vec3 pos, double yawRad, GdDict<string, object?> d)
        {
            if (!d.Has("parts") && d.TryGetValue("shape", out var sh) && sh is string shs && shs != "box")
            {
                var part = new GdDict<string, object?> { ["shape"] = shs, ["radius"] = d.Get("radius", 0.5), ["height"] = d.Get("height", 1.0) };
                if (d.TryGetValue("color", out var cv))
                    part["color"] = cv;
                d["parts"] = new List<object?> { part };
            }
            return Gs.SpawnAt("prop", pos, Quat.CreateFromAxisAngle(GdVec.Up, (float)yawRad), d);
        }

        // ------------------------------------------------------------------ server: setup

        /// <summary>kart_race.gd:714-716 spawn_point: a grid slot.</summary>
        public override Vec3 SpawnPoint(int pid, int idx) => T != null ? T.GridPos(idx % T.GridSlots()) + new Vec3(0, 1.0f, 0) : new Vec3(0, 1.5f, 0);

        /// <summary>kart_race.gd:719-737 server_start: laps (the clock grows with them), the box props, the track's props.</summary>
        public override void ServerStart()
        {
            if (Lab == "kart_procgen")
                LabProcgen();
            RaceLaps = (int)GdVar.Int(Setting("laps") ?? (long)Laps);
            if (TimeLeft > 0.0 && RaceLaps != Laps && !Game.Roster.ShortRounds)
                TimeLeft *= (double)RaceLaps / Laps;
            if (TrackLab() || Lab == "kart_cup")
                RaceLaps = 1;
            Race!.Laps = RaceLaps;
            Race.TimeLeft = TimeLeft;
            if (CupState != null && CupState.Race == 3)   // the last race: the cup's play time so far (match_pay)
                foreach (var kv in CupState.Play)
                    Scoring.PlayTime[int.Parse(kv.Key)] = kv.Value;
            bool items = !(Setting("items") is bool b) || b;
            if (items)
                foreach (var p in T!.BoxSpots())
                {
                    var bx = SpawnProp(p, 0.0, new GdDict<string, object?>
                    {
                        ["size"] = VecData(new Vec3(0.9f, 0.9f, 0.9f)), ["nocol"] = true, ["frozen"] = true, ["nograb"] = true, ["fragility"] = 0.0,
                        ["color"] = ColorData(new Rgba(0.75f, 0.58f, 0.36f)), ["model"] = "survival/box", ["name"] = "",
                    });
                    if (bx != null)
                        Boxes.Add(new BoxSpot { Prop = bx, Home = p });
                }
            View!.ServerProps();
        }

        /// <summary>kart_race.gd:740-748 on_player_spawned (late joiners get the track).</summary>
        public override void OnPlayerSpawned(IPlayer p)
        {
            if (p.PeerId != 1 && Game.Roster.Players.Has(p.PeerId))
                SendTrackTo(p.PeerId);
            NewRacer((PlayerBody)p, false);
        }

        /// <summary>kart_race.gd:757-766 _add_cpus: CPU neighbours (pid 900+) fill the grid.</summary>
        void AddCpus(int total)
        {
            int humans = Racers.Count;
            for (int k = 0; k < Math.Max(0, total - humans); k++)
            {
                int pid = 900 + _cpuN;
                string nm = CpuNames[_cpuN % CpuNames.Length];
                _cpuN += 1;
                var col = Rgba.FromHsv(Game.Rng.Randf(), 0.6, 0.9);
                var p = Gs.SpawnAt("player", T!.GridPos(Racers.Count) + GdVec.Up * 1.5f, Quat.Identity,
                    new GdDict<string, object?> { ["peer"] = (long)pid, ["name"] = nm, ["color"] = PlayerBody.ColorData(col) });
                NewRacer((PlayerBody)p, true);
            }
        }

        // ------------------------------------------------------------------ server: loop

        /// <summary>kart_race.gd:771-835 server_tick.</summary>
        public override void ServerTick(double dt)
        {
            base.ServerTick(dt);
            var R = Race!;
            R.TimeLeft = TimeLeft;
            R.Clock += dt;
            if (R.State == "intro")
            {
                R.State = "grid";
                R.GridT = 3.5;
                AddCpus(CpuFillWanted());
                CupGrid();
            }
            DropGone();
            LabTick(dt);
            View!.Tick(dt);
            BoxTick(dt);
            if (R.State == "grid")
            {
                int before = (int)GdMath.CeilI(R.GridT);
                R.GridT -= dt;
                if ((int)GdMath.CeilI(R.GridT) != before && R.GridT > 0.0 && before <= 3)
                {
                    Game.Announce(GdFormat.F("%d", GdMath.CeilI(R.GridT)), true);
                    Snd2("kart_beep", 0.8);
                }
                foreach (var r in Racers)
                {
                    HoldControls(r);
                    GridGas(r);
                }
                if (R.GridT <= 0.0)
                {
                    R.State = "race";
                    R.RaceT = 0.0;
                    foreach (var r in Racers)
                    {
                        r.Kart.Locked = false;
                        r.R.LapT0 = 0.0;
                    }
                    R.StartBoosts();
                    Game.Announce("GO!", true);
                    Snd2("kart_go", 0.9);
                }
            }
            else if (R.State == "race")
            {
                R.RaceT += dt;
                R.Bumps();
                foreach (var r in Racers.ToArray())
                    RacerTick(r, dt);
                ShotTick(dt);
                R.Rank();
                ItemsTick(dt);
                // Once someone finishes, the rest get 30 seconds.
                if (R.FirstFinT >= 0.0 && R.RaceT - R.FirstFinT > (Lab.StartsWith("kart", StringComparison.Ordinal) && Lab != "kart_solo" ? 60.0 : FinishWindow))
                    R.State = "done";
                bool humansLeft = false;
                foreach (var r in Racers)
                    if ((!r.R.Cpu || Lab == "kart" || Lab == "kart_cup" || TrackLab()) && !r.R.Fin)
                        humansLeft = true;   // (the track labs wait for the CPUs too)
                if (!humansLeft && R.FirstFinT >= 0.0)
                    R.State = "done";
                // The match clock ran out mid-race: the race ends here, the furthest-along human wins (results_text).
                if (TimeLeft == 0.0 && R.State == "race")
                {
                    R.TimedOut = true;
                    R.State = "done";
                    Game.Announce("TIME", true);
                }
            }
            if (R.State == "done" && CupState != null && !Practicing)
                CupRaceOverNow();
            else if (R.State == "standings")
            {
                R.StandT -= dt;
                if (R.StandT <= 0.0)
                    NextRace();
            }
            ClockTick(dt);
            _meT -= dt;
            if (_meT <= 0.0)
            {
                _meT = 0.2;
                SendMe();
            }
        }

        /// <summary>kart_race.gd:838-841 is_over.</summary>
        public override bool IsOver()
        {
            if (Race == null)
                return false;
            if (Race.State == "standings" || Race.State == "next")
                return false;
            return Race.State == "done" || TimeLeft == 0.0;
        }

        /// <summary>kart_race.gd:984-992 _drop_gone: a racer whose body went (left the game).</summary>
        void DropGone()
        {
            foreach (var r in Racers.ToArray())
            {
                if (r.P != null && r.P.Valid)
                    continue;
                Racers.Remove(r);
                ByPid.Remove(r.R.Pid);
                Race!.Racers.Remove(r.R);
                Race.ByPid.Remove(r.R.Pid);
                if (r.Kart != null && r.Kart.Valid)
                    Game.Despawn(r.Kart.Eid);
                if (r.Ring != null && r.Ring.Valid)
                    Game.Despawn(r.Ring.Eid);
            }
        }

        // ------------------------------------------------------------------ HUD, prompt, results (Core KartResults)

        /// <summary>kart_race.gd:2427-2434 hud.</summary>
        public override HudData Hud()
        {
            if (Race == null)
                return new HudData { Title = Title, Timer = TimeLeft };
            Race.TimeLeft = TimeLeft;
            var h = Race.Hud();
            return new HudData { Title = h.Title, Timer = h.Timer, Center = h.Center };
        }

        /// <summary>kart_race.gd:2466-2494 drive_prompt_for (your own chip row: place, lap, item, drift).</summary>
        public override string PromptFor(IPlayer p) => KartRace.DrivePromptFor(Me);

        /// <summary>kart_race.gd:2500-2513 records_stats.</summary>
        public override GdDict<string, RecordStat> RecordsStats()
        {
            var o = new GdDict<string, RecordStat>();
            if (Race == null)
                return o;
            var k = Race.RecordsStats();
            o["lap"] = new RecordStat { Label = "Fastest lap", Fmt = "time", Low = true, By = k.Lap, Notes = k.Notes };
            o["race"] = new RecordStat { Label = "Best race time", Fmt = "time", Low = true, Level = TrackId, By = k.Race };
            return o;
        }

        /// <summary>kart_race.gd:2516-2519 results_text (Core), the notes into the results card's awards, the labs' report.</summary>
        public override string ResultsText()
        {
            if (Race == null)
                return "";
            Race.TimeLeft = TimeLeft;
            Race.Practicing = Practicing;
            foreach (var kv in Scoring.PlayTime)
                Race.PlayTime[kv.Key] = kv.Value;
            int before = Race.Awarded.Count;
            string txt = Race.ResultsText();
            for (int i = before; i < Race.Awarded.Count; i++)
                Scoring.Note(Race.Awarded[i].Peer, Race.Awarded[i].Title, Race.Awarded[i].Kind);
            if (Lab.StartsWith("kart", StringComparison.Ordinal) && Lab != "kart_rules" && !(CupState != null && CupState.Race >= 3 && !Practicing))
                LabFinish();
            else if (Lab == "kart_cup")
                LabCupReport();
            return txt;
        }

        // ------------------------------------------------------------------ unstuck (kart_race.gd:3126-3164)

        public override Vec3 UnstuckPoint(IPlayer p)
        {
            if (ByPid.TryGetValue(p.PeerId, out var r) && r.Kart != null && r.Kart.Valid)
                return r.Kart.Position;   // (the real spot is worked out by _respawn)
            return T!.GridPos(0) + GdVec.Up;
        }

        public override string UnstuckAllowed(IPlayer p)
        {
            if (!ByPid.TryGetValue(p.PeerId, out var r))
                return "";
            if (Race!.State != "race")
                return Race.State != "done" ? "Wait for the green light." : "";
            if (r.R.Fin)
                return "You've finished: enjoy the view!";
            if (r.R.SpinT > 0.0)
                return "Wait until you stop spinning.";
            return "";
        }

        public override void Unstuck(IPlayer p, Vec3 at)
        {
            if (ByPid.TryGetValue(p.PeerId, out var r) && r.Kart != null && r.Kart.Valid && Race!.State == "race")
            {
                Respawn(r, false);
                if (r.P.SeatedIn != r.Kart)
                    r.Kart.Enter(r.P);
            }
            else
                Respawn(p, at);
        }

        public override string DebugSummary(IPlayer p)
        {
            if (!ByPid.TryGetValue(p.PeerId, out var r))
                return GdFormat.F("state %s, not racing", Race?.State ?? "");
            return GdFormat.F("state %s, lap %d, next cp %d, last cp %d, progress %.1f, surface %s, respawns %d", Race!.State, (long)r.R.Laps,
                (long)r.R.NextCp, (long)r.R.LastCp, r.R.Prog, r.Surface, (long)r.R.Respawns);
        }

        // ------------------------------------------------------------------ IKartRaceHost

        public void Announce(string text, bool big) => Game.Announce(text, big);
        public void Fx(string kind, Vec3 pos, double size) => Game.Fx(kind, pos, size);
        public void LogLine(string line) => Game.Roster.LogLine(line);
        bool IKartRaceHost.IsBot(int pid) => NetIsBot(pid);
        bool IKartRaceHost.InRoster(int pid) => InRoster(pid);
        string IKartRaceHost.Lab => Lab;
        bool IKartRaceHost.HasBody(int pid) => HasBody(pid);
        /// <summary>Records.record_stats(game, mode): the records store isn't wired into the results flow yet (S-UI-RES).</summary>
        public void RecordStats() { }
        public double BotSkill(int pid) => Core.Bots.BotRules.Skill(pid, Game.Roster.Players.TryGetValue(pid, out var e) ? e.Name : PNameOf(pid), null, Game.Rng);
    }
}
