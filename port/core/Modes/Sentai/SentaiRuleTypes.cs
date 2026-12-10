using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Sentai;

namespace SmuckoDome.Core.Modes.Sentai
{
    // games/sentai/game.gd, the server rules (port/PHASE4.md Sentai, groups A0-A4 and B1-B8). The city generator is
    // Core/Sentai/SentaiProcgen. Golden data: port/golden/sentai_rules (tools/port_export/sentai_rules.gd) and
    // port/golden/sentai_squad (tools/port_export/sentai_squad.gd).
    //
    // How it maps: one SentaiState is the mode's server state (K, SQ, HR, the city, the clocks, the stats) plus the
    // engine's view the rules read and write (the player bodies, the inputs, the roster, the round machine's phase and
    // ITs). SentaiRules (static, partial) holds game.gd's functions. Everything the rules send to the screens
    // (_fx_all: captions, sounds, effects, the flattened list, the state message) and the engine calls they make
    // (a body's knock, a building shown up/down, an announcement, a respawn, the end of the round) go to
    // SentaiState.Calls in order; the engine (Unity: SentaiMode.Server, card P4-SEN-17) drains it every tick.

    /// <summary>A player body as the rules see it (game.players_by_peer[pid]; player.gd). The engine copies the physics
    /// fields in before a tick (Pos, Vel, Knocked, AirT, AimFlat) and back out after (Pos, Vel, LastV, AngVel,
    /// Knocked, Freeze: frozen kinematic, ButtonMask, FaceAim, GrabImmune, Frozen, Facing, and SnapYaw when set).</summary>
    public sealed class SentaiBody
    {
        public int Pid;
        public string PName = "";
        public Vector3 Pos;
        public Vector3 Vel;
        /// <summary>player.gd last_v (the body's own "hit hard" check).</summary>
        public Vector3 LastV;
        public Vector3 AngVel;
        public Vector3 AimFlat = new Vector3(0, 0, -1);
        public Vector3 Facing = new Vector3(0, 0, -1);
        public double Knocked;
        /// <summary>freeze (always with FREEZE_MODE_KINEMATIC here: parked inside a giant or the robot).</summary>
        public bool Freeze;
        public long ButtonMask = -1;
        public bool FaceAim;
        public double GrabImmune;
        /// <summary>The bench / pose freeze (round_mode _bench_tick).</summary>
        public bool Frozen;
        /// <summary>player.gd _air_t: seconds off the ground.</summary>
        public double AirT;
        /// <summary>game.gd:1472 an attack snapped the body round: global_basis = Basis(UP, SnapYaw). -99 = never.</summary>
        public double SnapYaw = -99.0;
    }

    /// <summary>An input frame (game.inputs[pid]): m, r, a (null when the frame has none), b.</summary>
    public sealed class SentaiInput
    {
        public Vector2 M;
        public Vector2 R;
        public Vector3? A;
        public int B;
    }

    /// <summary>Net.players[pid]: the roster name and the --bot flag.</summary>
    public sealed class SentaiNetPlayer
    {
        public string Name = "";
        public bool Bot;
    }

    /// <summary>One building of the city (game.gd:514): footprint centre P, size S, value V, hit points (Hp, Hp0 the
    /// start), Up (standing) and CrushT (the last crush, null = never).</summary>
    public sealed class SentaiCityBuilding
    {
        public Vector3 P;
        public Vector3 S;
        public double V;
        public int Hp;
        public int Hp0;
        public bool Up = true;
        public double? CrushT;
    }

    /// <summary>A kaiju (game.gd:777-780 K[pid]). St: 0 human size, 1 growing, 2 giant, 3 on its knees, 4 defeated,
    /// 5 falling and rising as the final form. Wind: 1 claw, 2 sneeze, 3 body slam, 4 sweeping beam, 5 tail sweep.</summary>
    public sealed class SentaiKaiju
    {
        public int St;
        public double T;
        public double Hp;
        public double HpMax;
        public int Form;
        public double Grow;
        public Vector3 Pos;
        public double Yaw;
        public double[] Cd = new double[3];
        public int Sq;
        public int Nm;
        public int N;
        public int Sw;
        public int Br;
        public int Sl;
        public bool ByHp;
        public int Fin;
        public int Wind;
        public double WindT;
        public double WindLen = 1.0;
        public double BeamT = -1.0;
        public double BeamA;
        public int BeamN;
        public double Air;
        public int Jn;
        public double LaunchCd;
        public double Mood;
        public double Pt;
        /// <summary>k.get("wade", 0.0)</summary>
        public double Wade;
        /// <summary>k.get("bmode", "wreck") (the bot's plan; "" = never set, reads as "wreck").</summary>
        public string BMode = "";
        /// <summary>k.get("bmode_t", -99.0)</summary>
        public double BModeT = -99.0;
    }

