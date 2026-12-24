// team_line_tower_wars.gd _tower_tip / pest_tip / _owner_l / tower_tip -> port/core/TowerWars/TltwRules.ViewTips.cs, against
// golden/tltw_view/tips (tools/port_export/tltw_view.gd). Card P4-TW-23a.
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class TltwViewTipsTests
    {
        [Test]
        public void Tips() => Golden.Run("tltw_view", "tips", item =>
        {
            switch (item.In.Str("op"))
            {
                case "tower":
                    return Enumerable.Range(1, 5).Select(lv => (object)TltwRules.TowerTipLines(item.In.Int("k"), lv)).ToList();
                case "pest":
                    return TltwViewData.Tip(TltwRules.PestTip(item.In.Int("k"), item.In.Double("hp")));
                default:
                {
                    var v = TltwViewData.Client(item.In);
                    return item.In.IntList("q").Select(key => TltwViewData.Tip(TltwRules.TowerTip(v, key))).ToList();
                }
            }
        }, Tol.Exact, names: RatRaceNames.Tltw.Append(("\"TRASH PANDAS\"", "\"TRASH PANDA\"")).ToArray());
    }
}
