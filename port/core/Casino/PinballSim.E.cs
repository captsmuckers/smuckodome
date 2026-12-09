using System;
using System.Collections.Generic;

namespace SmuckoDome.Core.Casino
{
    /// <summary>
    /// pinball_sim.gd part E (card L1-24e): one tick. step (inputs, flippers, substeps), the ball motion and contacts
    /// (_move) and ball-ball contacts (_ball_pairs). Needs parts A-D. Only + - * / and sqrt: port the arithmetic in the
    /// same order (no Math.FusedMultiplyAdd, no reassociation) so the bits match.
    /// </summary>
    public sealed partial class PinballSim
    {
        /// <summary>:444-505 step: one tick (1/60 s). Input bits: 1 left flipper, 2 right flipper, 4 plunger held, 8 nudge.</summary>
        public void Step(int inp) => throw new NotImplementedException();

        /// <summary>:616-809 _move: move ball i by h seconds and resolve its contacts.</summary>
        public void Move(int i, double h) => throw new NotImplementedException();

        /// <summary>:812-839 _ball_pairs.</summary>
        public void BallPairs() => throw new NotImplementedException();
    }
}
