using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Platform;

namespace SmuckoDome.Core.Net
{
    /// <summary>One datagram socket to the room manager (Godot PacketPeerUDP after connect_to_host).</summary>
    public interface IBrowserSocket : IDisposable
    {
        void Send(string json);
        /// <summary>The next waiting datagram as UTF-8 text, or false when none is waiting.</summary>
        bool TryReceive(out string text);
    }

    /// <summary>One lobby in the manager's list (directory.gd:240-248 _room_list entry).</summary>
    public sealed class RoomInfo
    {
        public string Name = "";
        public int Port;
        public int Players;
        public int Max = 12;
        public string Mode = "";
        public bool Locked;
        public string Version = "";

        public static RoomInfo From(object? v)
        {
            var r = new RoomInfo();
            if (!(v is GdDict<string, object?> d))
                return r;
            r.Name = GdVar.Str(d.Get("name", ""));
            r.Port = (int)GdVar.Int(d.Get("port", 0L));
            r.Players = (int)GdVar.Int(d.Get("players", 0L));
            r.Max = (int)GdVar.Int(d.Get("max", 12L));
            r.Mode = GdVar.Str(d.Get("mode", ""));
            r.Locked = GdVar.Truthy(d.Get("locked", false));
            r.Version = GdVar.Str(d.Get("version", ""));
            return r;
        }
    }

    /// <summary>
    /// The game's side of the room manager protocol (scripts/browser.gd:1-140), engine-free: <see cref="List"/> asks for
    /// the lobbies (-&gt; <see cref="RoomsListed"/>), <see cref="Create"/> asks for a new one (-&gt; <see cref="Created"/>
    /// with its port, or <see cref="Error"/>). UDP drops packets, so a request repeats every 0.5 s until it is answered;
    /// a list gives up after 6 s, a create after 35 s (a lobby takes a few seconds to start). The caller calls
    /// <see cref="Tick"/> every frame. Not ported: browser.gd's content-pack download (Unity has no content packs; the
    /// client updates itself from GitHub releases, Core/Platform/UpdateCheck.cs).
    /// Lives in Core/Net, not Core/RoomManager (port/PHASE4.md P4-S-RM-02 named that folder), because the game build
    /// never compiles Core/RoomManager (its asmdef needs SMUCKO_ROOM_MANAGER).
    /// </summary>
    public sealed class BrowserClient : IDisposable
    {
        public const double Retry = 0.5;
        public const double GiveUp = 6.0;
        public const double CreateGiveUp = 35.0;

        readonly IClock _clock;
        readonly Func<string, string> _resolve;
        readonly Func<string, int, IBrowserSocket?> _connect;
        readonly Random _rng;
        IBrowserSocket? _sock;
        GdDict<string, object?>? _req;
        double _t, _age, _limit = GiveUp;

        public string Address { get; private set; } = "";
        /// <summary>What <see cref="Address"/> resolved to; joins use this so the name is looked up only once.</summary>
        public string Ip { get; private set; } = "";
        public int Port { get; private set; } = LaunchArgs.DefaultPort;
        /// <summary>The server's content info from the last list ({"version", ...}).</summary>
        public GdDict<string, object?> Info { get; private set; } = new GdDict<string, object?>();
        /// <summary>The last list said the manager can't start more lobbies.</summary>
        public bool Full { get; private set; }

        public event Action<List<RoomInfo>>? RoomsListed;
        public event Action<int, string>? Created;
        public event Action<string>? Error;

        /// <param name="resolve">host name -&gt; IP text ("" = unknown); <see cref="UdpBrowserSocket.Resolve"/>.</param>
        /// <param name="connect">(ip, port) -&gt; a socket, null when it can't be opened; <see cref="UdpBrowserSocket.Connect"/>.</param>
        public BrowserClient(IClock clock, Func<string, string> resolve, Func<string, int, IBrowserSocket?> connect, int seed = 0)
        {
            _clock = clock;
            _resolve = resolve;
            _connect = connect;
            _rng = new Random(seed != 0 ? seed : (int)(clock.TicksMsec() & 0x7fffffff) ^ 0x5d0c);
        }

        /// <summary>The real thing: DNS and a UDP socket.</summary>
        public static BrowserClient Udp(IClock clock) => new BrowserClient(clock, UdpBrowserSocket.Resolve, UdpBrowserSocket.Connect);

        /// <summary>browser.gd:30-41 open.</summary>
        public bool Open(string addr, int port)
        {
            Address = GdStrings.StripEdges(addr);
            Port = port;
            Ip = _resolve(Address);
            _sock?.Dispose();
            _sock = null;
            _req = null;
            if (Ip == "")
            {
                Error?.Invoke(GdFormat.F("Can't find the address '%s'.", Address));
                return false;
            }
            _sock = _connect(Ip, port);
            if (_sock == null)
            {
                Error?.Invoke(GdFormat.F("Can't reach %s:%d.", Address, (long)port));
                return false;
            }
            return true;
        }

        public void List() => Start(new GdDict<string, object?> { ["op"] = "list" }, GiveUp);

