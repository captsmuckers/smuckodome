using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Paintball;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Feel;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.WorldButtons;
using SmuckoDome.Core.Records;
using SmuckoDome.Modes.Paintball.Maps;
using UnityEngine;
using R = SmuckoDome.Core.Paintball.PaintballRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Paintball
{
    /// <summary>
    /// scripts/modes/paintball.gd (BACKYARD PAINTBALL, teams, base mode.gd), card P4-PB-08: META (lobby.gd rows, intros.gd
    /// card), _init (219-231), settings, the mode hooks (1824-1874) and the bucket buttons (333-376) over Core
    /// <see cref="PaintballRules"/>. Partials: .Server (rounds, entities, pickups, balloons, tramps: PB-09/14), .Shoot
    /// (S-SHOOT hitscan with lag compensation: PB-12), .Problems (dog, blower, mower: PB-13/14), PbBots (PB-18),
    /// .Net / .Client / .View / .LocalShot / PbUi (PB-15..19), .Labs (PB-20..25).
    /// </summary>
    public sealed partial class PaintballMode : ModeBase, IRosterView
    {
        public static readonly ModeMeta MetaTable = new ModeMeta
        {
            Id = "paintball",
            Name = "BACKYARD PAINTBALL",
            Type = MatchFormat.Teams,
            Length = "MEDIUM",
            MinPlayers = 1,
            MaxPlayers = 16,
            Author = "Claude",
            Card = new ModeCard
            {
                Goal = "Red vs Blue, round by round: paint the whole other team out (and every round, something goes wrong).",
                How = new[]
                {
                    "{grab} fires, {slap} or {rotate} aims down the sights, {reload} reloads, {crouch} crouches (sprint + crouch slides).",
                    "100 paint health, back after 4.5 s without a hit. More paint: hold {grab} on your base's PAINT BUCKET, or grab a jug.",
                    "Out? Up on the deck: {grab} a water balloon, {slap} to throw. It heals your team and flattens theirs.",
                },
                Tip = "Clock out with both teams standing: OVERTIME, everyone's paint drips away for 20 s, then the most damage dealt wins the round.",
                Team = "Teams",
            },
            Settings = R.Settings().ToArray(),
            Labs = new[] { "paintball", "paintball_1v1", "paintball_3v3", "paintball_bots", "paintball_bighead", "paintball_dog", "paintball_net",
                "paintball_map_backyard", "paintball_map_culdesac", "paintball_map_park", "paintball_map_site", "paintball_map_mall",
                "paintball_spread", "paintball_aim", "paintball_lag", "paintball_reload", "paintball_elim", "paintball_tramp_backyard",
                "paintball_tramp_culdesac", "paintball_storm", "paintball_bucket", "paintball_overtime", "paintball_fill",
                "paintball_sfx", "paintball_sfx_net", "paintball_gunfeel", "paintball_settings" },
        };

        public static readonly Rgba[] TeamCol = Core.Teams.TeamPlanner.TeamColors;
        public static readonly string[] TeamNames = { "RED", "BLUE" };
        /// <summary>paintball.gd:33 FIRE_SFX: one fire sound per gun (the weapon number on the wire).</summary>
        public static readonly string[] FireSfx = { "pnt_marker", "pnt_slugger", "pnt_splatter" };

        public static string LabOverride = "";
        /// <summary>Tests: force the map (Godot --pb-map / the vote's winner).</summary>
        public static string MapOverride = "";
        public string Lab => LabOverride != "" ? LabOverride : (Game != null ? Game.Roster.Lab : "");

        /// <summary>The rules' state (paintball.gd:91-182) and the client side (185-216).</summary>
        public readonly PbState S = new PbState();
        public readonly PbClient C = new PbClient();
        public readonly RttTracker Rtt = new RttTracker();
        GameSession Gs => (GameSession)Game;

        /// <summary>paintball.gd:45 map / map_id: the level builder and its data.</summary>
        public PbMapBuild? Map;
        public string MapId = "";
        public static string LastMap = "";

        /// <summary>paintball.gd:219-227 _init.</summary>
        public override void Configure()
        {
            base.Configure();
            Title = "BACKYARD PAINTBALL";
            Blurb = "LMB fire, RMB aim, R reload. 100 paint health.\nBest of 3. Every round, something goes wrong.";
            MoveProfile = "shooter";   // crisp starts / stops, faces the aim, strafe / backpedal speeds (scripts/feel/profiles.gd)
            CamDist = 4.4;
            CamPitch = -12.0;
            KillY = -8.0;
            PropsPassBarriers = true;   // (paint, balloons and junk pass the player-only cage and deck walls, as Godot's props do)
            Scoring = new ModeScoring(this);   // (awards and notes for the results card; RoundModeBase makes its own)
            NetSetup();
            Rtt.Attach(Game.Net);
        }

        void OnDestroy()
        {
            Rtt.Dispose();
            NetCleanup();
            ClientCleanup();
        }

        // ------------------------------------------------------------------ geometry hooks (Core PB-02)

        public override SpawnData SpawnData(int pid) => TeamSpawnData(pid);
        public override Vec3 SpawnPoint(int pid, int idx) => S.Map != null ? R.SpawnPoint(S, pid, idx, Game.Rng) : new Vec3(0, 1.5f, 0);
        public override Vec3 HomeDir(int team, Vec3 from) => S.Map == null ? Vec3.Zero : R.HomeDir(S, team, from);
        public override string LevelKey() => MapId;

        /// <summary>paintball.gd:264-265 wins_needed (pre-match ROUNDS: best of 1 / 3 / 5).</summary>
        public int WinsNeeded() => R.WinsNeeded(S);

        /// <summary>paintball.gd:546-553 round_time.</summary>
        public double RoundTime() => R.RoundTime(S);

        // ------------------------------------------------------------------ the map (server picks, every peer builds)

        /// <summary>paintball.gd:270-283 build_static: the server picks the map (clients build when told: PbMapMsg). --pb-map=&lt;id&gt; on
        /// the command line wins, as in Godot (maps.gd pick reads the user args; the port passed none).</summary>
        public override void BuildStatic()
        {
            if (!Game.IsServer)
                return;
            string id = MapOverride != "" ? MapOverride : Core.Paintball.Maps.Has(Gs.ReplayLevel) ? Gs.ReplayLevel : Core.Paintball.Maps.Pick(Game.Roster.Players.Count, Environment.GetCommandLineArgs(), Lab);
            LastMap = id;
            SetMap(id);
            SendMapToAll();
        }

        /// <summary>paintball.gd:290-308 _set_map.</summary>
        public void SetMap(string id)
        {
            MapId = id;
            S.MapId = id;
            Map = PbMapBuild.Make(id);
            S.Map = Map.Data;
            KillY = Map.Data.KillY;
            Map.Build(new MapHost(this));
            S.Map.HasGround = Map.Ground != null;
            BuildBuckets();
            ClientBuild();
        }

        sealed class MapHost : IPbMapHost
        {
            readonly PaintballMode M;
            public MapHost(PaintballMode m) { M = m; }
            public Transform Root => M.transform;
            public void WallIn(Vec3 lo, Vec3 hi) => M.WallIn(lo, hi);
            public void Furniture(string pname, GdDict<string, object?> d, Vec3 pos, double yawDeg = 0.0) => M.SpawnFurniture(pname, d, pos, yawDeg);
        }

        /// <summary>mode.gd:347-349 furniture: a prop with a name, turned by yaw.</summary>
        public EntityBase? SpawnFurniture(string pname, GdDict<string, object?> d, Vec3 pos, double yawDeg)
        {
            d["name"] = pname;
            // (prop.gd's top-level "shape": "cyl" / "sphere": PropBody only builds boxes or parts, so a one-part list)
            if (!d.Has("parts") && d.TryGetValue("shape", out var sh) && sh is string shs && shs != "box")
            {
                var part = new GdDict<string, object?> { ["shape"] = shs, ["radius"] = d.Get("radius", 0.5), ["height"] = d.Get("height", 1.0) };
                if (d.TryGetValue("color", out var cv)) part["color"] = cv;
                d["parts"] = new List<object?> { part };
            }
            var rot = System.Numerics.Quaternion.CreateFromAxisAngle(Vec3.UnitY, (float)GdMath.DegToRad(yawDeg));
            return Gs.SpawnAt("prop", pos, rot, d) as EntityBase;
        }

        // ------------------------------------------------------------------ the base paint buckets (world buttons)

        public readonly List<string> ButtonIds = new List<string>();

        /// <summary>paintball.gd:318-330 _build_buckets: aim at your team's bucket and hold LMB to dunk your marker.</summary>
        void BuildBuckets()
        {
            var md = S.Map!;
            for (int t = 0; t < 2; t++)
            {
                if (t >= md.Buckets.Count)
                    continue;
                Vec3 bk = md.Buckets[t];
                Vec3 toBase = md.Bases[t] - bk;
                toBase.Y = 0f;
                Vec3 n = toBase.Length() > 0.1f ? Vec3.Normalize(toBase) : new Vec3(t == 0 ? 1 : -1, 0, 0);
                string bid = "bucket" + t;
                WorldBtns.Add(this, bid, transform, WorldButtonPose.Face(bk + new Vec3(0, 0.66f, 0), Vec3.UnitY, n),
                    new ButtonOptions { Label = "PAINT BUCKET", Team = t, Hold = true, Round = true, Size = new Vec3(0.52f, 0.05f, 0.52f),
                        Color = TeamCol[t].Lightened(0.15f), LedId = bid });
                WorldBtns.Led(this, bid, transform, WorldButtonPose.Face(bk + n * 0.37f + new Vec3(0, 0.38f, 0), n, Vec3.UnitY),
                    new LedOptions { Size = new Vec2(0.42f, 0.14f), Text = "" });
                ButtonIds.Add(bid);
            }
        }

        public override void OnButton(int pid, string bid) { }   // (the hold does the work: OnHold)

        /// <summary>paintball.gd:337-341 button_enabled.</summary>
        public override bool ButtonEnabled(int pid, string bid) => R.ButtonEnabled(S, pid, bid);

        /// <summary>paintball.gd:344-346 button_refused.</summary>
        public override void ButtonRefused(int pid, string bid, string why)
        {
            if (why == "disabled" && S.Pl.Has(pid) && !S.Out.Get(pid, false))
                WorldBtns.Flash(pid, "m", bid, "FULL", 1.0, new Rgba(0.5f, 1.0f, 0.5f));
        }

        /// <summary>paintball.gd:349-360 on_hold: BUCKET_RATE reserve paint a second.</summary>
        public override void OnHold(int pid, string bid, double dt) => R.OnHold(S, pid, bid, dt);

        /// <summary>paintball.gd:364-373 led_text (client): MY reserve paint on my team's bucket.</summary>
        public override LedText? LedTextFor(string lid)
        {
            if (!lid.StartsWith("bucket", StringComparison.Ordinal))
                return null;
            var me = MyBody();
            int my = Game.Net.MyId;
            if (me == null || !C.St.Has(my) || me.Team.ToString() != lid.Substring(6) || (C.St[my].Fl & 1) != 0)
                return new LedText { Text = "", Color = new Rgba(1, 1, 1) };
            var st = C.St[my];
            var wd = Guns.W(Guns.Ids[st.W]);
            bool full = st.Res >= wd.Reserve;
            return new LedText { Text = GdFormat.F("%d/%d", (long)st.Res, (long)wd.Reserve), Color = full ? new Rgba(0.5f, 1.0f, 0.5f) : new Rgba(1.0f, 0.72f, 0.25f) };
        }

        // ------------------------------------------------------------------ hooks (1824-1874, 1875-1958)

        /// <summary>paintball.gd:1862-1863 is_over.</summary>
        public override bool IsOver() => R.IsOver(S);

        /// <summary>paintball.gd:1899-1916 hud.</summary>
        public override HudData Hud()
        {
            SyncScoring();
            var h = R.Hud(S);
            var d = new HudData { Title = Title, Timer = -1.0 };
            d.Extra["pb"] = h.Pb;
            d.Extra["pbp"] = h.Pbp;
            if (h.Center != null)
                d.Center = h.Center;
            return d;
        }

        /// <summary>paintball.gd:1919-1921 records_stats.</summary>
        public override GdDict<string, RecordStat> RecordsStats()
        {
            var (o, hl) = R.RecordsLabels();
            var r = new GdDict<string, RecordStat>();
            r["outs"] = new RecordStat { Label = o, Suffix = " outs", By = ToDouble(S.OutsBy) };
            r["hits"] = new RecordStat { Label = hl, Suffix = " hits", By = ToDouble(S.Tags) };
            return r;
        }

        static GdDict<int, double> ToDouble(GdDict<int, long> d)
        {
            var o = new GdDict<int, double>();
            foreach (var kv in d) o[kv.Key] = kv.Value;
            return o;
        }

        /// <summary>paintball.gd:1924-1946 results_text.</summary>
        public override string ResultsText()
        {
            SyncScoring();
            return R.ResultsText(S);
        }

        void SyncScoring()
        {
            S.Scoring = Scoring;
            S.Roster.Clear();
            foreach (var kv in Game.Roster.Players)
                S.Roster[kv.Key] = kv.Value.Name;
        }

        /// <summary>paintball.gd:1875-1892 prompt_for.</summary>
        public override string PromptFor(IPlayer p)
        {
            C.Me = Game.Net.MyId;
            return R.PromptFor(C, p.PeerId);
        }

        /// <summary>paintball.gd:2860-2866 unstuck_point (Core: the deck for the out).</summary>
        public override Vec3 UnstuckPoint(IPlayer p)
        {
            SyncIn();
            return S.Bodies.Has(p.PeerId) ? R.UnstuckPoint(S, S.Bodies[p.PeerId], Game.Rng, b => SpawnPoint(b.Pid, (int)(Game.Rng.Randi() % 6))) : SpawnPoint(p.PeerId, 0);
        }

        /// <summary>paintball.gd:2869-2876 unstuck_allowed.</summary>
        public override string UnstuckAllowed(IPlayer p)
        {
            SyncIn();
            return S.Bodies.Has(p.PeerId) ? R.UnstuckAllowed(S, S.Bodies[p.PeerId]) : "";
        }

        /// <summary>--bot clients (the network smoke test): the same shooter brain as the lab bots.</summary>
        public override InputFrame? BotInput(int pid, double t)
        {
            var p = PlayerOf(pid);
            if (p == null)
                return null;
            SyncIn();
            return PbBots.Think(this, p, 1.0 / 60.0);
        }

        // ------------------------------------------------------------------ IRosterView (ModeScoring)
        bool IRosterView.IsBotClient(int pid) => Game.Roster.Players.Has(pid) && Game.Roster.Players[pid].Bot;
        bool IRosterView.InRoster(int pid) => Game.Roster.Players.Has(pid);
        bool IRosterView.HasBody(int pid) => Game.PlayersByPeer.Has(pid);
        bool IRosterView.InLab => Lab != "";
        string IRosterView.NameOf(int pid) => PNameOf(pid);

        public PlayerBody? MyBody() => Game.PlayersByPeer.TryGetValue(Game.Net.MyId, out var p) && p is PlayerBody pb && pb.Valid ? pb : null;
    }
}
