using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.CritterCourt
{
    /// <summary>Group A1 (P4-CC-02): the labs without filler, the newcomer's team, the Pen's drop and ladder points,
    /// names, the HUD additions.</summary>
    public static partial class CourtRules
    {
        /// <summary>game.gd:605-606 _solo_lab: the scripted labs (no filler bots, win checks, events or start
        /// protection).</summary>
        public static bool SoloLab(string lab) => throw new NotImplementedException();

        /// <summary>game.gd:545-551 spawn_data (+ mode.gd:646-648 team_spawn_data): a human who joins while filler bots
        /// play takes a bot's team. Returns the team and its hat colour.</summary>
        public static (int Team, Rgba Hat) SpawnData(CcRoster r, IReadOnlyList<int> myBots, int pid) => throw new NotImplementedException();

        /// <summary>game.gd:1319-1321 _drop_point: where the pet carrier drops a team's new animal into the Pen.</summary>
        public static Vector3 DropPoint(CcState s, int t, GodotGlobalRandom g) => throw new NotImplementedException();

        /// <summary>game.gd:1732-1734 _ladder_point: the top of a team's ladder out of the mud.</summary>
        public static Vector3 LadderPoint(CcState s, int t, GodotGlobalRandom g) => throw new NotImplementedException();

        /// <summary>game.gd:2120-2124 pname_of (+ mode.gd:283-287): the body's name, else the roster's, else "someone".</summary>
        public static string PNameOf(CcRoster r, int pid) => throw new NotImplementedException();

        /// <summary>game.gd:2138-2139 round_lines: none (the widgets say it all).</summary>
        public static List<string> RoundLines() => throw new NotImplementedException();

        /// <summary>game.gd:2142-2155 hud: the mode's additions to round_mode's HUD (team bars, NEXT HIT WINS).</summary>
        public static CcHud Hud(CcState s, CcRoster r) => throw new NotImplementedException();
    }
}
