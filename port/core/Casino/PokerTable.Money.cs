using System;
using System.Collections.Generic;

namespace SmuckoDome.Core.Casino
{
    public sealed partial class PokerTable
    {
        /// <summary>poker.gd:393-413 _esc: this table's escrow (and free_held) entry for place i = its stack.</summary>
        public void Esc(int i)
        {
            var o = Occ[i];
            if (o == null)
                return;
            o.Free = Math.Clamp(o.Free, 0, Math.Max(0, o.Stack));
            if (o.Stack > 0)
            {
                Escrow[o.Pid] = o.Stack;
                if (o.Free > 0)
                    FreeHeld[o.Pid] = o.Free;
                else
                    FreeHeld.Remove(o.Pid);
            }
            else
            {
                Escrow.Remove(o.Pid);
                FreeHeld.Remove(o.Pid);
            }
        }

        /// <summary>poker.gd:754-767 _put: chips from place i's stack into the pot (with their share of free chips).</summary>
        public void Put(int i, long a)
        {
            var h = Hs[i];
            var o = Occ[i]!;   // never null when called (the GDScript reads occ[i] unguarded)
            a = Math.Clamp(a, 0, o.Stack);
            long fr = o.Free;
            long fm = o.Stack <= 0 ? 0 : Math.Min(fr, (long)Math.Round((double)a * fr / (double)o.Stack, MidpointRounding.AwayFromZero));   // (its share of free chips)
            o.Free = fr - fm;
            h.Ftot += fm;
            o.Stack -= a;
            h.Bet += a;
            h.Tot += a;
            if (o.Stack == 0)
                h.Allin = true;
            Esc(i);
        }

        /// <summary>poker.gd:770-772 _post: a blind.</summary>
        public void Post(int i, long amt, string tag)
        {
            Put(i, amt);
            Hs[i].Last = Hs[i].Allin ? "ALL IN" : tag;
        }
    }
}
