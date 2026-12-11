using System;
using System.Collections.Generic;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Yard
{
    /// <summary>
    /// The yard's earned headwear (scripts/lobby/titles.gd): the Hall of Fame leader wears the CHAMPION crown, last
    /// place the LOSER dunce cap, both following the party ledger live. This is the pure pick (titles.gd:28-57); the
    /// hats on bodies are App/Yard (P4-YARD-16). Golden: port/golden/yard_titles (tools/port_export/yard_titles.gd).
    /// </summary>
    public static class Titles
    {
        /// <summary>titles.gd:28-57 pick: the champion (most points &gt; 0; ties: more wins, then first in
        /// <paramref name="pids"/>) and the loser (fewest points among those who have played, behind the champion,
        /// never the champion; ties: more shame titles, then fewer wins, then name). 0 = nobody.
        /// names: pid -&gt; name (missing = ""); ledger: Net.ledger by name; played: name -&gt; rounds played.</summary>
        public static (int Champ, int Loser) Pick(IReadOnlyList<int> pids, GdDict<int, string> names, GdDict<string, LedgerEntry> ledger,
            GdDict<string, long> played) => throw new NotImplementedException();
    }
}
