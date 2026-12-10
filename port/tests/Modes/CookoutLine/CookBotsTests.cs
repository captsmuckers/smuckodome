// games/cookout_line/game.gd bot helpers (P4-CL-05, part) -> port/core/Modes/CookoutLine/CookBots.cs,
// against golden/cookout_line/bots_nav (tools/port_export/cookout_line.gd).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.CookoutLine;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.Tests.Modes;

namespace SmuckoDome.Core.Tests.Modes.CookoutLine
{
    public class CookBotsTests
    {
        static double[] V(Vector3 v) => new double[] { v.X, v.Y, v.Z };

        [Test]
        public void Crew() => Golden.Run("cookout_line", "bots_crew", item =>
        {
            var s = new CkState { RoundN = item.In.Int("round_n") };
            var r = new CkRoster();
            foreach (var row in item.In.List("roster"))
            {
                int pid = row[0].GetInt32();
                r.Bodies[pid] = new CkBody { Pid = pid, PName = "C" + pid, Pos = ModeJson.Vec(row[2]) };
                r.Teams[pid] = row[1].GetInt32();
                if (row[3].GetBoolean())
                    s.Bm[pid] = new CookBotBrain();
            }
            var trs = item.In.List("trays");
            for (int t = 0; t < 2; t++)
            {
                s.Trays[t] = new List<int>();
                int slot = 0;
                foreach (var id in trs[t].EnumerateArray())
                {
                    int eid = id.GetInt32();
                    s.Trays[t].Add(eid);
                    if (eid >= 0)
                        s.Ents[eid] = new CkEnt { Eid = eid, Kind = "tray", Team = t, Slot = slot };
                    slot++;
                }
            }
            var bds = item.In.List("boards");
            for (int t = 0; t < 2; t++)
                s.Boards[t] = bds[t].EnumerateArray().Select(o => new CkSlot { Name = o[0].GetString(), Mid = o[1].EnumerateArray().Select(x => x.GetString()!).ToList(), Born = o[2].GetDouble() }).ToList();
            foreach (var o in item.In.List("orders"))
                s.TrayOrder[o[0].GetInt32()] = o[1].GetString()!;
            foreach (var e in item.In.List("ents"))
            {
                var ent = new CkEnt { Eid = e[0].GetInt32(), Kind = e[1].GetString()!, State = e[2].GetInt32(), Pos = ModeJson.Vec(e[3]) };
                s.Ents[ent.Eid] = ent;
                s.Ings[ent.Eid] = 0.0;
            }
            var towers = item.In.List("towers");
            var per = new List<object>();
            int k = 0;
            foreach (var row in item.In.List("roster"))
            {
                int pid = row[0].GetInt32();
                var tray = CookBots.BotTray(s, r, pid);
                var tower = towers[k++].EnumerateArray().Select(x => x.GetString()!).ToList();
                var fit = CookBots.FitOrderBot(s, r, tower, pid);
                per.Add(new object[] { pid, tray?.Eid ?? -1, CookBots.Crew(s, r, pid, tray), CookBots.CrewRole(s, r, pid, tray),
                    CookBots.CrewSize(s, r, pid, tray), fit });
            }
            var any = new List<object>();
            for (int t = 0; t < 2; t++)
                foreach (int id in s.Trays[t])
                {
                    var tr = s.Ents.Get(id, null!);
                    any.Add(new object[] { id, tr != null ? CookBots.CrewAny(s, r, tr) : -9 });
                }
            return new { per, any };
        });

        [Test]
        public void Nav() => Golden.Run("cookout_line", "bots_nav", item =>
        {
            switch (item.In.Str("kind"))
            {
                case "nav":
                    return (object)new { way = V(CookBots.Nav(ModeJson.Vec(item.In.Get("a")), ModeJson.Vec(item.In.Get("b")))) };
                case "aim":
                {
                    var f = CookBots.AimAt(ModeJson.Vec(item.In.Get("p")), ModeJson.Vec(item.In.Get("at")), item.In.Int("b"));
                    return new { m = ModeJson.V2(f.Move), a = V(f.Aim), b = (int)f.Held };
                }
                case "walk":
                {
                    var g = new GodotGlobalRandom(item.In.Long("seed"));
                    var pos = ModeJson.Vec(item.In.Get("start"));
                    var bm = new CookBotBrain { Pos = pos, PosT = item.In.Double("t0"), SideT = 0.0 };
                    var aimFlat = ModeJson.Vec(item.In.Get("aim_flat"));
                    var steps = new List<object>();
                    foreach (var op in item.In.List("ops"))
                    {
                        var f = CookBots.Walk(ModeJson.Vec(op[1]), aimFlat, op[5].GetBoolean(), bm, op[0].GetDouble(), ModeJson.Vec(op[2]),
                            op[3].GetDouble(), ModeJson.Vec(op[4]), g);
                        steps.Add(new { m = ModeJson.V2(f.Move), a = V(f.Aim), b = (int)f.Held, bm = new object[] { V(bm.Pos), bm.PosT, bm.SideT, bm.SideDir } });
                    }
                    return new { steps };
                }
                default:
                {
                    var s = new CkState { Clock = item.In.Double("clock") };
                    var r = new CkRoster();
                    int pid = item.In.Int("pid");
                    r.Teams[pid] = item.In.Int("team");
                    foreach (var e in item.In.List("ents"))
                    {
                        var ent = new CkEnt { Eid = e[0].GetInt32(), Kind = e[1].GetString()!, State = e[2].GetInt32(), Pos = ModeJson.Vec(e[3]),
                            OnTray = e[4].GetBoolean(), Grabbers = e[5].GetInt32(), From = e[6].GetInt32(), PlacedBy = e[7].GetInt32(),
                            LastToucher = e[8].GetInt32() };
                        s.Ents[ent.Eid] = ent;
                        s.Ings[ent.Eid] = 0.0;
                    }
                    var bm = new CookBotBrain();
                    foreach (var b in item.In.List("ban"))
                        bm.Ban[b[0].GetInt32()] = b[1].GetDouble();
                    var best = CookBots.NearestIng(s, r, pid, ModeJson.Vec(item.In.Get("p")), item.In.Str("want"), item.In.Int("stage"), bm,
                        item.In.Bool("own"), item.In.Int("mine"));
                    return new { eid = best?.Eid ?? -1, spots = new[] { V(CookBots.GrillSpot(s, 0)), V(CookBots.GrillSpot(s, 1)) } };
                }
            }
        }, Tol.Exact);
    }
}
