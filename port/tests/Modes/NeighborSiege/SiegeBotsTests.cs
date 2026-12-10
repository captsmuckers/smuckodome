// Card P4-NS-05: scripts/modes/neighbor_siege.gd bots (gunner, shopper, builder, catching) ->
// port/core/Modes/NeighborSiege/SiegeBots.cs, against golden/siege_rules bots (tools/port_export/siege_rules.gd runs the
// real bot_input over random scenes with BotBrain as a recorded shim). Passes as "stub" until P4-NS-05 fills the bodies (SiegeStub.cs).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.NeighborSiege;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes.NeighborSiege
{
    public class SiegeBotsTests
    {
        [SetUp]
        public void SkipWhileStub() => SiegeStub.SkipWhileStub("P4-NS-05", () => SiegeBots.BotShopPick(new SgState(), 0));

        static float[] V3(Vector3 v) => ModeJson.V3(v);

        /// <summary>The exporter's FakeBrain (tools/port_export/siege_rules.gd SHIMS): memory per pid, a fixed driven
        /// set, a straight-line steer that is logged, the real press edge, reaction and aim error from the skill.</summary>
        sealed class FakeBrain : ISiegeBrain
        {
            public readonly GdDict<int, GdDict<string, object?>> Memo = new GdDict<int, GdDict<string, object?>>();
            public readonly GdDict<int, double> Skills = new GdDict<int, double>();
            public readonly List<int> DrivenIds = new List<int>();
            public List<SgCall> Log = new List<SgCall>();
            public GodotGlobalRandom G = null!;

            public GdDict<string, object?> Mem(int pid)
            {
                if (!Memo.Has(pid))
                    Memo[pid] = new GdDict<string, object?> { ["_sk"] = Skills.Has(pid) ? Skills[pid] : 0.5 };
                return Memo[pid];
            }

            public List<SgPlayer> Driven(List<SgPlayer> bodies) => bodies.Where(b => DrivenIds.Contains(b.Pid)).ToList();

            public (Vector2 M, int B) Steer(SgPlayer p, Vector3 to, double arrive)
            {
                Log.Add(new SgCall("steer", p.Pid, V: to, X: arrive));
                var d = new Vector2(to.X - p.Pos.X, to.Z - p.Pos.Z);
                float l = d.Length();
                var m = d;
                if (l > 0f && 1f < l)
                    m = m / l * 1f;
                return (m, l > 20.0 ? 1 : 0);
            }

            public int Press(GdDict<string, object?> m, int bit, bool want)
            {
                string key = "_pr" + GdFormat.Str(bit);
                if (!want)
                {
                    m[key] = false;
                    return 0;
                }
                if (m.Has(key) && m[key] is bool b && b)
                {
                    m[key] = false;
                    return 0;
                }
                m[key] = true;
                return bit;
            }

            public double Reaction(int pid) => GdMath.Lerp(0.75, 0.18, Skills.Has(pid) ? Skills[pid] : 0.5);

            public Vector3 AimError(int pid, double worst)
            {
                double e = (1.0 - (Skills.Has(pid) ? Skills[pid] : 0.5)) * worst;
                float x = (float)G.RandfRange(-e, e);
                float z = (float)G.RandfRange(-e, e);
                return new Vector3(x, 0f, z);
            }
        }

        static object? Val(object? v) => v is Vector3 v3 ? V3(v3) : v is Vector2 v2 ? (object)ModeJson.V2(v2) : v;

        static object? JsonVal(JsonElement e) => e.ValueKind switch
        {
            JsonValueKind.String => e.GetString(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Number => e.TryGetInt64(out long l) && !e.GetRawText().Contains('.') && !e.GetRawText().Contains('e') ? (object)l : e.GetDouble(),
            _ => null,
        };

        [Test]
        public void Bots() => Golden.Run("siege_rules", "bots", item =>
        {
            var i = item.In;
            var g = new GodotGlobalRandom(i.Long("seed"));
            var s = new SgState();
            SiegeRulesBTests.Load(s, i.Get("state"));
            var w = new SiegeRulesATests.FakeWorld { Log = s.Log };
            var brain = new FakeBrain { Log = s.Log, G = g };
            foreach (var pj in i.List("players"))
            {
                int pid = pj.Int("pid");
                var p = new SgPlayer { Pid = pid, Name = "B" + GdFormat.Str(pid), Team = pj.Int("t"), Pos = ModeJson.Vec(pj.Get("pos")), Knocked = pj.Double("knocked") };
                s.Players.Add(p);
                s.Teams[pid] = p.Team;
                brain.Skills[pid] = pj.Double("skill");
                if (pj.Bool("driven"))
                    brain.DrivenIds.Add(pid);
            }
            foreach (var sj in i.List("snapped"))
            {
                int t = sj.Int(0), k = sj.Int(1);
                var pc = new SgPiece { Eid = 300 + t * 10 + k, Pos = SiegeRules.SlotPos(t, k), SlotTeam = t, SlotIdx = k, FortTeam = t };
                s.Slots[t][k] = pc;
                s.Entities.Add(pc);
            }
            foreach (var pj in i.List("pieces"))
                s.Entities.Add(new SgPiece { Eid = pj.Int("eid"), FortTeam = pj.Int("t"), Pos = ModeJson.Vec(pj.Get("pos")), Freeze = pj.Bool("freeze"),
                    Grabbers = pj.Int("grabbers"), ShieldMeta = pj.Bool("shield"), Data = new SgData { Fort = true } });
            foreach (var fj in i.List("flying"))
            {
                var b = new SgPiece { Eid = fj.Int("eid"), Pos = ModeJson.Vec(fj.Get("pos")), Vel = ModeJson.Vec(fj.Get("vel")), Boom = fj.Bool("boom") };
                s.Entities.Add(b);
                s.Flying.Add((b, 0.0, fj.Int("t")));
            }
            int me = i.Int("pid");
            var mp = s.Players.First(p => p.Pid == me);
            var held = i.Get("held");
            if (held.ValueKind == JsonValueKind.Object)
            {
                SgPiece h = held.Has("fort")
                    ? new SgPiece { Eid = 800, Pos = mp.Pos, FortTeam = held.Int("fort"), Data = new SgData { Fort = true } }
                    : new SgPiece { Eid = 801, Pos = mp.Pos };
                s.Entities.Add(h);
                mp.Held = h;
            }
            foreach (var kv in i.Get("spots").EnumerateObject())
                w.Spots[kv.Name] = ModeJson.Vec(kv.Value);
            var mem = brain.Mem(me);
            foreach (var kv in i.Get("mem").EnumerateArray())
                mem[kv[0].GetString()!] = JsonVal(kv[1]);
            if (i.Int("shots") > 0)
                s.Shots[me] = i.Int("shots");
            foreach (var eid in i.IntList("bucket"))
            {
                var b = new SgPiece { Eid = eid };
                s.Entities.Add(b);
                w.Hits.Add(b);
            }
            var ticks = new List<object>();
            foreach (var tj in item.Out.List("ticks"))
            {
                w.Why = tj.Str("why");
                var r = SiegeBots.BotInput(s, w, brain, me, g);
                var o = new List<object[]>();
                if (!r.Empty)
                {
                    o.Add(new object[] { "m", ModeJson.V2(r.M) });
                    if (r.A != null)
                        o.Add(new object[] { "a", V3(r.A.Value) });
                    o.Add(new object[] { "b", r.B });
                }
                ticks.Add(new
                {
                    why = w.Why,
                    @out = o,
                    mem = brain.Mem(me).Select(kv => new object?[] { kv.Key, Val(kv.Value) }).ToList(),
                    calls = SiegeRulesBTests.Calls(s),
                    unstuck = SiegeBots.UnstuckAllowed(s, mp),
                });
                s.Clock += 1.0 / 60.0;
            }
            return new { ticks };
        });
    }
}
