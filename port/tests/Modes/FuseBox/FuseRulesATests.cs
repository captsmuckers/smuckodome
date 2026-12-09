// Card 94: games/fuse_box/game.gd pure parts, part A (panel geometry, bleachers, panels needed, switch ids) ->
// port/core/Modes/FuseBox/FuseRules.cs, against golden/fuse_box (tools/port_export/fuse_box.gd runs the real functions).
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Modes.FuseBox;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes.FuseBox
{
    public class FuseRulesATests
    {
        [Test]
        public void Consts() => Golden.Run("fuse_box", "consts", item => new
        {
            half_x = FuseRules.HalfX, half_z = FuseRules.HalfZ, wall_h = FuseRules.WallH, max_sw = FuseRules.MaxSw,
            spacing = FuseRules.Spacing, lever_y = FuseRules.LeverY, face = FuseRules.Face, panel_w = FuseRules.PanelW,
            knob_out = FuseRules.KnobOut, wall_z = FuseRules.WallZ, turn_t = FuseRules.TurnT, big_turn_t = FuseRules.BigTurnT,
            big_at = FuseRules.BigAt, ot_sw = FuseRules.OtSw, ot_turn_t = FuseRules.OtTurnT, surge_t = FuseRules.SurgeT,
            surge_at = FuseRules.SurgeAt, resolve_t = FuseRules.ResolveT, safe_t = FuseRules.SafeT, zap_t = FuseRules.ZapT,
            zap_hold = FuseRules.ZapHold,
            lab_solo = new[] { "fb_zap", "fb_safe", "fb_noslap", "fb_wall", "fb_buttons" },
            lab_endless = new[] { "fb_zap", "fb_safe", "fb_noslap", "fb_wall", "fb_turns", "fb_buttons" },
            panels = Enumerable.Range(0, 3).Select(k => new object[] { ModeJson.V3(FuseRules.PanelO[k]), ModeJson.V3(FuseRules.PanelN[k]),
                FuseRules.PanelName[k] }).ToList(),
            bot_names = FuseRules.BotNames,
            round_time = FuseRules.RoundTime,
        });

        [Test]
        public void Geo() => Golden.Run("fuse_box", "geo", item =>
        {
            var i = item.In;
            object v;
            switch (i.Str("op"))
            {
                case "panel":
                {
                    int k = i.Int("k");
                    v = new object[] { ModeJson.V3(FuseRules.PN(k)), ModeJson.V3(FuseRules.PR(k)), FuseRules.PYaw(k), ModeJson.V3(FuseRules.StandSpot(k)) };
                    break;
                }
                case "lever": v = ModeJson.V3(FuseRules.LeverPos(i.Int("k"), i.Int("i"), i.Int("n"))); break;
                case "bleacher": v = ModeJson.V3(FuseRules.BleacherSpot(i.Int("i"))); break;
                case "need": v = FuseRules.PanelsNeeded(i.Int("n")); break;
                case "pit": v = FuseRules.InPit(new Vector3(0, 1, (float)i.Double("z"))); break;
                default:
                {
                    var sw = FuseRules.SwOf(i.Str("bid"));
                    v = new[] { sw.K, sw.I };
                    break;
                }
            }
            return new { v };
        }, Tol.Float32);
    }
}
