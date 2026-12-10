using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>One box on the wire (game.gd:_box_state 4588-4591): [spot, state, item, owner, t].</summary>
    public sealed record DlBoxWire(int Spot, string State, string Item, int Owner, double T);

    /// <summary>
    /// The 4 Hz state packet (game.gd:_broadcast 4454-4482 + _extra_state 4562-4584), as the "st" dictionary the
    /// clients get (_c_state). Keys: s r t q b d p, then pw bx [sx] cp tr dr wet el se egg fx. Sx is null when there is
    /// no BUDGET SURPLUS (the key is left out).
    /// </summary>
    public sealed class DlStateMsg
    {
        public string S = "";
        public int R;
        public double T;
        public int Q;
        public byte[] B = Array.Empty<byte>();
        public int[] D = Array.Empty<int>();
        public int[] P = Array.Empty<int>();
        public bool Pw;
        public DlBoxWire Bx = new DlBoxWire(0, "idle", "", 0, 0.0);
        public List<DlBoxWire>? Sx;
        /// <summary>[state, owner, t, slaps, weapon name ("" = none)].</summary>
        public (string State, int Owner, double T, int Slaps, string W) Cp;
        public List<(string State, double T)> Tr = new List<(string, double)>();
        /// <summary>[kind, x, z, fading (t &lt; 6 s: 1)].</summary>
        public List<(int K, double X, double Z, int Fading)> Dr = new List<(int, double, double, int)>();
        public bool Wet;
        public double El;
        public int Se;
        public (int Cards, bool Safe, double Upload, bool Done) Egg;
        public (double DoubleT, double PinkT, double SurplusT) Fx;
    }

    /// <summary>
    /// Card P4-DL-07: the state packet's payload and codes, game.gd:4454-4626 (the send stays engine side: the mode
    /// hands <see cref="BuildState"/>'s result to every client and sends <see cref="TakeEarns"/> pops: to pid 1 locally
    /// unless dedicated, else to connected peers). Golden: deadline_wire/codes, pack, state, clbox
    /// (tools/port_export/deadline_wire.gd); gate: DeadlineWireTests.
    /// </summary>
    public static class DeadlineWire
    {
        /// <summary>game.gd:4491-4492 a weapon as one int: its index in WKEYS (unknown: 0), +100 for a COPY.</summary>
        public static int WCode(DlWeapon w)
        {
            return Math.Max(0, Array.IndexOf(DeadlineTables.WKeys, w.W)) + (w.Up ? 100 : 0);
        }

        /// <summary>game.gd:4495-4498 a code back to its display name ("" for code &lt; 0).</summary>
        public static string WDecode(int code)
        {
            if (code < 0)
                return "";
            return WName(new DlWeapon { W = DeadlineTables.WKeys[code % 100], Up = code >= 100 });
        }

        /// <summary>game.gd:4620-4623 the display name (a COPY: its AUGMENTOR name, or "name +").</summary>
        public static string WName(DlWeapon w)
        {
            if (w.Up)
                return DeadlineTables.CopyNames.Get(w.W, w.W + " +");
            return w.W;
        }

        /// <summary>game.gd:4503-4512 5 ints per player (rows of 13 or 14 ints, in insertion order).</summary>
        public static int[] PackPlayers(GdDict<int, int[]> ps)
        {
            var outL = new List<int>();
            foreach (var kv in ps)
            {
                int[] a = kv.Value;
                outL.Add(kv.Key);
                outL.Add(a[0]);
                long f = (long)a[1] | ((long)a[2] << 4) | ((long)a[3] << 8) | (GdMath.ClampI(a[4], 0, 63) << 12) | ((long)a[5] << 18);
                outL.Add(unchecked((int)f));
                long w = ((long)a[6] + 1) | (((long)a[9] + 1) << 8) | (((long)a[10] + 1) << 16) | (GdMath.ClampI(a.Length > 13 ? a[13] : 0, 0, 7) << 24);
                outL.Add(unchecked((int)w));
                long g = GdMath.ClampI((long)a[7] + 1, 0, 1023) | (GdMath.ClampI((long)a[11] + 1, 0, 2047) << 10) | (GdMath.ClampI(a[8], 0, 100) << 21) | ((long)a[12] << 28);
                outL.Add(unchecked((int)g));
            }
            return outL.ToArray();
        }

        /// <summary>game.gd:4515-4526 back to 14 ints per player.</summary>
        public static GdDict<int, int[]> UnpackPlayers(int[] buf)
        {
            var outD = new GdDict<int, int[]>();
            var b = buf;
            for (int i = 0; i < b.Length - 4; i += 5)
            {
                int f = b[i + 2];
                int g = b[i + 4];
                outD[b[i]] = new[] { b[i + 1], f & 15, (f >> 4) & 15, (f >> 8) & 15, (f >> 12) & 63, (f >> 18) & 255,
                    (b[i + 3] & 255) - 1, (g & 1023) - 1, (g >> 21) & 127, ((b[i + 3] >> 8) & 255) - 1, ((b[i + 3] >> 16) & 255) - 1,
                    ((g >> 10) & 2047) - 1, (g >> 28) & 1, (b[i + 3] >> 24) & 7 };
            }
            return outD;
        }

        /// <summary>game.gd:4531-4540 [money, hp, max, state, bleed, perks, weapon name, mag, revive 0..1, other, third,
        /// reserve, reloading, [codes], toner] per player (rows shorter than 13 pass through unchanged).</summary>
        public static GdDict<int, List<object>> DecodePlayers(GdDict<int, int[]> ps)
        {
            var outD = new GdDict<int, List<object>>();
            foreach (var kv in ps)
            {
                int[] a = kv.Value;
                if (a.Length >= 13)
                {
                    outD[kv.Key] = new List<object> { a[0], a[1], a[2], a[3], a[4], a[5], WDecode(a[6]), a[7], a[8] / 100.0, WDecode(a[9]),
                        WDecode(a[10]), a[11], a[12] == 1, new int[] { a[6], a[9], a[10] }, a.Length > 13 ? a[13] : 0 };
                }
                else
                {
                    var l = new List<object>();
                    foreach (int x in a)
                        l.Add(x);
                    outD[kv.Key] = l;
                }
            }
            return outD;
        }

        /// <summary>game.gd:4555-4560 perks as bits in PERK_INFO order.</summary>
        public static int PerkBits(IEnumerable<string> pks)
        {
            int b = 0;
            var keys = DeadlineTables.PerkInfos.Keys();
            foreach (var k in pks)
                b |= 1 << keys.IndexOf(k);
            return b;
        }

        /// <summary>game.gd:4563-4571</summary>
        public static List<string> PerkList(int bits)
        {
            var outL = new List<string>();
            var keys = DeadlineTables.PerkInfos.Keys();
            for (int i = 0; i < keys.Count; i++)
            {
                if ((bits & (1 << i)) != 0)
                    outL.Add(keys[i]);
            }
            return outL;
        }

        /// <summary>game.gd:4588-4591 the item shows only while it is on offer or spinning.</summary>
        public static DlBoxWire BoxState(DlBox bx)
        {
            string item = bx.State == "offer" || bx.State == "spin" ? bx.Item : "";
            return new DlBoxWire(bx.Spot, bx.State, item, bx.Owner, GdMath.Snapped(bx.T, 0.1));
        }

        /// <summary>game.gd:4456-4471 + 4562-4584: the packet (snappedf as written, crowd alive from the crowd).</summary>
        public static DlStateMsg BuildState(DeadlineRules r)
        {
            var S = r.S;
            var ps = new GdDict<int, int[]>();
            foreach (var kv in S.Pl)
            {
                var s = kv.Value;
                var w = DeadlineRules.Held(s);
                int[] others = { -1, -1 };
                int k = 0;
                for (int i = 0; i < s.Slots.Count; i++)
                {
                    if (i != s.Cur && k < 2)
                    {
                        others[k] = WCode(s.Slots[i]);
                        k += 1;
                    }
                }
                int rl = s.Rl > 0.0 ? 1 : 0;
                ps[kv.Key] = new[] { unchecked((int)s.Money), s.Hp, s.Max, (int)s.St, (int)Math.Ceiling(s.Bleed), PerkBits(s.Perks), WCode(w), w.Ammo,
                    (int)(s.Rev * 100.0), others[0], others[1], w.Res, rl, s.Nades };
            }
            var st = new DlStateMsg
            {
                S = S.Stage,
                R = S.RoundNo,
                T = GdMath.Snapped(S.StageT, 0.1),
                Q = S.Queue + r.Crowd.Alive(),
                P = PackPlayers(ps),
            };
            var bs = new byte[S.Boards.Count];
            for (int i = 0; i < bs.Length; i++)
                bs[i] = unchecked((byte)S.Boards[i]);
            st.B = bs;
            st.D = S.DoorPaid.ToArray();
            // _extra_state
            st.Pw = S.Power;
            st.Bx = BoxState(S.Box);
            if (S.Sale.Count > 0)
            {
                var sx = new List<DlBoxWire>();
                foreach (var kv in S.Sale)
                    sx.Add(BoxState(kv.Value));
                st.Sx = sx;
            }
            st.Cp = (S.Copier.State, S.Copier.Owner, GdMath.Snapped(S.Copier.T, 0.1), S.Copier.Slaps, S.Copier.W != null ? S.Copier.W.W : "");
            var ts = new List<(string, double)>();
            foreach (var tr in S.Traps)
                ts.Add((tr.State, GdMath.Snapped(tr.T, 0.1)));
            st.Tr = ts;
            var dr = new List<(int, double, double, int)>();
            foreach (var d in S.Drops)
                dr.Add((d.K, GdMath.Snapped((double)d.Pos.X, 0.01), GdMath.Snapped((double)d.Pos.Y, 0.01), d.T < 6.0 ? 1 : 0));
            st.Dr = dr;
            st.Wet = S.Wet;
            st.El = S.Stage == "elevator" ? GdMath.Snapped(S.ElevatorT, 0.1) : -1.0;
            st.Se = S.ShiftEnd;
            st.Egg = (S.Egg.Cards, S.Egg.Safe, GdMath.Snapped(S.Egg.Upload, 1.0), S.Egg.Done);
            st.Fx = (GdMath.Snapped(S.DoubleT, 1.0), GdMath.Snapped(S.PinkT, 1.0), GdMath.Snapped(S.SurplusT, 1.0));
            return st;
        }

        /// <summary>game.gd:4474-4482 every player's non-zero earn, zeroed, in pl order.</summary>
        public static List<(int Pid, int N)> TakeEarns(DeadlineRules r)
        {
            var outL = new List<(int, int)>();
            foreach (var kv in r.S.Pl)
            {
                int e = unchecked((int)kv.Value.Earn);
                if (e != 0)
                {
                    kv.Value.Earn = 0;
                    outL.Add((kv.Key, e));
                }
            }
            return outL;
        }

        /// <summary>game.gd:4595-4603 client: the box at a spot in the mirrored packet (the real one unless moving, else a
        /// surplus one), or null.</summary>
        public static DlBoxWire? ClBox(DlStateMsg cl, int spot)
        {
            var bx = cl.Bx;
            if (bx != null && bx.Spot == spot && bx.State != "moving")
                return bx;
            if (cl.Sx != null)
            {
                foreach (var sb in cl.Sx)
                {
                    if (sb.Spot == spot)
                        return sb;
                }
            }
            return null;
        }

        /// <summary>game.gd:4606-4610</summary>
        public static List<int> ClBoxSpots(DlStateMsg cl)
        {
            var outL = new List<int>();
            for (int i = 0; i < Floor.BoxSpots.Length; i++)
            {
                if (ClBox(cl, i) != null)
                    outL.Add(i);
            }
            return outL;
        }
    }
}
