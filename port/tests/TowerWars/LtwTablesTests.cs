// scripts/modes/line_tower_wars.gd tables + stat / spent_at / kind_for / race_of_kind / slot_of / vis_of / bold_at ->
// port/core/TowerWars/LtwTables.cs (data) + LtwRules.Tables.cs, against golden/ltw_rules (tools/port_export/ltw_rules.gd).
// Card P4-TW-03.
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class LtwTablesTests
    {
        /// <summary>The data tables themselves (written by hand, not a card).</summary>
        [Test]
        public void Rows() => Golden.Run("ltw_rules", "rows", item =>
        {
            if (item.In.Has("k"))
            {
                int k = item.In.Int("k");
                return new { row = LtwTables.Towers[k], branch = LtwTables.Branch[k] };
            }
            var c = LtwTables.Creeps[item.In.Int("creep")];
            var d = new Dictionary<string, object?>
            {
                ["name"] = c.Name, ["cost"] = c.Cost, ["inc"] = c.Inc, ["hp"] = c.Hp, ["spd"] = c.Spd, ["arm"] = c.Arm, ["lives"] = c.Lives,
                ["bounty"] = c.Bounty, ["unlock"] = c.Unlock, ["n"] = c.N, ["stock"] = c.Stock, ["rs"] = c.Rs, ["tip"] = c.Tip,
            };
            if (c.Fly) d["fly"] = true;
            if (c.Boss) d["boss"] = true;
            if (c.Heavy) d["heavy"] = true;
            if (c.Crown) d["crown"] = true;
            if (c.Vis >= 0) d["vis"] = (long)c.Vis;
            if (c.Sc != null) d["sc"] = c.Sc.Value;
            if (c.Col != null) d["col"] = new List<double> { c.Col.Value.R, c.Col.Value.G, c.Col.Value.B, c.Col.Value.A };
            return d;
        }, Tol.Float32, names: RatRaceNames.Ltw);

        [Test]
        public void Stat() => Golden.Run("ltw_rules", "stat", item => LtwRules.Stat(item.In.Int("k"), item.In.Int("lv")), Tol.Exact, names: RatRaceNames.Ltw);

        [Test]
        public void Misc() => Golden.Run("ltw_rules", "misc", item =>
        {
            switch (item.In.Str("op"))
            {
                case "spent_at":
                    return LtwRules.SpentAt(item.In.Int("k"), item.In.Int("lv"));
                case "kind":
                    return new List<int> { LtwRules.RaceOfKind(item.In.Int("k")), LtwRules.SlotOf(item.In.Int("k")) };
                case "kind_for":
                    return LtwRules.KindFor(item.In.Int("r"), item.In.Int("s"));
                case "vis_of":
                    return LtwRules.VisOf(item.In.Int("k"));
                default:
                    return LtwRules.BoldAt(item.In.Double("t"));
            }
        }, Tol.Exact, names: RatRaceNames.Ltw);
    }
}
