// Card 89: games/driveway_avalanche/game.gd pure parts, part B (the IT's buttons, round_tick, junk hits, bowling
// over, slides, tags, end_round) -> port/core/Modes/DrivewayAvalanche/AvalancheRules.cs, against golden/driveway_avalanche
// sessions (tools/port_export/driveway_avalanche.gd runs the real functions).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.DrivewayAvalanche;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes.DrivewayAvalanche
{
    public class AvalancheRulesBTests
    {
        static List<object[]> P<T>(GdDict<int, T> d) => d.Select(kv => new object[] { kv.Key, kv.Value! }).ToList();

        static object State(DaState s, DaRoster r) => new
        {
            st = s.St.Select(kv => new object?[] { kv.Key, kv.Value.Sel, kv.Value.Cd.Select(c => new object[] { c.Key, c.Value }).ToList(),
                kv.Value.Shove, kv.Value.Prev, kv.Value.Pressed, kv.Value.RawB, kv.Value.RawA != null ? ModeJson.V3(kv.Value.RawA.Value) : null }).ToList(),
            junk = s.Junk.Select(id => s.Things.TryGetValue(id, out var o)
                ? new object?[] { id, P(o.Hits), o.Caught } : new object?[] { id, null, null }).ToList(),
            imm = P(s.Imm),
            slide = P(s.Slide),
            prev_b = P(s.PrevB),
            bowled = P(s.Bowled),
            strikes = P(s.Strikes),
            got_bowled = P(s.GotBowled),
            fridged = P(s.Fridged),
            tags = P(s.Tags),
            catches = P(s.Catches),
            shoves = P(s.Shoves),
            rolls = s.TotRolls,
            hits = s.TotHits,
            side_wins = s.SideWins.ToList(),
            phase = s.Phase,
            bodies = r.Bodies.Select(kv => new object[] { kv.Key, ModeJson.V3(kv.Value.Pos), ModeJson.V3(kv.Value.Vel), ModeJson.V3(kv.Value.AngVel),
                kv.Value.SlapCd, kv.Value.SlapAnim, ModeJson.V3(kv.Value.Facing) }).ToList(),
        };

        [Test]
        public void Sessions() => Golden.Run("driveway_avalanche", "sessions", item =>
        {
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            var r = new DaRoster { Its = item.In.IntList("its") };
            foreach (var row in item.In.List("rows"))
            {
                int pid = row[0].GetInt32();
                int kind = row[1].GetInt32();
                string nm = row[2].GetString()!;
                r.Everyone.Add(pid);
                r.Bodies[pid] = new DaBody { Pid = pid, PName = kind == 1 ? nm : "", Mass = 70.0 };
                if (kind == 0)
                    r.Names[pid] = nm;
                if (row[3].GetBoolean())
                    r.Benched.Add(pid);
            }
            var s = new DaState();
            AvalancheRules.SetupIts(s, r);
            int next = 1000;
            var steps = new List<object>();
            var ops = item.In.List("ops");
            for (int k = 0; k < ops.Count; k++)
            {
                var op = ops[k];
                var fresh = new Dictionary<int, (int, Vector3?)>();
                var buttons = new Dictionary<int, int>();
                var aims = new Dictionary<int, Vector3>();
                foreach (var pl in op.Get("players").EnumerateArray())
                {
                    var p = r.Bodies[pl[0].GetInt32()];
                    p.Pos = ModeJson.Vec(pl[1]);
                    p.Vel = ModeJson.Vec(pl[2]);
                    p.Knocked = pl[3].GetDouble();
                    p.Aim = ModeJson.Vec(pl[4]);
                    if (pl[5].GetBoolean())
                    {
                        Vector3? a = pl[7].ValueKind == JsonValueKind.Null ? (Vector3?)null : ModeJson.Vec(pl[7]);
                        fresh[p.Pid] = (pl[6].GetInt32(), a);
                        buttons[p.Pid] = pl[6].GetInt32();
                    }
                    if (pl[8].ValueKind != JsonValueKind.Null)
                        aims[p.Pid] = ModeJson.Vec(pl[8]);
                }
                foreach (var jk in op.Get("junk").EnumerateArray())
                {
                    var o = s.Things[jk[0].GetInt32()];
                    o.Pos = ModeJson.Vec(jk[1]);
                    o.Vel = ModeJson.Vec(jk[2]);
                    o.AxisX = ModeJson.Vec(jk[3]);
                    o.Dead = jk[4].GetBoolean();
                    o.Grabbers = jk[5].GetInt32();
                    if (jk[6].GetInt32() != 0)
                        r.Bodies[jk[6].GetInt32()].GrabJunk = o.Eid;
                }
                AvalancheRules.ItInputs(s, r, pid => fresh.TryGetValue(pid, out var f) ? f : ((int, Vector3?)?)null);
                AvalancheRules.RoundTick(s, r, op.Double("dt"), pid => buttons.TryGetValue(pid, out var b) ? b : 0,
                    (p, a) => aims.TryGetValue(p.Pid, out var at) ? at : new Vector3(0, 0, 14), g, () => next++);
                foreach (var kv in r.Bodies)
                    kv.Value.GrabJunk = 0;
                var calls = Calls(s);
                bool big = calls.Any(c => { var k0 = (string)((object[])c)[0]; return k0 != "force" && k0 != "sound"; });
                if (k % 10 == 0 || big)
                    steps.Add(new { calls, state = State(s, r) });
                else
                    steps.Add(new { calls });
            }
            return new { steps };
        }, Tol.Exact);

        static List<object> Calls(DaState s) => AvalancheRulesATests.Calls(s);
    }
}
