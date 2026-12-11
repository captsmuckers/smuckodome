using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd:2019-2043 _send_creeps: the pest packet (10 bytes a pest, then the shots); clears the shots. The sending is left out.</summary>
        public static byte[] PackCreeps(LtwMatch m)
        {
            var buf = new List<byte>();
            int n = m.Creeps.Count;
            buf.Add((byte)(n & 0xFF));
            buf.Add((byte)((n >> 8) & 0xFF));   // encode_u16 is little-endian
            foreach (var kv in m.Creeps)
            {
                int id = kv.Key;
                var d = kv.Value;
                buf.Add((byte)(id & 0xFF));
                buf.Add((byte)((id >> 8) & 0xFF));
                buf.Add((byte)d.Lane);
                buf.Add((byte)d.K);
                short x = (short)(int)(d.X * 100.0);   // int() truncates, then encode_s16's two's complement
                buf.Add((byte)(x & 0xFF));
                buf.Add((byte)((x >> 8) & 0xFF));
                short z = (short)(int)(d.Z * 100.0);
                buf.Add((byte)(z & 0xFF));
                buf.Add((byte)((z >> 8) & 0xFF));
                buf.Add((byte)Math.Clamp((int)(d.Hp / d.Max * 255.0), 1, 255));
                buf.Add((byte)((d.SlowT > 0.0 ? 1 : 0) | (d.Hop > 0.0 ? 2 : 0)));
            }
            buf.Add((byte)(m.NShots & 0xFF));
            buf.Add((byte)((m.NShots >> 8) & 0xFF));
            buf.AddRange(m.Shots);
            m.Shots = new List<byte>();
            m.NShots = 0;
            return buf.ToArray();
        }

        /// <summary>line_tower_wars.gd:2055-2060 _res_left: research seconds left per card slot.</summary>
        public static List<long> ResLeft(LtwLane l)
        {
            var out_ = new List<long>();
            for (int s = 0; s < Races.Slots; s++)
            {
                int k = KindFor(Math.Max(0, l.Race), s);
                out_.Add(l.Res[k] == 1 ? (long)Math.Ceiling(l.ResT[k]) : 0);
            }
            return out_;
        }

        /// <summary>line_tower_wars.gd:2064-2067 _race_shown.</summary>
        public static int RaceShown(LtwMatch m, LtwLane l)
        {
            if (l.Race < 0)
                return -1;
            return m.Picking && l.Rnd ? Races.Random : l.Race;
        }
    }
}
