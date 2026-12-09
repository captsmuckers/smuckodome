// Shared JSON <-> typed helpers for ReachLimitsTests (card L1-18a) and ReachGraphTests (card L1-18b). No tests here.
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Procgen
{
    public static class ReachTestData
    {
        public static List<double[]> Rows(JsonElement e) => e.EnumerateArray().Select(r => new[] { r.Double(0), r.Double(1) }).ToList();

        /// <summary>A limits Dictionary as the GDScript wrote it (only the keys that set has).</summary>
        public static Dictionary<string, object> LimitsDict(ReachLimits l)
        {
            var d = new Dictionary<string, object>
            {
                ["name"] = l.Name, ["step"] = l.Step, ["mantle_gap"] = l.MantleGap, ["jump"] = l.Jump, ["drop_bonus"] = l.DropBonus,
                ["grab_near"] = l.GrabNear, ["grab_up"] = l.GrabUp, ["grab_far"] = l.GrabFar, ["grab_far_up"] = l.GrabFarUp,
                ["off_gap"] = l.OffGap, ["off_up"] = l.OffUp, ["hop"] = l.Hop, ["rim_up"] = l.RimUp, ["rim_gap"] = l.RimGap,
                ["climb_goal_gap"] = l.ClimbGoalGap, ["climb_goal_dy"] = l.ClimbGoalDy,
            };
            if (l.Long != null) d["long"] = l.Long;
            if (l.LongRun != null) d["long_run"] = l.LongRun.Value;
            if (l.HopUp != null) d["hop_up"] = l.HopUp.Value;
            if (l.Runup != null) d["runup"] = l.Runup;
            if (l.Off != null) d["off"] = l.Off;
            return d;
        }

        /// <summary>The inverse: a limits Dictionary from golden input.</summary>
        public static ReachLimits Limits(JsonElement e)
        {
            var l = new ReachLimits
            {
                Name = e.Str("name"), Step = e.Double("step"), MantleGap = e.Double("mantle_gap"), Jump = Rows(e.Get("jump")),
                DropBonus = e.Double("drop_bonus"), GrabNear = e.Double("grab_near"), GrabUp = e.Double("grab_up"),
                GrabFar = e.Double("grab_far"), GrabFarUp = e.Double("grab_far_up"), OffGap = e.Double("off_gap"), OffUp = e.Double("off_up"),
                Hop = e.Double("hop"), RimUp = e.Double("rim_up"), RimGap = e.Double("rim_gap"),
                ClimbGoalGap = e.Double("climb_goal_gap"), ClimbGoalDy = e.Double("climb_goal_dy"),
            };
            if (e.Has("long")) l.Long = Rows(e.Get("long"));
            if (e.Has("long_run")) l.LongRun = e.Double("long_run");
            if (e.Has("hop_up")) l.HopUp = e.Double("hop_up");
            if (e.Has("runup")) l.Runup = Rows(e.Get("runup"));
            if (e.Has("off")) l.Off = Rows(e.Get("off"));
            return l;
        }

        public static Rect2 Rect(JsonElement a) => new Rect2((float)a.Double(0), (float)a.Double(1), (float)a.Double(2), (float)a.Double(3));
    }
}
