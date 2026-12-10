using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.CritterCourt
{
    /// <summary>Group B3 (P4-CC-09): shoves, falling into the mud, ring-outs and DENIED, comebacks (the launch tube and
    /// the flight back), landing, the dung ball. Also the state halves of A4's body swaps (_to_pen, _make_animal,
    /// _make_human), which this group calls; the collision shape swap itself is engine side (game.gd:1358-1364).</summary>
    public static partial class CourtRules
    {
        /// <summary>game.gd:1698-1729 _shove: a punched-up shove divided by the target's weight; snails in their shell
        /// bounce the attacker off instead; an enemy's shove is remembered for ring-out credit.</summary>
        public static void Shove(CcCtx c, CcThing? b, Vector3 dir, double spd, double up, CcThing? by, int depth = 0)
            => throw new NotImplementedException();

        /// <summary>game.gd:1737-1755 _fell_in_mud.</summary>
        public static void FellInMud(CcCtx c, CcBody p, CcPlayer st) => throw new NotImplementedException();

        /// <summary>game.gd:1759-1782 _ringout: who (a pid, or PETE_ID) knocked victim (a player or Pete) into the mud.</summary>
        public static void Ringout(CcCtx c, int who, CcThing victim) => throw new NotImplementedException();

        /// <summary>game.gd:1785-1795 _comeback: into the launch tube.</summary>
        public static void Comeback(CcCtx c, CcBody p, CcPlayer st) => throw new NotImplementedException();

        /// <summary>game.gd:1799-1822 _fire_back: out of the tube in a high arc onto your own half, human again, with
        /// the cone of shame.</summary>
        public static void FireBack(CcCtx c, CcBody p, CcPlayer st) => throw new NotImplementedException();

        /// <summary>game.gd:1825-1829 _tick_landing.</summary>
        public static void TickLanding(CcCtx c, CcBody p, CcPlayer st) => throw new NotImplementedException();

        /// <summary>game.gd:1951-1961 _give_ball: a fresh dung ball at the beetle's feet (ICcWorld.Spawn "ball").</summary>
        public static void GiveBall(CcCtx c, CcBody p, CcPlayer st) => throw new NotImplementedException();

        /// <summary>game.gd:1964-1969 _drop_ball.</summary>
        public static void DropBall(CcCtx c, CcPlayer st) => throw new NotImplementedException();

        /// <summary>game.gd:1976-2009 _tick_balls: balls roll back to their beetle and flatten whoever they hit.</summary>
        public static void TickBalls(CcCtx c, double dt) => throw new NotImplementedException();

        /// <summary>game.gd:1308-1316 _to_pen: after the beat, the pet carrier drops you into the Pen as your animal.</summary>
        public static void ToPen(CcCtx c, CcBody p) => throw new NotImplementedException();

        /// <summary>game.gd:1325-1347 _make_animal (state half): mass 60 kg x weight, upright, axis-locked, no jump
        /// feel; AnimalShape tells the engine to put the short capsule on.</summary>
        public static void MakeAnimal(CcCtx c, CcBody p, int kind) => throw new NotImplementedException();

        /// <summary>game.gd:1349-1357 _make_human (state half): the capsule back (0.4 m up), 60 kg, the ball gone.</summary>
        public static void MakeHuman(CcCtx c, CcBody p) => throw new NotImplementedException();

        /// <summary>mode.gd:207-216 respawn: the body moved to where (identity basis) and stopped.</summary>
        public static void Respawn(CcCtx c, CcBody p, Vector3 where) => throw new NotImplementedException();

        /// <summary>mode.gd:276-280 reset_prop.</summary>
        public static void ResetProp(CcCtx c, CcProp e, Vector3 pos) => throw new NotImplementedException();
    }
}
