using System;
using System.Collections.Generic;

namespace SmuckoDome.Core.Modes.BigRick
{
    // P4-BR-05 (group A3, PHASE4 "BrRules.Crew.cs"): the players' tick (trampoline, ankle slaps, out of bounds), falls,
    // the HUD, results and awards, voice effects. (DOWN / revives / wipes are RickRules.cs, the earlier port.)
    public static partial class RickRules
    {
        /// <summary>game.gd:1373-1397 _tick_players.</summary>
        public static void TickPlayers(RickWorld w, double dt) => throw new NotImplementedException();

        /// <summary>game.gd:1400-1401 on_player_fell: back on the lawn.</summary>
        public static void OnPlayerFell(RickWorld w, RickBody p) => throw new NotImplementedException();

        /// <summary>game.gd:1404-1408 on_prop_fell.</summary>
        public static void OnPropFell(RickWorld w, int eid) => throw new NotImplementedException();

        /// <summary>game.gd:1413-1415 _bar.</summary>
        public static string Bar(double v, int n = 20) => throw new NotImplementedException();

        /// <summary>game.gd:1418-1424 hud.</summary>
        public static RickHud Hud(RickState s) => throw new NotImplementedException();

        /// <summary>game.gd:1427-1445 results_text (awards go to <paramref name="sc"/>).</summary>
        public static string ResultsText(RickWorld w, ModeScoring sc) => throw new NotImplementedException();

        /// <summary>game.gd:1448-1476 extra_results.</summary>
        public static List<string> ExtraResults(RickWorld w, ModeScoring sc) => throw new NotImplementedException();

        /// <summary>game.gd:669-679 voice_fx ("" = the base mode decides).</summary>
        public static string VoiceFx(RickState s, int pid) => throw new NotImplementedException();

        /// <summary>game.gd:682-694 _voice_range: whoever is lifted or chewed is heard everywhere.</summary>
        public static void VoiceRange(RickWorld w) => throw new NotImplementedException();

        /// <summary>game.gd:3808-3814 unstuck_allowed ("" = allowed).</summary>
        public static string UnstuckAllowed(RickState s, int pid) => throw new NotImplementedException();
    }
}
