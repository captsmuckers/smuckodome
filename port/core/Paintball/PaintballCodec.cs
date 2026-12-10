using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Paintball
{
    /// <summary>
    /// scripts/modes/paintball.gd byte codecs (card P4-PB-05): the server halves 1078-1198 (_queue_tracer,
    /// _flush_tracers, _tell_count, _hit_mark, _hurt_note, _sync, _net_count; sends go to PbState.Log as
    /// ("all", method, args) / ("to", pid, method, args)) and the client decoders 1959-1993 _c_state, 2054-2063
    /// _c_board, 2113-2154 _c_tr (the drawing / sounds they trigger come back as PbCall "tracer" / "audio").
    /// Half floats: GDScript encode_half / decode_half (IEEE binary16, round to nearest even).
    /// Golden: port/golden/paintball_net/{tracers,state,garbage,events}.json.
    /// </summary>
    public static class PaintballCodec
    {
        /// <summary>paintball.gd:31 FIRE_SFX: one fire sound per gun (index = the weapon number on the wire).</summary>
        public static readonly string[] FireSfx = { "pnt_marker", "pnt_slugger", "pnt_splatter" };

        // Godot encode_* / decode_* are little-endian. netstandard2.1 has no System.Half: the conversions are written out.
        static void PutHalf(byte[] b, int o, double x) => BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(o, 2), MakeHalf((float)x));
        static double GetHalf(byte[] b, int o) => HalfToFloat(BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(o, 2)));

        /// <summary>Godot core/math/math_funcs.h make_half_float: the mantissa is truncated, denormals become +0.</summary>
        static ushort MakeHalf(float f)
        {
            uint x = unchecked((uint)BitConverter.SingleToInt32Bits(f));
            uint sign = x >> 31;
            uint mantissa = x & ((1u << 23) - 1);
            uint exponent = x & (0xFFu << 23);
            if (exponent >= 0x47800000u)
            {
                mantissa = mantissa != 0 && exponent == (0xFFu << 23) ? (1u << 23) - 1 : 0u;
                return (ushort)((sign << 15) | (0x1Fu << 10) | (mantissa >> 13));
            }
            if (exponent <= 0x38000000u)
                return 0;
            return (ushort)((sign << 15) | ((exponent - 0x38000000u) >> 13) | (mantissa >> 13));
        }

        /// <summary>Godot math_funcs.h half_to_float (IEEE binary16 -> binary32, denormals kept).</summary>
        static float HalfToFloat(ushort h)
        {
            uint hs = (uint)(h >> 15) & 1u, he = (uint)(h >> 10) & 0x1Fu, hm = h & 0x3FFu;
            uint bits;
            if (he == 0)
            {
                if (hm == 0)
                    bits = hs << 31;
                else
                {
                    // denormal: normalise it
                    int e = -1;
                    do { e++; hm <<= 1; } while ((hm & 0x400u) == 0);
                    bits = (hs << 31) | (uint)(127 - 15 - e) << 23 | ((hm & 0x3FFu) << 13);
                }
            }
            else if (he == 31)
                bits = (hs << 31) | 0x7F800000u | (hm << 13);
            else
                bits = (hs << 31) | ((he + 127 - 15) << 23) | (hm << 13);
            return BitConverter.Int32BitsToSingle(unchecked((int)bits));
        }
        static void PutU32(byte[] b, int o, long v) => BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(o, 4), unchecked((uint)v));
        static long GetU32(byte[] b, int o) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(o, 4));
        static void PutU16(byte[] b, int o, long v) => BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(o, 2), unchecked((ushort)v));
        static int GetU16(byte[] b, int o) => BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(o, 2));
        static float Comp(Vector3 v, int i) => i == 0 ? v.X : (i == 1 ? v.Y : v.Z);

        /// <summary>paintball.gd:1078-1092 _queue_tracer: 25 bytes (+6 with a hit entity) appended to tr.</summary>
        public static void QueueTracer(List<byte> tr, Vector3 from, Vector3 to, Vector3 n, int team, int widx, long shooterEid,
            long hitEid, Vector3 local, bool head, bool sky)
        {
            var b = new byte[hitEid != 0 ? 31 : 25];
            for (int i = 0; i < 3; i++)
            {
                PutHalf(b, i * 2, Comp(from, i));
                PutHalf(b, 6 + i * 2, Comp(to, i));
                b[12 + i] = unchecked((byte)(sbyte)(int)(GdMath.Clamp(Comp(n, i), -1.0, 1.0) * 127.0));
            }
            int fl = (team == 1 ? 1 : 0) | (head ? 2 : 0) | (sky ? 4 : 0) | (hitEid != 0 ? 8 : 0) | (Math.Max(0, widx) << 4);
            b[15] = unchecked((byte)fl);
            PutU32(b, 16, shooterEid);
            PutU32(b, 20, hitEid);
            b[24] = 0;
            if (hitEid != 0)
                for (int i = 0; i < 3; i++)
                    PutHalf(b, 25 + i * 2, Comp(local, i));
            tr.AddRange(b);
        }

        /// <summary>paintball.gd:1095-1101 _flush_tracers: ("all", "_c_tr", [bytes]) when tr has any; clears tr.</summary>
        public static void FlushTracers(PbState s, List<byte> tr)
        {
            if (tr.Count == 0)
                return;
            var b = tr.ToArray();
            tr.Clear();
            NetCount(s, b.Length);
            s.Log.Add(new PbCall("all", "_c_tr", new object?[] { b }));
        }

        /// <summary>paintball.gd:1176-1177 _net_count.</summary>
        public static void NetCount(PbState s, int payload) => s.NetBytes += payload + 16;

        /// <summary>paintball.gd:1128-1172 _sync: _c_state every call, _c_board when BoardDirty.</summary>
        public static void Sync(PbState s)
        {
            var ps = PaintballRules.Players(s);
            var b = new byte[9 + ps.Count * 11];
            var m = s.Map;
            int gf = (m != null && m.HasGround && m.GroundSlippery ? 1 : 0) | (s.SprkOn ? 2 : 0) | (s.HeadT[0] > 0.0 ? 4 : 0)
                | (s.HeadT[1] > 0.0 ? 8 : 0);
            b[0] = (byte)gf;
            PutHalf(b, 1, s.Wind.X);
            PutHalf(b, 3, s.Wind.Z);
            PutHalf(b, 5, s.SprkPhase);
            PutU16(b, 7, ps.Count);
            int o = 9;
            foreach (var p in ps)
            {
                int pid = p.Pid;
                var st = PaintballRules.Ps(s, pid);
                var wd = Guns.W(st.W);
                PutU32(b, o, pid);
                b[o + 4] = (byte)GdMath.ClampI((long)Math.Ceiling(st.Hp), 0, 255);
                b[o + 5] = (byte)GdMath.ClampI(st.Mag, 0, 255);
                b[o + 6] = (byte)GdMath.ClampI(st.Res, 0, 255);
                int fl = (s.Out.Get(pid, false) ? 1 : 0) | (st.Rl > 0.0 ? 2 : 0) | (st.Crouch ? 4 : 0) | (st.Ads ? 8 : 0)
                    | (st.Slide > 0.0 ? 16 : 0) | (st.Regen ? 32 : 0);
                b[o + 7] = (byte)fl;
                b[o + 8] = (byte)Math.Max(0, Array.IndexOf(Guns.Ids, st.W));
                b[o + 9] = (byte)GdMath.ClampI(st.Rl > 0.0 ? (long)(255.0 * (1.0 - st.Rl / wd.Reload)) : 0, 0, 255);
                b[o + 10] = unchecked((byte)(sbyte)GdMath.ClampI(GdMath.RoundI(GdMath.Clamp(p.Aim.Y, -1.0, 1.0) * 127.0), -127, 127));
                o += 11;
            }
            NetCount(s, b.Length);
            s.Log.Add(new PbCall("all", "_c_state", new object?[] { b }));
            if (!s.BoardDirty)
                return;
            s.BoardDirty = false;
            var bb = new byte[ps.Count * 12];
            int k = 0;
            foreach (var p in ps)
            {
                int pid = p.Pid;
                PutU32(bb, k, pid);
                bb[k + 4] = (byte)Math.Min(255L, s.OutsBy.Get(pid, 0));
                bb[k + 5] = (byte)Math.Min(255L, s.Deaths.Get(pid, 0));
                PutU16(bb, k + 6, Math.Min(65535L, s.Tags.Get(pid, 0)));
                PutU16(bb, k + 8, Math.Min(65535L, (long)s.DmgBy.Get(pid, 0.0)));
                bb[k + 10] = (byte)Math.Min(255L, s.Heads.Get(pid, 0));
                bb[k + 11] = unchecked((byte)s.Teams.Get(pid, 0));
                k += 12;
            }
            NetCount(s, bb.Length);
            s.Log.Add(new PbCall("all", "_c_board", new object?[] { bb }));
        }

        /// <summary>paintball.gd:1107-1116 _tell_count: ("to", pid, "_c_refuse", [why, mag, fired, res]); people only.</summary>
        public static void TellCount(PbState s, PbBody p, PbPlayer ps, int why)
        {
            int pid = p.Pid;
            if (!p.HasCam || (s.Peers.Contains(pid) ? s.BotClients.Contains(pid) : true))
                return;
            if (why != 0)
            {
                if (s.Clock - (ps.RefT ?? -9.0) < 0.15)
                    return;
                ps.RefT = s.Clock;
                s.Refusals++;
            }
            s.Log.Add(new PbCall("to", pid, "_c_refuse", new object?[] { why, ps.Mag, ps.Fired, ps.Res }));
        }

        /// <summary>paintball.gd:1119-1120 _hit_mark.</summary>
        public static void HitMark(PbState s, int pid, int dmg, bool head, bool kill, Vector3 at)
            => s.Log.Add(new PbCall("to", pid, "_c_hm", new object?[] { dmg, (head ? 1 : 0) | (kill ? 2 : 0), at }));

        /// <summary>paintball.gd:1123-1124 _hurt_note.</summary>
        public static void HurtNote(PbState s, int pid, Vector3 from, int dmg)
            => s.Log.Add(new PbCall("to", pid, "_c_hurt", new object?[] { from, dmg }));

        /// <summary>paintball.gd:1959-1978 _c_state, the decode half (the rain / leaves / own-state hooks are view code).</summary>
        public static void DecodeState(PbClient c, byte[] b)
        {
            if (b.Length < 9)
                return;
            int gf = b[0];
            c.ClWind = new Vector3((float)GetHalf(b, 1), 0f, (float)GetHalf(b, 3));
            c.ClSprk = (gf & 2) != 0 ? GetHalf(b, 5) : -1.0;
            c.ClHeads = new[] { (gf & 4) != 0, (gf & 8) != 0 };
            int n = GetU16(b, 7);
            var st = new GdDict<long, PbSt>();
            int o = 9;
            for (int i = 0; i < n; i++)
            {
                if (o + 11 > b.Length)
                    break;
                long pid = GetU32(b, o);
                st[pid] = new PbSt
                {
                    Hp = b[o + 4], Mag = b[o + 5], Res = b[o + 6], Fl = b[o + 7], W = Math.Min((int)b[o + 8], Guns.Ids.Length - 1),
                    Rl = b[o + 9] / 255.0, Ay = (sbyte)b[o + 10] / 127.0,
                };
                o += 11;
            }
            c.St = st;
            c.ClRain = (gf & 1) != 0;
        }

        /// <summary>paintball.gd:2054-2060 _c_board.</summary>
        public static void DecodeBoard(PbClient c, byte[] b)
        {
            var d = new GdDict<long, int[]>();
            int o = 0;
            while (o + 12 <= b.Length)
            {
                d[GetU32(b, o)] = new[] { (int)b[o + 4], b[o + 5], GetU16(b, o + 6), GetU16(b, o + 8), b[o + 10], b[o + 11] };
                o += 12;
            }
            c.Board = d;
        }

        /// <summary>
        /// paintball.gd:2113-2154 _c_tr: hasMap = map != null; myEid = my body's eid (-1: none); ms = Time.get_ticks_msec();
        /// rtt = _gf_rtt(). Appends ("tracer", from, to, n, team, widx, hit, local-or-null, sky, look) and
        /// ("audio", FIRE_SFX[widx], from, 0.85) to log; counts GfLate / OwnEchoBalls on c.
        /// </summary>
        public static void DecodeTracers(PbClient c, byte[] b, bool hasMap, long myEid, long ms, double rtt, List<PbCall> log)
        {
            if (!hasMap)
                return;
            int o = 0;
            var heard = new HashSet<long>();   // shooter eid -> played (a SPLATTER shot is 8 tracers: one sound)
            while (o + 25 <= b.Length)
            {
                var from = new Vector3((float)GetHalf(b, o), (float)GetHalf(b, o + 2), (float)GetHalf(b, o + 4));
                var to = new Vector3((float)GetHalf(b, o + 6), (float)GetHalf(b, o + 8), (float)GetHalf(b, o + 10));
                var n = new Vector3((sbyte)b[o + 12], (sbyte)b[o + 13], (sbyte)b[o + 14]) / 127f;
                int fl = b[o + 15];
                long shooter = GetU32(b, o + 16);
                long hit = GetU32(b, o + 20);
                Vector3? local = null;
                o += 25;
                if ((fl & 8) != 0)
                {
                    if (o + 6 > b.Length)
                        break;
                    local = new Vector3((float)GetHalf(b, o), (float)GetHalf(b, o + 2), (float)GetHalf(b, o + 4));
                    o += 6;
                }
                int team = (fl & 1) != 0 ? 1 : 0;
                int widx = Math.Min((fl >> 4) & 3, Guns.Ids.Length - 1);
                bool sky = (fl & 4) != 0;
                if (shooter == myEid && myEid >= 0)
                {
                    // my own ball: drawn on the press; one I never drew shows late, with no sound
                    bool drew = ms * 0.001 - c.LastLocalShot < rtt + 0.35;
                    log.Add(new PbCall("tracer", from, to, n, team, widx, hit, local, sky, drew ? 2 : 0));
                    if (!drew)
                    {
                        c.OwnEchoBalls++;
                        if (heard.Add(shooter))
                            c.GfLate++;
                    }
                    continue;
                }
                log.Add(new PbCall("tracer", from, to, n, team, widx, hit, local, sky, 0));
                if (shooter != myEid && heard.Add(shooter))
                    log.Add(new PbCall("audio", FireSfx[widx], from, 0.85));
            }
        }
    }
}
