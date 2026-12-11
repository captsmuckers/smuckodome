using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class TltwRules
    {
        /// <summary>team_line_tower_wars.gd:802-806 _slot_of: pid's slot, or null.</summary>
        public static TltwSlot? SlotOfPid(TltwMatch m, long pid)
        {
            foreach (var s in m.Slots)
            {
                if (s != null && s.Pid == pid)
                    return s;
            }
            return null;
        }

        /// <summary>team_line_tower_wars.gd:1175-1176 _queue.</summary>
        public static void Queue(TltwMatch m, int L, int k, int st, long from, double hpm = 1.0)
        {
            m.LaneQ[L].Add(new TltwQueued(k, st, from, hpm));
        }

        /// <summary>team_line_tower_wars.gd:1179-1209 _spawn_creep (global random: m.Rand).</summary>
        public static void SpawnCreep(TltwMatch m, int L, int k, int st, long from, double hpm)
        {
            var u = TltwTables.Creeps[k];
            int[] d = m.Dist[L];
            var cols = new List<int>();
            for (int i = 0; i < TltwGrid.Cols; i++)   // GDScript reuses "c" here; C# needs two names
            {
                if (d[i] >= 0)
                    cols.Add(i);
            }
            if (cols.Count == 0)
                return;
            int c = cols[(int)(m.Rand.Randi() % (uint)cols.Count)];
            int id = m.NextId;
            m.NextId = m.NextId % 65000 + 1;
            double x = TltwGrid.LaneX(L) + (c - 3) * TltwGrid.Cell;
            double hp = u.Hp * hpm;
            var cr = new TltwCreep
            {
                Id = id, K = k, St = st, L = L, X = x, Z = TltwGrid.GridTop - 1.0, Y = 0.0, Hp = hp, Mx = hp, Spd = u.Spd,
                Air = u.Air, Boss = u.Boss || u.Heavy, Armor = u.Armor, Wc = c, Exit = false, Dir = new Vector2I(0, 1),
                From = from, Prog = 999, Wx = x, Wz = TltwGrid.GridTop - 1.0,
            };
            if (cr.Air)
            {
                cr.Y = 2.4;
                cr.Wc = -1;
                cr.Exit = true;
                cr.Wx = x + m.Rand.RandfRange(-1.0, 1.0);
                cr.Wz = TltwGrid.GridBot + 0.6;
            }
            else
            {
                var w = TltwGrid.CellXz(L, c);
                cr.Wx = w.X;
                cr.Wz = w.Y;
                cr.Prog = d[c];
            }
            m.Creeps[id] = cr;
            m.LaneN[L] += 1;
        }

        /// <summary>team_line_tower_wars.gd:1357-1360 _remove_creep.</summary>
        public static void RemoveCreep(TltwMatch m, TltwCreep cr, bool leak)
        {
            m.Creeps.Remove(cr.Id);
            m.LaneN[cr.L] = Math.Max(0, m.LaneN[cr.L] - 1);
            m.Dead.Add(cr.Id | ((leak ? 1 : 0) << 16));
        }

        /// <summary>team_line_tower_wars.gd:1363-1380 _hurt.</summary>
        public static void Hurt(TltwMatch m, TltwCreep cr, double dmg, long byPid, string dt = "")
        {
            if (!m.Creeps.Has(cr.Id))
                return;
            if (dt != "")
                dmg *= Races.Mult[dt].Get(TltwTables.Creeps[cr.K].Arm, 1.0);
            if (cr.AmpT > 0.0)
                dmg *= 1.0 + cr.Amp;   // painted (race specials: amp)
            cr.Hp -= dmg * (1.0 - cr.Armor);
            if (cr.Hp <= 0.0)
            {
                long bounty = TltwTables.Creeps[cr.K].Bounty;
                var s = SlotOfPid(m, byPid);
                if (s != null)
                {
                    s.Gold += bounty;
                    m.RaceKills[s.Race] = m.RaceKills.Get(s.Race, 0) + 1;
                }
                m.Kills[byPid] = m.Kills.Get(byPid, 0) + 1;
                m.TeamKills[cr.L / TltwGrid.MaxLanes] += 1;
                RemoveCreep(m, cr, false);
            }
        }

        /// <summary>team_line_tower_wars.gd:1384-1407 _on_hit: the race specials a hit leaves (chill, poison / burn, paint, stun). The Net.lab block is left out.</summary>
        public static void OnHit(TltwMatch m, TltwCreep cr, GdDict<string, object?> u, double mul, long who)
        {
            if (!m.Creeps.Has(cr.Id))
                return;
            double chill = TltwTables.Num(u.Get("chill", 0.0));
            if (chill > 0.0)
            {
                cr.SlowF = cr.SlowT > 0.0 ? Math.Max(cr.SlowF, chill) : chill;
                cr.SlowT = 1.6;
            }
            double dot = TltwTables.Num(u.Get("dot", 0.0));
            if (dot > 0.0)
            {
                double dps = dot * mul;   // (poison / burns ignore armour types)
                if (cr.DotT <= 0.0 || dps >= cr.Dot)
                {
                    cr.Dot = dps;
                    cr.DotBy = who;
                }
                cr.DotT = Races.DotT;
            }
            double amp = TltwTables.Num(u.Get("amp", 0.0));
            if (amp > 0.0)
            {
                cr.Amp = Math.Max(amp, cr.AmpT > 0.0 ? cr.Amp : 0.0);
                cr.AmpT = Races.AmpT;
            }
            double stun = TltwTables.Num(u.Get("stun", 0.0));
            if (stun > 0.0 && !TltwTables.Creeps[cr.K].Boss && cr.StunImm <= 0.0)
            {
                cr.StunT = Math.Max(cr.StunT, stun * (cr.Boss ? 0.5 : 1.0));
                cr.StunImm = cr.StunT + Races.StunImmune;
            }
        }
    }
}