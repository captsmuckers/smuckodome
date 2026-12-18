using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Entities;
using SmuckoDome.Net;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Game
{
    /// <summary>
    /// What a mode reaches through <c>game</c> (scripts/game.gd). Counted over games/, scripts/modes/, scripts/lobby/:
    /// players_by_peer 719, inputs 507, spawn 320, announce 317, fx 303, rig 240, entities 236, despawn 169, hud 121,
    /// mode 59, is_server 52, sfx 27, replay_level 18, mode_id 18, untape 13, prematch 13, vehicles 11.
    /// Implemented by GameSession (Claude, phase 2). Server-only members say so; calling them on a client is a bug.
    /// </summary>
    public interface IGame
    {
        bool IsServer { get; }
        string ModeId { get; }
        INetFacade Net { get; }
        /// <summary>The Net autoload's roster and flags (scripts/net.gd): players, lab, dedicated...</summary>
        IRoster Roster { get; }
        /// <summary>scripts/voice.gd (mode.gd voice_effect / voice_level / voice_range_boost / echo_zone reach it).</summary>
        SmuckoDome.Game.Voice.VoiceNet Voice { get; }

        /// <summary><c>players_by_peer</c>: peer -&gt; body, in spawn order (GdDict: iteration order matters).</summary>
        GdDict<int, IPlayer> PlayersByPeer { get; }
        /// <summary><c>entities</c>: eid -&gt; entity.</summary>
        GdDict<int, IEntity> Entities { get; }
        /// <summary>Server: <c>inputs</c>, peer -&gt; this tick's input. Bots and labs write here (round_mode.gd:699).</summary>
        GdDict<int, InputFrame> Inputs { get; }

        /// <summary>Server: <c>spawn(kind, where, data)</c> (game.gd:240-247): makes it here, logs it for late joiners,
        /// tells every client. kind = "player" | "prop" | "kinematic" | "vehicle".</summary>
        IEntity Spawn(string kind, Vec3 pos, float yaw, SpawnData data);
        /// <summary>Server: <c>despawn(eid)</c> (game.gd:276-286).</summary>
        void Despawn(int eid);

        /// <summary>Server: <c>announce(text, big)</c> (game.gd:1120): the banner on every screen. Keep texts the
        /// owner already accepted; no new on-screen text lines (owner rule).</summary>
        void Announce(string text, bool big = false);
        /// <summary>Server: <c>fx(kind, pos, size)</c>: effect + its sound on every peer (game.gd:1073).</summary>
        void Fx(string kind, Vec3 pos, double size = 1.0);
        /// <summary>Server: <c>sfx(event, pos, size, pitch, to_pid)</c> (game.gd:1089): sound only; to_pid &gt; 0 = only that
        /// player hears it, as an interface sound.</summary>
        void Sfx(string evt, Vec3 pos, double size = 1.0, double pitch = 1.0, int toPid = 0);
        /// <summary>Server: <c>set_board(text)</c> (game.gd:1133), the lobby board.</summary>
        void SetBoard(string text);

        /// <summary><c>replay_level</c>: the level key to build again after a practice round ("" = none).</summary>
        string ReplayLevel { get; }
        /// <summary><c>vehicles()</c> (game.gd:913).</summary>
        IReadOnlyList<IVehicle> Vehicles();
        /// <summary><c>tape / untape / taped_together</c> (game.gd:924-1011).</summary>
        void Tape(IEntity a, IEntity b, int by = 0);
        void Untape(IEntity a, int by = 0);
        bool TapedTogether(IEntity a, IEntity b);

        /// <summary>Client: the camera rig (<c>game.rig</c>, scripts/camera_rig.gd): yaw, pitch, aim. Null on a dedicated server.</summary>
        ICameraRig? Rig { get; }
        /// <summary>Client: the HUD (<c>game.hud</c>). Null on a dedicated server.</summary>
        IHud? Hud { get; }
        /// <summary>The pre-match screen state on the server (<c>game.prematch</c>, scripts/prematch.gd).</summary>
        IPrematch? Prematch { get; }
        /// <summary>Physics queries in Godot space (rays, shapes).</summary>
        IPhysicsQuery Physics { get; }
        /// <summary>Server: filler bots and bot helpers (scripts/bots.gd, scripts/bot_brain.gd).</summary>
        Bots.IBotDriver Bots { get; }
        /// <summary>Server: the stand-in for Godot's global generator (randi(), randf(), shuffle(), pick_random()).</summary>
        SmuckoDome.Core.Rng.GodotGlobalRandom Rng { get; }
        /// <summary>Server: the round-trip delay, debug lag, etc. are not here: see Net.</summary>
        void RequestMode(string id);
    }

    /// <summary>The Net autoload's roster and process flags (scripts/net.gd:27-39, 207-230, 324-333, 419).</summary>
    public interface IRoster
    {
        /// <summary><c>Net.players</c>: peer -&gt; (name, color), people only (no filler bots).</summary>
        GdDict<int, RosterEntry> Players { get; }
        bool IsBot(int pid);
        bool IsHost(int pid);
        bool IAmHost { get; }
        /// <summary>net.gd:7-9 signals player_joined / player_left / players_updated.</summary>
        event System.Action<int>? PlayerJoined;
        event System.Action<int>? PlayerLeft;
        event System.Action? PlayersUpdated;
        string Lab { get; }
        bool Dedicated { get; }
        bool ShortRounds { get; }
        void LogLine(string s);
    }

    public sealed class RosterEntry
    {
        public string Name = "";
        public Rgba Color;
        public string Look = "";
        /// <summary>net.gd:300 "outfit" (slot -&gt; item id): the server's copy of the wallet's (WalletNet _dress). Not
        /// synced to clients yet: other players' hats need the character rig.</summary>
        public GdDict<string, string> Outfit = new GdDict<string, string>();
        /// <summary>net.gd:419 is_bot: a --bot test client (always READY on the pre-match screen).</summary>
        public bool Bot;
        /// <summary>Optional "skill" a lab sets for a bot (bot_brain.gd:25-27).</summary>
        public double? Skill;
    }

    /// <summary>The client camera rig parts modes touch (scripts/camera_rig.gd): yaw/pitch (Godot radians/degrees as
    /// in the GDScript), the aim ray, distance.</summary>
    public interface ICameraRig
    {
        float Yaw { get; set; }
        float PitchDeg { get; set; }
        float Distance { get; set; }
        Vec3 Aim();
        Vec3 CamPosition { get; }
    }

    /// <summary>The client HUD (scripts/ui/hud.gd) as modes call it.</summary>
    public interface IHud
    {
        void Announce(string text, bool big);
        bool Blocking();
    }

    /// <summary>The server's pre-match state (scripts/prematch.gd) as modes read it.</summary>
    public interface IPrematch
    {
        object? Value(string id);
        bool IsAway(int pid);
        bool Practicing { get; }
        string StoreModeId { get; }
    }

    /// <summary>Raycasts and overlap tests in Godot space with Godot layer numbers (PhysicsLayers maps them to Unity layers).</summary>
    public interface IPhysicsQuery
    {
        /// <summary>intersect_ray: null when nothing is hit. exclude: entity ids to ignore.</summary>
        RayHit? Ray(Vec3 from, Vec3 to, uint godotMask, IReadOnlyList<int>? excludeEids = null);
        /// <summary>intersect_shape with a capsule (mode.gd:786-797): entities and static colliders overlapping it.</summary>
        IReadOnlyList<ShapeHit> Capsule(Vec3 center, float radius, float height, uint godotMask, IReadOnlyList<int>? excludeEids = null, int max = 8);
    }

    public struct RayHit
    {
        public Vec3 Position;
        public Vec3 Normal;
        /// <summary>The entity hit, or null for level geometry.</summary>
        public IEntity? Entity;
        /// <summary>Level geometry with meta "slippery" (World.SlipperyGround on the collider): players lose footing.</summary>
        public bool Slippery;
    }

    public struct ShapeHit
    {
        public IEntity? Entity;
        /// <summary>True for a rigid body (loose props), false for walls / static things.</summary>
        public bool IsRigid;
    }
}
