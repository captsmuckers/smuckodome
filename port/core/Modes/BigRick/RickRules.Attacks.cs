using System;
using System.Numerics;

namespace SmuckoDome.Core.Modes.BigRick
{
    // P4-BR-08 (group B2, PHASE4 "BrRick.Attacks.cs"): the base and MAIN COURSE attacks: swat, burp, stomp, grab
    // (its hit). (_start_laugh and _tell_more are in RickRules.Ai.cs: the brain needs them.)
    public static partial class RickRules
    {
        /// <summary>game.gd:940-980 _hit.</summary>
        public static void Hit(RickWorld w, string id) => throw new NotImplementedException();

        /// <summary>game.gd:998-1010 _grill_cover: the grill is between you and him (and you're not up high).</summary>
        public static bool GrillCover(RickState s, Vector3 pos) => throw new NotImplementedException();

        /// <summary>game.gd:1013-1016 _hit_player.</summary>
        public static void HitPlayer(RickWorld w, RickBody p, string how) => throw new NotImplementedException();

        /// <summary>game.gd:2747-2770 _start_more: stomp, grab, chug.</summary>
        public static void StartMore(RickWorld w, string id, RickBody? tp, double tt) => throw new NotImplementedException();

        /// <summary>game.gd:2785-2806 _hit_more.</summary>
        public static void HitMore(RickWorld w, string id) => throw new NotImplementedException();

        /// <summary>game.gd:2809-2826 _stomp_at.</summary>
        public static void StompAt(RickWorld w, Vector3 c) => throw new NotImplementedException();
    }
}
