using System;
using System.Collections.Generic;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd:1938-1954 _sim: one server step of the match (the bots through m.BotsTick).</summary>
        public static void Sim(LtwMatch m, double dt)
        {
            if (m.Winner >= 0)
                return;
            m.Clock += dt;
            if (m.TimeLeft > 0.0)   // (a forced end counting down; there's no match clock)
                m.TimeLeft = Math.Max(0.0, m.TimeLeft - dt);
            if (!m.Quiet)
                m.BotsTick?.Invoke(dt);
            IncomeTick(m, dt);
            StockTick(m, dt);
            ResearchTick(m, dt);
            WorkTick(m, dt);
            if (!m.Quiet)
                RushTick(m, dt);
            QueueTick(m, dt);
            CreepsTick(m, dt);
            TowersTick(m, dt);
        }

        /// <summary>line_tower_wars.gd:1957-1976 _check_end: is there a winner?</summary>
        public static void CheckEnd(LtwMatch m)
        {
            if (m.Winner >= 0 || m.Quiet)
                return;
            List<int> alive = AliveLanes(m);
            if (alive.Count <= 1)
            {
                m.Winner = alive.Count == 1 ? alive[0] : LastOut(m);
                m.OverWhy = "last alley standing";
                return;
            }
            if (m.HadHumans && !m.Autopilot)
            {
                bool humanAlive = false;
                foreach (LtwLane l in m.Lanes)
                    if (!l.Bot && l.Alive)
                        humanAlive = true;
                if (!humanAlive)
                {
                    m.Winner = BestOf(m, alive);
                    m.OverWhy = "every human alley is overrun; the bots split the block";
                    return;
                }
            }
            if (m.TimeLeft == 0.0)
            {
                m.Winner = BestOf(m, alive);
                m.OverWhy = "time's up: most lives left";
            }
        }

        /// <summary>line_tower_wars.gd:1980-1985 _last_out: everyone left went out on the same tick: who held out longest.</summary>
        public static int LastOut(LtwMatch m)
        {
            int best = -1;
            foreach (LtwLane l in m.Lanes)
                if (best < 0 || l.OutAt > m.Lanes[best].OutAt || (l.OutAt == m.Lanes[best].OutAt && l.Inc > m.Lanes[best].Inc))
                    best = l.I;
            return Math.Max(best, 0);
        }

        /// <summary>line_tower_wars.gd:1988-1995 _best_of: the most lives, then the best income.</summary>
        public static int BestOf(LtwMatch m, List<int> ids)
        {
            int best = ids[0];
            foreach (int i in ids)
            {
                LtwLane a = m.Lanes[i];
                LtwLane b = m.Lanes[best];
                if (a.Lives > b.Lives || (a.Lives == b.Lives && a.Inc > b.Inc))
                    best = i;
            }
            return best;
        }
    }
}