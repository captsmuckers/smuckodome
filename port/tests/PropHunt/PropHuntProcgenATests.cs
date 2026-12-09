// games/prop_hunt/procgen.gd part A (tables, _init, clusters, plan, is_home, obb_overlap, count_spots)
// -> port/core/PropHunt/PropHuntProcgen.cs, against golden/prop_hunt (tools/port_export/prop_hunt.gd).
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.PropHunt;
using SmuckoDome.Core.Tests.Harness;
using static SmuckoDome.Core.Tests.PropHunt.PropHuntGolden;

namespace SmuckoDome.Core.Tests.PropHunt
{
    public class PropHuntProcgenATests
    {
        [Test]
        public void House() => Golden.Run("prop_hunt", "house", item =>
        {
            var pg = Make();
            return new
            {
                fixtures = pg.CurFixtures.Select(Fix).ToList(),
                walls = pg.CurWalls.Select(Rect).ToList(),
                keep_strict = pg.KeepStrict.Select(Rect).ToList(),
                points = pg.Points.Select(V3).ToList(),
                classic = Rows(pg.Classic),
                sizes = pg.Sizes.Select(V2).ToList(),
                clusters = pg.Clusters.Select(c => new { m = c.M, mode = c.Mode, line = c.Line, group = c.Group }).ToList(),
                spots_classic = pg.SpotsClassic,
                cell = pg.Cell,
            };
        }, Tol.Exact);

        [Test]
        public void Rooms() => Golden.Run("prop_hunt", "rooms", item =>
        {
            double x = item.In.Double("x"), z = item.In.Double("z");
            return new { room = PropHuntProcgen.RoomOf(x, z), region = PropHuntProcgen.RegionOf(x, z) };
        });

        [Test]
        public void Obb() => Golden.Run("prop_hunt", "obb", item =>
            PropHuntProcgen.ObbOverlap(V2In(item.In.Get("c1")), V2In(item.In.Get("h1")), item.In.Double("y1"),
                V2In(item.In.Get("c2")), V2In(item.In.Get("h2")), item.In.Double("y2"), item.In.Double("gap")));

        [Test]
        public void CountSpots() => Golden.Run("prop_hunt", "count_spots", item =>
            PropHuntProcgen.CountSpots(RowsIn(item.In.Get("rows"))));

        [Test]
        public void PlanOk() => Golden.Run("prop_hunt", "plan_ok", item =>
            PropHuntProcgen.PlanOk(item.In.Get("plan").ValueKind == System.Text.Json.JsonValueKind.Null ? null : item.In.IntList("plan")));

        [Test]
        public void PlanGeom() => Golden.Run("prop_hunt", "plan_geom", item =>
        {
            var plan = item.In.IntList("plan");
            var xfs = new List<object>();
            var moved = new List<object>();
            var given = item.Out.Get("move_pt").EnumerateArray().ToList();
            for (int gi = 0; gi < PropHuntProcgen.Groups.Length; gi++)
            {
                var xf = PropHuntProcgen.GroupXf(plan, gi);
                xfs.Add(new { pivot = V2(xf.Pivot), to = V2(xf.To), turn = xf.Turn });
                // the random points p are inputs (the export wrote them into "out" next to their results q)
                moved.Add(given[gi].EnumerateArray().Select(pq => (object)new
                {
                    p = V2(V2In(pq.Get("p"))),
                    q = V2(PropHuntProcgen.MovePt(xf, V2In(pq.Get("p")))),
                }).ToList());
            }
            return new
            {
                xf = xfs,
                move_pt = moved,
                fixtures = PropHuntProcgen.PlanFixtures(plan).Select(Fix).ToList(),
                inner_walls = PropHuntProcgen.InnerWalls(plan).Select(w => new[] { w.X, w.Z0, w.Z1 }).ToList(),
                doors = PropHuntProcgen.Doors(plan).Select(V2).ToList(),
            };
        }, Tol.Exact);

        [Test]
        public void UsePlan()
        {
            var pg = Make();
            Golden.Run("prop_hunt", "use_plan", item =>
            {
                pg.UsePlan(item.In.IntList("plan"));
                return State(pg);
            }, Tol.Exact);
        }

        [Test]
        public void GenPlan()
        {
            var pg = Make();
            Golden.Run("prop_hunt", "gen_plan", item => pg.GenPlan(item.In.Long("s"), item.In.Int("att")));
        }

        [Test]
        public void GroupFoot()
        {
            var pg = Make();
            Golden.Run("prop_hunt", "group_foot", item =>
            {
                var plan = item.In.IntList("plan");
                pg.UsePlan(plan);
                var per = new List<object>();
                int ng = PropHuntProcgen.Groups.Length;
                for (int gi = 0; gi < ng; gi++)
                {
                    var fp = pg.GroupFoot(plan, gi);
                    var other = pg.GroupFoot(plan, (gi + 1) % ng);
                    per.Add(new
                    {
                        foot = Feet(fp),
                        fits = pg.GroupFits(fp, new List<Foot>()),
                        fits_home = pg.GroupFits(fp, new List<Foot>(), true),
                        fits_vs_next = pg.GroupFits(fp, other),
                    });
                }
                return per;
            }, Tol.Exact);
        }

        [Test]
        public void IsHome()
        {
            var pg = Make();
            Golden.Run("prop_hunt", "is_home", item => pg.IsHome(item.In.Double("x"), item.In.Double("z")));
        }
    }
}
