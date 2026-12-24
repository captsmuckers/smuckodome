using System;
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Transporting;
using SmuckoDome.Core.Net;

namespace SmuckoDome.Net
{
    /// <summary>
    /// INetFacade over FishNet 4.7.4 (port/PHASE2.md 1.2-1.6). Every message is one <see cref="SdPacket"/> broadcast:
    /// the id comes from <see cref="Register{T}"/>, the body is the message's own NetWriter bytes.
    /// <list type="bullet">
    /// <item>Roles: a dedicated server (server only), a host (server + a local player, pid 1, NO FishNet client: its
    /// own traffic is delivered in-process, as Godot's host called its _c_ methods directly), a client.</item>
    /// <item>Peer ids: 1 = server/host, a remote client = FishNet ClientId + 2 (INetFacade summary).</item>
    /// <item>Delivery: Reliable -> Channel.Reliable; Unreliable and UnreliableOrdered -> Channel.Unreliable.
    /// UnreliableOrdered gets a 16-bit Seq per (recipient, stream) from a SeqCounter and is filtered per sender by a
    /// SeqFilter (server: one per peer; client: one for the server).</item>
    /// <item>Bodies are decoded inside the FishNet callback into one reused message instance per id and side, then
    /// passed to the handlers synchronously: a handler must copy anything it keeps.</item>
    /// <item><see cref="Audience"/> is supplied by the roster (who has registered), see <see cref="AudienceSource"/>.</item>
    /// </list>
    /// </summary>
    public sealed class FishNetFacade : INetFacade, IDisposable
    {
        public enum Role { Server, Host, Client }

        readonly NetworkManager _nm;
        readonly Role _role;
        readonly Dictionary<Type, ushort> _ids = new Dictionary<Type, ushort>();
        readonly Dictionary<ushort, Func<INetMessage>> _make = new Dictionary<ushort, Func<INetMessage>>();
        readonly Dictionary<ushort, INetMessage> _clientMsg = new Dictionary<ushort, INetMessage>();
        readonly Dictionary<ushort, INetMessage> _serverMsg = new Dictionary<ushort, INetMessage>();
        readonly Dictionary<ushort, List<Action<INetMessage>>> _clientHandlers = new Dictionary<ushort, List<Action<INetMessage>>>();
        readonly Dictionary<ushort, List<Action<int, INetMessage>>> _serverHandlers = new Dictionary<ushort, List<Action<int, INetMessage>>>();

        /// <summary>Server: pid -&gt; connection, in connect order.</summary>
        readonly Dictionary<int, NetworkConnection> _conns = new Dictionary<int, NetworkConnection>();
        readonly List<int> _connOrder = new List<int>();
        /// <summary>Server: one counter per recipient pid; client: one for the server (key 1).</summary>
        readonly Dictionary<int, SeqCounter> _seqOut = new Dictionary<int, SeqCounter>();
        /// <summary>Server: one filter per sender pid; client: one for the server (key 1).</summary>
        readonly Dictionary<int, SeqFilter> _seqIn = new Dictionary<int, SeqFilter>();

        readonly NetWriter _w = new NetWriter();
        static readonly List<int> NoOne = new List<int>();

        /// <summary>Who has registered (the roster sets this; until then nobody is in the audience).</summary>
        public Func<IReadOnlyList<int>>? AudienceSource;

        /// <summary>Server: has this peer joined (the roster sets this)? From anybody else the host hears only their request to join:
        /// without the room's password no other message is even read.</summary>
        public Func<int, bool>? Joined;

        public FishNetFacade(NetworkManager nm, Role role)
        {
            _nm = nm;
            _role = role;
            if (role != Role.Client)
            {
                _nm.ServerManager.RegisterBroadcast<SdPacket>(OnServerPacket, requireAuthentication: false);
                _nm.ServerManager.OnRemoteConnectionState += OnRemoteState;
            }
            else
            {
                _nm.ClientManager.RegisterBroadcast<SdPacket>(OnClientPacket);
                _nm.ClientManager.OnClientConnectionState += OnClientState;
                _nm.ClientManager.OnAuthenticated += OnClientAuthenticated;
            }
        }

        public void Dispose()
        {
            if (_role != Role.Client)
            {
                _nm.ServerManager.UnregisterBroadcast<SdPacket>(OnServerPacket);
                _nm.ServerManager.OnRemoteConnectionState -= OnRemoteState;
            }
            else
            {
                _nm.ClientManager.UnregisterBroadcast<SdPacket>(OnClientPacket);
                _nm.ClientManager.OnClientConnectionState -= OnClientState;
                _nm.ClientManager.OnAuthenticated -= OnClientAuthenticated;
            }
        }

