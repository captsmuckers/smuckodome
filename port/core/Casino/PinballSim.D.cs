using System;
using System.Collections.Generic;

namespace SmuckoDome.Core.Casino
{
    /// <summary>
    /// pinball_sim.gd part D (card L1-24d): what happens where the ball is: after-move checks, sensors, top lanes,
    /// bumpers, drop targets, the saucer, a held ball, the ramp. Needs parts A, B, C.
    /// </summary>
    public sealed partial class PinballSim
    {
        /// <summary>:842-879 _after_move.</summary>
        public void AfterMove(int i) => throw new NotImplementedException();

        /// <summary>:881-936 _sensor.</summary>
        public void Sensor(int i, int sid) => throw new NotImplementedException();

        /// <summary>:938-961 _lane.</summary>
        public void Lane(int k) => throw new NotImplementedException();

        /// <summary>:963-971 _bumper.</summary>
        public void Bumper(int id) => throw new NotImplementedException();

        /// <summary>:973-993 _drop.</summary>
        public void Drop(int j) => throw new NotImplementedException();

        /// <summary>:995-1033 _saucer (named SaucerIn: Saucer is the position constant).</summary>
        public void SaucerIn(int i) => throw new NotImplementedException();

        /// <summary>:1035-1045 _held.</summary>
        public void Held(int i) => throw new NotImplementedException();

        /// <summary>:1047-1075 _on_ramp.</summary>
        public void OnRamp(int i) => throw new NotImplementedException();
    }
}