    /// <summary>A hero (game.gd:785-788 _new_hero).</summary>
    public sealed class SentaiHero
    {
        public int Sq;
        public int Ci;
        public double PoseCd;
        public double PoseT;
        public double Cd;
        public double Sp;
        public bool SpMax;
        public int Chain;
        public double ChainT = -9.0;
        public double ComboT = -9.0;
        public double HitT = -9.0;
        public double SpT = -9.0;
        public double Hold = -1.0;
        public int Mv;
        public int MvN;
        public double Inv;
        public double RollT;
        public double RollCd;
        public Vector3 RollD;
        public double DiveT;
        public double BlastCd;
        public double KoT;
        public bool Flung;
        public double FaceT;
        public double HeavyCd;
        /// <summary>h.get("ow_t", -9.0): the last "ow" sound.</summary>
        public double OwT = -9.0;
        /// <summary>h["posed_at"] (null = never posed).</summary>
        public double? PosedAt;
        /// <summary>h.has("called"): the roll call was shouted.</summary>
        public bool Called;
    }

    /// <summary>A squad and its robot (game.gd:814-819 _new_squad). St: 0 on foot, 1 assembling, 2 the robot,
    /// 3 the FINAL ATTACK. Open: 0, 1 the GATTAI window, 2 the FINAL ATTACK window.</summary>
    public sealed class SentaiSquad
    {
        public List<int> Ids = new List<int>();
        public int St;
        public double T;
        public double Hp = SentaiRules.RobotHp;
        public Vector3 Pos;
        public double Yaw;
        public double Yoff;
        public double Lean;
        public GdDict<string, int> Slots = new GdDict<string, int>();
        public GdDict<string, int> Pc = new GdDict<string, int>();
        public GdDict<string, bool> Block = new GdDict<string, bool>();
        public GdDict<string, double> Cd = new GdDict<string, double>();
        public GdDict<int, double> Press = new GdDict<int, double>();
        public int Open;
        public double OpenT;
        public double Ccd;
        public double Trip;
        public double Stag;
        public GdDict<string, double> LastArm = new GdDict<string, double> { ["arm_l"] = -9.0, ["arm_r"] = -9.0 };
        public GdDict<string, double> Aw = new GdDict<string, double>();
        public GdDict<string, double> Act = new GdDict<string, double>();
        public double Walk;
        public double DownT;
        public bool Forced;
        public bool Sup;
        public double SupT;
        public double BurstT = -99.0;
        public double TeamT = -99.0;
        public double TeamPose = -9.0;
        public Vector2 Vel;
        public double Yv;
        public GdDict<string, double> BlkT = new GdDict<string, double>();
        public double Gauge;
        public double BustT = -1.0;
        public bool BustHit;
        public double ParryT = -9.0;
        /// <summary>s.get("bust_by", 0)</summary>
        public int BustBy;
        /// <summary>s.get("fin_target", 0)</summary>
        public int FinTarget;
    }

    /// <summary>A wind-up that lands later (game.gd:276 _pend): [seconds left, kaiju pid, what].</summary>
    public sealed class SentaiPend
    {
        public double T;
        public int Id;
        public string What = "";
    }

    /// <summary>A sound later (game.gd:2672 _later): [seconds left, event, where (null = interface), size, pitch].</summary>
    public sealed class SentaiLater
    {
        public double T;
        public string Ev = "";
        public Vector3? At;
        public double Size;
        public double Pitch;
    }

