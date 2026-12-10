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
        public string Roll(IReadOnlyList<string>? skip = null) => throw new NotImplementedException();

        /// <summary>game.gd:2463-2464</summary>
        public int BoxPrice() => throw new NotImplementedException();

        /// <summary>game.gd:2467-2469 spot -1 = the box's own spot.</summary>
        public Vector2 BoxPos(int spot = -1) => throw new NotImplementedException();

        /// <summary>game.gd:2473-2476 the box at a spot: the real one (unless moving), a BUDGET SURPLUS one, or null.</summary>
        public DlBox? BoxAt(int spot) => throw new NotImplementedException();

        /// <summary>game.gd:2480-2485</summary>
        public List<int> BoxSpots() => throw new NotImplementedException();

        /// <summary>game.gd:2489-2492 BUDGET SURPLUS: a $10 box (limit 99, paid 0) at every empty box spot.</summary>
        public void SaleOpen() => throw new NotImplementedException();
    }
}
