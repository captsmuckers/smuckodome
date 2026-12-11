using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace SmuckoDome.Core.Net
{
    /// <summary>
    /// The queues of scripts/fake_lag.gd:89-152 Proxy, without the sockets: packets in each direction wait their own
    /// fake one-way delay; some are lost. Draw order per packet is exactly the GDScript's: <c>lost()</c>, then
    /// <c>one_way()</c> only if kept (fake_lag.gd:131-132, 136-137). Packets are NOT reordered-and-dropped here
    /// (a UDP relay passes everything through; the transport's own sequencing does the rest), and a packet whose
    /// delay is shorter overtakes an earlier one, as in the GDScript (jitter reorders).
    /// </summary>
    public sealed class FakeLagRelayQueue
    {
        public readonly FakeLagSpec Lag;
        /// <summary>fake_lag.gd:126 up: [due, bytes] client -&gt; server.</summary>
        public readonly List<(double Due, byte[] Pkt)> Up = new List<(double, byte[])>();
        /// <summary>fake_lag.gd:127 down: server -&gt; client.</summary>
        public readonly List<(double Due, byte[] Pkt)> Down = new List<(double, byte[])>();

        public FakeLagRelayQueue(FakeLagSpec lag) { Lag = lag; }

        /// <summary>fake_lag.gd:132-133: a packet from our client.</summary>
        public void FromClient(byte[] pkt, double now)
        {
            if (!Lag.Lost())
                Up.Add((now + Lag.OneWay(), pkt));
        }

        /// <summary>fake_lag.gd:136-138: a packet from the server.</summary>
        public void FromServer(byte[] pkt, double now)
        {
            if (!Lag.Lost())
                Down.Add((now + Lag.OneWay(), pkt));
        }

        /// <summary>fake_lag.gd:145-152 _flush: send everything due by `now` in queue order, keep the rest.</summary>
        public static void Flush(List<(double Due, byte[] Pkt)> q, double now, Action<byte[]> send)
        {
            int keep = 0;
            for (int i = 0; i < q.Count; i++)
            {
                var e = q[i];
                if (e.Due <= now)
                    send(e.Pkt);
                else
                    q[keep++] = e;
            }
            q.RemoveRange(keep, q.Count - keep);
        }
    }

    /// <summary>
    /// fake_lag.gd:89-152 Proxy: a UDP relay on 127.0.0.1 between our client transport and the real server, on its own
    /// thread so packet timing doesn't depend on the frame rate (net.gd:104-114 starts it on --fake-lag, then joins
    /// 127.0.0.1:port). Plain .NET sockets (Unity Mono and the dotnet tests both run it). The spec's rng is used from
    /// the relay thread only.
    /// </summary>
    public sealed class UdpFakeLagProxy : IDisposable
    {
        public readonly FakeLagSpec Lag;
        /// <summary>The local port to connect the client transport to (0 = not started).</summary>
        public int Port { get; private set; }
        Socket? _cl;   // faces our client (bound to 127.0.0.1:0)
        Socket? _sv;   // faces the server (connected)
        Thread? _thread;
        volatile bool _running;
        readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();

        public UdpFakeLagProxy(FakeLagSpec lag) { Lag = lag; }

        /// <summary>fake_lag.gd:101-112 start: returns the local port, 0 on failure.</summary>
        public int Start(string ip, int serverPort)
        {
            int port = Open(ip, serverPort);
            if (port == 0)
                return 0;
            _running = true;
            _thread = new Thread(Loop) { IsBackground = true, Name = "fake-lag" };
            _thread.Start();
            return port;
        }

        int Open(string ip, int serverPort)
        {
            try
            {
                _cl = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                _cl.Bind(new IPEndPoint(IPAddress.Loopback, 0));
                _sv = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                _sv.Connect(new IPEndPoint(IPAddress.Parse(ip), serverPort));
            }
            catch (Exception)
            {
                Stop();
                return 0;
            }
            Port = ((IPEndPoint)_cl.LocalEndPoint!).Port;
            return Port;
        }

        /// <summary>Like <see cref="Start"/>, but no relay thread: the owner calls <see cref="Pump"/> with its own clock
        /// (in-process tests: once a tick, on game time). A starved relay thread on a loaded machine stretches the round
        /// trip past the spec; pumped from the game loop, each leg takes the spec's delay in ticks.</summary>
        public int StartManual(string ip, int serverPort)
        {
            int port = Open(ip, serverPort);
            if (port != 0)
                _manual = new ManualState(Lag);
            return port;
        }

        /// <summary>One relay step at `now` (seconds on the owner's clock): receive what is waiting on both sockets,
        /// send what is due. For a proxy started with <see cref="StartManual"/>.</summary>
        public void Pump(double now)
        {
            if (_manual == null || _cl == null || _sv == null)
                return;
            Step(_manual, now, _cl, _sv);
        }

        sealed class ManualState
        {
            public readonly FakeLagRelayQueue Q;
            public readonly byte[] Buf = new byte[65536];
            public EndPoint Client = new IPEndPoint(IPAddress.Any, 0);
            public bool HaveClient;
            public ManualState(FakeLagSpec lag) { Q = new FakeLagRelayQueue(lag); }
        }
        ManualState? _manual;

        /// <summary>fake_lag.gd:114-121 stop.</summary>
        public void Stop()
        {
            _running = false;
            if (_thread != null && _thread.IsAlive)
                _thread.Join();
            _thread = null;
            _cl?.Close();
            _sv?.Close();
            _cl = null;
            _sv = null;
        }

        public void Dispose() => Stop();

        /// <summary>fake_lag.gd:123-142 _loop.</summary>
        void Loop()
        {
            var st = new ManualState(Lag);
            var cl = _cl!;
            var sv = _sv!;
            while (_running)
            {
                Step(st, _clock.Elapsed.TotalSeconds, cl, sv);
                Thread.Sleep(0);
                SpinWait(250);
            }
        }

        static void Step(ManualState st, double now, Socket cl, Socket sv)
        {
            var q = st.Q;
            var buf = st.Buf;
            try
            {
                while (cl.Available > 0)
                {
                    EndPoint from = new IPEndPoint(IPAddress.Any, 0);
                    int n = cl.ReceiveFrom(buf, ref from);
                    st.Client = from;
                    st.HaveClient = true;
                    q.FromClient(Copy(buf, n), now);
                }
                while (sv.Available > 0)
                {
                    int n = sv.Receive(buf);
                    q.FromServer(Copy(buf, n), now);
                }
            }
            catch (SocketException)
            {
                // (a refused packet on loopback: the GDScript ignored errors too)
            }
            FakeLagRelayQueue.Flush(q.Up, now, p => { try { sv.Send(p); } catch (SocketException) { } });
            if (st.HaveClient)
            {
                var to = st.Client;
                FakeLagRelayQueue.Flush(q.Down, now, p => { try { cl.SendTo(p, to); } catch (SocketException) { } });
            }
        }

        static byte[] Copy(byte[] b, int n)
        {
            var o = new byte[n];
            Buffer.BlockCopy(b, 0, o, 0, n);
            return o;
        }

        /// <summary>OS.delay_usec(250) (fake_lag.gd:142): Thread.Sleep has 1 ms granularity, so sleep 0 and spin.</summary>
        void SpinWait(int usec)
        {
            double until = _clock.Elapsed.TotalSeconds + usec * 1e-6;
            while (_clock.Elapsed.TotalSeconds < until)
                Thread.SpinWait(20);
        }
    }

    /// <summary>
    /// game.gd:617, 675-684: --fake-lag on the host. Its own player's input goes through a round-trip delay line
    /// (FakeLagLine with legs = 2) before the server uses it; a tick with nothing arrived keeps the old input
    /// (game.gd:682-683 returns without touching inputs[1]).
    /// </summary>
    public sealed class HostInputLag
    {
        sealed class Box { public InputFrame F; }
        readonly FakeLagLine<Box> _line;

        /// <summary>game.gd:677 Line.new(Net.fake_lag, 2).</summary>
        public HostInputLag(FakeLagSpec lag) { _line = new FakeLagLine<Box>(lag, 2); }

        /// <summary>game.gd:678 the log line.</summary>
        public static string LogLine(FakeLagSpec lag)
            => Gd.GdFormat.F("Fake lag on (host: your input is delayed by the round trip): %s", lag.Label());

        /// <summary>game.gd:679-684: push this tick's input; true with the input to use if one arrived.</summary>
        public bool Pass(in InputFrame f, double now, out InputFrame arrived)
        {
            _line.Push(new Box { F = f }, now);
            var got = _line.Pop(now);
            arrived = got != null ? got.F : default;
            return got != null;
        }
    }
}
