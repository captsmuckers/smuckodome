// scripts/lobby/casino/pinball_sim.gd part B (display, lamps, queries) -> port/core/Casino/PinballSim.B.cs, against
// golden/pinball/display.json (tools/port_export/pinball.gd). Card L1-24b. Needs part A (FromArray).
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class PinballSimBTests
    {
        [Test]
        public void Display() => Golden.Run("pinball", "display", item =>
        {
            var s = new PinballSim();
            s.FromArray((List<object?>)item.In.Get("state").ToObject()!);
            var inLane = new List<bool>();
            for (int i = 0; i < PinballSim.MaxBalls; i++)
                inLane.Add(s.InLane(i));
            var lamps = new List<bool>();
            for (int i = 0; i < PinballSim.Lamps.Length; i++)
                lamps.Add(s.LampOn(i));
            return new
            {
                display = s.DisplayText(),
                msg_line = s.MsgLine(),
                balls_live = s.BallsLive(),
                in_lane = inLane,
                any_in_lane = s.AnyInLane(),
                lamps,
                lamp_bits = s.LampBits().Select(b => (int)b).ToList(),
            };
        }, names: Renamed.Casino);
    }
}
