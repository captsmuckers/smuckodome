using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Platform
{
    /// <summary>Release version order (directory.gd:341-361 _ver_key / is_newer), shared by the room manager
    /// (Core/RoomManager/RoomText delegates here) and the game's own update check (<see cref="UpdateCheck"/>).</summary>
    public static class Versions
    {
        static bool IsValidInt(string s)
        {
            int i = 0;
            if (i < s.Length && (s[i] == '+' || s[i] == '-'))
                i++;
            if (i >= s.Length)
                return false;
            for (; i < s.Length; i++)
                if (s[i] < '0' || s[i] > '9')
                    return false;
            return true;
        }

        /// <summary>directory.gd:341-352 _ver_key: "1.2.3" &gt; "1.2.3-dev.abc" &gt; "1.2.2"; anything else ("dev", the old
        /// date-style versions) is [0, 0, 0, 0].</summary>
        public static long[] Key(string v)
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
            var ka = Key(a);
            var kb = Key(b);
            for (int i = 0; i < 4; i++)
                if (ka[i] != kb[i])
                    return ka[i] > kb[i];
            return false;
        }
    }
}