        /// <summary>browser.gd:48-49: the nonce lets the manager answer retries of the same request.</summary>
        public void Create(string roomName, string pass) =>
            Start(new GdDict<string, object?>
            {
                ["op"] = "create", ["name"] = roomName, ["pass"] = pass,
                ["nonce"] = GdFormat.F("%d-%d", _clock.TicksMsec() * 1000, (long)(uint)_rng.Next()),
            }, CreateGiveUp);

        public bool Busy => _req != null;

        /// <summary>The op of the request in flight ("" when idle).</summary>
        public string Pending => _req != null ? GdVar.Str(_req.Get("op", "")) : "";

        void Start(GdDict<string, object?> req, double limit)
        {
            _req = req;
            _limit = limit;
            _age = 0.0;
            _t = 0.0;
        }

        /// <summary>browser.gd:112-140 _process.</summary>
        public void Tick(double dt)
        {
            if (_req == null || _sock == null)
                return;
            _age += dt;
            _t -= dt;
            if (_t <= 0.0)
            {
                _t = Retry;
                _sock.Send(GdJson.Stringify(_req));
            }
            while (_sock != null && _sock.TryReceive(out string text))
            {
                if (!(GdJson.Parse(text) is GdDict<string, object?> msg))
                    continue;
                string want = Pending;
                switch (GdVar.Str(msg.Get("op", "")))
                {
                    case "rooms":
                        if (want == "list")
                        {
                            _req = null;
                            Info = msg.Get("content", null) as GdDict<string, object?> ?? new GdDict<string, object?>();
                            Full = GdVar.Truthy(msg.Get("full", false));
                            var rooms = new List<RoomInfo>();
                            if (msg.Get("rooms", null) is List<object?> l)
                                foreach (var r in l)
                                    rooms.Add(RoomInfo.From(r));
                            RoomsListed?.Invoke(rooms);
                        }
                        break;
                    case "created":
                        if (want == "create")
                        {
                            _req = null;
                            Created?.Invoke((int)GdVar.Int(msg.Get("port", 0L)), GdVar.Str(msg.Get("name", "")));
                        }
                        break;
                    case "error":
                        if (_req != null)
                        {
                            _req = null;
                            Error?.Invoke(GdVar.Str(msg.Get("msg", "Server error.")));
                        }
                        break;
                }
            }
            if (_req != null && _age > _limit)
            {
                string was = Pending;
                _req = null;
                string where = Address == Ip ? Address : GdFormat.F("%s (%s)", Address, Ip);
                Error?.Invoke(was == "list"
                    ? GdFormat.F("No answer from %s, port %d. Is the address right, the server app running and UDP %d open?", where, (long)Port, (long)Port)
                    : "The server didn't start in time.");
            }
        }

        public void Dispose()
        {
            _sock?.Dispose();
            _sock = null;
            _req = null;
        }
    }

    /// <summary>The real <see cref="IBrowserSocket"/>: a connected UdpClient, polled without blocking.</summary>
    public sealed class UdpBrowserSocket : IBrowserSocket
    {
        readonly UdpClient _udp;

        UdpBrowserSocket(UdpClient udp) => _udp = udp;

        /// <summary>net.gd:89-96 resolve: an IP stays as it is; a name is looked up (IPv4 first). "" when unknown.</summary>
        public static string Resolve(string address)
        {
            address = GdStrings.StripEdges(address);
            if (address == "")
                return "";
            if (IPAddress.TryParse(address, out var ip))
                return ip.ToString();
            try
            {
                var all = Dns.GetHostAddresses(address);
                foreach (var a in all)
                    if (a.AddressFamily == AddressFamily.InterNetwork)
                        return a.ToString();
                return all.Length > 0 ? all[0].ToString() : "";
            }
            catch (SocketException) { return ""; }
            catch (ArgumentException) { return ""; }
        }

        public static IBrowserSocket? Connect(string ip, int port)
        {
            try
            {
                var addr = IPAddress.Parse(ip);
                var udp = new UdpClient(addr.AddressFamily);
                udp.Connect(addr, port);
                return new UdpBrowserSocket(udp);
            }
            catch (SocketException) { return null; }
            catch (FormatException) { return null; }
        }

        public void Send(string json)
        {
            var b = Encoding.UTF8.GetBytes(json);
            try { _udp.Send(b, b.Length); }
            catch (SocketException) { }   // (nobody there yet: the retry and the give-up handle it, as in Godot)
            catch (ObjectDisposedException) { }
        }

        public bool TryReceive(out string text)
        {
            text = "";
            try
            {
                while (_udp.Available > 0)
                {
                    var from = new IPEndPoint(IPAddress.Any, 0);
                    var b = _udp.Receive(ref from);
                    text = Encoding.UTF8.GetString(b);
                    return true;
                }
            }
            catch (SocketException) { }   // (ICMP "port unreachable" after a send to a closed port)
            catch (ObjectDisposedException) { }
            return false;
        }

        public void Dispose() => _udp.Dispose();
    }
}
