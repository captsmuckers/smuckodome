using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.LunchWars
{
    /// <summary>
    /// scripts/modes/lunch_wars.gd, the rules (pure): the mode's state and the parts ported so far. The parts are
    /// partials: .Consts (LW-09), .Pick (LW-10), .Buttons (LW-11); the clubhouse, combat, toys, economy, towers... and
    /// the tick come with LW-12..26 (that card also makes LunchRules the heroes' ILunchHost).
    /// </summary>
    public sealed partial class LunchRules
    {
        public readonly ILunchEngine E;
        /// <summary>The global random (randf / randf_range / randi; shared with the heroes).</summary>
        public readonly GodotGlobalRandom Rng;
        /// <summary>What the heroes see as the mode (set before ServerStart; LW-26: the rules themselves).</summary>
        public ILunchHost? HeroHost;

        // ---- state (lunch_wars.gd 163-223; the vars the ported parts use)
        public int TeamSize = 3;
        public readonly List<LunchSlot>[] Slots = { new List<LunchSlot>(), new List<LunchSlot>() };
        /// <summary>mode.gd teams: peer -> 0 / 1.</summary>
        public readonly GdDict<int, int> Teams = new GdDict<int, int>();
        public readonly GdDict<int, double> KidHp = new GdDict<int, double>();
        public LunchHeroes? Heroes;
        /// <summary>Per team, per lane: queued sends [look, tier, owner].</summary>
        public readonly List<int[]>[][] ChestQ = { new[] { new List<int[]>(), new List<int[]>() }, new[] { new List<int[]>(), new List<int[]>() } };
        public readonly double[][] BossAt = { new double[2], new double[2] };
        public readonly int[][] BossN = { new int[2], new int[2] };
        public readonly List<int> Gates = new List<int>();
        public double Clock;
        public int BotSeq;
        /// <summary>The client state (null = empty).</summary>
        public LunchCs? Cs;
        public bool GatesOpen;
        public readonly GdDict<int, double> Spent = new GdDict<int, double>();
        public readonly GdDict<int, long> SentN = new GdDict<int, long>();
        public bool BotsOnFlag = true;
        public bool Autopilot;

        public LunchRules(ILunchEngine engine, GodotGlobalRandom rng)
        {
            E = engine;
            Rng = rng;
        }
    }
}
