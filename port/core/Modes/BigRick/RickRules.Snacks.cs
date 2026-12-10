using System;

namespace SmuckoDome.Core.Modes.BigRick
{
    // P4-BR-10 (group B4, PHASE4 "BrRules.Snacks.cs"): Grab &amp; Snack: the lift, rescues, swallowing, chewing,
    // spitting, human snacks thrown into the mouth.
    public static partial class RickRules
    {
        /// <summary>game.gd:2829-2840 _grab_player.</summary>
        public static void GrabPlayer(RickWorld w, RickBody p) => throw new NotImplementedException();

        /// <summary>game.gd:2854-2875 _tick_lift.</summary>
        public static void TickLift(RickWorld w, double dt) => throw new NotImplementedException();

        /// <summary>game.gd:2878-2894 _drop_held.</summary>
        public static void DropHeld(RickWorld w, bool rescued) => throw new NotImplementedException();

        /// <summary>game.gd:2897-2918 _swallow (by: who threw them in, 0 = his own snack).</summary>
        public static void Swallow(RickWorld w, RickBody p, int by) => throw new NotImplementedException();

        /// <summary>game.gd:2921-2930 _tick_chew.</summary>
        public static void TickChew(RickWorld w, double dt) => throw new NotImplementedException();

        /// <summary>game.gd:2933-2952 _spit.</summary>
        public static void Spit(RickWorld w, RickBody p) => throw new NotImplementedException();

        /// <summary>game.gd:2955-2967 _tick_spat: spat-out players go DOWN when they land.</summary>
        public static void TickSpat(RickWorld w) => throw new NotImplementedException();

        /// <summary>game.gd:2970-3001 _check_snacks: a player thrown into the mouth.</summary>
        public static void CheckSnacks(RickWorld w) => throw new NotImplementedException();
    }
}
