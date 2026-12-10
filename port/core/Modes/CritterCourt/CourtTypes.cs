using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.CritterCourt
{
    /// <summary>One SIZES row (game.gd:92-96): half extents, golden rockets, Pen radius.</summary>
    public sealed record CcSize(double Hx, double Hz, int Gold, double PenR);

    /// <summary>The player-state bits sent to clients (game.gd:2844 _pack, built in _sync).</summary>
    public sealed record CcPack(int Form, int Kind, bool Cone, bool Ticket, int Tube, int Spare, bool Reloading, bool Protected,
        int Gold, bool Beat, bool InPen, int Act, bool Mud, bool Launch, int RefillQ);

    /// <summary>A player's state (game.gd:588-595 _fresh_state; the ball is its prop eid). The four nullable fields are
    /// keys the GDScript dictionary only gets later ("refill_q" 958, "ff_by"/"ff_t" 1236, "slime_drop" 1534).</summary>
    public sealed class CcPlayer
    {
        public int Form;
        public int Kind = -1;
        public bool Cone;
        public int Tube = 1;
        public int Spare = CourtRules.StartAmmo - 1;
        public int Gold;
        public double Reload;
        public double Prot;
        public double Beat;
        public double GrabT = -9.0;
        public double DiveCd;
        public double DiveT;
        public double Refill;
        public int LastKind = -1;
        public bool InPen;
        public int LastShove;
        public double LastShoveT = -99.0;
        public double MudT;
        public double OutT;
        public bool Ticket;
        public double LaunchT;
        public double LandT;
        public bool Flying;
        public double RootT;
        public double DizzyT;
        public double ChargeT;
        public Vector3 ChargeDir = new Vector3(0, 0, -1);
        public double ChargeV;
        public double ChargeK;
        public double Wind;
        public double DashT;
        public Vector3 DashDir = new Vector3(0, 0, -1);
        public bool Shell;
        public double ShellT;
        public double AtkCd;
        public int Flaps;
        public double Hover;
        public double Cling;
        public bool Flop;
        public int PeckN;
        public double PeckT;
        public double DeniedT = -99.0;
        public int YankBy;
        public double SlimeT;
        /// <summary>"ball": the dung ball's eid (null = none).</summary>
        public int? Ball;
        public double BallT;
        /// <summary>"refill_q": the last refill step sent (null = never).</summary>
        public int? RefillQ;
        /// <summary>"ff_by" / "ff_t": the teammate whose splash shoved this human, and when.</summary>
        public int? FfBy;
        public double? FfT;
        /// <summary>"slime_drop": the snail's slime timer.</summary>
        public double? SlimeDrop;
    }

    /// <summary>A body or prop as the rules see it: where it is, how fast, its spin, mass and yaw (global_rotation.y).
    /// The engine writes Pos/Vel/RotY before a tick and applies what the rules changed after it.</summary>
    public abstract class CcThing
    {
        public Vector3 Pos;
        public Vector3 Vel;
        public Vector3 AngVel;
        public double Mass = 60.0;
        public double RotY;
    }

    /// <summary>A player body (game.players_by_peer[pid]). Engine-owned each tick: Pos, Vel, Aim, AimFlat, Facing,
    /// Knocked (decays in player.gd), Grounded (_grounded's ray, game.gd:1397), Grab (0 nothing, a pid, -1 a prop),
    /// Up (global_basis.y), RotY, Vehicle. Rules-owned: Mass, CollisionMask, Eliminated, the axis locks, AnimalShape
    /// (the short capsule is on: meta "cc_shape"), FeelOff (meta "feel_off" = ["jump"]).</summary>
    public sealed class CcBody : CcThing
    {
        public int Pid;
        public string PName = "";
        public int Team;
        public Vector3 Aim = new Vector3(0, 0, -1);
        public Vector3 AimFlat = new Vector3(0, 0, -1);
        public Vector3 Facing = new Vector3(0, 0, -1);
        public double Knocked;
        public bool Grounded = true;
        public int Grab;
        public Vector3 Up = new Vector3(0, 1, 0);
        public bool Vehicle;
        public int CollisionMask = 3;
        public bool Eliminated;
        public bool AxisLockX;
        public bool AxisLockZ;
        public bool AnimalShape;
        public bool FeelOff;
    }

    /// <summary>A prop the rules drive: a dung ball, Pete the Possum, a cow ("ball" / "pete" / "cow"), or a cover prop
    /// (explode shoves covers; they are not in CcState.Props).</summary>
    public sealed class CcProp : CcThing
    {
        public int Eid;
        public string Kind = "";
        /// <summary>A cow's "cow_dir" meta (+1 / -1 along z).</summary>
        public double CowDir = 1.0;
    }

    /// <summary>The players: bodies (players_by_peer, insertion order), teams (mode.gd teams, insertion order), the
    /// pre-match team plan, the connected roster's names (Net.players[pid].name), --bot test clients (Net.is_bot) and
    /// the peers connected right now (Net.is_peer).</summary>
    public sealed class CcRoster
    {
        public GdDict<int, CcBody> Bodies = new GdDict<int, CcBody>();
        public GdDict<int, int> Teams = new GdDict<int, int>();
        public Dictionary<int, int> TeamPlan = new Dictionary<int, int>();
        public GdDict<int, string> NetNames = new GdDict<int, string>();
        public HashSet<int> NetBots = new HashSet<int>();
        public HashSet<int> Peers = new HashSet<int>();

        public CcBody? Body(int pid) => Bodies.Get(pid, null!);
    }

    /// <summary>One engine call the rules made, in order. Kind and Args:
    /// "fx" (method, object[] args): _fx_all (client rpc + local visual; "_c_sound" = Audio_at_all);
    /// "say" (text, big): game.announce; "end" (List&lt;int&gt; winners): round_mode end_round;
    /// "respawn" (pid, pos) (the body was already moved and stopped); "knock" (pid, t) (Knocked raised, grab dropped);
    /// "release" (pid): p._release(); "imp" (pid, impulse): apply_central_impulse; "pimp" (eid, impulse) on a cover;
    /// "pimp_at" (eid, impulse, offset): apply_impulse on a prop the rocket ray hit; "force" (eid, force):
    /// apply_central_force; "spawn" (kind, eid, pos, yaw); "despawn" (eid); "reset_prop" (eid, pos); "gfx" (kind, pos,
    /// size): game.fx; "lay_cover": the server lays this round's cover (engine, P4-CC-14).</summary>
    public sealed record CcCall(string Kind, params object?[] Args);

    /// <summary>The calls a rules call made (Calls, in order), plus the announcements and round ends as lists (the
    /// older API: CheckWin).</summary>
    public sealed class CcEvents
    {
        public List<CcCall> Calls = new List<CcCall>();
        public List<(string Text, bool Big)> Said = new List<(string Text, bool Big)>();
        public List<List<int>> Ends = new List<List<int>>();

        public void Say(string text, bool big)
        {
            Said.Add((text, big));
            Calls.Add(new CcCall("say", text, big));
        }

        public void End(List<int> winners)
        {
            Ends.Add(winners);
            Calls.Add(new CcCall("end", winners));
        }

        public void Fx(string method, params object?[] args) => Calls.Add(new CcCall("fx", method, args));

        public void Add(string kind, params object?[] args) => Calls.Add(new CcCall(kind, args));
    }

    /// <summary>What the rocket ray (game.gd:1110, collision mask 1, the shooter excluded) hit: a player (Pid &gt; 0), a
    /// prop (Eid &gt; 0: PropPos is its position, Dynamic = a RigidBody3D that is not frozen) or the static world.</summary>
    public sealed record CcRayHit(Vector3 Pos, int Pid, int Eid, Vector3 PropPos, bool Dynamic);

    /// <summary>The engine side the rules ask things of.</summary>
    public interface ICcWorld
    {
        /// <summary>The rocket ray from -&gt; to (mask 1), excluding the shooter's body (pid, 0 = nobody). null = no hit.</summary>
        CcRayHit? Ray(Vector3 from, Vector3 to, int excludePid);

        /// <summary>Spawns a prop ("ball" game.gd:1953, "pete" 2042, "cow" 4099) at a position with a yaw and returns
        /// its eid. The rules add the CcProp to CcState.Props themselves.</summary>
        int Spawn(string kind, Vector3 at, double yaw);
    }

    /// <summary>A rocket in flight (game.gd:198).</summary>
    public sealed class CcRocket
    {
        public int Id;
        public Vector3 Pos;
        public Vector3 Vel;
        public int Team;
        public int By;
        public double T;
        public bool Gold;
        /// <summary>"soft": a ROCKET RAIN rocket (splash only).</summary>
        public bool Soft;
    }

    /// <summary>A stink cloud (game.gd:1843).</summary>
    public sealed class CcCloud
    {
        public Vector3 Pos;
        public double T;
        public int Team;
        public int By;
    }

    /// <summary>A web shot (game.gd:1844).</summary>
    public sealed class CcWeb
    {
        public int Id;
        public Vector3 Pos;
        public Vector3 Vel;
        public double T;
        public int By;
        public int Team;
    }

    /// <summary>A slime blob (game.gd:1845: [pos, t, team]).</summary>
    public sealed class CcSlime
    {
        public Vector3 Pos;
        public double T;
        public int Team;
    }

    /// <summary>Pete's state (game.gd:2043 pete_st).</summary>
    public sealed class CcPeteSt
    {
        public int LastShove;
        public double LastShoveT = -99.0;
        public double MudT;
        public double Cd = 1.0;
        public double DeadT;
        public double DeadCd = 5.0;
        public double RootT;
        public int YankBy;
    }

    /// <summary>A bot's plan for one incoming rocket (game.gd:2809).</summary>
    public sealed class CcBotPlan
    {
        public double React;
        public bool Catch;
        public double Err;
    }

    /// <summary>A filler bot's memory (game.gd:2731 _bot[pid]; LastB / WindGoal are keys the Pen bot adds later).</summary>
    public sealed class CcBotSt
    {
        public double DodgeT = -1.0;
        public double CatchT = -1.0;
        public double Strafe;
        public double NextFire;
        public GdDict<int, CcBotPlan> Seen = new GdDict<int, CcBotPlan>();
        public int? LastB;
        public double? WindGoal;
    }

    /// <summary>One player's input (game.inputs[pid] / _raw[pid]): m (camera-relative move), b (buttons), a (aim, null
    /// when absent) and F, the mode's "_f" mark (a filtered copy, game.gd:842).</summary>
    public sealed class CcInput
    {
        public Vector2 M;
        public int B;
        public Vector3? A;
        public bool F;

        public CcInput Copy() => new CcInput { M = M, B = B, A = A, F = F };
    }

    /// <summary>The HUD additions (game.gd:2142-2155): the team bars (from round 1) and the NEXT HIT WINS centre line.</summary>
    public sealed record CcBar(string Text, double V, Rgba C);

    public sealed class CcHud
    {
        public List<CcBar>? Bars;
        public string? Center;
    }

    /// <summary>The mode's server state (game.gd:192-246, 712-718, 1840-1860, 1967-1968, 2716, 4011-4021, 4146-4148; the
    /// client half left out) plus the round_mode bits it reads and writes (phase, round_left, round_n), game.inputs,
    /// the props it drives (game.entities) and Net.lab.</summary>
    public sealed class CcState
    {
        public int SizeI = 2;
        public string Lab = "";
        public string Phase = "play";
        public double RoundLeft = CourtRules.RoundTime;
        public int RoundN = 1;
        public int LevelSeed = -1;
        public GdDict<int, CcPlayer> Ps = new GdDict<int, CcPlayer>();
        public List<CcRocket> Rockets = new List<CcRocket>();
        public int Rid = 1;
        public List<(Vector3 Pos, int Team)> Golds = new List<(Vector3 Pos, int Team)>();
        /// <summary>Cover props (explode shoves them).</summary>
        public List<CcProp> Covers = new List<CcProp>();
        /// <summary>The props the rules spawned and drive (game.entities): balls, Pete, cows.</summary>
        public GdDict<int, CcProp> Props = new GdDict<int, CcProp>();
        public double Clock;
        public double RoundT;
        public GdDict<int, CcInput> Inputs = new GdDict<int, CcInput>();
        public GdDict<int, CcInput> Raw = new GdDict<int, CcInput>();
        public GdDict<int, int> RPrev = new GdDict<int, int>();
        public GdDict<int, int> Press = new GdDict<int, int>();
        public bool Dirty;
        public List<(string Text, double T)> Feed = new List<(string Text, double T)>();
        public int[] Turned = { 0, 0 };
        public List<int> MyBots = new List<int>();
        public double Bt;
        public bool[] LastHumanCalled = { false, false };
        // whole-match stats (awards)
        public GdDict<int, long> Zookeeper = new GdDict<int, long>();
        public GdDict<int, long> Butterfingers = new GdDict<int, long>();
        public GdDict<int, long> ShieldHolder = new GdDict<int, long>();
        public GdDict<int, long> ShieldTaken = new GdDict<int, long>();
        public GdDict<int, long> FriendlyFire = new GdDict<int, long>();
        public GdDict<int, long> Catches = new GdDict<int, long>();
        public GdDict<int, long> RocketJumps = new GdDict<int, long>();
        public int Shots;
        public List<double> RoundLengths = new List<double>();
        public int CatchesTotal;
        public int ComebacksTotal;
        public int RepeatRolls;
        public GdDict<int, long> ComebackKid = new GdDict<int, long>();
        public bool CcOt;
        public int[] OtTurned = { 0, 0 };
        public int OtRounds;
        // the Pen
        public List<CcCloud> Clouds = new List<CcCloud>();
        public List<CcWeb> Webs = new List<CcWeb>();
        public List<CcSlime> Slime = new List<CcSlime>();
        public CcProp? Pete;
        public CcPeteSt? PeteSt;
        public double AloneT;
        public double LastOut;
        /// <summary>_pen_t: the shrinking ring's clock.</summary>
        public double PenT;
        public GdDict<int, long> Apex = new GdDict<int, long>();
        public GdDict<int, long> Denied = new GdDict<int, long>();
        public GdDict<int, long> SelfFalls = new GdDict<int, long>();
        public GdDict<int, bool> CameBack = new GdDict<int, bool>();
        public int PenOuts;
        public int Petes;
        /// <summary>balls: ball eid -&gt; beetle pid; _ball_hit: "eid:body" -&gt; clock (body = pid, Pete 1000000 + eid).</summary>
        public GdDict<int, int> Balls = new GdDict<int, int>();
        public GdDict<string, double> BallHit = new GdDict<string, double>();
        public GdDict<int, CcBotSt> Bot = new GdDict<int, CcBotSt>();
        // half-time events
        public string Event = "";
        public double EventT;
        public bool EventDone;
        public int RainLeft;
        public double RainCd;
        public List<CcProp> Cows = new List<CcProp>();
        public GdDict<string, double> CowHit = new GdDict<string, double>();
        public List<string> EventsSeen = new List<string>();
        public GdDict<int, long> Soaked = new GdDict<int, long>();
        public GdDict<int, long> Trampled = new GdDict<int, long>();
    }

    /// <summary>Everything a rules call works on: the state, the players, the calls log, the engine (rays, spawns) and
    /// the global RNG (GDScript randf/randi: GodotGlobalRandom, seeded by the engine).</summary>
    public sealed class CcCtx
    {
        public CcState S;
        public CcRoster R;
        public CcEvents Ev;
        public ICcWorld W;
        public GodotGlobalRandom G;

        public CcCtx(CcState s, CcRoster r, CcEvents ev, ICcWorld w, GodotGlobalRandom g)
        {
            S = s;
            R = r;
            Ev = ev;
            W = w;
            G = g;
        }
    }
}
