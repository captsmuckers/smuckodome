// The Floor Is Lava match rules' data (card P4-FIL-02): the player bodies, furniture bodies and pieces the rules read
// and move, and the engine calls they make. They mirror the fakes of tools/port_export/lava_rules.gd field for field;
// the PC side (FIL-16) wraps the real Rigidbodies in them. Golden: port/golden/lava_rules.
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.FloorIsLava
{
    /// <summary>One engine call, as the exporter's array: Kind then Args in order. Kinds: "sfx" (kind, pos, vol, pitch),
    /// "fx" (kind, pos, s), "say" (text, big), "despawn" (eid), "spawn" (eid, name, pos, yaw radians | null, vel),
    /// "respawn" (pid, pos), "pk_off" (pid), "release" (pid), "imp" (pid, v), "shatter" (eid), "torque" (eid, v),
    /// "state" (), "lids" (lk copy), "en_open" (f), "end" (winners), "force" (eid, f, r), "cforce" (eid, f).</summary>
    public sealed class LavaCall
    {
        public readonly string Kind;
        public readonly object?[] Args;

        public LavaCall(string kind, params object?[] args) { Kind = kind; Args = args; }
    }

    /// <summary>A player's body as the rules see it (player.gd fields the game.gd rules read or write).</summary>
    public sealed class LavaPlayer
    {
        public int PeerId;
        public string Pname = "";
        public Vector3 Pos;                 // global_position
        public Vector3 LinearVelocity, AngularVelocity, LastV;
        public bool Eliminated;
        public double GravityScale = 1.0;
        public bool Parkour = true;
        public int CollisionLayer = 1;
        public int CollisionMask = 3;
        public bool HasGrabTarget;          // grab_target != null
        public bool GrabLock;
        public double SlapCd;
        public Vector3 AimFlat = new Vector3(0, 0, -1);
        public double Mass = 1.0;
        public double Knocked;
        public double AirT;                 // _air_t
        public bool Mantling;               // not _mantle.is_empty()
        public bool Climbing;               // climbing != null
        public int Mantles;                 // pk_stats.mantles
        public bool NoGrab;                 // meta "nograb"
        /// <summary>_ground(): null (in the air), Static (a static collider) or the furniture body under them.</summary>
        public object? Ground;
        // the bots read these too (FIL-13/14): player.gd facing, _jump_buf, _feet_ground(), _climb_n(climbing)
        public Vector3 Facing = new Vector3(0, 0, -1);
        public double JumpBuf;
        /// <summary>_feet_ground(): null or a body (the rays under the feet).</summary>
        public object? FeetGround;
        /// <summary>_climb_n(climbing) while Climbing (player.gd 1278-1284: the volume's climb_n, else away from it).</summary>
        public Vector3 ClimbN;
        /// <summary>Calls made on this body (pk_off, release, imp), drained after the game's own.</summary>
        public readonly List<LavaCall> Log = new List<LavaCall>();

        /// <summary>A static collider (fixtures, floors) as a _ground() result.</summary>
        public static readonly object Static = new object();
    }

    /// <summary>A furniture body (a prop RigidBody3D; also the lurker's splash blob): its transform as basis columns
    /// BX, BY, BZ (Godot basis.x / .y / .z) and origin Pos.</summary>
    public sealed class LavaBody
    {
        public int Eid;
        public bool Dead;
        public Vector3 BX = new Vector3(1, 0, 0), BY = new Vector3(0, 1, 0), BZ = new Vector3(0, 0, 1);
        public Vector3 Pos;
        public Vector3 LinearVelocity, AngularVelocity, LastV;
        public double Mass = 1.0;
        public double Health = 1.0;
        public int State;
        public int CollisionLayer = 1;
        public bool Frozen, CanSleep = true;
        public double LinearDamp, AngularDamp;
        /// <summary>meta "lurker" (a splash blob: who threw it; 0 = none).</summary>
        public int Lurker;
        /// <summary>Calls made on this body (force, cforce, torque, shatter), drained after the players'.</summary>
        public readonly List<LavaCall> Log = new List<LavaCall>();
    }

    /// <summary>game.gd pieces[i]: {"e", "k", "s", "lift", "sink", "b", "burn", "wet", "tipped", "wet_t", "f"} (+ "pushed").</summary>
    public sealed class LavaPiece
    {
        public LavaBody E = null!;
        public string K = "";
        public Vector3 S;
        public double Lift;
        public bool Sink;
        public double B;
        public double Burn;
        public bool Wet, Tipped, Pushed;
        public double WetT = -1.0;
        public int F;
    }

    /// <summary>game.gd _bot_plan[pid] (2838): {"k", "r", "i", "t", "wait", "tries"} + the keys bot_input adds
    /// (null = absent): "sk_set", "decoy", "decoy_t", "jd", "lr", "lj", "lunged", "stall", "jh".</summary>
    public sealed class LavaBotPlan
    {
        public int K, R, I, Tries;
        public double T, Wait;
        public bool? SkSet, Lr, Lj, Lunged;
        public Vector3? Decoy;
        public double? DecoyT, Jd, Stall, Jh;
    }

    /// <summary>game.gd _nav_c[pid] (3138): {"t": clock, "d": the way, "k": floor, "goal"}.</summary>
    public sealed class LavaNavCache
    {
        public double T;
        public Vector3 D;
        public int K;
        public Vector3 Goal;
    }

    /// <summary>A KINDS row (game.gd:164-187). Null / 0 = the key is absent.</summary>
    public sealed record LavaKind(string Name, Vector3 Size, double Mass, double Lift, double? Burn, bool Sink, bool Tall,
        bool Grab, string? Model, Rgba? Color);

    /// <summary>game.inputs[pid] as the lurker code reads it: "m", "b", "a" (a null = absent).</summary>
    public sealed class LavaInput
    {
        public Vector2 M;
        public int B;
        public Vector3? A;
    }
}
