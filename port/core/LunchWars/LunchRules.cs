using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.LunchWars
{
    /// <summary>
    /// scripts/modes/lunch_wars.gd, the rules (pure): the mode's state and the parts ported so far. The parts are
    /// partials: .Consts (LW-09), .Pick (LW-10), .Buttons (LW-11); the clubhouse, combat, toys, economy, towers... and
    /// the tick come with LW-12..26 (that card also makes LunchRules the heroes' ILunchHost).
    /// </summary>
    public sealed partial class LunchRules
    {
        public readonly ILunchEngine E;
        /// <summary>The global random (randf / randf_range / randi; shared with the heroes).</summary>
        public readonly GodotGlobalRandom Rng;
        /// <summary>What the heroes see as the mode (set before ServerStart; LW-26: the rules themselves).</summary>
        public ILunchHost? HeroHost;

        // ---- state (lunch_wars.gd 163-223; the vars the ported parts use)
        public int TeamSize = 3;
        public readonly List<LunchSlot>[] Slots = { new List<LunchSlot>(), new List<LunchSlot>() };
        /// <summary>mode.gd teams: peer -> 0 / 1.</summary>
        public readonly GdDict<int, int> Teams = new GdDict<int, int>();
        public readonly GdDict<int, double> KidHp = new GdDict<int, double>();
        public LunchHeroes? Heroes;
        /// <summary>Per team, per lane: queued sends [look, tier, owner].</summary>
        public readonly List<int[]>[][] ChestQ = { new[] { new List<int[]>(), new List<int[]>() }, new[] { new List<int[]>(), new List<int[]>() } };
        public readonly double[][] BossAt = { new double[2], new double[2] };
        public readonly int[][] BossN = { new int[2], new int[2] };
        public readonly List<int> Gates = new List<int>();
        public double Clock;
        public int BotSeq;
        /// <summary>The client state (null = empty).</summary>
        public LunchCs? Cs;
        public bool GatesOpen;
        public readonly GdDict<int, double> Spent = new GdDict<int, double>();
        public readonly GdDict<int, long> SentN = new GdDict<int, long>();
        public bool BotsOnFlag = true;
        public bool Autopilot;

        // ---- the world (LW-12..19)
        public readonly List<LunchPiece>[] Pieces = { new List<LunchPiece>(), new List<LunchPiece>() };
        /// <summary>A wall piece's entity -> (team, index) (the "piece" meta).</summary>
        public readonly GdDict<int, (int T, int I)> PieceOf = new GdDict<int, (int T, int I)>();
        public readonly ILunchBody?[] Lunch = new ILunchBody?[2];
        /// <summary>0 home, 1 carried by the enemy, 2 dropped.</summary>
        public readonly int[] LunchState = new int[2];
        public readonly double[] LunchDropT = new double[2];
        public readonly List<int>[] LunchCarriers = { new List<int>(), new List<int>() };
        public readonly GdDict<int, LunchToy> Toys = new GdDict<int, LunchToy>();
        /// <summary>Toys alive per team (index 2: neutral camps).</summary>
        public readonly int[] Supply = new int[3];
        public readonly LunchTower?[][] Towers = { new LunchTower?[5], new LunchTower?[5] };
        /// <summary>A tower's entity -> (team, TOWERS index) (the "tower" meta).</summary>
        public readonly GdDict<int, (int T, int I)> TowerAt = new GdDict<int, (int T, int I)>();
        public readonly GdDict<int, double> KidHurt = new GdDict<int, double>();
        public readonly GdDict<int, double> NapUntil = new GdDict<int, double>();
        public readonly int[] TeamKos = new int[2];
        public readonly List<LunchZone> Zones = new List<LunchZone>();
        public readonly List<LunchWreck> Wrecks = new List<LunchWreck>();
        /// <summary>later(): [clock, f, the hit flags of what made it].</summary>
        public readonly List<(double At, Action Fn, int Flags)> Laters = new List<(double At, Action Fn, int Flags)>();
        public double TickT = 10.0;
        public double WaveAt = 60.0;
        public int Waves;
        public int Winner = -1;
        public string WinText = "";
        public bool Recess;
        public bool FirstBlood;
        public readonly int[] StealTries = new int[2];
        public int ThiefPid;
        public readonly GdDict<int, long> Returns = new GdDict<int, long>();
        public readonly GdDict<int, long> Repairs = new GdDict<int, long>();
        public readonly GdDict<int, long> ToyKills = new GdDict<int, long>();
        public readonly GdDict<int, long> Drops = new GdDict<int, long>();
        public readonly int[] WallsTorn = new int[2];
        public readonly double[] RushUntil = new double[2];
        public readonly int[] TowersDown = new int[2];
        public readonly int[] ToysMade = new int[3];
        public readonly int[] ToysBroken = new int[3];
        public double FirstTowerT = -1.0;
        public double FirstBrokenT = -1.0;
        public double FirstStealT = -1.0;
        /// <summary>Allowance multiplier (labs).</summary>
        public double Econ = 1.0;
        /// <summary>Labs: no bots moving, no waves.</summary>
        public bool Quiet;
        /// <summary>Set around a hit by its source (crit, ability, tower), read by the hurt functions.</summary>
        public int HitFlags;
        /// <summary>_snd_t: key -> clock (thud / alert rate limits).</summary>
        public readonly GdDict<string, double> SndT = new GdDict<string, double>();
        /// <summary>callout's _multi: killer -> (KOs in a row, clock of the last).</summary>
        public readonly GdDict<int, (long N, double T)> Multi = new GdDict<int, (long N, double T)>();
        /// <summary>Labs: [word, killer, victim].</summary>
        public readonly List<(string Word, int Killer, int Victim)> Callouts = new List<(string Word, int Killer, int Victim)>();

        // ---- bots and pings (LW-20..25)
        /// <summary>Each team's group push (null until its first push tick).</summary>
        public readonly LunchPush?[] Push = new LunchPush?[2];
        /// <summary>Labs: bot WALKIE-TALKIE jumps per team.</summary>
        public readonly int[] Walkies = new int[2];
        /// <summary>pid -> the clocks of its last pings.</summary>
        public readonly GdDict<int, List<double>> PingLog = new GdDict<int, List<double>>();
        /// <summary>Labs: [team, kind, pid].</summary>
        public readonly List<(int T, string Kind, int Pid)> PingsSent = new List<(int T, string Kind, int Pid)>();
        /// <summary>The jungle camps (LW-22 fills them; the ICE CREAM TRUCK is the last).</summary>
        public readonly List<LunchCamp> Camps = new List<LunchCamp>();
        /// <summary>WOOF WES pid -> his pets.</summary>
        public readonly GdDict<int, LunchPets> Pets = new GdDict<int, LunchPets>();
        /// <summary>Labs: ICE CREAM TRUCKs beaten per team.</summary>
        public readonly int[] TruckN = new int[2];

        public LunchRules(ILunchEngine engine, GodotGlobalRandom rng)
        {
            E = engine;
            Rng = rng;
        }
    }
}
