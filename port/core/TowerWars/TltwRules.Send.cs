using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class TltwRules
    {
        /// <summary>team_line_tower_wars.gd:1593-1594 _unlock_at.</summary>
        public static double UnlockAt(TltwMatch m, int k)
        {
            return TltwTables.Creeps[k].At / m.Pace;
        }

        /// <summary>team_line_tower_wars.gd:1598-1626 _send: slot s (from yard L) sends kind k across the street. The game.fx line is left out.</summary>
        public static string Send(TltwMatch m, TltwSlot s, int L, int k)
        {
            var u = TltwTables.Creeps[k];
            if (m.Clock < UnlockAt(m, k))
                return GdFormat.F("unlocks at %d:%02d", (long)UnlockAt(m, k) / 60, (long)UnlockAt(m, k) % 60);
            StockInit(s);
            if (s.Stock![k] <= 0)
                return GdFormat.F("out of stock (next in %ds)", (long)Math.Ceiling((u.Rs - s.StT![k]) / m.Pace));
            if (s.Gold < u.Cost)
                return GdFormat.F("need $%d", u.Cost);
            int t = L / TltwGrid.MaxLanes;
            int target = (1 - t) * TltwGrid.MaxLanes + L % TltwGrid.MaxLanes;
            if (m.Slots[target] == null)
                return "nobody lives there";
            s.Gold -= u.Cost;
            s.Stock![k] -= 1;
            s.Inc += u.Inc;
            m.SentGold[s.Pid] = m.SentGold.Get(s.Pid, 0) + u.Cost;
            for (long n = 0; n < u.N; n++)
                Queue(m, target, k, t, s.Pid, HpMul(m));
            string who = s.Bot ? "Bot " + s.Name : s.Name;
            string line = GdFormat.F("%s sent %d %s -> %s", who, u.N, u.Name, OwnerName(m, target));
            m.Feed.Insert(0, (t, line));
            if (m.Feed.Count > 4)
                m.Feed.RemoveRange(4, m.Feed.Count - 4);
            m.LaneLog[target].Insert(0, GdFormat.F("%s: %d %s", who, u.N, u.Name));
            if (m.LaneLog[target].Count > 3)
                m.LaneLog[target].RemoveRange(3, m.LaneLog[target].Count - 3);
            return "";
        }

        /// <summary>team_line_tower_wars.gd:1630-1637 _stock_init.</summary>
        public static void StockInit(TltwSlot s)
        {
            if (s.Stock != null)
                return;
            var stock = new List<long>();
            var stT = new List<double>();
            foreach (var u in TltwTables.Creeps)
            {
                stock.Add(u.Stock);
                stT.Add(0.0);
            }
            s.Stock = stock;
            s.StT = stT;
        }

        /// <summary>team_line_tower_wars.gd:1640-1652 _stock_tick.</summary>
        public static void StockTick(TltwMatch m, double dt)
        {
            foreach (var s in m.Slots)
            {
                if (s == null)
                    continue;
                StockInit(s);
                for (int k = 0; k < TltwTables.Creeps.Length; k++)
                {
                    if (s.Stock![k] >= TltwTables.Creeps[k].Stock || m.Clock < UnlockAt(m, k))
                    {
                        s.StT![k] = 0.0;
                        continue;
                    }
                    s.StT![k] += dt * m.Pace;
                    if (s.StT![k] >= TltwTables.Creeps[k].Rs)
                    {
                        s.StT![k] = 0.0;
                        s.Stock![k] += 1;
                    }
                }
            }
        }

        /// <summary>team_line_tower_wars.gd:1657-1658 _hp_mul.</summary>
        public static double HpMul(TltwMatch m)
        {
            return HpMulAt(m.Clock * m.Pace);
        }

        /// <summary>team_line_tower_wars.gd:1661-1666 _hp_mul_at.</summary>
        public static double HpMulAt(double t)
        {
            double over = Math.Clamp(t - TltwTables.PartyAt, 0.0, TltwTables.OvertimeAt - TltwTables.PartyAt);
            double mm = 1.0 + 0.08 * over / 60.0;
            if (t > TltwTables.OvertimeAt)
                mm *= Math.Pow(1.15, (t - TltwTables.OvertimeAt) / 60.0);
            return mm;
        }
    }
}