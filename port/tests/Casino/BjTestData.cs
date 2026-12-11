// Shared writers for the casino_blackjack golden data (tools/port_export/casino_blackjack.gd).
using System.Collections.Generic;
using System.Linq;
using SmuckoDome.Core.Casino;

namespace SmuckoDome.Core.Tests.Casino
{
    internal static class BjTestData
    {
        public static List<object> Hands(BjTable t) => t.Hands
            .Select(kv => (object)new List<object> { kv.Key, kv.Value.Pid, kv.Value.Cards.ToList(), kv.Value.Bet, kv.Value.Done, kv.Value.Dbl, kv.Value.T })
            .ToList();

        public static List<object> Claims(BjTable t) => t.Claims.Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList();
    }
}
