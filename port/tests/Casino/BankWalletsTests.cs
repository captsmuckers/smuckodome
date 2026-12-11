// scripts/lobby/casino.gd (the bank) -> port/core/Casino/CasinoBank.Wallets.cs, against golden/casino_bank/query
// (tools/port_export/casino_bank.gd). Card P4-CAS-06a.
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class BankWalletsTests
    {
        [Test]
        public void Sessions() => Golden.Run("casino_bank", "query", item => BankData.Session(item), Tol.Exact);
    }
}
