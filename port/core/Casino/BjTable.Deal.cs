using System;
using System.Collections.Generic;
using SmuckoDome.Core.Blackjack;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Casino
{
    /// <summary>One place in the state sent out (blackjack.gd:487 [pname, cards, bet, claim pid, done]).</summary>
    public sealed record BjSeatRow(string Name, List<int> Cards, long Bet, long Pid, bool Done);

    /// <summary>blackjack.gd:479-488 _state: {"ph", "t", "dealer", "seats"}.</summary>
    public sealed record BjStateMsg(string Ph, long T, List<int> Dealer, List<BjSeatRow> Seats);

    public sealed partial class BjTable
    {
        /// <summary>casino.settle(id, pid, bet, pay, true) (blackjack.gd:461).</summary>
        public Action<string, long, long, long, bool>? Settle;
        /// <summary>The name of the player with this peer id, or null when there is no such player (game.players_by_peer).</summary>
        public Func<long, string?> PlayerName = _ => null;

        /// <summary>blackjack.gd:221-224 _card: the next card off the shoe (a new shoe when it's empty).</summary>
        public int Card()
        {
            throw new NotImplementedException();
        }

        /// <summary>blackjack.gd:242-258 on_bet: kind "bet" (a new hand) or "double".</summary>
        public void OnBet(long pid, string kind, long amount)
        {
            throw new NotImplementedException();
        }

        /// <summary>blackjack.gd:418-422 _anyone_live: some hand isn't bust.</summary>
        public bool AnyoneLive()
        {
            throw new NotImplementedException();
        }

        /// <summary>blackjack.gd:425-445 _deal.</summary>
        public void Deal()
        {
            throw new NotImplementedException();
        }

        /// <summary>blackjack.gd:448-454 _pay: settle every hand.</summary>
        public void Pay()
        {
            throw new NotImplementedException();
        }

        /// <summary>blackjack.gd:458-466 on_gone: the player left; true if the table handled it.</summary>
        public bool OnGone(long pid)
        {
            throw new NotImplementedException();
        }

        /// <summary>blackjack.gd:477-488 _state: what goes out (the hole card stays -1 until the dealer's turn).</summary>
        public BjStateMsg State()
        {
            throw new NotImplementedException();
        }
    }
}
