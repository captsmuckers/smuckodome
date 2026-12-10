// games/critter_court/game.gd groups A1-A4 (port/PHASE4.md P4-CC-02..05) -> port/core/Modes/CritterCourt/CourtRules.*.cs,
// against golden/cc_rules (tools/port_export/cc_rules.gd, the shared fakes in tools/port_export/_cc_src.gd).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.CritterCourt;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.Tests.Modes;
using C = SmuckoDome.Core.Modes.CritterCourt.CourtRules;

namespace SmuckoDome.Core.Tests.Modes.CritterCourt
{
    public class CcRulesATests
    {
        static double[] V(Vector3 v) => new double[] { v.X, v.Y, v.Z };

        // ------------------------------------------------------------ A1 (P4-CC-02)

        [Test]
        public void Court() => Golden.Run("cc_rules", "court", item =>
        {
            var i = item.In;
            switch (i.Str("kind"))
            {
                case "solo":
                    return (object)new { solo = C.SoloLab(i.Str("lab")) };
                case "spawn_data":
                {
                    var r = new CcRoster();
                    foreach (var row in i.List("roster"))
                        if (row[2].GetBoolean())
                            r.Bodies[row[0].GetInt32()] = new CcBody { Pid = row[0].GetInt32(), Team = row[1].GetInt32() };
                    foreach (var kv in i.List("teams"))
                        r.Teams[kv[0].GetInt32()] = kv[1].GetInt32();
                    int pid = i.Int("pid");
                    if (i.Get("plan").ValueKind != System.Text.Json.JsonValueKind.Null)
                        r.TeamPlan[pid] = i.Int("plan");
                    if (i.Bool("peer"))
                        r.Peers.Add(pid);
                    var bots = i.IntList("bots");
                    var (team, hat) = C.SpawnData(r, bots, pid);
                    return new { team, hat = new double[] { hat.R, hat.G, hat.B }, teams = r.Teams.Select(kv => new object[] { kv.Key, kv.Value }).ToList() };
                }
                case "points":
                {
                    var s = new CcState { Lab = i.Str("lab"), SizeI = i.Int("size_i"), PenT = i.Double("pen_t") };
                    var g = new GodotGlobalRandom(i.Long("seed"));
                    var pts = new List<double[]>();
                    for (int t = 0; t < 2; t++)
                    {
                        pts.Add(V(C.DropPoint(s, t, g)));
                        pts.Add(V(C.LadderPoint(s, t, g)));
                    }
                    return new { pts };
                }
                default:
                {
                    var s = new CcState { RoundN = i.Int("round_n"), CcOt = i.Bool("ot"), Phase = i.Str("phase") };
                    var r = new CcRoster();
                    foreach (var row in i.List("rows"))
                    {
                        int pid = row[0].GetInt32();
                        int t = row[1].GetInt32();
                        if (row[3].GetBoolean())
                        {
                            r.Bodies[pid] = new CcBody { Pid = pid, Team = t, PName = row[2].GetString()! };
                            if (t != 2)
                                r.Teams[pid] = t;
                        }
                        if (row[4].GetBoolean())
                            r.NetNames[pid] = "Net" + pid;
                        if (row[6].GetBoolean())
                            C.Ensure(s, pid).Form = row[5].GetInt32();
                    }
                    var names = new[] { 30, 31, 32, 940, 941, 99 }.Select(p => C.PNameOf(r, p)).ToList();
                    var h = C.Hud(s, r);
                    var hud = new Dictionary<string, object>();
                    if (h.Bars != null)
                        hud["bars"] = h.Bars.Select(b => new Dictionary<string, object>
                            { ["text"] = b.Text, ["v"] = b.V, ["c"] = new double[] { b.C.R, b.C.G, b.C.B, b.C.A } }).ToList();
                    if (h.Center != null)
                        hud["center"] = h.Center;
                    return new { names, hud, lines = C.RoundLines(), ps = s.Ps.Keys() };
                }
            }
        });

