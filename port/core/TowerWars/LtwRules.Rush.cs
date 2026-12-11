using System;
using System.Collections.Generic;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd:1534-1541 _income_tick: every INCOME_T seconds each yard still in gets its income.</summary>
        public static void IncomeTick(LtwMatch m, double dt)
        {
            m.IncomeT -= dt;
            if (m.IncomeT > 0.0)
                return;
            m.IncomeT = LtwTables.IncomeT;
            foreach (var l in m.Lanes)
            {
                if (l.Alive)
                    l.Gold += LtwTables.BaseIncome + l.Inc + l.Tgold;   // (+ sunflowers, snack bars: race economy gadgets)
            }
        }

        /// <summary>line_tower_wars.gd:1544-1576 _rush_tick: rush hour (from RUSH_AT): the neighbourhood's waves at every yard. game.announce -&gt; m.Said.</summary>
        public static void RushTick(LtwMatch m, double dt)
        {
            if (m.Clock < LtwTables.RushAt)
                return;
            if (m.RushN == 0)
            {
                m.RushN = 1;
                m.RushT = 3.0;
                m.Said.Add("RUSH HOUR! The whole neighborhood is sending pests at everyone");
            }
            m.RushT -= dt;
            if (m.RushT > 0.0)
                return;
            m.RushT = LtwTables.RushT;
            foreach (var l in m.Lanes)
            {
                if (!l.Alive)
                    continue;
                // A gentler ramp than before (2 + n mowers, n/2 trucks): rush hour ends matches, it shouldn't wipe
                // every yard on the same tick.
                // From the 4th wave (~14:00) the neighbourhood sends tier-II pests (riding mowers, garbage trucks,
                // cargo drones), so late defences that hold tier I still get tested.
                // One more of them each wave from the 4th, so it ramps instead of hitting everyone like a wall.
                int big = Math.Max(0, m.RushN - 3);
                for (int k = 0; k < 2 + m.RushN / 2; k++)
                    l.Rq.Add((LtwTables.CMower + (k < big ? LtwTables.TierN : 0), -1));
                for (int k = 0; k < m.RushN / 3; k++)
                    l.Rq.Add((LtwTables.CTruck + (k < big / 3 ? LtwTables.TierN : 0), -1));
                if (m.RushN >= 4)
                {
                    for (int k = 0; k < m.RushN / 2; k++)
                        l.Rq.Add((LtwTables.CDrone + (k < big / 2 ? LtwTables.TierN : 0), -1));
                }
                // No clock to end it (owner, 2026-12-03): from the 22nd wave (20:00, OVERTIME_AT) tier-III pests every
                // other wave, one more each time (with the HP doubling, the escalation that replaces the 20-minute end).
                if (m.RushN >= 22 && m.RushN % 2 == 0)
                {
                    int[] tri = { LtwTables.CGnome, LtwTables.CRaccoon, LtwTables.CDrone };
                    for (int k = 0; k < (m.RushN - 20) / 2; k++)
                        l.Rq.Add((tri[k % 3] + 2 * LtwTables.TierN, -1));
                }
            }
            m.RushN += 1;
        }
    }
}