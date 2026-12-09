// Card L1-39 cage: scripts/lobby/casino/cage.gd rules -> port/core/Casino/CageRules.cs,
// against golden/casino_cage (tools/port_export/casino_cage.gd).
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class CageRulesTests
    {
        [Test]
        public void Catalog() => Golden.Run("casino_cage", "catalog", Prizes);

        [Test]
        public void Synthetic() => Golden.Run("casino_cage", "prizes", Prizes);

        static object Prizes(GoldenItem item)
        {
            var cat = new List<CageItem>();
            foreach (var r in item.In.List("items"))
                cat.Add(new CageItem(r.Str("id"), r.Str("currency"), r.Long("price"), r.Str("model")));
            return new { model_names = CageRules.ModelNames(cat), prizes = CageRules.Prizes(cat) };
        }
    }
}
