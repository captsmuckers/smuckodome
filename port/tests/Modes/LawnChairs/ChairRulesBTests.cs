// Card 101: games/lawn_chairs/game.gd pure parts, part B (the stop machine, seats, knock-outs, chairs, overtime) ->
// port/core/Modes/LawnChairs/ChairRules.cs, against golden/lawn_chairs sessions.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.LawnChairs;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes.LawnChairs
{
    public class ChairRulesBTests
    {
        static List<object[]> P<T>(GdDict<int, T> d) => d.Select(kv => new object[] { kv.Key, kv.Value! }).ToList();

        static List<object> Calls(LcState s)
        {
            var o = new List<object>();
            foreach (var c in s.Log)
            {
                switch (c.Kind)
                {
                    case "radio": o.Add(new object[] { "radio", c.A }); break;
                    case "say": o.Add(new object[] { "say", c.Text, c.Big }); break;
                    case "spawn": o.Add(new object[] { "spawn", c.A, c.Text, ModeJson.V3(c.V), ModeJson.V3(c.V2) }); break;
                    case "despawn": o.Add(new object[] { "despawn", c.A }); break;
                    case "imp": o.Add(new object[] { "imp", c.A, ModeJson.V3(c.V) }); break;
                    case "end": o.Add(new object[] { "end", c.W! }); break;
                    default: o.Add(new object[] { "?" + c.Kind }); break;
                }
            }
            s.Log.Clear();
            return o;
        }

        static object State(LcState s, LcRoster r) => new
        {
            stage = s.Stage,
            stage_t = s.StageT,
            stop_i = s.StopI,
            fakes = s.Fakes,
            next_fake = s.NextFake,
            pending = s.PendingWin?.ToList(),
            reveal = s.RevealText,
            alive = s.Alive.ToList(),
            small = s.SmallMode,
            at_stop = s.ChairsAtStop,
            chairs = s.Chairs.Where(c => c.Alive).Select(c => new object[] { c.Eid, ModeJson.V3(c.Pos), ModeJson.V3(c.BZ), c.State, ModeJson.V3(c.Vel) }).ToList(),
            seats = s.SeatOf.Select(kv => new object[] { kv.Key, kv.Value.Alive ? kv.Value.Eid : 0 }).ToList(),
            sitter = P(s.SitterOf),
            sep = s.Sep.Select(sp => new object[] { sp.Pid, sp.Chair.Alive ? sp.Chair.Eid : 0 }).ToList(),
            outs = s.OutsLog.ToList(),
            sit_time = P(s.SitTime),
            nobody = s.Nobody,
            drag = s.DragReplays,
            spared = s.Spared,
            lobs = s.Lobs,
            lob_cd = s.LobCd,
            dog = new object[] { s.Dog != 0, s.DogState, s.DogT, s.DogPlan.ToList(), s.DogRuns },
            seated_total = P(s.SeatedTotal),
            steals = P(s.Steals),
            heckle = P(s.HeckleSteals),
            first_out = P(s.FirstOut),
            points = P(s.RoundPoints),
            music_id = s.MusicId,
            now = s.Now,
            ot = s.OtRounds,
            center = ChairRules.HudCenter(s, "play"),
            bodies = r.Bodies.Select(kv => new object[] { kv.Key, ModeJson.V3(kv.Value.Pos), ModeJson.V3(kv.Value.Vel), kv.Value.Eliminated }).ToList(),
        };

        [Test]
        public void Sessions() => Golden.Run("lawn_chairs", "sessions", item =>
        {
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            var r = new LcRoster();
            foreach (var row in item.In.List("rows"))
            {
                int pid = row[0].GetInt32();
                int kind = row[1].GetInt32();
                string nm = row[2].GetString()!;
                r.Everyone.Add(pid);
                r.Bodies[pid] = new LcBody { Pid = pid, PName = kind == 1 ? nm : "", Mass = 70.0 };
                if (kind == 0)
                {
                    r.Names[pid] = nm;
                    r.NetPlayers.Add(pid);
                }
            }
            for (int k = 0; k < item.In.Int("extra"); k++)
                r.NetPlayers.Add(200 + k);
            var s = new LcState { RoundN = item.In.Int("round") };
            int next = 7000;
            System.Func<int> spawn = () => next++;
            System.Action<int, double> addPoints = (pid, n) => s.RoundPoints[pid] = s.RoundPoints.Get(pid, 0.0) + n;
            ChairRules.SetupRound(s, r, s.RoundN, g, spawn);
            var steps = new List<object> { new { calls = Calls(s), state = State(s, r) } };
            var ops = item.In.List("ops");
            for (int k = 0; k < ops.Count; k++)
            {
                var op = ops[k];
                double dt = op.Double("dt");
                if (op.Has("sit"))
                {
                    var si = op.Get("sit");
                    ChairRules.Seat(s, r.Bodies[si[0].GetInt32()], s.Chairs.First(c => c.Eid == si[1].GetInt32()));
                }
                else if (op.Has("unseat"))
                {
                    var u = op.Get("unseat");
                    ChairRules.Unseat(s, r, u[0].GetInt32(), u[1].GetInt32(), u[2].GetBoolean());
                }
                else if (op.Has("lost"))
                    s.Chairs.First(c => c.Eid == op.Int("lost")).Alive = false;
                else if (op.Has("ot"))
                {
                    s.Overtime = true;
                    ChairRules.OvertimeBegin(s, r, op.IntList("ot"), g, spawn);
                }
                foreach (var mv in op.Get("moves").EnumerateArray())
                {
                    var c = s.Chairs.First(x => x.Eid == mv[0].GetInt32());
                    c.Pos = ModeJson.Vec(mv[1]);
                    c.BX = ModeJson.Vec(mv[2][0]);
                    c.BY = ModeJson.Vec(mv[2][1]);
                    c.BZ = ModeJson.Vec(mv[2][2]);
                }
                s.Now += dt;
                if (s.Stage == "pre")
                    ChairRules.BeginRound(s, r, g, spawn);
                if (s.Stage != "done")
                    ChairRules.Prune(s, r);
                if (s.Stage != "done")
                    ChairRules.StageTick(s, r, dt, addPoints, g, spawn);
                var calls = Calls(s);
                int keys = op.EnumerateObject().Count();
                if (k % 8 == 0 || calls.Count > 0 || keys > 2)
                    steps.Add(new { calls, state = State(s, r) });
                else
                    steps.Add(new { calls });
            }
            return new { steps, timeout = ChairRules.TimeoutWinners(s, r) };
        }, Tol.Exact);
    }
}
