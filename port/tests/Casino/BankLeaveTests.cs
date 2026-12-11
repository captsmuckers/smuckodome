// scripts/lobby/casino.gd (the bank) -> port/core/Casino/CasinoBank.Leave.cs, against golden/casino_bank/leave
// (tools/port_export/casino_bank.gd). Card P4-CAS-06e.
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class BankLeaveTests
    {
        [Test]
        public void Sessions() => Golden.Run("casino_bank", "leave", item => BankData.Session(item), Tol.Exact);
    }
}
