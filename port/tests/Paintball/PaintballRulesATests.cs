// Card P4-PB-02: scripts/modes/paintball.gd pure rules part A (consts, maps, misc, jet, hud, spread)
// -> port/core/Paintball/PaintballRules.cs, against golden/paintball_rules (tools/port_export/paintball_rules.gd runs
// the real functions). Passes as a stub until P4-PB-02 fills the stubs: run with `--filter FullyQualifiedName~PaintballRulesA`
// after removing the [Explicit].
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Paintball;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;
using static SmuckoDome.Core.Tests.Paintball.PbTestKit;

namespace SmuckoDome.Core.Tests.Paintball
{
    [Category("Stub")]
    public class PaintballRulesATests
    {
        /// <summary>Passes as "stub" while P4-PB-02 has not filled its file (PbStub).</summary>
        [SetUp]
        public void WhileStub() => PbStub.SkipWhileStub("P4-PB-02", () => PaintballRules.WinsNeeded(new PbState()));

        static readonly string[] StatNames = { "outs_by", "tags", "heads", "balloon_hits", "dives", "survived", "painted", "ff",
            "dog_victims", "dog_catchers" };

        [Test]
        public void Consts() => Golden.Run("paintball_rules", "consts", item => new Dictionary<string, object?>
        {
            ["SHOT_SPEED"] = PaintballRules.ShotSpeed, ["SHOT_G"] = PaintballRules.ShotG, ["ELEV_BIAS"] = PaintballRules.ElevBias,
            ["ASSIST_DEG"] = PaintballRules.AssistDeg, ["ASSIST_RANGE"] = PaintballRules.AssistRange,
            ["ROUND_TIME"] = PaintballRules.RoundTimeDefault, ["PAUSE_TIME"] = PaintballRules.PauseTime,
            ["OUT_TO_DECK"] = PaintballRules.OutToDeck, ["REGEN_DELAY"] = PaintballRules.RegenDelay,
            ["REGEN_RATE"] = PaintballRules.RegenRate, ["POOL_HEAL"] = PaintballRules.PoolHeal, ["WASH_HEAL"] = PaintballRules.WashHeal,
            ["ADS_SPEED"] = PaintballRules.AdsSpeed, ["CROUCH_SPEED"] = PaintballRules.CrouchSpeed,
            ["SLIDE_TIME"] = PaintballRules.SlideTime, ["SLIDE_CD"] = PaintballRules.SlideCd, ["DIVE_CD"] = PaintballRules.DiveCd,
            ["JUG_RESPAWN"] = PaintballRules.JugRespawn, ["WEAPON_RESPAWN"] = PaintballRules.WeaponRespawn,
            ["BIG_HEAD_TIME"] = PaintballRules.BigHeadTime, ["BUTTONS_MINE"] = PaintballRules.ButtonsMine,
            ["PROBLEMS"] = PaintballRules.Problems, ["PROBLEM_NAMES"] = StrDict(PaintballRules.ProblemNames),
            ["CRATE_NAMES"] = StrDict(PaintballRules.CrateNames), ["CRATE_COLORS"] = StrDict(PaintballRules.CrateColors),
            ["TRAMP_V"] = PaintballRules.TrampV, ["BOLT_EVERY"] = PaintballRules.BoltEvery, ["BOLT_AIMED"] = PaintballRules.BoltAimed,
            ["BOLT_WARN"] = PaintballRules.BoltWarn, ["BOLT_R"] = PaintballRules.BoltR, ["BOLT_PLAYER_CD"] = PaintballRules.BoltPlayerCd,
            ["BOLT_SHOVE"] = PaintballRules.BoltShove, ["OT_DRIP"] = PaintballRules.OtDrip, ["OT_MAX"] = PaintballRules.OtMax,
            ["BALLOON_CD"] = PaintballRules.BalloonCd, ["BALLOON_REFILL"] = PaintballRules.BalloonRefill,
            ["BUCKET_RATE"] = PaintballRules.BucketRate, ["DOG_HITS"] = PaintballRules.DogHits, ["DOG_IMMUNE"] = PaintballRules.DogImmune,
            ["DOG_CHASE_MAX"] = PaintballRules.DogChaseMax,
        });

