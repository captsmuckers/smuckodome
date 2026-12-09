// scripts/feel/climb.gd -> port/core/Feel/ClimbTable.cs, against golden/feel/climb.json (tools/port_export/feel.gd).
using NUnit.Framework;
using SmuckoDome.Core.Feel;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Feel
{
    public class ClimbTableTests
    {
        [Test]
        public void Table() => Golden.Run("feel", "climb", item => new
        {
            mantle_up = ClimbTable.MantleUp,
            mantle_low = ClimbTable.MantleLow,
            mantle_reach = ClimbTable.MantleReach,
            catch_up = ClimbTable.CatchUp,
            catch_low = ClimbTable.CatchLow,
            catch_reach = ClimbTable.CatchReach,
            catch_grace = ClimbTable.CatchGrace,
            catch_fall_max = ClimbTable.CatchFallMax,
            mantle_t_waist = ClimbTable.MantleTWaist,
            mantle_t_head = ClimbTable.MantleTHead,
            mantle_rise_waist = ClimbTable.MantleRiseWaist,
            mantle_rise_head = ClimbTable.MantleRiseHead,
            mantle_up_max = ClimbTable.MantleUpMax,
            mantle_fwd_min = ClimbTable.MantleFwdMin,
            mantle_exit_max = ClimbTable.MantleExitMax,
            mantle_edge_look = ClimbTable.MantleEdgeLook,
            mantle_edge_v = ClimbTable.MantleEdgeV,
            mantle_max_t = ClimbTable.MantleMaxT,
            step_knee = ClimbTable.StepKnee,
            step_push_t = ClimbTable.StepPushT,
            step_run_v = ClimbTable.StepRunV,
            step_max = ClimbTable.StepMax,
            step_low = ClimbTable.StepLow,
            climb_speed = ClimbTable.ClimbSpeed,
            climb_sprint = ClimbTable.ClimbSprint,
            climb_side = ClimbTable.ClimbSide,
            climb_side_sprint = ClimbTable.ClimbSideSprint,
            lunge_rise = ClimbTable.LungeRise,
            leap = new[] { ClimbTable.Leap.X, ClimbTable.Leap.Y },
            leap_side = new[] { ClimbTable.LeapSide.X, ClimbTable.LeapSide.Y },
            regrab = ClimbTable.Regrab,
            lunge_regrab = ClimbTable.LungeRegrab,
            topout_reach = ClimbTable.TopoutReach,
        }, Tol.Exact);
    }
}
