// Card 93: scripts/modes/tape_bridge.gd pure parts, part B (the wall, the flood, junk, falls, scoring, HUD) ->
// port/core/Modes/TapeBridge/BridgeRules.cs, against golden/tape_bridge sessions (tools/port_export/tape_bridge.gd
// runs the real server_tick).
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.TapeBridge;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes.TapeBridge
{
    public class BridgeRulesBTests
    {
        static List<object[]> P<T>(GdDict<int, T> d) => d.Select(kv => new object[] { kv.Key, kv.Value! }).ToList();

        static List<object> Calls(TbState s)
        {
            var o = new List<object>();
            foreach (var c in s.Log)
            {
                switch (c.Kind)
                {
                    case "say": o.Add(new object[] { "say", c.Text, c.Big }); break;
                    case "respawn": o.Add(new object[] { "respawn", c.A, ModeJson.V3(c.V) }); break;
                    case "release": o.Add(new object[] { "release", c.A }); break;
                    case "untape": o.Add(new object[] { "untape", c.A, c.B }); break;
                    case "despawn": o.Add(new object[] { "despawn", c.A }); break;
                    case "spawn": o.Add(new object[] { "spawn", c.A, c.Text, ModeJson.V3(c.V) }); break;
                    case "reset": o.Add(new object[] { "reset", c.A, ModeJson.V3(c.V) }); break;
                    case "prop_fell": o.Add(new object[] { "prop_fell", c.A }); break;
                    default: o.Add(new object[] { "?" + c.Kind }); break;
                }
            }
            s.Log.Clear();
            return o;
        }

        static object State(TbState s, List<TbBody> players)
        {
            var hud = BridgeRules.Hud(s, players);
            return new
            {
                water_y = s.WaterY,
                junk = s.Junk.ToList(),
                dunks = P(s.Dunks),
                rips = P(s.Rips),
                lost = s.Lost,
                across = s.Across.ToList(),
                winner = s.Winner,
                junk_t = s.JunkT,
                t = s.T,
                sog = P(s.Sog),
                wet = P(s.Wet),
                flood_said = s.FloodSaid,
                wall_y = s.WallY,
                wall_open = s.WallOpen,
                wall_t = s.WallT,
                wall_warned = s.WallWarned,
                wall_opens = s.WallOpens,
                sent_home = P(s.SentHome),
                points = new[] { BridgeRules.Points(s, players, 0), BridgeRules.Points(s, players, 1) },
                hud = new object[] { hud.Center, hud.Chips },
                ents = s.Ents.Select(kv => new object[] { kv.Key, ModeJson.V3(kv.Value.Pos), ModeJson.V3(kv.Value.Vel), kv.Value.State, kv.Value.Mass }).ToList(),
                bodies = players.Select(p => new object[] { p.Pid, p.Grab }).ToList(),
            };
        }

        [Test]
        public void Sessions() => Golden.Run("tape_bridge", "sessions", item =>
        {
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            var players = item.In.List("rows").Select(r => new TbBody { Pid = r[0].GetInt32(), Team = r[1].GetInt32() }).ToList();
            var s = new TbState { T = item.In.Double("t0") };
            foreach (var row in item.In.List("init"))
            {
                var e = new TbEnt { Eid = row[0].GetInt32(), Pos = ModeJson.Vec(row[1]), Mass = row[3].GetDouble() };
                BridgeRulesATests.SetBasis(e, row[2]);
                if (row[4].ValueKind == JsonValueKind.Null)
                    e.Bbq = true;
                else
                {
                    e.Span = ModeJson.Vec(row[4]);
                    s.Junk.Add(e.Eid);
                }
                s.Ents[e.Eid] = e;
            }
            s.Grills = new[] { 20, 21 };
            s.Coolers = new[] { 22, 23 };
            int next = 3000;
            var steps = new List<object> { new { calls = new List<object>(), state = State(s, players) } };
            var ops = item.In.List("ops");
            for (int k = 0; k < ops.Count; k++)
            {
                var op = ops[k];
                foreach (var pl in op.Get("players").EnumerateArray())
                {
                    var p = players.First(x => x.Pid == pl[0].GetInt32());
                    p.Pos = ModeJson.Vec(pl[1]);
                    p.Grab = pl[2].GetInt32();
                }
                foreach (var en in op.Get("ents").EnumerateArray())
                {
                    var e = s.Ents[en[0].GetInt32()];
                    e.Pos = ModeJson.Vec(en[1]);
                    BridgeRulesATests.SetBasis(e, en[2]);
                    e.State = en[3].GetInt32();
                    e.Taped = en[4].GetInt32();
                    e.Vel = ModeJson.Vec(en[5]);
                }
                BridgeRules.ServerTick(s, players, op.Double("dt"), g, () => next++);
                var calls = Calls(s);
                bool big = calls.Any(c => (string)((object[])c)[0] != "respawn");
                if (k % 12 == 0 || big)
                    steps.Add(new { calls, state = State(s, players) });
                else
                    steps.Add(new { calls });
            }
            return new { steps };
        }, Tol.Exact);
    }
}
