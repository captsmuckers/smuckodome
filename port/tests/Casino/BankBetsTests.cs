// scripts/lobby/casino.gd (the bank) -> port/core/Casino/CasinoBank.Bets.cs, against golden/casino_bank/bet
// (tools/port_export/casino_bank.gd). Card P4-CAS-06c.
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class BankBetsTests
    {
        [Test]
        public void Sessions() => Golden.Run("casino_bank", "bet", item => BankData.Session(item), Tol.Exact);
    }
}
