using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class TltwRules
    {
        /// <summary>team_line_tower_wars.gd:1049-1050 is_busy: under construction / upgrading.</summary>
        public static bool IsBusy(TltwTower tw)
        {
            throw new NotImplementedException();
        }

        /// <summary>team_line_tower_wars.gd:894-911 _build_problem: "" if a tower may go on yard L's cell ci now, else why not.</summary>
        public static string BuildProblem(TltwMatch m, int L, int ci)
        {
            throw new NotImplementedException();
        }

        /// <summary>team_line_tower_wars.gd:1013-1023 _start_work: a construction / upgrade starts (the prop is respawned with scaffolding).</summary>
        public static void StartWork(TltwMatch m, TltwTower tw, double t, int to, long pay, int ps)
        {
            throw new NotImplementedException();
        }

        /// <summary>team_line_tower_wars.gd:1026-1036 _finish_work.</summary>
        public static void FinishWork(TltwMatch m, TltwTower tw)
        {
            throw new NotImplementedException();
        }

        /// <summary>team_line_tower_wars.gd:1039-1046 _work_tick. The game.fx line is left out.</summary>
        public static void WorkTick(TltwMatch m, double dt)
        {
            throw new NotImplementedException();
        }
    }
}
