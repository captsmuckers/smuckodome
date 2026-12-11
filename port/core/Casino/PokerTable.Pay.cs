using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Poker;

namespace SmuckoDome.Core.Casino
{
    public sealed partial class PokerTable
    {
        /// <summary>poker.gd:976-1005 _pay: the pot goes to the winners (place -&gt; chips).</summary>
        public void Pay(GdDict<int, long> won)
        {
            Result = new PkResult();
            long pot = 0;
            long potFree = 0;
            foreach (PkHand h in Hs)
            {
                pot += h.Tot;
                potFree += h.Ftot;
            }
            foreach (var kv in won)
            {
                int i = kv.Key;
                long w = kv.Value;
                PkSeat? o = Occ[i];
                long hp = Hs[i].Pid;
                long wf = pot <= 0 ? 0 : Math.Min(potFree, (long)Math.Round((double)w * potFree / (double)pot, MidpointRounding.AwayFromZero));   // (the pot's share of free chips)
                potFree -= wf;
                pot -= w;
                if (o == null || o.Pid != hp)
                {
                    // (an all-in player who walked off or dropped: the place may even be someone else's now)
                    Credits.Add((hp, w, wf));
                    St.AwayPaid += w;
                    Hs[i].Last = "WIN";
                    Result!.Won.Add((i, w - Hs[i].Tot));
                    continue;
                }
                o.Stack += w;
                o.Free += wf;
                Hs[i].Last = "WIN";
                Result!.Won.Add((i, w - Hs[i].Tot));
                Esc(i);
            }
            foreach (PkHand h in Hs)
            {
                h.Tot = 0;
                h.Bet = 0;
                h.Ftot = 0;
            }
        }

        /// <summary>poker.gd:967-972 _win_uncontested: everyone else folded.</summary>
        public void WinUncontested(int i)
        {
            Actor = -1;
            Pay(new GdDict<int, long> { [i] = PotTotal() });
            Stage = "show";
            StageT = ShowFold;
        }

        /// <summary>poker.gd:934-964 _showdown: the hands are scored and the pots paid. The sfx line is left out.</summary>
        public void Showdown()
        {
            Actor = -1;
            var scores = new GdDict<int, long>();
            var folded = new List<int>();
            var contrib = new GdDict<int, long>();
            for (int i = 0; i < Seats; i++)
            {
                PkHand h = Hs[i];
                if (h.Tot > 0)
                    contrib[i] = h.Tot;
                if (h.Live && h.Fold)
                    folded.Add(i);
                if (Live(i))
                {
                    var all = new List<int>(h.Cards);
                    all.AddRange(Board);
                    scores[i] = Cards.Eval(all);
                    h.Shown = true;
                }
            }
            var pots = Cards.BuildPots(contrib, folded);
            if (pots.Count > 1)
                St.SidePots += pots.Count - 1;
            var won = Cards.Distribute(pots, scores, Order);
            Pay(won);
            int top = -1;
            foreach (var kv in won)
            {
                if (scores.Has(kv.Key) && (top < 0 || kv.Value > won[top]))
                    top = kv.Key;
            }
            if (top >= 0)
            {
                string desc = Cards.Describe((int)scores[top]);
                Result!.Name = desc.StartsWith("Royal", StringComparison.Ordinal) ? "ROYAL FLUSH" : Cards.Cats[Cards.Category((int)scores[top])].ToUpperInvariant();
                Result!.Desc = desc;
            }
            St.Showdowns += 1;
            Stage = "show";
            StageT = Show;
        }
    }
}