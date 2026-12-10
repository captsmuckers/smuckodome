using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// Card P4-DL-14: crowd.gd:483-511 send(): u16 count, 12 bytes per coworker (id u16, kind u8, x s16 cm, z s16 cm,
    /// y u8 dm, yaw u8, hp u8, state u8, speed u8 dm/s), u16 deaths + 4 bytes each (little-endian, Godot's encode_*).
    /// The delivery (_c_crowd to every peer) stays engine side. Gate: DeadlineCrowdTests.Sessions ("sent").
    /// </summary>
    public sealed partial class CrowdSim
    {
        /// <summary>crowd.gd:483-505 build the packet, clear the deaths, count it.</summary>
        public byte[] Send()
        {
            int n = Z.Count;
            var buf = new byte[2 + n * 12 + 2 + Deaths.Count];
            U16(buf, 0, n);
            int o = 2;
            foreach (var kv in Z)
            {
                var d = kv.Value;
                U16(buf, o, kv.Key);
                buf[o + 2] = (byte)d.K;
                U16(buf, o + 3, (int)GdMath.ClampI((long)(d.X * 100.0), -32000, 32000));
                U16(buf, o + 5, (int)GdMath.ClampI((long)(d.Z * 100.0), -32000, 32000));
                buf[o + 7] = (byte)GdMath.ClampI((long)(d.Y * 10.0), 0, 255);
                buf[o + 8] = (byte)(long)(GdMath.FPosMod(d.Yaw ?? 0.0, GdMath.TAU) / GdMath.TAU * 255.0);
                buf[o + 9] = (byte)GdMath.ClampI((long)(d.Hp / d.Max * 255.0), 1, 255);
                buf[o + 10] = (byte)(d.St | (d.Chair ? 16 : 0) | (!(d.Legs ?? true) ? 32 : 0));
                buf[o + 11] = (byte)GdMath.ClampI((long)(d.Spd * 10.0), 0, 255);
                o += 12;
            }
            U16(buf, o, NDeaths);
            Deaths.CopyTo(buf, o + 2);
            Deaths.Clear();
            NDeaths = 0;
            LastPacket = buf.Length;
            Packets += 1;
            return buf;
        }

        /// <summary>encode_u16 / encode_s16 (little-endian, two's complement).</summary>
        static void U16(byte[] b, int at, int v)
        {
            b[at] = (byte)(v & 255);
            b[at + 1] = (byte)((v >> 8) & 255);
        }
    }
}
