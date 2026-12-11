using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class TltwRules
    {
        /// <summary>team_line_tower_wars.gd:2209-2231 (the first part of _send_creeps): the pest packets, 10 bytes a pest, in chunks under STATE_MAX with the shots.</summary>
        public static List<byte[]> CreepChunks(TltwMatch m)
        {
            var ids = m.Creeps.Keys();
            var chunks = new List<byte[]>();
            int i = 0;
            while (i < ids.Count || chunks.Count == 0)
            {
                int room = StateMax - 100 - (chunks.Count == 0 ? m.Shots.Count * 4 : 0);   // (the first chunk carries the shots)
                int n = Math.Min(Math.Max(30, room / 10), ids.Count - i);
                var data = new byte[n * 10];
                for (int j = 0; j < n; j++)
                {
                    var cr = m.Creeps[ids[i + j]];
                    int o = j * 10;
                    ushort id = (ushort)cr.Id;
                    data[o] = (byte)(id & 0xFF);
                    data[o + 1] = (byte)((id >> 8) & 0xFF);
                    data[o + 2] = (byte)(cr.K | (cr.St << 4));
                    data[o + 3] = (byte)Math.Clamp((int)(cr.Hp / cr.Mx * 255.0), 1, 255);
                    short x = (short)(int)Math.Round(cr.X * 20.0, MidpointRounding.AwayFromZero);
                    data[o + 4] = (byte)(x & 0xFF);
                    data[o + 5] = (byte)((x >> 8) & 0xFF);
                    short z = (short)(int)Math.Round(cr.Z * 20.0, MidpointRounding.AwayFromZero);
                    data[o + 6] = (byte)(z & 0xFF);
                    data[o + 7] = (byte)((z >> 8) & 0xFF);
                    data[o + 8] = (byte)Math.Clamp((int)(cr.Y * 20.0), 0, 255);
                    data[o + 9] = (byte)(cr.SlowT > 0.0 ? 1 : 0);
                }
                chunks.Add(data);
                i += n;
                if (n == 0)
                    break;
            }
            return chunks;
        }
    }
}
