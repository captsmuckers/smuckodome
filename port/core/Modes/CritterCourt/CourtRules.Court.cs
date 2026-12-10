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
        static readonly string[] SoloLabs = { "critter_rocket", "critter_pen", "critter_balance", "critter_reload", "critter_ui", "cc_procgen" };

        /// <summary>game.gd:605-606 _solo_lab: the scripted labs (no filler bots, win checks, events or start
        /// protection).</summary>
        public static bool SoloLab(string lab) => Array.IndexOf(SoloLabs, lab) >= 0;

        /// <summary>game.gd:545-551 spawn_data (+ mode.gd:646-648 team_spawn_data): a human who joins while filler bots
        /// play takes a bot's team. Returns the team and its hat colour.</summary>
        public static (int Team, Rgba Hat) SpawnData(CcRoster r, IReadOnlyList<int> myBots, int pid)
        {
            if (!r.Teams.Has(pid) && !Contains(myBots, pid) && r.Peers.Contains(pid))
            {
                foreach (int b in myBots)
                {
                    if (r.Bodies.Has(b))
                    {
                        r.Teams[pid] = r.Teams[b];
                        break;
                    }
                }
            }
            int t = TeamOf(r, pid);
            return (t, TeamRules.TeamColors[t]);
        }

        static bool Contains(IReadOnlyList<int> l, int v)
        {
            for (int i = 0; i < l.Count; i++)
                if (l[i] == v)
                    return true;
            return false;
        }

        /// <summary>game.gd:1319-1321 _drop_point: where the pet carrier drops a team's new animal into the Pen.</summary>
        public static Vector3 DropPoint(CcState s, int t, GodotGlobalRandom g)
        {
            double r = PenR(s);
            return Pen + new Vector3((float)(Side(t) * Math.Min(2.0, r * 0.45)), (float)(PenY + 2.0), (float)g.RandfRange(-0.8, 0.8));
        }

        /// <summary>game.gd:1732-1734 _ladder_point: the top of a team's ladder out of the mud.</summary>
        public static Vector3 LadderPoint(CcState s, int t, GodotGlobalRandom g)
        {
            double r = PenR(s);
            return Pen + new Vector3((float)(Side(t) * r * 0.55), (float)(PenY + 1.0), (float)g.RandfRange(-0.6, 0.6));
        }

        /// <summary>game.gd:2120-2124 pname_of (+ mode.gd:283-287): the body's name, else the roster's, else "someone".</summary>
        public static string PNameOf(CcRoster r, int pid)
        {
            var b = r.Body(pid);
            if (b != null)
                return b.PName;
            if (r.NetNames.Has(pid))
                return r.NetNames[pid];
            return "someone";
        }

        /// <summary>game.gd:2138-2139 round_lines: none (the widgets say it all).</summary>
        public static List<string> RoundLines() => new List<string>();

        /// <summary>game.gd:2142-2155 hud: the mode's additions to round_mode's HUD (team bars, NEXT HIT WINS).</summary>
        public static CcHud Hud(CcState s, CcRoster r)
        {
            var h = new CcHud();
            if (s.RoundN > 0)
            {
                var bars = new List<CcBar>();
                for (int t = 0; t < 2; t++)
                {
                    int n = TeamPlayers(r, t).Count;
                    int hu = HumansOf(s, r, t);
                    bars.Add(new CcBar(GdFormat.F("%s  %d/%d", TeamRules.TeamNames[t], (long)hu, (long)n), hu / Math.Max(n, 1.0),
                        TeamRules.TeamColors[t]));
                }
                h.Bars = bars;
            }
            if (s.CcOt && s.Phase == "play")
                h.Center = "NEXT HIT WINS";
            return h;
        }
    }
}
