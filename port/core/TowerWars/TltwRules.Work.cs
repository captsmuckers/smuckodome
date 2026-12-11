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
            return tw.Bt > 0.0;
        }

        /// <summary>team_line_tower_wars.gd:894-911 _build_problem: "" if a tower may go on yard L's cell ci now, else why not.</summary>
        public static string BuildProblem(TltwMatch m, int L, int ci)
        {
            if (m.Slots[L] == null)
                return "nobody lives here";
            if (m.Grid[L][ci] != 0)
                return "taken";
            int[] d = TltwGrid.Flow(m.Grid[L], ci);
            if (!TltwGrid.EntryOpen(d))
                return "that would close the path (pests always need a way in)";
            foreach (var kv in m.Creeps)
            {
                TltwCreep cr = kv.Value;
                if (cr.L != L || cr.Air)
                    continue;
                int here = TltwGrid.CiAt(L, cr.X, cr.Z);
                if (here == ci || cr.Wc == ci)
                    return "a pest is standing there";
                if ((here >= 0 && d[here] < 0) || (cr.Wc >= 0 && d[cr.Wc] < 0))
                    return "that would trap a pest";
            }
            return "";
        }

        /// <summary>team_line_tower_wars.gd:1013-1023 _start_work: a construction / upgrade starts (the prop is respawned with scaffolding).</summary>
        public static void StartWork(TltwMatch m, TltwTower tw, double t, int to, long pay, int ps)
        {
            tw.To = to;
            tw.Pay = pay;
            tw.Ps = ps;
            tw.Bt = m.BuildNow ? 0.0 : t;
            if (tw.Bt <= 0.0)
            {
                FinishWork(m, tw);
                return;
            }
            tw.Busy = to == 1 ? 1 : 2;
            Despawn(m, tw.Eid);
            tw.Eid = SpawnTowerProp(m, tw.L, tw.Ci, tw.K, tw.Lvl, tw.Os, tw.Busy);
        }

        /// <summary>team_line_tower_wars.gd:1026-1036 _finish_work.</summary>
        public static void FinishWork(TltwMatch m, TltwTower tw)
        {
            m.AuraDirty = true;
            tw.Bt = 0.0;
            tw.Busy = 0;
            if (tw.To > 1)
                tw.Spent += tw.Pay;
            tw.Lvl = tw.To;
            tw.Pay = 0;
            tw.Cd = Math.Min(tw.Cd, 0.2);
            Despawn(m, tw.Eid);
            tw.Eid = SpawnTowerProp(m, tw.L, tw.Ci, tw.K, tw.Lvl, tw.Os);
        }

        /// <summary>team_line_tower_wars.gd:1039-1046 _work_tick. The game.fx line is left out.</summary>
        public static void WorkTick(TltwMatch m, double dt)
        {
            foreach (var kv in m.Towers)
            {
                TltwTower tw = kv.Value;
                if (tw.Bt > 0.0)
                {
                    tw.Bt = tw.Bt - dt * m.Pace;
                    if (tw.Bt <= 0.0)
                        FinishWork(m, tw);
                }
            }
        }
    }
}