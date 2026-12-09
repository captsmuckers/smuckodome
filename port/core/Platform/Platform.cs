using System;

namespace SmuckoDome.Core.Platform
{
    /// <summary>
    /// What engine-free code needs from the outside world. Core never calls File, DateTime.Now, Environment or Debug
    /// directly: it takes these, so dotnet tests pass fakes and Unity passes the real ones (SmuckoDome.Game.Platform).
    /// </summary>
    public interface IClock
    {
        /// <summary><c>Time.get_unix_time_from_system()</c> (seconds, with fraction).</summary>
        double UnixNow();

        /// <summary><c>Time.get_ticks_msec()</c>: milliseconds since the process started.</summary>
        long TicksMsec();

        /// <summary>Local-time offset from UTC in minutes (<c>Time.get_time_zone_from_system().bias</c>,
        /// used by scripts/lobby/casino/chips.gd:35-37 day_id).</summary>
        int TimeZoneBiasMinutes();
    }

    /// <summary>
    /// The <c>user://</c> folder. Paths are relative ("wallets/abc.json"), like Godot's user:// paths without the prefix.
    /// WriteAtomic writes "path.tmp" then swaps it in (scripts/wallet.gd:98-109, scripts/records.gd:108-123).
    /// </summary>
    public interface IFiles
    {
        string? ReadOrNull(string path);
        void WriteAtomic(string path, string text);
        bool Exists(string path);
        void Delete(string path);
        void MakeDir(string path);
        /// <summary>File names (not paths) directly in a folder; empty if the folder is missing.</summary>
        string[] List(string dir);
    }

    /// <summary><c>Net.log_line</c> (scripts/net.gd:588) and <c>print</c> / <c>push_warning</c>.</summary>
    public interface ILog
    {
        void Line(string text);
        void Warn(string text);
    }

    /// <summary>Process facts a few rules read: <c>Net.lab</c> (scripts/net.gd:39), the command line
    /// (<c>OS.get_cmdline_user_args()</c>), <c>Net.dedicated</c>, <c>Net.short_rounds</c>.</summary>
    public interface IRunInfo
    {
        /// <summary>The lab scenario name, "" in real games.</summary>
        string Lab { get; }
        bool Dedicated { get; }
        bool ShortRounds { get; }
        /// <summary>User arguments after "--" (e.g. "--port=7810", "--set=rounds=5").</summary>
        string[] UserArgs { get; }
    }

    /// <summary>SHA-256 / HMAC helpers with Godot's text conventions (lowercase hex). wallet.gd:41-42, 229-230.</summary>
    public interface ICrypto
    {
        /// <summary><c>text.sha256_text()</c>.</summary>
        string Sha256Hex(string text);
        /// <summary><c>Crypto.hmac_digest(SHA256, key, text.to_utf8_buffer()).hex_encode()</c>.</summary>
        string HmacSha256Hex(byte[] key, string text);
        /// <summary><c>Crypto.generate_random_bytes(n)</c>.</summary>
        byte[] RandomBytes(int n);
    }
}
