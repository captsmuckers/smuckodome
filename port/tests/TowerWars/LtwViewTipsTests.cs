// line_tower_wars.gd _tower_tip / _armor_line / _dmg_line -> port/core/TowerWars/LtwRules.ViewTips.cs, against
// golden/ltw_view/tips (tools/port_export/ltw_view.gd). Card P4-TW-13a.
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class LtwViewTipsTests
    {
        [Test]
        public void Tips() => Golden.Run("ltw_view", "tips", item =>
        {
            switch (item.In.Str("op"))
            {
                case "tower":
                    return Enumerable.Range(1, 5).Select(lv => (object)LtwRules.TowerTipLines(item.In.Int("k"), lv)).ToList();
                case "arm":
                    return LtwRules.ArmorLine(item.In.Str("arm"));
                default:
                    return LtwRules.DmgLine(item.In.Str("dt"));
            }
        }, Tol.Exact, names: RatRaceNames.Ltw);
    }
}
