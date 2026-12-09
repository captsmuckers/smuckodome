using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using SmuckoDome.Core.RoomManager;

namespace SmuckoDome.RoomManagerApp
{
    /// <summary>The manager's UDP port (Godot UDPServer.listen(port): every address, IPv6 dual-stack when there is one).
    /// Answers go out from the same port, to the address the packet came from.</summary>
    sealed class UdpPort : IDisposable
    {
        readonly Socket _s;
        readonly byte[] _buf = new byte[65536];

        UdpPort(Socket s) { _s = s; }

        public static UdpPort? Open(int port)
        {
            Socket? s = null;
            try
            {
                if (Socket.OSSupportsIPv6)
                {
                    s = new Socket(AddressFamily.InterNetworkV6, SocketType.Dgram, ProtocolType.Udp) { DualMode = true };
                    s.Bind(new IPEndPoint(IPAddress.IPv6Any, port));
                }
            }
            catch (SocketException)
            {
                s?.Dispose();
                s = null;
            }
            try
            {
                if (s == null)
                {
                    s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                    s.Bind(new IPEndPoint(IPAddress.Any, port));
                }
            }
            catch (SocketException)
            {
                s?.Dispose();
                return null;
            }
            if (OsTools.Windows)
            {
                // SIO_UDP_CONNRESET off: otherwise an ICMP "port unreachable" (a client that went away) makes the next
                // receive throw on Windows.
                try { s.IOControl(unchecked((int)0x9800000C), new byte[] { 0, 0, 0, 0 }, null); }
                catch (SocketException) { }
            }
            s.Blocking = false;
            return new UdpPort(s);
        }

        /// <summary>Waits up to <paramref name="micros"/> for a packet.</summary>
        public void Wait(int micros)
        {
            try { _s.Poll(micros, SelectMode.SelectRead); }
            catch (SocketException) { }
        }

        /// <summary>Every packet that is waiting: (sender, UTF-8 text).</summary>
        public void Drain(Action<IUdpPeer, string> onPacket)
        {
            for (int guard = 0; guard < 1000; guard++)
            {
                EndPoint from = _s.AddressFamily == AddressFamily.InterNetworkV6 ? new IPEndPoint(IPAddress.IPv6Any, 0) : new IPEndPoint(IPAddress.Any, 0);
                int n;
                try
                {
                    if (_s.Available <= 0)
                        return;
                    n = _s.ReceiveFrom(_buf, ref from);
                }
                catch (SocketException e) when (e.SocketErrorCode == SocketError.WouldBlock)
                {
                    return;
                }
                catch (SocketException)
                {
                    continue;   // (a reset from a dead client; keep reading)
                }
                onPacket(new Peer(this, (IPEndPoint)from), Encoding.UTF8.GetString(_buf, 0, n));
            }
        }

        void SendTo(IPEndPoint to, string json)
        {
            var b = Encoding.UTF8.GetBytes(json);
            try { _s.SendTo(b, to); }
            catch (SocketException) { }
        }

        public void Dispose() => _s.Dispose();

        sealed class Peer : IUdpPeer
        {
            readonly UdpPort _port;
            readonly IPEndPoint _ep;

            public Peer(UdpPort port, IPEndPoint ep)
            {
                _port = port;
                _ep = ep;
                // "::ffff:127.0.0.1" for IPv4 on a dual-stack socket, as Godot reported it (directory.gd:188 accepts it).
                Ip = ep.Address.ToString();
            }

            public string Ip { get; }
            public void Send(string json) => _port.SendTo(_ep, json);
        }
    }

    /// <summary>directory.gd:307-336 _http_tick: a tiny polled HTTP/1.1 server, one request per connection, 20 s to send
    /// the request, then the answer and close. The request body is ignored (every action is in the query string).</summary>
    sealed class HttpPort : IDisposable
    {
        readonly TcpListener _l;
        readonly List<Conn> _conns = new List<Conn>();

        sealed class Conn
        {
            public Socket S = null!;
            public readonly StringBuilder Req = new StringBuilder();
            public DateTime Opened;
        }

        HttpPort(TcpListener l) { _l = l; }

        public static HttpPort? Open(int port)
        {
            try
            {
                TcpListener l;
                if (Socket.OSSupportsIPv6)
                {
                    l = new TcpListener(IPAddress.IPv6Any, port);
                    l.Server.DualMode = true;
                }
                else
                    l = new TcpListener(IPAddress.Any, port);
                l.Start();
                return new HttpPort(l);
            }
            catch (SocketException)
            {
                try
                {
                    var l = new TcpListener(IPAddress.Any, port);
                    l.Start();
                    return new HttpPort(l);
                }
                catch (SocketException) { return null; }
            }
        }

        public void Poll(RoomManager m)
        {
            while (_l.Pending())
            {
                var s = _l.AcceptSocket();
                s.Blocking = false;
                _conns.Add(new Conn { S = s, Opened = DateTime.UtcNow });
            }
            var buf = new byte[8192];
            for (int i = _conns.Count - 1; i >= 0; i--)
            {
                var c = _conns[i];
                bool drop = (DateTime.UtcNow - c.Opened).TotalSeconds > 20.0 || c.Req.Length > 16384;
                try
                {
                    while (!drop && c.S.Available > 0)
                    {
                        int n = c.S.Receive(buf);
                        if (n <= 0)
                            break;
                        c.Req.Append(Encoding.UTF8.GetString(buf, 0, n));
                    }
                }
                catch (SocketException e) when (e.SocketErrorCode == SocketError.WouldBlock) { }
                catch (SocketException) { drop = true; }
                string req = c.Req.ToString();
                if (!drop && req.Contains("\r\n\r\n"))
                {
                    Answer(m, c.S, req);
                    drop = true;
                }
                if (drop)
                {
                    try { c.S.Shutdown(SocketShutdown.Both); }
                    catch (SocketException) { }
                    c.S.Dispose();
                    _conns.RemoveAt(i);
                }
            }
        }

        static void Answer(RoomManager m, Socket s, string req)
        {
            var lines = req.Split(new[] { "\r\n" }, StringSplitOptions.None);
            var first = lines[0].Split(' ');
            string method = first.Length > 0 ? first[0] : "";
            string target = first.Length > 1 ? first[1] : "";
            bool proxied = false;
            for (int i = 1; i < lines.Length && lines[i] != ""; i++)
            {
                string h = lines[i].ToLowerInvariant();
                if (h.StartsWith("x-forwarded-for:") || h.StartsWith("x-real-ip:") || h.StartsWith("forwarded:"))
                    proxied = true;
            }
            string ip = s.RemoteEndPoint is IPEndPoint ep ? ep.Address.ToString() : "";
            var r = m.HandleHttp(method, target, ip, proxied);
            var head = new StringBuilder();
            head.Append("HTTP/1.1 ").Append(r.Status).Append(' ').Append(r.Reason).Append("\r\n");
            if (r.Status == 200)
                head.Append("Content-Type: ").Append(r.ContentType).Append("\r\nCache-Control: no-store\r\n");
            if (r.Location != "")
                head.Append("Location: ").Append(r.Location).Append("\r\n");
            head.Append("Content-Length: ").Append(r.Body.Length).Append("\r\nConnection: close\r\n\r\n");
            try
            {
                s.Blocking = true;
                s.SendTimeout = 5000;
                s.Send(Encoding.UTF8.GetBytes(head.ToString()));
                if (r.Body.Length > 0)
                    s.Send(r.Body);
            }
            catch (SocketException) { }
        }

        public void Dispose()
        {
            foreach (var c in _conns)
                c.S.Dispose();
            _l.Stop();
        }
    }
}
