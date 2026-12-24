// team_line_tower_wars.gd 3216-3305 _view / _send_from_client -> port/core/TowerWars/TltwRules.View.cs, against
// golden/tltw_hudview/view (tools/port_export/tltw_hudview.gd: Godot's own _view with the real card functions).
// Section 7 item #11 (the TLTW HUD).
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.TowerWars;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class TltwHudViewTests
    {
        [Test]
        public void View() => Golden.Run("tltw_hudview", "view", item =>
        {
            var inp = item.In.Get("client");
            var v = TltwViewData.Client(inp);
            var names = new Dictionary<long, string>();
            foreach (var p in inp.List("names"))
                names[p.Long(0)] = p.Str(1);
            v.PnameOf = pid => names.TryGetValue(pid, out var n) ? n : "someone";
            var a = item.In.Get("args");
            v.Page = a.Int("page");
            v.TPage = a.Int("tpage");
            v.Sel = a.Int("sel");
            v.Many = a.IntList("many");
            v.Placing = a.Int("placing");
            return new Dictionary<string, object?> { ["view"] = LtwCardData.J(TltwRules.View(v, a.Int("lane_at"))) };
        }, Tol.Exact, names: RatRaceNames.Tltw);
    }
}
