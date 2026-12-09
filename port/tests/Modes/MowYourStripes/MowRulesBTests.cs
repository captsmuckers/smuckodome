// Card 97: games/mow_your_stripes/game.gd pure parts, part B (mowing, counts, rams, gnomes, the sprinkler, the dog)
// -> port/core/Modes/MowYourStripes/MowRules.cs, against golden/mow_your_stripes sessions
// (tools/port_export/mow_your_stripes.gd runs the real functions).
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.MowYourStripes;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes.MowYourStripes
{
    public class MowRulesBTests
    {
        static List<object[]> P<T>(GdDict<int, T> d) => d.Select(kv => new object[] { kv.Key, kv.Value! }).ToList();

        static List<object> Calls(MwState s)
        {
            var o = new List<object>();
            foreach (var c in s.Log)
            {
                switch (c.Kind)
                {
                    case "say": o.Add(new object[] { "say", c.Text, c.Big }); break;
                    case "spawn": o.Add(new object[] { "spawn", c.A, ModeJson.V3(c.V) }); break;
                    case "despawn": o.Add(new object[] { "despawn", c.A }); break;
                    default: o.Add(new object[] { "?" + c.Kind }); break;
                }
            }
            s.Log.Clear();
            return o;
        }

        static object State(MwState s, MwRoster r)
        {
            var cells = new StringBuilder();
            foreach (byte b in s.Grid)
                cells.Append((char)('0' + b));
            var credit = new List<object[]>();
            if (s.CreditT != null)
                for (int i = 0; i < s.CreditT.Length; i++)
                    if (s.CreditT[i] > -99.0)
                        credit.Add(new object[] { i, s.CreditT[i] });
            return new
            {
                cells = cells.ToString(),
                counts = s.Counts.ToList(),
                credit,
                stall = P(s.Stall),
                immune = P(s.Immune),
                gnome_cd = P(s.GnomeCd),
                sprink = new object[] { s.SprinkState, s.SprinkT, ModeJson.V3(s.SprinkPos), s.SprinkOnT },
                dog = new object[] { s.DogState, s.DogT, ModeJson.V3(s.DogFrom), ModeJson.V3(s.DogTo), s.DogS, s.DogHit.ToList(), ModeJson.V3(s.DogPos) },
                cells_by = P(s.CellsBy),
                rams = P(s.Rams),
                stalled_n = P(s.StalledN),
                gnome_hits = P(s.GnomeHits),
                dog_hits = P(s.DogHits),
                sprinkles = s.Sprinkles,
                dog_runs = s.DogRuns,
                regrown = s.Regrown,
                mowers = s.Mowers.Select(kv => new object[] { kv.Key, ModeJson.V3(kv.Value.Vel), ModeJson.V3(kv.Value.AngVel), kv.Value.Locked, kv.Value.ActionCd }).ToList(),
                clock = s.Clock,
                bars = MowRules.HudBars(s).Select(b => new object[] { b.Text, b.V }).ToList(),
                timeout = MowRules.TimeoutWinners(s, r),
            };
        }

        [Test]
        public void Sessions() => Golden.Run("mow_your_stripes", "sessions", item =>
        {
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            var r = new MwRoster();
            var s = new MwState();
            foreach (var row in item.In.List("rows"))
            {
                int pid = row[0].GetInt32();
                r.Teams[pid] = row[1].GetInt32();
                string nm = row[3].GetString()!;
                r.Bodies[pid] = new MwBody { Pid = pid, PName = row[2].GetInt32() == 1 ? nm : "", InVehicle = true };
                if (row[2].GetInt32() == 0)
                    r.Names[pid] = nm;
                s.Mowers[pid] = new MwMower { Pid = pid };
            }
            s.Gnomes = item.In.List("gnomes").Select(ModeJson.Vec).ToList();
            var t0 = item.In.DoubleList("t0");
            s.SprinkT = t0[0];
            s.DogT = t0[1];
            s.DogPos = MowRules.DogPark();
            int next = 4000;
            var steps = new List<object>();
            var ops = item.In.List("ops");
            for (int k = 0; k < ops.Count; k++)
            {
                var op = ops[k];
                double dt = op.Double("dt");
                string phase = op.Str("phase");
                foreach (var mw in op.Get("mowers").EnumerateArray())
                {
                    var v = s.Mowers[mw[0].GetInt32()];
                    v.Pos = ModeJson.Vec(mw[1]);
                    v.BZ = ModeJson.Vec(mw[2][2]);
                    v.Vel = ModeJson.Vec(mw[3]);
                    v.Driver = mw[4].GetBoolean();
                    v.ActionCd = mw[5].GetDouble();
                }
                MowRules.MowersTick(s, phase, dt);
                if (phase == "play")
                    MowRules.RoundTick(s, r, dt, g, () => next++);
                var calls = Calls(s);
                if (k % 15 == 0 || calls.Count > 0)
                    steps.Add(new { calls, state = State(s, r) });
                else
                    steps.Add(new { calls });
            }
            return new { steps };
        }, Tol.Exact);
    }
}