        [Test]
        public void Maps() => Golden.Run("paintball_rules", "maps", item =>
        {
            var m = PaintballRules.MakeMap(item.In.Str("id"));
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            var sp = new List<object?>();
            for (int t = 0; t < 2; t++)
                for (int k = 0; k < 14; k++)
                    sp.Add(new List<object?> { t, k, J(PaintballRules.MapSpawnPoint(m, t, k, g)) });
            var dk = new List<object?>();
            foreach (double side in new[] { -1.0, 1.0, -1.0, 1.0 })
                dk.Add(new List<object?> { side, J(PaintballRules.MapDeckPoint(m, side, g)) });
            return new Dictionary<string, object?>
            {
                ["name"] = m.Name, ["half"] = J(m.Half), ["bases"] = J(m.Bases), ["base_r"] = m.BaseR, ["buckets"] = J(m.Buckets),
                ["deck_z"] = m.DeckZ, ["deck_x"] = m.DeckX, ["deck_y"] = m.DeckY, ["jugs"] = J(m.Jugs),
                ["weapons"] = m.Weapons.Select(w => new List<object?> { J(w.Pos), w.Kind }).ToList(),
                ["cover"] = m.Cover.Select(c => new List<object?> { J(c.Spot), J(c.Behind) }).ToList(),
                ["hedges"] = m.Hedges.Select(h => new List<object?> { J(h.Centre), J(h.Size) }).ToList(),
                ["pool"] = m.Pool.HasValue ? J(m.Pool.Value) : null, ["pool_r"] = m.PoolR, ["tramps"] = J(m.Tramps),
                ["tramp_r"] = m.TrampR, ["tramp_top"] = m.TrampTop, ["sprinklers"] = J(m.Sprinklers), ["jet_len"] = m.JetLen,
                ["mower_lanes"] = m.MowerLanes, ["crate_box"] = new[] { m.CrateBox.Position.X, m.CrateBox.Position.Y, m.CrateBox.Size.X, m.CrateBox.Size.Y },
                ["dog_start"] = J(m.DogStart), ["kill_y"] = m.KillY, ["size"] = m.Size, ["round_time"] = m.RoundTime,
                ["max_team"] = m.MaxTeam, ["nav"] = J(m.Nav),
                ["supports"] = PaintballRules.Problems.Select(pr => PaintballRules.MapSupports(m, pr)).ToList(),
                ["spawn_points"] = sp, ["deck_points"] = dk,
            };
        });

        /// <summary>The exporter's _rand_state players: bodies, roster names, loadouts, outs.</summary>
        internal static PbState FromPlayers(JsonElement inp)
        {
            string map = inp.Str("map");
            var s = map == "" ? new PbState() : State(map);
            if (map == "")
                s.Scoring = new SmuckoDome.Core.Modes.ModeScoring(new Roster(s));
            foreach (var d in inp.List("players"))
            {
                int pid = d.Int("pid");
                Body(s, pid, d.Int("team"), V(d.Get("pos")));
                if (d.Bool("human"))
                    s.Roster[pid] = "Peer" + pid;
                var ps = PaintballRules.Fresh(s, pid);
                ps.W = d.Str("w");
                ps.Mag = d.Int("mag");
                ps.Res = d.Int("res");
                ps.Hp = d.Double("hp");
                ps.Rl = d.Double("rl");
                ps.Crouch = d.Bool("crouch");
                ps.Ads = d.Bool("ads");
                ps.Slide = d.Double("slide");
                ps.Regen = d.Bool("regen");
                if (d.Bool("out"))
                    s.Out[pid] = true;
                if (d.Double("out_t") >= 0.0)
                    s.OutT[pid] = d.Double("out_t");
            }
            return s;
        }

        [Test]
        public void Misc() => Golden.Run("paintball_rules", "misc", item =>
        {
            var s = FromPlayers(item.In);
            s.RoundsSetting = item.In.Int("rounds");
            s.RoundTimeSetting = item.In.Int("round_time_setting");
            s.Lab = item.In.Str("lab");
            if (item.Id == "settings")
                return new { settings = J(PaintballRules.Settings()) };
            if (s.Map == null)
                return new { round_time = PaintballRules.RoundTime(s) };
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            var spawns = new List<object?>();
            var homes = new List<object?>();
            var bens = new List<object?>();
            var unst = new List<object?>();
            var spawnsIn = item.Out.Get("spawn_points");
            int i = 0;
            foreach (var d in item.In.List("players"))
            {
                int pid = d.Int("pid");
                var p = s.Bodies[pid];
                int idx = spawnsIn[i][0].GetInt32();   // (the index was drawn by the exporter's own generator)
                spawns.Add(new List<object?> { idx, J(PaintballRules.SpawnPoint(s, pid, idx, g)) });
                homes.Add(J(PaintballRules.HomeDir(s, d.Int("team"), p.Pos)));
                bens.Add(new List<object?> { PaintballRules.ButtonEnabled(s, pid, "bucket" + d.Int("team")), PaintballRules.ButtonEnabled(s, pid, "doom0") });
                unst.Add(new List<object?> { J(PaintballRules.UnstuckPoint(s, p, g, q => new Vector3(0f, -100f, q.Pid))),
                    PaintballRules.UnstuckAllowed(s, p), PaintballRules.WName(s, pid) });
                i++;
            }
            var homesBad = new List<object?> { J(PaintballRules.HomeDir(s, -1, Vector3.Zero)), J(PaintballRules.HomeDir(s, 2, Vector3.Zero)) };
            var holds = new List<object?>();
            foreach (var h in item.Out.Get("holds").EnumerateArray())
            {
                int pid = h[0].GetInt32();
                string bid = h[1].GetString()!;
                double dt = h[2].GetDouble();
                PaintballRules.OnHold(s, pid, bid, dt);
                var ps = s.Pl[pid];
                holds.Add(new List<object?> { pid, bid, dt, ps.Res, ps.Rf });
            }
            var decks = new List<object?> { J(PaintballRules.DeckPoint(s, -1.0, g)), J(PaintballRules.DeckPoint(s, 1.0, g)) };
            var sd = PaintballRules.SpawnData(s, 77);
            return new Dictionary<string, object?>
            {
                ["spawn_points"] = spawns, ["home_dirs"] = homes, ["home_bad"] = homesBad, ["button_enabled"] = bens,
                ["unstuck"] = unst, ["holds"] = holds, ["decks"] = decks, ["wins_needed"] = PaintballRules.WinsNeeded(s),
                ["round_time"] = PaintballRules.RoundTime(s),
                ["alive"] = new[] { PaintballRules.AliveOf(s, 0), PaintballRules.AliveOf(s, 1) },
                ["bucket_fills"] = s.BucketFills,
                ["spawn_data"] = new Dictionary<string, object?> { ["team"] = sd.Team, ["hat"] = J(sd.Hat) },
            };
        });

