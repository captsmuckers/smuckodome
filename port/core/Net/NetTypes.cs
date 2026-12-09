using System;
using System.Numerics;

namespace SmuckoDome.Core.Net
{
    /// <summary>Input button bits, the <c>"b"</c> field (scripts/game.gd:647-664, CLAUDE.md "Controls").</summary>
    [Flags]
    public enum Buttons
    {
        None = 0,
        Jump = 1,
        Grab = 2,       // LMB / RT; also presses world buttons
        Slap = 4,       // throw / RMB / RB
        Use = 8,        // E / X
        Sprint = 16,
        Brake = 32,     // LT
        Rotate = 64,    // Q / LT
        Reload = 128,
        Crouch = 256,
    }

    /// <summary>
    /// One player's input for one tick, as the server stores it in <c>game.inputs[pid]</c> (scripts/game.gd:676-709).
    /// GDScript kept a Dictionary {"m","r","a","b","pc","gd","td","o"}; modes and bots build partial ones
    /// ({"m": .., "b": ..}); a missing key meant zero, which is exactly default(InputFrame) here, except Aim
    /// (default (0,0,-1)) and CamOrigin (absent = Inf).
    /// All vectors in Godot space.
    /// </summary>
    public struct InputFrame
    {
        /// <summary>"m": camera-relative WORLD move on the floor plane, length &lt;= 1 (x, z in .X, .Y).</summary>
        public Vector2 Move;
        /// <summary>"r": the raw stick / WASD, length &lt;= 1.</summary>
        public Vector2 Raw;
        /// <summary>"a": aim direction (normalized).</summary>
        public Vector3 Aim;
        /// <summary>"b": held buttons.</summary>
        public Buttons Held;
        /// <summary>"pc": press counters, 4 bits each, wrap mod 16: grab | throw &lt;&lt; 4 | use &lt;&lt; 8 | jump &lt;&lt; 12 | rotate &lt;&lt; 16
        /// (scripts/press_track.gd:1-12). 20 bits.</summary>
        public int PressCounters;
        /// <summary>"gd": frames the current/last grab press lasted (0..255).</summary>
        public int GrabFrames;
        /// <summary>"td": frames the current/last throw press lasted (0..255).</summary>
        public int ThrowFrames;
        /// <summary>"o": the camera origin; float.PositiveInfinity components when absent (bots, old clients).</summary>
        public Vector3 CamOrigin;
        /// <summary>NEW (not in Godot): client tick number of this input, for movement prediction (feel guide tier 2). 0 = unused.</summary>
        public uint Seq;

        public bool Has(Buttons b) => (Held & b) != 0;

        /// <summary>A bot / lab input: Move = move, Held = held, Aim (0,0,-1), CamOrigin all float.PositiveInfinity
        /// ("no camera"), everything else zero (Raw, PressCounters, GrabFrames, ThrowFrames, Seq).</summary>
        public static InputFrame Of(Vector2 move, Buttons held) => throw new NotImplementedException();
    }

    /// <summary>
    /// How a message travels. Godot's three RPC modes map to these (scripts/game.gd @rpc lines; 162 reliable,
    /// 52 unreliable, 36 unreliable_ordered RPCs in the codebase).
    /// </summary>
    public enum Delivery
    {
        /// <summary>@rpc(.., "reliable"): arrives once, in order.</summary>
        Reliable,
        /// <summary>@rpc(.., "unreliable"): may drop or reorder (sounds, fx).</summary>
        Unreliable,
        /// <summary>@rpc(.., "unreliable_ordered"): may drop; a message older than the last one received on the same
        /// stream is thrown away (HUD, mode state, snapshots, input). FishNet has no such channel: SmuckoDome.Net
        /// adds a per-stream sequence number and drops stale ones.</summary>
        UnreliableOrdered,
    }

    /// <summary>
    /// A typed network message. Every GDScript RPC becomes one class or struct implementing this (name it after the
    /// RPC: <c>_c_state</c> in grandmas_nap becomes <c>GnStateMsg</c>). Fields are typed; Write and Read must list
    /// the fields in the same order. Dictionaries sent over RPCs become typed fields (see CONVENTIONS "State").
    /// </summary>
    public interface INetMessage
    {
        void Write(NetWriter w);
        void Read(NetReader r);
    }

