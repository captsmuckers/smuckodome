// games/critter_court/game.gd (pure core) -> port/core/Modes/CritterCourt/CourtRules.cs,
// against golden/critter_court_rules (tools/port_export/critter_court_rules.gd).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.CritterCourt;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.Tests.Modes;
using C = SmuckoDome.Core.Modes.CritterCourt.CourtRules;

namespace SmuckoDome.Core.Tests.Modes.CritterCourt
{
    public class CourtRulesTests
    {
        static double[] V(Vector3 v) => new double[] { v.X, v.Y, v.Z };

        static object Size(CcSize s) => new { hx = s.Hx, hz = s.Hz, gold = s.Gold, pen_r = s.PenR };

        static List<object[]> Fresh(CcPlayer p) => new List<object[]>
        {
            new object[] { "form", p.Form }, new object[] { "kind", p.Kind }, new object[] { "cone", p.Cone }, new object[] { "tube", p.Tube },
            new object[] { "spare", p.Spare }, new object[] { "gold", p.Gold }, new object[] { "reload", p.Reload }, new object[] { "prot", p.Prot },
            new object[] { "beat", p.Beat }, new object[] { "grab_t", p.GrabT }, new object[] { "dive_cd", p.DiveCd }, new object[] { "dive_t", p.DiveT },
            new object[] { "refill", p.Refill }, new object[] { "last_kind", p.LastKind }, new object[] { "in_pen", p.InPen },
            new object[] { "last_shove", p.LastShove }, new object[] { "last_shove_t", p.LastShoveT }, new object[] { "mud_t", p.MudT },
            new object[] { "out_t", p.OutT }, new object[] { "ticket", p.Ticket }, new object[] { "launch_t", p.LaunchT },
            new object[] { "land_t", p.LandT }, new object[] { "flying", p.Flying }, new object[] { "root_t", p.RootT },
            new object[] { "dizzy_t", p.DizzyT }, new object[] { "charge_t", p.ChargeT }, new object[] { "charge_dir", V(p.ChargeDir) },
            new object[] { "charge_v", p.ChargeV }, new object[] { "charge_k", p.ChargeK }, new object[] { "wind", p.Wind },
            new object[] { "dash_t", p.DashT }, new object[] { "dash_dir", V(p.DashDir) }, new object[] { "shell", p.Shell },
            new object[] { "shell_t", p.ShellT }, new object[] { "atk_cd", p.AtkCd }, new object[] { "flaps", p.Flaps },
            new object[] { "hover", p.Hover }, new object[] { "cling", p.Cling }, new object[] { "flop", p.Flop }, new object[] { "peck_n", p.PeckN },
            new object[] { "peck_t", p.PeckT }, new object[] { "denied_t", p.DeniedT }, new object[] { "yank_by", p.YankBy },
            new object[] { "slime_t", p.SlimeT }, new object[] { "ball", p.Ball! }, new object[] { "ball_t", p.BallT },
        };

