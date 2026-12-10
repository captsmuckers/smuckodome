using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.BigRick
{
    // P4-BR-02 (PHASE4 "BrTypes.cs"): the Big Rick types, state and poses. The earlier port named these Rick*; the
    // phase-4 cards' Br* files are the Rick* files here (see port/PHASE4.md, Big Rick, the done notes).

    /// <summary>One FOOD row (game.gd:135-150): name, model, mass, AWAKE damage (the parts are engine side).</summary>
    public sealed record RickFood(string Name, string Model, double Mass, double Dmg);

    /// <summary>A player body as these rules see it (player.gd): the engine copies these in before a rules call and
    /// back out after it (the rules write Pos / Vel / LastV / Knocked / Freeze / Aim / AimFlat / Facing).</summary>
    public sealed class RickBody
    {
        public int Pid;
        public string PName = "";
        public Vector3 Pos;
        /// <summary>linear_velocity.</summary>
        public Vector3 Vel;
        /// <summary>last_v (the bump detector's last velocity).</summary>
        public Vector3 LastV;
        public double Knocked;
        /// <summary>freeze (kinematic while in Rick's hand or mouth).</summary>
        public bool Freeze;
        /// <summary>grab_target: 0 nothing, an eid the rules track (food, hose, cake), or -1 something else (a player,
        /// another prop).</summary>
        public int Grab;
        /// <summary>The body's metas "grabbers" (hands on this player: carried) and "last_toucher".</summary>
        public int Grabbers;
        public int LastToucher;
        /// <summary>aim (camera look), aim_flat, facing.</summary>
        public Vector3 Aim = new Vector3(0, 0, -1);
        public Vector3 AimFlat = new Vector3(0, 0, -1);
        public Vector3 Facing = new Vector3(0, 0, -1);
        /// <summary>vehicle != null.</summary>
        public bool InVehicle;
        public double SlapCd;
        /// <summary>net_flags (bit 0: holding something; bits 8+: the held eid).</summary>
        public int NetFlags;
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
        /// ["spawn", eid, name, pos, vel, basis.x]. The prop's data: food FOOD[kind], a hose (game.gd:3009), the cake
        /// (game.gd:3583).</summary>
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

    /// <summary>A prop the rules spawned (game.entities): food, a beer hose or the cake.</summary>
    public sealed class RickEnt
    {
        public int Eid;
        /// <summary>global_position (the transform's origin).</summary>
        public Vector3 Pos;
        /// <summary>-global_basis.z: where a hose points (spray_points reads it).</summary>
        public Vector3 Fwd = new Vector3(0, 0, -1);
        public Vector3 Vel;
        public Vector3 LastV;
        /// <summary>Metas "grabbers" (hands on it) and "last_toucher".</summary>
        public int Grabbers;
        public int LastToucher;
        public double Mass = 1.0;
        /// <summary>state (synced): a hose's spray (0 off, else 1 + aim height * 40), the cake's hands on it.</summary>
        public int State;
        public bool Freeze;
        /// <summary>A hose: its keg (meta "keg"), its anchor (data "anchor") and its last spray height (meta
        /// "spray_up", null = never sprayed).</summary>
        public int Keg = -1;
        public Vector3 Anchor;
        public double? SprayUp;
        /// <summary>Meta "food": the FOOD key of a food prop (null: not food).</summary>
        public string? FoodKind;
    }

    /// <summary>The rules' state of one food (game.gd:1140 _food[eid]; ff / p0 / t0 / air are added by a throw).</summary>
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
        public bool FF;
        public Vector3? P0;
        public double? T0;
        public bool Air;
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

    /// <summary>The attack in progress (game.gd:177 _atk: a dictionary whose keys depend on the attack; null = absent).</summary>
    public sealed class RickAtk
    {
        public string? Id;
        /// <summary>"T": the tell length.</summary>
        public double? T;
        public int? Tgt;
        /// <summary>"rec": the recover time (absent: 0.7).</summary>
        public double? Rec;
        public double? Yaw;
        public Vector3? C;
        public Vector3? C2;
        public int? Keg;
        public Vector3? From;
    }

    /// <summary>A lift in progress (game.gd:2834 _hold): time, length, rescue hits, wriggles.</summary>
    public sealed class RickHold
    {
        public double T;
        public double TT;
        public int Hits;
        public int Wr;
    }

    /// <summary>The cannonball wave (game.gd:3532 _wave): its radius and who it already passed.</summary>
    public sealed class RickWave
    {
        public double R;
        public GdDict<int, bool> Hit = new GdDict<int, bool>();
    }

    /// <summary>One bot's brain (game.gd:1909 _bs[pid]).</summary>
    public sealed class RickBotBrain
    {
        public int Food;
        public Vector3 Spot;
        public double Re;
        public double Hold;
        public double React;
    }

    /// <summary>A bot's input (bot_input's dictionary: only the keys it set; null = absent).</summary>
    public sealed class RickBotInput
    {
        public Vector2? M;
        public Vector3? A;
        public int? B;
    }

    /// <summary>hud(): the title, the course clock (-1 off), lines (always empty: the boss bar shows it) and the
    /// countdown banner.</summary>
    public sealed record RickHud(string Title, double Timer, List<string> Lines, string Center);

    /// <summary>The calls a rules call made, in order.</summary>
    public sealed class RickEvents
    {
        public List<RickCall> Calls = new List<RickCall>();
    }

    /// <summary>The match state these rules use (game.gd:160-222, 697-698, 1894-2043, 3741-3744: every server var
    /// except the client's, the labs' and the rent prop), plus the round_mode bits (round_n, round_time, round_left,
    /// phase, Net.lab, Net.short_rounds), the pre-match DIFFICULTY and where the kegs' PUMP buttons are.</summary>
    public sealed class RickState
    {
        // round_mode / Net
        public int RoundN = 1;
        public double RoundTime = RickRules.CourseTime[0];
        public double RoundLeft = RickRules.CourseTime[0];
        /// <summary>round_mode phase: "countdown", "play", "post", "done".</summary>
        public string Phase = "play";
        /// <summary>round_mode _phase_t (the countdown's seconds left).</summary>
        public double PhaseT;
        public string Title = "Big Rick";
        public string Lab = "";
        public bool ShortRounds;
        public string Difficulty = "normal";
        // the boss
        public double Total = 100.0;
        public double Awake = 100.0;
        public double Now;
        public double FlipT = 3.0;
        public double TableT = 2.0;
        /// <summary>Every prop the rules spawned (food, hoses, the cake), by eid; the food's rules state; oldest first.</summary>
        public GdDict<int, RickEnt> Ents = new GdDict<int, RickEnt>();
        public GdDict<int, RickFoodState> Food = new GdDict<int, RickFoodState>();
        public List<int> FoodOrder = new List<int>();
        public GdDict<int, double> Oob = new GdDict<int, double>();
        public bool Won;
        public string Finish = "";
        public double Yaw;
        /// <summary>_pose / _restart: what the server wants his body to show (synced in the rent prop's flags).</summary>
        public string Pose = "idle";
        public int Restart;
        /// <summary>Rick's position (rick.global_position: the rules move him).</summary>
        public Vector3 RickPos;
        /// <summary>What his body shows (rick.rotation.y, rick.pose, rick.restart): written by _push_rick each server
        /// tick, so during a round tick the sockets use last tick's yaw and pose (RickRig).</summary>
        public float RigYaw;
        public string RigPose = "idle";
        public int RigRestart;
        public List<RickDecal> Decals = new List<RickDecal>();
        public int Target;
        public bool AssistOn = true;
        public GdDict<int, double> NotchHit = new GdDict<int, double>();
        public double MatchT;
        // results (the whole match)
        public GdDict<int, double> Dealt = new GdDict<int, double>();
        public GdDict<int, int> MouthHits = new GdDict<int, int>();
        public GdDict<int, double> LongShot = new GdDict<int, double>();
        public GdDict<int, int> Hero = new GdDict<int, int>();
        public GdDict<int, int> Friendly = new GdDict<int, int>();
        public GdDict<int, double> TrampT = new GdDict<int, double>();
        public GdDict<int, int> Medic = new GdDict<int, int>();
        public GdDict<int, int> Downs = new GdDict<int, int>();
        public GdDict<int, double> MadS = new GdDict<int, double>();
        public GdDict<int, int> Burped = new GdDict<int, int>();
        public int Wipes;
        // Rick's brain
        public string St = "idle";
        public double StT;
        public RickAtk Atk = new RickAtk();
        public double Cool = 3.0;
        public double LaughCd;
        public bool LaughPending;
        public GdDict<string, bool> Seen = new GdDict<string, bool>();
        public string LastAtk = "";
        public string LastAtk2 = "";
        public bool AttacksOn = true;
        /// <summary>_down: the players lying DOWN.</summary>
        public GdDict<int, RickDown> Down = new GdDict<int, RickDown>();
        public List<RickAggro> Aggro = new List<RickAggro>();
        public int HeldPid;
        public int EatenPid;
        /// <summary>game.inputs[pid]["b"] and last tick's buttons (_prev_b).</summary>
        public Dictionary<int, int> InputB = new Dictionary<int, int>();
        public Dictionary<int, int> PrevB = new Dictionary<int, int>();
        public GdDict<int, double> AnkleT = new GdDict<int, double>();
        public GdDict<int, bool> Rescuers = new GdDict<int, bool>();
        public GdDict<int, int> Rescues = new GdDict<int, int>();
        public double HicT = 6.0;
        public double SnackCd;
        /// <summary>_hold (null = {}).</summary>
        public RickHold? Hold;
        /// <summary>_up_t: pid -&gt; the clock until which they can't be put DOWN again.</summary>
        public GdDict<int, double> UpT = new GdDict<int, double>();
        public GdDict<int, double> SnackT = new GdDict<int, double>();
        public GdDict<int, double> Spat = new GdDict<int, double>();
        public GdDict<int, Vector3> PPrev = new GdDict<int, Vector3>();
        public GdDict<int, bool> Carried = new GdDict<int, bool>();
        // kegs
        /// <summary>_hoses: the beer hoses out (MAIN COURSE+), keg order; their props are also in Ents.</summary>
        public List<RickEnt> Hoses = new List<RickEnt>();
        public int[] HoseBy = { 0, 0 };
        public bool[] Pumping = { false, false };
        public double[] PumpT = { -9.0, -9.0 };
        public double[] Psi = { 0.0, 0.0 };
        public double UnmannedT;
        public double ChugCd = 10.0;
        public double Wobble;
        public GdDict<int, int> Grabbed = new GdDict<int, int>();
        public GdDict<int, int> Eaten = new GdDict<int, int>();
        public GdDict<int, int> FedFriend = new GdDict<int, int>();
        public GdDict<int, double> Pumped = new GdDict<int, double>();
        public GdDict<int, double> Poured = new GdDict<int, double>();
        public GdDict<int, int> FaceSlaps = new GdDict<int, int>();
        public int Tips;
        public double Chugged;
        // DESSERT
        public bool CannonDone;
        /// <summary>_wave (null = {}).</summary>
        public RickWave? Wave;
        public bool Finale;
        /// <summary>_cake (null: none); its prop is also in Ents.</summary>
        public RickEnt? Cake;
        public double CakeBadT;
        public double BurpT;
        public double FinaleBurp;
        public GdDict<int, int> CakeBoss = new GdDict<int, int>();
        public int FoodMax;
        public double SnoreT = 1.0;
        public GdDict<int, bool> Boosted = new GdDict<int, bool>();
        public double WonT = -99.0;
        // bots
        public GdDict<int, RickBotBrain> Bs = new GdDict<int, RickBotBrain>();
        public GdDict<int, double> BotSeen = new GdDict<int, double>();
        public List<int> Crew = new List<int>();
        public double CrewT = -9.0;
        public GdDict<string, int> Jobs = new GdDict<string, int>();
        public double JobsT;
        public double CakeBest = 99.0;
        /// <summary>buttons.hover_of(pid): what each bot aims at ("" nothing).</summary>
        public GdDict<int, string> Hover = new GdDict<int, string>();
        /// <summary>buttons.pos_of("m|pump{i}") and spot_for(.., 1.1): where keg i's PUMP button is and where a body stands
        /// to work it (game.gd:368 builds it at KEGS[i] + (0, 0.95, 0.56) facing +Z; the engine may set the real ones).</summary>
        public Vector3[] PumpButton = { RickRules.Kegs[0] + new Vector3(0, 0.95f, 0.61f), RickRules.Kegs[1] + new Vector3(0, 0.95f, 0.61f) };
        public Vector3[] PumpSpot =
        {
            new Vector3(RickRules.Kegs[0].X, 0.95f, RickRules.Kegs[0].Z + 0.61f + 1.1f),
            new Vector3(RickRules.Kegs[1].X, 0.95f, RickRules.Kegs[1].Z + 0.61f + 1.1f),
        };

        // ---- lab hooks (game.gd's Net.lab-gated calls into its lab recorders from inside the rules). All null = no lab
        // (a real match, the goldens): the rules behave exactly as without them. game.gd's gates only decide whether a
        // lab recorder runs (none changes the rules), so the gate stays engine side: set a hook only in its labs.

        /// <summary>_lab_m_hit(kind) (the boss_mouth* labs): "mouth" from _eat (game.gd:1342, food in the mouth) and
        /// "boop" from _boop (game.gd:1358, a hit on his head or belly), at the end of each, as game.gd.</summary>
        public Action<string>? LabMouthHit;
        /// <summary>_lab_t_hit(pid, how) (the boss_tells lab): an attack got pid. From _hit_player (game.gd:1014, how =
        /// "swat" / "burp"), down_player (game.gd:1042, how = its by: "stomp" / "flop" / "wave" / "spat", "" when the
        /// caller gave none; only when the DOWN lands) and _grab_player (game.gd:2832, "grab").</summary>
        public Action<int, string>? LabTellHit;
        /// <summary>_ls_event(kind, pid) (the boss_snack lab): "eaten" from _swallow (game.gd:2917, pid in the mouth) and
        /// "landed" from _tick_spat (game.gd:2965, pid spat out and back on the lawn, right after its DOWN). labs.gd's
        /// land_pos is the body's position at that call.</summary>
        public Action<string, int>? LabSnackEvent;
        /// <summary>The lab's own tick (game.gd:633-642: _lab_mouth / _lab_reach / _lab_keg / _lab_tells / _lab_snack by
        /// Net.lab) at its point in round_tick: after _tick_face_slaps, before _prev_b and the course-end checks.</summary>
        public Action<double>? LabTick;
    }

    /// <summary>
    /// One Big Rick match as the rules see it: the state, who is playing, the global generator (randf / randi /
    /// randf_range: seed() at game.gd:496 is <c>G.Seed</c>), the engine-call log and the engine's eid allocator for
    /// the props the rules spawn. Every phase-4 rules call takes this.
    /// </summary>
    public sealed class RickWorld
    {
        public RickState S = new RickState();
        public RickRoster R = new RickRoster();
        public GodotGlobalRandom G;
        public RickEvents Ev = new RickEvents();
        public Func<int> NewEid;

        public RickWorld(GodotGlobalRandom g, Func<int> newEid)
        {
            G = g;
            NewEid = newEid;
        }

        /// <summary>_crew_n: everyone() in the match.</summary>
        public int CrewN => R.Everyone.Count;

        /// <summary>_player(pid): the body, or null.</summary>
        public RickBody? Player(int pid) => R.Bodies.Get(pid, null!);
    }

    /// <summary>rick.gd:20-89: Rick's poses (clip, speed, bend, drop, pitch, mouth, hold, swell, cheeks), their names in
    /// id order (synced in the rent prop's flags) and pose_id / pose_name / pose_mouth (rick.gd:205-217).</summary>
    public static class RickPoses
    {
        /// <summary>One POSES row.</summary>
        public sealed record Row(string Clip, double Speed, double Bend, double Drop, double Pitch, double Mouth, double Hold,
            double Swell, double Cheeks);

        /// <summary>rick.gd:58-60 POSE_NAMES (the id is the index).</summary>
        public static readonly string[] Names =
        {
            "idle", "walk", "swat_tell", "swat", "burp_tell", "burp", "laugh", "stomp_tell", "stomp", "grab_tell", "lift", "chew",
            "spit", "tipped", "chug", "flop_tell", "flop_lie", "run", "cannon_air", "pool_sit", "finale", "out", "party",
        };

        /// <summary>rick.gd:33-57 POSES.</summary>
        public static readonly GdDict<string, Row> Poses = new GdDict<string, Row>
        {
            ["idle"] = new Row("crouch", 0.8, 45.0, 0.0, 0.0, 0.0, -1.0, 0.0, 0.0),
            ["walk"] = new Row("crouch-walk", 0.6, 45.0, 0.0, 0.0, 0.0, -1.0, 0.0, 0.0),
            ["swat_tell"] = new Row("attack-swing", 1.0, 4.0, 0.0, 0.0, 0.0, 0.35, 0.0, 0.0),
            ["swat"] = new Row("attack-swing", 1.3, 4.0, 0.0, 0.0, 0.0, -1.0, 0.0, 0.0),
            ["burp_tell"] = new Row("idle", 0.5, -8.0, 0.0, 0.0, 0.2, -1.0, 1.0, 0.0),
            ["burp"] = new Row("idle", 1.0, 6.0, 0.0, 0.0, 0.45, -1.0, 0.0, 0.0),
            ["laugh"] = new Row("emote-yes", 1.0, 70.0, 0.0, 0.0, 1.0, -1.0, 0.0, 0.0),
            ["stomp_tell"] = new Row("attack-kick-right", 1.0, 0.0, 0.0, 0.0, 0.0, 0.55, 0.0, 0.0),
            ["stomp"] = new Row("attack-kick-right", 1.4, 0.0, 0.0, 0.0, 0.0, -1.0, 0.0, 0.0),
            ["grab_tell"] = new Row("pick-up", 1.0, 10.0, 0.0, 0.0, 0.3, 1.1, 0.0, 0.0),
            ["lift"] = new Row("interact-right", 0.25, 60.0, 0.0, 0.0, 0.6, 0.85, 0.0, 0.0),
            ["chew"] = new Row("crouch", 1.0, 45.0, 0.0, 0.0, 0.0, -1.0, 0.0, 1.0),
            ["spit"] = new Row("attack-melee-right", 1.0, 20.0, 0.0, 0.0, 0.7, -1.0, 0.0, 0.0),
            ["tipped"] = new Row("sit", 1.0, 40.0, 2.2, 0.0, 1.0, -1.0, 0.0, 0.0),
            ["chug"] = new Row("holding-both", 1.0, 50.0, 0.0, 0.0, 0.3, -1.0, 0.0, 0.0),
            ["flop_tell"] = new Row("fall", 1.0, 28.0, 0.0, 0.0, 0.3, -1.0, 0.0, 0.0),
            ["flop_lie"] = new Row("fall", 0.4, 0.0, -0.4, 80.0, 1.0, -1.0, 0.0, 0.0),
            ["run"] = new Row("sprint", 0.8, 14.0, 0.0, 0.0, 0.0, -1.0, 0.0, 0.0),
            ["cannon_air"] = new Row("jump", 0.6, 0.0, 0.0, 0.0, 0.5, -1.0, 0.0, 0.0),
            ["pool_sit"] = new Row("sit", 1.0, 25.0, 1.6, 0.0, 1.0, -1.0, 0.0, 0.0),
            ["finale"] = new Row("sit", 0.6, 22.0, 2.2, 0.0, 0.45, -1.0, 0.0, 0.0),
            ["out"] = new Row("die", 0.4, 0.0, 0.0, 0.0, 0.2, -1.0, 0.0, 0.0),
            ["party"] = new Row("walk", 0.7, 4.0, 0.0, 0.0, 0.0, -1.0, 0.0, 0.0),
        };

        /// <summary>rick.gd:206 pose_id: the name's index (0 = idle for an unknown name).</summary>
        public static int PoseId(string n) => Math.Max(0, Array.IndexOf(Names, n));

        /// <summary>rick.gd:210 pose_name: the id's name ("idle" out of range).</summary>
        public static string PoseName(int i) => i >= 0 && i < Names.Length ? Names[i] : "idle";

        /// <summary>rick.gd:214 pose_mouth: 0 closed .. 1 WIDE OPEN (idle's for an unknown name).</summary>
        public static double PoseMouth(string n) => Poses.Get(n, Poses["idle"]).Mouth;
    }
}
