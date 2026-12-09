using System;
using FishNet.Broadcast;
using FishNet.Serializing;

namespace SmuckoDome.Net
{
    /// <summary>
    /// The one FishNet broadcast every SmuckoDome message travels in (port/PHASE2.md 1.3). Id = MessageIds, Stream and
    /// Seq = the UnreliableOrdered stream and its 16-bit sequence (0 for other deliveries), Body = INetMessage bytes.
    /// Body is a slice of FishNet's read buffer on receive: decode it inside the callback (FishNetFacade does).
    /// </summary>
    public struct SdPacket : IBroadcast
    {
        public ushort Id;
        public byte Stream;
        public ushort Seq;
        public ArraySegment<byte> Body;
    }

    /// <summary>The hand-written serializer pair FishNet's codegen picks up for <see cref="SdPacket"/>. Fixed widths for
    /// Id and Seq (the *Unpacked writers: WriteUInt16 packs), the body with a packed length
    /// (Writer.WriteArraySegmentAndSize, FishNet 4.7.4 Writer.cs:551).</summary>
    public static class SdPacketSerializers
    {
        /// <summary>Worst-case bytes this envelope adds around a body: Id 2 + Stream 1 + Seq 2 + packed length 5.</summary>
        public const int EnvelopeBytes = 10;

        public static void WriteSdPacket(this Writer w, SdPacket p)
        {
            w.WriteUInt16Unpacked(p.Id);
            w.WriteUInt8Unpacked(p.Stream);
            w.WriteUInt16Unpacked(p.Seq);
            w.WriteArraySegmentAndSize(p.Body);
        }

        public static SdPacket ReadSdPacket(this Reader r)
        {
            return new SdPacket
            {
                Id = r.ReadUInt16Unpacked(),
                Stream = r.ReadUInt8Unpacked(),
                Seq = r.ReadUInt16Unpacked(),
                Body = r.ReadArraySegmentAndSize(),
            };
        }
    }
}
