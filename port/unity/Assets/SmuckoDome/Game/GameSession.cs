using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.Snapshots;
using SmuckoDome.Game.Space;
using SmuckoDome.Net;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Game
{
    /// <summary>
    /// The match runner, scripts/game.gd (phase 2 step 3 part): modes (request / server_load_mode / _c_load_mode,
    /// game.gd:170-236), entities and the spawn log (game.gd:240-309), late join (game.gd:327-345), the tick order of
    /// game.gd:355-400 and the snapshots (through <see cref="SnapshotSystem"/>).
    /// <para>Ticking: <see cref="Tick"/> runs once per FishNet tick (60 Hz; the caller subscribes it to NetNode.OnTick),
    /// never from Update (PHASE2 R2). Order, as in Godot (the game node's _physics_process, then its entities', then the
    /// physics step): client snapshot jumps/ramps; a pending mode load; the mode's server tick; the 30 Hz snapshot;
    /// every entity's Step; the physics step.</para>
    /// <para>Physics: every session owns a Unity scene with its own PhysicsScene (LocalPhysicsMode.Physics3D) and
    /// steps it itself, so a server and its clients can share one process (PlayMode labs) without their bodies
    /// touching. In a real build there is one session per process; the result is the same.</para>
    /// <para>Not in step 3: player bodies (step 4: "player" has no kind registered yet, so SpawnPlayer only logs),
    /// input, HUD, results, pre-match, fx/sfx/announce messages, tape, vehicles. Those members throw
    /// NotImplementedException until their step.</para>
    /// </summary>
    public sealed class GameSession : IGame, IDisposable
    {
        public const double Dt = 1.0 / 60.0;

        readonly INetFacade _net;
        readonly Roster _roster;
        readonly IModeRegistry _modes;
        readonly List<IDisposable> _subs = new List<IDisposable>();
        readonly Scene _scene;
        readonly PhysicsScene _phys;
        readonly Dictionary<string, Func<GameObject, EntityBase>> _kinds = new Dictionary<string, Func<GameObject, EntityBase>>();
        readonly List<EntityBase> _stepList = new List<EntityBase>();
        GameObject? _modeGo;
        string _pendingMode = "";
        int _nextId = 1;

        /// <summary>game.gd:55 spawn_log (server): eid -&gt; what to replay to a late joiner.</summary>
        public readonly GdDict<int, SpawnMsg> SpawnLog = new GdDict<int, SpawnMsg>();
        public SnapshotSystem Snaps { get; }
        public ModeBase? Mode { get; private set; }
        public string ModeId { get; private set; } = "";
        /// <summary>game.gd:65 _state ("play" until the round/results steps land).</summary>
        public string State { get; private set; } = "play";

        /// <summary>Client: a LoadMode arrived and the mode is built (labs, tests).</summary>
        public event Action<string>? ModeLoaded;

        public GameSession(string name, INetFacade net, Roster roster, IModeRegistry modes, long rngSeed = 0)
        {
            _net = net;
            _roster = roster;
            _modes = modes;
            Rng = new GodotGlobalRandom(rngSeed);
            _scene = SceneManager.CreateScene(name + "_" + Guid.NewGuid().ToString("N").Substring(0, 6),
                new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            _phys = _scene.GetPhysicsScene();
            _kinds["prop"] = go => go.AddComponent<PropBody>();
            Snaps = new SnapshotSystem(net, CollectSnap, () => Mode != null && Mode.NetZones,
                pid => Mode != null ? Mode.PeerZone(pid) : "", IsConnected, eid => Entities.TryGetValue(eid, out var e) ? e as IPuppet : null);
            if (net.IsServer)
            {
                _roster.PlayerJoined += OnPlayerJoined;
                _roster.PlayerLeft += OnPlayerLeft;
            }
            else
            {
                _subs.Add(net.OnClient<LoadModeMsg>(m => ClientLoadMode(m.Id)));
                _subs.Add(net.OnClient<SpawnMsg>(OnSpawnMsg));
                _subs.Add(net.OnClient<DespawnMsg>(m => ClientDespawn(m.Eid)));
            }
        }

        /// <summary>The session's messages (every process, before connecting, with Roster.RegisterMessages).</summary>
        public static void RegisterMessages(INetFacade net)
        {
            net.Register<LoadModeMsg>(MessageIds.LoadMode);
            net.Register<SpawnMsg>(MessageIds.Spawn);
            net.Register<DespawnMsg>(MessageIds.Despawn);
            net.Register<SnapshotMsg>(MessageIds.Snapshot);
        }

        /// <summary>Add an entity kind (game.gd:19-24 KINDS). "prop" is built in; "player" arrives with PlayerBody.</summary>
        public void RegisterKind(string kind, Func<GameObject, EntityBase> make) => _kinds[kind] = make;

        public void Dispose()
        {
            for (int i = 0; i < _subs.Count; i++)
                _subs[i].Dispose();
            _subs.Clear();
            _roster.PlayerJoined -= OnPlayerJoined;
            _roster.PlayerLeft -= OnPlayerLeft;
            Snaps.Dispose();
            if (_scene.IsValid() && _scene.isLoaded)
                SceneManager.UnloadSceneAsync(_scene);
        }

        bool IsConnected(int pid) => _net is FishNetFacade f ? f.IsConnected(pid) : pid != 1;

        // ------------------------------------------------------------------ the tick (game.gd:355-400)

        public void Tick()
        {
            double dt = Dt;
            if (!_net.IsServer)
                Snaps.ClientTick(dt);   // game.gd:356-359 _apply_jumps, _apply_ramps
            if (_net.IsServer)
            {
                _roster.ServerTick(dt);
                if (_pendingMode != "")
                {
                    string m = _pendingMode;
                    _pendingMode = "";
                    ServerLoadMode(m);
                    return;   // game.gd:360-364
                }
                // (game.gd:365 _send_local_input: step 4)
                if (Mode != null)
                {
                    if (State == "play")
                        Mode.ServerTick(dt);   // (bots, world buttons, falls, tape: later steps)
                    Snaps.ServerTick(dt);      // game.gd:393-396
                    // (HUD every 0.2 s, game.gd:397-422: a later step)
                }
            }
            StepEntities(dt);
            _phys.Simulate((float)dt);
        }

        /// <summary>Each entity's _physics_process (after the game node's, in tree = spawn order).</summary>
        void StepEntities(double dt)
        {
            _stepList.Clear();
            foreach (var kv in Entities)
                if (kv.Value is EntityBase e)
                    _stepList.Add(e);
            for (int i = 0; i < _stepList.Count; i++)
                if (_stepList[i].Valid)
                    _stepList[i].Step(dt);
        }

        void CollectSnap(List<SnapEntity> into)
        {
            bool zoned = Mode != null && Mode.NetZones;
            foreach (var kv in Entities)
            {
                if (!(kv.Value is EntityBase e) || !e.Valid)
                    continue;
                into.Add(new SnapEntity(e.Eid, e.NetSync, e.Position, e.Rotation, e.NetFlags, zoned ? Mode!.NetZone(e) : ""));
            }
        }

        // ------------------------------------------------------------------ modes (game.gd:170-236)

        public void RequestMode(string id) => _pendingMode = id;

        /// <summary>game.gd:181-200 server_load_mode (the slice part: no pre-match, teams, records or bots yet).</summary>
        public void ServerLoadMode(string id)
        {
            State = "play";
            Bcast(new LoadModeMsg { Id = id }, Delivery.Reliable);
            ClientLoadMode(id);
            Mode!.ServerStart();
            var order = _roster.Players.Keys();
            for (int i = 0; i < order.Count; i++)
                SpawnPlayer(order[i]);
            _roster.LogLine(GdFormat.F("Mode: %s", Mode.Title));
        }

        /// <summary>game.gd:213-236 _c_load_mode (both sides; the client gets it as a message).</summary>
        public void ClientLoadMode(string id)
        {
            if (_modeGo != null)
            {
                foreach (var kv in Entities)
                    if (kv.Value is EntityBase e)
                        e.Remove();
                UnityEngine.Object.Destroy(_modeGo);
            }
            Entities.Clear();
            PlayersByPeer.Clear();
            if (_net.IsServer)
                SpawnLog.Clear();
            Snaps.Reset();
            ModeId = id;
            _modeGo = new GameObject("Mode_" + id);
            SceneManager.MoveGameObjectToScene(_modeGo, _scene);
            Mode = _modes.Create(id, _modeGo);
            Mode.Game = this;
            Mode.Configure();
            Mode.BuildStatic();
            ModeLoaded?.Invoke(id);
        }

        // ------------------------------------------------------------------ entities (game.gd:240-309)

        public GdDict<int, IEntity> Entities { get; } = new GdDict<int, IEntity>();
        public GdDict<int, IPlayer> PlayersByPeer { get; } = new GdDict<int, IPlayer>();
        public GdDict<int, InputFrame> Inputs { get; } = new GdDict<int, InputFrame>();

        /// <summary>game.gd:240-247 spawn, with an upright yaw (the IGame signature).</summary>
        public IEntity Spawn(string kind, Vec3 pos, float yaw, SpawnData data)
            => SpawnAt(kind, pos, Quat.CreateFromAxisAngle(Vec3.UnitY, yaw), data.Values);

        /// <summary>game.gd:240-247 spawn(kind, xform, data).</summary>
        public IEntity SpawnAt(string kind, Vec3 pos, Quat rot, GdDict<string, object?> data)
        {
            int id = _nextId;
            _nextId += 1;
            var msg = new SpawnMsg { Eid = id, Kind = kind, Pos = pos, Rot = rot, Data = data };
            SpawnLog[id] = msg;
            var n = Make(id, kind, pos, rot, data);
            Bcast(msg, Delivery.Reliable);
            return n;
        }

        void OnSpawnMsg(SpawnMsg m)
        {
            if (Mode != null)   // game.gd:250-253
                Make(m.Eid, m.Kind, m.Pos, m.Rot, m.Data);
        }

        /// <summary>game.gd:256-273 _make.</summary>
        EntityBase Make(int id, string kind, Vec3 pos, Quat rot, GdDict<string, object?> data)
        {
            if (!_kinds.TryGetValue(kind, out var make))
                throw new ArgumentException("no entity kind '" + kind + "' registered");
            var go = new GameObject("E" + id);
            go.SetActive(false);
            go.transform.SetParent(_modeGo!.transform, false);
            go.AddComponent<Rigidbody>();
            var n = make(go);
            go.SetActive(true);   // (Awake now: the Rigidbody is found)
            n.Eid = id;
            n.Game = this;
            n.Setup(data);
            n.Position = pos;   // placed before it is stepped: never at the origin for a step (game.gd:264-267)
            n.Rotation = rot;
            n.ResetInterpolation();
            Entities[id] = n;
            if (n is IPlayer p && data.TryGetValue("peer", out var peer))
                PlayersByPeer[(int)GdVar.Int(peer)] = p;
            if (!_net.IsServer)
                n.MakePuppet();
            return n;
        }

        /// <summary>game.gd:276-286 despawn.</summary>
        public void Despawn(int eid)
        {
            if (!Entities.ContainsKey(eid))
                return;
            SpawnLog.Remove(eid);
            ClientDespawn(eid);
            Bcast(new DespawnMsg { Eid = eid }, Delivery.Reliable);
        }

        /// <summary>game.gd:289-298 _c_despawn.</summary>
        public void ClientDespawn(int eid)
        {
            Entities.TryGetValue(eid, out var n);
            Entities.Remove(eid);
            Snaps.Forget(eid);
            if (n == null)
                return;
            foreach (var pid in PlayersByPeer.Keys())
                if (ReferenceEquals(PlayersByPeer[pid], n))
                    PlayersByPeer.Remove(pid);
            if (n is EntityBase e)
                e.Remove();
        }

        /// <summary>game.gd:301-309 spawn_player.</summary>
        public void SpawnPlayer(int pid)
        {
            if (!_roster.Players.ContainsKey(pid) || PlayersByPeer.ContainsKey(pid) || Mode == null)
                return;
            if (!_kinds.ContainsKey("player"))
                return;   // PlayerBody is phase 2 step 4
            var info = _roster.Players[pid];
            int idx = _roster.Players.Keys().IndexOf(pid);
            var d = new GdDict<string, object?> { ["peer"] = (long)pid, ["name"] = info.Name, ["look"] = info.Look };
            foreach (var kv in Mode.SpawnData(pid).Values)
                d[kv.Key] = kv.Value;
            var p = SpawnAt("player", Mode.SpawnPoint(pid, idx), Quat.Identity, d);
            if (p is IPlayer ip)
                Mode.OnPlayerSpawned(ip);
        }

        /// <summary>game.gd:327-335 _on_player_joined: the mode, the spawn log, the body (the announce comes with the
        /// HUD messages).</summary>
        void OnPlayerJoined(int pid)
        {
            if (pid == 1 || Mode == null)
                return;
            _net.ToPeer(pid, new LoadModeMsg { Id = ModeId }, Delivery.Reliable);
            foreach (var kv in SpawnLog)
                _net.ToPeer(pid, kv.Value, Delivery.Reliable);
            SpawnPlayer(pid);
        }

        /// <summary>game.gd:342-349 _on_player_left.</summary>
        void OnPlayerLeft(int pid)
        {
            if (PlayersByPeer.TryGetValue(pid, out var p))
                Despawn(p.Eid);
            Inputs.Remove(pid);
            if (Mode != null && State != "results")
                Mode.OnPlayerLeft(pid);
        }

        /// <summary>game.gd:1113-1117 _bcast: every registered, connected peer but 1.</summary>
        void Bcast<T>(T msg, Delivery d) where T : INetMessage
        {
            if (_net.IsServer)
                _net.ToSome(NotLocal, msg, d);
        }

        static readonly Func<int, bool> NotLocal = pid => pid != 1;

        // ------------------------------------------------------------------ IGame (the rest)

        public bool IsServer => _net.IsServer;
        public INetFacade Net => _net;
        public IRoster Roster => _roster;
        public GodotGlobalRandom Rng { get; }
        public string ReplayLevel => "";
        public ICameraRig? Rig => null;
        public IHud? Hud => null;
        public IPrematch? Prematch => null;
        public IPhysicsQuery Physics => throw new NotImplementedException("IPhysicsQuery: phase 2 step 4");
        public Bots.IBotDriver Bots => throw new NotImplementedException("bots: phase 2 step 9");
        public void Announce(string text, bool big = false) => _roster.LogLine("(announce) " + text);
        public void Fx(string kind, Vec3 pos, double size = 1.0) { }
        public void Sfx(string evt, Vec3 pos, double size = 1.0, double pitch = 1.0, int toPid = 0) { }
        public void SetBoard(string text) => throw new NotImplementedException("board: phase 2 step 8");
        public IReadOnlyList<IVehicle> Vehicles() => Array.Empty<IVehicle>();
        public void Tape(IEntity a, IEntity b, int by = 0) => throw new NotImplementedException("tape: phase 3");
        public void Untape(IEntity a, int by = 0) => throw new NotImplementedException("tape: phase 3");
        public bool TapedTogether(IEntity a, IEntity b) => false;
    }
}
