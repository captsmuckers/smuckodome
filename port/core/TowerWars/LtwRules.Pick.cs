using System;
using System.Collections.Generic;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd:761-766 _lane_of_pid (the server half): pid's yard, or -1.</summary>
        public static int LaneOfPid(LtwMatch m, long pid)
        {
            foreach (var l in m.Lanes)
            {
                if (l.Pid == pid)
                    return l.I;
            }
            return -1;
        }

        /// <summary>line_tower_wars.gd:535-546 _bot_race: a bot's pick, leaning toward races nobody has yet (global random: m.Rand).</summary>
        public static int BotRace(LtwMatch m)
        {
            var n = new int[Races.N];
            foreach (var l in m.Lanes)
            {
                if (l.Race >= 0)
                    n[l.Race] += 1;
            }
            int lo = n[0];
            for (int r = 1; r < Races.N; r++)
                lo = Math.Min(lo, n[r]);
            var opts = new List<int>();
            for (int r = 0; r < Races.N; r++)
            {
                if (n[r] == lo)
                    opts.Add(r);
            }
            // randf() is drawn first, then one randi() (the ternary only evaluates one side, as in GDScript).
            return m.Rand.Randf() < 0.7 ? opts[(int)(m.Rand.Randi() % (uint)opts.Count)] : (int)(m.Rand.Randi() % (uint)Races.N);
        }

        /// <summary>line_tower_wars.gd:552-563 _srv_pick: pid picks race r (Races.Random = RANDOM). "" = picked, else why not.</summary>
        public static string SrvPick(LtwMatch m, long pid, int r)
        {
            int li = LaneOfPid(m, pid);
            if (li < 0 || !m.Picking)
                return "no pick";
            var l = m.Lanes[li];
            if (l.Race >= 0)
                return "already picked";
            if (r < 0 || r > Races.Random)
                return "?";
            l.Rnd = r == Races.Random;
            l.Race = l.Rnd ? (int)(m.Rand.Randi() % (uint)Races.N) : r;
            return "";
        }

        /// <summary>line_tower_wars.gd:566-580 _pick_tick: bots pick a few seconds in; the pick ends when time's up or every human has picked.</summary>
        public static void PickTick(LtwMatch m, double dt)
        {
            m.PickT -= dt;
            bool waiting = false;
            foreach (var l in m.Lanes)
            {
                if (l.Race >= 0)
                    continue;
                if (l.Bot || m.IsBot(l.Pid))
                {
                    if (l.PickAt == null)
                        l.PickAt = m.Rand.RandfRange(1.0, 4.0);
                    if (Races.PickT - m.PickT >= l.PickAt.Value)
                        l.Race = BotRace(m);   // _forced_race(L.i, x) returns x (no env / cmdline override here)
                }
                else
                {
                    waiting = true;
                }
            }
            if (m.PickT <= 0.0 || !waiting)
                EndPick(m);
        }

        /// <summary>line_tower_wars.gd:583-592 _end_pick: whoever hasn't picked gets a random race. The print line is left out.</summary>
        public static void EndPick(LtwMatch m)
        {
            foreach (var l in m.Lanes)
            {
                if (l.Race < 0)
                {
                    l.Race = (int)(m.Rand.Randi() % (uint)Races.N);
                    l.Rnd = true;
                }
            }
            m.Picking = false;
        }
    }
}