using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Poker
{
    /// <summary>cards.gd:263 one pot: {"amount": int, "eligible": [seats]} (eligible sorted ascending).</summary>
    public sealed class Pot
    {
        public long Amount;
        public List<int> Eligible = new List<int>();
    }

    /// <summary>Card L1-15b: games/poker/cards.gd new_deck (:71-76), pots (:260-324), bot equity (:327-413).
    /// The GDScript draws from the GLOBAL generator (Array.shuffle, randi()): pass a <see cref="GodotGlobalRandom"/>.</summary>
    public static partial class Cards
    {
        /// <summary>cards.gd:71-76 new_deck: 0..51, then Array.shuffle() (global: rng.Shuffle).</summary>
        public static List<int> NewDeck(GodotGlobalRandom rng) => throw new NotImplementedException();

        /// <summary>cards.gd:266-295 build_pots: main pot + side pots. contrib: seat -&gt; chips put in (iteration order
        /// matters); folded: seats that folded (only looked up).</summary>
        public static List<Pot> BuildPots(GdDict<int, long> contrib, ICollection<int> folded) => throw new NotImplementedException();

        /// <summary>cards.gd:300-324 distribute: seat -&gt; chips won (in the order winners are paid). scores: seat -&gt; hand
        /// score (live hands only); order: seats from the dealer's left (decides the odd chip; a seat not in it finds -1).</summary>
        public static GdDict<int, long> Distribute(IReadOnlyList<Pot> pots, GdDict<int, long> scores, IReadOnlyList<int> order) => throw new NotImplementedException();

        /// <summary>cards.gd:330-357 equity: chance to win (ties count half) against nOpp random hands, by simulation
        /// (global randi() % n partial shuffle).</summary>
        public static double Equity(IReadOnlyList<int> hole, IReadOnlyList<int> board, int nOpp, GodotGlobalRandom rng, int sims = 160) => throw new NotImplementedException();

        /// <summary>cards.gd:362-413 equity_known: each face-up hand's share of the pot (exact when 0-2 board cards are
        /// left to come, else sims random run-outs with global randi() %).</summary>
        public static List<double> EquityKnown(IReadOnlyList<IReadOnlyList<int>> hands, IReadOnlyList<int> board, GodotGlobalRandom rng, int sims = 300) => throw new NotImplementedException();
    }
}
