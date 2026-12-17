using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.TowerWars
{
    /// <summary>One yard's player (team_line_tower_wars.gd:176 slots[L], the keys the ported rules use). Res / ResT are null
    /// until _res_init, Stock / StT until _stock_init (the GDScript dictionary has no such keys yet).</summary>
    public sealed class TltwSlot
    {
        public long Pid;
        public bool Bot;
        public string Name = "";
        public int L;
        public double Gold;
        public long Inc;
        public int Race;            // s.get("race", 0)
        public bool Rnd;
        public List<long>? Res;     // per TOWERS kind: 0 / 1 researching / 2 done
        public List<double>? ResT;
        public List<long>? Stock;   // per CREEPS kind
        public List<double>? StT;
        public double? LeakT;       // s.brain["leak_t"] (bots)
        // P4-TW-TLTW-SETUP (_new_bot_slot :610-614, the race pick :683-711)
        public int Kit;             // "kit"
        public double SpentB;       // "spent_b": gold a bot put into its yard
        public List<(int Col, int Row, int Role)> Plan = new List<(int Col, int Row, int Role)>();   // "plan": _plan()
        public double? PickAt;      // "pick_at": when a bot picks its race (null = no key yet)
        public bool Body;           // "body": a bot body was asked for (_slots_tick)
    }

    /// <summary>One tower (team_line_tower_wars.gd:1067-1068 towers[L * N + ci]).</summary>
    public sealed class TltwTower
    {
        public int L;
        public int Ci;
        public int K;
        public int Lvl;             // 1-3, 4 / 5 = branch 0 / 1
        public int Os;              // the yard of the slot that built it
        public double Cd;
        public long Spent;
        public long Eid;            // its prop entity
        public Vector2 Pos;         // _cell_xz(L, ci)
        public double Bt;           // work left (> 0 = busy)
        public int Busy;            // 1 building / 2 upgrading
        public int To;
        public long Pay;
        public int? Ps;             // "ps": the slot that paid for the work (null = no key: tw.get("ps", tw.os))
    }

    /// <summary>A queued pest at a yard's gate (lane_q[L] entries [k, st, from, hpm]).</summary>
    public sealed class TltwQueued
    {
        public int K;
        public int St;
        public long From;
        public double Hpm;
        public TltwQueued(int k, int st, long from, double hpm) { K = k; St = st; From = from; Hpm = hpm; }
    }

    /// <summary>
    /// Team Line Tower Wars' server state (team_line_tower_wars.gd:175-233), the parts the ported rules read and write.
    /// Per yard L (0..15; L / 8 is the team): Slots, Grid, Dist, LaneQ, LaneQt, LaneN, LaneLog.
    /// Engine calls become logs: tower props (Props), game.announce (Said), _tell (Tells).
    /// </summary>
    public sealed class TltwMatch
    {
        public const int Lanes = 2 * TltwGrid.MaxLanes;
        public int TeamSize = 3;
        public TltwSlot?[] Slots = new TltwSlot?[Lanes];
        public byte[][] Grid = NewGrids();                       // 0 empty, kind + 1
        public int[][] Dist = NewDists();                        // _flow of each grid
        public GdDict<int, TltwTower> Towers = new GdDict<int, TltwTower>();      // L * N + ci -> tower
        public GdDict<int, TltwCreep> Creeps = new GdDict<int, TltwCreep>();      // id -> pest
        public List<TltwQueued>[] LaneQ = NewQueues();
        public double[] LaneQt = new double[Lanes];
        public int[] LaneN = new int[Lanes];
        public List<string>[] LaneLog = NewLogs();
        public long[] Tlives = new long[2];
        public long[] Stolen = new long[2];
        public long[] MaxLives = new long[2];
        public long[] Pressure = new long[2];
        public long[] FlamingosBought = new long[2];
        public long[][] HoaFund = { new long[3], new long[3] };
        public List<(int T, string Line)> Feed = new List<(int T, string Line)>();
        public int NextId = 1;
        public double Clock;
        public double IncT = TltwTables.IncomeT;                 // _inc_t
        public double WaveT = TltwTables.FirstWave;              // _wave_t
        public int WaveN;
        public bool Party;
        public double Pace = 1.0;                                // _pace (labs only; matches run at 1)
        public bool BuildNow;                                    // _build_now
        public bool Picking;                                     // _picking
        public GdDict<int, long> RaceKills = new GdDict<int, long>();
        public GdDict<long, long> Kills = new GdDict<long, long>();
        public GdDict<long, long> Built = new GdDict<long, long>();
        public GdDict<long, long> SentGold = new GdDict<long, long>();
        public GdDict<long, long> Chipped = new GdDict<long, long>();
        public GdDict<long, long> LeaksIn = new GdDict<long, long>();
        public long[] TeamKills = new long[2];
        public long[] TeamLeaks = new long[2];
        public double[] LeakNote = new double[2];                // _leak_note
        public long[] LeakAcc = new long[2];                     // _leak_acc
        public GdDict<int, Vector2> Aura = new GdDict<int, Vector2>();   // _aura: tower key -> (damage x, cooldown x)
        public bool AuraDirty = true;
        public List<int> Shots = new List<int>();                // _shots
        public List<int> Dead = new List<int>();                 // _dead
        public GodotGlobalRandom Rand = new GodotGlobalRandom(0); // the global randi / randf_range
        public GdDict<long, string> Names = new GdDict<long, string>();   // people's names (mode.pname_of for pid > 0)
        // P4-TW-TLTW-SETUP / P4-TW-19 / 20: the slots, the race pick and the match loop
        public int BotSeq;                                       // _bot_seq
        public double PickT;                                     // _pick_t
        public int Winner = -1;                                  // _winner (0 / 1, 2 = a true draw)
        public string Banner = "";                               // _banner
        public double BannerT;                                   // _banner_t
        public bool Autopilot;                                   // _autopilot (the host's yard plays itself)
        public bool Quiet;                                       // _quiet (labs: no bots, no waves)
        public double TimeLeft = -1.0;                           // mode.gd time_left (-1 = no clock)
        public int PeakCreeps;                                   // peak_creeps
        public Func<long, bool> IsBot = pid => false;            // Net.is_bot(pid)
        public Action<double>? BotsTick;                         // _bots_tick(dt) (TltwBots.Attach; null = none)
        public Action<double>? InteractTick;                     // _interact_tick(dt): Unity's (slaps); null = none
        /// <summary>game.sfx(event, ZERO, 0.8, 1.0, pid): a flat sound for one player (the leak alarm, the gift's till); null = none.</summary>
        public Action<string, long>? SfxTo;
        // P4-TW-19 slots (TltwRules.Slots.cs): people joining and leaving
        public GdDict<long, int> Teams = new GdDict<long, int>();         // mode.gd teams: pid -> team
        public bool BotsOn = true;                                        // _bots_on (keep it equal to TltwBots.BotsOn)
        public double GoldX = 1.0;                                        // start_gold_x() (the STARTING GOLD setting)
        public List<long>[] ClosedProps = NewProps();                     // the props closing a yard (despawned when it opens)
        public List<long> Players = new List<long>();                     // Net.players: people connected (in join order)
        public HashSet<long> BodiesUp = new HashSet<long>();              // game.players_by_peer has a body for pid (Unity)
        public List<long> Bodies = new List<long>();                      // bot bodies to spawn (Unity's; logged)
        public Action<int>? Forget;                                       // s.brain = {} for yard L (TltwBots.Forget)
        // logs of what the GDScript does to the engine / clients:
        public long NextEid = 1;                                 // the next tower prop's entity id
        public List<object[]> Props = new List<object[]>();      // ["spawn", eid, L, ci, k, lvl, owner, busy] / ["despawn", eid]
        public List<string> Said = new List<string>();           // game.announce(text)
        public List<(long Pid, string Text)> Tells = new List<(long Pid, string Text)>();   // _tell(pid, text)

        static byte[][] NewGrids()
        {
            var g = new byte[Lanes][];
            for (int i = 0; i < Lanes; i++)
                g[i] = new byte[TltwGrid.N];
            return g;
        }

        static int[][] NewDists()
        {
            var d = new int[Lanes][];
            for (int i = 0; i < Lanes; i++)
                d[i] = TltwGrid.Flow(new byte[TltwGrid.N]);
            return d;
        }

        static List<TltwQueued>[] NewQueues()
        {
            var q = new List<TltwQueued>[Lanes];
            for (int i = 0; i < Lanes; i++)
                q[i] = new List<TltwQueued>();
            return q;
        }

        static List<long>[] NewProps()
        {
            var q = new List<long>[Lanes];
            for (int i = 0; i < Lanes; i++)
                q[i] = new List<long>();
            return q;
        }

        static List<string>[] NewLogs()
        {
            var q = new List<string>[Lanes];
            for (int i = 0; i < Lanes; i++)
                q[i] = new List<string>();
            return q;
        }
    }

    public static partial class TltwRules
    {
        /// <summary>The shim for team_line_tower_wars.gd:1003-1008 _spawn_tower_prop (the prop is Unity's): a new entity
        /// id, logged. Written, not a card.</summary>
        public static long SpawnTowerProp(TltwMatch m, int L, int ci, int k, int lvl, int owner, int busy = 0)
        {
            long eid = m.NextEid++;
            m.Props.Add(new object[] { "spawn", eid, L, ci, k, lvl, owner, busy });
            return eid;
        }

        /// <summary>game.despawn(eid), logged. Written, not a card.</summary>
        public static void Despawn(TltwMatch m, long eid) => m.Props.Add(new object[] { "despawn", eid });
    }
}
