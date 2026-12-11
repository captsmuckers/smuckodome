using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class TltwRules
    {
        /// <summary>team_line_tower_wars.gd:1114-1127 _research.</summary>
        public static string Research(TltwMatch m, TltwSlot s, int k)
        {
            ResInit(s);
            if (k < 0 || k >= TltwTables.Towers.Count || RaceOfKind(k) != s.Race)
                return "?";
            if (s.Res![k] == 2)
                return "already researched";
            if (s.Res![k] == 1)
                return "already researching";
            long cost = TltwTables.ResearchCost[k];
            if (s.Gold < cost)
                return GdFormat.F("need $%d", cost);
            s.Gold -= cost;
            s.Res![k] = 1;
            s.ResT![k] = TltwTables.ResearchT;
            return "";
        }

        /// <summary>team_line_tower_wars.gd:1130-1139 _research_tick.</summary>
        public static void ResearchTick(TltwMatch m, double dt)
        {
            foreach (var s in m.Slots)
            {
                if (s == null || s.Res == null)
                    continue;
                for (int k = 0; k < TltwTables.Towers.Count; k++)
                {
                    if (s.Res[k] == 1)
                    {
                        s.ResT![k] = s.ResT[k] - dt * m.Pace;
                        if (s.ResT[k] <= 0.0)
                        {
                            s.Res[k] = 2;
                            m.Tells.Add((s.Pid, GdFormat.F("%s research done", (string)TltwTables.Towers[k]["name"]!)));
                        }
                    }
                }
            }
        }

        /// <summary>team_line_tower_wars.gd:1142-1169 _sell: sell a tower, or cancel its construction / upgrade. The game.fx lines are left out.</summary>
        public static void Sell(TltwMatch m, TltwSlot s, int key)
        {
            if (!m.Towers.Has(key))
                return;
            TltwTower tw = m.Towers[key];
            m.AuraDirty = true;
            if (IsBusy(tw))
            {
                // WC3 cancel: whoever paid for the construction / upgrade gets it all back.
                if ((tw.Ps ?? tw.Os) != s.L)
                    return;
                s.Gold += tw.Pay;
                if (tw.Busy == 2)
                {
                    tw.To = tw.Lvl;
                    tw.Pay = 0;
                    FinishWork(m, tw);
                    return;
                }
                Despawn(m, tw.Eid);
                m.Towers.Remove(key);
                m.Grid[tw.L][tw.Ci] = 0;
                m.Dist[tw.L] = TltwGrid.Flow(m.Grid[tw.L]);
                return;
            }
            if (tw.Os != s.L)
                return;
            s.Gold += Math.Floor(tw.Spent * TltwTables.SellBack);
            Despawn(m, tw.Eid);
            m.Towers.Remove(key);
            m.Grid[tw.L][tw.Ci] = 0;
            m.Dist[tw.L] = TltwGrid.Flow(m.Grid[tw.L]);
        }
    }
}