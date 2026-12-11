using System;
using System.Collections.Generic;
using System.Globalization;
using SmuckoDome.Core.Blackjack;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Casino
{
    /// <summary>One seat's hand (blackjack.gd:31 hands[seat] = {"pid", "cards", "bet", "done", "dbl", "t"}).</summary>
    public sealed class BjHand
    {
        public long Pid;
        public List<int> Cards = new List<int>();
        public long Bet;
        public bool Done;
        public bool Dbl;
        public double T;
    }

    /// <summary>blackjack.gd:38 st: the lab counters.</summary>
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
        public const string Id = "blackjack";                          // :62 id
        public const double Turn = 20.0;                               // :23 TURN
        public const double BetTime = 20.0;                            // :22 BET_TIME
        public const double DealGap = 0.7;                             // :24 DEAL_GAP
        public const double Show = 4.0;                                // :25 SHOW
        public const double ShuffleAt = 0.5;                           // :20 SHUFFLE_AT

        public string Phase = "bets";                                  // :27 "bets", "play", "dealer", "show"
        public double Timer = -1.0;                                    // :28
        public List<int> Shoe = new List<int>();                       // :29
        public List<int> Dealer = new List<int>();                     // :30
        public GdDict<int, BjHand> Hands = new GdDict<int, BjHand>();  // :31 seat -> hand
        public GdDict<int, long> Claims = new GdDict<int, long>();     // :32 seat -> pid
        public GodotRng Rng = new GodotRng(0);                         // :34 _rng
        public BjStats St = new BjStats();                             // :38

        /// <summary>blackjack.gd:284-288 _split: "s&lt;i&gt;.&lt;key&gt;" -&gt; (i, key); (-1, "") when it isn't a place's button.</summary>
        public static (int Seat, string Key) Split(string bid)
        {
            int dot = bid.IndexOf('.');
            if (!bid.StartsWith("s", StringComparison.Ordinal) || dot < 2 || !IsValidInt(bid.Substring(1, dot - 1)))
                return (-1, "");
            int seat = int.Parse(bid.Substring(1, dot - 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
            return (seat, bid.Substring(dot + 1));
        }

        /// <summary>GDScript String.is_valid_int(): an optional ONE leading '+' or '-', then at least one ASCII '0'-'9', nothing else (no spaces).</summary>
        private static bool IsValidInt(string s)
        {
            int i = 0;
            int n = s.Length;
            if (n > 0 && (s[0] == '+' || s[0] == '-'))
                i = 1;
            if (i >= n)
                return false;
            for (; i < n; i++)
                if (s[i] < '0' || s[i] > '9')
                    return false;
            return true;
        }

        /// <summary>blackjack.gd:229-230 betting_open.</summary>
        public bool BettingOpen()
        {
            return Phase == "bets" || Phase == "play";
        }

        /// <summary>blackjack.gd:238-239 legal: a bet of this kind is allowed now.</summary>
        public bool Legal(string kind)
        {
            return (kind == "bet" && Phase == "bets") || (kind == "double" && Phase == "play");
        }

        /// <summary>blackjack.gd:262-266 _seat_of: the place this player claimed, or -1.</summary>
        public int SeatOf(long pid)
        {
            foreach (var kv in Claims)
                if (kv.Value == pid)
                    return kv.Key;
            return -1;
        }

        /// <summary>blackjack.gd:291-296 owner_of: who plays place "s&lt;i&gt;" (0 = nobody).</summary>
        public long OwnerOf(string place)
        {
            int i = Split(place + ".x").Seat;
            if (i < 0 || i >= BjSeats.Seats)
                return 0;
            long fallback = 0;   // (no hand at the place: hands.get(i, {}).get("pid", 0))
            if (Hands.TryGetValue(i, out var h))
                fallback = h.Pid;
            return Claims.Get(i, fallback);
        }

        /// <summary>blackjack.gd:299-312 button_enabled: the button is lit for this player.</summary>
        public bool ButtonEnabled(long pid, string bid)
        {
            (int Seat, string Key) sp = Split(bid);
            int i = sp.Seat;
            if (i < 0 || i >= BjSeats.Seats || Claims.Get(i, pid) != pid)
                return false;   // (someone else's place)
            bool hasHand = Hands.TryGetValue(i, out var h);
            switch (sp.Key)
            {
                case "play":
                    return Phase == "bets" && !hasHand;
                case "hit":
                case "stand":
                    return Phase == "play" && hasHand && h.Pid == pid && !h.Done;
                case "double":
                    return Phase == "play" && hasHand && h.Pid == pid && !h.Done && BlackjackRules.CanDouble(h.Cards);
            }
            return true;
        }

        /// <summary>blackjack.gd:352-359 _claim: place i is this player's (one place at a time).</summary>
        public void Claim(int i, long pid)
        {
            if (Claims.Get(i, 0) == pid)
                return;
            int old = SeatOf(pid);
            if (old >= 0)
                Unclaim(old);
            Claims[i] = pid;
        }

        /// <summary>blackjack.gd:363-368 _unclaim: walked away; a hand in play stands.</summary>
        public void Unclaim(int i)
        {
            long pid = Claims.Get(i, 0);
            Claims.Remove(i);
            if (Hands.TryGetValue(i, out var h) && h.Pid == pid && Phase == "play")
                h.Done = true;
        }

        /// <summary>blackjack.gd:275-280 _check_all_locked: everyone at a console has bet: deal now.</summary>
        public void CheckAllLocked()
        {
            for (int i = 0; i < BjSeats.Seats; i++)
                if (Claims.Has(i) && !Hands.Has(i))
                    return;
            if (!Hands.IsEmpty)
                Timer = 0.01;
        }
    }
}
