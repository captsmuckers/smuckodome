using System;
using System.Numerics;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// Card P4-DL-06 (part 3): headshots and hits with their pay and hitmarkers: _headshot 2340-2352, _hit 2356-2364,
    /// _earn 2910-2917, _mark 4228-4232, _bot_vary 6967-6968. Golden: deadline_rules/hits; gate: DeadlineHitsTests.Hits.
    /// </summary>
    public sealed partial class DeadlineRules
    {
        /// <summary>game.gd:6967-6968 bots vary their skill: real matches, or --deadline-bot-skill.</summary>
        public bool BotVary() => throw new NotImplementedException();

        /// <summary>game.gd:2340-2352 a headshot? Bodies without a camera (p.Cam null) roll BOT_HEAD (or the bot
        /// brain's share) with one randf, people with no camera never; the CEO never.</summary>
        public bool Headshot(DlBody p, DlZed d) => throw new NotImplementedException();

        /// <summary>game.gd:2356-2364 damage a coworker (KILL ORDER: 1e6) and pay HIT_PAY on a hit; marks.</summary>
        public void Hit(int pid, int id, double dmg, Vector2 push, string how, double stun = 0.0) => throw new NotImplementedException();

        /// <summary>game.gd:2910-2917 money and the earn pop (HAZARD PAY doubles).</summary>
        public void Earn(int pid, int n) => throw new NotImplementedException();

        /// <summary>game.gd:4228-4232 keep the best hitmarker kind this tick (MARK_RANK).</summary>
        public void Mark(int pid, int k) => throw new NotImplementedException();
    }
}
