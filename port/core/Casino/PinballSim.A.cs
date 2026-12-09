using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Casino
{
    /// <summary>
    /// scripts/lobby/casino/pinball_sim.gd: COSMIC COOKOUT, the pinball table's deterministic 2D simulation and rules.
    /// Part A (card L1-24a): constants, enums, the state fields, state to_array/from_array, the deterministic maths
    /// (_sin/_cos, the xorshift rand_i), the static geometry (segs, circs, grid), _cell, flip_tip, fmt.
    /// Parts B (display/lamps), C (rule handlers) and D (step/physics) are the other PinballSim.*.cs files.
    /// All GDScript floats are double; no Vector2 math in the sim except flip_tip's result (float32).
    /// GDScript private functions (_sin, _cell, ...) are public here without the underscore so the tests can call them.
    /// </summary>
    public sealed partial class PinballSim
    {
        // ---- constants (pinball_sim.gd:26-73)
        public const double W = 0.52, H = 1.09, R = 0.0135;
        public const double G = 1.9;                 // gravity along the playfield (a 6.5 deg table, a bit livelier than life)
        public const double DT = 1.0 / 60.0;
        public const double VMax = 4.6;              // speed cap (m/s)
        public const double StepMax = 0.0055;        // most a ball (or a flipper tip, relative) moves in one substep
        public const int MaxBalls = 4;
        public const double Drag = 0.06;             // rolling loss per second (fraction of speed)
        public const double FlLen = 0.081, FlRp = 0.012, FlRt = 0.0065, FlRest = -0.52, FlUp = 0.47;
        public const double FlWUp = 38.0, FlWDown = 15.0, FlE = 0.5;
        /// <summary>:45 PIVOTS (Vector2: float32).</summary>
        public static readonly Vector2[] Pivots = { new Vector2(0.143f, 0.14f), new Vector2(0.333f, 0.14f) };
        public const double LaneX0 = 0.466, LaneX1 = 0.50, LaneCx = 0.483, PlungerY = 0.035, PullTime = 0.9;
        public const double LaunchMin = 1.6, LaunchMax = 3.9;
        /// <summary>:57 BUMPERS (Vector2: float32).</summary>
        public static readonly Vector2[] Bumpers = { new Vector2(0.168f, 0.79f), new Vector2(0.302f, 0.79f), new Vector2(0.235f, 0.705f) };
        public const double BumperR = 0.027, BumpKick = 1.75, SlingKick = 1.55;
        public static readonly double[] Drops = { 0.2, 0.238, 0.276 };
        public const double DropY = 0.50, DropHw = 0.0175;
        public static readonly Vector2 Saucer = new Vector2(0.108f, 0.61f);
        public const double SaucerHold = 0.9, RampV = 1.05, RampT = 1.15;
        public static readonly Vector2 RampOut = new Vector2(0.0625f, 0.33f);
        public static readonly double[] Lanes = { 0.15, 0.238, 0.326 };
        public const double LaneY = 0.935, BallSave = 8.0, MbSave = 12.0, KickV = 3.1;

        // ---- enums (:76, :84, :96, :100) as ints, like GDScript
        public const int S_LANE0 = 0, S_LANE1 = 1, S_LANE2 = 2, S_INL = 3, S_INR = 4, S_OUTL = 5, S_OUTR = 6, S_ORBIT = 7,
            S_RAMP = 8, S_SHOOT = 9, S_KICK = 10, S_SAUCER = 11;
        public const int P_IDLE = 0, P_PLAY = 1, P_BONUS = 2, P_OVER = 3;
        public const int M_NONE = 0, M_SKILL = 1, M_JACKPOT = 2, M_MULTIBALL = 3, M_SAVED = 4, M_EXTRA = 5, M_EXTRA_LIT = 6,
            M_BBQ = 7, M_KICK_LIT = 8, M_KICKBACK = 9, M_LOCK_LIT = 10, M_LOCKED = 11, M_MISSION = 12, M_MISSION_DONE = 13,
            M_RANK = 14, M_DANGER = 15, M_TILT = 16, M_PRIZE = 17, M_RAMP = 18, M_ORBIT = 19, M_SHOOT_AGAIN = 20, M_BONUS = 21,
            M_GAME_OVER = 22, M_BUNS = 23;
        public const int E_FLIP = 0, E_FLIP_DOWN = 1, E_BUMP = 2, E_SLING = 3, E_DROP = 4, E_DROP_BANK = 5, E_LANE = 6,
            E_LANES = 7, E_SKILL = 8, E_ORBIT = 9, E_RAMP_IN = 10, E_RAMP_OUT = 11, E_RAMP_FAIL = 12, E_SAUCER = 13, E_EJECT = 14,
            E_LOCK = 15, E_MULTIBALL = 16, E_JACKPOT = 17, E_KICKBACK = 18, E_DRAIN = 19, E_SAVE = 20, E_EXTRA = 21,
            E_MISSION = 22, E_MISSION_DONE = 23, E_TILT = 24, E_DANGER = 25, E_NUDGE = 26, E_LAUNCH = 27, E_PRIZE = 28,
            E_BONUS_TICK = 29, E_GAME_OVER = 30, E_START = 31, E_WALL = 32, E_INLANE = 33, E_OUTLANE = 34, E_RANK = 35,
            E_SHOOT_AGAIN = 36;

        /// <summary>:77-81 SENSORS rows [x, y, r, id].</summary>
        public static readonly double[][] Sensors =
        {
            new[] { 0.15, LaneY, 0.013, S_LANE0 }, new[] { 0.238, LaneY, 0.013, S_LANE1 }, new[] { 0.326, LaneY, 0.013, S_LANE2 },
            new[] { 0.0625, 0.28, 0.014, S_INL }, new[] { 0.4135, 0.28, 0.014, S_INR }, new[] { 0.0275, 0.24, 0.014, S_OUTL },
            new[] { 0.4485, 0.24, 0.014, S_OUTR }, new[] { 0.0425, 0.56, 0.02, S_ORBIT }, new[] { 0.395, 0.655, 0.03, S_RAMP },
            new[] { LaneCx, 0.86, 0.03, S_SHOOT }, new[] { 0.0275, 0.085, 0.014, S_KICK }, new[] { 0.108, 0.61, 0.014, S_SAUCER },
        };
        /// <summary>:86-92 MISSIONS rows (name, what, count).</summary>
        public static readonly (string Name, string What, int Count)[] Missions =
        {
            ("LIGHT THE COALS", "POP BUMPERS", 12), ("FLIP THE BUNS", "DROP TARGETS", 5), ("ORBIT THE YARD", "ORBITS", 2),
            ("SKY RAMP RUN", "RAMPS", 2), ("HIT THE LANES", "TOP LANES", 4),
        };
        /// <summary>:93 RANKS.</summary>
        public static readonly string[] Ranks = { "BACKYARD ROOKIE", "LAWN RANGER", "PATIO PILOT", "GRILL SERGEANT", "PITMASTER", "SPACE CHEF", "COSMIC GRILLMASTER" };

        // ---- static geometry (:105-111), built once by BuildGeometry
        /// <summary>:105 segs, stride 7: ax ay bx by e kind id (kind 0 wall, 1 rubber, 2 sling face, 3 one-way gate).</summary>
        public static readonly List<double> Segs = new List<double>();
        /// <summary>:106 circs, stride 5: cx cy r e kind/id (-1 post, &gt;= 0 bumper index).</summary>
        public static readonly List<double> Circs = new List<double>();
        /// <summary>:107 grid: cell -&gt; refs (segment i, or -(circle j) - 1).</summary>
        public static readonly List<List<int>> Grid = new List<List<int>>();
        public const double Cell_ = 0.05;   // :108 CELL (named Cell_ because Cell is the function)
        public const int GW = 11, GH = 23;   // :109-110

        // ---- state (:114-174), in STATE order (:176-180)
        public long Tick;
        public double[] Bx = new double[MaxBalls], By = new double[MaxBalls], Vx = new double[MaxBalls], Vy = new double[MaxBalls];
        /// <summary>0 none, 1 free, 2 held in the saucer, 3 on the ramp.</summary>
        public int[] Bst = new int[MaxBalls];
        public double[] Bt = new double[MaxBalls];
        public int[] Bsen = new int[MaxBalls];
        public double[] Bstill = new double[MaxBalls];
        public double[] Fa = { FlRest, FlRest };
        public double[] Fw = { 0.0, 0.0 };
        public double Pull;
        public int PrevIn;
        public int Phase = P_IDLE;
        public long Score;
        public int BallN;
        public int BallsPer = 3;
        public int ShootAgain;
        public bool ExtraLit, ExtraGot;
        public double SaveT, SaveArmed;
        public int SkillLane = -1;
        public double SkillT;
        public int LanesBits;   // GDScript `lanes` (renamed: Lanes is the constant table)
        public long Bonus;
        public int BonusX = 1;
        public int DropsBits;   // GDScript `drops` (renamed: Drops is the constant table)
        public double DropReset;
        public int Banks;
        public bool KickLit;
        public double KickT;
        public bool LockLit;
        public int Locked;
        public bool Multiball;
        public int Jackpots;
        public int Mission = -1;
        public int MissionSel;
        public int MissionN;
        public int MissionsDone;
        public int Rank;
        public bool Tilted;
        public int TiltWarn;
        public double LastNudge = -100.0;
        public int Ejects;
        public double EjectT;
        public double ServeT = -1.0;
        public bool AutoLaunch;
        public double BonusT;
        public long BonusShown;
        public int Msg = M_NONE;
        public int MsgArg;
        public double MsgT;
        public long Rng = 1;
        public long[] Prizes = new long[0];
        public int PrizeGot;
        public int Orbits, Ramps, Bumps;
        /// <summary>lamp flashes: 0-2 bumpers, 3 slings, 4 saucer, 5 ramp, 6 orbit, 7 jackpot.</summary>
        public double[] Flash = new double[8];
        /// <summary>:174 stats (labs: feature counts this game). Not part of STATE.</summary>
        public GdDict<string, long> Stats = new GdDict<string, long>();
        /// <summary>:182 ev: events (kind, arg) from the last step. Not part of STATE.</summary>
        public List<(int Kind, int Arg)> Ev = new List<(int Kind, int Arg)>();
        /// <summary>:183 quiet (resimulating: no events).</summary>
        public bool Quiet;

        /// <summary>:186-195 _init: builds the geometry (the arrays above are already sized).</summary>
        public PinballSim() { BuildGeometry(); }

        static bool _built;   // :111

        /// <summary>:200-205 to_array: the STATE values in STATE order. Ints as long, floats as double, bools as bool,
        /// packed arrays as copies (double[] / int[] / long[]).</summary>
        public List<object?> ToArray()
        {
            return new List<object?>
            {
                Tick, (double[])Bx.Clone(), (double[])By.Clone(), (double[])Vx.Clone(), (double[])Vy.Clone(), (int[])Bst.Clone(),
                (double[])Bt.Clone(), (int[])Bsen.Clone(), (double[])Bstill.Clone(), (double[])Fa.Clone(), (double[])Fw.Clone(),
                Pull, (long)PrevIn, (long)Phase, Score, (long)BallN, (long)BallsPer, (long)ShootAgain, ExtraLit, ExtraGot, SaveT,
                SaveArmed, (long)SkillLane, SkillT, (long)LanesBits, Bonus, (long)BonusX, (long)DropsBits, DropReset, (long)Banks,
                KickLit, KickT, LockLit, (long)Locked, Multiball, (long)Jackpots, (long)Mission, (long)MissionSel, (long)MissionN,
                (long)MissionsDone, (long)Rank, Tilted, (long)TiltWarn, LastNudge, (long)Ejects, EjectT, ServeT, AutoLaunch, BonusT,
                BonusShown, (long)Msg, (long)MsgArg, MsgT, Rng, (long[])Prizes.Clone(), (long)PrizeGot, (long)Orbits, (long)Ramps,
                (long)Bumps, (double[])Flash.Clone(),
            };
        }

        static long L(object? o) => o is long l ? l : o is bool b ? (b ? 1 : 0) : (long)Convert.ToDouble(o);
        static double D(object? o) => o is double d ? d : Convert.ToDouble(o);
        static bool B(object? o) => o is bool b ? b : L(o) != 0;
        static double[] DA(object? o)
        {
            if (o is double[] a) return (double[])a.Clone();
            var l = (IList<object?>)o!;
            var r = new double[l.Count];
            for (int i = 0; i < r.Length; i++) r[i] = D(l[i]);
            return r;
        }
        static int[] IA(object? o)
        {
            if (o is int[] a) return (int[])a.Clone();
            var l = (IList<object?>)o!;
            var r = new int[l.Count];
            for (int i = 0; i < r.Length; i++) r[i] = (int)L(l[i]);
            return r;
        }
        static long[] LA(object? o)
        {
            if (o is long[] a) return (long[])a.Clone();
            var l = (IList<object?>)o!;
            var r = new long[l.Count];
            for (int i = 0; i < r.Length; i++) r[i] = L(l[i]);
            return r;
        }

        /// <summary>:208-211 from_array: sets the first min(a.Count, 60) STATE fields. Values are loose (long, double,
        /// bool, or List&lt;object?&gt; for the arrays, as JSON gives them); convert each to the field's type.</summary>
        public void FromArray(IReadOnlyList<object?> a)
        {
            int n = Math.Min(a.Count, 60);
            for (int i = 0; i < n; i++)
            {
                object? v = a[i];
                switch (i)
                {
                    case 0: Tick = L(v); break;
                    case 1: Bx = DA(v); break;
                    case 2: By = DA(v); break;
                    case 3: Vx = DA(v); break;
                    case 4: Vy = DA(v); break;
                    case 5: Bst = IA(v); break;
                    case 6: Bt = DA(v); break;
                    case 7: Bsen = IA(v); break;
                    case 8: Bstill = DA(v); break;
                    case 9: Fa = DA(v); break;
                    case 10: Fw = DA(v); break;
                    case 11: Pull = D(v); break;
                    case 12: PrevIn = (int)L(v); break;
                    case 13: Phase = (int)L(v); break;
                    case 14: Score = L(v); break;
                    case 15: BallN = (int)L(v); break;
                    case 16: BallsPer = (int)L(v); break;
                    case 17: ShootAgain = (int)L(v); break;
                    case 18: ExtraLit = B(v); break;
                    case 19: ExtraGot = B(v); break;
                    case 20: SaveT = D(v); break;
                    case 21: SaveArmed = D(v); break;
                    case 22: SkillLane = (int)L(v); break;
                    case 23: SkillT = D(v); break;
                    case 24: LanesBits = (int)L(v); break;
                    case 25: Bonus = L(v); break;
                    case 26: BonusX = (int)L(v); break;
                    case 27: DropsBits = (int)L(v); break;
                    case 28: DropReset = D(v); break;
                    case 29: Banks = (int)L(v); break;
                    case 30: KickLit = B(v); break;
                    case 31: KickT = D(v); break;
                    case 32: LockLit = B(v); break;
                    case 33: Locked = (int)L(v); break;
                    case 34: Multiball = B(v); break;
                    case 35: Jackpots = (int)L(v); break;
                    case 36: Mission = (int)L(v); break;
                    case 37: MissionSel = (int)L(v); break;
                    case 38: MissionN = (int)L(v); break;
                    case 39: MissionsDone = (int)L(v); break;
                    case 40: Rank = (int)L(v); break;
                    case 41: Tilted = B(v); break;
                    case 42: TiltWarn = (int)L(v); break;
                    case 43: LastNudge = D(v); break;
                    case 44: Ejects = (int)L(v); break;
                    case 45: EjectT = D(v); break;
                    case 46: ServeT = D(v); break;
                    case 47: AutoLaunch = B(v); break;
                    case 48: BonusT = D(v); break;
                    case 49: BonusShown = L(v); break;
                    case 50: Msg = (int)L(v); break;
                    case 51: MsgArg = (int)L(v); break;
                    case 52: MsgT = D(v); break;
                    case 53: Rng = L(v); break;
                    case 54: Prizes = LA(v); break;
                    case 55: PrizeGot = (int)L(v); break;
                    case 56: Orbits = (int)L(v); break;
                    case 57: Ramps = (int)L(v); break;
                    case 58: Bumps = (int)L(v); break;
                    case 59: Flash = DA(v); break;
                }
            }
        }

        /// <summary>:232-234 _sin: the 9th-order Taylor series (only * and +).</summary>
        public static double Sin(double x)
        {
            double x2 = x * x;
            return x * (1.0 - x2 / 6.0 * (1.0 - x2 / 20.0 * (1.0 - x2 / 42.0 * (1.0 - x2 / 72.0 * (1.0 - x2 / 110.0)))));
        }

        /// <summary>:237-239 _cos.</summary>
        public static double Cos(double x)
        {
            double x2 = x * x;
            return 1.0 - x2 / 2.0 * (1.0 - x2 / 12.0 * (1.0 - x2 / 30.0 * (1.0 - x2 / 56.0 * (1.0 - x2 / 90.0 * (1.0 - x2 / 132.0)))));
        }

        /// <summary>:242-251 rand_i: the xorshift in the state (Rng); returns x % max(1, n) (C# % like GDScript).</summary>
        public int RandI(int n)
        {
            long x = Rng;
            x ^= (x << 13) & 0xffffffffL;
            x ^= x >> 17;
            x ^= (x << 5) & 0xffffffffL;
            x &= 0xffffffffL;
            if (x == 0)
                x = 0x1234567;
            Rng = x;
            return (int)(x % Math.Max(1, n));
        }

        static void Seg(double ax, double ay, double bx, double by, double e = 0.45, int kind = 0, int id = 0)
        {
            Segs.Add(ax); Segs.Add(ay); Segs.Add(bx); Segs.Add(by); Segs.Add(e); Segs.Add(kind); Segs.Add(id);
        }

        static void Poly(Vector2[] pts, double e = 0.45, int kind = 0)
        {
            for (int i = 0; i < pts.Length - 1; i++)
                Seg(pts[i].X, pts[i].Y, pts[i + 1].X, pts[i + 1].Y, e, kind);
        }

        static void Post(double x, double y, double r, double e = 0.6, int id = -1)
        {
            Circs.Add(x); Circs.Add(y); Circs.Add(r); Circs.Add(e); Circs.Add(id);
        }

        /// <summary>:270-271 mx: mirror a left-side x to the right side.</summary>
        public static double Mx(double x) => 0.476 - x;

        /// <summary>:274-346 build_geometry (once; also _seg :256, _poly :260, _post :265, _add_box :349-354 as private
        /// helpers). The arch points use Vector2 (float32) math: c + Vector2(-_sin(a), _cos(a)) * rr.</summary>
        public static void BuildGeometry()
        {
            if (_built)
                return;
            _built = true;
            Seg(0.01, -0.1, 0.01, 0.84);
            Seg(LaneX1, -0.1, LaneX1, 0.84);
            Seg(LaneX0, -0.1, LaneX0, 0.80);
            Post(LaneX0, 0.80, 0.003, 0.4);
            var arch = new Vector2[33];
            var c = new Vector2(0.255f, 0.84f);
            double rr = 0.245;
            for (int i = 0; i < 33; i++)
            {
                double a = Math.PI * (double)i / 32.0 - Math.PI * 0.5;
                arch[i] = c + new Vector2((float)-Sin(a), (float)Cos(a)) * (float)rr;
            }
            Poly(arch, 0.35);
            Seg(LaneX0, 0.80, LaneX1, 0.825, 0.3, 3, 0);
            Seg(LaneX0, PlungerY, LaneX1, PlungerY, 0.2);
            foreach (double gx in new[] { 0.106, 0.194, 0.282, 0.37 })
            {
                Seg(gx, 0.905, gx, 0.975, 0.4);
                Post(gx, 0.905, 0.0045, 0.55);
            }
            Seg(0.075, 0.43, 0.075, 0.795, 0.4);
            Post(0.075, 0.43, 0.006, 0.6);
            Post(0.075, 0.795, 0.006, 0.5);
            Seg(0.01, 0.835, 0.075, 0.795, 0.3, 3, 1);
            for (int side = 0; side < 2; side++)
            {
                int sd = side;
                Func<double, double> f = x => sd == 0 ? x : Mx(x);
                Seg(f(0.045), 0.0, f(0.045), 0.33, 0.4);
                Post(f(0.045), 0.33, 0.005, 0.65);
                Seg(f(0.045), 0.21, f(0.131), 0.152, 0.35);
                double ax = f(0.082);
                double cx = f(0.127);
                Seg(ax, 0.31, ax, 0.236, 0.5, 1);
                Seg(ax, 0.236, cx, 0.207, 0.5, 1);
                Seg(ax, 0.31, cx, 0.207, 0.6, 2, side);
                Post(ax, 0.31, 0.007, 0.6);
                Post(cx, 0.207, 0.007, 0.6);
                Post(ax, 0.236, 0.006, 0.5);
            }
            Post(Drops[0] - DropHw - 0.004, DropY, 0.006, 0.5);
            Post(Drops[2] + DropHw + 0.004, DropY, 0.006, 0.5);
            Seg(0.355, 0.56, 0.355, 0.70, 0.4);
            Seg(0.435, 0.42, 0.435, 0.70, 0.4);
            Seg(0.355, 0.70, 0.435, 0.70, 0.3);
            Seg(0.355, 0.70, LaneX0, 0.745, 0.3);
            Seg(0.435, 0.42, LaneX0, 0.48, 0.4);
            Post(0.355, 0.56, 0.006, 0.6);
            Post(0.435, 0.42, 0.006, 0.6);
            Poly(new[] { new Vector2(0.087f, 0.60f), new Vector2(0.09f, 0.625f), new Vector2(0.108f, 0.634f), new Vector2(0.126f, 0.626f) }, 0.3);
            for (int i = 0; i < Bumpers.Length; i++)
                Post(Bumpers[i].X, Bumpers[i].Y, BumperR, 0.6, i);
            Grid.Clear();
            for (int k = 0; k < GW * GH; k++)
                Grid.Add(new List<int>());
            double m = R + 0.012;
            for (int i = 0; i < Segs.Count / 7; i++)
            {
                int o = i * 7;
                AddBox(Math.Min(Segs[o], Segs[o + 2]) - m, Math.Min(Segs[o + 1], Segs[o + 3]) - m,
                    Math.Max(Segs[o], Segs[o + 2]) + m, Math.Max(Segs[o + 1], Segs[o + 3]) + m, i);
            }
            for (int j = 0; j < Circs.Count / 5; j++)
            {
                int o = j * 5;
                double r2 = Circs[o + 2] + m;
                AddBox(Circs[o] - r2, Circs[o + 1] - r2, Circs[o] + r2, Circs[o + 1] + r2, -j - 1);
            }
        }

        static int Clampi(long v, int lo, int hi) => v < lo ? lo : (v > hi ? hi : (int)v);

        static void AddBox(double x0, double y0, double x1, double y1, int refId)
        {
            int gy0 = Clampi((long)Math.Floor((y0 + 0.1) / Cell_), 0, GH - 1), gy1 = Clampi((long)Math.Floor((y1 + 0.1) / Cell_), 0, GH - 1);
            int gx0 = Clampi((long)Math.Floor(x0 / Cell_), 0, GW - 1), gx1 = Clampi((long)Math.Floor(x1 / Cell_), 0, GW - 1);
            for (int gy = gy0; gy <= gy1; gy++)
                for (int gx = gx0; gx <= gx1; gx++)
                    Grid[gy * GW + gx].Add(refId);
        }

        /// <summary>:357-358 _cell.</summary>
        public static int Cell(double x, double y)
            => Clampi((long)Math.Floor((y + 0.1) / Cell_), 0, GH - 1) * GW + Clampi((long)Math.Floor(x / Cell_), 0, GW - 1);

        /// <summary>:362-366 flip_tip (Vector2 math: float32).</summary>
        public static Vector2 FlipTip(int side, double a)
        {
            Vector2 p = Pivots[side];
            double s = side == 0 ? 1.0 : -1.0;
            return p + new Vector2((float)(s * Cos(a)), (float)Sin(a)) * (float)FlLen;
        }

        /// <summary>:1204-1215 fmt: 1234567 -&gt; "1,234,567".</summary>
        public static string Fmt(long n)
        {
            string s = Math.Abs(n).ToString(System.Globalization.CultureInfo.InvariantCulture);
            string output = "";
            int k = 0;
            for (int i = s.Length - 1; i >= 0; i--)
            {
                output = s[i] + output;
                k += 1;
                if (k % 3 == 0 && i > 0)
                    output = "," + output;
            }
            return (n < 0 ? "-" : "") + output;
        }
    }
}
