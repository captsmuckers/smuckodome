// games/artillery/sim.gd -> port/core/Artillery/Sim.cs (card L1-07), against golden/artillery/sim_*.json
// (tools/port_export/artillery.gd). Terrains come from Terrain.Generate (cards L1-08a/b, ported before this one).
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Artillery;
using SmuckoDome.Core.Tests.Harness;
using static SmuckoDome.Core.Tests.Artillery.ArtilleryGolden;

namespace SmuckoDome.Core.Tests.Artillery
{
    public class SimTests
    {
        static Terrain Map(GoldenItem item) => Generated(item.In.Str("map"), item.In.Long("seed"), item.In.Int("squads"));

        static Vector2 Vec(System.Text.Json.JsonElement e) => new Vector2((float)e[0].GetDouble(), (float)e[1].GetDouble());

        static List<Unit> Units(GoldenItem item)
        {
            var list = new List<Unit>();
            foreach (var u in item.In.List("units"))
                list.Add(new Unit { Id = u.Int("id"), X = u.Double("x"), Y = u.Double("y"), Alive = u.Bool("alive") });
            return list;
        }

        [Test]
        public void Probe() => Golden.Run("artillery", "sim_probe", item =>
        {
            var t = Map(item);
            double x = item.In.Double("x"), y = item.In.Double("y");
            double sb = Sim.SurfaceBelow(t, x, y, item.In.Double("drop"));
            return new { fits = Sim.Fits(t, x, y), supported = Sim.Supported(t, x, y), surface_below = double.IsNaN(sb) ? (double?)null : sb };
        }, Tol.Exact);

        [Test]
        public void Units() => Golden.Run("artillery", "sim_units", item =>
        {
            var t = Map(item);
            var st = item.In.Get("start");
            var u = new Unit { Id = 1, X = st.Double("x"), Y = st.Double("y"), Ground = st.Bool("ground"), Facing = st.Int("facing") };
            var states = new List<object?>();
            foreach (var step in item.In.List("ops"))
            {
                var op = step[0];
                switch (op.Str(0))
                {
                    case "jump": Sim.DoJump(u, op[1].GetBoolean()); break;
                    case "knock": Sim.Knock(u, new Vector2((float)op.Double(1), (float)op.Double(2))); break;
                    case "jet": u.Jet = true; u.Fuel = op.Double(1); break;
                }
                int dmg = Sim.StepUnit(t, u, step.Int(1), Vec(step[2]), Sim.DT);
                states.Add(new object[] { u.X, u.Y, u.Vx, u.Vy, u.Ground, u.Facing, u.Walking, u.Jet, u.Fuel, u.Flew, u.RestT, dmg });
            }
            return states;
        }, Tol.Exact);

        [Test]
        public void Predict() => Golden.Run("artillery", "sim_predict", item =>
        {
            var r = Sim.Predict(Map(item), item.In.Double("x"), item.In.Double("y"), Vec(item.In.Get("v")), item.In.Double("wind"),
                item.In.Double("wind_k"), item.In.Double("bounce"), item.In.Double("fuse"), Terrain.Sea0, Units(item),
                item.In.Int("owner"), item.In.Double("max_t"), item.In.Double("step"));
            return new { p = V2(r.P), t = r.T, how = r.How };
        }, Tol.Exact);

        [Test]
        public void ShotSteps() => Golden.Run("artillery", "sim_shot_steps", item =>
        {
            var t = Map(item);
            var st = item.In.Get("start");
            var s = new Shot { X = st.Double("x"), Y = st.Double("y"), Vx = st.Double("vx"), Vy = st.Double("vy"), Bounce = st.Double("bounce"),
                Fuse = st.Double("fuse"), WindK = 1.0, HitsUnits = false };
            var steps = new List<object?>();
            for (int i = 0; i < 400; i++)
            {
                string res = Sim.StepShot(t, s, item.In.Double("wind"), Terrain.Sea0, new List<Unit>(), Sim.DT);
                steps.Add(new object[] { s.X, s.Y, s.Vx, s.Vy, s.Resting, res });
                if (res != "")
                    break;
            }
            return steps;
        }, Tol.Exact);

        [Test]
        public void Trace() => Golden.Run("artillery", "sim_trace", item =>
        {
            var r = Sim.Trace(Map(item), Vec(item.In.Get("from")), Vec(item.In.Get("dir")), item.In.Double("length"), Units(item), item.In.Int("owner"));
            return new { p = V2(r.P), unit = r.Unit, miss = r.Miss };
        }, Tol.Exact);

        [Test]
        public void Blast() => Golden.Run("artillery", "sim_blast", item =>
        {
            var u = new Unit { X = item.In.Double("x"), Y = item.In.Double("y"), Alive = true };
            var (dmg, knock) = Sim.BlastOn(u, Vec(item.In.Get("c")), item.In.Double("r"), item.In.Int("dmg"), item.In.Double("knock"));
            return new { dmg, knock = V2(knock) };
        }, Tol.Exact);

        [Test]
        public void UnitHelpers()
        {
            var u = new Unit { X = 1.25, Y = 2.5 };
            Assert.AreEqual(new Vector2(1.25f, 3.1f), u.Center());
            Assert.IsTrue(u.AtRest());
            u.Walking = true;
            Assert.IsFalse(u.AtRest());
            u.Alive = false;
            Assert.IsTrue(u.AtRest());
            var dead = new Unit { Alive = false, Ground = true };
            Sim.DoJump(dead, false);
            Sim.Knock(dead, new Vector2(3, 3));
            Assert.AreEqual(0.0, dead.Vx);
            Assert.AreEqual(0, Sim.StepUnit(Generated("test", 0, 2), dead, 1, Vector2.Zero, Sim.DT));
        }
    }
}
