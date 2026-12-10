// games/sentai/game.gd groups B1-B8 (heroes, specials, squad, robot, robot hits, bots, routing, prompts) ->
// port/core/Modes/Sentai/SentaiRules*.cs, against golden/sentai_squad (tools/port_export/sentai_squad.gd).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.Sentai;
using SmuckoDome.Core.Tests.Harness;
using static SmuckoDome.Core.Tests.Modes.Sentai.SentaiDump;

namespace SmuckoDome.Core.Tests.Modes.Sentai
{
    public partial class SentaiRulesBTests
    {
        
        /// <summary>sentai_squad.gd _fight: setup_round, the kaiju's K.pos at its body (the heroes' new spots are the
        /// scenario's "moved").</summary>
        static SentaiState Fight(GoldenItem item)
        {
            var s = SentaiFixture.Setup(item.In);
            SentaiRules.SetupRound(s, 1);
            foreach (var kv in s.K)
            {
                var kb = s.Bodies[kv.Key].Pos;
                kv.Value.Pos = new Vector3(kb.X, 0, kb.Z);
            }
            return s;
        }

        /// <summary>The ops every B case shares. False when the op is not one of them.</summary>
        static bool Common(SentaiState s, JsonElement op)
        {
            switch (op[0].GetString())
            {
                case "setup":
                    return true;
                case "set":
                    SentaiFixture.Set(s, op);
                    return true;
                case "multi":
                    foreach (var o in op[1].EnumerateArray())
                        SentaiFixture.Set(s, o);
                    return true;
                case "giant":
                {
                    var k = s.K[op[1].GetInt32()];
                    k.St = 2;
                    k.Form = op[4].GetInt32();
                    k.Pos = SentaiFixture.Vec(op[2]);
                    k.Yaw = op[3].GetDouble();
                    k.Hp = op[5].GetDouble();
                    k.HpMax = System.Math.Max(k.Hp, 100.0);
                    return true;
                }
                case "robot":
                {
                    var q = s.SQ[op[1].GetInt32()];
                    var pos = SentaiFixture.Vec(op[2]);
                    q.St = 2;
                    q.Pos = pos;
                    q.Yaw = op[3].GetDouble();
                    q.Hp = SentaiRules.RobotHp;
                    q.Sup = op[4].GetBoolean();
                    q.Slots = new GdDict<string, int>();
                    q.Pc = new GdDict<string, int>();
                    q.Cd = new GdDict<string, double>();
                    foreach (string slot in SentaiRules.Slots)
                    {
                        q.Slots[slot] = 0;
                        q.Pc[slot] = 0;
                        q.Cd[slot] = 0.0;
                    }
                    foreach (int qid in q.Ids)
                    {
                        if (s.HR.TryGetValue(qid, out var h) && s.Bodies.TryGetValue(qid, out var b))
                        {
                            q.Slots[SentaiRules.Slots[h.Ci]] = qid;
                            SentaiRules.Park(b, true);
                            b.Pos = pos + new Vector3(0, 1, 0) * (float)SentaiRules.GiantY;
                        }
                    }
                    return true;
                }
            }
            return false;
        }

        static GdDict<int, double> PairsD(JsonElement e)
        {
            var d = new GdDict<int, double>();
            foreach (var p in e.EnumerateArray())
                d[p[0].GetInt32()] = p[1].GetDouble();
            return d;
        }

        static GdDict<string, double> PairsS(JsonElement e)
        {
            var d = new GdDict<string, double>();
            foreach (var p in e.EnumerateArray())
                d[p[0].GetString()!] = p[1].GetDouble();
            return d;
        }

