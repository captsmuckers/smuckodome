using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.CritterCourt
{
    /// <summary>Group B6 (P4-CC-12): the filler bots: on the court (golden rockets, strafing, leading shots, dodging and
    /// catching) and in the Pen (each animal's tactics, staying on the ring).</summary>
    public static partial class CourtRules
    {
        /// <summary>game.gd:2716 BOT_ERR: court bots' aim error (m) at point blank...</summary>
        public const double BotErr = 1.3;
        /// <summary>game.gd:2717 BOT_ERR_M: ...plus this per metre.</summary>
        public const double BotErrM = 0.18;
        /// <summary>game.gd:2718 BOT_GAP: seconds between a bot's shots (on top of the reload).</summary>
        public static readonly double[] BotGap = { 1.5, 3.5 };
        /// <summary>game.gd:2719 BOT_LINE: court bots strafe about this far back from the net.</summary>
        public const double BotLine = 6.0;
        /// <summary>game.gd:2720 BOT_MIN_D: ...and don't fire at anyone closer than this.</summary>
        public const double BotMinD = 7.0;

        /// <summary>game.gd:2724-2735 bot_input: a filler bot's input at time t (null = the empty input {}).</summary>
        public static CcInput? BotInput(CcCtx c, int pid, double t) => throw new NotImplementedException();

        /// <summary>game.gd:2738-2840 _court_bot.</summary>
        public static CcInput CourtBot(CcCtx c, CcBody p, CcPlayer st, CcBotSt bs, double t) => throw new NotImplementedException();

        /// <summary>game.gd:3174-3288 _pen_bot (null = the empty input {}).</summary>
        public static CcInput? PenBot(CcCtx c, CcBody p, CcPlayer st, CcBotSt bs, double t) => throw new NotImplementedException();
    }
}