    /// <summary>What a SentaiCall is. Cap / Snd / Fx / FlatAll / St are the _fx_all messages (_c_cap, _c_snd, _c_fx,
    /// _c_flat_all, _c_st: every screen); the rest are engine calls.</summary>
    public enum SentaiCallKind
    {
        /// <summary>_c_cap(Text, Sub, Color, Vo)</summary>
        Cap,
        /// <summary>_c_snd(Text = event, A = at, Size, Pitch, Flag = ui)</summary>
        Snd,
        /// <summary>_c_fx(Text = kind, A, B, Color, Size, Sub = word)</summary>
        Fx,
        /// <summary>_c_flat_all(Ids)</summary>
        FlatAll,
        /// <summary>_c_st(State)</summary>
        St,
        /// <summary>_show_building(I, Flag = up, Anim)</summary>
        Show,
        /// <summary>body Pid .knock(T)</summary>
        Knock,
        /// <summary>game.announce(Text, Flag = big)</summary>
        Say,
        /// <summary>respawn(body Pid, A)</summary>
        Respawn,
        /// <summary>round_mode end_round(Ids) (super.end_round)</summary>
        End,
        /// <summary>round_mode on_player_left(Pid) (super.on_player_left)</summary>
        Left,
        /// <summary>round_mode _pick_its() (Ids = the ITs it picked)</summary>
        PickIts,
    }

    public sealed class SentaiCall
    {
        public SentaiCallKind Kind;
        public string Text = "";
        public string Sub = "";
        public string Vo = "";
        public Rgba Color;
        public Vector3 A;
        public Vector3 B;
        public double Size = 1.0;
        public double Pitch = 1.0;
        public bool Flag;
        public bool Anim;
        public int Pid;
        public int I;
        public double T;
        public List<int>? Ids;
        public SentaiStateMsg? State;
    }

    /// <summary>One kaiju row of the state message (game.gd:2606-2609).</summary>
    public sealed class SentaiKaijuRow
    {
        public int Pid, St;
        public double HpShare, Grow, Yaw;
        public int Sw, Br;
        public string Name = "";
        public int Sl;
        public double T;
        public int Nm, Form, Wind;
        public double WindP;
        /// <summary>-9 when no beam.</summary>
        public double BeamA;
        public bool Air;
        public int Phase, Sq;
    }

    /// <summary>One squad row of the state message (game.gd:2628-2632).</summary>
    public sealed class SentaiSquadRow
    {
        public int St;
        public double HpShare;
        public Vector3 Pos;
        public double Face, Lean;
        public List<int> Slots = new List<int>();
        public List<int> Pcs = new List<int>();
        public List<bool> Blk = new List<bool>();
        public int Open;
        /// <summary>[pid, colour html, pressed in the window]</summary>
        public List<(int Pid, string Color, bool In)> Pips = new List<(int, string, bool)>();
        public double T, Walk;
        public int Sup;
        public double SupP, Gauge, BustT, SinceParry, Fwd;
    }

    /// <summary>One hero row of the state message (game.gd:2638-2639): squad, colour, special armed, MAX, move kind,
    /// move number, heavy charge (-1 none), invulnerable.</summary>
    public sealed class SentaiHeroRow
    {
        public int Sq, Ci;
        public bool Armed, Max;
        public int Mv, MvN;
        public double Charge;
        public bool Inv;
    }

    /// <summary>The 15 Hz state message (_send_state, _c_st): kaiju, squads, heroes, city share, target, round time,
    /// beat, phase, burning.</summary>
    public sealed class SentaiStateMsg
    {
        public List<SentaiKaijuRow> K = new List<SentaiKaijuRow>();
        public List<SentaiSquadRow> S = new List<SentaiSquadRow>();
        public GdDict<int, SentaiHeroRow> H = new GdDict<int, SentaiHeroRow>();
        public double Ct, Tg, Rt, Bt;
        public string Ph = "";
        public bool Bn;
    }