        [Test]
        public void Consts() => Golden.Run("critter_court_rules", "consts", item => new Dictionary<string, object>
        {
            ["sizes"] = C.Sizes.Select(Size).ToList(), ["edge_z"] = C.EdgeZ, ["r_speed"] = C.RSpeed, ["r_g"] = C.RG, ["r_life"] = C.RLife,
            ["r_rad"] = C.RRad, ["elev_bias"] = C.ElevBias, ["assist_deg"] = C.AssistDeg, ["assist_range"] = C.AssistRange, ["reload"] = C.Reload,
            ["carry_max"] = C.CarryMax, ["mag"] = C.Mag, ["refill_t"] = C.RefillT, ["start_ammo"] = C.StartAmmo, ["behind_k"] = C.BehindK,
            ["inner"] = C.Inner, ["outer"] = C.Outer, ["splash_v"] = C.SplashV, ["jump_v"] = C.JumpV, ["gold_k"] = C.GoldK, ["gold_x"] = C.GoldX,
            ["catch_win"] = C.CatchWin, ["catch_ang"] = C.CatchAng, ["dive_cd"] = C.DiveCd, ["dive_low"] = C.DiveLow, ["protect"] = C.Protect,
            ["start_prot"] = C.StartProt, ["beat"] = C.Beat, ["pen"] = V(C.Pen), ["pen_y"] = C.PenY, ["mud_r"] = C.MudR,
            ["round_time"] = C.RoundTime, ["ot_t"] = C.OtT, ["shrink_at"] = C.ShrinkAt, ["shrink_every"] = C.ShrinkEvery, ["pen_min"] = C.PenMin,
            ["mud_t"] = C.MudT, ["credit_t"] = C.CreditT, ["deny_t"] = C.DenyT, ["tube_t"] = C.TubeT, ["fly_t"] = C.FlyT, ["alone_t"] = C.AloneT,
            ["pete_id"] = C.PeteId, ["pete_shove"] = C.PeteShove, ["bal_r"] = C.BalR, ["stale_t"] = C.StaleT, ["stale_rate"] = C.StaleRate,
            ["out_t"] = C.OutT, ["shove_k"] = C.ShoveK, ["base_speed"] = C.BaseSpeed, ["animal_r"] = C.AnimalR, ["animal_h"] = C.AnimalH,
            ["dash_v"] = C.DashV, ["dash_t"] = C.DashT, ["bee_v"] = C.BeeV, ["hover_t"] = C.HoverT, ["cloud_t"] = C.CloudT, ["cloud_r"] = C.CloudR,
            ["dizzy_t"] = C.DizzyT, ["peck_gap"] = C.PeckGap, ["peck_r"] = C.PeckR, ["peck_v"] = C.PeckV, ["peck_last"] = C.PeckLast,
            ["flap_v"] = C.FlapV, ["flaps"] = C.Flaps, ["charge_t"] = C.ChargeT, ["goat_v"] = C.GoatV, ["shell_max"] = C.ShellMax,
            ["shell_pop"] = C.ShellPop, ["shell_bounce"] = C.ShellBounce, ["slime_t"] = C.SlimeT, ["web_v"] = C.WebV, ["web_range"] = C.WebRange,
            ["web_root"] = C.WebRoot, ["yank_v"] = C.YankV, ["cling_t"] = C.ClingT, ["flop_drop"] = C.FlopDrop, ["pig_shove"] = C.PigShove,
            ["wave_r"] = C.WaveR, ["wave_v"] = C.WaveV, ["ball_r"] = C.BallR, ["ball_mass"] = C.BallMass, ["ball_kick"] = C.BallKick,
            ["ball_back"] = C.BallBack, ["ball_hit_max"] = C.BallHitMax, ["horn_v"] = C.HornV, ["skunk_push"] = C.SkunkPush,
            ["bot_names"] = C.BotNames, ["fresh"] = Fresh(new CcPlayer()),
        });

        [Test]
        public void Geom() => Golden.Run("critter_court_rules", "geom", item =>
        {
            switch (item.In.Str("kind"))
            {
                case "size":
                    return (object)new { size = Size(C.SizeOf(item.In.Int("i"))), cz = C.CourtCz(item.In.Int("i")) };
                case "side":
                {
                    int t = item.In.Int("t");
                    return new { side = C.Side(t), tube = V(C.TubePoint(t)), home = V(C.HomeDir(t)) };
                }
                case "size_for":
                    return new { i = C.SizeFor(item.In.Int("n")) };
                case "goal":
                    return new { goal = C.TeamGoal(item.In.Str("lab")) };
                case "lob":
                {
                    var lob = C.LobDir(ModeJson.Vec(item.In.Get("to")));
                    return new { hdist = C.HDist(ModeJson.Vec(item.In.Get("a")), ModeJson.Vec(item.In.Get("b"))), lob = lob == null ? null : V(lob.Value) };
                }
                default:
                {
                    var cands = item.In.List("cands").Select(c => (ModeJson.Vec(c[0]), c[1].GetInt32())).ToList();
                    return new { dir = V(C.AimDir(ModeJson.Vec(item.In.Get("origin")), ModeJson.Vec(item.In.Get("aim")), item.In.Int("team"), cands)) };
                }
            }
        }, Tol.Exact);

