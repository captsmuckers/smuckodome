// scripts/procgen/reach.gd:1-260 (card L1-18a) -> port/core/Procgen/Reach.Limits.cs, against golden/reach/tables, arc,
// rects, lerp_tab, gaps, move_of (tools/port_export/reach.gd).
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;
using SmuckoDome.Core.Tests.Harness;
using static SmuckoDome.Core.Tests.Procgen.ReachTestData;

namespace SmuckoDome.Core.Tests.Procgen
{
    public class ReachLimitsTests
    {
        static List<object> Rows(GdDict<double, double> d) => d.Select(kv => (object)new[] { kv.Key, kv.Value }).ToList();

        [Test]
        public void Tables() => Golden.Run("reach", "tables", item =>
        {
            ReachDesigned d = Reach.Designed();
            ReachTheory t = Reach.Theory();
            return new
            {
                safe = LimitsDict(Reach.Safe()),
                route = LimitsDict(Reach.Route()),
                best = LimitsDict(Reach.Best()),
                designed = new
                {
                    @short = new { gap = d.Short.Gap, tol = d.Short.Tol, rise = d.Short.Rise, @catch = d.Short.Catch },
                    @long = new { gap = d.Long.Gap, tol = d.Long.Tol, rise = d.Long.Rise, @catch = d.Long.Catch, run = d.Long.Run },
                    lunge = new { up = d.Lunge.Up, side = d.Lunge.Side, tol = d.Lunge.Tol },
                    band = d.Band,
                },
                theory = new
                {
                    walk = t.Walk, sprint = t.Sprint, jump_rise = t.JumpRise, sprint_rise = t.SprintRise, tap_rise = t.TapRise,
                    stand_reach = t.StandReach, mantle_max = t.MantleMax, air_t = t.AirT, walk_gap = t.WalkGap, sprint_gap = t.SprintGap,
                    catch_out = t.CatchOut, lunge_rise = t.LungeRise, lunge_reach = t.LungeReach, side_leap = t.SideLeap,
                    leap_out = t.LeapOut, climb = t.Climb, climb_sprint = t.ClimbSprint,
                },
                gravity = Reach.Gravity(),
                measured = new Dictionary<string, object>
                {
                    ["walk_feet"] = Rows(Reach.Measured.WalkFeet), ["sprint_feet"] = Rows(Reach.Measured.SprintFeet),
                    ["walk_any"] = Rows(Reach.Measured.WalkAny), ["sprint_any"] = Rows(Reach.Measured.SprintAny),
                    ["rise_max"] = Reach.Measured.RiseMax, ["stand_feet"] = Reach.Measured.StandFeet,
                    ["run_0.3"] = Reach.Measured.Run03, ["run_1.0"] = Reach.Measured.Run10,
                    ["rope_walk"] = Reach.Measured.RopeWalk, ["rope_sprint"] = Reach.Measured.RopeSprint,
                    ["lunge_rope"] = Reach.Measured.LungeRope, ["lunge_wall"] = Reach.Measured.LungeWall,
                    ["side_leap"] = Reach.Measured.SideLeap, ["top_up"] = Reach.Measured.TopUp, ["top_out"] = Rows(Reach.Measured.TopOut),
                },
                margin = Reach.Margin,
                feet_to_centre = Reach.FeetToCentre,
                profile = Reach.Profile,
                hard = Reach.Hard,
                t_move = Reach.TMove,
                t_read = Reach.TRead,
                t_read_fast = Reach.TReadFast,
            };
        });

        [Test]
        public void Arc() => Golden.Run("reach", "arc", item => Reach.Arc(item.In.Double("v0")));

        /// <summary>rect_gap is a float32 Vector2 length: Tol.Default catches a double-math port.</summary>
        [Test]
        public void Rects() => Golden.Run("reach", "rects", item =>
        {
            Rect2 a = Rect(item.In.Get("a")), b = Rect(item.In.Get("b"));
            return new { rect_gap = Reach.RectGap(a, b), contains = Reach.Contains(a, b), contains_ba = Reach.Contains(b, a), runway = Reach.Runway(a) };
        });

        [Test]
        public void LerpTab() => Golden.Run("reach", "lerp_tab", item =>
            Reach.LerpTab(ReachTestData.Rows(item.In.Get("tab")), item.In.Double("x")));

        [Test]
        public void Gaps() => Golden.Run("reach", "gaps", item =>
        {
            string nm = item.In.Str("limits");
            ReachLimits l = nm == "safe" ? Reach.Safe() : nm == "route" ? Reach.Route() : Reach.Best();
            double dy = item.In.Double("dy"), run = item.In.Double("run");
            return new { jump_gap = Reach.JumpGap(l, dy, run), long_gap = Reach.LongGap(l, dy, run), jump_gap_default = Reach.JumpGap(l, dy) };
        });

        [Test]
        public void MoveOf() => Golden.Run("reach", "move_of", item =>
        {
            string k = item.In.Str("kind");
            double gap = item.In.Double("gap"), dy = item.In.Double("dy"), ex = item.In.Double("extra");
            return new { move = Reach.MoveOf(k, gap, dy, ex), move_default = Reach.MoveOf(k, gap, dy) };
        });
    }
}
