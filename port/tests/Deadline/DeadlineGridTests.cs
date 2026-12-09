// games/deadline/grid.gd (+ floor.gd grid helpers) -> port/core/Deadline/Grid.cs, Floor.cs, against golden/deadline
// (tools/port_export/deadline.gd). Card L1-36 (57b). Floor.cs (data + cell helpers) is already ported: the
// FloorHelpers test guards it; the card fills Grid.cs.
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Deadline
{
    public class DeadlineGridTests
    {
        static float[] V2(Vector2 v) => new[] { v.X, v.Y };

        static Grid WithDoors(List<int> doors)
        {
            var g = new Grid();
            foreach (int d in doors)
                g.SetDoor(d, true);
            return g;
        }

        [Test]
        public void FloorHelpers() => Golden.Run("deadline", "floor", item =>
        {
            if (item.In.Has("blocks"))
                return new { blocks = Floor.AllBlocks() };
            if (item.In.Has("c"))
                return new { center = V2(Floor.Center(item.In.Int("c"))) };
            double x = item.In.Double("x"), z = item.In.Double("z");
            return new { cell = Floor.CellAt(x, z), room = Floor.RoomAt(x, z) };
        }, Tol.Exact);

        [Test]
        public void Build() => Golden.Run("deadline", "build", item =>
        {
            var g = new Grid();
            return new { room = g.Room, open = g.Open, door_edges = g.DoorEdges };
        });

        [Test]
        public void Doors() => Golden.Run("deadline", "doors", item =>
        {
            var g = new Grid();
            foreach (var op in item.In.List("ops"))
                g.SetDoor(op.Int(0), op[1].GetBoolean());
            var wk = new List<bool>();
            foreach (int c in new[] { 0, 100, 1000, 1500, 2000, 2400, 2500, 3000, 3700, 4000, Floor.CellAt(0.5, 18.5) })
                wk.Add(g.Walkable(c));
            return new { open = g.Open, walkable = wk, walkable_neg = g.Walkable(-1) };
        });

        [Test]
        public void Bfs() => Golden.Run("deadline", "bfs", item =>
            WithDoors(item.In.IntList("doors")).Bfs(item.In.IntList("sources")));

        [Test]
        public void Downhill() => Golden.Run("deadline", "downhill", item =>
        {
            var g = WithDoors(item.In.IntList("doors"));
            var dist = g.Bfs(item.In.IntList("sources"));
            var got = new List<float[]>();
            foreach (var p in item.In.List("points"))
                got.Add(V2(g.Downhill(dist, p.Double(0), p.Double(1))));
            return got;
        }, Tol.Float32);

        [Test]
        public void Slide() => Golden.Run("deadline", "slide", item =>
        {
            var g = WithDoors(item.In.IntList("doors"));
            var got = new List<float[]>();
            foreach (var op in item.In.List("ops"))
            {
                Vector2 v = op[5].GetBoolean()
                    ? g.Slide(op.Double(0), op.Double(1), op.Double(2), op.Double(3))
                    : g.Slide(op.Double(0), op.Double(1), op.Double(2), op.Double(3), op.Double(4));
                got.Add(V2(v));
            }
            return got;
        }, Tol.Float32);
    }
}