    /// <summary>The server state of one Sentai match, and the engine's view the rules use.</summary>
    public sealed class SentaiState
    {
        // ---- engine view (round machine, roster, bodies, inputs)
        /// <summary>Godot's global generator (randi / randf / randf_range / shuffle in game.gd).</summary>
        public GodotGlobalRandom Rng = new GodotGlobalRandom(0);
        /// <summary>game.players_by_peer, in spawn order (mode players() / everyone() iterate it).</summary>
        public GdDict<int, SentaiBody> Bodies = new GdDict<int, SentaiBody>();
        public GdDict<int, SentaiInput> Inputs = new GdDict<int, SentaiInput>();
        public GdDict<int, SentaiNetPlayer> NetPlayers = new GdDict<int, SentaiNetPlayer>();
        public string Lab = "";
        public string Phase = "play";
        public int RoundN = 1;
        public double PhaseT;
        public List<int> Its = new List<int>();
        public List<int> LastWinners = new List<int>();
        public List<int> WasIt = new List<int>();
        /// <summary>round_mode it_turns (static: the whole session).</summary>
        public GdDict<string, long> ItTurns = new GdDict<string, long>();
        /// <summary>is_away(pid) (the pre-match screen's AWAY).</summary>
        public HashSet<int> Away = new HashSet<int>();
        /// <summary>round_mode _pick_its() (sets Its and ItTurns): the engine's round machine.</summary>
        public Action<SentaiState>? PickIts;
        /// <summary>round_mode _bench_tick() (super._bench_tick: the countdown freeze, the bench): the engine's round
        /// machine. SentaiRules.BenchTick calls it first.</summary>
        public Action<SentaiState>? BaseBenchTick;
        /// <summary>round_mode end_round(winners) (super.end_round: scores, results, phase "post"). SentaiRules.EndRound
        /// logs an End call, then calls it; null = just Phase "post" and LastWinners (what the state message needs).</summary>
        public Action<SentaiState, List<int>>? BaseEndRound;
        /// <summary>BotBrain.skill(pid).</summary>
        public Func<int, double> BotSkill = _ => 0.5;
        public List<SentaiCall> Calls = new List<SentaiCall>();

        // ---- the city (every peer builds it; the server's copy has no nodes)
        public List<SentaiCityBuilding> City = new List<SentaiCityBuilding>();
        public double CityTotal;
        public SentaiLayout? Layout;
        public long LevelSeed = -1;

        // ---- game.gd:262-294 server state
        public GdDict<int, SentaiKaiju> K = new GdDict<int, SentaiKaiju>();
        public List<SentaiSquad> SQ = new List<SentaiSquad>();
        public GdDict<int, SentaiHero> HR = new GdDict<int, SentaiHero>();
        public GdDict<int, int> Prev = new GdDict<int, int>();
        public double Now;
        public double Flat;
        public List<int> FlatList = new List<int>();
        public double SendT;
        /// <summary>Filler bot pids (game.gd _fill_to: engine side).</summary>
        public List<int> Fill = new List<int>();
        public bool LabHostBot;
        public double Ending = -1.0;
        public List<int> EndIds = new List<int>();
        public double BurnT;
        public bool Burning;
        public List<SentaiPend> Pend = new List<SentaiPend>();
        public List<SentaiLater> Later = new List<SentaiLater>();

        // stats (awards), in "who got there first" order (mode.gd bump)
        public GdDict<int, double> Dealt = new GdDict<int, double>();
        public GdDict<int, double> Poses = new GdDict<int, double>();
        public GdDict<int, double> Collateral = new GdDict<int, double>();
        public GdDict<int, double> Smashed = new GdDict<int, double>();
        public GdDict<int, double> Trips = new GdDict<int, double>();
        public GdDict<int, double> Finishers = new GdDict<int, double>();
        public GdDict<int, double> Combos = new GdDict<int, double>();
        public GdDict<int, double> Specials = new GdDict<int, double>();
        public GdDict<int, double> Flung = new GdDict<int, double>();

        /// <summary>The last state message this peer got (_cl; prompt_for reads it).</summary>
        public SentaiStateMsg? Cl;
        public bool Repick;
        public int Repicks;
        public int Kept;
        public List<int> PickedFrom = new List<int>();
        public bool QuietSetup;
        public GdDict<int, bool> LabPeople = new GdDict<int, bool>();
        public double LabDmg = 1.0;
        /// <summary>Bot routes: pid -> (time picked, waypoint).</summary>
        public GdDict<int, (double T, Vector3 At)> Routes = new GdDict<int, (double, Vector3)>();

        // ---- lab hooks (game.gd's `if labs != null:` calls into games/sentai/labs.gd from inside the rules).
        // All null = no lab (a real match, the goldens): the rules behave exactly as without them.

