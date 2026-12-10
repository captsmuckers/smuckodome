// P4-ELV-02: scripts/modes/elevator.gd pure part B (winner, sudden death, the weight tilt and platform pose, the tile
// timers, the free fall) -> port/core/Modes/Elevator/ElevatorRules.cs, against golden/elevator.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Modes.Elevator;
using SmuckoDome.Core.Tests.Harness;
using static SmuckoDome.Core.Tests.Modes.Elevator.ElevatorKit;

namespace SmuckoDome.Core.Tests.Modes.Elevator
{
    public class ElevatorRulesBTests
    {
        [Test]
        public void Winner() => Golden.Run("elevator", "winner", item =>
        {
            var m = Mode(item.In.Int("n"));
            m.Begun = item.In.Bool("begun");
            m.StartedWith = item.In.Int("started_with");
            m.Landed = item.In.Bool("landed");
            m.SettleT = item.In.Double("settle_t");
            m.T = item.In.Double("t");
            m.FloorN = item.In.Int("floor_n");
            m.Alive.Clear();
            foreach (int p in item.In.IntList("alive"))
                m.Alive[p] = true;
            foreach (var r in item.In.List("fell_t"))
                m.FellT[r[0].GetInt32()] = r[1].GetDouble();
            foreach (var r in item.In.List("last_pos"))
                m.LastPos[r[0].GetInt32()] = ModeJson.Vec(r[1]);
            m.CheckWinner();
            return new { winner = m.Winner, why = m.EndWhy, calls = Calls(m) };
        }, Tol.Exact);

        [Test]
        public void Tilt() => Golden.Run("elevator", "tilt", item =>
        {
            var i = item.In;
            var m = Mode(i.Int("n"), i.Int("floors"), i.Bool("demo"));
            m.Begun = i.Bool("begun");
            m.FloorN = i.Int("floor_n");
            m.FloorT = i.Double("floor_t");
            m.Speed = i.Double("speed");
            m.DemoStep = i.Int("demo_step");
            m.RailGone = i.Int("rail_gone");
            m.FreefallT = i.Double("freefall_t");
            m.Landed = i.Bool("landed");
            m.Overtime = i.Bool("overtime");
            m.T = i.Double("t");
            m.SeesawT = i.Double("seesaw_t");
            m.SeesawAxis = ModeJson.Vec(i.Get("seesaw_axis"));
            m.TiltTarget = ModeJson.Vec(i.Get("tilt_target"));
            m.TiltT = i.Double("tilt_t");
            m.GreaseT = i.Double("grease_t");
            m.OverweightT = i.Double("overweight_t");
            m.SettleT = i.Double("settle_t");
            m.NorailT = i.Double("norail_t");
            if (i.Bool("dummy"))
                m.Dummy = new ElvBody { Tag = "prop", Mass = 110.0 };
            var steps = new List<object>();
            foreach (var tk in i.List("ticks"))
            {
                double dt = tk.Double("dt");
                SetPlayers(m, tk.Get("players"));
                if (m.Dummy != null)
                    m.Dummy.Pos = ModeJson.Vec(tk.Get("dummy"));
                m.T += dt;
                m.MovePlatform(dt);
                steps.Add(new
                {
                    calls = Calls(m), weight_tilt = ModeJson.V3(m.WeightTilt), tilt = ModeJson.V3(m.Tilt),
                    tilt_target = ModeJson.V3(m.TiltTarget), tilt_t = m.TiltT, seesaw_t = m.SeesawT, overweight_t = m.OverweightT,
                    norail_t = m.NorailT, platform = Xf(m.PlatformXf), dot = Xf(m.DotXf), gauge = ModeJson.V3(m.GaugeBallPos),
                    needle = Xf(m.NeedleXf), rail_drop = m.RailDrop.ToList(), rails = m.RailXf.Select(r => ModeJson.V3(r.Origin)).ToList(),
                    cw = Xf(m.CwXf), balance = Pairs(m.BalanceS),
                });
            }
            return new { steps };
        }, Tol32);

