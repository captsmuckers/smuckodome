// scripts/lobby/casino.gd (the bank) -> port/core/Casino/CasinoBank.Settle.cs, against golden/casino_bank/settle
// (tools/port_export/casino_bank.gd). Card P4-CAS-06d.
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class BankSettleTests
    {
        [Test]
        public void Sessions() => Golden.Run("casino_bank", "settle", item => BankData.Session(item), Tol.Exact);
    }
}
