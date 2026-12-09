// Cards L2-06 / L2-07 (port/PHASE2.md 4.4): games/sprinkler_jump/game.gd _gap_angle, the hit test of _hits_tick and
// bot_input's lab jumpers, alone -> port/core/Modes/SprinklerJump/SprinklerJumpRules.cs, against golden/sj_rules
// (tools/port_export/sj_rules.gd runs the real functions).
using System;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.SprinklerJump;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes.SprinklerJump
{
    public class SjRulesTests
    {
        [Test]
        public void GapAngle() => Golden.Run("sj_rules", "gap", item =>
        {
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            var roster = new SjRoster();
            foreach (var row in item.In.List("bodies"))
            {
                int pid = row[0].GetInt32();
                roster.Everyone.Add(pid);
                if (row[1].GetBoolean())
                    roster.Bodies[pid] = new SjBody { Pid = pid, Pos = ModeJson.Vec(row[2]) };
            }
            var s = new SjState();
            double at = SprinklerJumpRules.GapAngle(s, roster, g);
            return new { at, start_clear = s.StartClear };
        });

        [Test]
        public void HitTest() => Golden.Run("sj_rules", "hits", item =>
        {
            double prev = item.In.Double("prev_ang");
            double ang = item.In.Double("ang");
            var pos = ModeJson.Vec(item.In.Get("pos"));
            double travel = item.In.Double("travel");
            double dang = GdMath.Wrapf(ang - prev, -Math.PI, Math.PI);
            travel += Math.Abs(dang);
            var h = travel < SprinklerJumpRules.Grace ? default : SprinklerJumpRules.HitTest(pos, prev, dang, item.In.Str("arms"));
            return new { hit = h.Hit, high = h.High, cleared = h.Cleared, ducked = h.Ducked, travel };
        });

        [Test]
        public void HitsTickOneBody() => Golden.Run("sj_rules", "hits", item =>
        {
            var s = new SjState
            {
                Cfg = new SjCfg { Arms = item.In.Str("arms"), Name = item.In.Str("arms") },
                PrevAng = item.In.Double("prev_ang"),
                Ang = item.In.Double("ang"),
                Travel = item.In.Double("travel"),
            };
            var roster = new SjRoster();
            roster.Everyone.Add(7);
            roster.Bodies[7] = new SjBody { Pid = 7, PName = "P", Pos = ModeJson.Vec(item.In.Get("pos")) };
            var ev = new SjEvents();
            SprinklerJumpRules.HitsTick(s, roster, ev);
            var knock = ev.Calls.FirstOrDefault(c => c.Kind == SjCallKind.Knock);
            return new
            {
                hit = s.Out.Has(7),
                high = knock != null && knock.Pos.Y < 4.0f,
                cleared = (int)s.Cleared.Get(7, 0.0),
                ducked = s.Ducked,
                travel = s.Travel,
            };
        });

        [Test]
        public void BotsLab() => Golden.Run("sj_rules", "bots_lab", item =>
        {
            var s = new SjState
            {
                Cfg = SprinklerJumpRules.RoundsCfg.First(c => c.Name == item.In.Str("cfg")),
                Ang = item.In.Double("ang"),
                Omega = item.In.Double("omega"),
            };
            var roster = new SjRoster();
            foreach (var row in item.In.List("bodies"))
            {
                int pid = row[0].GetInt32();
                roster.Bodies[pid] = new SjBody { Pid = pid, Pos = ModeJson.Vec(row[1]), SlapCd = row[2].GetDouble() };
            }
            bool perfect = SprinklerJumpRules.BotPerfect(item.In.Str("lab"), item.In.Bool("overtime"));
            var f = SprinklerJumpRules.BotInput(s, item.In.Int("pid"), item.In.Double("t"), "play", roster, item.In.Double("skill"), perfect);
            return new { frame = ModeJson.Frame(f) };
        }, Tol.Float32);
    }
}