        // ------------------------------------------------------------------ INetFacade state

        public bool IsServer => _role != Role.Client;
        public bool HasLocalPlayer => _role != Role.Server;
        /// <summary>1 on a server/host, ClientId + 2 on a connected client, 0 before the client has its id.</summary>
        public int MyId
        {
            get
            {
                if (_role != Role.Client)
                    return 1;
                var c = _nm.ClientManager.Connection;
                return c != null && c.IsValid ? c.ClientId + 2 : 0;
            }
        }

        public IReadOnlyList<int> Audience => AudienceSource != null ? AudienceSource() : NoOne;

        /// <summary>The server's connected peers (registered or not), in connect order.</summary>
        public IReadOnlyList<int> ConnectedPeers => _connOrder;
        public bool IsConnected(int pid) => _conns.ContainsKey(pid);

        public int UnreliableMtu
        {
            get
            {
                int mtu = _nm.TransportManager.GetMTU((byte)Channel.Unreliable);
                return mtu - FishNetOverhead - SdPacketSerializers.EnvelopeBytes;
            }
        }

        /// <summary>FishNet's own bytes around a broadcast (Broadcasts.cs:16-31: PacketId 2 unpacked, the type key up to
        /// 3 packed, the data length up to 5 packed) plus a margin for the bundle header.</summary>
        public const int FishNetOverhead = 2 + 3 + 5 + 10;

        public uint Tick => _nm.TimeManager.LocalTick;

        /// <summary>A client's round trip to the server in seconds, as FishNet measures it (0 on a server).</summary>
        public double RoundTrip => _role == Role.Client ? _nm.TimeManager.RoundTripTime / 1000.0 : 0.0;

        public event Action<int>? PeerConnected;
        public event Action<int>? PeerDisconnected;
        /// <summary>Client: FishNet gave us our ClientId (MyId is valid now; send Register).</summary>
        public event Action? Ready;

        /// <summary>Stale UnreliableOrdered messages dropped so far, over every sender (labs and tests).</summary>
        public long DroppedStale
        {
            get
            {
                long n = 0;
                foreach (var kv in _seqIn)
                    n += kv.Value.Dropped;
                return n;
            }
        }

        // ------------------------------------------------------------------ registry and handlers

        public void Register<T>(ushort id) where T : INetMessage, new()
        {
            if (_make.TryGetValue(id, out _) && !_ids.TryGetValue(typeof(T), out _))
                throw new ArgumentException("message id " + id + " is already registered to another type");
            _ids[typeof(T)] = id;
            _make[id] = () => new T();
        }

        ushort IdOf<T>()
        {
            if (!_ids.TryGetValue(typeof(T), out ushort id))
                throw new InvalidOperationException("message type " + typeof(T).Name + " is not registered");
            return id;
        }

        public IDisposable OnClient<T>(Action<T> handler) where T : INetMessage, new()
        {
            ushort id = IdOf<T>();
            Action<INetMessage> h = m => handler((T)m);
            if (!_clientHandlers.TryGetValue(id, out var list))
                _clientHandlers[id] = list = new List<Action<INetMessage>>();
            list.Add(h);
            return new Handle(() => list.Remove(h));
        }

        public IDisposable OnServer<T>(Action<int, T> handler) where T : INetMessage, new()
        {
            ushort id = IdOf<T>();
            Action<int, INetMessage> h = (pid, m) => handler(pid, (T)m);
            if (!_serverHandlers.TryGetValue(id, out var list))
                _serverHandlers[id] = list = new List<Action<int, INetMessage>>();
            list.Add(h);
            return new Handle(() => list.Remove(h));
        }

        sealed class Handle : IDisposable
        {
            Action? _undo;
            public Handle(Action undo) { _undo = undo; }
            public void Dispose()
            {
                _undo?.Invoke();
                _undo = null;
            }
        }

        // ------------------------------------------------------------------ sending

        public void ToAll<T>(T msg, Delivery delivery, int stream = 0) where T : INetMessage
        {
            RequireServer();
            ushort id = IdOf<T>();
            var body = Encode(msg);
            var aud = Audience;
            for (int i = 0; i < aud.Count; i++)
            {
                int pid = aud[i];
                if (pid != 1)
                    SendTo(pid, id, body, delivery, stream);
            }
            if (HasLocalPlayer)
                DeliverClient(id, body);
        }

        public void ToPeer<T>(int pid, T msg, Delivery delivery, int stream = 0) where T : INetMessage
        {
            RequireServer();
            ushort id = IdOf<T>();
            var body = Encode(msg);
            if (pid == 1)
            {
                if (HasLocalPlayer)
                    DeliverClient(id, body);
                return;
            }
            SendTo(pid, id, body, delivery, stream);
        }

