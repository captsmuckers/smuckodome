// Card P4-PB-03: scripts/modes/paintball.gd round machine (part B) -> port/core/Paintball/PaintballRules.Round.cs,
// against golden/paintball_rules/rounds.json: 16 seeded matches through the real server_tick at dt 0.1, the
// per-player tick / problems / pickups / sync as logging hooks (tools/port_export/paintball_rules.gd SHIM_ROUND).
// Passes as a stub until P4-PB-03 fills the stubs (it also needs _eliminate, PaintballRules.Players.cs).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Paintball;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;
using static SmuckoDome.Core.Tests.Paintball.PbTestKit;

namespace SmuckoDome.Core.Tests.Paintball
{
    [Category("Stub")]
    public class PaintballRulesBTests
    {
        /// <summary>Passes as "stub" while P4-PB-03 has not filled its file (PbStub).</summary>
        [SetUp]
        public void WhileStub() => PbStub.SkipWhileStub("P4-PB-03", () => PaintballRules.RecordHistory(new PbState()));

        /// <summary>The exporter's SHIMS + SHIM_ROUND: what they log and count.</summary>
        sealed class Hooks : IPbRoundHooks
        {
            readonly PbState _s;
            public int Syncs;
            public readonly GdDict<string, long> PTicks = new GdDict<string, long>();
            public Hooks(PbState s) => _s = s;
            public void FillTeams() => _s.Log.Add(new PbCall("fill_teams"));
            public void RespawnHedges() => _s.Log.Add(new PbCall("hedges"));
            public void StopProblems()
            {
                _s.Log.Add(new PbCall("stop"));
                _s.Active.Clear();
            }
            public void BeginProblem(string pr) => _s.Log.Add(new PbCall("begin", pr));
            public void TickProblem(string pr, double dt) => PTicks[pr] = PTicks.Get(pr, 0L) + 1;
            public void TickPlayers(double dt) { }
            public void TickBalloons(double dt) { }
            public void TickPickups(double dt) { }
            public void TickTramps() { }
            public void FlushTracers() { }
            public void Sync() => Syncs++;
        }

        static object Snap(PbState s, Hooks h) => new List<object?>
        {
            s.RoundN, s.RoundT, s.Pause, s.Winner, s.RoundWinner, s.Points.ToList(), s.Overtime, s.OtT, s.Contested,
            s.Active.ToList(), Pairs(s.Out), s.HeadT.ToList(), s.RoundDmg.ToList(), s.Clock, Pairs(s.Survived), h.Syncs, Pairs(h.PTicks),
        };

        [Test]
        public void Rounds() => Golden.Run("paintball_rules", "rounds", item =>
        {
            var s = State(item.In.Str("map"));
            s.RoundsSetting = item.In.Int("rounds");
            s.RoundTimeSetting = item.In.Int("round_time_setting");
            s.ProblemOrder = item.In.StrList("problem_order");
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            var hooks = new Hooks(s);
            foreach (var p in item.In.List("players"))
                Body(s, p[0].GetInt32(), p[1].GetInt32(), Vector3.Zero);
            // (the exporter's starting positions came from its own generator and nothing reads them before a respawn)
            double dt = item.In.Double("dt");
            var ops = item.In.List("ops");
            int oi = 0;
            var ticks = new List<object?>();
            int tick = 0;
            while (tick < 9000 && !PaintballRules.IsOver(s))
            {
                bool any = false;
                while (oi < ops.Count && ops[oi][0].GetInt32() == tick)
                {
                    var op = ops[oi];
                    any = true;
                    switch (op[1].GetString())
                    {
                        case "elim": PaintballRules.Eliminate(s, s.Bodies[op[2].GetInt32()], op[3].GetInt32(), op[4].GetBoolean(), g); break;
                        case "rdmg": s.RoundDmg[op[2].GetInt32()] += op[3].GetDouble(); break;
                        case "hp": PaintballRules.Ps(s, op[2].GetInt32()).Hp = op[3].GetDouble(); break;
                        case "head": s.HeadT[op[2].GetInt32()] = op[3].GetDouble(); break;
                        case "join":
                            Body(s, op[2].GetInt32(), op[3].GetInt32(), new Vector3((float)op[4].GetDouble(), 1.3f, (float)op[5].GetDouble()));
                            break;
                    }
                    oi++;
                }
                PaintballRules.ServerTick(s, dt, g, hooks);
                var calls = Calls(s);
                if (calls.Count > 0 || any || tick % 200 == 0)
                    ticks.Add(new List<object?> { tick, calls, Snap(s, hooks) });
                tick++;
            }
            return new Dictionary<string, object?>
            {
                ["ticks"] = ticks, ["end"] = Snap(s, hooks), ["over"] = PaintballRules.IsOver(s), ["n_ticks"] = tick,
            };
        });
    }
}