        [Test]
        public void Jet() => Golden.Run("paintball_rules", "jet", item =>
            PaintballRules.JetAngle(item.In.Int("i"), item.In.Double("phase")));

        static GdDict<int, long> Stat(PbState s, string name) => name switch
        {
            "outs_by" => s.OutsBy, "tags" => s.Tags, "heads" => s.Heads, "balloon_hits" => s.BalloonHits, "dives" => s.Dives,
            "survived" => s.Survived, "painted" => s.Painted, "ff" => s.Ff, "dog_victims" => s.DogVictims, _ => s.DogCatchers,
        };

        [Test]
        public void Hud() => Golden.Run("paintball_rules", "hud", item =>
        {
            var s = FromPlayers(item.In);
            s.RoundN = item.In.Int("round_n");
            s.RoundT = item.In.Double("round_t");
            s.Pause = item.In.Double("pause");
            s.Winner = item.In.Int("winner");
            s.RoundWinner = item.In.Int("round_winner");
            s.Points = item.In.IntList("points").ToArray();
            s.Overtime = item.In.Bool("overtime");
            s.OtT = item.In.Double("ot_t");
            s.RoundsSetting = item.In.Int("rounds");
            s.RoundTimeSetting = item.In.Int("round_time_setting");
            s.Active = item.In.StrList("active");
            var stats = item.In.Get("stats");
            foreach (string name in StatNames)
                foreach (var r in stats.Get(name).EnumerateArray())
                    Stat(s, name)[r[0].GetInt32()] = (long)r[1].GetDouble();
            var c = new PbClient
            {
                PredMag = item.In.Int("pred_mag"), ClT = item.In.Double("cl_t"), Pad = item.In.Bool("pad"), Me = item.In.Int("me"),
            };
            foreach (var r in item.In.Get("st").EnumerateArray())
                c.St[r[0].GetInt64()] = new PbSt { Mag = r[1].GetInt32(), Res = r[2].GetInt32(), Fl = r[3].GetInt32(), W = r[4].GetInt32() };
            var prompts = item.In.List("players").Select(d => (object?)PaintballRules.PromptFor(c, d.Int("pid"))).ToList();
            var h = PaintballRules.Hud(s);
            var hud = new Dictionary<string, object?> { ["pb"] = h.Pb, ["pbp"] = h.Pbp };
            if (h.Center != null)
                hud["center"] = h.Center;
            string res = PaintballRules.ResultsText(s);
            var rec = PaintballRules.RecordsLabels();
            var detail = new Dictionary<string, object?>();
            foreach (var kv in s.Scoring!.AwardDetail)
                detail[kv.Key] = kv.Value;
            return new Dictionary<string, object?>
            {
                ["hud"] = hud, ["prompts"] = prompts, ["results"] = res,
                ["awarded"] = s.Scoring.Awarded.Select(a => new List<object?> { a.Peer, a.Title, a.Kind }).ToList(),
                ["award_detail"] = detail, ["records"] = new[] { rec.Outs, rec.Hits },
            };
        });

        [Test]
        public void Spread() => Golden.Run("paintball_rules", "spread", item =>
        {
            var c = new PbClient { Me = 1, Multiplayer = item.In.Bool("mp"), LocalButtons = item.In.Int("buttons") };
            if (item.In.Bool("st"))
                c.St[1] = new PbSt { Fl = item.In.Int("fl"), W = item.In.Int("w") };
            var gIn = item.In.Get("g");
            if (gIn.Has("ads"))
                c.G["ads"] = gIn.Double("ads");
            if (gIn.Has("bloom"))
                c.G["bloom"] = gIn.Double("bloom");
            PbBody? me = null;
            Vector3? snd = null;
            if (item.In.Bool("me"))
            {
                me = new PbBody { Pid = 1, Vel = V(item.In.Get("vel")) };
                if (item.In.Get("snd_v").ValueKind != JsonValueKind.Null)
                    snd = V(item.In.Get("snd_v"));
            }
            return PaintballRules.MySpread(c, me, snd, item.In.Bool("puppet"));
        });
    }
}
