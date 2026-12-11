using System;
using System.Collections.Generic;

namespace SmuckoDome.Core.Casino
{
    public sealed partial class PokerTable
    {
        /// <summary>poker.gd:482-486 _split: "s&lt;i&gt;.&lt;key&gt;" -&gt; (i, key); (-1, "") when it isn't a place's button.</summary>
        public static (int Place, string Key) Split(string bid)
        {
            return BjTable.Split(bid);   // poker.gd _split is character for character blackjack.gd _split
        }

        /// <summary>poker.gd:462-466 _claim_of: the place whose console pid holds, or -1.</summary>
        public int ClaimOf(long pid)
        {
            foreach (var kv in Claims)
                if (kv.Value == pid)
                    return kv.Key;
            return -1;
        }

        /// <summary>poker.gd:469-473 seat_of_pid: the place pid sits at, or -1.</summary>
        public int SeatOfPid(long pid)
        {
            for (int i = 0; i < Seats; i++)
            {
                PkSeat? o = Occ[i];
                if (o != null && o.Pid == pid)
                    return i;
            }
            return -1;
        }

        /// <summary>poker.gd:490-495 options_for.</summary>
        public PkOptions OptionsFor(int i)
        {
            PkHand h = Hs[i];
            long stack = Occ[i]?.Stack ?? 0;
            long call = Math.Min(CurBet - h.Bet, stack);
            long maxTo = h.Bet + stack;
            return new PkOptions(call, Math.Min(CurBet + MinRaise, maxTo), maxTo, !h.Lock && maxTo > CurBet);
        }

        /// <summary>poker.gd:498-502 owner_of: who a place ("s3") belongs to (0 = nobody).</summary>
        public long OwnerOf(string place)
        {
            int i = Split(place + ".x").Place;
            if (i < 0 || i >= Seats)
                return 0;
            PkSeat? o = Occ[i];
            return o != null ? o.Pid : Claims.Get(i, 0);
        }

        /// <summary>poker.gd:505-534 button_enabled: may pid press button bid now?</summary>
        public bool ButtonEnabled(long pid, string bid)
        {
            (int Place, string Key) sp = Split(bid);
            int i = sp.Place;
            if (i < 0 || i >= Seats)
                return false;
            PkSeat? o = Occ[i];
            if (o != null && o.Pid != pid)
                return false;   // (someone's place)
            int mine = SeatOfPid(pid);
            if (mine >= 0 && mine != i)
                return false;   // (you're sitting at another place: a stray press here mustn't cash you out there)
            if (o == null && Claims.Get(i, pid) != pid)
                return false;   // (someone's standing there to buy in; the default is pid itself: an unclaimed place is fine)
            bool turn = o != null && Stage == "bet" && Actor == i;
            switch (sp.Key)
            {
                case "buyin":
                    return o == null && SeatOfPid(pid) < 0;
                case "cashout":
                    return o != null;
                case "fold":
                case "allin":
                    return turn;
                case "check":
                    return turn && OptionsFor(i).Call <= 0;
                case "call":
                    return turn && OptionsFor(i).Call > 0;
                case "raise":
                    return turn && OptionsFor(i).Raise;
                case "xhalf":
                case "xpot":
                    return turn;
                default:
                    return true;   // (keypad digits, "xmin", "xmax", "")
            }
        }
    }
}