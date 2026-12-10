using System;
using System.Numerics;

namespace SmuckoDome.Core.Modes.BigRick
{
    // P4-BR-09 (group B3, PHASE4 "BrRick.AttacksM4.cs"): DESSERT's attacks: belly flop, double stomp, the cannonball
    // and its wave; the burp's blast (shared with the finale).
    public static partial class RickRules
    {
        /// <summary>game.gd:3428-3464 _start_m4.</summary>
        public static void StartM4(RickWorld w, string id, RickBody? tp, double tt) => throw new NotImplementedException();

        /// <summary>game.gd:3467-3480 _hit_m4.</summary>
        public static void HitM4(RickWorld w, string id) => throw new NotImplementedException();

        /// <summary>game.gd:3483-3515 _tick_state_m4.</summary>
        public static void TickStateM4(RickWorld w, double dt) => throw new NotImplementedException();

        /// <summary>game.gd:3518-3522 _walk_free.</summary>
        public static void WalkFree(RickState s, Vector3 goal, double step) => throw new NotImplementedException();

        /// <summary>game.gd:3525-3533 _splashdown.</summary>
        public static void Splashdown(RickWorld w) => throw new NotImplementedException();

        /// <summary>game.gd:3536-3557 _wave_tick.</summary>
        public static void WaveTick(RickWorld w) => throw new NotImplementedException();

        /// <summary>game.gd:3655-3678 _burp_blast.</summary>
        public static void BurpBlast(RickWorld w) => throw new NotImplementedException();
    }
}
