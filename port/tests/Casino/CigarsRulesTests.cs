// Card L1-39 cigars: scripts/lobby/casino/cigars.gd rules -> port/core/Casino/CigarsRules.cs,
// against golden/casino_cigars (tools/port_export/casino_cigars.gd).
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class CigarsRulesTests
    {
        [Test]
        public void Consts() => Golden.Run("casino_cigars", "consts", item => new
        {
            price = CigarsRules.Price,
            price_bucks = CigarsRules.PriceBucks,
            burn = CigarsRules.Burn,
            puff_gap = CigarsRules.PuffGap,
            auto = new[] { CigarsRules.AutoX, CigarsRules.AutoY },
        });

        [Test]
        public void Ops() => Golden.Run("casino_cigars", "ops", item =>
        {
            var rng = new GodotRng(item.In.Long("seed"));
            var h = new CigarsHumidor();
            var steps = new List<object>();
            foreach (var op in item.In.List("ops"))
            {
                string res = "";
                switch (op.Str(0))
                {
                    case "buy":
                        res = CigarsRules.Buy(h, rng, op.Int(1), op[2].GetBoolean(), !op[3].GetBoolean(), op.Long(4), op[5].GetBoolean());
                        break;
                    case "out":
                        if (CigarsRules.ButtonEnabled(h, op.Int(1), "out"))
                            CigarsRules.PutOut(h, op.Int(1));
                        break;
                    case "puff":
                        CigarsRules.Puff(h, rng, op.Int(1));
                        break;
                    default:
                        var press = new HashSet<int>(op[2].IntList());
                        CigarsRules.Tick(h, rng, op.Double(1), pid => true, pid => press.Contains(pid));
                        break;
                }
                var lit = new List<object>();
                foreach (var kv in h.Lit)
                    lit.Add(new object[] { kv.Key, kv.Value.Left, kv.Value.Seq, kv.Value.Auto, kv.Value.Cd });
                var sync = new List<object>();
                foreach (var kv in h.Sent)
                    sync.Add(new object[] { kv.Key, kv.Value.Left, kv.Value.Seq });
                steps.Add(new { res, lit, sync, state = rng.State });
            }
            return new { steps };
        }, Tol.Exact);
    }
}