        /// <summary>labs.bot_override(pid) (game.gd:2877, bot_input): consulted by BotInput once the body exists and the
        /// phase is "play" (the same point as game.gd), so it also drives RoundTick's fillers and the lab host bot.
        /// Return null = the normal bot; non-null = that frame instead (an empty SentaiInput = labs.gd's {}).</summary>
        public Func<int, SentaiInput?>? BotOverride;
        /// <summary>labs.out_of_sync(s) (game.gd:3024, _bot_hero): true = a pilot bot in the GATTAI window presses on its
        /// own 3 s cycle (spread out) instead of the beat (the sentai_combine lab).</summary>
        public Func<SentaiSquad, bool>? OutOfSync;
        /// <summary>labs.count(key) (m[key] += 1): sweeps, dodged, flat_kaiju{1,2,3} / flat_fire / flat_robot, techs,
        /// rolls, blasts, blasts_hit, heavies, heavies_hit, dives, dives_hit, juggles, launches, team_attacks, specials,
        /// collateral, busts, doubles, arm_hits, bursts, parries, blocks, robot_broke, and fx_&lt;kind&gt; (every Fx).</summary>
        public Action<string>? LabCount;
        /// <summary>labs.note(key, _now) (labs.gd keeps the first only, snapped to 0.1): fell_at, grew_at, super_at,
        /// combined_at, finisher_at.</summary>
        public Action<string, double>? LabNote;
        /// <summary>labs.m["combined_forced"] = bool(s.forced) (game.gd:2215): called at every combine right after the
        /// combined_at note, with the squad's Forced. Unlike a note it overwrites (the last combine wins), hence its own
        /// hook rather than LabNote.</summary>
        public Action<bool>? LabCombinedForced;
        /// <summary>labs != null in game.gd (any lab running). Only the sentai_net bot pose (game.gd:3073) needs it beyond
        /// the hooks themselves: set it with Lab = "sentai_net".</summary>
        public bool LabsOn;
    }

    /// <summary>game.gd's constants (76-246, 1408, 3092-3094).</summary>
    public static partial class SentaiRules
    {
        // ---- the match
        public const double MatchT = 420.0;
        public const double BurnEvery = 0.8;
        public const double HardCap = 540.0;
        public const double CityTarget = 0.7;
        public const double GrowTime = 100.0;
        public const double GrowPerCity = 0.8;
        public const double GrowAnim = 3.0;
        public const double RiseT = 5.5;
        public const double GiantY = 6.0;
        public const double GiantScale = 5.0;
        public const double FinalScale = 6.5;
        public const double FinalY = 8.0;
        public static readonly double[] SmallHp = { 1050.0, 360.0 };
        public static readonly double[] GiantHp = { 1300.0, 100.0 };
        public static readonly double[] FinalHp = { 1100.0, 90.0 };
        public const double PersonW = 0.55;
        public static readonly double[][] Tire = { new[] { 45.0, 12.0 }, new[] { 60.0, 15.0 }, new[] { 55.0, 15.0 } };

        // ---- street fight
        public static readonly double[] Punch = { 4.0, 5.0, 6.0 };
        public const double LaunchDmg = 9.0;
        public const double LaunchUp = 9.5;
        public const double JuggleDmg = 5.0;
        public const double ChainT = 1.3;
        public const double AirT = 1.4;
        public const double PunchCd = 0.3;
        public const double PoseCd = 4.0;
        public const double PoseFreeze = 0.6;
        public const double SpecialArm = 4.0;
        public const double MaxAfter = 1.8;
        public const double SpDmg = 13.0;
        public const double SpMax = 1.6;
        public const double TeamT = 0.8;
        public const double SpTeamT = 1.5;
        public const double TeamCd = 10.0;
        public const double TeamDmg = 18.0;
        public const double TeamPoseDmg = 10.0;
        public const double SwipeCd = 0.6;
        public const double SweepCd = 3.0;
        public const double SweepWind = 0.35;
        public static readonly string[] SpecialNames = { "KICK", "SPLASH", "THUNDER", "CYCLONE", "HEART ARROW", "BUSTER" };
        public const double HeavyT = 0.3;
        public const double HeavyFull = 1.0;
        public static readonly double[] HeavyDmg = { 11.0, 24.0 };
        public const double HeavyCd = 0.6;
        public const double BlastCd = 0.38;
        public const double BlastDmg = 2.6;
        public const double BlastR = 16.0;
        public const double RollT = 0.3;
        public const double RollSpeed = 10.5;
        public const double RollCd = 0.75;
        public const double RollInv = 0.42;
        public const double DiveT = 0.55;
        public const double DiveDmg = 9.0;
        public const double TechAfter = 0.12;
        public const double TechInv = 0.6;
        public const double WakeInv = 0.7;
        /// <summary>~(2 | 4 | 8 | 256): the body's own grab / slap / use / crouch are off.</summary>
        public const long FootMask = ~(2L | 4L | 8L | 256L);
        /// <summary>MV_ANIM: move kind -> (Kenney animation, seconds shown).</summary>
        public static readonly GdDict<int, (string Anim, double T)> MvAnim = new GdDict<int, (string, double)>
        {
            [1] = ("attack-melee-right", 0.3), [2] = ("attack-melee-right", 0.3), [3] = ("attack-kick-right", 0.36),
            [4] = ("attack-swing", 0.45), [5] = ("crouch", 9.0), [6] = ("attack-swing", 0.45), [7] = ("interact-right", 0.3),
            [8] = ("crouch", 0.34), [9] = ("attack-kick-right", 0.6), [10] = ("jump", 0.35), [11] = ("attack-kick-right", 0.5),
            [12] = ("emote-yes", 0.6),
        };