        static List<object> TileXfs(ElevatorRules m)
        {
            var o = new List<object>();
            for (int i = 0; i < m.TileXf.Count; i++)
                if (m.TileXf[i] != null && (i == 0 || m.TileState[i] != 0))
                    o.Add(new object[] { i, Xf(m.TileXf[i]!.Value) });
            return o;
        }

        [Test]
        public void Tiles() => Golden.Run("elevator", "tiles", item =>
        {
            var i = item.In;
            var m = Mode(i.Int("n"));
            m.PlatformXf = ElvXf.FromEuler(ModeJson.Vec(i.Get("euler")), ModeJson.Vec(i.Get("origin")));
            m.TileState = i.IntList("tile_state");
            m.TileCrackT = i.DoubleList("crack_t");
            for (int k = 0; k < m.TileState.Count; k++)
                if (m.TileState[k] == 2)
                    m.TileXf[k] = null;
            m.Overtime = i.Bool("overtime");
            m.T = i.Double("t");
            m.CracksDue = i.Int("cracks_due");
            m.CrackAt = i.Double("crack_at");
            m.TrapT = i.Double("trap_t");
            m.TrapTiles = i.IntList("trap_tiles");
            m.LavaT = i.Double("lava_t");
            m.LavaTiles = i.IntList("lava_tiles");
            SetPlayers(m, i.Get("players"));
            m.Rand.Seed(i.Long("seed"));
            var steps = new List<object>();
            for (int k = 0; k < 40; k++)
            {
                m.T += 0.1;
                m.TickTiles(0.1);
                steps.Add(new
                {
                    calls = Calls(m), tile_state = m.TileState.ToList(), crack_t = m.TileCrackT.ToList(), cracks_due = m.CracksDue,
                    crack_at = m.CrackAt, trap_t = m.TrapT, trap_tiles = m.TrapTiles.ToList(), lava_t = m.LavaT,
                    lava_tiles = m.LavaTiles.ToList(), drops = Pairs(m.TileDrops), xf = TileXfs(m),
                });
            }
            return new { steps };
        }, Tol32);

        [Test]
        public void Overtime() => Golden.Run("elevator", "overtime", item =>
        {
            var i = item.In;
            int n = i.Int("n");
            var m = Mode(n);
            m.PlatformXf = ElvXf.FromEuler(ModeJson.Vec(i.Get("euler")), ModeJson.Vec(i.Get("origin")));
            m.Begun = true;
            m.StartedWith = n;
            m.T = i.Double("t");
            m.TileState = i.IntList("tile_state");
            SetPlayers(m, i.Get("players"));
            m.Rand.Seed(i.Long("seed"));
            m.StartOvertime();
            var start = new { calls = Calls(m), overtime = m.Overtime, ot_t = m.OtT, ot_crack = m.OtCrackLeft, norail_t = m.NorailT };
            var steps = new List<object>();
            for (int k = 0; k < 90 && m.Winner == 0; k++)
            {
                m.T += 0.25;
                m.TickOvertime(0.25);
                steps.Add(new
                {
                    calls = Calls(m), ot_t = m.OtT, ot_crack = m.OtCrackLeft, norail_t = m.NorailT, tile_state = m.TileState.ToList(),
                    winner = m.Winner, why = m.EndWhy,
                });
            }
            return new { start, steps };
        }, Tol32);

        [Test]
        public void Freefall() => Golden.Run("elevator", "freefall", item =>
        {
            var m = Mode(item.In.Int("n"));
            m.Rand.Seed(item.In.Long("seed"));
            double dt = item.In.Double("dt");
            m.StartFreefall();
            var start = new { calls = Calls(m), freefall_t = m.FreefallT, speed = m.Speed, gs = m.Riders().Select(p => p.GravityScale).ToList() };
            var steps = new List<object>();
            for (int k = 0; k < 400 && m.FreefallT > 0.0; k++)
            {
                m.TickFreefall(dt);
                steps.Add(new
                {
                    calls = Calls(m), freefall_t = m.FreefallT, landed = m.Landed, settle_t = m.SettleT, speed = m.Speed,
                    tilt_target = ModeJson.V3(m.TiltTarget), tilt_t = m.TiltT,
                });
            }
            return new { start, steps, gs = m.Riders().Select(p => p.GravityScale).ToList() };
        }, Tol32);
    }
}
