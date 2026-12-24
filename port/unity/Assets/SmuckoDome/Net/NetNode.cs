using System;
using System.Reflection;
using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Managing.Timing;
using FishNet.Managing.Transporting;
using FishNet.Transporting.Tugboat;
using UnityEngine;

namespace SmuckoDome.Net
{
    /// <summary>
    /// One FishNet NetworkManager + Tugboat built in code, with its <see cref="FishNetFacade"/>, so code outside
    /// SmuckoDome.Net never touches FishNet types (CONVENTIONS "Layout"). AppEntry uses one; PlayMode tests make a
    /// server and several clients in one process (port/PHASE2.md "Verified": persistence AllowMultiple, a
    /// SpawnablePrefabs object per manager). TimeManager: 60 Hz, physics not driven by FishNet (PHASE2 1.2).
    /// </summary>
    public sealed class NetNode : IDisposable
    {
        public const ushort TickRate = 60;

        public readonly GameObject Root;
        public readonly FishNetFacade Facade;
        readonly NetworkManager _nm;
        readonly Tugboat _tug;

        /// <summary>FishNet's tick (60 Hz): GameSession runs all simulation here (PHASE2 R2).</summary>
        public event Action? OnTick;

        NetNode(string name, FishNetFacade.Role role, bool allowMultiple)
        {
            Root = new GameObject(name);
            Root.SetActive(false);
            // FishNet's editor-only Reset/OnValidate logs "SpawnablePrefabs is null" as an error the moment the
            // component is added from code (NetworkManager.cs:509, :639-644), before the field below can be set; that
            // error fails PlayMode tests. Mute the logger for this one call (players never run OnValidate).
            bool log = Debug.unityLogger.logEnabled;
            Debug.unityLogger.logEnabled = false;
            try { _nm = Root.AddComponent<NetworkManager>(); }
            finally { Debug.unityLogger.logEnabled = log; }
            var bf = BindingFlags.NonPublic | BindingFlags.Instance;
            if (allowMultiple)
                typeof(NetworkManager).GetField("_persistence", bf)!.SetValue(_nm, NetworkManager.PersistenceType.AllowMultiple);
            typeof(NetworkManager).GetField("_spawnablePrefabs", bf)!.SetValue(_nm, ScriptableObject.CreateInstance<DefaultPrefabObjects>());
            _tug = Root.AddComponent<Tugboat>();
            Root.AddComponent<TransportManager>().Transport = _tug;
            var tm = Root.AddComponent<TimeManager>();
            typeof(TimeManager).GetField("_tickRate", bf)?.SetValue(tm, TickRate);
            typeof(TimeManager).GetField("_physicsMode", bf)?.SetValue(tm, FishNet.Managing.Timing.PhysicsMode.Disabled);
            Root.SetActive(true);
            Facade = new FishNetFacade(_nm, role);
            _nm.TimeManager.OnTick += Tick;
        }

        void Tick() => OnTick?.Invoke();

        /// <summary>FishNet's TimeManager._maximumFrameTicks (default 3): ticks run in one frame before the rest are
        /// dropped. In-process tests set 1 so a peer reads its messages between every two ticks, as a peer in its own
        /// process does; with 3, every message waits up to 3 ticks for the next frame's read when a loaded machine
        /// makes frames long.</summary>
        public int MaxFrameTicks
        {
            get => _nm.TimeManager is TimeManager t ? (byte)typeof(TimeManager).GetField("_maximumFrameTicks", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(t)! : 0;
            set => typeof(TimeManager).GetField("_maximumFrameTicks", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(_nm.TimeManager, (byte)Math.Clamp(value, 1, 25));
        }

        /// <summary>A dedicated server or a host (a host has a local player, pid 1, and no FishNet client).</summary>
        public static NetNode Server(string name, ushort port, bool dedicated, bool allowMultiple = false)
        {
            var n = new NetNode(name, dedicated ? FishNetFacade.Role.Server : FishNetFacade.Role.Host, allowMultiple);
            n._tug.SetPort(port);
            return n;
        }

        public static NetNode Client(string name, bool allowMultiple = false)
            => new NetNode(name, FishNetFacade.Role.Client, allowMultiple);

        /// <summary>False: it isn't listening (the port is taken). FishNet itself always says yes, and finds out as it goes through what the socket
        /// reported: so that is done here and now, not in the next frame.</summary>
        public bool StartServer(ushort port)
        {
            if (!_nm.ServerManager.StartConnection(port))
                return false;
            _tug.IterateIncoming(true);
            return _tug.GetConnectionState(true) == FishNet.Transporting.LocalConnectionState.Started;
        }
        public bool StartClient(string address, ushort port) => _nm.ClientManager.StartConnection(address, port);
        public bool ClientStarted => _nm.ClientManager.Started;
        public int ServerClientCount => _nm.ServerManager.Clients.Count;
        /// <summary>How much of the time to the next tick is gone (0..1).</summary>
        public double TickPercent => _nm.TimeManager.GetTickElapsedAsDouble() * TickRate;
        /// <summary>FishNet's own tick rate as configured (60 unless something overrode it).</summary>
        public ushort ConfiguredTickRate => _nm.TimeManager.TickRate;

        public void Stop()
        {
            if (_nm == null)
                return;
            if (_nm.ClientManager.Started)
                _nm.ClientManager.StopConnection();
            if (_nm.ServerManager.Started)
                _nm.ServerManager.StopConnection(true);
        }

        public void Dispose()
        {
            if (_nm != null)
                _nm.TimeManager.OnTick -= Tick;
            Stop();
            Facade.Dispose();
            if (Root != null)
                UnityEngine.Object.Destroy(Root);
        }
    }
}
