using System.Numerics;

namespace SmuckoDome.Core.Feel
{
    /// <summary>
    /// scripts/feel/climb.gd:9-52 T: climbing / mantling / step-up / landing numbers in one table (game_feel_guide.md,
    /// "Platforming and climbing"). Heights "over centre" = above the body's centre (a standing body's centre is
    /// 0.85 m over its feet). One field per GDScript key (<c>T["mantle_up"]</c> -&gt; <c>ClimbTable.MantleUp</c>).
    /// Vector2 values are 32-bit in Godot (System.Numerics.Vector2 here).
    /// </summary>
    public static class ClimbTable
    {
        // --- catching a ledge (hands) ---
        /// <summary>highest ledge top your hands catch, over centre (the level generator reads this: keep)</summary>
        public const double MantleUp = 0.95;
        /// <summary>lowest ledge top that counts (below that it's a step: walk or hop)</summary>
        public const double MantleLow = -0.55;
        /// <summary>how far in front of your centre the ledge is looked for (ground / climb top-outs)</summary>
        public static readonly double[] MantleReach = { 0.5, 0.75 };
        // in the air (a jump or a fall) the catch is wider (guide: "widen the catch window by ~0.2 m and ~0.1 s")
        /// <summary>no higher than the hands (the ray starts 5 cm over this): a sprint jump (1.52 m) reaches
        /// 0.85 + 1.52 + 1.0 = 3.37 m, so 3.4 m walls and FIL's hung teaser shelves (3.4 m+) stay out of reach</summary>
        public const double CatchUp = 0.95;
        /// <summary>chest / belly brushing the lip still catches (- 0.2 m)</summary>
        public const double CatchLow = -0.75;
        /// <summary>+ 0.2 m further out</summary>
        public static readonly double[] CatchReach = { 0.45, 0.7, 0.95 };
        /// <summary>s: the direction you last held toward still counts this long after you let go</summary>
        public const double CatchGrace = 0.1;
        /// <summary>m/s: falling faster than this, no catch (was 7)</summary>
        public const double CatchFallMax = 10.0;
        // --- the mantle itself: up the face, then over the lip, out at the speed you came in ---
        /// <summary>s for a waist-high pull-over (rise &lt;= mantle_rise_waist), without breaking stride</summary>
        public const double MantleTWaist = 0.2;
        /// <summary>s for a head-high one (rise &gt;= mantle_rise_head); in between: interpolated</summary>
        public const double MantleTHead = 0.4;
        /// <summary>m the centre rises for a waist-high ledge (1.0 m box from the ground: ~1.05)</summary>
        public const double MantleRiseWaist = 1.1;
        /// <summary>m ... for a head-high ledge (a 1.8 m wall from a standing jump: ~1.4; 2.6 m: ~1.8)</summary>
        public const double MantleRiseHead = 1.7;
        /// <summary>m/s cap up the face</summary>
        public const double MantleUpMax = 9.0;
        /// <summary>m/s over the lip at least (the old MANTLE_FWD), else your speed coming in</summary>
        public const double MantleFwdMin = 3.2;
        /// <summary>m/s at most out of a mantle (sprint speed)</summary>
        public const double MantleExitMax = 8.5;
        /// <summary>m: no floor this far ahead at the end of a mantle (a beam, a lamp) ...</summary>
        public const double MantleEdgeLook = 0.6;
        /// <summary>m/s ... = you come out this slowly and stay on it, instead of running off</summary>
        public const double MantleEdgeV = 1.0;
        /// <summary>s: a mantle never takes longer than this (then you're let go)</summary>
        public const double MantleMaxT = 0.75;
        // --- step-up on the ground ---
        /// <summary>m over your feet: anything up to this you walk up at once, at speed</summary>
        public const double StepKnee = 0.5;
        /// <summary>s pushing into something waist-high (knee .. step_max) before you climb it (was 0.12)</summary>
        public const double StepPushT = 0.08;
        /// <summary>m/s: running at a waist-high thing this fast vaults it at once (no push wait)</summary>
        public const double StepRunV = 3.0;
        /// <summary>m over your feet: the highest thing you climb onto from the ground</summary>
        public const double StepMax = 1.15;
        /// <summary>m over your feet: lower lips than this the capsule rides over itself</summary>
        public const double StepLow = 0.15;
        // --- climb volumes (ladders, ropes, pipes, climbing holds) ---
        /// <summary>m/s up / down (was 2.7)</summary>
        public const double ClimbSpeed = 3.5;
        /// <summary>m/s up / down with sprint held</summary>
        public const double ClimbSprint = 5.0;
        /// <summary>m/s sideways along a ladder or climbing wall (was 1.6)</summary>
        public const double ClimbSide = 2.2;
        public const double ClimbSideSprint = 3.1;
        // climb jumps: from any climb, by where the stick points when you press jump
        /// <summary>m: stick toward the wall (up) = a lunge up the climb, you catch it again at the top</summary>
        public const double LungeRise = 1.5;
        /// <summary>stick away (or none) = a wall leap: out (m/s), up (m/s); full air control after</summary>
        public static readonly Vector2 Leap = new Vector2(3.6f, 5.0f);
        /// <summary>stick sideways = a leap along the wall across a gap: along (m/s), up (m/s)</summary>
        public static readonly Vector2 LeapSide = new Vector2(5.0f, 4.6f);
        /// <summary>s after a leap away: no grabbing a climb volume (a lunge / side leap: lunge_regrab)</summary>
        public const double Regrab = 0.35;
        public const double LungeRegrab = 0.12;
        /// <summary>m out from your centre where the top of a climb looks for a place to stand
        /// (1.3, 1.5: from the far side of a rope, FIL library route C's balcony)</summary>
        public static readonly double[] TopoutReach = { 0.55, 0.85, 1.1, 1.3, 1.5 };
    }
}
