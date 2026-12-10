using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Net
{
    /// <summary>
    /// The pure rules of the Server screen's room list (scripts/ui/menu.gd:620-806): reading "host[:port]" from the
    /// Server box, a lobby card's text and JOIN state, and the checks before joining or creating. The screen itself is
    /// SmuckoDome.Game.UI.ServerScreen.
    /// </summary>
    public static class ServerList
    {
        /// <summary>menu.gd:15: the list refreshes itself every 5 s while the address box is filled.</summary>
        public const double Refresh = 5.0;

        /// <summary>menu.gd:620-626 _host_text: "host" from "host" / "host:port" / "[v6]:port" (a bare IPv6 stays whole).</summary>
        public static string HostText(string box)
        {
            string a = GdStrings.StripEdges(box);
            if (a.StartsWith("["))
            {
                int close = a.IndexOf(']');
                return close > 0 ? a.Substring(1, close - 1) : a.Substring(1);
            }
            if (Count(a, ':') == 1)
                return a.Substring(0, a.IndexOf(':'));
            return a;
        }

        /// <summary>menu.gd:629-634 _port_num: the port after the host, else 9960.</summary>
        public static int PortNum(string box)
        {
            string a = GdStrings.StripEdges(box);
            string tail = a.StartsWith("[") ? a.Substring(a.LastIndexOf(']') + 1) : (Count(a, ':') == 1 ? a : "");
            int c = tail.IndexOf(':');
            if (c >= 0)
            {
                string p = tail.Substring(c + 1);
                int c2 = p.IndexOf(':');
                if (c2 >= 0)
                    p = p.Substring(0, c2);
                if (IsValidInt(p))
                    return (int)GdVar.Int(p);
            }
            return LaunchArgs.DefaultPort;
        }

        static int Count(string s, char c)
        {
            int n = 0;
            foreach (char ch in s)
                if (ch == c)
                    n++;
            return n;
        }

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

        /// <summary>menu.gd:694-695: the lobby runs another version than this game (neither is "dev").</summary>
        public static bool Old(RoomInfo r, string mine) => r.Version != "" && r.Version != mine && mine != "dev" && r.Version != "dev";

        public static bool IsFull(RoomInfo r) => r.Players >= r.Max;

        /// <summary>menu.gd:743-749 the card's second line: "2/12 players  ·  playing Sprinkler Jump".</summary>
        public static string SubLine(RoomInfo r, string mine)
        {
            string what = GdStrings.Capitalize(r.Mode);
            if (what == "Lobby" || what == "The Yard")
                what = "hanging out in the yard";
            else if (what != "")
                what = "playing " + what;
            return GdFormat.F("%d/%d players  ·  %s", (long)r.Players, (long)r.Max, Old(r, mine) ? "older version, finishing up" : what);
        }

        /// <summary>menu.gd:753-757 the button: "FULL" or "JOIN"; enabled unless full or an older version.</summary>
        public static string JoinLabel(RoomInfo r) => IsFull(r) ? "FULL" : "JOIN";

        public static bool CanJoin(RoomInfo r, string mine) => !IsFull(r) && !Old(r, mine);

        /// <summary>menu.gd:765-768: a locked lobby needs the password typed first; "" = go ahead.</summary>
        public static string JoinRefusal(RoomInfo r, string pass) =>
            r.Locked && pass == "" ? GdFormat.F("'%s' is locked. Type its password in the Password box, then Join.", r.Name) : "";

        /// <summary>menu.gd:786-788: the new lobby's name ("Ann's server" when the box is empty).</summary>
        public static string NewRoomName(string box, string playerName)
        {
            string rn = GdStrings.StripEdges(box);
            return rn != "" ? rn : GdFormat.F("%s's server", GdStrings.StripEdges(playerName));
        }

        /// <summary>menu.gd:668-671: the heading and the empty-list line.</summary>
        public static string Heading(int n) => n == 0 ? "SERVERS" : GdFormat.F("SERVERS (%d)", (long)n);

        public const string Empty = "No servers yet. Start one below!";
    }
}