        [Test]
        public void Pack() => Golden.Run("critter_court_rules", "pack", item =>
        {
            var a = item.In.List("a");
            var p = new CcPack(a[0].GetInt32(), a[1].GetInt32(), a[2].GetBoolean(), a[3].GetBoolean(), a[4].GetInt32(), a[5].GetInt32(),
                a[6].GetBoolean(), a[7].GetBoolean(), a[8].GetInt32(), a[9].GetBoolean(), a[10].GetBoolean(), a[11].GetInt32(),
                a[12].GetBoolean(), a[13].GetBoolean(), a[14].GetInt32());
            long v = C.Pack(p);
            var b = C.Unpack(v);
            return new
            {
                v,
                back = new object[] { b.Form, b.Kind, b.Cone, b.Ticket, b.Tube, b.Spare, b.Reloading, b.Protected, b.Gold, b.Beat, b.InPen,
                    b.Act, b.Mud, b.Launch, b.RefillQ },
                q = C.RefillQ(item.In.Double("refill")),
            };
        });

        [Test]
        public void Pen() => Golden.Run("critter_court_rules", "pen", item =>
        {
            var s = new CcState { Lab = item.In.Str("lab"), SizeI = item.In.Int("size_i"), PenT = item.In.Double("pen_t") };
            return new { r = C.PenR(s), warn = C.PenWarn(s) };
        });

        [Test]
        public void Rockets() => Golden.Run("critter_court_rules", "rockets", item =>
        {
            var st0 = item.In.List("st");
            var st = new CcPlayer { Tube = st0[0].GetInt32(), Spare = st0[1].GetInt32(), Reload = st0[2].GetDouble() };
            var seq = new List<object>();
            for (int j = 0; j < 6; j++)
            {
                bool r = C.GiveRocket(st);
                seq.Add(new object[] { r, st.Tube, st.Spare });
            }
            return new { seq };
        });

        [Test]
        public void Teams() => Golden.Run("critter_court_rules", "teams", item =>
        {
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            var r = new CcRoster();
            var s = new CcState { SizeI = item.In.Int("size_i"), Turned = item.In.IntList("turned").ToArray(),
                LastHumanCalled = item.In.List("called").Select(x => x.GetBoolean()).ToArray() };
            foreach (var row in item.In.List("roster"))
            {
                int pid = row[0].GetInt32();
                int team = row[1].GetInt32();
                bool body = row[2].GetBoolean();
                if (body)
                    r.Bodies[pid] = new CcBody { Pid = pid, PName = "Kid" + (pid - 30) };
                if (team >= 0)
                    r.Teams[pid] = team;
            }
            // (the export set "form" on the bodies, and on half the others, in roster order)
            foreach (var row in item.In.List("roster"))
                if (row[4].GetBoolean())
                    C.Ensure(s, row[0].GetInt32()).Form = row[3].GetInt32();
            var spawns = item.In.List("spawns").Select(x => V(C.RoundSpawn(s, r, x[0].GetInt32(), x[1].GetInt32(), g))).ToList();
            var hum = new[] { C.HumansOf(s, r, 0), C.HumansOf(s, r, 1) };
            var tw = C.TimeoutWinners(s, r);
            var ev = new CcEvents();
            C.CheckWin(s, r, ev);
            var calls = new List<object>();
            foreach (var e in ev.Ends)
                calls.Add(new object[] { "end", e });
            foreach (var x in ev.Said)
                calls.Add(new object[] { "say", x.Text, x.Big });
            return new
            {
                spawns,
                humans = hum,
                timeout = tw,
                calls,
                called = s.LastHumanCalled.ToArray(),
                teams = r.Teams.Select(kv => new object[] { kv.Key, kv.Value }).ToList(),
                ps = s.Ps.Keys(),
            };
        });
    }
}
