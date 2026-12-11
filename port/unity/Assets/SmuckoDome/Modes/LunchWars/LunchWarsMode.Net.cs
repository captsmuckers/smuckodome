using System;
using System.Collections.Generic;
using SmuckoDome.Core.LunchWars;
using SmuckoDome.Core.Net;
using SmuckoDome.Net;

namespace SmuckoDome.Modes.LunchWars
{
    // ------------------------------------------------------------------ the client state on the wire (P4-LW-27)
    // MessageIds.Lunch block (360-399): 360 slow, 361 fast. LW-31's messages take 362 on.

    /// <summary>lunch_wars.gd 4504 _c_slow(b): the SLOW channel (reliable, only when it changes). Core/LunchNet packs it.</summary>
    public sealed class LwSlowMsg : INetMessage
    {
        public byte[] B = Array.Empty<byte>();
        public void Write(NetWriter w) { w.VarInt(B.Length); foreach (byte x in B) w.Byte(x); }
        public void Read(NetReader r) { int n = (int)r.VarInt(); B = new byte[n]; for (int i = 0; i < n; i++) B[i] = r.Byte(); }
    }

    /// <summary>lunch_wars.gd 4553 _c_fast(b): the FAST channel (4 Hz, unreliable ordered, per recipient).</summary>
    public sealed class LwFastMsg : INetMessage
    {
        public byte[] B = Array.Empty<byte>();
        public void Write(NetWriter w) { w.VarInt(B.Length); foreach (byte x in B) w.Byte(x); }
        public void Read(NetReader r) { int n = (int)r.VarInt(); B = new byte[n]; for (int i = 0; i < n; i++) B[i] = r.Byte(); }
    }

    public sealed partial class LunchWarsMode
    {
        public const int FastStream = 3;   // (its own UnreliableOrdered stream: modes use 1 and 2)
        readonly List<IDisposable> _netSubs = new List<IDisposable>();
        /// <summary>Server: what each remote peer was last sent (_fast_prev / _fast_n / _slow_sent) and _net_stat.</summary>
        public readonly LunchNetServer NetOut = new LunchNetServer();
        /// <summary>Client: the two channels rebuilt into R.Cs (_cl / _cl_fast / _cl_slow).</summary>
        public readonly LunchNetClient NetIn = new LunchNetClient();
        /// <summary>(labs) messages received on this peer: slow, fast.</summary>
        public int SlowIn, FastIn;

        void NetSetup()
        {
            var n = Game.Net;
            n.Register<LwSlowMsg>(MessageIds.Lunch);
            n.Register<LwFastMsg>((ushort)(MessageIds.Lunch + 1));
            // (each is parsed at once: the facade reuses one message instance per type)
            _netSubs.Add(n.OnClient<LwSlowMsg>(m => { if (!Game.IsServer && NetIn.OnSlow(m.B)) { SlowIn++; Rebuilt(); } }));
            _netSubs.Add(n.OnClient<LwFastMsg>(m => { if (!Game.IsServer && NetIn.OnFast(m.B)) { FastIn++; Rebuilt(); } }));
        }

        void Rebuilt()
        {
            if (NetIn.Cs != null)
                R.Cs = NetIn.Cs;   // (_cl_rebuild: _cs = d; the LEDs and the HUD read it as on the host)
        }

        /// <summary>lunch_wars.gd 4375-4402 _net_send: every 0.25 s (R.CsDue), the slow channel to each remote peer whose copy
        /// is stale and a fast one to each (keyframes every 8th). The host (pid 1) reads R.Cs directly.</summary>
        void NetSend()
        {
            if (R.Cs == null)
                return;
            var aud = new List<int>();
            foreach (int pid in Game.Net.Audience)
                if (pid != 1)
                    aud.Add(pid);
            var players = new List<int>();
            foreach (var p in R.E.Players())
                players.Add(p.PeerId);
            foreach (var (pid, slow, fast) in NetOut.Send(R.Cs, aud, players, R.MeRecord))
            {
                if (slow != null)
                    Game.Net.ToPeer(pid, new LwSlowMsg { B = slow }, Delivery.Reliable);
                Game.Net.ToPeer(pid, new LwFastMsg { B = fast }, Delivery.UnreliableOrdered, FastStream);
            }
        }

        void OnDestroy()
        {
            foreach (var s in _netSubs) s.Dispose();
            _netSubs.Clear();
        }
    }
}