        public void ToSome<T>(Func<int, bool> who, T msg, Delivery delivery, int stream = 0) where T : INetMessage
        {
            RequireServer();
            ushort id = IdOf<T>();
            var body = Encode(msg);
            var aud = Audience;
            for (int i = 0; i < aud.Count; i++)
            {
                int pid = aud[i];
                if (pid != 1 && who(pid))
                    SendTo(pid, id, body, delivery, stream);
            }
            if (HasLocalPlayer && who(1))
                DeliverClient(id, body);
        }

        public void ToServer<T>(T msg, Delivery delivery, int stream = 0) where T : INetMessage
        {
            ushort id = IdOf<T>();
            var body = Encode(msg);
            if (_role != Role.Client)
            {
                if (HasLocalPlayer)
                    DeliverServer(1, id, body);
                return;
            }
            if (!_nm.ClientManager.Started)
                return;
            var p = new SdPacket { Id = id, Body = body };
            if (delivery == Delivery.UnreliableOrdered)
            {
                p.Stream = (byte)stream;
                p.Seq = SeqOut(1).Next(stream);
            }
            _nm.ClientManager.Broadcast(p, ChannelOf(delivery));
        }

        /// <summary>Server: the address a connected peer comes from ("" when unknown). For telling people apart, never for the log.</summary>
        public string AddressOf(int pid) => _role != Role.Client && _conns.ContainsKey(pid) ? _nm.TransportManager.Transport.GetConnectionAddress(pid - 2) : "";

        /// <summary>Server: how long nothing at all has come from a peer (seconds of our own ticks, so a stall of ours doesn't count). A running game
        /// says something every second (FishNet's ping) even with its player idle; one that crashed is dropped only after 60 s.</summary>
        public double SilentFor(int pid) =>
            _role != Role.Client && _conns.TryGetValue(pid, out var c) ? c.PacketTick.LocalTickDifference(_nm.TimeManager) / (double)NetNode.TickRate : 0.0;

        /// <summary>Server: drop a peer (net.gd:255-258 disconnect_peer).</summary>
        public void Disconnect(int pid)
        {
            if (_conns.TryGetValue(pid, out var c))
                c.Disconnect(false);
        }

        /// <summary>Restart an UnreliableOrdered stream on both sides' bookkeeping here (a mode load: PHASE2 1.4).</summary>
        public void ResetStream(int stream)
        {
            foreach (var kv in _seqOut)
                kv.Value.Reset(stream);
            foreach (var kv in _seqIn)
                kv.Value.Reset(stream);
        }

        /// <summary>(tests) every message as it leaves, whoever it's for.</summary>
        public Action<ushort, ArraySegment<byte>>? Outgoing;

        ArraySegment<byte> Encode<T>(T msg) where T : INetMessage
        {
            _w.Reset();
            msg.Write(_w);
            var body = _w.ToSegment();
            Outgoing?.Invoke(IdOf<T>(), body);
            return body;
        }

        void SendTo(int pid, ushort id, ArraySegment<byte> body, Delivery delivery, int stream)
        {
            if (!_conns.TryGetValue(pid, out var conn))
                return;   // a bot id or a peer that just left: Godot's _bcast skipped peers not in get_peers()
            var p = new SdPacket { Id = id, Body = body };
            if (delivery == Delivery.UnreliableOrdered)
            {
                p.Stream = (byte)stream;
                p.Seq = SeqOut(pid).Next(stream);
            }
            _nm.ServerManager.Broadcast(conn, p, requireAuthenticated: false, ChannelOf(delivery));
        }

        static Channel ChannelOf(Delivery d) => d == Delivery.Reliable ? Channel.Reliable : Channel.Unreliable;

        SeqCounter SeqOut(int pid)
        {
            if (!_seqOut.TryGetValue(pid, out var c))
                _seqOut[pid] = c = new SeqCounter();
            return c;
        }

        SeqFilter SeqIn(int pid)
        {
            if (!_seqIn.TryGetValue(pid, out var f))
                _seqIn[pid] = f = new SeqFilter();
            return f;
        }

        void RequireServer()
        {
            if (_role == Role.Client)
                throw new InvalidOperationException("server-only send on a client");
        }

        // ------------------------------------------------------------------ receiving

