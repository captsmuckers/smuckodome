using System;
using System.Collections.Generic;
using System.Numerics;

namespace SmuckoDome.Core.Modes.BigRick
{
    // P4-BR-13 (group B7, PHASE4 "BrRules.Bots.cs"): the bots: dodge the red, jump the wave, carry the cake, revive
    // friends, work the kegs, feed him.
    public static partial class RickRules
    {
        /// <summary>game.gd:1897-2011 bot_input (bot pid at time t). The engine reads M (move), A (aim), B (buttons);
        /// a Throw call means the bot threw what it held this tick.</summary>
        public static RickBotInput BotInput(RickWorld w, int pid, double t) => throw new NotImplementedException();

        /// <summary>game.gd:2014-2021 _bot_pump.</summary>
        public static RickBotInput BotPump(RickWorld w, int pid, int i, Vector3 pos) => throw new NotImplementedException();

        /// <summary>game.gd:2029-2041 _cake_crew: the bots nearest the cake carry it.</summary>
        public static List<int> CakeCrew(RickWorld w) => throw new NotImplementedException();

        /// <summary>game.gd:2047-2085 _bot_job: keg jobs ("hose0", "pump0", ...), "" none.</summary>
        public static string BotJob(RickWorld w, int pid) => throw new NotImplementedException();

        /// <summary>game.gd:2101-2105 _go.</summary>
        public static RickBotInput Go(Vector3 pos, Vector3 goal, int b) => throw new NotImplementedException();

        /// <summary>game.gd:2110-2138 _bot_throw: the best camera aim and wind-up for the held thing to pass target.</summary>
        public static void BotThrow(RickWorld w, RickBody p, Vector3 target) => throw new NotImplementedException();
    }
}
