using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.BigRick
{
    /// <summary>One FOOD row (game.gd:135-150): name, model, mass, AWAKE damage (the parts are engine side).</summary>
    public sealed record RickFood(string Name, string Model, double Mass, double Dmg);

    /// <summary>A player body as these rules see it: name and position.</summary>
    public sealed class RickBody
    {
        public int Pid;
        public string PName = "";
        public Vector3 Pos;
        public double Knocked;
    }

    /// <summary>A player lying DOWN (game.gd:1039 _down[pid]): seconds left, revive slaps so far.</summary>
    public sealed class RickDown
    {
        public double T;
        public int Slaps;
    }

    /// <summary>Who is in the match: everyone() (peer ids in order), the bodies (players_by_peer, insertion order),
    /// roster names (Net.players[pid].name) and who is benched this course (round_mode in_round false).</summary>
    public sealed class RickRoster
    {
        public List<int> Everyone = new List<int>();
        public GdDict<int, RickBody> Bodies = new GdDict<int, RickBody>();
        public Dictionary<int, string> Names = new Dictionary<int, string>();
        public HashSet<int> Benched = new HashSet<int>();
    }

    /// <summary>One aggro entry (game.gd:185 _aggro): when, who, how much.</summary>
    public readonly struct RickAggro
    {
        public readonly double T;
        public readonly int Pid;
        public readonly double Amt;
        public RickAggro(double t, int pid, double amt) { T = t; Pid = pid; Amt = amt; }
    }

    /// <summary>What a call asked the engine to do, in order (the golden log form of each is in the comment).</summary>
    public enum RickCallKind
    {
        /// <summary>add_points(Pid, F): ["points", pid, n].</summary>
        Points,
        /// <summary>(the older golden cases only: _start recorded, not run) ["start", Text, Pid].</summary>
        Start,
        /// <summary>p.knock(F) on Pid (the rules already raised RickBody.Knocked): ["knock", pid, t].</summary>
        Knock,
        /// <summary>_voice(Text): one of Rick's lines at Pos (his head when the call gave none), pitch F (VOICE pitch x
        /// randf_range(0.95, 1.05)): _fx_all("_c_sfx", [sound, pos, pitch, stock, stock pitch]).</summary>
        Voice,
        /// <summary>_sound(Text, Pos, F (size), F2 (pitch)): _fx_all("_c_sound", [event, pos, size, pitch]).</summary>
        Sound,
        /// <summary>_fx_all("_c_decal", Args): a ground mark on every peer.</summary>
        Decal,
        /// <summary>spawn a prop Pid (the eid) named Text at Pos, turned F about +Y, flying at Vel (null = still):
        /// ["spawn", eid, name, pos, vel, basis.x].</summary>
        Spawn,
        /// <summary>game.despawn(Pid) (the eid): ["despawn", eid].</summary>
        Despawn,
        /// <summary>game.announce(Text, big = F != 0): ["say", text, big].</summary>
        Say,
        /// <summary>_fx_all(Text, Args) for the other client effects (_c_clear, _c_jiggle, _c_hop, _c_shake, _c_sound
        /// jingle): ["fx", method, args].</summary>
        FxAll,
        /// <summary>game.fx(Text, Pos, F): a local effect (poof, splat, steam, slap, splash): ["gfx", kind, pos, size].</summary>
        Gfx,
        /// <summary>respawn(body Pid, Pos): ["respawn", pid, pos] (the rules already moved RickBody.Pos, zeroed Vel).</summary>
        Respawn,
        /// <summary>end_round(Args = the winners' peer ids): ["end_round", ids].</summary>
        EndRound,
        /// <summary>p.apply_central_force(Pos) on Pid: ["force", pid, f].</summary>
        Force,
        /// <summary>voice_range_boost(Pid, F): ["boost", pid, r].</summary>
        Boost,
        /// <summary>p.throw(F) by bot Pid: what it held flies at Vel (the rules already set it): ["throw", pid, c, v].</summary>
        Throw,
        /// <summary>buttons.aim_at(Pid, Text): a bot's hover: ["aim_at", pid, key].</summary>
        AimAt,
    }

    /// <summary>One engine call (see <see cref="RickCallKind"/>).</summary>
    public sealed record RickCall(RickCallKind Kind, int Pid, double F, string Text, Vector3? Pos = null, double F2 = 0.0,
        Vector3? Vel = null, object[]? Args = null);

    /// <summary>A loose food prop as the rules see it (game.entities): where, hands on it.</summary>
    public sealed class RickFoodEnt
    {
        public int Eid;
        public Vector3 Pos;
        public int Grabbers;
    }

    /// <summary>The rules' state of one food (game.gd:1140 _food[eid]).</summary>
    public sealed class RickFoodState
    {
        public string K = "";
        public bool Fly;
        public bool Held;
        public int By;
        public bool Flip;
        public Vector3 Prev;
        public double T;
        public bool Boop;
    }

    /// <summary>A ground mark (game.gd:1480 _decals): kind, where, yaw, sizes, time left, length.</summary>
    public sealed class RickDecal
    {
        public string K = "";
        public Vector3 P;
        public double Yaw;
        public double A;
        public double B;
        public double T;
        public double TT;
    }

    /// <summary>The calls a rules call made, in order.</summary>
    public sealed class RickEvents
    {
        public List<RickCall> Calls = new List<RickCall>();
    }

    /// <summary>The match state these rules use (game.gd:160-222; Rick's body, food, kegs' entities, the cake and the
    /// client left out) plus the round_mode bits (round_n, round_time, round_left, Net.lab) and the pre-match
    /// DIFFICULTY setting.</summary>
    public sealed class RickState
    {
        public int RoundN = 1;
        public double RoundTime = RickRules.CourseTime[0];
        public double RoundLeft;
        public string Lab = "";
        public string Difficulty = "normal";
        public double Total = 100.0;
        public double Awake = 100.0;
        public double Now;
        public bool Won;
        public double Yaw;
        /// <summary>Rick's position (rick.global_position: the rules move him).</summary>
        public Vector3 RickPos;
        /// <summary>What his body shows (rick.rotation.y, rick.pose, rick.restart): written by _push_rick each server
        /// tick, so during a round tick the sockets use last tick's yaw and pose (RickRig).</summary>
        public float RigYaw;
        public string RigPose = "idle";
        public int RigRestart;
        public int Target;
        public GdDict<int, double> Dealt = new GdDict<int, double>();
        public double Cool = 3.0;
        public string LastAtk = "";
        public string LastAtk2 = "";
        /// <summary>_down: the players lying DOWN.</summary>
        public GdDict<int, RickDown> Down = new GdDict<int, RickDown>();
        /// <summary>_up_t: pid -&gt; the clock until which they can't be put DOWN again.</summary>
        public GdDict<int, double> UpT = new GdDict<int, double>();
        /// <summary>game.inputs[pid]["b"] and last tick's buttons (_prev_b).</summary>
        public Dictionary<int, int> InputB = new Dictionary<int, int>();
        public Dictionary<int, int> PrevB = new Dictionary<int, int>();
        public double LaughCd;
        public bool LaughPending;
        public bool AttacksOn = true;
        public GdDict<int, int> Downs = new GdDict<int, int>();
        public GdDict<int, int> Medic = new GdDict<int, int>();
        public int Wipes;
        public List<RickAggro> Aggro = new List<RickAggro>();
        public int HeldPid;
        public int EatenPid;
        public double SnackCd;
        /// <summary>_hoses.size(): beer hoses out (MAIN COURSE+).</summary>
        public int Hoses;
        public double ChugCd = 10.0;
        public double UnmannedT;
        public double FlipT = 3.0;
        public double TableT = 2.0;
        /// <summary>The loose food entities (game.entities), their rules state, oldest first; the ground marks.</summary>
        public GdDict<int, RickFoodEnt> FoodEnts = new GdDict<int, RickFoodEnt>();
        public GdDict<int, RickFoodState> Food = new GdDict<int, RickFoodState>();
        public List<int> FoodOrder = new List<int>();
        public List<RickDecal> Decals = new List<RickDecal>();
        public bool CannonDone;
    }
}
