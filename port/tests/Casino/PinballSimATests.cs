// scripts/lobby/casino/pinball_sim.gd part A -> port/core/Casino/PinballSim.A.cs, against golden/pinball
// (tools/port_export/pinball.gd). Card L1-24a.
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class PinballSimATests
    {
        [Test]
        public void Math() => Golden.Run("pinball", "math", item =>
        {
            double x = item.In.Double("x");
            return new { sin = PinballSim.Sin(x), cos = PinballSim.Cos(x), mx = PinballSim.Mx(x) };
        }, Tol.Exact);

        [Test]
        public void Rand() => Golden.Run("pinball", "rand", item =>
        {
            var s = new PinballSim { Rng = item.In.Long("rng") };
            var got = new List<int>();
            foreach (int n in item.In.IntList("n"))
                got.Add(s.RandI(n));
            return new { got, rng = s.Rng };
        });

        [Test]
        public void Geometry() => Golden.Run("pinball", "geometry", item =>
        {
            PinballSim.BuildGeometry();
            PinballSim.BuildGeometry();   // a second call must not add anything
            return new { segs = PinballSim.Segs, circs = PinballSim.Circs, grid = PinballSim.Grid };
        }, Tol.Float32);

        [Test]
        public void CellAndTip() => Golden.Run("pinball", "cell_tip", item =>
        {
            var tip = PinballSim.FlipTip(item.In.Int("side"), item.In.Double("a"));
            return new { cell = PinballSim.Cell(item.In.Double("x"), item.In.Double("y")), tip = new[] { tip.X, tip.Y } };
        }, Tol.Float32);

        [Test]
        public void Fmt() => Golden.Run("pinball", "fmt", item => PinballSim.Fmt(item.In.Long("n")));

        [Test]
        public void StateRoundTrip() => Golden.Run("pinball", "state", item =>
        {
            var s = new PinballSim();
            s.FromArray((List<object?>)item.In.Get("state").ToObject()!);
            return s.ToArray();
        }, Tol.Exact);

        [Test]
        public void FreshState() => Golden.Run("pinball", "state", item =>
        {
            if (item.Id != "state fresh")
                return Golden.Select(item.Out, "").ToObject();   // only the fresh item is checked here
            return new PinballSim().ToArray();
        }, Tol.Exact);
    }
}
