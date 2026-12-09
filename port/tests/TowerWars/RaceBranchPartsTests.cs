// scripts/modes/ltw_races.gd looks: branch_parts(), dt_color() and the palette -> port/core/TowerWars/RaceParts.cs,
// against golden/tower_wars (tools/port_export/tower_wars.gd). Card L1-11c (uses L1-11b's _b / _c / _s helpers).
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.TowerWars;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class RaceBranchPartsTests
    {
        [Test]
        public void BranchParts() => Golden.Run("tower_wars", "branch_parts", item =>
            Races.BranchParts(item.In.Int("r"), item.In.Int("s"), item.In.Int("b")).Select(RacePartsTests.Row).ToList(), Tol.Exact);

        [Test]
        public void DtColor() => Golden.Run("tower_wars", "dt_color", item =>
        {
            if (!item.In.Has("dt"))
                return new
                {
                    LEAF = RacesTests.Col(Races.Leaf), DIRT = RacesTests.Col(Races.Dirt), STEEL = RacesTests.Col(Races.Steel),
                    DARK = RacesTests.Col(Races.Dark), CHROME = RacesTests.Col(Races.Chrome), WHITE = RacesTests.Col(Races.White),
                };
            return (object)RacesTests.Col(Races.DtColor(item.In.Str("dt")));
        }, Tol.Exact);
    }
}