        // ------------------------------------------------------------------ B2 heroes B (P4-SEN-09)
        [Test]
        public void HeroB()
        {
            foreach (var item in Golden.Items("sentai_squad", "hero_b"))
            {
                var s = Fight(item);
                s.Phase = "play";
                var steps = item.Out.List("steps");
                for (int si = 0; si < steps.Count; si++)
                {
                    var st = steps[si];
                    var op = st.Get("op");
                    if (st.Has("now"))
                        s.Now = st.Get("now").GetDouble();
                    if (!Common(s, op))
                    {
                        switch (op[0].GetString())
                        {
                            case "place":
                                foreach (var e in op[1].EnumerateArray())
                                {
                                    var b = s.Bodies[e[0].GetInt32()];
                                    b.Pos = SentaiFixture.Vec(e[1]);
                                    b.AimFlat = SentaiFixture.Vec(e[2]);
                                    b.AirT = e[3].GetDouble();
                                    b.Vel = SentaiFixture.Vec(e[4]);
                                }
                                break;
                            case "punch":
                            {
                                int pid = op[1].GetInt32();
                                SentaiRules.DoPunch(s, pid, s.HR[pid], s.Bodies[pid]);
                                break;
                            }
                            case "dive":
                            {
                                int pid = op[1].GetInt32();
                                SentaiRules.Dive(s, pid, s.HR[pid], s.Bodies[pid]);
                                break;
                            }
                            case "dive_tick":
                            {
                                int pid = op[1].GetInt32();
                                SentaiRules.DiveTick(s, pid, s.HR[pid], s.Bodies[pid], op[2].GetDouble());
                                break;
                            }
                            case "launch":
                                Assert.AreEqual(op[4].GetBoolean(), SentaiRules.Launch(s, op[1].GetInt32(), SentaiFixture.Vec(op[2]), op[3].GetInt32()),
                                    item.Where + " step " + si);
                                break;
                            case "connect":
                                SentaiRules.Connect(s, op[1].GetInt32(), op[2].GetInt32(), op[3].GetBoolean());
                                break;
                            case "team":
                                SentaiRules.TeamAttack(s, op[1].GetInt32(), op[2].GetInt32(), op[3].GetInt32());
                                break;
                            case "pose":
                                SentaiRules.Pose(s, op[1].GetInt32());
                                break;
                            default:
                                Assert.Fail("op " + op[0]);
                                break;
                        }
                    }
                    SentaiFixture.Check(item, si, st, s);
                }
            }
        }

        // ------------------------------------------------------------------ B3 specials / squad helpers (P4-SEN-10)
        [Test]
        public void Special()
        {
            foreach (var item in Golden.Items("sentai_squad", "special"))
            {
                var s = Fight(item);
                s.Phase = "play";
                var steps = item.Out.List("steps");
                for (int si = 0; si < steps.Count; si++)
                {
                    var st = steps[si];
                    var op = st.Get("op");
                    if (st.Has("now"))
                        s.Now = st.Get("now").GetDouble();
                    if (!Common(s, op))
                    {
                        switch (op[0].GetString())
                        {
                            case "special":
                            {
                                int pid = op[1].GetInt32();
                                var b = s.Bodies[pid];
                                b.Pos = SentaiFixture.Vec(op[2]);
                                b.AimFlat = SentaiFixture.Vec(op[3]);
                                s.Inputs[pid] = new SentaiInput { A = SentaiFixture.VecOrNull(op[4]) };
                                s.HR[pid].Sp = 1.0;
                                SentaiRules.Special(s, pid);
                                break;
                            }
                            case "vo":
                                SentaiRules.HeroVo(s, op[1].GetInt32(), op[2].GetString()!, op[3].GetDouble());
                                break;
                            case "gone":
                                s.Bodies.Remove(op[1].GetInt32());
                                break;
                            case "query":
                                Golden.Check(item, new
                                {
                                    target = Enumerable.Range(0, s.SQ.Count).Select(k => SentaiRules.TargetOf(s, k)).ToList(),
                                    squad_w = Enumerable.Range(0, s.SQ.Count).Select(k => SentaiRules.SquadW(s, k)).ToList(),
                                    share = Enumerable.Range(0, s.SQ.Count).Select(k => SentaiRules.PeopleShare(s, k)).ToList(),
                                    sync = s.SQ.Select(q =>
                                    {
                                        var ids = SentaiRules.Present(s, q.Ids);
                                        return new object[] { SentaiRules.SyncOk(s, q, ids, 1.0), SentaiRules.SyncOk(s, q, ids, 2.0),
                                            SentaiRules.SyncOk(s, q, new List<int>(), 1.0) };
                                    }).ToList(),
                                    tire = s.K.Select(kv => SentaiRules.TireOf(s, kv.Value)).ToList(),
                                    final_out = SentaiRules.FinalOut(s),
                                    color = s.Bodies.Keys().Concat(new[] { 777 }).Select(q => C(SentaiRules.HeroColor(s, q))).ToList(),
                                    sw_out = new object[] { SentaiRules.SquadW(s, -1), SentaiRules.PeopleShare(s, 9) },
                                }, $"steps[{si}].out", Tol.Exact);
                                break;
                            default:
                                Assert.Fail("op " + op[0]);
                                break;
                        }
                    }
                    SentaiFixture.Check(item, si, st, s);
                }
            }
        }

