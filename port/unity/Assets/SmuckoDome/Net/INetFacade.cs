using System;
using System.Collections.Generic;
using SmuckoDome.Core.Net;

namespace SmuckoDome.Net
{
    /// <summary>
    /// The only networking API game code uses. Implemented once over FishNet (FishNetFacade, Claude, phase 2); modes,
    /// tables and UI never touch FishNet types, so the transport can change without touching them.
    ///
    /// How the Godot build sends things, and what each becomes here:
    /// <list type="bullet">
    /// <item>Reliable events to clients: <c>@rpc("authority", "call_remote", "reliable") func _c_x(...)</c> plus a
    ///   broadcaster (game.gd:1113-1117 <c>_bcast</c>, grandmas_nap/game.gd:593-607 <c>_send_to</c> / <c>_fx_all</c>,
    ///   world_buttons.gd:619 <c>bcast</c>). Becomes a message class and <see cref="ToAll{T}"/> / <see cref="ToPeer{T}"/>
    ///   with <see cref="Delivery.Reliable"/>. The host's own copy: <see cref="ToAll{T}"/> also calls the local handler
    ///   when this process has a local player (the GDScript did <c>callv(method, args)</c> when not dedicated).</item>
    /// <item>Mode state at 10 Hz: <c>_c_state(d: Dictionary)</c> sent unreliable_ordered (grandmas_nap/game.gd:1495-1505,
    ///   every 0.1 s at :854-857), kept in <c>_cl</c> and drawn in _process. Becomes a typed state message with
    ///   <see cref="Delivery.UnreliableOrdered"/>.</item>
    /// <item>Sounds and effects: <c>_c_fx</c> / <c>_c_sfx</c> unreliable (game.gd:1073-1110). Use <see cref="Delivery.Unreliable"/>.
    ///   Game code calls IGame.Fx / IGame.Sfx, not this directly.</item>
    /// <item>Client to server: <c>@rpc("any_peer", "call_remote", "reliable") func s_press(...)</c> with
    ///   <c>multiplayer.get_remote_sender_id()</c>. Becomes <see cref="ToServer{T}"/> on the client and
    ///   <see cref="OnServer{T}"/> on the server; the handler gets the sender's peer id. Always re-check on the server
    ///   (Net.players.has(pid), range, rate), as the GDScript did.</item>
    /// <item>Entity spawn / despawn (game.gd:240-298), snapshots at 30 Hz (game.gd:718-803), HUD at 5 Hz (game.gd:397-422),
    ///   input every tick (game.gd:620-709): owned by SmuckoDome.Game's GameSession and SnapshotSystem on top of this
    ///   facade, not by modes.</item>
    /// </list>
    /// Peer ids keep Godot's numbering: 1 = the server/host, clients get their FishNet ClientId + 2 (so 0 = "nobody" and
    /// 1 = server stay free, as in GDScript). Bots and filler use ids 800+ / 900+ and never have a connection.
    /// </summary>
    public interface INetFacade
    {
        /// <summary>Godot <c>multiplayer.is_server()</c> / <c>game.is_server</c>.</summary>
        bool IsServer { get; }
        /// <summary>This process has a local player (host or client, not a dedicated server).</summary>
        bool HasLocalPlayer { get; }
        /// <summary><c>Net.my_id()</c> (net.gd:215): 1 on the host, the client's peer id on a client.</summary>
        int MyId { get; }
        /// <summary>Connected, registered peers that should receive game traffic (<c>Net.audience()</c>, net.gd:372),
        /// excluding 1. Spectators included.</summary>
        IReadOnlyList<int> Audience { get; }

        /// <summary>
        /// Register a message type once per process (both sides), before connecting. id is a stable number written in
        /// one table: SmuckoDome.Net.MessageIds (core 1-99, modes 100+ in blocks of 20 per mode, listed there).
        /// </summary>
        void Register<T>(ushort id) where T : INetMessage, new();

