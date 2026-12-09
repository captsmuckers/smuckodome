// scripts/modes/ltw_races.gd looks (parts, branch_parts, dt_color, palette) -> port/core/TowerWars/RaceParts.cs,
// against golden/tower_wars (tools/port_export/tower_wars.gd). Card L1-11b.
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.TowerWars;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class RacePartsTests
    {
        static List<double> V(Vector3 v) => new List<double> { v.X, v.Y, v.Z };

        /// <summary>The Dictionary _b / _c / _s build (ltw_races.gd:221-230), key for key.</summary>
        static Dictionary<string, object?> Row(RacePart p)
        {
            switch (p.Shape)
            {
                case "":
                    return new Dictionary<string, object?>
                    {
                        ["size"] = V(p.Size), ["offset"] = V(p.Offset), ["color"] = RacesTests.Col(p.Color), ["rot"] = V(p.Rot), ["nocol"] = p.Nocol,
                    };
                case "cyl":
                    return new Dictionary<string, object?>
                    {
                        ["shape"] = "cyl", ["radius"] = p.Radius, ["height"] = p.Height, ["offset"] = V(p.Offset),
                        ["color"] = RacesTests.Col(p.Color), ["rot"] = V(p.Rot), ["nocol"] = p.Nocol,
                    };
                default:
                    return new Dictionary<string, object?>
                    {
                        ["shape"] = p.Shape, ["radius"] = p.Radius, ["offset"] = V(p.Offset), ["color"] = RacesTests.Col(p.Color), ["nocol"] = p.Nocol,
                    };
            }
        }

        [Test]
        public void Parts() => Golden.Run("tower_wars", "parts", item =>
            Races.Parts(item.In.Int("r"), item.In.Int("s")).Select(Row).ToList(), Tol.Exact);

        [Test]
        public void BranchParts() => Golden.Run("tower_wars", "branch_parts", item =>
            Races.BranchParts(item.In.Int("r"), item.In.Int("s"), item.In.Int("b")).Select(Row).ToList(), Tol.Exact);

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