        // ------------------------------------------------------------------ B1 heroes on foot (P4-SEN-08)
        [Test]
        public void HeroA()
        {
            foreach (var item in Golden.Items("sentai_squad", "hero_a"))
            {
                var s = Fight(item);
                s.Phase = "play";
                var prev = new Dictionary<int, int>();
                var steps = item.Out.List("steps");
                for (int si = 0; si < steps.Count; si++)
                {
                    var st = steps[si];
                    var op = st.Get("op");
                    if (!Common(s, op))
                    {
                        switch (op[0].GetString())
                        {
                            case "tick":
                            {
                                double dt = op[1].GetDouble();
                                SentaiFixture.World(s, op[2]);
                                var prs = new Dictionary<int, int>();
                                foreach (var e in op[3].EnumerateArray())
                                {
                                    var inp = SentaiFixture.Input(s, e);
                                    int pid = e[0].GetInt32();
                                    prs[pid] = inp.B & ~(prev.TryGetValue(pid, out int pb) ? pb : 0);
                                    prev[pid] = inp.B;
                                }
                                s.Now += dt;
                                foreach (int pid in s.HR.Keys())
                                    SentaiRules.HeroTick(s, pid, dt, prs.TryGetValue(pid, out int pr) ? pr : 0);
                                break;
                            }
                            default:
                                Assert.Fail("op " + op[0]);
                                break;
                        }
                    }
                    SentaiFixture.Check(item, si, st, s);
                }
            }
        }

        // ------------------------------------------------------------------ B6 robot hits (P4-SEN-13)
        [Test]
        public void RobotHits()
        {
            foreach (var item in Golden.Items("sentai_squad", "robot_hits"))
            {
                var s = Fight(item);
                s.Phase = "play";
                var steps = item.Out.List("steps");
                for (int si = 0; si < steps.Count; si++)
                {
                    var st = steps[si];
                    var op = st.Get("op");
                    if (st.Has("now"))
                        s.Now = st.Get("now").GetDouble();
                    if (!Common(s, op))
                    {
                        switch (op[0].GetString())
                        {
                            case "guard":
                            {
                                var q = s.SQ[op[1].GetInt32()];
                                q.Block[op[2].GetString()!] = op[3].GetBoolean();
                                q.BlkT[op[2].GetString()!] = op[4].GetDouble();
                                break;
                            }
                            case "rhit":
                                SentaiRules.RobotHit(s, op[1].GetInt32(), op[2].GetDouble(), SentaiFixture.Vec(op[3]), op[4].GetInt32(), op[5].GetBoolean());
                                break;
                            case "arm":
                            {
                                var q = s.SQ[op[1].GetInt32()];
                                q.LastArm = PairsS(op[9]);
                                SentaiRules.ArmLands(s, op[1].GetInt32(), op[2].GetString()!, op[3].GetInt32(), op[4].GetInt32(), op[5].GetBoolean(),
                                    SentaiFixture.Vec(op[6]), SentaiFixture.Vec(op[7]), SentaiFixture.Vec(op[8]));
                                break;
                            }
                            case "act":
                            {
                                var q = s.SQ[op[1].GetInt32()];
                                q.Act = PairsS(op[4]);
                                q.BurstT = op[5].GetDouble();
                                SentaiRules.Act(s, op[1].GetInt32(), op[2].GetString()!, op[3].GetInt32());
                                break;
                            }
                            default:
                                Assert.Fail("op " + op[0]);
                                break;
                        }
                    }
                    SentaiFixture.Check(item, si, st, s);
                }
            }
        }

        /// <summary>A pilots' tick: their inputs, the pressed bits (b and not the last b).</summary>
        static GdDict<int, int> PilotInputs(SentaiState s, JsonElement ins, Dictionary<int, int> prev)
        {
            var prs = new GdDict<int, int>();
            foreach (var e in ins.EnumerateArray())
            {
                var inp = SentaiFixture.Input(s, e);
                int pid = e[0].GetInt32();
                prs[pid] = inp.B & ~(prev.TryGetValue(pid, out int pb) ? pb : 0);
                prev[pid] = inp.B;
            }
            return prs;
        }

