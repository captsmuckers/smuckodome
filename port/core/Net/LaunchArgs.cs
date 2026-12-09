using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Net
{
    /// <summary>
    /// The command line, as scripts/main.gd reads it (main.gd:2-23 the list, :285-291 _parse_args): every user argument
    /// that starts with "--" becomes a key; "--key=value" keeps the value (split at the first '='), "--flag" is true.
    /// A later repeat wins. Godot's user arguments are the ones after a lone "--" (OS.get_cmdline_user_args); the room
    /// manager starts rooms as <c>exe --headless -- --patch=X --server --port=N --room=NAME --idle-exit=S --dir-port=P
    /// [--pass=X]</c> (directory.gd:290-296), and the Windows scripts run <c>exe --headless -- --patch=... --directory
    /// --port=9960 --rooms=9961-9979 --max-rooms=19 --idle-exit=300 --content=... --http-port=9980 --watch=content.pck
    /// [--content-url=U] [--update-from=R]</c> (server/windows/start-server.bat:33). The Unity player gets the same
    /// arguments: <see cref="UserArgs"/> takes what follows "--" when there is one, else every argument after the
    /// executable (Unity's own flags such as -batchmode start with a single dash and are ignored by Parse).
    /// </summary>
    public sealed class LaunchArgs
    {
        /// <summary>net.gd:19 DEFAULT_PORT.</summary>
        public const int DefaultPort = 9960;

        /// <summary>The parsed options (main.gd:37 opts): value = string, or true for a bare flag.</summary>
        public readonly GdDict<string, object> Opts = new GdDict<string, object>();

        /// <summary>The user arguments of a full command line (argv[0] = the executable).</summary>
        public static List<string> UserArgs(IReadOnlyList<string> argv)
        {
            var o = new List<string>();
            int dd = -1;
            for (int i = 1; i < argv.Count; i++)
                if (argv[i] == "--") { dd = i; break; }
            for (int i = dd >= 0 ? dd + 1 : 1; i < argv.Count; i++)
                o.Add(argv[i]);
            return o;
        }

        /// <summary>main.gd:285-291 _parse_args.</summary>
        public static LaunchArgs Parse(IEnumerable<string> userArgs)
        {
            var a = new LaunchArgs();
            foreach (var s in userArgs)
            {
                if (!s.StartsWith("--", StringComparison.Ordinal))
                    continue;
                string rest = s.Substring(2);
                int eq = rest.IndexOf('=');
                if (eq >= 0)
                    a.Opts[rest.Substring(0, eq)] = rest.Substring(eq + 1);
                else
                    a.Opts[rest] = true;
            }
            return a;
        }

        public bool Has(string key) => Opts.Has(key);

        /// <summary><c>str(opts.get(key, fallback))</c> (a bare flag reads "true" as GDScript's str(true)).</summary>
        public string Str(string key, string fallback = "")
        {
            if (!Opts.TryGetValue(key, out var v))
                return fallback;
            return v is string s ? s : "true";
        }

        /// <summary><c>int(opts.get(key, fallback))</c>: Godot String.to_int reads the leading integer and ignores the rest
        /// ("12abc" = 12, "abc" = 0); a bare flag (true) is 1.</summary>
        public long Int(string key, long fallback)
        {
            if (!Opts.TryGetValue(key, out var v))
                return fallback;
            if (v is bool b)
                return b ? 1 : 0;
            return ToInt((string)v);
        }

        /// <summary><c>float(opts.get(key, fallback))</c>.</summary>
        public double Float(string key, double fallback)
        {
            if (!Opts.TryGetValue(key, out var v))
                return fallback;
            if (v is bool b)
                return b ? 1.0 : 0.0;
            var f = FakeLagSpecFloat((string)v);
            return f;
        }

        /// <summary>The leading integer of the text (optional sign, then digits; anything else stops it; none = 0).
        /// Godot's String.to_int is looser (it skips other characters); launch arguments are plain numbers.</summary>
        static long ToInt(string s)
        {
            int i = 0;
            bool neg = false;
            if (i < s.Length && (s[i] == '-' || s[i] == '+')) { neg = s[i] == '-'; i++; }
            long n = 0;
            while (i < s.Length && s[i] >= '0' && s[i] <= '9')
            {
                n = n * 10 + (s[i] - '0');
                i++;
            }
            return neg ? -n : n;
        }

        static double FakeLagSpecFloat(string s)
        {
            double r;
            return double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out r) ? r : 0.0;
        }

        // ---- the options the Godot build's server scripts and labs depend on (main.gd:57-66, 193-206)

        /// <summary>--port (main.gd:62).</summary>
        public int Port => (int)Int("port", DefaultPort);
        /// <summary>--server: dedicated room server (main.gd:193-206).</summary>
        public bool Server => Has("server");
        public bool Host => Has("host");
        public bool Join => Has("join");
        public string JoinAddress => Str("join");
        /// <summary>--room / --pass / --idle-exit / --dir-port (main.gd:199-202; directory.gd:293-295).</summary>
        public string Room => Str("room");
        public string Pass => Str("pass");
        public double IdleExit => Float("idle-exit", 0);
        public int DirPort => (int)Int("dir-port", 0);
        /// <summary>--mode (main.gd:56), default "lobby".</summary>
        public string StartMode => Str("mode", "lobby");
        public string Lab => Str("lab");
        public bool Short => Has("short");
        public bool Debug => Has("debug");
        public string Name => Str("name", "Player");
        /// <summary>--fake-lag=MS,JITTER,LOSS (main.gd:61-62).</summary>
        public string FakeLag => Str("fake-lag");
        /// <summary>--patch / --no-patch (boot.gd:5-7): accepted and ignored by the Unity build (no content packs).</summary>
        public bool PatchArg => Has("patch") || Has("no-patch");
    }
}
