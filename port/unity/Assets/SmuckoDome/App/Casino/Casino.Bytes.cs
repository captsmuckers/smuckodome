using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// Labs: what the casino sends, tallied (casino.gd:90-92 count_bytes / sent_bytes / by_method; table.gd:118-134 bcast /
    /// to_peer; casino.gd:1165-1166 _sync). casino_load reads it as bytes per player-second: a message to everyone reaches
    /// every client once (its size counts whole), a message to one player counts its share (size / players). The size is the
    /// message's own NetWriter bytes + 12 (Godot's var_to_bytes + 12; the encodings differ, the order of magnitude doesn't).
    /// Keyed "tid.op" for a table's own RPC (CasinoTableMsg), else the message type's name.
    /// </summary>
    public sealed partial class Casino
    {
        public bool CountBytes;
        public long SentBytes;
        public readonly GdDict<string, long> ByMethod = new GdDict<string, long>();

        void CountOut<T>(T m, bool one) where T : INetMessage
        {
            var w = new NetWriter();
            m.Write(w);
            long n = w.ToSegment().Count + 12;
            if (one)
                n /= System.Math.Max(1, Mode.Players().Count);
            SentBytes += n;
            string k = m is CasinoTableMsg tm ? tm.Tid + "." + tm.Op : typeof(T).Name;
            ByMethod[k] = ByMethod.Get(k, 0) + n;
        }
    }
}
