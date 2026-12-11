using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.TowerWars
{
    /// <summary>One pest on the server (line_tower_wars.gd:1171 creeps[id]: the dictionary keys as fields).</summary>
    public sealed class LtwPest
    {
        public int Id;
        public int Lane;
        public int K;           // its CREEPS kind
        public double X;        // lane-local position
        public double Z;
        public double Hp;
        public double Max;
        public double Slow;
        public double SlowT;
        public int From;        // the sending yard (-1 = rush hour)
        public double Hop;
        public double Imm;      // bounce immunity left
        public double Dot;
        public double DotT;
        public int DotBy;
        public double Amp;
        public double AmpT;
        public double StunT;
        public double StunImm;
    }

    /// <summary>One gadget in a yard (L.towers[c]). Bt = null when the dictionary has no "bt" key.</summary>
    public sealed class LtwTower
    {
        public int K;
        public double Cd;
        public double? Bt;      // build / upgrade work left ("bt"; > 0 = busy)
        public int L;           // level 1-4 ("l"; 4 = a branch)
        public long Spent;      // gold put in so far ("spent")
        public int To;          // the level byte the work ends at ("to")
        public long Pay;        // what a cancel gives back ("pay")
        public double Btt;      // the work's full time ("btt")
        public int B = -1;      // the branch 0 / 1 ("b"; -1 = no "b" key yet)
    }

    /// <summary>One yard on the server (line_tower_wars.gd:661-671 _new_lane: the keys the ported rules use).</summary>
    public sealed class LtwLane
    {
        public int I;
        public long Pid;
        public string Name = "";
        public double Gold;
        public double Inc;
        public bool Alive = true;
        public byte[] Kinds = new byte[LtwGrid.Cols * LtwGrid.Rows];
        public byte[] Lvls = new byte[LtwGrid.Cols * LtwGrid.Rows];
        public float[] Dist = new float[LtwGrid.Cols * LtwGrid.Rows];
        public GdDict<int, LtwTower> Towers = new GdDict<int, LtwTower>();
        public GdDict<int, Vector2> Aura = new GdDict<int, Vector2>();   // cell -> (damage x, cooldown x)
        public long Tgold;
        public List<long> Stock = new List<long>();                       // per CREEPS kind
        public List<double> StT = new List<double>();                     // per CREEPS kind: refill timer
        public double Threat;
        public List<(int K, int From)> Queue = new List<(int K, int From)>();   // [k, sender] at the gate
        // batch 2 (P4-TW-06 / 07): build, research and pest state
        public int Race;
        public long Lives;
        public int Count;                                                 // pests alive in this yard
        public double Worth;                                              // gold in gadgets
        public byte[] Busy = new byte[LtwGrid.Cols * LtwGrid.Rows];       // 0 / 1 building / 2 upgrading
        public int[] Nxt = new int[LtwGrid.Cols * LtwGrid.Rows];          // compute_next
        public List<long> Res = new List<long>();                         // per TOWERS kind: 0 / 1 researching / 2 done
        public List<double> ResT = new List<double>();                    // per TOWERS kind: research time left
        public List<(int K, int From)> Rq = new List<(int K, int From)>();      // rush-hour pests at the gate
        public double QT;                                                 // "q_t": gate timer
        public bool RushTurn;                                             // "rush_turn" (L.get("rush_turn", false))
        public double OutAt = -1.0;
        public double LostAt = -100.0;
        public long Stolen;
        public double Catchup;                                            // "catchup" (L.get("catchup", 0.0))
        // batch 3 (P4-TW-09 / 10): the race pick
        public bool Bot;                                                  // a bot's yard
        public bool Rnd;                                                  // the race was a RANDOM pick
        public double? PickAt;                                            // "pick_at": when a bot picks (null = no key yet)
        // batch 4 (P4-TW-11): a bot's brain ("brain": {} until its first think = null)
        public LtwBrain? Brain;
    }

    /// <summary>A bot's next action (line_tower_wars.gd _bot_* return {"do", "cell", "kind", "at", "b"}; {} = null).
    /// Cell / Kind / B are -1 when the dictionary has no such key.</summary>
    public sealed class LtwBotAct
    {
        public string Do = "";       // "build", "up", "res", "send"
        public int Cell = -1;
        public int Kind = -1;
        public Vector2 At;           // where the bot walks (lane-local x, z)
        public int B = -1;           // the branch for "up" at level 3 (a.get("b", 0): -1 = no key)
    }

    /// <summary>A bot's brain (line_tower_wars.gd:1637 {"think", "plan", "pi", "skill", "act", "walk"} + "fav" from _bot_tech).</summary>
    public sealed class LtwBrain
    {
        public double Think;
        public List<(int Cell, int Kind)> Plan = new List<(int Cell, int Kind)>();
        public int Pi;
        public double Skill;
        public LtwBotAct? Act;       // {} = null
        public double Walk;
        public List<int>? Fav;       // null = no "fav" key yet
    }

    /// <summary>The server-side match state the econ rules read and write (line_tower_wars.gd:158-181).</summary>
    public sealed class LtwMatch
    {
        public List<LtwLane> Lanes = new List<LtwLane>();
        public int NLanes;
        public double Clock;
        public GdDict<long, long> SentGold = new GdDict<long, long>();   // pid -> gold sent (awards)
        public long[] TierSent = new long[3];                             // sends per tier
        // batch 2 (P4-TW-06 / 07 / 08)
        public GdDict<int, LtwPest> Creeps = new GdDict<int, LtwPest>();  // creeps: id -> pest
        public int NextCid = 1;                                           // _next_cid
        public bool Picking;                                              // _picking (the race pick is on)
        public bool BuildNow;                                             // _build_now (labs: work is instant)
        public GdDict<long, long> Kills = new GdDict<long, long>();       // pid -> pests killed
        public GdDict<long, long> LeaksCaused = new GdDict<long, long>(); // pid -> lives its sends took
        public GdDict<long, long> LivesLost = new GdDict<long, long>();   // pid -> lives lost
        public GdDict<int, long> RaceKills = new GdDict<int, long>();     // race -> pests killed
        public List<int> OutOrder = new List<int>();                      // _out_order
        public List<byte> Shots = new List<byte>();                       // _shots (4 bytes per shot)
        public int NShots;                                                // _nshots
        public GodotGlobalRandom Rand = new GodotGlobalRandom(0);         // the global randf_range
        // what the GDScript sends to clients, kept for the tests:
        public List<(long Pid, string Text)> Tells = new List<(long Pid, string Text)>();   // _tell(pid, text)
        public List<string> Said = new List<string>();                    // game.announce(text)
        public List<(int I, bool Path)> GridLog = new List<(int I, bool Path)>();             // _grid_changed(i, path)
        // batch 3 (P4-TW-09 / 10): the race pick and the match loop
        public double PickT;                                              // _pick_t
        public double IncomeT = LtwTables.IncomeT;                        // _income_t
        public double RushT;                                              // _rush_t
        public int RushN;                                                 // _rush_n
        public int Winner = -1;                                           // _winner
        public string OverWhy = "";                                       // _over_why
        public bool HadHumans;                                            // _had_humans
        public bool Autopilot;                                            // _autopilot
        public bool Quiet;                                                // _quiet
        public double TimeLeft = -1.0;                                    // mode.gd time_left (-1 = no clock)
        public Func<long, bool> IsBot = pid => false;                     // Net.is_bot(pid)
        public Action<double>? BotsTick;                                  // _bots_tick(dt) (card P4-TW-11; null = none yet)
        // batch 4 (P4-TW-11 / 12)
        public bool BotsOn = true;                                        // _bots_on (the yard's BOTS box)
        public bool Instant;                                              // _instant (labs: bots act without walking)
        /// <summary>Has bot yard l's body reached its action's spot (the GDScript measures the body: Unity's)? null = no
        /// body: arrived at once (as with no player node).</summary>
        public Func<LtwLane, LtwBotAct, bool>? BotAt;
        /// <summary>Walk bot yard l's body toward its action's spot this tick (game.inputs; Unity's).</summary>
        public Action<LtwLane, LtwBotAct>? BotWalk;
    }
}
