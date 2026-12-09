// scripts/modes/ltw_races.gd looks: _b / _c / _s and parts() -> port/core/TowerWars/RaceParts.cs,
// against golden/tower_wars (tools/port_export/tower_wars.gd). Card L1-11b (branch_parts / dt_color: RaceBranchPartsTests, L1-11c).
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
        internal static Dictionary<string, object?> Row(RacePart p)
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
    }
}
