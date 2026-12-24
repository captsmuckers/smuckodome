// line_tower_wars.gd pest_tip / tower_tip / _mmss / hud -> port/core/TowerWars/LtwRules.ViewText.cs, against
// golden/ltw_view/text (tools/port_export/ltw_view.gd). Card P4-TW-13b.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class LtwViewTextTests
    {
        [Test]
        public void Text() => Golden.Run("ltw_view", "text", item =>
        {
            if (!item.In.Has("op"))
            {
                var m = LtwBuildData.Match(item.In);
                m.Picking = item.In.Bool("picking");
                m.Clock = item.In.Double("clock");
                m.IncomeT = item.In.Double("income_t");
                m.TimeLeft = item.In.Double("time_left");
                int my = item.In.Int("my_lane");
                var tips = item.In.List("cells").Select(e =>
                {
                    int li = e.Int(0), c = e.Int(1), sel = e.Int(2);
                    var l = m.Lanes[li];
                    return (object)LtwViewData.Tip(LtwRules.TowerTip(l.Kinds[c], l.Lvls[c], li == my, sel == c, li < m.Lanes.Count ? l.Name : "?"));
                }).ToList();
                var h = LtwRules.Hud(m);
                return new { tips, hud = new { title = h.Title, timer = h.Timer, lines = h.Lines, center = h.Center } };
            }
            if (item.In.Str("op") == "pest")
                return LtwViewData.Tip(LtwRules.PestTip(item.In.Int("k"), item.In.Double("hp"), item.In.Long("cel")));
            return LtwRules.Mmss(item.In.Long("s"));
        }, Tol.Exact, names: RatRaceNames.Ltw);
    }
}
