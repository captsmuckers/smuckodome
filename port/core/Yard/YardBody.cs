using System.Collections.Generic;
using System.Numerics;

namespace SmuckoDome.Core.Yard
{
    /// <summary>
    /// A body the yard games watch (a prop, a vehicle or a player), as the rules see it: Godot's entity node with
    /// the parts of RigidBody3D / prop.gd / player.gd the yard reads (scripts/lobby/part.gd, courts.gd, throws.gd,
    /// toys.gd). The engine side copies its bodies into these before a tick and applies what the rules changed
    /// (through <see cref="IYardWorld"/>) after. Meta keys become fields: grabbers, last_toucher, float_pid, let_go,
    /// nograb, slot, is_player, is_vehicle.
    /// </summary>
    public sealed class YardBody
    {
        public int Eid;
        /// <summary>global_position.</summary>
        public Vector3 Pos;
        /// <summary>global_basis.y (the body's up axis).</summary>
        public Vector3 Up = new Vector3(0, 1, 0);
        public Vector3 Vel;
        public Vector3 AngVel;
        /// <summary>meta "grabbers" (part.gd held: &gt; 0).</summary>
        public int Grabbers;
        /// <summary>meta "last_toucher".</summary>
        public int LastToucher;
        public bool Freeze;
        /// <summary>data.toy (or data.kind for vehicles).</summary>
        public string Toy = "";
        public float Mass = 1f;
        /// <summary>is a RigidBody3D (the gear rules skip other bodies).</summary>
        public bool Rigid = true;
        public bool IsPlayer;
        public bool IsVehicle;
        /// <summary>A vehicle's crew count (vehicle.gd crew()).</summary>
        public int Crew;
        /// <summary>meta "float_pid" (a balloon tied to a player); 0 = none.</summary>
        public int FloatPid;
        /// <summary>meta "let_go" (a balloon floating off).</summary>
        public bool LetGo;
        /// <summary>meta "nograb".</summary>
        public bool NoGrab;
        /// <summary>meta "slot" (toys.gd), -1 = none.</summary>
        public int Slot = -1;
        public double GravityScale = 1.0;
        public double LinearDamp;

        // players (player.gd)
        public int PeerId;
        public string PName = "";
        /// <summary>vehicle != null.</summary>
        public bool InVehicle;
        public YardBody? GrabTarget;
        public bool GrabLock;
        /// <summary>_ground() != null.</summary>
        public bool OnGround;
        /// <summary>aim_flat.</summary>
        public Vector3 AimFlat;
    }

    /// <summary>
    /// The engine side of the yard games (part.gd's helpers and the game / mode calls they make). Every call that
    /// changes something is a method, in the order the rules make it; the rules themselves change the
    /// <see cref="YardBody"/> fields first (a put moves the body, a freeze freezes it) and then tell the world.
    /// </summary>
    public interface IYardWorld
    {
        /// <summary>part.gd alive: the body with that id, null when it is gone.</summary>
        YardBody? Alive(int eid);
        /// <summary>game.players_by_peer.has(pid).</summary>
        bool HasPlayer(int pid);
        /// <summary>game.players_by_peer.get(pid).</summary>
        YardBody? Player(int pid);
        /// <summary>mode.pname_of(pid).</summary>
        string PNameOf(int pid);
        /// <summary>mode.players(), in join order.</summary>
        IReadOnlyList<YardBody> Players { get; }
        /// <summary>game.entities.values(), a snapshot in spawn order (players included).</summary>
        IReadOnlyList<YardBody> Entities { get; }

        /// <summary>game.spawn(kind "prop" / "vehicle", Transform3D(basis from rotDeg, pos), data with this toy).</summary>
        YardBody Spawn(string kind, string toy, Vector3 pos, Vector3 rotDeg);
        void Despawn(int eid);

        /// <summary>part.gd note (to one player's screen).</summary>
        void Note(int pid, string text, bool big);
        /// <summary>game.announce.</summary>
        void Announce(string text);
        void Fx(string name, Vector3 pos, double size);
        void Sfx(string ev, Vector3 pos, double size, double pitch);
        /// <summary>courts.gd bcast("_c_boards", [hoop, lane]).</summary>
        void Boards(string hoop, string lane);
        /// <summary>to_peer(pid, "_c_me", [d]) of a part ("throws" / "toys").</summary>
        void Me(int pid, string part, IReadOnlyList<KeyValuePair<string, object>> d);
        /// <summary>toys.gd bcast("_c_gust", [pos, dir]).</summary>
        void Gust(Vector3 pos, Vector3 dir);
        /// <summary>toys.gd bcast("_c_wash", [eid]).</summary>
        void Wash(int eid);

        /// <summary>part.gd put: the body is at pos with this rotation, still (the rules already set its fields).</summary>
        void Put(YardBody e, Vector3 pos, Vector3 rotDeg);
        /// <summary>part.gd drop_all: everyone holding it lets go.</summary>
        void Drop(YardBody e);
        /// <summary>e.freeze = on (the rules already set e.Freeze).</summary>
        void Freeze(YardBody e, bool on);
        void Gravity(YardBody e, double scale);
        void Damp(YardBody e, double damp);
        /// <summary>vehicle eject_all.</summary>
        void Eject(YardBody e);
        void Force(YardBody e, Vector3 f);
        void Impulse(YardBody e, Vector3 j);
        /// <summary>player knock(t).</summary>
        void Knock(YardBody e, double t);
        /// <summary>player _release() (and grab_lock).</summary>
        void Release(YardBody p);
        /// <summary>The rules set e.Vel / e.AngVel directly (the trampoline, a balloon let go, a blast's spin,
        /// the balloon ceiling). Not a recorded call in Godot: the engine side just applies it.</summary>
        void Velocity(YardBody e);
        /// <summary>The rules set e.Pos (and e.Up) directly: a balloon tied to a player, the balloon ceiling.
        /// Not a recorded call in Godot.</summary>
        void Moved(YardBody e);
    }
}