        // ------------------------------------------------------------------ B5 robot (P4-SEN-12)
        [Test]
        public void Robot()
        {
            foreach (var item in Golden.Items("sentai_squad", "robot"))
            {
                var s = Fight(item);
                s.Phase = "play";
                var prev = new Dictionary<int, int>();
                var steps = item.Out.List("steps");
                for (int si = 0; si < steps.Count; si++)
                {
                    var st = steps[si];
                    var op = st.Get("op");
                    if (!Common(s, op))
                    {
                        switch (op[0].GetString())
                        {
                            case "tick":
                            {
                                double dt = op[1].GetDouble();
                                var prs = PilotInputs(s, op[2], prev);
                                s.Now += dt;
                                for (int k = 0; k < s.SQ.Count; k++)
                                    if (s.SQ[k].St == 2)
                                        SentaiRules.RobotTick(s, k, dt, prs);
                                break;
                            }
                            default:
                                Assert.Fail("op " + op[0]);
                                break;
                        }
                    }
                    SentaiFixture.Check(item, si, st, s);
                }
            }
        }

        // ------------------------------------------------------------------ B4 squad (P4-SEN-11)
        [Test]
        public void Squad()
        {
            foreach (var item in Golden.Items("sentai_squad", "squad"))
            {
                var s = Fight(item);
                s.Phase = "play";
                var prev = new Dictionary<int, int>();
                var steps = item.Out.List("steps");
                for (int si = 0; si < steps.Count; si++)
                {
                    var st = steps[si];
                    var op = st.Get("op");
                    if (!Common(s, op))
                    {
                        switch (op[0].GetString())
                        {
                            case "press":
                                foreach (int qid in op[2].IntList())
                                    s.SQ[op[1].GetInt32()].Press[qid] = s.Now;
                                break;
                            case "tick":
                            {
                                double dt = op[1].GetDouble();
                                var prs = PilotInputs(s, op[2], prev);
                                s.Now += dt;
                                for (int k = 0; k < s.SQ.Count; k++)
                                    SentaiRules.SquadTick(s, k, dt, prs);
                                break;
                            }
                            default:
                                Assert.Fail("op " + op[0]);
                                break;
                        }
                    }
                    SentaiFixture.Check(item, si, st, s);
                }
            }
        }

        // ------------------------------------------------------------------ B8 routing / prompts (P4-SEN-15)
        [Test]
        public void Route() => Golden.Run("sentai_squad", "route", item =>
        {
            var s = new SentaiState();
            SentaiRules.BuildCity(s, SentaiFixture.Layout(item.In.Long("lseed")));
            foreach (int i in item.In.IntList("down"))
                s.City[i].Up = false;
            var qs = new List<object>();
            foreach (var q in item.Out.List("qs"))
            {
                var a = q.Get("in");
                int pid = a[0].GetInt32();
                s.Now = a[1].GetDouble();
                var from = SentaiFixture.Vec(a[2]);
                var goal = SentaiFixture.Vec(a[3]);
                var corners = SentaiRules.Corners(from).Select(V).ToList();
                var route = V(SentaiRules.Route(s, pid, from, goal));
                var clear = SentaiRules.ClearLine(s, from, goal);
                var steer = V(SentaiRules.Steer(s, from, SentaiFixture.Vec2(a[4])));
                int near = SentaiRules.NearestBuilding(s, from);
                bool seg = SentaiRules.SegBox(SentaiFixture.Vec2(a[5]), SentaiFixture.Vec2(a[6]), SentaiFixture.Vec2(a[7]));
                object rt = s.Routes.TryGetValue(pid, out var r) ? new object[] { r.T, V(r.At) } : new object[0];
                qs.Add(new { @in = a.ToObject(), @out = new object[] { route, clear, corners, steer, near, seg, rt } });
            }
            return new { qs };
        }, Tol.Exact);

