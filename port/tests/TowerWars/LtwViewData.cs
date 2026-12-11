// Readers / writers for golden ltw_view (tools/port_export/ltw_view.gd).
using System.Collections.Generic;
using System.Linq;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    internal static class LtwViewData
    {
        public static List<double> C(Rgba c) => new List<double> { c.R, c.G, c.B, c.A };

        public static Dictionary<string, object?> Tip(LtwTip t)
        {
            var d = new Dictionary<string, object?> { ["title"] = t.Title, ["c"] = C(t.C), ["lines"] = t.Lines.ToList(), ["cost"] = t.Cost };
            if (t.Hint != null)
                d["hint"] = t.Hint;
            return d;
        }
    }
}
