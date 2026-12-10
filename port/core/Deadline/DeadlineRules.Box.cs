using System;
using System.Collections.Generic;
using System.Numerics;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// Card P4-DL-05 (part 2): the Black Budget crate's roll and spots, game.gd:2446-2492.
    /// Golden: deadline_rules/picks (rolls), box; gate: DeadlineBasicsTests.Picks, .Box.
    /// </summary>
    public sealed partial class DeadlineRules
    {
        /// <summary>game.gd:2446-2460 one randi() % total draw (none when every roll is skipped).</summary>
        public string Roll(IReadOnlyList<string>? skip = null)
        {
            var sk = skip ?? Array.Empty<string>();
            int total = 0;
            foreach (var r in DeadlineTables.Rolls)
            {
                if (!Has(sk, r.Name))
                    total += r.Weight;
            }
            if (total <= 0)
                return DeadlineTables.Rolls[0].Name;
            long x = (long)Rand.Randi() % total;
            foreach (var r in DeadlineTables.Rolls)
            {
                if (Has(sk, r.Name))
                    continue;
                x -= r.Weight;
                if (x < 0)
                    return r.Name;
            }
            return DeadlineTables.Rolls[0].Name;
        }

        static bool Has(IReadOnlyList<string> l, string v)
        {
            for (int i = 0; i < l.Count; i++)
            {
                if (l[i] == v)
                    return true;
            }
            return false;
        }

        /// <summary>game.gd:2463-2464</summary>
        public int BoxPrice()
        {
            return S.SurplusT > 0.0 ? DeadlineTables.SurplusPrice : DeadlineTables.BoxPrice;
        }

        /// <summary>game.gd:2467-2469 spot -1 = the box's own spot.</summary>
        public Vector2 BoxPos(int spot = -1)
        {
            var b = Floor.BoxSpots[spot < 0 ? S.Box.Spot : spot];
            return new Vector2((float)b.X, (float)b.Z);
        }

        /// <summary>game.gd:2473-2476 the box at a spot: the real one (unless moving), a BUDGET SURPLUS one, or null.</summary>
        public DlBox? BoxAt(int spot)
        {
            if (spot == S.Box.Spot && S.Box.State != "moving")
                return S.Box;
            return S.Sale.Get(spot, null!);
        }

        /// <summary>game.gd:2480-2485</summary>
        public List<int> BoxSpots()
        {
            var outL = new List<int>();
            for (int i = 0; i < Floor.BoxSpots.Length; i++)
            {
                if (BoxAt(i) != null)
                    outL.Add(i);
            }
            return outL;
        }

        /// <summary>game.gd:2489-2492 BUDGET SURPLUS: a $10 box (limit 99, paid 0) at every empty box spot.</summary>
        public void SaleOpen()
        {
            for (int i = 0; i < Floor.BoxSpots.Length; i++)
            {
                if (BoxAt(i) == null)
                    S.Sale[i] = new DlBox { Spot = i, State = "idle", T = 0.0, Owner = 0, Item = "", Uses = 0, Limit = 99, Paid = 0 };
            }
        }
    }
}
