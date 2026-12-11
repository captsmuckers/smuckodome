using System;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class TltwRules
    {
        /// <summary>
        /// team_line_tower_wars.gd:2136-2200 _server_tick without the engine: one server step. Left to Unity, in this
        /// order around it: _lab_tick (labs), _slots_tick (bot bodies spawn / a human leaving hands the yard to a bot;
        /// before this step), the --tltw-at teleport, _interact_tick (slaps: Unity sets m.InteractTick, called in its place
        /// here), and the net sends (_send_creeps, _client_state / _send_state,
        /// _state_sounds). game.announce goes to m.Said; the banner stays in m.Banner / m.BannerT.
        /// </summary>
        public static void Step(TltwMatch m, double dt)
        {
            m.Clock += dt;
            if (m.Winner < 0 && m.TimeLeft > 0.0)   // (a forced end counting down; there's no match clock)
                m.TimeLeft = Math.Max(0.0, m.TimeLeft - dt);
            if (m.Picking)
            {
                PickTick(m, dt);
                m.Clock -= dt;   // (the clock waits for the pick)
                return;
            }
            if (!m.Party && m.Clock >= TltwTables.PartyAt / m.Pace)
            {
                m.Party = true;
                m.WaveT = Math.Min(m.WaveT, 3.0);
                m.Banner = "BLOCK PARTY! Waves every 25 s, pests get tougher every minute, income x1.5";
                m.BannerT = 6.0;
                m.Said.Add(m.Banner);
            }
            if (!m.Quiet)
            {
                m.BotsTick?.Invoke(dt);
                WavesTick(m, dt);
            }
            m.InteractTick?.Invoke(dt);   // _interact_tick(dt): Unity (bodies slapping pests)
            IncomeTick(m, dt);
            StockTick(m, dt);
            ResearchTick(m, dt);
            WorkTick(m, dt);
            CreepsTick(m, dt);
            TowersTick(m, dt);
            m.PeakCreeps = Math.Max(m.PeakCreeps, m.Creeps.Count);
            m.BannerT -= dt;
            if (m.Winner < 0 && (m.Tlives[0] <= 0 || m.Tlives[1] <= 0))
            {
                if (m.Tlives[0] <= 0 && m.Tlives[1] <= 0)
                    m.Winner = Tiebreak(m);   // both out on the same tick
                else
                    m.Winner = m.Tlives[1] <= 0 ? 0 : 1;
                if (m.Winner >= 0)
                    m.Said.Add(GdFormat.F("%s is out of flamingos! %s WINS", TltwTables.TeamNames[1 - m.Winner], TltwTables.TeamNames[m.Winner]));
                else
                    m.Winner = 2;   // a true draw
            }
        }

        /// <summary>team_line_tower_wars.gd:2203-2206 is_over (outside labs).</summary>
        public static bool IsOver(TltwMatch m)
        {
            return m.Winner >= 0 || m.TimeLeft == 0.0;   // (time_left only reaches 0 on a forced end)
        }

        /// <summary>team_line_tower_wars.gd:3953-3958 _final_winner: the winning team, -1 = a draw.</summary>
        public static int FinalWinner(TltwMatch m)
        {
            if (m.Winner >= 0)
                return m.Winner < 2 ? m.Winner : -1;
            if (m.Tlives[0] != m.Tlives[1])
                return m.Tlives[0] > m.Tlives[1] ? 0 : 1;
            return Tiebreak(m);
        }

        /// <summary>team_line_tower_wars.gd:3962-3971 _tiebreak: same flamingos: more income wins, then more pests stopped (-1 = none).</summary>
        public static int Tiebreak(TltwMatch m)
        {
            var inc = new long[2];
            foreach (var s in m.Slots)
            {
                if (s != null)
                    inc[s.L / TltwGrid.MaxLanes] += s.Inc;
            }
            if (inc[0] != inc[1])
                return inc[0] > inc[1] ? 0 : 1;
            if (m.TeamKills[0] != m.TeamKills[1])
                return m.TeamKills[0] > m.TeamKills[1] ? 0 : 1;
            return -1;
        }
    }
}
