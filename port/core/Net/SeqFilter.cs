using System.Collections.Generic;

namespace SmuckoDome.Core.Net
{
    /// <summary>
    /// 16-bit sequence numbers for <see cref="Delivery.UnreliableOrdered"/> over a transport that only has reliable and
    /// unreliable channels (FishNet). Godot/ENet's unreliable_ordered (every <c>@rpc(..., "unreliable_ordered", ch)</c>:
    /// input game.gd:697, HUD game.gd:1177, mode state e.g. grandmas_nap/game.gd:1495-1505, voice voice.gd:438/518)
    /// delivers a packet only if it is newer than the last one delivered on the same channel; an older one is thrown
    /// away, never delivered late. Here every stream has its own counter (a stream = one message kind, or one mode
    /// state, or one speaker's voice), so a lost HUD packet can't make a snapshot look stale.
    /// Newer = serial-number arithmetic (RFC 1982) on 16 bits: <c>b</c> is newer than <c>a</c> when (b - a) mod 65536 is
    /// in 1..32767. At 60 messages a second a stream wraps every ~18 minutes; anything older than 9 minutes counts
    /// as new again, which is harmless (messages that old are never in flight).
    /// </summary>
    public static class Seq16
    {
        /// <summary>b is newer than a.</summary>
        public static bool Newer(ushort b, ushort a)
        {
            int d = (ushort)(b - a);
            return d != 0 && d < 0x8000;
        }

        /// <summary>b - a as a signed distance (-32768..32767).</summary>
        public static int Diff(ushort b, ushort a) => (short)(ushort)(b - a);
    }

    /// <summary>Sender side: the next sequence number per stream (starts at 1; 0 is never special but this keeps
    /// the first message of a stream newer than a fresh filter's "nothing yet").</summary>
    public sealed class SeqCounter
    {
        readonly Dictionary<int, ushort> _next = new Dictionary<int, ushort>();

        public ushort Next(int stream)
        {
            _next.TryGetValue(stream, out ushort s);
            s = unchecked((ushort)(s + 1));
            _next[stream] = s;
            return s;
        }

        /// <summary>Forget a stream (a mode unloaded: its state stream starts over).</summary>
        public void Reset(int stream) => _next.Remove(stream);
        public void ResetAll() => _next.Clear();
    }

    /// <summary>Receiver side: accept a message only if its sequence is newer than the last accepted one on that
    /// stream (the first message of a stream is always accepted). One filter per sender: on the server one per
    /// connected peer, on a client one for the server.</summary>
    public sealed class SeqFilter
    {
        readonly Dictionary<int, ushort> _last = new Dictionary<int, ushort>();

        /// <summary>Messages dropped as stale since construction (debug overlay, labs).</summary>
        public long Dropped { get; private set; }

        public bool Accept(int stream, ushort seq)
        {
            if (_last.TryGetValue(stream, out ushort last) && !Seq16.Newer(seq, last))
            {
                Dropped++;
                return false;
            }
            _last[stream] = seq;
            return true;
        }

        /// <summary>The sender restarted the stream (SeqCounter.Reset on its side, announced reliably, e.g. a mode load).</summary>
        public void Reset(int stream) => _last.Remove(stream);
        public void ResetAll() => _last.Clear();
    }
}
