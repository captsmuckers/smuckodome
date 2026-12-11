using System;
using System.Collections.Generic;

namespace SmuckoDome.Core.Casino
{
    public sealed partial class PokerTable
    {
        /// <summary>poker.gd:676-682 _maybe_start.</summary>
        public void MaybeStart()
        {
            throw new NotImplementedException();
        }

        /// <summary>poker.gd:685-733 _start_hand: shuffle, deal, blinds. The rig (labs) and sfx lines are left out.</summary>
        public void StartHand()
        {
            throw new NotImplementedException();
        }

        /// <summary>poker.gd:1008-1018 _end_hand: the busted stand up, the next hand may start.</summary>
        public void EndHand()
        {
            throw new NotImplementedException();
        }

        /// <summary>poker.gd:416-453 _leave: stand up from place i with the stack (a live hand is folded first).</summary>
        public void Leave(int i)
        {
            throw new NotImplementedException();
        }

        /// <summary>poker.gd:1021-1056 tick, without its first loop (the reach check on the claimers' bodies is Unity's), hold_show and the _send refresh.</summary>
        public void Tick(double dt)
        {
            throw new NotImplementedException();
        }
    }
}
