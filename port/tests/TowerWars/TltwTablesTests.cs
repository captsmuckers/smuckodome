// team_line_tower_wars.gd data tables -> port/core/TowerWars/TltwTables.cs (written, not a card), and the table rules
// (_ts, _spent_at, kind_for, race_of_kind, slot_of, race_slots, role_kind, vis_of, _lv) -> TltwRules.Tables.cs (card
// P4-TW-04), against golden/tltw_rules (tools/port_export/tltw_rules.gd).
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class TltwTablesTests
    {
        static object CreepRow(TltwCreepKind c)
        {
            var d = new Dictionary<string, object?>
            {
                ["id"] = c.Id, ["name"] = c.Name, ["n"] = c.N, ["cost"] = c.Cost, ["inc"] = c.Inc, ["hp"] = c.Hp, ["spd"] = c.Spd,
                ["bounty"] = c.Bounty, ["lives"] = c.Lives, ["at"] = c.At, ["arm"] = c.Arm, ["stock"] = c.Stock, ["rs"] = c.Rs,
            };
            if (c.Armor != 0.0) d["armor"] = c.Armor;
            if (c.Air) d["air"] = true;
            if (c.Boss) d["boss"] = true;
            if (c.Heavy) d["heavy"] = true;
            if (c.Crown) d["crown"] = true;
            if (c.Vis >= 0) d["vis"] = c.Vis;
            if (c.Sc != null) d["sc"] = c.Sc.Value;
            if (c.Col != null) d["col"] = new List<double> { c.Col.Value.R, c.Col.Value.G, c.Col.Value.B, c.Col.Value.A };
            return d;
        }

        [Test]
        public void Rows() => Golden.Run("tltw_rules", "rows", item =>
        {
            if (item.In.Has("k"))
            {
                int k = item.In.Int("k");
                return new { row = TltwTables.Towers[k], branch = TltwTables.Branch[k].ToList(), research = TltwTables.ResearchCost[k] };
            }
            return CreepRow(TltwTables.Creeps[item.In.Int("creep")]);
        }, Tol.Exact, names: RatRaceNames.Tltw);

        [Test]
        public void Tables() => Golden.Run("tltw_rules", "tables", item =>
        {
            switch (item.In.Str("op"))
            {
                case "ts":
                {
                    int k = item.In.Int("k");
                    return new
                    {
                        ts = Enumerable.Range(1, 5).Select(lv => (object)TltwRules.Ts(k, lv)).ToList(),
                        spent = Enumerable.Range(1, 5).Select(lv => TltwRules.SpentAt(k, lv)).ToList(),
                        race = TltwRules.RaceOfKind(k), slot = TltwRules.SlotOf(k),
                    };
                }
                case "race":
                {
                    int r = item.In.Int("r");
                    return new
                    {
                        kind_for = Enumerable.Range(0, 5).Select(s => TltwRules.KindFor(r, s)).ToList(),
                        role_kind = Enumerable.Range(0, 5).Select(role => TltwRules.RoleKind(r, role)).ToList(),
                        slots = TltwRules.RaceSlots(r),
                    };
                }
                case "vis":
                    return (object)TltwRules.VisOf(item.In.Int("k"));
                default:
                {
                    var v = item.In.Get("v").ToObject();
                    if (v is List<object?> l)
                        v = l.Select(x => TltwTables.Num(x)).ToArray();
                    return Enumerable.Range(1, 5).Select(lv => TltwRules.Lv(v, lv)).ToList();
                }
            }
        }, Tol.Exact, names: RatRaceNames.Tltw);
    }
}
