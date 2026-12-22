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
            GdDict<string, long> played)
        {
            string Name(int pid) => names.Get(pid, "");
            LedgerEntry? Row(int pid) => ledger.TryGetValue(Name(pid), out var e) ? e : null;
            long Pts(int pid) => Row(pid)?.Pts ?? 0;
            long Wins(int pid) => Row(pid)?.Wins ?? 0;
            long Shame(int pid)
            {
                long n = 0;
                var r = Row(pid);
                if (r != null)
                    foreach (var kv in r.Shame)
                        n += kv.Value;
                return n;
            }
            int c = 0;
            foreach (int pid in pids)
            {
                if (Pts(pid) <= 0)
                    continue;
                if (c == 0 || Pts(pid) > Pts(c) || (Pts(pid) == Pts(c) && Wins(pid) > Wins(c)))
                    c = pid;
            }
            int l = 0;
            if (c != 0)
            {
                foreach (int pid in pids)
                {
                    if (pid == c || played.Get(Name(pid), 0) <= 0 || Pts(pid) >= Pts(c))
                        continue;
                    if (l == 0)
                    {
                        l = pid;
                        continue;
                    }
                    // GDScript Array < Array: element by element ([pts, -shame, wins, name]; strings by code point)
                    int cmp = Pts(pid).CompareTo(Pts(l));
                    if (cmp == 0)
                        cmp = (-Shame(pid)).CompareTo(-Shame(l));
                    if (cmp == 0)
                        cmp = Wins(pid).CompareTo(Wins(l));
                    if (cmp == 0)
                        cmp = CompareCodePoints(Name(pid), Name(l));
                    if (cmp < 0)
                        l = pid;
                }
            }
            return (c, l);
        }

        /// <summary>What they wear (2026-12-22: alone with the CPUs, 8th of 8 in a cup, a player came back to the yard a CHAMPION): <see cref="Pick"/>, but
        /// the crown needs a win on record tonight (a leader without one: nobody wears it), and the dunce cap two people here who have played.</summary>
        public static (int Champ, int Loser) Wear(IReadOnlyList<int> pids, GdDict<int, string> names, GdDict<string, LedgerEntry> ledger,
            GdDict<string, long> played)
        {
            var (c, l) = Pick(pids, names, ledger, played);
            int n = 0;
            foreach (int pid in pids)
                if (played.Get(names.Get(pid, ""), 0) > 0)
                    n++;
            bool won = c != 0 && ledger.TryGetValue(names.Get(c, ""), out var e) && e.Wins > 0;
            return (won ? c : 0, n >= 2 ? l : 0);
        }

        /// <summary>GDScript String &lt;: by Unicode code point (UTF-32), not UTF-16 unit (string.CompareOrdinal puts
        /// U+FF5A after an emoji's surrogate pair).</summary>
        public static int CompareCodePoints(string a, string b)
        {
            int i = 0, j = 0;
            while (i < a.Length && j < b.Length)
            {
                int ca = char.IsSurrogatePair(a, i) ? char.ConvertToUtf32(a, i) : a[i];
                int cb = char.IsSurrogatePair(b, j) ? char.ConvertToUtf32(b, j) : b[j];
                if (ca != cb)
                    return ca < cb ? -1 : 1;
                i += ca > 0xFFFF ? 2 : 1;
                j += cb > 0xFFFF ? 2 : 1;
            }
            return i < a.Length ? 1 : (j < b.Length ? -1 : 0);
        }
    }
}
