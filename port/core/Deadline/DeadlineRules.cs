using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// The Deadline server rules (games/deadline/game.gd minus the engine): one partial class, one file per card
    /// (DeadlineRules.Basics.cs P4-DL-05, .Box.cs 05, .Hits.cs 06, .Round.cs 15, ...). It owns the plain state
    /// (<see cref="DeadlineState"/>) and reaches the engine only through <see cref="IDeadlineHost"/>, the crowd through
    /// <see cref="IDeadlineCrowd"/> and global randomness through <see cref="GodotGlobalRandom"/> (same draws, same
    /// order as game.gd's randf / randi). This file is the plumbing (card P4-DL-02); it has no rules of its own.
    /// </summary>
    public sealed partial class DeadlineRules
    {
        public readonly DeadlineState S;
        public readonly IDeadlineHost Host;
        public readonly IDeadlineCrowd Crowd;
        public readonly GodotGlobalRandom Rand;
        /// <summary>game.gd `grid` (the walk grid; build_static makes it).</summary>
        public readonly Grid Grid;
        /// <summary>_zhist (game.gd:2079): the coworker position history for lag rewind.</summary>
        public readonly ZHistory ZHist = new ZHistory();

        public DeadlineRules(DeadlineState s, IDeadlineHost host, IDeadlineCrowd crowd, GodotGlobalRandom rand, Grid grid)
        {
            S = s;
            Host = host;
            Crowd = crowd;
            Rand = rand;
            Grid = grid;
        }
    }
}
