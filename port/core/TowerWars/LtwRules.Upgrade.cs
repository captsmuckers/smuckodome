using System;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd:985-1010 upgrade: levels 1-3, then (researched) branch b as level 4.
        /// "" = started, else why not. The game.fx line is left out.</summary>
        public static string Upgrade(LtwMatch m, int i, int c, int b)
        {
            var l = m.Lanes[i];
            if (!l.Towers.Has(c))
                return "nothing here";
            var tw = l.Towers[c];
            if ((tw.Bt ?? 0.0) > 0.0)
                return l.Busy[c] == 1 ? "still building" : "already upgrading";
            if (tw.L >= 4)
                return "already maxed";
            long cost;
            if (tw.L == 3)
            {
                if (l.Res[tw.K] != 2)
                    return "research it first";
                cost = (long)LtwTables.Branch[tw.K][Math.Clamp(b, 0, 1)]["cost"]!;
            }
            else
                cost = ((long[])LtwTables.Towers[tw.K]["cost"]!)[tw.L];   // index = the CURRENT level: level 1 -> price of level 2
            if (l.Gold < cost)
                return GdFormat.F("not enough gold ($%d)", cost);
            l.Gold -= cost;
            l.Worth += cost;
            int to = tw.L < 3 ? tw.L + 1 : 4 + Math.Clamp(b, 0, 1);
            StartWork(m, l, c, LtwTables.UpT[Math.Min(to, 4)], to, cost);
            GridChanged(m, i, false);   // (the scaffold goes up, or the instant upgrade shows)
            return "";
        }

        /// <summary>line_tower_wars.gd:1014-1029 research: pay now for gadget k's level-4 branches.</summary>
        public static string Research(LtwMatch m, int i, int k)
        {
            var l = m.Lanes[i];
            if (k < 1 || k >= LtwTables.Towers.Count || RaceOfKind(k) != l.Race)
                return "?";
            if (l.Res[k] == 2)
                return "already researched";
            if (l.Res[k] == 1)
                return "already researching";
            long cost = LtwTables.ResearchCost[k];
            if (l.Gold < cost)
                return GdFormat.F("not enough gold ($%d)", cost);
            l.Gold -= cost;
            l.Worth += cost;
            l.Res[k] = 1;
            l.ResT[k] = LtwTables.ResearchT;
            return "";
        }

        /// <summary>line_tower_wars.gd:1032-1039 _research_tick.</summary>
        public static void ResearchTick(LtwMatch m, double dt)
        {
            foreach (var l in m.Lanes)
            {
                for (int k = 1; k < LtwTables.Towers.Count; k++)
                {
                    if (l.Res[k] == 1)
                    {
                        l.ResT[k] -= dt;
                        if (l.ResT[k] <= 0.0)
                        {
                            l.Res[k] = 2;
                            m.Tells.Add((l.Pid, GdFormat.F("%s research done", (string)LtwTables.Towers[k]["name"]!)));
                        }
                    }
                }
            }
        }
    }
}