using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.LunchWars
{
    /// <summary>
    /// lunch_wars.gd 4360-4594: the client state on the wire. The host reads its LunchCs directly; remote peers get it in
    /// two byte channels and rebuild the same LunchCs:
    /// FAST (4 Hz, unreliable, per recipient): clocks, KOs, the recipient's own record, and per kid [pid s32, hp %, nap s,
    /// flags], changed ones only (a keyframe, every NET_KEY_EVERY-th send, has them all).
    /// SLOW (reliable, only when it changes): lunch states, walls, towers' HP, chest queues, boss cooldowns, per kid
    /// [pid, hero, team, level, K, D, A, 6 items, 6 stacks, net worth / 50], the truck.
    /// Little-endian, Godot's PackedByteArray encode_* layout. Golden: port/golden/lunch_net (Godot's own functions).
    /// </summary>
    public static class LunchNet
    {
        public const int NET_KEY_EVERY = 8;
        public const int SLOW_TEAM = 13, SLOW_KID = 23, FAST_HEAD = 13, FAST_ME = 41, FAST_KID = 7;

        /// <summary>lunch_wars.gd 4405-4406 _tenths: a clock in tenths, 0..65534.</summary>
        public static int Tenths(double clk) => (int)Math.Clamp(GdMath.RoundI(clk * 10.0), 0, 65534);

        static void U8(List<byte> b, long v) => b.Add((byte)(v & 0xFF));
        static void U16(List<byte> b, long v) { b.Add((byte)(v & 0xFF)); b.Add((byte)((v >> 8) & 0xFF)); }
        static void S32(List<byte> b, long v) { for (int i = 0; i < 4; i++) b.Add((byte)((v >> (8 * i)) & 0xFF)); }
        static long Clamp(long v, long lo, long hi) => Math.Clamp(v, lo, hi);

        /// <summary>lunch_wars.gd 4409-4441 _pack_slow.</summary>
        public static byte[] PackSlow(LunchCs cs)
        {
            var b = new List<byte>(64);
            for (int t = 0; t < 2; t++)
            {
                U8(b, cs.Ls[t]);
                U8(b, cs.Walls[t]);
                for (int i = 0; i < 5; i++)
                    U8(b, cs.Tw[t][i] + 1);
                U8(b, Math.Min(255, cs.Q[t][0]));
                U8(b, Math.Min(255, cs.Q[t][1]));
                U16(b, Tenths(cs.Boss[t][0]));
                U16(b, Tenths(cs.Boss[t][1]));
            }
            U8(b, cs.Kids.Count);
            foreach (var kv in cs.Kids)
            {
                var k = kv.Value;
                S32(b, kv.Key);
                U8(b, k.H);   // (encode_s8: the same byte)
                U8(b, k.T);
                U8(b, k.Lv);
                U8(b, Math.Min(255, k.K));
                U8(b, Math.Min(255, k.D));
                U8(b, Math.Min(255, k.A));
                for (int i = 0; i < 6; i++)
                    U8(b, k.It[i]);
                for (int i = 0; i < 6; i++)
                    U8(b, Math.Min(255, k.St[i]));
                U8(b, Clamp(k.Nw / 50, 0, 255));
            }
            U16(b, Tenths(cs.Truck));
            return b.ToArray();
        }

        /// <summary>lunch_wars.gd 4444-4501 _pack_fast for one recipient: `me` is its own record (null: none), `players`
        /// every body in players() order, `prev` the kid records last sent to it (updated to what this send carries:
        /// all of them, as Godot keeps them). key = a keyframe (every record).</summary>
        public static byte[] PackFast(LunchCs cs, LunchCsMe? me, IReadOnlyList<int> players, GdDict<int, byte[]> prev, bool key)
        {
            var b = new List<byte>(96);
            U8(b, (key ? 1 : 0) | (cs.Recess ? 2 : 0) | (cs.Pick ? 4 : 0));
            U16(b, Tenths(cs.Clk));
            U16(b, Clamp(cs.Tl, 0, 65535));
            U16(b, Clamp(cs.Kos[0], 0, 65535));
            U16(b, Clamp(cs.Kos[1], 0, 65535));
            U16(b, Tenths(cs.Wave));
            U16(b, Clamp(cs.Wn, 0, 65535));
            if (me == null)
                U8(b, 0);
            else
            {
                U8(b, 1);
                U16(b, Clamp(me.W, 0, 65535));
                U8(b, Clamp(me.Inc, 0, 255));
                U8(b, Clamp(me.En, 0, 255));
                U8(b, Clamp(me.Emx, 0, 255));
                U16(b, me.Rk[0] | (me.Rk[1] << 4) | (me.Rk[2] << 8) | (me.Rk[3] << 12));
                U8(b, Clamp(me.Pts, 0, 255));
                for (int i = 0; i < 4; i++)
                    U16(b, Tenths(me.Rd[i]));
                for (int i = 0; i < 6; i++)
                    U16(b, Tenths(me.Ird[i]));
                U8(b, me.Xp);
                U8(b, me.Ch);
                U8(b, me.Chp);
                U16(b, Tenths(me.Bb));
                U16(b, Clamp(me.Bbc, 0, 65535));
                U8(b, me.Home);
                for (int i = 0; i < 3; i++)
                    U8(b, me.Pet[i]);
                U8(b, 0);
            }
            var recs = new List<byte>();
            int n = 0;
            var now = new GdDict<int, byte[]>();
            foreach (int pid in players)
            {
                var r = new List<byte>(7);
                S32(r, pid);
                U8(r, cs.Hp.Get(pid, 100));
                U8(r, Clamp(cs.Nap.Get(pid, 0), 0, 255));
                U8(r, cs.Fl.Get(pid, 0));
                var ra = r.ToArray();
                now[pid] = ra;
                if (key || !prev.TryGetValue(pid, out var old) || !Same(old, ra))
                {
                    recs.AddRange(ra);
                    n++;
                }
            }
            prev.Clear();
            foreach (var kv in now)
                prev[kv.Key] = kv.Value;
            U8(b, n);
            b.AddRange(recs);
            return b.ToArray();
        }

        // ------------------------------------------------------------------ the toy stream (lunch_wars.gd 4124-4190)
        public const double TOY_NET_DT = 0.1;
        public const int TOY_CHUNK = 120, TOY_REC = 11;   // (120 * 11 bytes < one 1392-byte packet)

        /// <summary>lunch_wars.gd 4132-4157 _send_toys: 11 bytes a toy (eid u32, x / z s16 in 5 mm, height u8 in 5 cm, yaw u8,
        /// HP % u8), in chunks of TOY_CHUNK toys. Rotation: the toy's (fwd = -basis.z).</summary>
        public static List<byte[]> PackToys(IEnumerable<(int Eid, System.Numerics.Vector3 Pos, System.Numerics.Quaternion Rot, double Hp, double Max)> toys)
        {
            var o = new List<byte[]>();
            var b = new List<byte>(TOY_CHUNK * TOY_REC);
            int n = 0;
            foreach (var (eid, pos, rot, hp, max) in toys)
            {
                var fwd = -System.Numerics.Vector3.Transform(System.Numerics.Vector3.UnitZ, rot);
                S32(b, (uint)eid);
                U16(b, Clamp(GdMath.RoundI(pos.X * 200.0), -32767, 32767));
                U16(b, Clamp(GdMath.RoundI(pos.Z * 200.0), -32767, 32767));
                U8(b, Clamp(GdMath.RoundI(pos.Y * 20.0), 0, 255));
                long yaw = GdMath.RoundI(Math.Atan2(-fwd.X, -fwd.Z) / (Math.PI * 2.0) * 256.0);
                U8(b, ((yaw % 256) + 256) % 256);
                U8(b, Clamp((long)Math.Ceiling(100.0 * hp / Math.Max(1.0, max)), 0, 100));
                n++;
                if (n >= TOY_CHUNK)
                {
                    o.Add(b.ToArray());
                    b.Clear();
                    n = 0;
                }
            }
            if (n > 0)
                o.Add(b.ToArray());
            return o;
        }

        /// <summary>lunch_wars.gd 4166-4176 _c_toys's read: each record's eid, position, yaw (radians) and HP %.</summary>
        public static List<(int Eid, System.Numerics.Vector3 Pos, double Yaw, int Hp)> ReadToys(byte[] buf)
        {
            var o = new List<(int, System.Numerics.Vector3, double, int)>();
            for (int at = 0; at < buf.Length - 10; at += TOY_REC)
            {
                int eid = buf[at] | (buf[at + 1] << 8) | (buf[at + 2] << 16) | (buf[at + 3] << 24);
                float x = (short)(buf[at + 4] | (buf[at + 5] << 8)) / 200f, z = (short)(buf[at + 6] | (buf[at + 7] << 8)) / 200f, y = buf[at + 8] / 20f;
                o.Add((eid, new System.Numerics.Vector3(x, y, z), buf[at + 9] / 256.0 * Math.PI * 2.0, buf[at + 10]));
            }
            return o;
        }

        static bool Same(byte[] a, byte[] c)
        {
            if (a.Length != c.Length)
                return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i] != c[i])
                    return false;
            return true;
        }

        public static bool Same(IReadOnlyList<byte>? a, IReadOnlyList<byte>? c)
        {
            if (a == null || c == null)
                return a == c;
            if (a.Count != c.Count)
                return false;
            for (int i = 0; i < a.Count; i++)
                if (a[i] != c[i])
                    return false;
            return true;
        }
    }

    /// <summary>The server's per-recipient wire memory (lunch_wars.gd 4370-4372 _fast_prev / _fast_n / _slow_sent) and the
    /// send step of 4380-4402 _net_send: what goes to each peer this round.</summary>
    public sealed class LunchNetServer
    {
        readonly GdDict<int, GdDict<int, byte[]>> _prev = new GdDict<int, GdDict<int, byte[]>>();
        readonly GdDict<int, int> _n = new GdDict<int, int>();
        readonly GdDict<int, byte[]> _slowSent = new GdDict<int, byte[]>();
        /// <summary>A peer it is sending to (has wire memory for).</summary>
        public bool Knows(int pid) => _n.Has(pid);
        /// <summary>(labs) _net_stat: sends, fast / slow bytes, the biggest keyframe (fast + slow).</summary>
        public long N, FastBytes, SlowBytes, KeyMax;

        /// <summary>One send round to `audience` (remote peers): (pid, slow or null if unchanged, fast). `meOf` gives each
        /// recipient's own record.</summary>
        public List<(int Pid, byte[]? Slow, byte[] Fast)> Send(LunchCs cs, IReadOnlyList<int> audience, IReadOnlyList<int> players, Func<int, LunchCsMe?> meOf)
        {
            var o = new List<(int, byte[]?, byte[])>();
            var slow = LunchNet.PackSlow(cs);
            foreach (int pid in audience)
            {
                byte[]? s = null;
                if (!_slowSent.TryGetValue(pid, out var last) || !LunchNet.Same(last, slow))
                {
                    _slowSent[pid] = slow;
                    SlowBytes += slow.Length;
                    s = slow;
                }
                int n = _n.Get(pid, 0);
                bool key = n % LunchNet.NET_KEY_EVERY == 0;
                _n[pid] = n + 1;
                if (!_prev.TryGetValue(pid, out var prev))
                    _prev[pid] = prev = new GdDict<int, byte[]>();
                var fast = LunchNet.PackFast(cs, meOf(pid), players, prev, key);
                FastBytes += fast.Length;
                N++;
                if (key)
                    KeyMax = Math.Max(KeyMax, fast.Length + slow.Length);
                o.Add((pid, s, fast));
            }
            if (_prev.Count > audience.Count)
                foreach (var pid in new List<int>(_prev.Keys()))
                    if (!Contains(audience, pid))
                    {
                        _prev.Remove(pid);
                        _n.Remove(pid);
                        _slowSent.Remove(pid);
                    }
            return o;
        }

        static bool Contains(IReadOnlyList<int> l, int v)
        {
            foreach (var x in l)
                if (x == v)
                    return true;
            return false;
        }
    }

    /// <summary>A remote client's side (lunch_wars.gd 4504-4594 _c_slow / _c_fast / _cl_rebuild): the two channels back
    /// into the LunchCs the HUD reads. Cs stays null until both have arrived.</summary>
    public sealed class LunchNetClient
    {
        public LunchCs? Slow, Fast;
        public readonly GdDict<int, long> Hp = new GdDict<int, long>(), Nap = new GdDict<int, long>(), Fl = new GdDict<int, long>();
        public LunchCs? Cs;

        static int U8(byte[] b, int o) => o >= 0 && o < b.Length ? b[o] : 0;   // (Godot's decode_* past the end: an error and 0)
        static int S8(byte[] b, int o) => (sbyte)U8(b, o);
        static int U16(byte[] b, int o) => o >= 0 && o + 2 <= b.Length ? b[o] | (b[o + 1] << 8) : 0;
        static int S32(byte[] b, int o) => o >= 0 && o + 4 <= b.Length ? b[o] | (b[o + 1] << 8) | (b[o + 2] << 16) | (b[o + 3] << 24) : 0;

        /// <summary>lunch_wars.gd 4504-4550 _c_slow. False: too short (ignored).</summary>
        public bool OnSlow(byte[] b)
        {
            if (b.Length < 27)
                return false;
            var d = new LunchCs();
            for (int t = 0; t < 2; t++)
            {
                int at = t * LunchNet.SLOW_TEAM;
                d.Ls[t] = U8(b, at);
                d.Walls[t] = U8(b, at + 1);
                for (int i = 0; i < 5; i++)
                    d.Tw[t][i] = U8(b, at + 2 + i) - 1;
                d.Q[t][0] = U8(b, at + 7);
                d.Q[t][1] = U8(b, at + 8);
                d.Boss[t][0] = U16(b, at + 9) / 10.0;
                d.Boss[t][1] = U16(b, at + 11) / 10.0;
            }
            for (int t = 0; t < 2; t++)
                for (int lane = 0; lane < 2; lane++)
                {
                    bool up = false;
                    for (int i = 0; i < 4; i++)
                        if (LunchRules.TOWERS[i].Lane == lane && d.Tw[t][i] >= 0)
                            up = true;
                    d.Broken[t][lane] = !up;
                }
            int o = 26;
            int nk = U8(b, o);
            o += 1;
            for (int k = 0; k < nk; k++)
            {
                if (o + LunchNet.SLOW_KID > b.Length)
                    break;
                var kid = new LunchCsKid { H = S8(b, o + 4), T = U8(b, o + 5), Lv = U8(b, o + 6), K = U8(b, o + 7), D = U8(b, o + 8), A = U8(b, o + 9), Nw = U8(b, o + 22) * 50L };
                for (int i = 0; i < 6; i++)
                {
                    kid.It[i] = U8(b, o + 10 + i);
                    kid.St[i] = U8(b, o + 16 + i);
                }
                d.Kids[S32(b, o)] = kid;
                o += LunchNet.SLOW_KID;
            }
            d.Truck = o + 2 <= b.Length ? U16(b, o) / 10.0 : 0.0;
            Slow = d;
            Rebuild();
            return true;
        }

        /// <summary>lunch_wars.gd 4553-4594 _c_fast. False: too short (ignored).</summary>
        public bool OnFast(byte[] b)
        {
            if (b.Length < 15)
                return false;
            int flags = U8(b, 0);
            if ((flags & 1) != 0)
            {
                Hp.Clear();
                Nap.Clear();
                Fl.Clear();
            }
            var f = new LunchCs
            {
                Clk = U16(b, 1) / 10.0, Tl = U16(b, 3), Wave = U16(b, 9) / 10.0, Wn = U16(b, 11), Recess = (flags & 2) != 0, Pick = (flags & 4) != 0,
            };
            f.Kos[0] = U16(b, 5);
            f.Kos[1] = U16(b, 7);
            int o = LunchNet.FAST_HEAD;
            if (U8(b, o) == 1 && o + LunchNet.FAST_ME <= b.Length)
            {
                int rk = U16(b, o + 6);
                var me = new LunchCsMe
                {
                    W = U16(b, o + 1), Inc = U8(b, o + 3), En = U8(b, o + 4), Emx = U8(b, o + 5), Pts = U8(b, o + 8), Xp = U8(b, o + 29), Ch = U8(b, o + 30),
                    Chp = U8(b, o + 31), Bb = U16(b, o + 32) / 10.0, Bbc = U16(b, o + 34), Home = U8(b, o + 36),
                };
                me.Rk = new[] { rk & 15, (rk >> 4) & 15, (rk >> 8) & 15, (rk >> 12) & 15 };
                for (int i = 0; i < 4; i++)
                    me.Rd[i] = U16(b, o + 9 + i * 2) / 10.0;
                for (int i = 0; i < 6; i++)
                    me.Ird[i] = U16(b, o + 17 + i * 2) / 10.0;
                for (int i = 0; i < 3; i++)
                    me.Pet[i] = U8(b, o + 37 + i);
                f.Me = me;
                o += LunchNet.FAST_ME;
            }
            else
                o += 1;
            int nk = U8(b, o);
            o += 1;
            for (int i = 0; i < nk; i++)
            {
                if (o + LunchNet.FAST_KID > b.Length)
                    break;
                int pid = S32(b, o);
                int hp = U8(b, o + 4), nap = U8(b, o + 5), fl = U8(b, o + 6);
                if (hp < 100) Hp[pid] = hp; else Hp.Remove(pid);
                if (nap > 0) Nap[pid] = nap; else Nap.Remove(pid);
                if (fl != 0) Fl[pid] = fl; else Fl.Remove(pid);
                o += LunchNet.FAST_KID;
            }
            Fast = f;
            Rebuild();
            return true;
        }

        /// <summary>lunch_wars.gd 4581-4588 _cl_rebuild: the slow part, then the fast fields and the kid maps over it.</summary>
        void Rebuild()
        {
            if (Fast == null || Slow == null)
                return;
            var s = Slow;
            var d = new LunchCs
            {
                Ls = (long[])s.Ls.Clone(), Walls = (long[])s.Walls.Clone(), Tw = new[] { (long[])s.Tw[0].Clone(), (long[])s.Tw[1].Clone() },
                Broken = new[] { (bool[])s.Broken[0].Clone(), (bool[])s.Broken[1].Clone() }, Q = new[] { (long[])s.Q[0].Clone(), (long[])s.Q[1].Clone() },
                Boss = new[] { (double[])s.Boss[0].Clone(), (double[])s.Boss[1].Clone() }, Kids = s.Kids, Truck = s.Truck,
                Clk = Fast.Clk, Tl = Fast.Tl, Kos = (long[])Fast.Kos.Clone(), Wave = Fast.Wave, Wn = Fast.Wn, Pick = Fast.Pick, Recess = Fast.Recess, Me = Fast.Me,
                MeW = Fast.Me != null ? Fast.Me.W : 0,
            };
            foreach (var kv in Hp) d.Hp[kv.Key] = kv.Value;
            foreach (var kv in Nap) d.Nap[kv.Key] = kv.Value;
            foreach (var kv in Fl) d.Fl[kv.Key] = kv.Value;
            Cs = d;
        }
    }
}
