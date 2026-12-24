// Card 91: games/yard_sale/game.gd pure parts, part B (setup_round, round_tick: snatches, drag, banking, steals,
// bounds, the twists, Barb, restocks, overtime; timeout_winners, overtime_pick) -> port/core/Modes/YardSale/YardRules.cs,
// against golden/yard_sale sessions (tools/port_export/yard_sale.gd runs the real functions).
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.YardSale;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes.YardSale
{
    public class YardRulesBTests
    {
        static List<object[]> P<T>(GdDict<int, T> d) => d.Select(kv => new object[] { kv.Key, kv.Value! }).ToList();

        static List<object> Calls(YsState s)
        {
            var o = new List<object>();
            foreach (var c in s.Log)
            {
                switch (c.Kind)
                {
                    case "spawn": o.Add(new object[] { "spawn", c.A, c.Text, c.Name, (long)c.X, ModeJson.V3(c.V) }); break;
                    case "blanket": o.Add(new object[] { "blanket", c.A, ModeJson.V3(c.V) }); break;
                    case "barb": o.Add(new object[] { "barb", c.A, ModeJson.V3(c.V) }); break;
                    case "despawn": o.Add(new object[] { "despawn", c.A }); break;
                    case "release": o.Add(new object[] { "release", c.A }); break;
                    case "grab": o.Add(new object[] { "grab", c.A, c.B }); break;
                    case "force": o.Add(new object[] { "force", c.A, ModeJson.V3(c.V) }); break;
                    case "barb_force": o.Add(new object[] { "barb_force", ModeJson.V3(c.V) }); break;
                    case "respawn": o.Add(new object[] { "respawn", c.A, ModeJson.V3(c.V) }); break;
                    case "sfx": o.Add(new object[] { "sfx", c.Text, c.X }); break;
                    case "say": o.Add(new object[] { "say", c.Text, c.Big }); break;
                    case "end": o.Add(new object[] { "end", c.W! }); break;
                    default: o.Add(new object[] { "?" + c.Kind }); break;
                }
            }
            s.Log.Clear();
            return o;
        }

        static object State(YsState s, YsRoster r) => new
        {
            items = s.Items.Select(it => new object[] { it.Eid, it.Value, it.Name, it.Bank, it.RaidedFrom, it.SnatchUntil, it.NoGrab,
                ModeJson.V3(it.Vel) }).ToList(),
            blankets = s.Blankets.Keys(),
            stash = P(s.Stash),
            points = P(s.RoundPoints),
            clock = s.Clock,
            restock_t = s.RestockT,
            ev_done = s.EvDone.Keys(),
            half = s.HalfKind,
            rain_t = s.RainT,
            rain_warn = s.RainWarn,
            rain_fx = s.RainFx,
            barb = s.Barb != null ? new object[] { s.Barb.Eid, ModeJson.V3(s.Barb.AngVel), s.Barb.State } : null,
            barb_tgt = s.BarbTgt,
            barb_buy = s.BarbBuy,
            barb_rest = s.BarbRest,
            barb_state = s.BarbState,
            barb_last = ModeJson.V3(s.BarbLast),
            barb_moved = s.BarbMoved,
            barb_skip = s.BarbSkip,
            stolen = P(s.Stolen),
            snatches = P(s.Snatches),
            bought = s.BarbBought,
            halved = s.Halved,
            soaked = s.Soaked,
            rains = s.Rains,
            ot_rounds = s.OtRounds,
            grab = r.Bodies.Select(kv => new object[] { kv.Key, kv.Value.Grab, kv.Value.GrabLock }).ToList(),
            lines = YardRules.RoundLines(s, r, "play"),
        };

        [Test]
        public void Sessions() => Golden.Run("yard_sale", "sessions", item =>
        {
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            var r = new YsRoster();
            foreach (var row in item.In.List("rows"))
            {
                int pid = row[0].GetInt32();
                int kind = row[1].GetInt32();
                string nm = row[2].GetString()!;
                r.Everyone.Add(pid);
                r.Bodies[pid] = new YsBody { Pid = pid, PName = kind == 1 ? nm : "", Mass = 70.0, Pos = new System.Numerics.Vector3(0, 1, 0) };
                if (kind == 0)
                    r.Names[pid] = nm;
            }
            int next = 2000;
            System.Func<int> spawn = () => next++;
            var s = new YsState();
            bool overtime = false;
            YardRules.SetupRound(s, r, item.In.Double("round_time"), g, spawn);
            var steps = new List<object> { new { calls = Calls(s), state = State(s, r) } };
            var ops = item.In.List("ops");
            for (int k = 0; k < ops.Count; k++)
            {
                var op = ops[k];
                if (op.Has("ot"))
                {
                    overtime = true;
                    s.OtTied = op.IntList("ot");
                    YardRules.OvertimeBegin(s, r, g, spawn);
                }
                foreach (var e in op.Get("items").EnumerateArray())
                {
                    var it = s.Items.First(x => x.Eid == e[0].GetInt32());
                    it.Pos = ModeJson.Vec(e[1]);
                    it.Vel = ModeJson.Vec(e[2]);
                    it.Health = e[3].GetDouble();
                    it.Dead = e[4].GetBoolean();
                }
                foreach (var pl in op.Get("players").EnumerateArray())
                {
                    var p = r.Bodies[pl[0].GetInt32()];
                    p.Pos = ModeJson.Vec(pl[1]);
                    p.Vel = ModeJson.Vec(pl[2]);
                    p.Knocked = pl[3].GetDouble();
                    p.Grab = pl[4].GetInt32();
                    p.GrabTime = pl[5].GetDouble();
                }
                if (op.Has("barb"))
                {
                    var b = op.Get("barb");
                    s.Barb!.Pos = ModeJson.Vec(b[0]);
                    s.Barb.Vel = ModeJson.Vec(b[1]);
                    s.Barb.Yaw = b[2].GetDouble();
                    s.Barb.Grabbers = b[3].GetInt32();
                }
                YardRules.CleanupItems(s);
                YardRules.RoundTick(s, r, op.Double("dt"), overtime, g, spawn);
                var calls = Calls(s);
                bool big = calls.Any(c => { var k0 = (string)((object[])c)[0]; return k0 != "force" && k0 != "barb_force" && k0 != "sfx" && k0 != "respawn"; });
                if (k % 15 == 0 || big)
                    steps.Add(new { calls, state = State(s, r) });
                else
                    steps.Add(new { calls });
            }
            var tw = YardRules.TimeoutWinners(s, r);
            var pick = YardRules.OvertimePick(s, r, r.Everyone);
            return new
            {
                steps,
                end = new { timeout = tw, pick, best = P(s.BestHaul), banked = P(s.MatchBanked), total = s.BankedTotal,
                    round_winners = s.RoundWinners, calls = Calls(s) },
            };
        }, Tol.Exact, names: Renamed.Pawn);
    }
}
