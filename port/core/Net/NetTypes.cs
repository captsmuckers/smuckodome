using System;
using System.Collections;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
using SmuckoDome.Core.Gd;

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
        /// <summary>Not a button: this player drives karts with the steering help on (their setting; KartHelp).</summary>
        SteerHelp = 1024,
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
        /// <summary>Godot <c>inp.has("r")</c>: input from a person's client (stick/WASD present), not a bot or lab script
        /// (player.gd:156, :489, :510 <c>scripted = not inp.has("r")</c>). Not on the wire: every frame that arrives over
        /// the network is human (InputSanitize.FromWire sets it); a client's own InputSampler sets it; bots leave it false.</summary>
        public bool Human;

        public bool Has(Buttons b) => (Held & b) != 0;

        /// <summary>A bot / lab input: Move = move, Held = held, Aim (0,0,-1), CamOrigin all float.PositiveInfinity
        /// ("no camera"), everything else zero (Raw, PressCounters, GrabFrames, ThrowFrames, Seq).</summary>
        public static InputFrame Of(Vector2 move, Buttons held) => new InputFrame
        {
            Move = move,
            Held = held,
            Aim = new Vector3(0, 0, -1),
            CamOrigin = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity),
        };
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
        byte[] _buf = new byte[64];
        int _len;

        void Ensure(int n)
        {
            if (_len + n > _buf.Length)
            {
                int cap = _buf.Length;
                while (cap < _len + n) cap *= 2;
                Array.Resize(ref _buf, cap);
            }
        }

        public void Bool(bool v)
        {
            Ensure(1);
            _buf[_len++] = v ? (byte)1 : (byte)0;
        }

        public void Byte(byte v)
        {
            Ensure(1);
            _buf[_len++] = v;
        }

        public void Int(int v)
        {
            Ensure(4);
            _buf[_len++] = (byte)v;
            _buf[_len++] = (byte)(v >> 8);
            _buf[_len++] = (byte)(v >> 16);
            _buf[_len++] = (byte)(v >> 24);
        }

        /// <summary>Zig-zag varint (small ids and counts cost 1 byte).</summary>
        public void VarInt(long v)
        {
            ulong z = (ulong)((v << 1) ^ (v >> 63));
            while (z >= 0x80)
            {
                Ensure(1);
                _buf[_len++] = (byte)(z | 0x80);
                z >>= 7;
            }
            Ensure(1);
            _buf[_len++] = (byte)z;
        }

        public void Long(long v)
        {
            Ensure(8);
            _buf[_len++] = (byte)v;
            _buf[_len++] = (byte)(v >> 8);
            _buf[_len++] = (byte)(v >> 16);
            _buf[_len++] = (byte)(v >> 24);
            _buf[_len++] = (byte)(v >> 32);
            _buf[_len++] = (byte)(v >> 40);
            _buf[_len++] = (byte)(v >> 48);
            _buf[_len++] = (byte)(v >> 56);
        }

        public void Float(float v) => Int(BitConverter.SingleToInt32Bits(v));

        public void Double(double v) => Long(BitConverter.DoubleToInt64Bits(v));

        public void String(string v)
        {
            int bytes = Encoding.UTF8.GetByteCount(v);
            VarInt(bytes);
            Ensure(bytes);
            Encoding.UTF8.GetBytes(v, 0, v.Length, _buf, _len);
            _len += bytes;
        }

        public void Vec2(Vector2 v)
        {
            Float(v.X);
            Float(v.Y);
        }

        public void Vec3(Vector3 v)
        {
            Float(v.X);
            Float(v.Y);
            Float(v.Z);
        }

        public void Quat(Quaternion q)
        {
            Float(q.X);
            Float(q.Y);
            Float(q.Z);
            Float(q.W);
        }

        public void Color(Gd.Rgba c)
        {
            Float(c.R);
            Float(c.G);
            Float(c.B);
            Float(c.A);
        }

        /// <summary>A loose value (long/double/string/bool/null/List/GdDict) with a type tag: only for the few
        /// messages that carry free-form data (settings values, lab reports).</summary>
        public void Var(object? v)
        {
            switch (v)
            {
                case null:
                    Byte(0);
                    break;
                case bool b:
                    Byte(1);
                    Bool(b);
                    break;
                case sbyte x:
                    Byte(2);
                    VarInt(x);
                    break;
                case byte x:
                    Byte(2);
                    VarInt(x);
                    break;
                case short x:
                    Byte(2);
                    VarInt(x);
                    break;
                case ushort x:
                    Byte(2);
                    VarInt(x);
                    break;
                case int x:
                    Byte(2);
                    VarInt(x);
                    break;
                case uint x:
                    Byte(2);
                    VarInt(x);
                    break;
                case long x:
                    Byte(2);
                    VarInt(x);
                    break;
                case ulong x:
                    Byte(2);
                    VarInt(unchecked((long)x));
                    break;
                case float f:
                    Byte(3);
                    Double(f);
                    break;
                case double d:
                    Byte(3);
                    Double(d);
                    break;
                case string s:
                    Byte(4);
                    String(s);
                    break;
                case GdDict<string, object?> dict:
                    Byte(6);
                    VarInt(dict.Count);
                    foreach (var kv in dict)
                    {
                        String(kv.Key);
                        Var(kv.Value);
                    }
                    break;
                case IList list:
                    Byte(5);
                    VarInt(list.Count);
                    foreach (var item in list)
                        Var(item);
                    break;
                default:
                    throw new ArgumentException("Var: unsupported type " + v.GetType(), nameof(v));
            }
        }

        /// <summary>The bytes written since construction or the last <see cref="Reset"/> (offset 0, count = length).
        /// Valid until the next write.</summary>
        public ArraySegment<byte> ToSegment() => new ArraySegment<byte>(_buf, 0, _len);

        /// <summary>Forget everything written (length 0); keeps the buffer for reuse (no allocation per tick).</summary>
        public void Reset() => _len = 0;
    }

    /// <summary>Reader matching <see cref="NetWriter"/> (same layout, see there). Reads from the segment's Offset
    /// to Offset + Count only. Throws (any Exception) on a short buffer, a string length past the end or a negative
    /// one, a count that can't be (<see cref="Checked"/>), too deep a Var, or an unknown Var tag (the receiver drops the message). Var gives long / double / string / bool / null /
    /// List&lt;object?&gt; / GdDict&lt;string, object?&gt;. You may add private fields.</summary>
    public sealed class NetReader
    {
        readonly byte[] _buf;
        int _pos;
        readonly int _end;
        int _depth;

        /// <summary>How deep lists and dictionaries may lie in each other in a <see cref="Var"/>: ours are at most a handful deep,
        /// and each level is a call on the stack.</summary>
        public const int MaxDepth = 64;

        readonly bool _finite;

        /// <summary>Numbers that weren't (NaN, infinity) and were read as 0 (only a finite reader does).</summary>
        public int NotNumbers { get; private set; }

        /// <summary>data: the message's bytes. finite: a number that isn't one (NaN, infinity) is read as 0: the host reads what clients send
        /// this way. None of their messages needs one, and one that got through would stay in a position or an average for good.
        /// The rest of the message counts: refusing all of it for one odd number of an honest game (an aim with no direction)
        /// left its player standing, or the table waiting for a shot, for as long as the number stayed odd.</summary>
        public NetReader(ArraySegment<byte> data, bool finite = false)
        {
            _finite = finite;
            _buf = data.Array ?? throw new ArgumentException("NetReader: null buffer", nameof(data));
            _pos = data.Offset;
            _end = data.Offset + data.Count;
        }

        void Need(int n)
        {
            if (n > _end - _pos)
                throw new InvalidOperationException("NetReader: buffer overrun (need " + n + " bytes)");
        }

        /// <summary>A number of things that follow, as the message claims it: at most max of them, and never more than the bytes left can
        /// hold (each takes at least minBytes). Every list or array a message fills is counted with this, before anything is set
        /// aside for it: otherwise five bytes ask for gigabytes.</summary>
        public int Checked(long n, int minBytes, int max)
        {
            if (n < 0 || n > max || n * minBytes > _end - _pos)
                throw new InvalidOperationException("NetReader: bad count " + n);
            return (int)n;
        }

        /// <summary><see cref="Checked"/> of a count written with VarInt.</summary>
        public int Count(int minBytes, int max = int.MaxValue) => Checked(VarInt(), minBytes, max);

        public bool Bool()
        {
            Need(1);
            return _buf[_pos++] != 0;
        }

        public byte Byte()
        {
            Need(1);
            return _buf[_pos++];
        }

        public int Int()
        {
            Need(4);
            int v = _buf[_pos] | (_buf[_pos + 1] << 8) | (_buf[_pos + 2] << 16) | (_buf[_pos + 3] << 24);
            _pos += 4;
            return v;
        }

        public long VarInt()
        {
            ulong z = 0;
            int shift = 0;
            while (true)
            {
                byte b = Byte();
                z |= (ulong)(b & 0x7F) << shift;
                if ((b & 0x80) == 0) break;
                shift += 7;
                if (shift > 63)
                    throw new InvalidOperationException("NetReader: VarInt too long");
            }
            return (long)(z >> 1) ^ -(long)(z & 1);
        }

        public long Long()
        {
            Need(8);
            long v = unchecked((long)((ulong)_buf[_pos] | ((ulong)_buf[_pos + 1] << 8) | ((ulong)_buf[_pos + 2] << 16)
                   | ((ulong)_buf[_pos + 3] << 24) | ((ulong)_buf[_pos + 4] << 32) | ((ulong)_buf[_pos + 5] << 40)
                   | ((ulong)_buf[_pos + 6] << 48) | ((ulong)_buf[_pos + 7] << 56)));
            _pos += 8;
            return v;
        }

        public float Float()
        {
            float v = BitConverter.Int32BitsToSingle(Int());
            if (!_finite || float.IsFinite(v))
                return v;
            NotNumbers++;
            return 0f;
        }

        public double Double()
        {
            double v = BitConverter.Int64BitsToDouble(Long());
            if (!_finite || double.IsFinite(v))
                return v;
            NotNumbers++;
            return 0.0;
        }

        public string String()
        {
            long len = VarInt();
            if (len < 0 || len > _end - _pos)
                throw new InvalidOperationException("NetReader: bad string length " + len);
            string s = Encoding.UTF8.GetString(_buf, _pos, (int)len);
            _pos += (int)len;
            return s;
        }

        public Vector2 Vec2() => new Vector2(Float(), Float());

        public Vector3 Vec3() => new Vector3(Float(), Float(), Float());

        public Quaternion Quat() => new Quaternion(Float(), Float(), Float(), Float());

        public Gd.Rgba Color() => new Gd.Rgba(Float(), Float(), Float(), Float());

        public object? Var()
        {
            byte tag = Byte();
            switch (tag)
            {
                case 0:
                    return null;
                case 1:
                    return Bool();
                case 2:
                    return VarInt();
                case 3:
                    return Double();
                case 4:
                    return String();
                case 5:
                {
                    int count = Count(1);
                    var list = new List<object?>(Math.Min(count, 16));   // (it grows as they come: a count is only a claim, and each level inside has its own)
                    Down();
                    for (int i = 0; i < count; i++)
                        list.Add(Var());
                    _depth--;
                    return list;
                }
                case 6:
                {
                    int count = Count(2);
                    var dict = new GdDict<string, object?>();
                    Down();
                    for (int i = 0; i < count; i++)
                        dict[String()] = Var();
                    _depth--;
                    return dict;
                }
                default:
                    throw new InvalidOperationException("NetReader: unknown Var tag " + tag);
            }
        }

        void Down()
        {
            if (++_depth > MaxDepth)
                throw new InvalidOperationException("NetReader: lists too deep in each other");
        }

        /// <summary>True when every byte of the segment has been read.</summary>
        public bool AtEnd => _pos >= _end;
    }
}