        /// <summary>Server: send to every peer in <see cref="Audience"/>; plus the local handler when HasLocalPlayer.
        /// stream: messages on the same stream are ordered/dropped together for UnreliableOrdered (e.g. one per mode state).</summary>
        void ToAll<T>(T msg, Delivery delivery, int stream = 0) where T : INetMessage;
        /// <summary>Server: send to one peer (pid 1 = the local handler, ids without a connection = dropped).
        /// Godot: rpc_id(pid, ...) and _send_to (grandmas_nap/game.gd:593-598).</summary>
        void ToPeer<T>(int pid, T msg, Delivery delivery, int stream = 0) where T : INetMessage;
        /// <summary>Server: send to the peers this predicate accepts (interest zones, teams).</summary>
        void ToSome<T>(Func<int, bool> who, T msg, Delivery delivery, int stream = 0) where T : INetMessage;
        /// <summary>Client (or host): send to the server. On the host this calls the server handler directly with pid 1.</summary>
        void ToServer<T>(T msg, Delivery delivery, int stream = 0) where T : INetMessage;

        /// <summary>Client side handler (also runs on the host for ToAll/ToPeer(1)). Returns a handle; dispose it when the
        /// mode unloads (modes register in their setup and dispose in OnDestroy).</summary>
        IDisposable OnClient<T>(Action<T> handler) where T : INetMessage, new();
        /// <summary>Server side handler: (sender peer id, message).</summary>
        IDisposable OnServer<T>(Action<int, T> handler) where T : INetMessage, new();

        /// <summary>The largest payload one unreliable message may carry without fragmenting (game.gd:712 SNAP_CHUNK was
        /// sized for 1392). SnapshotSystem sizes its chunks from this.</summary>
        int UnreliableMtu { get; }

        /// <summary>Server tick and client tick come from FishNet's TimeManager at 60 Hz (Godot physics_ticks_per_second=60,
        /// project.godot:30). Game code ticks from SmuckoDome.Game, never from Update for simulation.</summary>
        uint Tick { get; }
        /// <summary>Server: drop a connected peer (net.gd:255-258 <c>disconnect_peer</c>, after a refusal). Phase 2 addition.</summary>
        void Disconnect(int pid);
        event Action<int>? PeerConnected;
        event Action<int>? PeerDisconnected;
    }

    /// <summary>
    /// Own-player movement prediction (docs/designs/game_feel_guide.md "Tier 2"; designed into phase 2, switched on
    /// per mode, Floor Is Lava first). Only walking, sprinting, jumping, air control, mantling and climbing are
    /// predicted; grabs, carries, knock-downs and vehicles call <see cref="Suspend"/>.
    /// The body's movement step is ONE function both sides call with the same input (Core.Net.IPredictedMover<TState>.Step).
    /// Phase 2 decision (port/PHASE2.md "Prediction"): our own input echo over INetFacade (Core.Net.PredictionClient,
    /// ServerInputQueue, OwnStateMsg), not FishNet's replicate/reconcile; game code only sees this interface.
    /// </summary>
    public interface IPrediction
    {
        /// <summary>The mode turned prediction on (ModeBase.PredictMovement).</summary>
        bool Enabled { get; }
        /// <summary>Client: an input frame was sampled for tick `seq`; run the step locally and remember it.</summary>
        void LocalInput(in InputFrame input, uint seq);
        /// <summary>Client: the server's state for my body arrived with the last input it applied (OwnStateMsg: the
        /// whole mover state, hidden timers included, so a replay starts from the right place). If the error is over
        /// the margin, re-run the stored inputs after LastSeq and blend the drawn body over ~0.1 s (never snap).
        /// (Phase 2: was (lastSeq, position, velocity, flags); position and velocity alone can't replay a jump buffer.)</summary>
        void ServerState(OwnStateMsg msg);
        /// <summary>Server-driven for a while (grab, carry, knock-down, vehicle): the client follows snapshots.</summary>
        void Suspend(bool suspended);
    }

    // IPredictedMover moved to port/core/Net/Prediction.cs as IPredictedMover<TState> (phase 2): the reconcile logic
    // (PredictionClient, ServerInputQueue) is engine-free and tested with dotnet. IPrediction above is implemented by
    // SmuckoDome.Net.PredictionDriver, a thin wrapper over Core.Net.PredictionClient (port/PHASE2.md "Prediction").
}
