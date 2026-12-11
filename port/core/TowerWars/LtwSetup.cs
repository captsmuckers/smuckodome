using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.TowerWars
{
    /// <summary>
    /// Line Tower Wars' match setup, the pure part of scripts/modes/line_tower_wars.gd server_start (:460-507): how many
    /// yards, a fresh yard per lane (_new_lane :661-671, every one a bot's until a human takes it over), the STARTING
    /// GOLD setting (start_gold_x :657) and the races when there's no pick. The race pick itself is LtwRules.Pick.cs.
    /// Engine parts left to Unity: _setup_lanes / _build_yard (the yard visuals), the _c_setup sends, _lab_setup, --ltw-demo.
    /// Card P4-TW-LTW-SETUP.
    /// </summary>
    public static class LtwSetup
    {
        public const double Spacing = 21.0;         // :25 SPACING
        public const int MaxLanes = 16;             // :35 MAX_LANES
        public const int MinLanes = 4;              // :36 MIN_LANES
        public const double StartGold = 60.0;       // :37 START_GOLD
        public const long StartLives = 20;          // :40 START_LIVES

        /// <summary>:153 BOT_NAMES.</summary>
        public static readonly string[] BotNames =
            { "Doris", "Hank", "Marge", "Earl", "Bev", "Walt", "Phyllis", "Del", "Gladys", "Lou", "Norma", "Gus", "Irma", "Vern", "Opal", "Clem" };

        /// <summary>line_tower_wars.gd:218-219 lane_x: the world x of yard i's middle (n yards).</summary>
        public static double LaneX(int i, int n)
        {
            return (i - (n - 1) * 0.5) * Spacing;
        }

        /// <summary>line_tower_wars.gd:222-223 _w: a lane-local point v (x, z) of yard i as a world point at height y.</summary>
        public static Vector3 W(LtwMatch m, int i, Vector2 v, double y = 0.0)
        {
            // lane_x is double; GDScript adds the float v.x in double and stores the sum into the 32-bit Vector3.
            return new Vector3((float)(LaneX(i, m.NLanes) + v.X), (float)y, v.Y);
        }

        /// <summary>line_tower_wars.gd:466-484 (server_start): the yard count. requested = MIN_LANES, or --lanes= / a lab's
        /// count; humans = Net.players.size(); botsOn = bots.gd on() (OFF: one yard per person, at least 2).</summary>
        public static int LaneCount(int humans, int requested = MinLanes, bool botsOn = true)
        {
            int n = Math.Clamp(Math.Max(requested, humans), 2, MaxLanes);
            if (!botsOn)
                n = Math.Clamp(humans, 2, MaxLanes);
            return n;
        }

        /// <summary>line_tower_wars.gd:656-657 start_gold_x: the STARTING GOLD setting ("normal" / "rich") as a factor.</summary>
        public static double StartGoldX(string gold)
        {
            return gold == "rich" ? 2.0 : 1.0;
        }

        /// <summary>line_tower_wars.gd:747-751 _full_stock: every send kind's full stock.</summary>
        public static List<long> FullStock()
        {
            var out_ = new List<long>();
            foreach (var cd in LtwTables.Creeps)
                out_.Add(cd.Stock);
            return out_;
        }

        /// <summary>line_tower_wars.gd:754-758 _zeros: n zeros (floats).</summary>
        public static List<double> Zeros(int n)
        {
            var out_ = new List<double>(n);
            for (int j = 0; j < n; j++)
                out_.Add(0.0);
            return out_;
        }

        /// <summary>line_tower_wars.gd:661-671 _new_lane: yard i, a bot's until a human takes it over. The race is 0
        /// (BACKYARD) outside the pick, -1 (not picked yet) during it. "brain" / "body" live in LtwBots / Unity.</summary>
        public static LtwLane NewLane(LtwMatch m, int i, double startGoldX = 1.0)
        {
            var kinds = new byte[LtwGrid.Cols * LtwGrid.Rows];
            float[] dist = LtwGrid.ComputeDist(kinds);
            var res = new List<long>();
            for (int k = 0; k < LtwTables.Towers.Count; k++)
                res.Add(0);
            return new LtwLane
            {
                I = i,
                Pid = -(i + 1),
                Bot = true,
                Name = "Bot " + BotNames[i % BotNames.Length],
                Gold = StartGold * startGoldX,
                Inc = 0.0,
                Lives = StartLives,
                Alive = true,
                Kinds = kinds,
                Lvls = (byte[])kinds.Clone(),
                Towers = new Gd.GdDict<int, LtwTower>(),
                Dist = dist,
                Nxt = LtwGrid.ComputeNext(kinds, dist),
                Queue = new List<(int K, int From)>(),
                Rq = new List<(int K, int From)>(),
                QT = 0.0,
                OutAt = -1.0,
                Threat = 0.0,
                Worth = 0.0,
                LostAt = -100.0,
                Count = 0,
                Stock = FullStock(),
                StT = Zeros(LtwTables.Creeps.Length),
                Stolen = 0,
                Res = res,
                ResT = Zeros(LtwTables.Towers.Count),
                Busy = (byte[])kinds.Clone(),
                Race = !m.Picking ? 0 : -1,
                Rnd = false,
                Aura = new Gd.GdDict<int, Vector2>(),
                Tgold = 0,
            };
        }

        /// <summary>line_tower_wars.gd:460-507 server_start, the pure part: nLanes bot yards (LaneCount), the pick on or off
        /// (_wants_pick: on in real matches, off in labs), and outside the pick every yard's race: a bot's pick
        /// (BotRace, in yard order) when botsPickRaces (_bots_pick_races: the bot-match labs), else BACKYARD.
        /// The LTW_RACES / --ltw-races overrides (_forced_race) are left out: they return the default here.</summary>
        public static LtwMatch NewMatch(int nLanes, GodotGlobalRandom rand, bool picking = true, bool botsPickRaces = false, double startGoldX = 1.0)
        {
            var m = new LtwMatch
            {
                NLanes = nLanes,
                Rand = rand,
                Picking = picking,
                PickT = Races.PickT,
            };
            for (int i = 0; i < nLanes; i++)
                m.Lanes.Add(NewLane(m, i, startGoldX));
            if (!m.Picking)
            {
                foreach (var l in m.Lanes)
                    l.Race = botsPickRaces ? LtwRules.BotRace(m) : 0;
            }
            return m;
        }
    }
}
