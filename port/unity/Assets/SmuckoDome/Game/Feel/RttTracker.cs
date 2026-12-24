using System;
using System.Collections.Generic;
using SmuckoDome.Core.Net;
using SmuckoDome.Net;

namespace SmuckoDome.Game.Feel
{
    /// <summary>S-SHOOT: the server's ping (MessageIds.ShotPing): its clock, a number, and the round trip it last
    /// measured for this peer (so the client knows its own round trip too).</summary>
    public sealed class ShotPingMsg : INetMessage
    {
        public int N;
        public double T;
        public float Rtt;
        public void Write(NetWriter w) { w.VarInt(N); w.Double(T); w.Float(Rtt); }
        public void Read(NetReader r) { N = (int)r.VarInt(); T = r.Double(); Rtt = r.Float(); }
    }

    /// <summary>S-SHOOT: the client's echo of a <see cref="ShotPingMsg"/> (MessageIds.ShotPong).</summary>
    public sealed class ShotPongMsg : INetMessage
    {
        public int N;
        public double T;
        public void Write(NetWriter w) { w.VarInt(N); w.Double(T); }
        public void Read(NetReader r) { N = (int)r.VarInt(); T = r.Double(); }
    }

    /// <summary>
    /// S-SHOOT: each peer's round trip, measured by the game itself (Godot read ENet's PEER_ROUND_TRIP_TIME on both
    /// ends: game.gd:2090 _view_lag on the server, :6305 _gf_rtt on the client; FishNet has no per-connection round
    /// trip on the server, so the server pings). The server sends every peer a ping each <see cref="Period"/> s
    /// (unreliable); the client echoes it; the server's round trip for that peer is its clock minus the ping's, smoothed
    /// (the newest weighs <see cref="Blend"/>); the next ping carries that number back, so the client's
    /// <see cref="Mine"/> is the same round trip. A fake-lag relay (Core.Net.UdpFakeLagProxy) is inside it, as Godot's
    /// --fake-lag proxy was inside ENet's.
    /// Use: one per mode on every peer: <c>Attach(net)</c> in Configure, <c>ServerTick(realNow)</c> every server tick,
    /// <c>Dispose()</c> in OnDestroy. Labs may pin a peer's value with <see cref="LabRtt"/>.
    /// </summary>
    public sealed class RttTracker : IDisposable
    {
        public double Period = 0.5;
        public double Blend = 0.35;
        readonly Dictionary<int, double> _rtt = new Dictionary<int, double>();
        /// <summary>Labs: pid -> a fixed round trip (s) that overrides the measured one (paintball.gd _lab_rtt).</summary>
        public readonly Dictionary<int, double> LabRtt = new Dictionary<int, double>();
        /// <summary>When each of the last pings left, on our own clock: what the echo says about time isn't asked.</summary>
        const int Out = 32;
        readonly (int N, double At)[] _out = new (int, double)[Out];
        /// <summary>pid -&gt; the ping it answered in each place of <see cref="_out"/>: one answer to each.</summary>
        readonly Dictionary<int, int[]> _answered = new Dictionary<int, int[]>();
        readonly List<IDisposable> _subs = new List<IDisposable>();
        INetFacade? _net;
        double _next;
        int _n;
        /// <summary>Client: my round trip to the server (s), from the last ping; 0 until one arrives.</summary>
        public double Mine { get; private set; }
        public int Pongs { get; private set; }
        public Func<double> Clock = () => UnityEngine.Time.realtimeSinceStartupAsDouble;
        int _minN;
        double _tickAt;
        /// <summary>A gap between two of our ticks longer than this (s): we stood still.</summary>
        const double Stall = 0.25;

        /// <summary>Labs: measure on another clock from now on (in-process tests: the session's tick clock, which keeps
        /// in step with the peers' ticks when a loaded machine makes FishNet drop ticks). Forgets what was measured on
        /// the old clock and ignores the pongs of pings sent on it.</summary>
        public void UseClock(Func<double> clock)
        {
            Clock = clock;
            _next = 0.0;
            _rtt.Clear();
            _minN = _n + 1;
        }

        /// <summary>Register the two messages (idempotent per type) and listen on this side.</summary>
        public void Attach(INetFacade net)
        {
            _net = net;
            net.Register<ShotPingMsg>(MessageIds.ShotPing);
            net.Register<ShotPongMsg>(MessageIds.ShotPong);
            _subs.Add(net.OnClient<ShotPingMsg>(OnPing));
            _subs.Add(net.OnServer<ShotPongMsg>(OnPong));
        }

        /// <summary>Server: the round trip (s) to peer pid: 0 for the host (1), bots and peers not measured yet.</summary>
        public double Of(int pid)
        {
            if (LabRtt.TryGetValue(pid, out double l))
                return l;
            return _rtt.TryGetValue(pid, out double v) ? v : 0.0;
        }

        /// <summary>Server: ping every peer each Period seconds of real time.</summary>
        public void ServerTick()
        {
            if (_net == null || !_net.IsServer)
                return;
            double now = Clock();
            _tickAt = now;
            if (now < _next)
                return;
            _next = now + Period;
            _n++;
            _out[_n % Out] = (_n, now);
            foreach (int pid in _net.Audience)
                _net.ToPeer(pid, new ShotPingMsg { N = _n, T = now, Rtt = (float)Of(pid) }, Delivery.Unreliable);
        }

        void OnPing(ShotPingMsg m)
        {
            if (_net == null || _net.IsServer)
                return;   // (the host's own copy: its round trip is 0)
            Mine = m.Rtt;
            _net.ToServer(new ShotPongMsg { N = m.N, T = m.T }, Delivery.Unreliable);
        }

        void OnPong(int pid, ShotPongMsg m)
        {
            if (m.N < _minN)
                return;   // (a ping sent on the clock before UseClock)
            var o = _out[(uint)m.N % Out];
            if (o.N != m.N || m.N <= 0)
                return;   // (never sent, or long ago)
            if (!_answered.TryGetValue(pid, out var had))
                _answered[pid] = had = new int[Out];
            if (had[m.N % Out] == m.N)
                return;
            had[m.N % Out] = m.N;
            double now = Clock();
            if (now - _tickAt > Stall)
                return;   // (it waited here while the host stood still: that says nothing about their line, and it's the same for everybody)
            double rtt = Math.Max(0.0, now - o.At);
            if (rtt > 3.0)
                return;
            _rtt[pid] = _rtt.TryGetValue(pid, out double old) ? old + (rtt - old) * Blend : rtt;
            Pongs++;
        }

        public void Forget(int pid)
        {
            _rtt.Remove(pid);
            _answered.Remove(pid);
        }

        public void Dispose()
        {
            foreach (var s in _subs) s.Dispose();
            _subs.Clear();
            _net = null;
        }
    }
}
