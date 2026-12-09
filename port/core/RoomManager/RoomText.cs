using System;
using System.Collections.Generic;
using System.Text;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.RoomManager
{
    /// <summary>The small pure helpers of the room manager and the old server window.</summary>
    public static class RoomText
    {
        static int[] Cps(string s)
        {
            var o = new List<int>(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
                {
                    o.Add(char.ConvertToUtf32(s[i], s[i + 1]));
                    i++;
                }
                else
                    o.Add(s[i]);
            }
            return o.ToArray();
        }

        static string FromCps(IReadOnlyList<int> cps, int from, int count)
        {
            var sb = new StringBuilder();
            for (int i = from; i < from + count && i < cps.Count; i++)
                sb.Append(char.ConvertFromUtf32(cps[i]));
            return sb.ToString();
        }

        /// <summary>directory.gd:255-260 _clean_name: strip_edges, drop control characters, '"' and '\', then the first
        /// 24 characters (code points, as Godot counts them).</summary>
        public static string CleanName(string s)
        {
            var keep = new List<int>();
            foreach (int c in Cps(GdStrings.StripEdges(s)))
                if (c >= 32 && c != '"' && c != '\\')
                    keep.Add(c);
            return FromCps(keep, 0, 24);
        }

        static bool IsDigit(int c) => c >= '0' && c <= '9';

        static int Upper(int c)
        {
            if (c > 0xFFFF)
                return c;
            return char.ToUpperInvariant((char)c);
        }

        /// <summary>Godot String.naturalnocasecmp_to (directory.gd:247, the room list order): -1, 0 or 1. Runs of digits
        /// compare as numbers (leading zeros ignored), other characters case-insensitively by code point, and leading
        /// dots sort first.</summary>
        public static int NaturalNoCaseCmp(string a, string b)
        {
            int[] x = Cps(a), y = Cps(b);
            int i = 0, j = 0;
            int At(int[] s, int k) => k < s.Length ? s[k] : 0;
            while (At(x, i) == '.' || At(y, j) == '.')
            {
                if (At(x, i++) != '.')
                    return 1;
                if (At(y, j++) != '.')
                    return -1;
                if (At(y, j) == 0)
                    return 1;
                if (At(x, i) == 0)
                    return -1;
            }
            while (At(x, i) != 0)
            {
                if (At(y, j) == 0)
                    return 1;
                if (IsDigit(At(x, i)))
                {
                    if (!IsDigit(At(y, j)))
                        return -1;
                    int xs = i, ys = j;
                    while (IsDigit(At(x, i))) i++;
                    while (IsDigit(At(y, j))) j++;
                    while (At(x, xs) == '0' && xs != i) xs++;
                    while (At(y, ys) == '0' && ys != j) ys++;
                    int xl = i - xs, yl = j - ys;
                    if (xl < yl)
                        return -1;
                    if (xl > yl)
                        return 1;
                    while (xs != i && ys != j)
                    {
                        if (x[xs] < y[ys])
                            return -1;
                        if (x[xs] > y[ys])
                            return 1;
                        xs++;
                        ys++;
                    }
                }
                else if (IsDigit(At(y, j)))
                    return 1;
                else
                {
                    int ux = Upper(At(x, i)), uy = Upper(At(y, j));
                    if (ux < uy)
                        return -1;
                    if (ux > uy)
                        return 1;
                    i++;
                    j++;
                }
            }
            if (At(y, j) != 0)
                return -1;
            return 0;
        }

        /// <summary>Godot String.is_valid_int: an optional sign, then one or more ASCII digits, nothing else.</summary>
        static bool IsValidInt(string s)
        {
            int i = 0;
            if (i < s.Length && (s[i] == '+' || s[i] == '-'))
                i++;
            if (i >= s.Length)
                return false;
            for (; i < s.Length; i++)
                if (!IsDigit(s[i]))
                    return false;
            return true;
        }

        /// <summary>directory.gd:341-352 _ver_key: "1.2.3" &gt; "1.2.3-dev.abc" &gt; "1.2.2"; anything else ("dev", the old
        /// date-style versions) is [0, 0, 0, 0].</summary>
        public static long[] VerKey(string v)
        {
            string core = GdStrings.GetSlice(GdStrings.TrimPrefix(GdStrings.StripEdges(v), "v"), "+", 0);
            string pre = "";
            if (core.Contains("-"))
            {
                pre = core.Substring(core.IndexOf('-') + 1);
                core = GdStrings.GetSlice(core, "-", 0);
            }
            var p = core.Split('.');
            if (p.Length != 3 || !(IsValidInt(p[0]) && IsValidInt(p[1]) && IsValidInt(p[2])) || GdVar.Int(p[0]) >= 1000)
                return new long[] { 0, 0, 0, 0 };
            return new long[] { GdVar.Int(p[0]), GdVar.Int(p[1]), GdVar.Int(p[2]), pre == "" ? 1 : 0 };
        }

        /// <summary>directory.gd:355-361 is_newer(a, b): a is a later version than b.</summary>
        public static bool IsNewer(string a, string b)
        {
            var ka = VerKey(a);
            var kb = VerKey(b);
            for (int i = 0; i < 4; i++)
                if (ka[i] != kb[i])
                    return ka[i] > kb[i];
            return false;
        }

        /// <summary>panel.gd:728-735 _dur: "45s", "12m", "3h 4m", "2d 5h".</summary>
        public static string Dur(long secs)
        {
            if (secs < 60)
                return GdFormat.F("%ds", secs);
            if (secs < 3600)
                return GdFormat.F("%dm", secs / 60);
            if (secs < 86400)
                return GdFormat.F("%dh %dm", secs / 3600, (secs % 3600) / 60);
            return GdFormat.F("%dd %dh", secs / 86400, (secs % 86400) / 3600);
        }

        /// <summary>panel.gd:692-695 _vtext: "v1.2.3" for a number, the text as is otherwise, "version ?" for "".</summary>
        public static string VText(string v)
        {
            if (v == "")
                return "version ?";
            return IsValidInt(v.Substring(0, char.IsHighSurrogate(v[0]) && v.Length > 1 ? 2 : 1)) ? "v" + v : v;
        }

        /// <summary>os_tools.gd:250-257 _private_rank: 0 for 192.168.x, 1 for 10.x, 2 for 172.16-31.x, else -1.</summary>
        public static int PrivateRank(string a)
        {
            if (a.StartsWith("192.168.", StringComparison.Ordinal))
                return 0;
            if (a.StartsWith("10.", StringComparison.Ordinal))
                return 1;
            if (a.StartsWith("172.", StringComparison.Ordinal))
            {
                long n = GdVar.Int(GdStrings.GetSlice(a, ".", 1));
                if (n >= 16 && n <= 31)
                    return 2;
            }
            return -1;
        }

        /// <summary>os_tools.gd:246-247: adapter names that mark a virtual network (WSL, Hyper-V, VPNs, Docker...).</summary>
        public static readonly string[] Virtual = { "vethernet", "wsl", "hyper-v", "virtualbox", "vmware", "docker", "tailscale",
            "zerotier", "hamachi", "loopback", "bluetooth", "vpn", "tap", "tun", "virbr", "br-", "veth" };

        /// <summary>os_tools.gd:260-274 lan_addresses: this machine's private addresses, real adapters first (virtual ones
        /// only when there is nothing else), 192.168 before 10 before 172.16-31, then by text.
        /// <paramref name="interfaces"/> = (adapter label, its addresses).</summary>
        public static List<string> LanAddresses(IEnumerable<KeyValuePair<string, List<string>>> interfaces)
        {
            var real = new List<string>();
            var virt = new List<string>();
            foreach (var itf in interfaces)
            {
                string label = itf.Key.ToLowerInvariant();
                bool isVirtual = false;
                foreach (var v in Virtual)
                    if (label.Contains(v))
                        isVirtual = true;
                foreach (var a in itf.Value)
                    if (PrivateRank(a) >= 0)
                        (isVirtual ? virt : real).Add(a);
            }
            var pick = real.Count > 0 ? real : virt;
            GdSort.Custom(pick, (x, y) => PrivateRank(x) < PrivateRank(y) || (PrivateRank(x) == PrivateRank(y) && string.CompareOrdinal(x, y) < 0));
            return pick;
        }

        /// <summary>The loopback addresses directory.gd:188 accepts heartbeats, logs and bug reports from.</summary>
        public static bool IsLocal(string ip) => ip == "127.0.0.1" || ip == "::1" || ip == "::ffff:127.0.0.1";
    }
}
