using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class TltwRules
    {
        /// <summary>team_line_tower_wars.gd:1352-1354 _tw_pid: who gets a tower's bounty.</summary>
        public static long TwPid(TltwMatch m, TltwTower tw)
        {
            var o = tw.Os >= 0 && tw.Os < m.Slots.Length ? m.Slots[tw.Os] : null;
            return o != null ? o.Pid : 0;
        }

        /// <summary>team_line_tower_wars.gd:816-820 _owner_name.</summary>
        public static string OwnerName(TltwMatch m, int L)
        {
            var s = m.Slots[L];
            if (s == null)
                return "";
            return s.Bot ? "Bot " + s.Name : s.Name;
        }

        /// <summary>team_line_tower_wars.gd:1322-1348 _leak. game.sfx / game.fx are left out; game.announce -&gt; m.Said.</summary>
        public static void Leak(TltwMatch m, TltwCreep cr)
        {
            int L = cr.L;
            int t = L / TltwGrid.MaxLanes;
            var u = TltwTables.Creeps[cr.K];
            long cost = cr.St != 2 ? u.Lives : (u.Boss ? 3 : 1);   // neighborhood waves cost 1 (the president 3)
            m.Tlives[t] = Math.Max(0, m.Tlives[t] - cost);
            m.TeamLeaks[t] += 1;
            var s = m.Slots[L];
            if (s != null)
            {
                m.LeaksIn[s.Pid] = m.LeaksIn.Get(s.Pid, 0) + 1;
                if (s.Pid > 0)
                    m.SfxTo?.Invoke("ltw_leak", s.Pid);   // your yard's alarm (:1333)
                if (s.Bot)
                    s.LeakT = m.Clock;   // s.brain["leak_t"]
            }
            // WC3 LTW: a leak STEALS lives: the sending team's knocked-over flamingos stand back up (up to its
            // max). Neighborhood waves (st 2) steal for nobody.
            if (cr.St != 2 && cr.St != t)
            {
                long got = GdMath.ClampI(m.MaxLives[cr.St] - m.Tlives[cr.St], 0, cost);
                m.Tlives[cr.St] += got;
                m.Stolen[cr.St] += got;
            }
            RemoveCreep(m, cr, true);
            m.LeakAcc[t] += cost;
            if (m.Clock - m.LeakNote[t] > 3.0)
            {
                m.LeakNote[t] = m.Clock;
                m.Said.Add(GdFormat.F("%s: pests got into %s's back door! -%d light%s (%d left)", TltwTables.TeamNames[t], OwnerName(m, L),
                    m.LeakAcc[t], m.LeakAcc[t] == 1 ? "" : "s", m.Tlives[t]));
                m.LeakAcc[t] = 0;
            }
        }

        /// <summary>team_line_tower_wars.gd:1262-1319 _creeps_tick: the gates, then every pest's timers and walk.</summary>
        public static void CreepsTick(TltwMatch m, double dt)
        {
            for (int L = 0; L < m.LaneQ.Length; L++)   // the gates: the queued pests walk in
            {
                if (m.LaneQ[L].Count == 0)
                    continue;
                m.LaneQt[L] -= dt;
                if (m.LaneQt[L] <= 0.0 && m.LaneN[L] < TltwTables.LaneCap)
                {
                    m.LaneQt[L] = TltwTables.SpawnGap;
                    var e = m.LaneQ[L][0];
                    m.LaneQ[L].RemoveAt(0);   // pop_front
                    SpawnCreep(m, L, e.K, e.St, e.From, e.Hpm);
                }
            }
            var leaked = new List<int>();
            foreach (int id in m.Creeps.Keys())   // a copy: safe while _hurt erases
            {
                if (!m.Creeps.Has(id))   // creeps.get(id) == null
                    continue;
                var cr = m.Creeps[id];
                cr.AmpT -= dt;
                cr.StunImm -= dt;
                if (cr.DotT > 0.0)   // poison / burn (race specials)
                {
                    cr.DotT -= dt;
                    Hurt(m, cr, cr.Dot * dt, cr.DotBy);
                    if (!m.Creeps.Has(id))
                        continue;
                }
                if (cr.StunT > 0.0 && cr.B == null)   // stunned: stands still
                {
                    cr.StunT -= dt;
                    continue;
                }
                if (cr.B != null)   // mid-bounce: the arc carries it back down
                {
                    var b = cr.B;
                    b.T += dt;
                    double s = Math.Clamp(b.T / 0.6, 0.0, 1.0);
                    cr.X = b.Fx + (cr.Wx - b.Fx) * s;   // lerpf
                    cr.Z = b.Fz + (cr.Wz - b.Fz) * s;
                    cr.Y = 4.0 * 2.2 * s * (1.0 - s);
                    if (s >= 1.0)
                    {
                        cr.B = null;
                        cr.Y = 0.0;
                    }
                    continue;
                }
                double mul = 1.0;
                if (cr.SlowT > 0.0)
                {
                    cr.SlowT -= dt;
                    mul = 1.0 - cr.SlowF * (cr.Boss ? 0.5 : 1.0);
                }
                double step = cr.Spd * mul * dt;
                int guard = 0;
                while (step > 0.0 && guard < 4)
                {
                    guard += 1;
                    var to = new Vector2((float)(cr.Wx - cr.X), (float)(cr.Wz - cr.Z));   // GDScript Vector2 is float32
                    double dl = to.LengthGd();
                    if (dl > step)
                    {
                        cr.X += to.X / dl * step;
                        cr.Z += to.Y / dl * step;
                        step = 0.0;
                    }
                    else
                    {
                        cr.X = cr.Wx;
                        cr.Z = cr.Wz;
                        step -= dl;
                        if (cr.Air || !TltwGrid.NextWp(cr, m.Dist[cr.L], m.Rand))
                        {
                            leaked.Add(id);
                            break;
                        }
                    }
                }
            }
            foreach (int id in leaked)
                Leak(m, m.Creeps[id]);
        }
    }
}