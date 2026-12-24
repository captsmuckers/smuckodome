using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    /// <summary>
    /// Team Line Tower Wars' slots: people joining (they take a bot's yard, or a new pair of yards opens) and leaving (a bot
    /// takes over). team_line_tower_wars.gd:736-843; golden tltw_more/slots (tools/port_export/tltw_more.gd). The engine
    /// parts stay Unity's: bot bodies (m.Bodies asks for one, m.BodiesUp says one exists), despawning a body or its inputs,
    /// Net.lab and the command-line overrides. A bot's brain is TltwBots': clearing it is m.Forget(L).
    /// Unity calls SlotsTick before each TltwRules.Step (as _server_tick does).
    /// </summary>
    public static partial class TltwRules
    {
        public const double LateGold = 40.0;   // :44 LATE_GOLD

        static TltwSlot NewTeamBot(TltwMatch m, int L)
        {
            var s = TltwSetup.NewBotSlot(m, L, false, m.GoldX);
            m.Teams[s.Pid] = L / TltwGrid.MaxLanes;   // (_new_bot_slot :613)
            return s;
        }

        static void ClearBrain(TltwMatch m, TltwSlot s)
        {
            s.LeakT = null;
            m.Forget?.Invoke(s.L);
        }

        /// <summary>team_line_tower_wars.gd:736-743 _open_lane.</summary>
        public static void OpenLane(TltwMatch m, int L)
        {
            foreach (long id in m.ClosedProps[L])
                Despawn(m, id);
            m.ClosedProps[L] = new List<long>();
            m.Slots[L] = NewTeamBot(m, L);
            m.Slots[L]!.Gold = TltwTables.StartGold * m.GoldX + LateGold * m.Clock * m.Pace / 60.0;
            Array.Clear(m.Grid[L], 0, m.Grid[L].Length);
            m.Dist[L] = TltwGrid.Flow(m.Grid[L]);
        }

        /// <summary>team_line_tower_wars.gd:772-799 _take_bot_slot: a person takes over a bot's yard on team t (null = none).</summary>
        public static TltwSlot? TakeBotSlot(TltwMatch m, int t, long pid)
        {
            for (int i = 0; i < TltwGrid.MaxLanes; i++)
            {
                var s = m.Slots[t * TltwGrid.MaxLanes + i];
                if (s != null && s.Bot)
                {
                    long old = s.Pid;
                    m.Teams.Remove(old);
                    string was = s.Name;
                    s.Pid = pid;
                    s.Bot = false;
                    s.Name = PnameOf(m, pid);
                    ClearBrain(m, s);
                    m.Teams[pid] = t;
                    if (m.Picking)
                    {
                        s.Race = -1;
                        s.Rnd = false;
                    }
                    if (m.Clock > 1.0)
                        m.Said.Add(GdFormat.F("%s took over %s's alley", s.Name, was));
                    return s;
                }
            }
            return null;
        }

        /// <summary>team_line_tower_wars.gd:747-769 spawn_data: a person joins; returns their team.</summary>
        public static int SpawnData(TltwMatch m, long pid)
        {
            var s = SlotOfPid(m, pid);
            if (s == null)
            {
                var hn = new int[2];
                foreach (var x in m.Slots)
                    if (x != null && !x.Bot)
                        hn[x.L / TltwGrid.MaxLanes] += 1;
                int t = hn[0] <= hn[1] ? 0 : 1;
                s = TakeBotSlot(m, t, pid) ?? TakeBotSlot(m, 1 - t, pid);
                if (s == null && m.TeamSize < TltwGrid.MaxLanes)
                {
                    OpenLane(m, m.TeamSize);
                    OpenLane(m, TltwGrid.MaxLanes + m.TeamSize);
                    m.TeamSize += 1;
                    for (int k = 0; k < 2; k++)
                    {
                        m.MaxLives[k] += TltwSetup.LivesPerYard;
                        m.Tlives[k] += TltwSetup.LivesPerYard;
                    }
                    s = TakeBotSlot(m, t, pid);
                }
                if (s == null)
                    m.Teams[pid] = t;
            }
            return m.Teams.Get(pid, 0);
        }

        /// <summary>team_line_tower_wars.gd:824-843 _slots_tick: a person who left goes back to a bot; bots without a body get one.</summary>
        public static void SlotsTick(TltwMatch m)
        {
            foreach (var s in m.Slots)
            {
                if (s == null)
                    continue;
                if (!s.Bot && s.Pid > 0 && !m.Players.Contains(s.Pid))
                {
                    string was = s.Name;
                    m.BotSeq += 1;
                    s.Pid = -m.BotSeq;
                    s.Bot = true;
                    s.Name = TltwSetup.BotNames[(m.BotSeq - 1) % TltwSetup.BotNames.Length];
                    s.Body = false;
                    ClearBrain(m, s);
                    m.Teams[s.Pid] = s.L / TltwGrid.MaxLanes;
                    m.Said.Add(GdFormat.F("%s left: Bot %s takes over the alley", was, s.Name));
                }
                if (s.Bot && m.BotsOn && !m.BodiesUp.Contains(s.Pid))
                {
                    m.Bodies.Add(s.Pid);
                    s.Body = true;
                }
            }
        }

        /// <summary>team_line_tower_wars.gd:3945-3950 _humans: the entries of people (pid &gt; 0).</summary>
        public static GdDict<long, long> Humans(GdDict<long, long> d)
        {
            var out_ = new GdDict<long, long>();
            foreach (var kv in d)
                if (kv.Key > 0)
                    out_[kv.Key] = kv.Value;
            return out_;
        }
    }
}
