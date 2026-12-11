using System;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd:909-929 build: yard i builds gadget `kind` on cell c ("" = done, else why not).
        /// The GDScript's game.fx line is left out (Core has no effects).</summary>
        public static string Build(LtwMatch m, int i, int c, int kind)
        {
            var l = m.Lanes[i];
            if (!l.Alive)
                return "you're out";
            if (m.Picking || kind < 1 || kind >= LtwTables.Towers.Count || RaceOfKind(kind) != l.Race)
                return "not one of your race's gadgets";
            long cost = ((long[])LtwTables.Towers[kind]["cost"]!)[0];
            if (l.Gold < cost)
                return GdFormat.F("not enough gold ($%d)", cost);
            string why = BuildProblem(m, i, c);
            if (why != "")
                return why;
            l.Gold -= cost;
            l.Kinds[c] = (byte)kind;
            l.Lvls[c] = 1;
            l.Towers[c] = new LtwTower { K = kind, L = 1, Cd = 0.3, Spent = cost, Bt = 0.0, To = 1, Pay = 0 };
            l.Worth += cost;
            StartWork(m, l, c, LtwTables.BuildT, 1, cost);
            GridChanged(m, i);
            return "";
        }

        /// <summary>line_tower_wars.gd:933-942 _start_work: start a construction / upgrade (to = the level byte it ends at,
        /// pay = what a cancel gives back).</summary>
        public static void StartWork(LtwMatch m, LtwLane l, int c, double t, int to, long pay)
        {
            var tw = l.Towers[c];
            tw.To = to;
            tw.Pay = pay;
            tw.Bt = m.BuildNow ? 0.0 : t;
            tw.Btt = tw.Bt.Value;
            if (tw.Bt <= 0.0)
                FinishWork(m, l, c, false);   // (sync false: the caller does the GridChanged itself)
            else
                l.Busy[c] = (byte)(tw.L == 1 && to == 1 ? 1 : 2);
        }

        /// <summary>line_tower_wars.gd:946-963 _finish_work: the gadget takes its new level.</summary>
        public static void FinishWork(LtwMatch m, LtwLane l, int c, bool sync = true)
        {
            var tw = l.Towers[c];
            tw.Bt = 0.0;
            l.Busy[c] = 0;
            int to = tw.To;
            if (to >= 4)
            {
                tw.B = to - 4;
                tw.L = 4;
            }
            else
                tw.L = to;
            if (to > 1)
                tw.Spent += tw.Pay;
            tw.Pay = 0;
            l.Lvls[c] = (byte)to;
            tw.Cd = Math.Min(tw.Cd, 0.2);
            if (sync)
                GridChanged(m, l.I, false);
        }

        /// <summary>line_tower_wars.gd:967-976 _work_tick: count down construction and upgrades.</summary>
        public static void WorkTick(LtwMatch m, double dt)
        {
            foreach (var l in m.Lanes)
            {
                if (!l.Alive)
                    continue;
                foreach (var kv in l.Towers)
                {
                    var tw = kv.Value;
                    if ((tw.Bt ?? 0.0) > 0.0)
                    {
                        tw.Bt = (tw.Bt ?? 0.0) - dt;
                        if ((tw.Bt ?? 0.0) <= 0.0)
                            FinishWork(m, l, kv.Key);
                    }
                }
            }
        }
    }
}
