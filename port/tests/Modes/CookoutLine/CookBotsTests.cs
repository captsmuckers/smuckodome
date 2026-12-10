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
