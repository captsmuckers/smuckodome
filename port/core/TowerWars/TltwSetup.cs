using System;
using System.Collections.Generic;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.TowerWars
{
    /// <summary>
    /// Team Line Tower Wars' match setup, the pure part of scripts/modes/team_line_tower_wars.gd server_start (:530-551),
    /// start_gold_x (:606), _new_bot_slot (:610-614) and the bots' maze plan (_plan :1845-1864, stored in every slot).
    /// Engine parts left to Unity: _close_lane (the closed yards' props), the mode's teams[pid] entries, _lab_setup,
    /// --tltw-demo, and spawn_data / _take_bot_slot / _open_lane (a human taking a bot's yard). Card P4-TW-TLTW-SETUP.
    /// </summary>
    public static class TltwSetup
    {
        public const long LivesBase = 20;           // :52 LIVES_BASE
        public const long LivesPerYard = 15;        // :53 LIVES_PER_YARD
        public const double PatioZ = 12.3;          // :74 PATIO_Z
        public static readonly double[] PadX = { -4.0, -2.0, 0.0, 2.0, 4.0 };   // :80 PAD_X
        public const int Tiers = 3;                 // :119 TIERS

        /// <summary>:161 BOT_NAMES.</summary>
        public static readonly string[] BotNames =
            { "Barb", "Doug", "Linda", "Gary", "Sheryl", "Hank", "Donna", "Rusty", "Pam", "Earl", "Kathy", "Wayne", "Trish", "Dale", "Connie", "Butch" };

        /// <summary>team_line_tower_wars.gd:532-535 (server_start): yards per team. teamSize = the mode's team_size (3, or
        /// the lobby's next_team_size); humans = Net.players.size(); botsOn = bots.gd on().</summary>
        public static int TeamSize(int teamSize, int humans, bool botsOn = true)
        {
            int ts = Math.Clamp(Math.Max(teamSize, (int)Math.Ceiling(humans / 2.0)), 1, TltwGrid.MaxLanes);
            if (!botsOn)
                ts = Math.Clamp((int)Math.Ceiling(humans / 2.0), 1, TltwGrid.MaxLanes);   // BOTS OFF: a spare yard stays empty
            return ts;
        }

        /// <summary>team_line_tower_wars.gd:605-606 start_gold_x: the STARTING GOLD setting as a factor (RICH = x2).</summary>
        public static double StartGoldX(string gold)
        {
            return gold == "rich" ? 2.0 : 1.0;
        }

        /// <summary>team_line_tower_wars.gd:1845-1864 _plan: the bots' maze, [col, row, role] (role_kind maps a role to
        /// the yard owner's race: 0 wall, 1 slow by the gap, 2 damage in the middle, 3 special, 4 the far end).</summary>
        public static List<(int Col, int Row, int Role)> Plan()
        {
            var out_ = new List<(int Col, int Row, int Role)>();
            int[] walls = { 13, 11, 9, 7, 5, 3, 1 };
            for (int wi = 0; wi < walls.Length; wi++)
            {
                int r = walls[wi];
                int gap = wi % 2 == 0 ? 0 : TltwGrid.Cols - 1;
                foreach (int c in new[] { 3, 2, 4, 1, 5, 0, 6 })
                {
                    if (c == gap)
                        continue;
                    int k = 0;
                    if (c == 3)
                        k = 2;
                    else if (Math.Abs(c - gap) == 1)
                        k = 1;
                    else if (Math.Abs(c - gap) == 5)
                        k = 4;
                    else if (c == 4 && (wi == 2 || wi == 4))
                        k = 3;
                    out_.Add((c, r, k));
                }
            }
            return out_;
        }

        /// <summary>team_line_tower_wars.gd:609-614 _new_bot_slot: a bot for yard L. Race: -1 during the pick, else a bot's
        /// pick (TltwRules.BotRace over every slot) when botsPickRaces (the bot-match labs) or the match is running, else
        /// BACKYARD. teams[bid] = L / MAX_LANES is the mode's (Unity). _forced_race overrides are left out.</summary>
        public static TltwSlot NewBotSlot(TltwMatch m, int L, bool botsPickRaces = false, double startGoldX = 1.0)
        {
            m.BotSeq += 1;
            long bid = -m.BotSeq;
            return new TltwSlot
            {
                Pid = bid,
                Bot = true,
                Name = BotNames[(m.BotSeq - 1) % BotNames.Length],
                L = L,
                Gold = TltwTables.StartGold * startGoldX,
                Inc = TltwTables.BaseIncome,
                Kit = 0,
                Plan = Plan(),
                SpentB = 0.0,
                Race = m.Picking ? -1 : (botsPickRaces || m.Clock > 0.0 ? TltwRules.BotRace(m) : 0),
                Rnd = false,
            };
        }

        /// <summary>team_line_tower_wars.gd:530-551 server_start, the pure part: teamSize bot yards a side (TeamSize), the
        /// rest closed (null), both teams' flamingos, the pick on or off (_wants_pick: on in real matches, off in labs).</summary>
        public static TltwMatch NewMatch(int teamSize, GodotGlobalRandom rand, bool picking = true, bool botsPickRaces = false, double startGoldX = 1.0)
        {
            var m = new TltwMatch { TeamSize = teamSize, Rand = rand };
            long lv = LivesBase + LivesPerYard * teamSize;
            m.Tlives = new[] { lv, lv };
            m.MaxLives = new[] { lv, lv };
            m.Picking = picking;
            m.PickT = Races.PickT;
            for (int t = 0; t < 2; t++)
            {
                for (int i = 0; i < TltwGrid.MaxLanes; i++)
                {
                    int L = t * TltwGrid.MaxLanes + i;
                    m.Dist[L] = TltwGrid.Flow(m.Grid[L]);
                    m.Slots[L] = i < teamSize ? NewBotSlot(m, L, botsPickRaces, startGoldX) : null;
                }
            }
            return m;
        }
    }
}
