using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// A networked thing (game.gd:19-24 KINDS: player, prop, kinematic, vehicle). Positions and velocities are in
    /// GODOT space (System.Numerics; see CONVENTIONS "Coordinates"): the implementation converts to and from the
    /// Unity Transform/Rigidbody. On the server, Position is the physics pose (rb.position); on a client it is the
    /// snapshot target. For where it is DRAWN this frame (Interp.drawn) use <see cref="DrawnPosition"/>.
    /// </summary>
    public interface IEntity
    {
        /// <summary><c>eid</c>: the entity id (game.gd:242 next_id), the same on every peer.</summary>
        int Eid { get; }
        /// <summary>"player", "prop", "kinematic" or "vehicle".</summary>
        string Kind { get; }
        /// <summary><c>puppet</c>: true on clients (a snapshot follower).</summary>
        bool Puppet { get; }
        /// <summary><c>is_instance_valid(n)</c>: false once despawned. Always check before using a stored reference.</summary>
        bool Valid { get; }
        Vec3 Position { get; set; }
        Quat Rotation { get; set; }
        /// <summary><c>global_basis.get_euler().y</c>, radians, Godot convention.</summary>
        float Yaw { get; }
        Vec3 Velocity { get; set; }
        Vec3 AngularVelocity { get; set; }
        float Mass { get; set; }
        /// <summary><c>last_v</c>: last tick's velocity (impact detection).</summary>
        Vec3 LastV { get; set; }
        /// <summary><c>freeze</c> (RigidBody3D.freeze).</summary>
        bool Freeze { get; set; }
        /// <summary><c>net_flags</c>: the int sent with every snapshot (player.gd:311-317, prop.gd:253).</summary>
        int NetFlags { get; set; }
        /// <summary>Interp.drawn_pos (interp.gd:17): where it is drawn this frame (client visuals only).</summary>
        Vec3 DrawnPosition { get; }
        void ApplyCentralImpulse(Vec3 impulse);
        void ApplyCentralForce(Vec3 force);
        /// <summary>Teleport: Godot set global_transform + reset_physics_interpolation (mode.gd:211-212).</summary>
        void Teleport(Vec3 pos, float yaw = 0f);
        /// <summary>The meta bag (<c>set_meta / get_meta / has_meta / remove_meta</c>, 291 set_meta calls). Keys are the
        /// GDScript meta names ("nograb", "last_toucher", "cookie"...). Prefer a typed field when porting a mode that
        /// owns the key; the bag stays for keys shared across files.</summary>
        GdDict<string, object?> Meta { get; }
    }

    /// <summary>
    /// The player body (scripts/entities/player.gd, a RigidBody3D in Godot). The members are the ones modes use
    /// (counted over games/ and scripts/modes/: global_position 1110, peer_id 886, linear_velocity 229, grab_target 202,
    /// team 193, knocked 109, vehicle 94, pname 84, aim_flat 77, facing 64, eliminated 63, ...).
    /// Bot code takes Core.Bots.IBotBody: wrap a player with BotBodyOf(p) (Game/Bots), never make IPlayer inherit it.
    /// </summary>
    public interface IPlayer : IEntity
    {
        int PeerId { get; }
        string PName { get; }
        Rgba Color { get; }
        int Team { get; set; }
        /// <summary><c>grab_target</c>: what this player holds, or null.</summary>
        IEntity? GrabTarget { get; }
        /// <summary><c>vehicle</c>: the seat this player is in, or null.</summary>
        IVehicle? Vehicle { get; }
        /// <summary><c>knocked</c>: seconds of knock-down left (0 = standing).</summary>
        double Knocked { get; set; }
        /// <summary><c>frozen</c> (round countdown: input zeroed on the server, player.gd:342-345).</summary>
        bool Frozen { get; set; }
        bool Eliminated { get; set; }
        /// <summary><c>benched</c>: sitting a round out; slaps don't knock (player.gd:2004).</summary>
        bool Benched { get; set; }
        /// <summary><c>facing</c>: the body's facing direction (flat).</summary>
        Vec3 Facing { get; }
        /// <summary><c>aim_flat</c>: the aim direction on the floor plane.</summary>
        Vec3 AimFlat { get; }
        /// <summary><c>aim</c>: the full aim direction from the input.</summary>
        Vec3 Aim { get; }
        /// <summary><c>slap_cd</c>.</summary>
        double SlapCooldown { get; set; }
        /// <summary><c>climbing</c>: the climb volume or null (Floor Is Lava).</summary>
        object? Climbing { get; }
        /// <summary><c>knock(dir, secs)</c>: knock the player down.</summary>
        void Knock(Vec3 impulse, double seconds);
        /// <summary><c>_release()</c>: drop what is held.</summary>
        void Release();
        /// <summary><c>_grab(target)</c>.</summary>
        bool Grab(IEntity target);
        /// <summary><c>seat_in(vehicle)</c> / <c>unseat()</c> (player.gd:2119-2141).</summary>
        void SeatIn(IVehicle v);
        void Unseat();
        /// <summary><c>mods</c>: per-mode movement modifiers (speed multipliers etc.), keyed as in player.gd.</summary>
        GdDict<string, double> Mods { get; }
    }

    /// <summary>A loose physics prop (scripts/entities/prop.gd): furniture, pies, balls. Spawn data = prop.gd setup(d).</summary>
    public interface IProp : IEntity
    {
        string PName { get; }
        /// <summary><c>health</c> 0..1 and the value in dollars (furniture modes).</summary>
        double Health { get; set; }
        double Value { get; }
        bool Dead { get; }
    }

    /// <summary>A vehicle (scripts/entities/vehicle.gd): carts, karts, chairs. kart = the kart drive state when it is one.</summary>
    public interface IVehicle : IEntity
    {
        string VehicleKind { get; }
        IReadOnlyList<IPlayer> Riders { get; }
        void Enter(IPlayer p);
        void Remove(IPlayer p, bool launch);
        void EjectAll(bool launch);
        /// <summary><c>kart</c>: kart_drive.gd state dictionary when this is a kart (null otherwise).</summary>
        object? Kart { get; }
    }

    /// <summary>Spawn data for <c>game.spawn(kind, where, data)</c>. GDScript passed a loose Dictionary
    /// ({"peer", "name", "color", "parts", "mass", ...}, see prop.gd setup / player.gd setup); it goes over the network
    /// to every client and late joiner, so keep it as data. Typed builders live next to each entity (PlayerSpawn, PropSpawn).</summary>
    public sealed class SpawnData
    {
        public GdDict<string, object?> Values = new GdDict<string, object?>();
    }
}
