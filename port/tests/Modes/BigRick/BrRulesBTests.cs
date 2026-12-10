// games/big_rick/game.gd groups B1-B7 (PHASE4 P4-BR-07..13) -> port/core/Modes/BigRick, against golden/big_rick_boss
// (tools/port_export/big_rick_boss.gd).
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Modes.BigRick;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.Tests.Modes;

namespace SmuckoDome.Core.Tests.Modes.BigRick
{
    public class BrRulesBTests
    {
        static double[] V(Vector3 v) => BrLog.V(v);

        static object Session(GoldenItem item)
        {
            var ss = new BrSession(item.In.Long("seed"));
            ss.Roster(item.In.Get("roster"));
            return new { steps = ss.Run(item.In.Get("ops")) };
        }

        // ---------------------------------------------------------------- P4-BR-07 (B1)

        [Test]
        public void Ai() => Golden.Run("big_rick_boss", "ai", Session, Tol.Exact);

        // ---------------------------------------------------------------- P4-BR-08 (B2)

        [Test]
        public void Attacks() => Golden.Run("big_rick_boss", "attacks", Session, Tol.Exact);

        // ---------------------------------------------------------------- P4-BR-09 (B3)

        [Test]
        public void M4() => Golden.Run("big_rick_boss", "m4", Session, Tol.Exact);

        // ---------------------------------------------------------------- P4-BR-10 (B4)

        [Test]
        public void Snacks() => Golden.Run("big_rick_boss", "snacks", Session, Tol.Exact);

        // ---------------------------------------------------------------- P4-BR-11 (B5)

        [Test]
        public void Kegs() => Golden.Run("big_rick_boss", "kegs", Session, Tol.Exact);
    }
}
