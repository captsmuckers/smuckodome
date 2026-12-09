// scripts/lobby/casino/pinball_sim.gd part E (step, ball motion) -> port/core/Casino/PinballSim.E.cs, against
// golden/pinball/steps.json and games.json (tools/port_export/pinball.gd). Card L1-24e. Needs parts A-D.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class PinballSimETests
    {
        static List<int[]> Events(PinballSim s) => s.Ev.Select(e => new[] { e.Kind, e.Arg }).ToList();

        /// <summary>30 ticks of recorded input from a mid-game state; the state after and each tick's events.</summary>
        [Test]
        public void Steps() => Golden.Run("pinball", "steps", item =>
        {
            var s = new PinballSim();
            s.FromArray((List<object?>)item.In.Get("state").ToObject()!);
            var evs = new List<List<int[]>>();
            foreach (int b in item.In.IntList("inputs"))
            {
                s.Ev.Clear();
                s.Step(b);
                evs.Add(Events(s));
            }
            return new { state = s.ToArray(), ev = evs };
        }, Tol.Exact);

        /// <summary>Whole games: new_game(seed, levels) then 1,500 ticks of recorded bot input.</summary>
        [Test]
        public void Games() => Golden.Run("pinball", "games", item =>
        {
            var s = new PinballSim();
            s.NewGame(item.In.Long("seed"), item.In.LongList("levels").ToArray());
            var marks = new List<object>();
            var inputs = item.In.IntList("inputs");
            for (int t = 0; t < inputs.Count; t++)
            {
                s.Ev.Clear();
                s.Step(inputs[t]);
                if (t % 100 == 99)
                    marks.Add(new { tick = s.Tick, score = s.Score, bx = s.Bx.ToArray(), by = s.By.ToArray(), phase = s.Phase, ev = Events(s) });
            }
            return new { marks, state = s.ToArray() };
        }, Tol.Exact);
    }
}