        void OnServerPacket(NetworkConnection conn, SdPacket p, Channel ch)
        {
            int pid = conn.ClientId + 2;
            _lost = null;
            if (Let(pid, p.Id, p.Body.Count) && (p.Seq == 0 || SeqIn(pid).Accept(p.Stream, p.Seq)))
                DeliverServer(pid, p.Id, p.Body);
            // (one that isn't reliable is sent again and again anyway: an input, a voice frame)
            if (_lost is Loss why && ch == Channel.Reliable)
                Lost?.Invoke(pid, why);
        }

        /// <summary>Why a player's message came to nothing.</summary>
        public enum Loss { TooLong, TooMany, Failed }
        Loss? _lost;
        /// <summary>Server: something a player asked for reliably came to nothing, and their game doesn't know (the session tells them).</summary>
        public event Action<int, Loss>? Lost;

        void OnClientPacket(SdPacket p, Channel ch)
        {
            if (p.Seq != 0 && !SeqIn(1).Accept(p.Stream, p.Seq))
                return;
            DeliverClient(p.Id, p.Body);
        }

        // ---- what the host takes from a client: only from somebody who joined, nothing too long, not without end; and one handler's
        // fault stays with that handler. Nobody is thrown out for any of it: it could be a fault of ours, and an innocent friend.

        readonly Dictionary<int, SendBudget> _budget = new Dictionary<int, SendBudget>();
        /// <summary>(tests) the reserve of the slower ones.</summary>
        public double DearKept = MessageLimits.DearKept;
        /// <summary>The slower ones, for what costs the host more (MessageLimits.Dear).</summary>
        readonly Dictionary<(int Pid, ushort Id), SendBudget> _dear = new Dictionary<(int, ushort), SendBudget>();
        /// <summary>What went wrong with whose messages, and how often: logged the first time, and how often it was when they leave (a flood of bad
        /// messages must not fill the log too).</summary>
        readonly Dictionary<(int Pid, ushort Id, string What), int> _told = new Dictionary<(int, ushort, string), int>();
        /// <summary>That many different ones of one player are kept and logged.</summary>
        const int MostKinds = 20;
        static readonly System.Diagnostics.Stopwatch Clock = System.Diagnostics.Stopwatch.StartNew();

        /// <summary>Messages dropped: from somebody who hasn't joined, too long, too many, unreadable; and faults in handlers.</summary>
        public long FromStrangers, TooLong, TooMany, Unreadable, Faults;
        /// <summary>Numbers in clients' messages that weren't numbers: read as 0, the message counts.</summary>
        public long NotNumbers;

        bool Let(int pid, ushort id, int bytes)
        {
            if (!_conns.ContainsKey(pid))
                return false;
            if (id != MessageIds.Register && !(Joined != null && Joined(pid)))
            {
                FromStrangers++;   // (also what an honest one sends right behind a refused request: not worth a line)
                return false;
            }
            if (bytes > MessageLimits.MaxBytes(id))
            {
                TooLong++;
                _lost = Loss.TooLong;
                Tell(pid, id, "too long", "is too long (" + bytes + " bytes)");
                return false;
            }
            if (!_budget.TryGetValue(pid, out var b))
                _budget[pid] = b = new SendBudget();
            if (!b.Take(bytes, Clock.Elapsed.TotalSeconds))
            {
                TooMany++;
                _lost = Loss.TooMany;
                Tell(pid, 0, "too many", "came on top of too many");
                return false;
            }
            if (Array.IndexOf(MessageLimits.Dear, id) >= 0)
            {
                if (!_dear.TryGetValue((pid, id), out var d))
                    _dear[(pid, id)] = d = new SendBudget(MessageLimits.DearRate, DearKept);
                if (!d.Take(bytes, Clock.Elapsed.TotalSeconds))
                {
                    TooMany++;
                    _lost = Loss.TooMany;
                    Tell(pid, id, "too many", "came on top of too many of its kind");
                    return false;
                }
            }
            return true;
        }

        void Tell(int pid, ushort id, string kind, string what)
        {
            if (First(pid, id, kind))
                UnityEngine.Debug.LogWarning("SmuckoDome.Net: dropped a message " + (id != 0 ? id + " " : "") + "from peer " + pid + ": it " + what);
        }

        /// <summary>Counts it. True: it's the first of its kind, worth a line in the log.</summary>
        bool First(int pid, ushort id, string kind)
        {
            if (_told.TryGetValue((pid, id, kind), out int n))
            {
                _told[(pid, id, kind)] = n + 1;
                return false;
            }
            int kinds = 0;
            foreach (var k in _told.Keys)
                if (k.Pid == pid) kinds++;
            if (kinds >= MostKinds)
                return false;
            _told[(pid, id, kind)] = 1;
            return true;
        }

