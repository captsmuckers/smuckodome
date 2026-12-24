using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class TltwRules
    {
        /// <summary>team_line_tower_wars.gd:1054-1075 _build: slot s builds tower k on yard L's cell ci. "" or why not. The game.fx line is left out.</summary>
        public static string Build(TltwMatch m, TltwSlot s, int L, int ci, int k)
        {
            if (L / TltwGrid.MaxLanes != s.L / TltwGrid.MaxLanes)
                return "not your team's alley";
            string why = BuildProblem(m, L, ci);
            if (why != "")
                return why;
            if (m.Picking || k < 0 || k >= TltwTables.Towers.Count || RaceOfKind(k) != s.Race)
                return "not one of your crew's towers";
            long cost = ((long[])TltwTables.Towers[k]["cost"]!)[0];
            if (s.Gold < cost)
                return GdFormat.F("need $%d", cost);
            s.Gold -= cost;
            m.Grid[L][ci] = (byte)(k + 1);
            m.AuraDirty = true;
            m.Dist[L] = TltwGrid.Flow(m.Grid[L]);
            int key = L * TltwGrid.N + ci;
            m.Towers[key] = new TltwTower
            {
                L = L, Ci = ci, K = k, Lvl = 1, Os = s.L, Cd = 0.3, Spent = cost,
                Eid = SpawnTowerProp(m, L, ci, k, 1, s.L), Pos = TltwGrid.CellXz(L, ci),
                Bt = 0.0, Busy = 0, To = 1, Pay = 0,
            };
            StartWork(m, m.Towers[key], TltwTables.BuildT, 1, cost, s.L);
            m.Built[s.Pid] = m.Built.Get(s.Pid, 0) + 1;
            return "";
        }

        /// <summary>team_line_tower_wars.gd:1078-1101 _upgrade. The game.fx line is left out.</summary>
        public static string Upgrade(TltwMatch m, TltwSlot s, int key, int b)
        {
            if (!m.Towers.Has(key))
                return "nothing there";
            TltwTower tw = m.Towers[key];
            if (tw.L / TltwGrid.MaxLanes != s.L / TltwGrid.MaxLanes)
                return "not your team's";
            if (IsBusy(tw))
                return tw.Busy == 1 ? "still building" : "already upgrading";
            if (tw.Lvl >= 4)
                return "maxed";
            ResInit(s);
            long cost;
            if (tw.Lvl == 3)
            {
                if (s.Res![tw.K] != 2)
                    return "research it first";
                cost = (long)TltwTables.Branch[tw.K][Math.Clamp(b, 0, 1)]["cost"]!;
            }
            else
            {
                cost = ((long[])TltwTables.Towers[tw.K]["cost"]!)[tw.Lvl];
            }
            if (s.Gold < cost)
                return GdFormat.F("need $%d", cost);
            s.Gold -= cost;
            StartWork(m, tw, TltwTables.UpT[Math.Min(tw.Lvl + 1, 4)], tw.Lvl < 3 ? tw.Lvl + 1 : 4 + Math.Clamp(b, 0, 1), cost, s.L);
            return "";
        }

        /// <summary>team_line_tower_wars.gd:1104-1110 _res_init: the research lists, once.</summary>
        public static void ResInit(TltwSlot s)
        {
            if (s.Res == null)
            {
                s.Res = new List<long>();
                s.ResT = new List<double>();
                for (int k = 0; k < TltwTables.Towers.Count; k++)
                {
                    s.Res.Add(0);
                    s.ResT.Add(0.0);
                }
            }
        }
    }
}
