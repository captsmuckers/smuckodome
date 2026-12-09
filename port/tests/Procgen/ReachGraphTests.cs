// scripts/procgen/reach.gd:262-590 (card L1-18b) -> port/core/Procgen/Reach.Graph.cs, against golden/reach/graphs,
// fastest, staircase (tools/port_export/reach.gd). The limits come from the golden input, so this card does not depend
// on card L1-18a's tables (only on its small helpers: RectGap, Contains, JumpGap, LongGap, Runway, MoveOf, LerpTab).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Procgen;
using SmuckoDome.Core.Tests.Harness;
using static SmuckoDome.Core.Tests.Procgen.ReachTestData;

namespace SmuckoDome.Core.Tests.Procgen
{
    public class ReachGraphTests
    {
        static (List<ReachSurface>, List<ReachClimb>, List<ReachGoal>) Level(JsonElement lv) => (
            lv.List("surfaces").Select(s => new ReachSurface { R = Rect(s.Get("r")), Y = s.Double("y"), Y0 = s.Double("y0") }).ToList(),
            lv.List("climbs").Select(c => new ReachClimb { R = Rect(c.Get("r")), Y0 = c.Double("y0"), Y1 = c.Double("y1") }).ToList(),
            lv.List("goals").Select(g => new ReachGoal { R = Rect(g.Get("r")), Y = g.Double("y") }).ToList());

        static object Graph(ReachGraph g) => new
        {
            adj = g.Adj.Select(es => es.Select(e => new object[] { e.To, e.Kind, e.Move, e.D }).ToList()).ToList(),
            lvl = g.Lvl,
            lo = g.Lo,
            pos = g.Pos.Select(p => new[] { p.X, p.Y, p.Z }).ToList(),
            S = g.S,
            C = g.C,
            G = g.G,
        };

        static object Res(ReachSearch r) => new { dist = r.Dist, prev = r.Prev, how = r.How };

        static ReachEdge Edge(JsonElement e) => new ReachEdge(e.Int(0), e.Str(1), e.Str(2), e.Double(3));

        static object Route(ReachRoute? r) => r == null
            ? (object)new Dictionary<string, object>()
            : new { t = r.T, nodes = r.Nodes, moves = r.Moves, goal = r.Goal };

        [Test]
        public void Graphs() => Golden.Run("reach", "graphs", item =>
        {
            var (s, c, gl) = Level(item.In.Get("level"));
            ReachLimits l = Limits(item.In.Get("limits"));
            ReachGraph g = Reach.Build(s, c, gl, l);
            var starts = item.In.IntList("starts");
            var ml = item.In.Get("min_lvl");
            double minLvl = ml.ValueKind == JsonValueKind.String ? double.NegativeInfinity : ml.GetDouble();
            ReachSearch res = Reach.Search(g, starts);
            var probe = item.In.IntList("probe_nodes").Select(node =>
            {
                var kinds = Reach.PathKinds(res, node);
                return new { kinds, nodes = Reach.PathNodes(res, node), staircase = Reach.IsStaircase(kinds) };
            }).ToList();
            var links = item.In.List("links").Select(x =>
            {
                int u = x.Int("u");
                ReachEdge e = Edge(x.Get("e"));
                return new[] { Reach.LinkTime(g, u, e, false), Reach.LinkTime(g, u, e, true), Reach.LinkTime(g, u, e, true, new Vector3(1.5f, 0, -2.5f)) };
            }).ToList();
            return new
            {
                graph = Graph(g),
                search = Res(res),
                search_min = Res(Reach.Search(g, starts, minLvl)),
                search_skip_hard = Res(Reach.Search(g, starts, double.NegativeInfinity, Reach.Hard)),
                hard_count = Reach.HardCount(g, starts),
                probe,
                link_time = links,
            };
        });

        [Test]
        public void Fastest() => Golden.Run("reach", "fastest", item =>
        {
            var (s, c, gl) = Level(item.In.Get("level"));
            ReachGraph g = Reach.Build(s, c, gl, Limits(item.In.Get("limits")));
            var runs = item.In.List("runs").Select(r =>
            {
                var sp = r.DoubleList("start_pos");
                return Route(Reach.Fastest(g, 0, new Vector3((float)sp[0], (float)sp[1], (float)sp[2]), r.Bool("sprint"),
                    r.Int("h_min"), r.Int("h_max"), r.StrList("skip"), r.Int("goal")));
            }).ToList();
            return new { runs };
        });

        [Test]
        public void Staircase() => Golden.Run("reach", "staircase", item => Reach.IsStaircase(item.In.StrList("kinds")));
    }
}