        /// <summary>A peer is gone: how often what was logged once really happened, in one line, and forget it (the number goes to somebody else).</summary>
        void Sum(int pid)
        {
            var all = new List<(int Pid, ushort Id, string What)>();
            foreach (var k in _told.Keys)
                if (k.Pid == pid) all.Add(k);
            string s = "";
            foreach (var k in all)
            {
                if (_told[k] > 1) s += (s == "" ? "" : ", ") + (k.Id != 0 ? "message " + k.Id + " " : "") + k.What + " " + _told[k] + " times";
                _told.Remove(k);
            }
            if (s != "")
                UnityEngine.Debug.LogWarning("SmuckoDome.Net: peer " + pid + " is gone; what went wrong with their messages: " + s);
        }

        void DeliverServer(int pid, ushort id, ArraySegment<byte> body)
        {
            if (!_serverHandlers.TryGetValue(id, out var list) || list.Count == 0)
                return;
            var m = Decode(_serverMsg, id, body, pid);
            if (m == null)
                return;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (i >= list.Count)
                    continue;
                try
                {
                    list[i](pid, m);
                }
                catch (Exception e)
                {
                    // (FishNet would throw the sender out for it, or drop the rest of the packet)
                    Faults++;
                    _lost = Loss.Failed;
                    if (First(pid, id, "fault: " + Where(e)))
                        UnityEngine.Debug.LogException(e);
                }
            }
        }

        /// <summary>Which fault it is: its type and the line it came from (another one of the same message is news too).</summary>
        static string Where(Exception e)
        {
            string at = (e.StackTrace ?? "").TrimStart();
            int end = at.IndexOf('\n');
            return e.GetType().Name + " " + (end < 0 ? at : at.Substring(0, end)).TrimEnd();
        }

        void DeliverClient(ushort id, ArraySegment<byte> body)
        {
            if (!_clientHandlers.TryGetValue(id, out var list) || list.Count == 0)
                return;
            var m = Decode(_clientMsg, id, body);
            if (m == null)
                return;
            for (int i = list.Count - 1; i >= 0; i--)
                if (i < list.Count)
                    list[i](m);
        }

        /// <summary>pid: the client it came from (0: from the server).</summary>
        INetMessage? Decode(Dictionary<ushort, INetMessage> cache, ushort id, ArraySegment<byte> body, int pid = 0)
        {
            if (!cache.TryGetValue(id, out var m))
            {
                if (!_make.TryGetValue(id, out var make))
                    return null;   // an id this build does not know (a newer peer): drop
                cache[id] = m = make();
            }
            try
            {
                var r = new NetReader(body, finite: pid != 0);
                m.Read(r);
                if (r.NotNumbers > 0)
                {
                    NotNumbers += r.NotNumbers;
                    if (First(pid, id, "odd number"))   // (an honest game sent it: a fault of ours to find)
                        UnityEngine.Debug.LogWarning("SmuckoDome.Net: message " + id + " from peer " + pid + " has a number that isn't one, read as 0");
                }
            }
            catch (Exception e)
            {
                if (pid != 0)
                {
                    Unreadable++;
                    _lost = Loss.Failed;
                    Tell(pid, id, "unreadable", "can't be read (" + e.Message + ")");
                }
                else
                    UnityEngine.Debug.LogWarning("SmuckoDome.Net: dropped a bad message " + id + ": " + e.Message);
                return null;
            }
            return m;
        }

        // ------------------------------------------------------------------ connections

        void OnRemoteState(NetworkConnection conn, RemoteConnectionStateArgs args)
        {
            int pid = conn.ClientId + 2;
            if (args.ConnectionState == RemoteConnectionState.Started)
            {
                if (_conns.ContainsKey(pid))
                    return;
                _conns[pid] = conn;
                _connOrder.Add(pid);
                PeerConnected?.Invoke(pid);
            }
            else
            {
                if (!_conns.Remove(pid))
                    return;
                _connOrder.Remove(pid);
                _seqOut.Remove(pid);
                _seqIn.Remove(pid);
                _budget.Remove(pid);
                foreach (ushort dear in MessageLimits.Dear)
                    _dear.Remove((pid, dear));
                Sum(pid);
                PeerDisconnected?.Invoke(pid);
            }
        }

        void OnClientState(ClientConnectionStateArgs args)
        {
            if (args.ConnectionState == LocalConnectionState.Stopped)
            {
                _seqOut.Clear();
                _seqIn.Clear();
                PeerDisconnected?.Invoke(1);
            }
        }

        void OnClientAuthenticated()
        {
            PeerConnected?.Invoke(1);
            Ready?.Invoke();
        }
    }
}