        // ------------------------------------------------------------ A2 (P4-CC-03)

        [Test]
        public void FireGeom() => Golden.Run("cc_rules", "fire_geom", item =>
        {
            var i = item.In;
            if (i.Str("kind") == "seg")
            {
                var p = i.List("p").Select(ModeJson.Vec).ToList();
                var (ps, qt) = C.ClosestPointsBetweenSegments(p[0], p[1], p[2], p[3]);
                return (object)new { dist = C.SegSegDist(p[0], p[1], p[2], p[3]), ps = V(ps), qt = V(qt), cp = V(C.ClosestPointToSegment(p[2], p[0], p[1])) };
            }
            var b = new CcBody { Pid = 30, Pos = ModeJson.Vec(i.Get("pos")), Up = ModeJson.Vec(i.Get("up")) };
            var st = new CcPlayer { Form = i.Int("form") };
            var (lo, hi) = C.Axis(b, st);
            return new { ax = new[] { V(lo), V(hi) }, muzzle = V(C.Muzzle(b)) };
        }, Tol.Exact);

        /// <summary>The A ops (each later card adds its own).</summary>
        internal static void ExecA(CcCtx c, System.Text.Json.JsonElement op)
        {
            switch (op.Str("k"))
            {
                case "golds":
                    C.TickGolds(c);
                    break;
                case "fire":
                {
                    int pid = op.Int("pid");
                    C.Fire(c, c.R.Bodies[pid], C.Ensure(c.S, pid));
                    break;
                }
                case "set":
                    CcSession.Set(c, op);
                    break;
                default:
                    ExecA2(c, op);
                    break;
            }
        }

        [Test]
        public void Fire() => Golden.Run("cc_rules", "fire", item => CcSession.Run(item, ExecA), Tol.Exact);

        // ------------------------------------------------------------ A3 (P4-CC-04)

        static void ExecA2(CcCtx c, System.Text.Json.JsonElement op)
        {
            switch (op.Str("k"))
            {
                case "launch":
                    C.Launch(c, op.Int("by"), ModeJson.Vec(op.Get("pos")), ModeJson.Vec(op.Get("vel")), op.Int("team"), op.Bool("gold"),
                        op.Bool("soft"));
                    break;
                case "explode":
                {
                    var at = ModeJson.Vec(op.Get("at"));
                    var r = new CcRocket { Id = 999, Pos = at, Vel = Vector3.Zero, Team = op.Int("team"), By = op.Int("by"), T = 0.0,
                        Gold = op.Bool("gold"), Soft = op.Bool("soft") };
                    C.Explode(c, r, at, c.R.Body(op.Int("direct")));
                    break;
                }
                case "rockets":
                {
                    double dt = op.Double("dt");
                    c.S.Clock += dt;
                    C.TickRockets(c, dt);
                    break;
                }
                default:
                    ExecA3(c, op);
                    break;
            }
        }

        // ------------------------------------------------------------ A4 (P4-CC-05)

        static void ExecA3(CcCtx c, System.Text.Json.JsonElement op)
        {
            var s = c.S;
            switch (op.Str("k"))
            {
                case "setup":
                    C.SetupRound(c, op.Int("n"));
                    break;
                case "tick":
                {
                    double dt = op.Double("dt");
                    s.Clock += dt;
                    s.RoundLeft -= dt;
                    C.RoundTick(c, dt);
                    break;
                }
                case "buzz":
                    s.RoundLeft = 0.0;
                    C.EndRound(c, C.TimeoutWinners(s, c.R));
                    break;
                default:
                    throw new System.ArgumentException("op " + op.Str("k"));
            }
        }

        [Test]
        public void Rounds() => Golden.Run("cc_rules", "rounds", item => CcSession.Run(item, ExecA), Tol.Exact);

        [Test]
        public void Rockets() => Golden.Run("cc_rules", "rockets", item => CcSession.Run(item, ExecA), Tol.Exact);
    }
}