        // ---- combine and robot
        public const double Beat = 1.5;
        public const double SyncWin = 1.0;
        public const double SyncWinLate = 2.0;
        public const double SyncLoosen = 12.0;
        public const double SyncForce = 20.0;
        public const double AssembleT = 3.0;
        public const double SuperT = 3.0;
        public const double CombineCd = 10.0;
        public const double RobotHp = 220.0;
        public const double RobotSpeed = 3.4;
        public const double RobotAccel = 6.0;
        public const double RobotTurn = 1.6;
        public const double RobotTurnAcc = 4.5;
        public const double TripT = 0.6;
        public const double TripStagger = 1.5;
        public const double ArmCd = 0.95;
        public const double ArmWind = 0.42;
        public const double ArmLand = 0.54;
        public const double ArmLunge = 1.1;
        public const double ArmReach = 8.5;
        public const double ArmDmg = 7.0;
        public const double ParryT = 0.35;
        public const double BlockCut = 0.4;
        public const double GaugePerDmg = 1.0 / 70.0;
        public const double BustWind = 0.9;
        public const double BustT = 1.1;
        public const double BustDmg = 30.0;
        public const double BustR = 34.0;
        public const double DoubleT = 0.45;
        public const double DoubleDmg = 10.0;
        public const double BeamCd = 2.2;
        public const double BeamDmg = 5.0;
        public const double CannonCd = 1.4;
        public const double CannonDmg = 3.0;
        public const double SuperCannon = 1.8;
        public const double SuperPow = 1.4;
        public const double BurstT = 1.0;
        public const double BurstCd = 8.0;
        public const double BurstDmg = 16.0;

        // ---- giant kaiju
        public const double GiantSpeed = 3.6;
        public const double WadeT = 1.7;
        public const double ClawCd = 1.6;
        public const double ClawWind = 0.55;
        public const double ClawDmg = 7.0;
        public const double SneezeCd = 13.0;
        public const double SneezeWind = 1.1;
        public const double SneezeDmg = 13.0;
        public const double SlamCd = 6.5;
        public const double SlamWind = 0.9;
        public const double SlamDmg = 8.0;
        public const double FinalPow = 1.35;
        public const double BeamSweepCd = 13.0;
        public const double BeamSweepWind = 1.3;
        public const double BeamSweepT = 2.0;
        public const double BeamSweepArc = 1.1;
        public const double BeamSweepR = 28.0;
        public const double BeamSweepDps = 9.0;
        public const double DownT = 8.0;
        public const double FinishMajorityAt = 4.0;
        public const double FinishAnim = 3.6;
        public const int FillTo = 6;
        public static readonly string[] FillerNames = { "Suit Actor", "Boom Mic", "Key Grip", "Stunt Double", "Extra #2", "Gaffer",
            "Script Girl", "Pyro Guy", "Cue Cards", "Craft Services", "Clapper", "Wire Guy" };