    /// <summary>Byte writer for <see cref="INetMessage"/>. New code (no GDScript source: Godot serialized RPC
    /// arguments itself). Bodies: local model, card L1-00c; tests port/tests/Net/NetCodecTests.cs.
    /// The byte layout is fixed (both ends and the tests rely on it):
    /// <list type="bullet">
    /// <item>Bool: 1 byte, 1 = true, 0 = false. Byte: 1 byte.</item>
    /// <item>Int: 4 bytes, Long: 8 bytes, two's complement, little-endian (lowest byte first).</item>
    /// <item>Float: the 4 IEEE-754 bytes, Double: the 8 IEEE-754 bytes, little-endian (BitConverter order on x86;
    /// use BitConverter.SingleToInt32Bits / DoubleToInt64Bits and write the integer little-endian).</item>
    /// <item>VarInt: zig-zag (<c>(v &lt;&lt; 1) ^ (v &gt;&gt; 63)</c> as ulong), then 7 bits per byte, lowest group first,
    /// high bit 0x80 set on every byte except the last. 0 -> 00, -1 -> 01, 1 -> 02, 63 -> 7E, -64 -> 7F, 64 -> 80 01,
    /// long.MaxValue -> FE FF FF FF FF FF FF FF FF 01 (10 bytes).</item>
    /// <item>String: VarInt(number of UTF-8 bytes), then the UTF-8 bytes (no BOM, no terminator).</item>
    /// <item>Vec2: Float X, Y. Vec3: Float X, Y, Z. Quat: Float X, Y, Z, W. Color: Float R, G, B, A.</item>
    /// <item>Var: one tag byte, then the value: 0 null; 1 bool (Bool); 2 integer (VarInt; C# int/long/short/byte...);
    /// 3 float (Double; C# double or float); 4 string (String); 5 list (VarInt count, then each element as Var;
    /// any IList); 6 dictionary (VarInt count, then per entry: key as String, value as Var; GdDict&lt;string, object?&gt;
    /// in insertion order). Any other C# type throws ArgumentException.</item>
    /// </list>
    /// The writer grows its buffer as needed; you may add private fields.</summary>
    public sealed class NetWriter
    {
        public void Bool(bool v) => throw new NotImplementedException();
        public void Byte(byte v) => throw new NotImplementedException();
        public void Int(int v) => throw new NotImplementedException();
        /// <summary>Zig-zag varint (small ids and counts cost 1 byte).</summary>
        public void VarInt(long v) => throw new NotImplementedException();
        public void Long(long v) => throw new NotImplementedException();
        public void Float(float v) => throw new NotImplementedException();
        public void Double(double v) => throw new NotImplementedException();
        public void String(string v) => throw new NotImplementedException();
        public void Vec2(Vector2 v) => throw new NotImplementedException();
        public void Vec3(Vector3 v) => throw new NotImplementedException();
        public void Quat(Quaternion q) => throw new NotImplementedException();
        public void Color(Gd.Rgba c) => throw new NotImplementedException();
        /// <summary>A loose value (long/double/string/bool/null/List/GdDict) with a type tag: only for the few
        /// messages that carry free-form data (settings values, lab reports).</summary>
        public void Var(object? v) => throw new NotImplementedException();
        /// <summary>The bytes written since construction or the last <see cref="Reset"/> (offset 0, count = length).
        /// Valid until the next write.</summary>
        public ArraySegment<byte> ToSegment() => throw new NotImplementedException();
        /// <summary>Forget everything written (length 0); keeps the buffer for reuse (no allocation per tick).</summary>
        public void Reset() => throw new NotImplementedException();
    }

    /// <summary>Reader matching <see cref="NetWriter"/> (same layout, see there). Reads from the segment's Offset
    /// to Offset + Count only. Throws (any Exception) on a short buffer, a string length past the end or a negative
    /// one, or an unknown Var tag (the receiver drops the message). Var gives long / double / string / bool / null /
    /// List&lt;object?&gt; / GdDict&lt;string, object?&gt;. You may add private fields.</summary>
    public sealed class NetReader
    {
        public NetReader(ArraySegment<byte> data) => throw new NotImplementedException();
        public bool Bool() => throw new NotImplementedException();
        public byte Byte() => throw new NotImplementedException();
        public int Int() => throw new NotImplementedException();
        public long VarInt() => throw new NotImplementedException();
        public long Long() => throw new NotImplementedException();
        public float Float() => throw new NotImplementedException();
        public double Double() => throw new NotImplementedException();
        public string String() => throw new NotImplementedException();
        public Vector2 Vec2() => throw new NotImplementedException();
        public Vector3 Vec3() => throw new NotImplementedException();
        public Quaternion Quat() => throw new NotImplementedException();
        public Gd.Rgba Color() => throw new NotImplementedException();
        public object? Var() => throw new NotImplementedException();
        /// <summary>True when every byte of the segment has been read.</summary>
        public bool AtEnd => throw new NotImplementedException();
    }
}
