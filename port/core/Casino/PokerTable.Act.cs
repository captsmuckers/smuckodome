using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Casino
{
    public sealed partial class PokerTable
    {
        /// <summary>poker.gd:775-787 _advance: after place lastI acted: who's next, or the street / hand ends.</summary>
        public void Advance(int lastI)
        {
            if (Count(Live) == 1)
            {
                WinUncontested(NextWhere(-1, Live));
                return;
            }
            if (RoundDone())
            {
                EndStreet();
                return;
            }
            int nx = NextWhere(lastI, i => CanAct(i) && (!Hs[i].Acted || Hs[i].Bet < CurBet));
            if (nx < 0)
            {
                EndStreet();
                return;
            }
            SetActor(nx);
        }

        /// <summary>poker.gd:824-874 act: a betting action (fold, check, call, raise to `to`, allin); false = not allowed. The sfx line is left out.</summary>
        public bool Act(int i, string kind, long to = 0)
        {
            if (Stage != "bet" || i != Actor || i < 0)
                return false;
            PkHand h = Hs[i];
            long toCall = CurBet - h.Bet;
            switch (kind)
            {
                case "fold":
                    h.Fold = true;
                    h.Last = "FOLD";
                    break;
                case "check":
                    if (toCall > 0)
                        return false;
                    h.Last = "CHECK";
                    break;
                case "call":
                    if (toCall <= 0)
                        return false;
                    Put(i, toCall);
                    h.Last = h.Allin ? "ALL IN" : "CALL";
                    break;
                case "raise":
                case "allin":
                    long maxTo = h.Bet + Occ[i]!.Stack;   // (the GDScript reads occ[i] unguarded: the actor always has a seat)
                    long target = kind == "allin" ? maxTo : GdMath.ClampI(to, CurBet + MinRaise, maxTo);   // (clampi, not Math.Clamp: it does not throw when min > max)
                    if (target <= CurBet || h.Lock)
                    {
                        if (kind == "raise")
                            return false;
                        if (toCall <= 0)
                            return false;
                        return Act(i, "call");   // (all in for less than a call, or after a short all-in)
                    }
                    long was = CurBet;
                    Put(i, target - h.Bet);
                    long raiseBy = target - was;
                    if (raiseBy >= MinRaise)
                    {
                        MinRaise = raiseBy;
                        for (int j = 0; j < Seats; j++)
                        {
                            if (j != i && CanAct(j))
                            {
                                Hs[j].Acted = false;
                                Hs[j].Lock = false;
                            }
                        }
                    }
                    else
                    {
                        for (int j = 0; j < Seats; j++)   // a short all-in: the others must answer it, but can't re-raise
                        {
                            if (j != i && CanAct(j) && Hs[j].Acted)
                            {
                                Hs[j].Acted = false;
                                Hs[j].Lock = true;
                            }
                        }
                    }
                    CurBet = target;
                    h.Last = h.Allin ? "ALL IN" : (was == 0 ? "BET" : "RAISE");
                    break;
                default:
                    return false;
            }
            h.Acted = true;
            h.Lock = false;
            Actor = -1;
            Advance(i);
            return true;
        }

        /// <summary>poker.gd:877-889 _timeout: the actor's clock ran out.</summary>
        public void Timeout()
        {
            if (Actor < 0)
                return;
            int i = Actor;
            St.Timeouts += 1;
            PkSeat? o = Occ[i];
            if (o != null)
            {
                o.To += 1;
                if (o.To >= SitOutAfter)
                    o.Out = true;
            }
            if (CurBet - Hs[i].Bet <= 0)
                Act(i, "check");
            else
                Act(i, "fold");
        }
    }
}