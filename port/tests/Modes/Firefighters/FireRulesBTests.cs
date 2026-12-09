// Card 99: scripts/modes/firefighters.gd pure parts, part B (the fire, splats, ground fires, the neighbour, callouts,
// winner, HUD) -> port/core/Modes/Firefighters/FireRules.cs, against golden/firefighters sessions.
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.Firefighters;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes.Firefighters
{
    public class FireRulesBTests
    {
        static List<object[]> P<T>(GdDict<int, T> d) => d.Select(kv => new object[] { kv.Key, kv.Value! }).ToList();

        static List<object> Calls(FfState s)
        {
            var o = new List<object>();
            foreach (var c in s.Log)
            {
                switch (c.Kind)
                {
                    case "say": o.Add(new object[] { "say", c.Text, c.Big }); break;
                    case "spawn": o.Add(new object[] { "spawn", c.A, c.Text, ModeJson.V3(c.V), ModeJson.V3(c.V2) }); break;
                    case "despawn": o.Add(new object[] { "despawn", c.A }); break;
                    case "imp": o.Add(new object[] { "imp", c.A, ModeJson.V3(c.V) }); break;
                    case "knock": o.Add(new object[] { "knock", c.A, c.X }); break;
                    default: o.Add(new object[] { "?" + c.Kind }); break;
                }
            }
            s.Log.Clear();
            return o;
        }

        static object State(FfState s) => new
        {
            fire = s.Fire.Select(a => a.ToList()).ToList(),
            soot = s.Soot.Select(a => a.ToList()).ToList(),
            igniter = s.Igniter.Select(a => a.ToList()).ToList(),
            spread = s.SpreadT.Select(a => a.ToList()).ToList(),
            hp = s.Hp.ToList(),
            ground = s.GroundFires.Select(kv => new object[] { kv.Key, kv.Value.T, kv.Value.By }).ToList(),
            burned = s.Burned,
            t = s.T,
            soak = P(s.Soak),
            burn_cd = P(s.BurnCd),
            neighbor_t = s.NeighborT,
            told = s.Told.Keys(),
            arson = P(s.Arson),
            put_out = P(s.PutOut),
            torched = P(s.Torched),
            own_goals = P(s.OwnGoals),
            hits = s.Hits.ToList(),
            winner = FireRules.Winner(s),
            burning = new[] { FireRules.Burning(s, 0), FireRules.Burning(s, 1) },
            bars = FireRules.HudBars(s).Select(b => new object[] { b.Text, b.V }).ToList(),
        };

        [Test]
        public void Sessions() => Golden.Run("firefighters", "sessions", item =>
        {
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            var r = new FfRoster();
            foreach (var row in item.In.List("rows"))
            {
                int pid = row[0].GetInt32();
                r.Teams[pid] = row[1].GetInt32();
                r.Bodies[pid] = new FfBody { Pid = pid, Team = row[1].GetInt32(), Mass = 70.0 };
            }
            var s = new FfState();
            int next = 6000;
            var steps = new List<object>();
            var bodies = r.Bodies.Values();
            var ops = item.In.List("ops");
            for (int k = 0; k < ops.Count; k++)
            {
                var op = ops[k];
                double dt = op.Double("dt");
                s.TimeLeft = op.Double("tl");
                int b = 0;
                foreach (var pos in op.Get("pos").EnumerateArray())
                    bodies[b++].Pos = ModeJson.Vec(pos);
                if (op.Has("splat"))
                {
                    var sp = op.Get("splat");
                    FireRules.OnSplat(s, r, ModeJson.Vec(sp[0]), sp[1].GetInt32(), sp[2].GetInt32(), () => next++);
                }
                else if (op.Has("ext"))
                {
                    var e = op.Get("ext");
                    FireRules.Extinguish(s, e[0].GetInt32(), e[1].GetInt32(), e[2].GetInt32());
                }
                else if (op.Has("gone"))
                    s.GroundFires[op.Int("gone")].Alive = false;
                s.T += dt;
                FireRules.Callouts(s);
                FireRules.FiresTick(s, r, dt, g);
                FireRules.GroundFiresTick(s, r, dt);
                FireRules.NeighborTick(s, r, dt, g, () => next++);
                foreach (int pid in s.Soak.Keys())
                    s.Soak[pid] = System.Math.Max(0.0, s.Soak[pid] - dt * 0.5);
                if (op.Has("soak"))
                {
                    var so = op.Get("soak");
                    s.Soak[so[0].GetInt32()] = so[1].GetDouble();
                }
                var calls = Calls(s);
                int keys = op.EnumerateObject().Count();
                if (k % 10 == 0 || calls.Count > 0 || keys > 3)
                    steps.Add(new { calls, state = State(s) });
                else
                    steps.Add(new { calls });
            }
            return new { steps };
        }, Tol.Exact);
    }
}
