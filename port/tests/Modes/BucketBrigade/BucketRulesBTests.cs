// Card 87: games/bucket_brigade/game.gd pure parts, part B (round_tick: hands, steals, throws, splashes, pours, spills,
// taps, sloshes, the full pool; on_slap, on_prop_fell) -> port/core/Modes/BucketBrigade/BucketRules.cs, against
// golden/bucket_brigade sessions (tools/port_export/bucket_brigade.gd runs the real functions).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.BucketBrigade;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes.BucketBrigade
{
    public class BucketRulesBTests
    {
        static List<object> Calls(BbState s)
        {
            var o = new List<object>();
            foreach (var c in s.Log)
            {
                switch (c.Kind)
                {
                    case "release": o.Add(new object[] { "release", c.A }); break;
                    case "force": o.Add(new object[] { "force", c.A, ModeJson.V3(c.V) }); break;
                    case "imp": o.Add(new object[] { "imp", c.A, ModeJson.V3(c.V) }); break;
                    case "knock": o.Add(new object[] { "knock", c.A, c.X }); break;
                    case "reset": o.Add(new object[] { "reset", c.A, ModeJson.V3(c.V) }); break;
                    case "mass": o.Add(new object[] { "mass", c.A, c.X }); break;
                    case "sfx": o.Add(new object[] { "sfx", c.Text, c.X }); break;
                    case "say": o.Add(new object[] { "say", c.Text, c.Big }); break;
                    case "end": o.Add(new object[] { "end", c.W! }); break;
                    default: o.Add(new object[] { "?" + c.Kind }); break;
                }
            }
            s.Log.Clear();
            return o;
        }

        static List<object[]> P<T>(GdDict<int, T> d) => BucketRulesATests.Pairs(d);

        static object State(BbState s, BbRoster r) => new
        {
            pool = s.Pool.ToList(),
            wob = s.Wob.ToList(),
            lvl = P(s.Lvl),
            holder = P(s.Holder),
            thrower = P(s.Thrower),
            fly_t = P(s.FlyT),
            pv = s.Pv.Select(kv => new object[] { kv.Key, ModeJson.V3(kv.Value) }).ToList(),
            rel_t = P(s.RelT),
            rel_by = P(s.RelBy),
            idle = P(s.Idle),
            fx_acc = P(s.FxAcc),
            fx_t = P(s.FxT),
            slosh_cd = P(s.SloshCd),
            steal_t = P(s.StealT),
            prev_b = P(s.PrevB),
            poured = P(s.Poured),
            spilled = P(s.Spilled),
            stolen = P(s.Stolen),
            sloshed = P(s.Sloshed),
            splashed = P(s.Splashed),
            total = s.Total.ToList(),
            pool_q = s.PoolQ.ToList(),
            fill_snd = P(s.FillSnd),
            fill_glug = P(s.FillGlug),
            held = s.HeldLast.Select(kv => new object[] { kv.Key, s.Buckets[kv.Value].Eid }).ToList(),
            grab = r.Bodies.Select(kv => new object[] { kv.Key, kv.Value.Held, kv.Value.GrabLock }).ToList(),
            buckets = s.Buckets.Select(b => new object[] { b.Eid, ModeJson.V3(b.Pos), b.Mass }).ToList(),
        };

        [Test]
        public void Sessions() => Golden.Run("bucket_brigade", "sessions", item =>
        {
            var r = new BbRoster();
            foreach (var row in item.In.List("rows"))
            {
                int pid = row[0].GetInt32();
                string nm = row[3].GetString()!;
                r.Teams[pid] = row[1].GetInt32();
                r.Bodies[pid] = new BbBody { Pid = pid, PName = row[2].GetInt32() == 1 ? nm : "", Mass = 70.0 };
                if (row[2].GetInt32() == 0)
                    r.Names[pid] = nm;
            }
            var pool = item.In.DoubleList("pool");
            var s = new BbState { Cap = item.In.Double("cap"), Pool = new[] { pool[0], pool[1] } };
            var lv = item.In.DoubleList("lvl");
            for (int i = 0; i < lv.Count; i++)
            {
                var b = new BbBucket { Eid = 500 + i, Pos = BucketRules.BucketHome(i, lv.Count) };
                s.Buckets.Add(b);
                s.Lvl[b.Eid] = lv[i];
            }
            var steps = new List<object>();
            var ops = item.In.List("ops");
            for (int k = 0; k < ops.Count; k++)
            {
                var op = ops[k];
                double dt = op.Double("dt");
                if (op.Has("slap"))
                    BucketRules.OnSlap(s, r, r.Bodies[op.Int("slap")], "play");
                if (op.Has("fell"))
                    BucketRules.OnPropFell(s, s.Buckets[op.Int("fell")]);
                int bi = 0;
                foreach (var bk in op.Get("buckets").EnumerateArray())
                {
                    var b = s.Buckets[bi++];
                    b.Pos = ModeJson.Vec(bk[0]);
                    b.UpY = bk[1].GetDouble();
                    b.Vel = ModeJson.Vec(bk[2]);
                    b.LastToucher = bk[3].GetInt32();
                }
                var inputs = new Dictionary<int, (int, Vector2)>();
                foreach (var pl in op.Get("players").EnumerateArray())
                {
                    var p = r.Bodies[pl[0].GetInt32()];
                    p.Held = pl[1].GetInt32();
                    p.Pos = ModeJson.Vec(pl[2]);
                    p.Vel = ModeJson.Vec(pl[3]);
                    p.AimFlat = ModeJson.Vec(pl[4]);
                    p.Knocked = pl[5].GetDouble();
                    p.Benched = pl[6].GetBoolean();
                    inputs[p.Pid] = (pl[7].GetInt32(), ModeJson.Vec2(pl[8]));
                }
                s.Bt += dt;
                BucketRules.RoundTick(s, r, dt, pid => inputs.TryGetValue(pid, out var iv) ? iv : (0, Vector2.Zero));
                var calls = Calls(s);
                bool big = calls.Any(c => { var k0 = (string)((object[])c)[0]; return k0 != "force" && k0 != "mass" && k0 != "sfx" && k0 != "release"; });
                if (k % 12 == 0 || big)
                    steps.Add(new { calls, state = State(s, r) });
                else
                    steps.Add(new { calls });
            }
            return new { steps };
        }, Tol.Exact);
    }
}
