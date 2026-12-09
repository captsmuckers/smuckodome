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

        /// <summary>A bot / lab input: move + buttons, aim (0,0,-1), no camera.</summary>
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

    /// <summary>Byte writer for <see cref="INetMessage"/>. Little-endian; strings as UTF-8 with a varint length.
    /// Bodies: local model, card L1-000e (with a round-trip test).</summary>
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
        public ArraySegment<byte> ToSegment() => throw new NotImplementedException();
        public void Reset() => throw new NotImplementedException();
    }

    /// <summary>Reader matching <see cref="NetWriter"/>. Throws on a short buffer (the receiver drops the message).</summary>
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
        public bool AtEnd => throw new NotImplementedException();
    }
}
