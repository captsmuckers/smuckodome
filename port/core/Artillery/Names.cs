using System.Collections.Generic;
using System.Text;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Artillery
{
    /// <summary>A squad's names (names.gd:4 shape {"name": String, "units": [String, ...]}).</summary>
    public sealed class SquadNames
    {
        public string Name = "";
        public List<string> Units = new List<string>();
    }

    /// <summary>games/artillery/names.gd: squad and unit names, defaults seeded by the player's name.</summary>
    public static class Names
    {
        public const int SquadMax = 24;   // names.gd:11
        public const int UnitMax = 12;    // names.gd:12
        /// <summary>names.gd:13 SQUAD_FMT.</summary>
        public static readonly string[] SquadFmt = { "Team %s", "%s's Squad", "%s Company", "The %s Irregulars" };
        /// <summary>names.gd:14-16 UNIT_NAMES.</summary>
        public static readonly string[] UnitNames = { "Dutch", "Padre", "Doc", "Sarge", "Ace", "Moose", "Tiny", "Buzz", "Lefty", "Hawk", "Duke",
            "Rookie", "Jinx", "Bones", "Spud", "Gator", "Mitts", "Boomer", "Sparks", "Chief", "Nails", "Ziggy", "Wiggs",
            "Smitty", "Red", "Patch", "Lucky", "Biscuit", "Scooter", "Major" };
        /// <summary>names.gd:17 BOT_SQUADS.</summary>
        public static readonly string[] BotSquads = { "Hired Guns", "Spare Parts", "Last Minute", "Plan B", "Overtime", "The Temps" };

        /// <summary>names.gd:21-34 defaults: stable for the same player name.</summary>
        public static SquadNames Defaults(string pname, int units, bool bot = false, int k = 0)
        {
            long h = System.Math.Abs(H(pname));
            string squad = bot ? BotSquads[(h + k) % BotSquads.Length] : GdFormat.F(SquadFmt[h % SquadFmt.Length], pname);
            var used = new HashSet<string>();
            var output = new List<string>();
            int i = 0;
            while (output.Count < units && i < 200)
            {
                string n = UnitNames[(h / 7 + i * 7 + k * 3) % UnitNames.Length];
                i += 1;
                if (used.Contains(n))
                    continue;
                used.Add(n);
                output.Add(n);
            }
            return new SquadNames { Name = Clean(squad, SquadMax), Units = output };
        }

        /// <summary>names.gd:38-50 squad_for: the player's saved names (player["squad"], loose network data) over the defaults.</summary>
        public static SquadNames SquadFor(GdDict<string, object?> player, string pname, int units, bool bot, int k)
        {
            var d = Defaults(pname, units, bot, k);
            object? saved = player.Get("squad", null);
            if (saved is GdDict<string, object?> sd)
            {
                string sn = Clean(GdFormat.Str(sd.Get("name", "")), SquadMax);
                if (sn != "")
                    d.Name = sn;
                var su = sd.Get("units", null) as List<object?> ?? new List<object?>();
                for (int i = 0; i < System.Math.Min(su.Count, units); i++)
                {
                    string un = Clean(GdFormat.Str(su[i]), UnitMax);
                    if (un != "")
                        d.Units[i] = un;
                }
            }
            return d;
        }

        /// <summary>names.gd:54-60 clean: printable characters only (code points 32..0x1FFF except 127), spaces trimmed, cut to limit.</summary>
        public static string Clean(string s, int limit)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                int c = char.IsSurrogatePair(s, i) ? char.ConvertToUtf32(s, i) : s[i];
                if (c > 0xFFFF)
                    i++;
                if (c >= 32 && c != 127 && c < 0x2000)
                    sb.Append((char)c);
            }
            string o = GdStrings.StripEdges(sb.ToString());
            if (o.Length > limit)
                o = o.Substring(0, limit);
            return GdStrings.StripEdges(o);
        }

        /// <summary>names.gd:63-67 _h: over code points (unicode_at).</summary>
        public static long H(string s)
        {
            long h = 7;
            for (int i = 0; i < s.Length; i++)
            {
                int c = char.IsSurrogatePair(s, i) ? char.ConvertToUtf32(s, i) : s[i];
                if (c > 0xFFFF)
                    i++;
                h = (h * 31 + c) & 0x7FFFFFFF;
            }
            return h;
        }
    }
}
