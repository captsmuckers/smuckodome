// scripts/lobby/casino/store.gd -> port/core/Casino/Store.cs, against golden/casino/store.json (tools/port_export/casino.gd).
using NUnit.Framework;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class CasinoStoreTests
    {
        [Test]
        public void Defaults() => Golden.Run("casino", "store", item => new
        {
            banned = Store.Banned.Count,
            keys = Store.Keys.Count,
            hot = Store.Hot,
            hot_until = Store.HotUntil,
            derby = Store.Derby.Count,
            night = Store.Night.Count,
            jackpot = Store.Jackpot,
            builds = Store.Builds,
            teardowns = Store.Teardowns,
        });
    }
}
