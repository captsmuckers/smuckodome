using System;

namespace SmuckoDome.Core.Net
{
    /// <summary>
    /// How many of a player's inputs the host steps, over time. A predicted body walks one step for each input, so more inputs
    /// a second would be a faster walk. A player gets as many steps as time has passed (and <see cref="Slack"/> more: clocks
    /// differ, and a client's is nudged to keep up with the host's), and what they didn't use is kept, up to <see cref="Kept"/>:
    /// inputs held up on the way and delivered together are all stepped at once, as many as were missing.
    /// </summary>
    public sealed class StepBudget
    {
        /// <summary>Steps over the time that passed: 5 %.</summary>
        public const double Slack = 1.05;
        /// <summary>The most that is kept: everything the session holds for a late burst (24 to catch up on, 6 queued) and a few.</summary>
        public const double Kept = 36;

        double _left = Kept, _at;
        bool _any;

        /// <summary>A host tick, at `now` seconds of real time. Time counts by whichever ran further, the tick or the clock: a host that
        /// drops ticks still takes what an honest player sent meanwhile, and a session ticked by hand has no clock.</summary>
        public void Tick(double now, double rate = 60)
        {
            double due = 1;
            if (_any && now > _at)
                due = Math.Max(due, (now - _at) * rate);
            _any = true;
            _at = now;
            _left = Math.Min(Kept, _left + due * Slack);
        }

        /// <summary>One more step, if there is one left.</summary>
        public bool Take()
        {
            if (_left < 1)
                return false;
            _left -= 1;
            return true;
        }
    }
}
