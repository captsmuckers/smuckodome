// Card 80: games/driveway_hockey/game.gd pure parts, part A (spawns, teams, goal assist, pass target, HUD lines, bots,
// Gary's car) -> port/core/Modes/DrivewayHockey/HockeyRules.cs, against golden/driveway_hockey
// (tools/port_export/driveway_hockey.gd runs the real functions).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.DrivewayHockey;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes.DrivewayHockey
{
    public class HockeyRulesATests
    {
        internal static object Calls(HkState s)
        {
            var o = new List<object>();
            foreach (var c in s.Calls)
            {
                switch (c.Kind)
                {
                    case "respawn": o.Add(new object[] { "respawn", c.Pid, ModeJson.V3(c.V) }); break;
                    case "reset": o.Add(new object[] { "reset", c.Prop, ModeJson.V3(c.V) }); break;
                    case "force": o.Add(new object[] { "force", c.Prop, ModeJson.V3(c.V) }); break;
                    case "knock": o.Add(new object[] { "knock", c.Pid, c.X }); break;
                    case "say": o.Add(new object[] { "say", c.Text, c.Big }); break;
                    case "end": o.Add(new object[] { "end", c.Winners! }); break;
                    default: o.Add(new object[] { "?" + c.Kind }); break;
                }
            }
            s.Calls.Clear();
            return o;
        }

        internal static List<object[]> Pairs<T>(GdDict<int, T> d) => d.Select(kv => new object[] { kv.Key, kv.Value! }).ToList();

        static HkRoster Rows(JsonElement rows)
        {
            var r = new HkRoster();
            foreach (var row in rows.EnumerateArray())
            {
                int pid = row[0].GetInt32();
                r.Teams[pid] = row[1].GetInt32();
                r.Bodies[pid] = new HkBody { Pid = pid, Pos = ModeJson.Vec(row[2]) };
            }
            return r;
        }

        [Test]
        public void Consts() => Golden.Run("driveway_hockey", "consts", item => new
        {
            win_goals = HockeyRules.WinGoals, round_t = HockeyRules.RoundT, ot_t = HockeyRules.OtT,
            goal_pause = HockeyRules.GoalPause, shot_r = HockeyRules.ShotR, shot_back_r = HockeyRules.ShotBackR,
            shot_v = HockeyRules.ShotV, shot_lift = HockeyRules.ShotLift, shot_cd = HockeyRules.ShotCd,
            assist_goal = HockeyRules.AssistGoal, assist_range = HockeyRules.AssistRange,
            assist_pass_deg = HockeyRules.AssistPassDeg, faceoff_freeze = HockeyRules.FaceoffFreeze,
            max_players = HockeyRules.MaxPlayers, pass_v = HockeyRules.PassV, drib_r = HockeyRules.DribR,
            drib_k = HockeyRules.DribK, drib_d = HockeyRules.DribD, bin_z = HockeyRules.BinZ, bin_w = HockeyRules.BinW,
            bin_x = HockeyRules.BinX, car_v = HockeyRules.CarV, car_every = ModeJson.V2(HockeyRules.CarEvery),
            car_first = HockeyRules.CarFirst, car_warn = HockeyRules.CarWarn, oil_r = HockeyRules.OilR,
            can_idle_t = HockeyRules.CanIdleT, hx = HockeyRules.HX, hz = HockeyRules.HZ, gw = HockeyRules.GW,
            gh = HockeyRules.GH, gd = HockeyRules.GD, lane_w = HockeyRules.LaneW, car_park = HockeyRules.CarPark,
            car_body = ModeJson.V3(HockeyRules.CarBody), can_r = HockeyRules.CanR, can_h = HockeyRules.CanH,
            can_name = HockeyRules.CanName, bot_names = HockeyRules.BotNames, round_time = HockeyRules.RoundTime,
        });

        [Test]
        public void Spawn() => Golden.Run("driveway_hockey", "spawn", item =>
        {
            var r = new HkRoster();
            var rows = item.In.List("rows");
            foreach (var row in rows)
            {
                int pid = row[0].GetInt32();
                r.Teams[pid] = row[1].GetInt32();
                if (row[2].GetBoolean())
                    r.Bodies[pid] = new HkBody { Pid = pid };
            }
            var froms = item.In.List("froms");
            var spots = new List<object>();
            for (int i = 0; i < rows.Count; i++)
                spots.Add(new
                {
                    pid = rows[i][0].GetInt32(),
                    spawn = ModeJson.V3(HockeyRules.RoundSpawn(r, rows[i][0].GetInt32())),
                    home = ModeJson.V3(HockeyRules.HomeDir(rows[i][1].GetInt32(), ModeJson.Vec(froms[i]))),
                });
            return new
            {
                spots,
                side = new[] { HockeyRules.Side(0), HockeyRules.Side(1) },
                bench = ModeJson.V3(HockeyRules.BenchSpot()),
                bin_home = new[] { ModeJson.V3(HockeyRules.BinHome(0)), ModeJson.V3(HockeyRules.BinHome(1)) },
            };
        }, Tol.Float32);

        [Test]
        public void Assist() => Golden.Run("driveway_hockey", "assist", item => new
        {
            dir = ModeJson.V3(HockeyRules.GoalAssist(item.In.Int("t"), ModeJson.Vec(item.In.Get("from")), ModeJson.Vec(item.In.Get("dir")))),
        }, Tol.Float32);

        [Test]
        public void Pass() => Golden.Run("driveway_hockey", "pass", item =>
        {
            var r = Rows(item.In.Get("rows"));
            var best = HockeyRules.PassTarget(r, r.Bodies[20], ModeJson.Vec(item.In.Get("dir")));
            return new { mate = best != null ? best.Pid : 0 };
        });

        [Test]
        public void Team() => Golden.Run("driveway_hockey", "team", item =>
        {
            var r = new HkRoster();
            foreach (var row in item.In.List("rows"))
            {
                int pid = row[0].GetInt32();
                r.Teams[pid] = row[1].GetInt32();
                if (row[2].GetBoolean())
                    r.MyBots.Add(pid);
                if (row[3].GetBoolean())
                    r.Bodies[pid] = new HkBody { Pid = pid };
            }
            if (item.In.Int("plan") >= 0)
                r.TeamPlan[77] = item.In.Int("plan");
            if (item.In.Int("already") >= 0)
                r.Teams[77] = item.In.Int("already");
            return new { team = HockeyRules.SpawnTeam(r, 77, item.In.Bool("peer")) };
        });

        [Test]
        public void Hud() => Golden.Run("driveway_hockey", "hud", item =>
        {
            var g = item.In.IntList("goals");
            var s = new HkState { Goals = new[] { g[0], g[1] }, Ot = item.In.Bool("ot") };
            var lines = item.In.StrList("lines");
            var tw = item.In.LongList("team_wins");
            HockeyRules.HudLines(lines, new[] { tw[0], tw[1] });
            return new { round_lines = HockeyRules.RoundLines(s), hud_lines = lines };
        });

        [Test]
        public void Bots() => Golden.Run("driveway_hockey", "bots", item =>
        {
            var r = Rows(item.In.Get("rows"));
            var s = new HkState
            {
                CarState = item.In.Str("car_state"),
                HasCar = item.In.Bool("has_car"),
                CarZ = item.In.Float("car_z"),
            };
            s.Puck.Pos = ModeJson.Vec(item.In.Get("puck"));
            var f = HockeyRules.BotInput(s, r, item.In.Int("pid"), item.In.Double("t"), item.In.Bool("has_puck"));
            return new { m = ModeJson.V2(f.Move), a = ModeJson.V3(f.Aim), b = (int)f.Held };
        }, Tol.Float32);

        [Test]
        public void Car() => Golden.Run("driveway_hockey", "car", item =>
        {
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            var r = new HkRoster();
            int j = 0;
            foreach (var row in item.In.List("rows"))
            {
                int pid = row[0].GetInt32();
                r.Teams[pid] = j++ % 2;
                r.Bodies[pid] = new HkBody { Pid = pid, PName = row[1].GetString()! };
            }
            var s = new HkState { CarDir = item.In.Double("dir"), HasCar = true, CarT = item.In.Double("car_t") };
            s.CarState = s.CarDir < 0.0 ? "park_n" : "park_s";
            s.CarZ = (float)(s.CarState == "park_n" ? HockeyRules.CarPark : -HockeyRules.CarPark);
            var steps = new List<object>();
            var bodies = r.Players();
            foreach (var op in item.In.List("ops"))
            {
                double dt = op[0].GetDouble();
                int k = 0;
                foreach (var pos in op[1].EnumerateArray())
                {
                    bodies[k].Pos = ModeJson.Vec(pos);
                    bodies[k].Vel = Vector3.Zero;
                    k++;
                }
                s.Clock += dt;
                HockeyRules.CarTick(s, r, dt, g);
                steps.Add(new object[] { s.CarState, s.CarT, s.CarDir, s.CarZ, s.Crossings, Pairs(s.CarHitCd), Pairs(s.CarHits),
                    bodies.Select(b => ModeJson.V3(b.Vel)).ToList(), Calls(s) });
            }
            return new { steps };
        }, Tol.Exact);
    }
}