        public static readonly string[] Slots = { "head", "arm_r", "arm_l", "leg_r", "leg_l", "cannon" };
        public static readonly GdDict<string, string> SlotNames = new GdDict<string, string>
        {
            ["head"] = "HEAD", ["arm_r"] = "RIGHT ARM", ["arm_l"] = "LEFT ARM", ["leg_r"] = "RIGHT LEG", ["leg_l"] = "LEFT LEG",
            ["cannon"] = "CANNON",
        };
        /// <summary>PAL[squad % 2][colour slot]</summary>
        public static readonly Rgba[][] Pal =
        {
            new[] { new Rgba(0.92f, 0.12f, 0.1f), new Rgba(0.12f, 0.35f, 0.95f), new Rgba(1.0f, 0.82f, 0.08f), new Rgba(0.1f, 0.72f, 0.25f),
                new Rgba(1.0f, 0.45f, 0.75f), new Rgba(0.95f, 0.75f, 0.25f) },
            new[] { new Rgba(0.12f, 0.12f, 0.14f), new Rgba(0.95f, 0.95f, 0.97f), new Rgba(1.0f, 0.5f, 0.1f), new Rgba(0.55f, 0.2f, 0.85f),
                new Rgba(0.7f, 0.72f, 0.78f), new Rgba(0.95f, 0.75f, 0.25f) },
        };
        public static readonly string[][] ColorNames =
        {
            new[] { "RED", "BLUE", "YELLOW", "GREEN", "PINK", "GOLD" },
            new[] { "BLACK", "WHITE", "ORANGE", "PURPLE", "SILVER", "GOLD" },
        };
        public static readonly string[] Voice = { "red", "blue", "yellow", "green", "pink", "gold" };
        public const double RollCallP = 0.35;

        /// <summary>KAIJU: name, skin, belly, spikes.</summary>
        public static readonly (string Name, Rgba Skin, Rgba Belly, Rgba Spikes)[] Kaiju =
        {
            ("MOWGARON", new Rgba(0.3f, 0.55f, 0.22f), new Rgba(0.75f, 0.8f, 0.45f), new Rgba(0.9f, 0.85f, 0.3f)),
            ("BINBORAGON", new Rgba(0.35f, 0.38f, 0.45f), new Rgba(0.6f, 0.62f, 0.6f), new Rgba(0.2f, 0.6f, 0.3f)),
            ("SPRINKLOID", new Rgba(0.2f, 0.45f, 0.65f), new Rgba(0.6f, 0.85f, 0.95f), new Rgba(0.95f, 0.95f, 1.0f)),
            ("GNOMEGUL", new Rgba(0.75f, 0.25f, 0.2f), new Rgba(0.95f, 0.8f, 0.6f), new Rgba(0.25f, 0.4f, 0.85f)),
            ("HOSEDRA", new Rgba(0.2f, 0.6f, 0.35f), new Rgba(0.9f, 0.9f, 0.5f), new Rgba(0.95f, 0.5f, 0.1f)),
            ("GRILLGANTUA", new Rgba(0.25f, 0.22f, 0.2f), new Rgba(0.85f, 0.45f, 0.2f), new Rgba(0.95f, 0.25f, 0.1f)),
        };

        // ---- the level
        public const double FloorHalf = 40.0;
        public const double CityHalf = 30.0;
        public const double Block = 12.0;
        public static readonly Vector3 KaijuSpawn = new Vector3(0, 1, -26);
        public const double Alley = 1.2;
        public static readonly Vector3 Plaza = new Vector3(0, 1, 0);
        public const string SeedPrefix = "sentai";
        public static readonly string[] ProcgenLabs = { "sentai_procgen", "sentai_seed_net" };
        /// <summary>game.gd:1408</summary>
        public const int Crush = 5;
        /// <summary>game.gd:3092-3094</summary>
        public static readonly double[] Streets = { -30.0, -18.0, -6.0, 6.0, 18.0, 30.0 };
        public const double RouteR = 0.45;
        public const double RouteEvery = 0.4;

        // ---- round machine settings (_init 297-303)
        public const double RoundTime = HardCap;
        public const double CamDist = 9.0;
        public const double CamPitch = -25.0;
        public static readonly Vector3 SpawnCenter = Plaza;
        public const bool CountdownFreeze = true;
        public const bool QuietGo = true;

        /// <summary>_match_decided: one match = one fight.</summary>
        public static bool MatchDecided() => true;

        /// <summary>round_banner</summary>
        public static string RoundBanner() => "TEIEN SENTAI YARDRANGER";

        /// <summary>_new_hero(k, ci) (game.gd:785).</summary>
        public static SentaiHero NewHero(int k, int ci) => new SentaiHero { Sq = k, Ci = ci };

        /// <summary>_new_squad() (game.gd:814).</summary>
        public static SentaiSquad NewSquad() => new SentaiSquad();
    }
}
