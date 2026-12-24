using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd:1309-1314 _alive_lanes: the indexes of the yards still in.</summary>
        public static List<int> AliveLanes(LtwMatch m)
        {
            var out_ = new List<int>();
            foreach (LtwLane l in m.Lanes)
                if (l.Alive)
                    out_.Add(l.I);
            return out_;
        }

        /// <summary>line_tower_wars.gd:1296-1306 _catch_up: WC3 catch-up gold for yard `victim` when `old` is knocked out.</summary>
        public static void CatchUp(LtwMatch m, int victim, LtwLane old)
        {
            if (victim < 0 || !m.Lanes[victim].Alive)
                return;
            foreach (LtwLane a in m.Lanes)
            {
                if (a.Alive && a.I != victim && TargetOf(m, a.I) == victim)
                {
                    double bonus = Math.Max(0.0, a.Inc - old.Inc);
                    if (bonus > 0.0)
                    {
                        LtwLane v = m.Lanes[victim];
                        v.Gold += bonus;
                        v.Catchup += bonus;
                        m.Tells.Add((v.Pid, GdFormat.F("+$%d catch-up gold", (long)bonus)));
                    }
                    return;
                }
            }
        }

        /// <summary>line_tower_wars.gd:1277-1291 _knock_out: yard l is overrun. The game.fx line is left out;
        /// game.announce(text, true) -> m.Said.Add(text).</summary>
        public static void KnockOut(LtwMatch m, LtwLane l)
        {
            int victim = TargetOf(m, l.I);
            l.Alive = false;
            m.OutOrder.Add(l.I);
            CatchUp(m, victim, l);
            foreach (int id in m.Creeps.Keys())
                if (m.Creeps[id].Lane == l.I)
                    m.Creeps.Remove(id);
            l.Count = 0;
            l.Queue.Clear();
            l.Rq.Clear();
            l.OutAt = m.Clock;
            List<int> left = AliveLanes(m);
            m.Said.Add(GdFormat.F("%s's alley is OVERRUN! %d alley%s left", l.Name, left.Count, left.Count == 1 ? "" : "s"));
        }
    }
}