// line_tower_wars.gd 3285-3352 _view -> port/core/TowerWars/LtwRules.View.cs, against golden/ltw_hudview/view
// (tools/port_export/ltw_hudview.gd: Godot's own _view with the real card functions). Section 7 item #10 (the LTW HUD).
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.TowerWars;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class LtwHudViewTests
    {
        [Test]
        public void View() => Golden.Run("ltw_hudview", "view", item =>
        {
            var v = LtwCardData.Client(item.In.Get("client"));
            var a = item.In.Get("args");
            v.Cit = a.Long("cit");
            v.Crush = a.Bool("crush");
            v.Cel = a.Long("cel");
            v.Cc = a.List("cc").Select(r => r.EnumerateArray().Select(x => x.GetInt64()).ToArray()).ToList();
            v.Sel = a.Int("sel");
            v.Many = a.IntList("many");
            v.Page = a.Int("page");
            v.Placing = a.Int("placing");
            v.MyLives = a.Long("my_lives");
            v.Flashes.Clear();
            var view = LtwRules.View(v, a.Int("li"), a.Bool("body"));
            return new Dictionary<string, object?> { ["view"] = LtwCardData.J(view), ["flashes"] = v.Flashes.ToList(), ["my_lives"] = v.MyLives };
        }, Tol.Exact, names: RatRaceNames.Ltw);
    }
}
