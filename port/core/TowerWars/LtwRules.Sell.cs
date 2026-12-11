using System;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd:1042-1069 sell: sell a gadget, or cancel its construction / upgrade.
        /// The game.fx lines are left out.</summary>
        public static void Sell(LtwMatch m, int i, int c)
        {
            var l = m.Lanes[i];
            if (!l.Towers.Has(c))
                return;
            var tw = l.Towers[c];
            if ((tw.Bt ?? 0.0) > 0.0)
            {
                // WC3 cancel: construction or an upgrade in progress gives its whole price back.
                l.Gold += tw.Pay;
                l.Worth -= tw.Pay;
                if (l.Busy[c] == 2)
                {
                    tw.Bt = 0.0;
                    tw.Pay = 0;
                    l.Busy[c] = 0;
                    GridChanged(m, i, false);
                    return;
                }
                l.Busy[c] = 0;
                l.Towers.Remove(c);
                l.Kinds[c] = 0;
                l.Lvls[c] = 0;
                GridChanged(m, i);
                return;
            }
            l.Gold += Math.Floor(tw.Spent * LtwTables.SellBack);
            l.Worth -= tw.Spent;
            l.Towers.Remove(c);
            l.Kinds[c] = 0;
            l.Lvls[c] = 0;
            GridChanged(m, i);
        }

        /// <summary>line_tower_wars.gd:1090-1096 _lvl_bytes: the level bytes as sent: level | busy &lt;&lt; 4.</summary>
        public static byte[] LvlBytes(LtwLane l)
        {
            var lb = (byte[])l.Lvls.Clone();   // a copy: l.Lvls itself never changes
            for (int c = 0; c < lb.Length; c++)
                if (l.Busy[c] != 0)
                    lb[c] = (byte)(lb[c] | (l.Busy[c] << 4));
            return lb;
        }
    }
}
