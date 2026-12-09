using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Casino
{
    /// <summary>
    /// scripts/lobby/casino/store.gd: the casino's lasting state, per server process (it outlives the Casino node,
    /// which the server frees a while after the last player leaves, and the yard being rebuilt). Static, as in GDScript.
    /// Chips never live here (they are in the server wallets).
    /// </summary>
    public static class Store
    {
        /// <summary>store.gd:18 banned: pid -&gt; seconds before the cellar doors open again for them (86'd by Uncle Rick).</summary>
        public static GdDict<int, double> Banned = new GdDict<int, double>();
        /// <summary>store.gd:19 keys: pid -&gt; wallet key, kept after they've gone (chips owed to a leaver).</summary>
        public static GdDict<int, string> Keys = new GdDict<int, string>();
        /// <summary>store.gd:20 hot: the High Rollers board's latest callout.</summary>
        public static string Hot = "";
        /// <summary>store.gd:21 hot_until: until when (unix time).</summary>
        public static double HotUntil = 0.0;
        /// <summary>store.gd:22 derby: the Snail Derby's tally (races run, wins per snail) and the next race number.
        /// Free-form in GDScript; the derby port gives it a type.</summary>
        public static GdDict<string, object?> Derby = new GdDict<string, object?>();
        /// <summary>store.gd:23 night: the night's High Rollers rows.</summary>
        public static GdDict<string, object?> Night = new GdDict<string, object?>();
        /// <summary>store.gd:24 jackpot: the slots' progressive pot; -1 = never built yet (the seed).</summary>
        public static long Jackpot = -1;
        /// <summary>store.gd:25 builds: (labs) how many times the server built SMUCKO'S in this process.</summary>
        public static int Builds = 0;
        /// <summary>store.gd:26 teardowns: (labs) and freed it.</summary>
        public static int Teardowns = 0;
    }
}
