// Card P4-PB-06: scripts/modes/paintball.gd problems -> port/core/Paintball/PaintballProblems.cs, against
// golden/paintball_rules/problems.json: 12 seeded sessions (sprinklers, storm + _bolt_spot, supply crates, and the
// dog / blower / mower hooks) at 60 Hz with players moved by the script. Passes as a stub until P4-PB-06 fills the stubs.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Paintball;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;
using static SmuckoDome.Core.Tests.Paintball.PbTestKit;

namespace SmuckoDome.Core.Tests.Paintball
{
    [Category("Stub")]
    public class PaintballProblemsTests
    {
        /// <summary>Passes as "stub" while P4-PB-06 has not filled its file (PbStub).</summary>
        [SetUp]
        public void WhileStub() => PbStub.SkipWhileStub("P4-PB-06", () => PaintballProblems.StopProblems(new PbState()));

        sealed class Hooks : IPbProblemHooks
        {
            readonly PbState _s;
            public readonly GdDict<string, long> Ticks = new GdDict<string, long>();
            public Hooks(PbState s) => _s = s;
            public void SpawnDog() => _s.Log.Add(new PbCall("spawn_dog"));
            public void TickDog(double dt) => Ticks["dog"] = Ticks.Get("dog", 0L) + 1;
            public void TickBlower(double dt) => Ticks["blower"] = Ticks.Get("blower", 0L) + 1;
            public void SpawnMower() => _s.Log.Add(new PbCall("spawn_mower"));
            public void TickMower(double dt) => Ticks["mower"] = Ticks.Get("mower", 0L) + 1;
        }

        static object Snap(PbState s, Hooks h)
        {
            var ps = new List<object?>();
            foreach (var kv in s.Bodies)
            {
                var p = PaintballRules.Ps(s, kv.Key);
                ps.Add(new List<object?> { kv.Key, p.Hp, p.W, p.Mag, p.Res, s.Soak.Get(kv.Key, -1.0), s.BoltHit.Get(kv.Key, -99.0) });
            }
            return new List<object?>
            {
                s.SprkOn, s.SprkT, s.SprkPhase, s.BoltT,
                s.Bolts.Select(b => (object?)new List<object?> { b.Ring.Eid, J(b.At), b.Left, b.LogIndex }).ToList(),
                s.BoltLast, s.CrateT,
                s.Crates.Select(c => (object?)new List<object?> { c.Eid, c.Crate, !c.Dead }).ToList(),
                s.HeadT.ToList(), s.BigHeads, s.Active.ToList(), J(s.Wind), s.WindT, ps, Pairs(h.Ticks),
            };
        }

        [Test]
        public void Problems() => Golden.Run("paintball_rules", "problems", item =>
        {
            var s = State(item.In.Str("map"));
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            var h = new Hooks(s);
            foreach (var pj in item.In.List("players"))
            {
                int pid = pj[0].GetInt32();
                Body(s, pid, pj[1].GetInt32(), V(pj[2]));
                PaintballRules.Fresh(s, pid);
                if (pj[3].GetBoolean())
                    s.Out[pid] = true;
            }
            foreach (var pr in item.In.List("props"))
            {
                var e = new PbProp { Eid = pr[0].GetInt32(), Pos = V(pr[1]), Mass = pr[2].GetDouble(), Freeze = pr[3].GetBoolean() };
                s.Entities[e.Eid] = e;
                s.NextEid = e.Eid + 1;
            }
            var ticks = new List<object?>();
            foreach (string pr in item.In.StrList("problems"))
            {
                s.Active.Add(pr);
                PaintballProblems.BeginProblem(s, pr, h);
            }
            ticks.Add(new List<object?> { -1, Calls(s), Snap(s, h) });
            double dt = item.In.Double("dt");
            double fall = item.In.Double("crate_fall");
            var moves = item.In.List("moves");
            int mi = 0;
            int n = item.In.Int("ticks");
            for (int tick = 0; tick < n; tick++)
            {
                s.Clock += dt;
                s.RoundT += dt;
                while (mi < moves.Count && moves[mi][0].GetInt32() == tick)
                {
                    s.Bodies[moves[mi][1].GetInt32()].Pos = V(moves[mi][2]);
                    mi++;
                }
                foreach (var c in s.Crates)
                    if ((double)c.Pos.Y > 0.4)
                        c.Pos.Y = (float)System.Math.Max(0.4, (double)c.Pos.Y - fall);   // (GDScript: maxf(0.4, y - 0.2) into a float32)
                foreach (string pr in s.Active.ToList())
                    PaintballProblems.TickProblem(s, pr, dt, g, h);
                var calls = Calls(s);
                if (calls.Count > 0 || tick % 60 == 0)
                    ticks.Add(new List<object?> { tick, calls, Snap(s, h) });
            }
            PaintballProblems.StopProblems(s);
            ticks.Add(new List<object?> { n, Calls(s), Snap(s, h) });
            return new { ticks };
        });
    }
}
