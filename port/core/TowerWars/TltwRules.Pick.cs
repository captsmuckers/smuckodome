using System;
using System.Collections.Generic;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class TltwRules
    {
        /// <summary>team_line_tower_wars.gd:648-658 _bot_race: a bot's pick, leaning toward races its team (t; -1 = both)
        /// doesn't have yet (global random: m.Rand).</summary>
        public static int BotRace(TltwMatch m, int t = -1)
        {
            var n = new int[Races.N];
            foreach (var x in m.Slots)
            {
                if (x != null && x.Race >= 0 && (t < 0 || x.L / TltwGrid.MaxLanes == t))
                    n[x.Race] += 1;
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
            // randf() first, then one randi() (the ternary only evaluates one side).
            return m.Rand.Randf() < 0.7 ? opts[(int)(m.Rand.Randi() % (uint)opts.Count)] : (int)(m.Rand.Randi() % (uint)Races.N);
        }

        /// <summary>team_line_tower_wars.gd:666-676 _srv_pick: pid picks race r (Races.Random = RANDOM). "" = picked, else why not.</summary>
        public static string SrvPick(TltwMatch m, long pid, int r)
        {
            var s = SlotOfPid(m, pid);
            if (s == null || !m.Picking)
                return "no pick";
            if (s.Race >= 0)
                return "already picked";
            if (r < 0 || r > Races.Random)
                return "?";
            s.Rnd = r == Races.Random;
            s.Race = s.Rnd ? (int)(m.Rand.Randi() % (uint)Races.N) : r;
            return "";
        }

        /// <summary>team_line_tower_wars.gd:679-693 _pick_tick: bots pick a few seconds in (leaning to what their team lacks);
        /// the pick ends when time's up or every human has picked.</summary>
        public static void PickTick(TltwMatch m, double dt)
        {
            m.PickT -= dt;
            bool waiting = false;
            foreach (var s in m.Slots)
            {
                if (s == null || s.Race >= 0)
                    continue;
                if (s.Bot || m.IsBot(s.Pid))
                {
                    if (s.PickAt == null)
                        s.PickAt = m.Rand.RandfRange(1.0, 4.0);
                    if (Races.PickT - m.PickT >= s.PickAt.Value)
                        s.Race = BotRace(m, s.L / TltwGrid.MaxLanes);   // _forced_race(L, x) returns x (no env / cmdline override here)
                }
                else
                {
                    waiting = true;
                }
            }
            if (m.PickT <= 0.0 || !waiting)
                EndPick(m);
        }

        /// <summary>team_line_tower_wars.gd:696-705 _end_pick: whoever hasn't picked gets a random race. The print line is left out.</summary>
        public static void EndPick(TltwMatch m)
        {
            foreach (var s in m.Slots)
            {
                if (s == null)
                    continue;
                if (s.Race < 0)
                {
                    s.Race = (int)(m.Rand.Randi() % (uint)Races.N);
                    s.Rnd = true;
                }
            }
            m.Picking = false;
        }

        /// <summary>team_line_tower_wars.gd:709-712 _race_shown: -1 = not picked yet, Races.Random = a RANDOM pick (hidden
        /// until the pick ends).</summary>
        public static int RaceShown(TltwMatch m, TltwSlot s)
        {
            if (s.Race < 0)
                return -1;
            return m.Picking && s.Rnd ? Races.Random : s.Race;
        }
    }
}
