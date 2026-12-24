using System;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd:1317-1328 _hurt: damage pest id; a kill pays yard by_lane.</summary>
        public static void Hurt(LtwMatch m, int id, double dmg, int byLane)
        {
            LtwPest d = m.Creeps[id];
            if (d.AmpT > 0.0)
                dmg *= 1.0 + d.Amp;   // painted (race specials: amp)
            d.Hp -= dmg;
            if (d.Hp <= 0.0)
            {
                m.Creeps.Remove(id);
                LtwLane l = m.Lanes[byLane];
                l.Count -= 1;
                l.Gold += LtwTables.Creeps[d.K].Bounty;
                m.Kills[l.Pid] = m.Kills.Get(l.Pid, 0) + 1;
                m.RaceKills[l.Race] = m.RaceKills.Get(l.Race, 0) + 1;
            }
        }

        /// <summary>line_tower_wars.gd:1250-1274 _leak: pest id got into the house. The game.fx line is left out;
        /// game.announce(text) -> m.Said.Add(text).</summary>
        public static void Leak(LtwMatch m, int id)
        {
            LtwPest d = m.Creeps[id];
            m.Creeps.Remove(id);
            LtwLane l = m.Lanes[d.Lane];
            l.Count -= 1;
            LtwCreepKind cd = LtwTables.Creeps[d.K];
            if (!l.Alive)
                return;
            long n = cd.Lives;
            l.Lives = Math.Max(0, l.Lives - n);
            l.LostAt = m.Clock;
            m.LivesLost[l.Pid] = m.LivesLost.Get(l.Pid, 0) + n;
            if (d.From >= 0)
            {
                LtwLane s = m.Lanes[d.From];
                m.LeaksCaused[s.Pid] = m.LeaksCaused.Get(s.Pid, 0) + n;
                // WC3 LTW: a leak STEALS the lives: the sender gets them (rush-hour pests steal for nobody).
                if (s.Alive && d.From != d.Lane)
                {
                    long got = Math.Clamp(LtwTables.MaxLives - s.Lives, 0, n);
                    s.Lives += got;
                    s.Stolen += got;
                }
            }
            if (cd.Boss)
                m.Said.Add(GdFormat.F("The %s got into %s's back door! (-%d lives)", cd.Name, l.Name, n));
            if (l.Lives <= 0)
                KnockOut(m, l);
        }
    }
}
