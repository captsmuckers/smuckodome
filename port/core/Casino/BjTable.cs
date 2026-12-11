using System;
using System.Collections.Generic;
using SmuckoDome.Core.Blackjack;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Casino
{
    /// <summary>One seat's hand (blackjack.gd:30 hands[seat] = {"pid", "cards", "bet", "done", "dbl", "t"}).</summary>
    public sealed class BjHand
    {
        public long Pid;
        public List<int> Cards = new List<int>();
        public long Bet;
        public bool Done;
        public bool Dbl;
        public double T;
    }

    /// <summary>blackjack.gd:37 st: the lab counters.</summary>
    public sealed class BjStats
    {
        public long Hands;
        public long Blackjacks;
        public long DealerBj;
        public long Busts;
    }

    /// <summary>
    /// Grandma's casino blackjack table, server side, without the engine (scripts/lobby/casino/blackjack.gd). The
    /// GDScript _dirty flag (refresh the clients) is the Unity view's business: these methods leave it out.
    /// This file: seats, claims and which buttons are live (card P4-CAS-02b). BjTable.Deal.cs: the shoe, the deal,
    /// paying and the state sent out (card P4-CAS-02c). Golden: port/golden/casino_blackjack.
    /// </summary>
    public sealed partial class BjTable
    {
        public const string Id = "blackjack";                          // :63 id
        public const double Turn = 20.0;                               // :22 TURN
        public const double BetTime = 20.0;                            // :21 BET_TIME
        public const double DealGap = 0.7;                             // :23 DEAL_GAP
        public const double Show = 4.0;                                // :24 SHOW
        public const double ShuffleAt = 0.5;                           // :19 SHUFFLE_AT

        public string Phase = "bets";                                  // :26 "bets", "play", "dealer", "show"
        public double Timer = -1.0;                                    // :27
        public List<int> Shoe = new List<int>();                       // :28
        public List<int> Dealer = new List<int>();                     // :29
        public GdDict<int, BjHand> Hands = new GdDict<int, BjHand>();  // :30 seat -> hand
        public GdDict<int, long> Claims = new GdDict<int, long>();     // :31 seat -> pid
        public GodotRng Rng = new GodotRng(0);                         // :33 _rng
        public BjStats St = new BjStats();                             // :37

        /// <summary>blackjack.gd:281-286 _split: "s&lt;i&gt;.&lt;key&gt;" -&gt; (i, key); (-1, "") when it isn't a place's button.</summary>
        public static (int Seat, string Key) Split(string bid)
        {
            throw new NotImplementedException();
        }

        /// <summary>blackjack.gd:229-230 betting_open.</summary>
        public bool BettingOpen()
        {
            throw new NotImplementedException();
        }

        /// <summary>blackjack.gd:238-239 legal: a bet of this kind is allowed now.</summary>
        public bool Legal(string kind)
        {
            throw new NotImplementedException();
        }

        /// <summary>blackjack.gd:261-265 _seat_of: the place this player claimed, or -1.</summary>
        public int SeatOf(long pid)
        {
            throw new NotImplementedException();
        }

        /// <summary>blackjack.gd:289-294 owner_of: who plays place "s&lt;i&gt;" (0 = nobody).</summary>
        public long OwnerOf(string place)
        {
            throw new NotImplementedException();
        }

        /// <summary>blackjack.gd:297-311 button_enabled: the button is lit for this player.</summary>
        public bool ButtonEnabled(long pid, string bid)
        {
            throw new NotImplementedException();
        }

        /// <summary>blackjack.gd:352-359 _claim: place i is this player's (one place at a time).</summary>
        public void Claim(int i, long pid)
        {
            throw new NotImplementedException();
        }

        /// <summary>blackjack.gd:363-368 _unclaim: walked away; a hand in play stands.</summary>
        public void Unclaim(int i)
        {
            throw new NotImplementedException();
        }

        /// <summary>blackjack.gd:274-279 _check_all_locked: everyone at a console has bet: deal now.</summary>
        public void CheckAllLocked()
        {
            throw new NotImplementedException();
        }
    }
}
