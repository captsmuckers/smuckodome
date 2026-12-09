using System;
using System.Collections.Generic;
using SmuckoDome.Core.Bots;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Game.Bots
{
    /// <summary>
    /// scripts/bots.gd engine side: the server-wide BOTS ON/OFF setting, generic filler bodies at match start and
    /// driving them every play tick with the mode's BotInput (or Wander). Pure rules are Core.Bots.BotRules.
    /// </summary>
    public interface IBotDriver
    {
        /// <summary>bots.gd:56-66 on() (match override, then --bots=off / lab bots_off, then the yard setting).</summary>
        bool On { get; }
        void SetOn(bool v);
        /// <summary>bots.gd:52-53.</summary>
        void SetMatchOverride(string m);
        bool IsFiller(int pid);
        IReadOnlyList<int> Fillers { get; }
        /// <summary>bots.gd:98-125 fill: spawn filler right after the people at a match start.</summary>
        void Fill(IGame game, ModeBase mode);
        /// <summary>bots.gd:128-141 drive: write each filler's input into game.Inputs.</summary>
        void Drive(IGame game, ModeBase mode, double dt);
        /// <summary>bot_brain.gd:46-53 mem(mode, pid): per-bot memory for this mode instance.</summary>
        BotMemory Mem(ModeBase mode, int pid);
        /// <summary>bot_brain.gd:59-63 driven: the bodies bots drive right now (asked for Mem in the last second).</summary>
        List<IPlayer> Driven(ModeBase mode, IReadOnlyList<IPlayer> bodies);
        /// <summary>bot_brain.gd:68-111 steer, with the UNSTUCK call (bot_brain.gd:119-127) done here.</summary>
        SmuckoDome.Core.Net.InputFrame Steer(ModeBase mode, IPlayer p, Vec3 to, double arrive = 0.6, double speed = 1.0);
    }

    /// <summary>Adapter: a player as the engine-free bot code sees it.</summary>
    public static class BotBodies
    {
        public static IBotBody BotBodyOf(IPlayer p) => throw new NotImplementedException();
    }
}
