using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.PropHunt
{
    /// <summary>One KINDS row (game.gd:128-148), the parts the rules use: id, label, size, mass, speed (the model /
    /// parts are engine side).</summary>
    public sealed record PhKind(string Id, string Label, Vector3 Size, double Mass, double Speed);

    /// <summary>A player body as the rules see it (game.players_by_peer[pid]): position, velocity, aim, facing,
    /// knocked seconds, mass, yaw (its upright rotation), voice level, what it holds (<see cref="GrabPlayer"/> or
    /// <see cref="GrabEnt"/>, 0 = nothing), its angular axis locks, the name on the body.</summary>
    public sealed class PhBody
    {
        public int Pid;
        public string PName = "";
        public Vector3 Pos;
        public Vector3 Vel;
        public Vector3 Aim = new Vector3(0, 0, -1);
        public Vector3 Facing = new Vector3(0, 0, -1);
        public double Knocked;
        public double Mass = 60.0;
        public double Yaw;
        public double Voice;
        public int GrabPlayer;
        public int GrabEnt;
        /// <summary>The body's entity id (bot hunters suspect bodies and scenery alike, by eid).</summary>
        public int Eid;
        public bool AxisLock;
    }

    /// <summary>Real scenery (a decoy: Kind &gt;= 0) or a tennis ball (Kind -1) in game.entities: where it is, its
    /// yaw, velocity, hands on it ("grabbers"), who touched it last, and the ball's "hit_cd" meta.</summary>
    public sealed class PhEnt
    {
        public int Eid;
        public int Kind = -1;
        public Vector3 Pos;
        public double Yaw;
        public Vector3 Vel;
        public int Grabbers;
        public int LastToucher;
        public double HitCd;
    }

    /// <summary>Who is in the round: everyone() (round_mode, peer ids in order), the bodies (players_by_peer, in
    /// insertion order: players() iterates them) and the roster names (Net.players[pid].name).</summary>
    public sealed class PhRoster
    {
        public List<int> Everyone = new List<int>();
        public GdDict<int, PhBody> Bodies = new GdDict<int, PhBody>();
        public Dictionary<int, string> Names = new Dictionary<int, string>();
    }

    /// <summary>The part of an input (game.inputs[pid]) the rules touch: "b", "m", "a" (null when absent) and the
    /// mode's "_f" mark (already filtered this tick: not fresh).</summary>
    public sealed class PhInput
    {
        public int B;
        public Vector2 M;
        public Vector3? A;
        public bool F;

        public PhInput Copy() => new PhInput { B = B, M = M, A = A, F = F };
    }

    /// <summary>A recent taunt / scrape / squeak (game.gd:234 _noises).</summary>
    public sealed record PhNoise(Vector3 Pos, double T);

    /// <summary>What a call asked the engine to do, in order.</summary>
    public enum PhCallKind
    {
        /// <summary>respawn(p, Pos).</summary>
        Respawn,
        /// <summary>end_round(Winners).</summary>
        End,
        /// <summary>p.knock(F) on Pid (the rules already raised PhBody.Knocked).</summary>
        Knock,
        /// <summary>p.apply_central_impulse(Pos) on Pid.</summary>
        Impulse,
        /// <summary>p._release() on Pid (the rules already cleared the grab).</summary>
        Release,
        /// <summary>_fx_all(Text (method), Args) on every peer (_c_sound, _c_sfx, _c_puff).</summary>
        Fx,
        /// <summary>_tell(Pid, Text): a line on one player's screen.</summary>
        Tell,
        /// <summary>The disguise collider for KINDS[Index] on Pid (disguise_shape(size)), centred at Pos.</summary>
        Shape,
        /// <summary>Pid's original collider back.</summary>
        ShapeRestore,
        /// <summary>Turn Pid upright to yaw F (global_basis = Basis(UP, F)), angular velocity zero.</summary>
        Turn,
        /// <summary>Pid's angular axis locks on / off (Index 1 / 0).</summary>
        Lock,
        /// <summary>round_mode credit_helper(Pid).</summary>
        Helper,
        /// <summary>p.throw_at(Pos) on Pid: a bot hunter lobs the ball it holds (card P4-PH-06).</summary>
        ThrowAt,
    }

    /// <summary>One engine call (see <see cref="PhCallKind"/>).</summary>
    public sealed record PhCall(PhCallKind Kind, int Pid, Vector3 Pos, double F, string Text, int Index, object[]? Args,
        List<int>? Winners);

    /// <summary>The calls and the announcements (game.announce(text, big)) a rules call made, in order.</summary>
    public sealed class PhEvents
    {
        public List<PhCall> Calls = new List<PhCall>();
        public List<(string Text, bool Big)> Said = new List<(string Text, bool Big)>();
    }

    /// <summary>The mode's server state (game.gd:225-272, the vars these rules use; layout, bots, client and labs
    /// left out) plus the round_mode bits it reads (_its, phase, round_left), game.inputs and the scenery / balls.</summary>
    public sealed class PhState
    {
        public List<int> Its = new List<int>();
        public string Phase = "play";
        public double RoundLeft;
        public GdDict<int, PhInput> Inputs = new GdDict<int, PhInput>();
        /// <summary>game.entities (scenery and balls), in spawn order.</summary>
        public GdDict<int, PhEnt> Ents = new GdDict<int, PhEnt>();
        public List<int> Decoys = new List<int>();
        public List<int> Balls = new List<int>();
        public List<int> Found = new List<int>();
        public GdDict<int, int> Disg = new GdDict<int, int>();
        public GdDict<int, bool> Locked = new GdDict<int, bool>();
        /// <summary>_orig_shape: the pids whose original collider is saved.</summary>
        public GdDict<int, bool> OrigShape = new GdDict<int, bool>();
        public GdDict<int, double> TauntT = new GdDict<int, double>();
        public GdDict<int, double> LastTaunt = new GdDict<int, double>();
        public GdDict<int, double> UseCd = new GdDict<int, double>();
        public GdDict<int, double> ScrapeCd = new GdDict<int, double>();
        public GdDict<int, int> Miss = new GdDict<int, int>();
        public GdDict<int, int> RawB = new GdDict<int, int>();
        public GdDict<int, Vector2> RawM = new GdDict<int, Vector2>();
        public List<PhNoise> Noises = new List<PhNoise>();
        public double PlayT;
        public bool Released;
        public double Now;
        public double Headstart = PhRules.Headstart;
        public GdDict<int, double> OrigMass = new GdDict<int, double>();
        public GdDict<int, int> TagsBy = new GdDict<int, int>();
        public GdDict<int, int> Survived = new GdDict<int, int>();
        public GdDict<int, int> WrongBy = new GdDict<int, int>();
        public GdDict<int, int> TauntsBy = new GdDict<int, int>();
        public GdDict<int, int> HitBy = new GdDict<int, int>();
        public int SideIt;
        public int SideCrowd;
        /// <summary>round_mode lab_m: "disguises", "wrong", "tags", "scrapes", "ball_hits", "ball_misses" (int),
        /// "last_stun" (double), "_taunts" (List of [pid, play_t snapped to 0.01, on purpose]).</summary>
        public GdDict<string, object> LabM = new GdDict<string, object>();
        /// <summary>Net.lab ("" in a real match; the bots read it).</summary>
        public string Lab = "";
        /// <summary>layout: this round's real scenery rows [kind, x, z, yaw(, base_y)] (LAYOUT in a classic house); round_seeds: the
        /// layout seed of each round so far (bot hunters only remember the classic house, seed 0).</summary>
        public List<double[]> Layout = new List<double[]>();
        public List<long> RoundSeeds = new List<long>();
        /// <summary>_bs: bot brains (game.gd:247).</summary>
        public GdDict<int, PhBotBrain> Bs = new GdDict<int, PhBotBrain>();
        /// <summary>_slots: pid -&gt; the spot a bot prop took (game.gd:248).</summary>
        public GdDict<int, Vector3> Slots = new GdDict<int, Vector3>();
    }

    /// <summary>A bot prop's chosen spot (find_slot's result): the decoy it copies, its kind, where to stand.</summary>
    public sealed record PhBotSlot(int Src, int Kind, Vector3 Pos);

    /// <summary>A bot brain (game.gd:1659-1662 _brain; away_from / moved_on / bolt_until are added by _bot_prop:
    /// AwayFrom null = not set, BoltUntil -1 = not set). The hunter fields (tgt, checked, goal, re, noise_t) are card
    /// P4-PH-06.</summary>
    public sealed class PhBotBrain
    {
        public PhBotSlot? Slot;
        public int Tgt;
        public Vector3 Goal = GdVec.Inf;
        public double Re;
        public double Since;
        public double Stuck;
        public double NoiseT = -10.0;
        public int Tick;
        public Vector3? AwayFrom;
        public bool MovedOn;
        public double BoltUntil = -1.0;
        /// <summary>Hunter (card P4-PH-06): the suspect's score ("tgt_score", 0 until set), things checked, hot and
        /// seen-moving things (eid -&gt; time), what it heard (where it thinks, when), the newest noise taken
        /// ("seen_t"), no ball near, a ball probe in the air (eid, time), visited sweep points, the sweep index.
        /// HasHeard = _bot_listen made the lists.</summary>
        public double TgtScore;
        public GdDict<int, bool> Checked = new GdDict<int, bool>();
        public bool HasHeard;
        public GdDict<int, double> Hot = new GdDict<int, double>();
        public GdDict<int, double> Moving = new GdDict<int, double>();
        public List<PhNoise> Heard = new List<PhNoise>();
        public double SeenT = -1.0;
        public bool NoBall;
        public (int Eid, double T)? Probe;
        public GdDict<int, double> Visited = new GdDict<int, double>();
        public int SweepI = -1;
    }
}
