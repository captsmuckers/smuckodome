using System;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd:1101-1106 target_of: the next yard still alive after yard i (wrapping), or -1.</summary>
        public static int TargetOf(LtwMatch m, int i)
        {
            for (int s = 1; s < m.NLanes; s++)
            {
                int j = (i + s) % m.NLanes;
                if (m.Lanes[j].Alive)
                    return j;
            }
            return -1;
        }

        /// <summary>line_tower_wars.gd:1109-1110 unlocked.</summary>
        public static bool Unlocked(LtwMatch m, int k)
        {
            return m.Clock >= LtwTables.Creeps[k].Unlock;
        }

        /// <summary>line_tower_wars.gd:1113-1137 send: yard i sends pest kind k at its target. "" = sent, else why not
        /// (player-visible text, exactly as the GDScript formats it).</summary>
        public static string Send(LtwMatch m, int i, int k)
        {
            LtwLane l = m.Lanes[i];
            if (!l.Alive)
                return "you're out";
            var cd = LtwTables.Creeps[k];
            if (!Unlocked(m, k))
                return GdFormat.F("unlocks at %d:%02d", (long)cd.Unlock / 60, (long)cd.Unlock % 60);
            if (l.Stock[k] <= 0)
                return GdFormat.F("out of stock (next in %ds)", (long)Math.Ceiling(cd.Rs - l.StT[k]));
            if (l.Gold < cd.Cost)
                return GdFormat.F("not enough gold ($%d)", cd.Cost);
            int t = TargetOf(m, i);
            if (t < 0)
                return "nobody left to send to";
            if (m.Lanes[t].Queue.Count >= LtwTables.MaxQueue)
                return GdFormat.F("%s's gate is jammed, wait a moment", m.Lanes[t].Name);
            l.Gold -= cd.Cost;
            l.Stock[k] -= 1;
            l.Inc += cd.Inc;
            m.SentGold[l.Pid] = m.SentGold.Get(l.Pid, 0) + cd.Cost;
            m.TierSent[k / LtwTables.TierN] += 1;
            m.Lanes[t].Threat += cd.Cost;
            for (long n = 0; n < cd.N; n++)
                m.Lanes[t].Queue.Add((k, i));
            return "";
        }

        /// <summary>line_tower_wars.gd:1141-1150 _stock_tick: WC3 send stock refills one at a time once unlocked.</summary>
        public static void StockTick(LtwMatch m, double dt)
        {
            foreach (LtwLane l in m.Lanes)
            {
                for (int k = 0; k < LtwTables.Creeps.Length; k++)
                {
                    if (l.Stock[k] >= LtwTables.Creeps[k].Stock || !Unlocked(m, k))
                    {
                        l.StT[k] = 0.0;
                        continue;
                    }
                    l.StT[k] += dt;
                    if (l.StT[k] >= LtwTables.Creeps[k].Rs)
                    {
                        l.StT[k] = 0.0;
                        l.Stock[k] += 1;
                    }
                }
            }
        }
    }
}