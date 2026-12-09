using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Core.Net
{
    /// <summary>
    /// The snapshot packet body (MessageIds.Snapshot; replaces game.gd:781-782 <c>_c_snap(ids, f, fl)</c>, whose three
    /// packed arrays carried the same 36 bytes a row). New code: Godot serialized the RPC itself.
    /// Layout (all little-endian, the same bytes <see cref="NetWriter"/> writes for Int/Byte/Float):
    /// <list type="bullet">
    /// <item>int32 server tick (NEW: per-entity stale drop, see <see cref="SnapshotReceiver"/>; Godot relied on ENet
    /// channel 1's unreliable_ordered drop instead, game.gd:781);</item>
    /// <item>byte row count (0..255; the sender never makes more than SnapshotRules.Chunk);</item>
    /// <item>per row: int32 eid, float px, py, pz, float qx, qy, qz, qw, int32 flags (36 bytes, game.gd:742-744).</item>
    /// </list>
    /// </summary>
    public static class SnapshotCodec
    {
        public const int HeaderBytes = 5;

        /// <summary>Bytes needed for <paramref name="rows"/> rows.</summary>
        public static int Size(int rows) => HeaderBytes + rows * SnapshotRules.RowBytes;

        /// <summary>How many rows fit in <paramref name="mtu"/> payload bytes, capped at SnapshotRules.Chunk
        /// (INetFacade.UnreliableMtu minus the envelope; at least 1).</summary>
        public static int RowsFor(int mtu) => Math.Max(1, Math.Min(SnapshotRules.Chunk, (mtu - HeaderBytes) / SnapshotRules.RowBytes));

        /// <summary>Write one packet into <paramref name="buf"/> at 0. Returns the byte count.</summary>
        public static int Encode(uint tick, IReadOnlyList<SnapRow> rows, byte[] buf)
        {
            if (rows.Count > 255)
                throw new ArgumentException("at most 255 rows a packet");
            int need = Size(rows.Count);
            if (buf.Length < need)
                throw new ArgumentException("buffer too small");
            var s = buf.AsSpan();
            BinaryPrimitives.WriteUInt32LittleEndian(s, tick);
            s[4] = (byte)rows.Count;
            int o = HeaderBytes;
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                BinaryPrimitives.WriteInt32LittleEndian(s.Slice(o), r.Eid);
                F(s, o + 4, r.Position.X);
                F(s, o + 8, r.Position.Y);
                F(s, o + 12, r.Position.Z);
                F(s, o + 16, r.Rotation.X);
                F(s, o + 20, r.Rotation.Y);
                F(s, o + 24, r.Rotation.Z);
                F(s, o + 28, r.Rotation.W);
                BinaryPrimitives.WriteInt32LittleEndian(s.Slice(o + 32), r.Flags);
                o += SnapshotRules.RowBytes;
            }
            return o;
        }

        /// <summary>Read a packet. Rows go into <paramref name="rows"/> (cleared first). Throws on a short or
        /// inconsistent buffer (the receiver drops the message). Quaternions are returned as sent: the receiver
        /// normalizes them (game.gd:788).</summary>
        public static uint Decode(ReadOnlySpan<byte> s, List<SnapRow> rows)
        {
            rows.Clear();
            if (s.Length < HeaderBytes)
                throw new ArgumentException("short snapshot");
            uint tick = BinaryPrimitives.ReadUInt32LittleEndian(s);
            int n = s[4];
            if (s.Length != Size(n))
                throw new ArgumentException("snapshot length does not match its row count");
            int o = HeaderBytes;
            for (int i = 0; i < n; i++)
            {
                rows.Add(new SnapRow(
                    BinaryPrimitives.ReadInt32LittleEndian(s.Slice(o)),
                    new Vec3(R(s, o + 4), R(s, o + 8), R(s, o + 12)),
                    new Quat(R(s, o + 16), R(s, o + 20), R(s, o + 24), R(s, o + 28)),
                    BinaryPrimitives.ReadInt32LittleEndian(s.Slice(o + 32))));
                o += SnapshotRules.RowBytes;
            }
            return tick;
        }

        static void F(Span<byte> s, int o, float v)
            => BinaryPrimitives.WriteInt32LittleEndian(s.Slice(o), BitConverter.SingleToInt32Bits(v));

        static float R(ReadOnlySpan<byte> s, int o)
            => BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(s.Slice(o)));
    }

    /// <summary>The snapshot as an <see cref="INetMessage"/> (MessageIds.Snapshot = 7): the same bytes as
    /// <see cref="SnapshotCodec"/> through NetWriter / NetReader. Sent with Delivery.Unreliable (the per-entity tick
    /// check replaces unreliable_ordered).</summary>
    public sealed class SnapshotMsg : INetMessage
    {
        public uint Tick;
        public readonly List<SnapRow> Rows = new List<SnapRow>(SnapshotRules.Chunk);

        public void Write(NetWriter w)
        {
            w.Int(unchecked((int)Tick));
            w.Byte((byte)Rows.Count);
            for (int i = 0; i < Rows.Count; i++)
            {
                var r = Rows[i];
                w.Int(r.Eid);
                w.Vec3(r.Position);
                w.Quat(r.Rotation);
                w.Int(r.Flags);
            }
        }

        public void Read(NetReader r)
        {
            Rows.Clear();
            Tick = unchecked((uint)r.Int());
            int n = r.Byte();
            for (int i = 0; i < n; i++)
                Rows.Add(new SnapRow(r.Int(), r.Vec3(), r.Quat(), r.Int()));
        }
    }
}
