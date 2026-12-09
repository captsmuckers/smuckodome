// Card 81: games/driveway_hockey/game.gd pure parts, part B (the round: setup_round state, round_tick, player ticks,
// shots, goals, face-offs, can resets) -> port/core/Modes/DrivewayHockey/HockeyRules.cs, against
// golden/driveway_hockey sessions (tools/port_export/driveway_hockey.gd runs the real functions).
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Modes.DrivewayHockey;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes.DrivewayHockey
{
    public class HockeyRulesBTests
    {
        static object Snap(HkState s, HkRoster r, double roundLeft) => new
        {
            goals = s.Goals.ToList(),
            total = s.TotalGoals.ToList(),
            clock = s.Clock,
            pause = s.Pause,
            freeze = s.FreezeT,
            ot = s.Ot,
            round_left = roundLeft,
            prev_b = HockeyRulesATests.Pairs(s.PrevB),
            shot_cd = HockeyRulesATests.Pairs(s.ShotCd),
            last_touch = s.LastTouch,
            shot_v = ModeJson.V3(s.ShotV),
            idle = s.IdleT,
            oob = HockeyRulesATests.Pairs(s.Oob),
            car_state = s.CarState,
            car_t = s.CarT,
            car_dir = s.CarDir,
            car_z = s.HasCar ? s.CarZ : 0.0,
            car_cd = HockeyRulesATests.Pairs(s.CarHitCd),
            crossings = s.Crossings,
            goals_by = HockeyRulesATests.Pairs(s.GoalsBy),
            own_goals = HockeyRulesATests.Pairs(s.OwnGoals),
            shots = HockeyRulesATests.Pairs(s.Shots),
            car_hits = HockeyRulesATests.Pairs(s.CarHits),
            puck = new[] { ModeJson.V3(s.Puck.Pos), ModeJson.V3(s.Puck.Vel), ModeJson.V3(s.Puck.AngVel) },
            bodies = r.Bodies.Select(kv => new object[] { kv.Key, ModeJson.V3(kv.Value.Vel), ModeJson.V3(kv.Value.Facing) }).ToList(),
        };

        [Test]
        public void Sessions() => Golden.Run("driveway_hockey", "sessions", item =>
        {
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            var r = new HkRoster();
            foreach (var row in item.In.List("roster"))
            {
                int pid = row[0].GetInt32();
                string nm = row[3].GetString()!;
                r.Teams[pid] = row[1].GetInt32();
                r.Bodies[pid] = new HkBody { Pid = pid, PName = row[2].GetInt32() == 1 ? nm : "", Pos = ModeJson.Vec(row[4]) };
                if (row[2].GetInt32() == 0)
                    r.Names[pid] = nm;
            }
            var s = new HkState { CarDir = item.In.Double("car_dir"), HasCar = item.In.Bool("had_car") };
            if (s.HasCar)
                s.CarZ = 3.0f;
            HockeyRules.SetupRound(s, g);
            double roundLeft = 0.0;
            var steps = new List<object> { new { calls = HockeyRulesATests.Calls(s), state = Snap(s, r, roundLeft) } };
            foreach (var op in item.In.List("ops"))
            {
                var buttons = new Dictionary<int, int>();
                foreach (var b in op.Get("bodies").EnumerateArray())
                {
                    int pid = b[0].GetInt32();
                    var p = r.Bodies[pid];
                    p.Pos = ModeJson.Vec(b[1]);
                    p.AimFlat = ModeJson.Vec(b[2]);
                    p.Facing = ModeJson.Vec(b[3]);
                    p.Vel = ModeJson.Vec(b[4]);
                    buttons[pid] = b[5].GetInt32();
                    int flags = b[6].GetInt32();
                    p.Benched = (flags & 1) != 0;
                    p.InVehicle = (flags & 2) != 0;
                    p.Knocked = (flags & 4) != 0 ? 1.0 : 0.0;
                    p.Eliminated = (flags & 8) != 0;
                    p.Frozen = (flags & 16) != 0;
                    p.Grabbing = b[7].GetBoolean();
                }
                var puck = op.Get("puck");
                s.Puck.Pos = ModeJson.Vec(puck[0]);
                s.Puck.Vel = ModeJson.Vec(puck[1]);
                roundLeft = op.Double("round_left");
                HockeyRules.RoundTick(s, r, op.Double("dt"), op.Str("phase"), ref roundLeft,
                    pid => buttons.TryGetValue(pid, out var bb) ? bb : 0, g);
                steps.Add(new { calls = HockeyRulesATests.Calls(s), state = Snap(s, r, roundLeft) });
            }
            return new { steps };
        }, Tol.Exact);
    }
}
