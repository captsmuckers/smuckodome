// games/grandmas_nap/game.gd bots (P4-GN-06) -> port/core/Modes/GrandmasNap/NapBots.cs,
// against golden/grandmas_nap_rules/bots (tools/port_export/grandmas_nap_rules.gd).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.GrandmasNap;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.Tests.Modes;

namespace SmuckoDome.Core.Tests.Modes.GrandmasNap
{
    public class NapBotsTests
    {
        static double[] V(Vector3 v) => new double[] { v.X, v.Y, v.Z };

        static List<object[]> Brains(NapState s) => s.Bs.Select(kv =>
        {
            var b = kv.Value;
            return new object[] { kv.Key, b.HasRoute, b.Route, b.I, b.Dir, V(b.Last), b.StkT, b.DetourT, V(b.Detour), b.SeenT, b.Lapse,
                b.HasNext, b.Next, b.WatchT, b.WatchI };
        }).ToList();

        [Test]
        public void Bots() => Golden.Run("grandmas_nap_rules", "bots", item =>
        {
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            var r = new NapRoster();
            var s = new NapState { RoundLeft = 80.0 };
            var skill = new Dictionary<int, double>();
            var reaction = new Dictionary<int, double>();
            int nIt = item.In.Int("its");
            for (int k = 0; k < nIt; k++)
            {
                int pid = 10 + k;
                r.Everyone.Add(pid);
                s.Its.Add(pid);
                r.Bodies[pid] = new NapBody { Pid = pid, PName = "Gran" + k, Pos = NapRules.Seats[k] + GdVec.Up };
                reaction[pid] = 0.4;
            }
            foreach (var row in item.In.List("roster"))
            {
                int pid = row[0].GetInt32();
                r.Everyone.Add(pid);
                r.Bodies[pid] = new NapBody { Pid = pid, PName = "Kid" + (pid - 30), Pos = ModeJson.Vec(row[1]) };
                skill[pid] = row[2].GetDouble();
                reaction[pid] = row[3].GetDouble();
            }
            var ev = new NapEvents();
            NapRules.SetupRound(s, r, () => 600, ev);
            s.KitchenSafe = item.In.Int("kitchen_safe");
            s.Lab = item.In.Str("lab");
            double now = 0.0;
            var steps = new List<object>();
            foreach (var op in item.In.List("ops"))
            {
                now += 1.0 / 60.0;
                s.Now += 1.0 / 60.0;
                if (op.Str(0) == "world")
                {
                    foreach (var st in op[1].EnumerateArray())
                    {
                        var it = s.It[st[0].GetInt32()];
                        it.St = st[1].GetString()!;
                        it.Yaw = st[2].GetDouble();
                        it.LookT = st[3].GetDouble();
                        it.Cane = st[4].GetDouble();
                        it.Heard = st[5].EnumerateArray().Select(h => new NapHeard(h[0].GetDouble(), ModeJson.Vec(h[1]), h[2].GetString()!)).ToList();
                    }
                    foreach (var mv in op[2].EnumerateArray())
                    {
                        var p = r.Bodies[mv[0].GetInt32()];
                        p.Pos = ModeJson.Vec(mv[1]);
                        p.Knocked = mv[2].GetDouble();
                        int eid = mv[3].GetInt32();
                        if (eid != 0 && !s.CookieEnts.Has(eid))
                        {
                            s.CookieEnts[eid] = new NapCookie { Eid = eid, Pos = p.Pos + new Vector3(0, 0.5f, 0), Grabbers = 1 };
                            s.Cookies.Add(eid);
                        }
                        p.GrabCookie = eid;
                    }
                    s.Phase = op.Str(3);
                    steps.Add(new { frame = (object?)null, brains = Brains(s) });
                    continue;
                }
                int bp = op.Int(1);
                r.Bodies[bp].Pos = ModeJson.Vec(op[3]);
                var fr = NapBots.BotInput(s, r, bp, op[2].GetDouble(), pid => skill.TryGetValue(pid, out var v) ? v : 0.5,
                    pid => reaction.TryGetValue(pid, out var v) ? v : 0.3, g);
                steps.Add(new { frame = ModeJson.Frame(fr), brains = Brains(s) });
            }
            return new { steps };
        }, Tol.Exact);
    }
}
