// scripts/lobby/casino.gd (the bank) -> port/core/Casino/CasinoBank.Chips.cs, against golden/casino_bank/chips
// (tools/port_export/casino_bank.gd). Card P4-CAS-06b.
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class BankChipsTests
    {
        [Test]
        public void Sessions() => Golden.Run("casino_bank", "chips", item => BankData.Session(item), Tol.Exact);
    }
}
