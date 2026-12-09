using System;
using System.Collections.Generic;

namespace SmuckoDome.Core.Casino
{
    /// <summary>
    /// pinball_sim.gd part C (card L1-24c): game flow. new_game, serving, events and messages, scoring, the per-tick
    /// timers, the plunger launch, nudges/tilt, lane change, mission progress, drains, end of ball. Needs parts A, B.
    /// GDScript private names lose the underscore (_ev is AddEv: Ev is the event list).
    /// </summary>
    public sealed partial class PinballSim
    {
        /// <summary>:370-381 new_game. levels empty/null = keep the current Prizes. rng = (seed &amp; 0x7fffffff) | 1.
        /// Resets every STATE field to a fresh sim's value first (from_array of a new sim's to_array).</summary>
        public void NewGame(long seedV, long[]? levels = null) => throw new NotImplementedException();

        /// <summary>:384-386 _serve.</summary>
        public void Serve(double after, bool auto) => throw new NotImplementedException();

        /// <summary>:389-401 _put_ball: the first free slot, or -1.</summary>
        public int PutBall(double x, double y, double vx0, double vy0, int st = 1) => throw new NotImplementedException();

        /// <summary>:416-418 _ev: append (k, a) to Ev unless Quiet.</summary>
        public void AddEv(int k, int a) => throw new NotImplementedException();

        /// <summary>:421-424 _say.</summary>
        public void Say(int m, int arg = 0, double secs = 2.0) => throw new NotImplementedException();

        /// <summary>:427-434 add (prizes: the knocker when you pass a paytable level).</summary>
        public void Add(long points) => throw new NotImplementedException();

        /// <summary>:437-438 _stat: Stats[k] += 1.</summary>
        public void Stat(string k) => throw new NotImplementedException();

        /// <summary>:508-511 _lower_flippers.</summary>
        public void LowerFlippers() => throw new NotImplementedException();

        /// <summary>:514-560 _timers.</summary>
        public void Timers() => throw new NotImplementedException();

        /// <summary>:570-580 _launch.</summary>
        public void Launch(double power) => throw new NotImplementedException();

        /// <summary>:583-602 _nudge.</summary>
        public void Nudge() => throw new NotImplementedException();

        /// <summary>:605-611 _lane_change.</summary>
        public void LaneChange(int s) => throw new NotImplementedException();

        /// <summary>:1077-1091 _progress.</summary>
        public void Progress(int m) => throw new NotImplementedException();

        /// <summary>:1094-1106 _drain.</summary>
        public void Drain(int i) => throw new NotImplementedException();

        /// <summary>:1109-1123 _end_check.</summary>
        public void EndCheck() => throw new NotImplementedException();

        /// <summary>:1126-1157 _next_ball.</summary>
        public void NextBall() => throw new NotImplementedException();
    }
}