        [Test]
        public void Prompt()
        {
            foreach (var item in Golden.Items("sentai_squad", "prompt"))
            {
                var s = Fight(item);
                s.Phase = "play";
                var steps = item.Out.List("steps");
                for (int si = 0; si < steps.Count; si++)
                {
                    var st = steps[si];
                    var op = st.Get("op");
                    if (!Common(s, op))
                        Assert.Fail("op " + op[0]);
                    if (st.Has("out"))
                    {
                        var msg = SentaiRules.SendState(s);
                        s.Calls.Clear();
                        var ids = s.Bodies.Keys().Concat(new[] { 4321 }).ToList();
                        Golden.Check(item, ids.Select(pid => new object[] { pid, SentaiRules.PromptFor(msg, pid) }).ToList(), $"steps[{si}].out", Tol.Exact);
                    }
                    else
                    {
                        SentaiFixture.Check(item, si, st, s);
                    }
                }
            }
        }

        static object? Frame(SentaiInput? f) => f == null ? null : (object)new object?[] { V(f.M), V(f.R), V(f.A), f.B };

        // ------------------------------------------------------------------ B7 bots (P4-SEN-14)
        [Test]
        public void Bots()
        {
            foreach (var item in Golden.Items("sentai_squad", "bots"))
            {
                var s = Fight(item);
                s.Phase = "play";
                var steps = item.Out.List("steps");
                for (int si = 0; si < steps.Count; si++)
                {
                    var st = steps[si];
                    var op = st.Get("op");
                    if (st.Has("now"))
                        s.Now = st.Get("now").GetDouble();
                    if (Common(s, op))
                    {
                        SentaiFixture.Check(item, si, st, s);
                        continue;
                    }
                    switch (op[0].GetString())
                    {
                        case "place":
                            foreach (var e in op[1].EnumerateArray())
                            {
                                var b = s.Bodies[e[0].GetInt32()];
                                b.Pos = SentaiFixture.Vec(e[1]);
                                b.Knocked = e[2].GetDouble();
                            }
                            SentaiFixture.Check(item, si, st, s);
                            break;
                        case "bot":
                        {
                            s.Phase = op[2].GetString()!;
                            var f = SentaiRules.BotInput(s, op[1].GetInt32(), 0.0);
                            s.Phase = "play";
                            Golden.Check(item, Frame(f), $"steps[{si}].frame", Tol.Exact);
                            Golden.Check(item, new object[]
                            {
                                s.K.Select(kv => new object[] { kv.Key, kv.Value.BMode, kv.Value.BModeT }).ToList(),
                                s.Routes.Select(kv => new object[] { kv.Key, kv.Value.T, V(kv.Value.At) }).ToList(),
                            }, $"steps[{si}].brain", Tol.Exact);
                            Golden.Check(item, Calls(s), $"steps[{si}].calls", Tol.Exact);
                            break;
                        }
                        default:
                            Assert.Fail("op " + op[0]);
                            break;
                    }
                }
                var pj = item.Out.List("pj");
                Golden.Check(item, pj.Select(e => new object[] { e[0].GetInt32(), e[1].GetInt32(), e[2].GetDouble(), e[3].GetDouble(), e[4].GetDouble(),
                    SentaiRules.Jit(e[0].GetInt32(), e[1].GetInt32(), 1.25), SentaiRules.Pulse(e[2].GetDouble(), e[3].GetDouble(), e[4].GetDouble()),
                    SentaiRules.HashVector2i(e[0].GetInt32(), e[1].GetInt32()) }).ToList(), "pj", Tol.Exact);
            }
        }

        /// <summary>Whole matches: round_tick with the bots driving the fillers, people's random inputs and the fake
        /// world (logged). The state message is in the golden every 10th tick only.</summary>
        [Test]
        public void Matches()
        {
            foreach (var item in Golden.Items("sentai_squad", "matches"))
            {
                var s = SentaiFixture.Setup(item.In);
                SentaiRules.SetupRound(s, 1);
                s.Phase = "play";
                foreach (var o in item.In.List("pre"))
                    SentaiFixture.Set(s, o);
                var steps = item.Out.List("steps");
                SentaiFixture.Check(item, 0, steps[0], s);
                for (int si = 1; si < steps.Count; si++)
                {
                    var st = steps[si];
                    var op = st.Get("op");
                    SentaiFixture.World(s, op[2]);
                    foreach (var e in op[3].EnumerateArray())
                        SentaiFixture.Input(s, e);
                    SentaiRules.RoundTick(s, op[1].GetDouble());
                    if ((si - 1) % 10 != 0)
                        s.Calls.RemoveAll(c => c.Kind == SentaiCallKind.St);
                    SentaiFixture.Check(item, si, st, s);
                }
            }
        }
    }
}
