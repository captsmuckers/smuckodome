using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using SmuckoDome.Core.Platform;

namespace SmuckoDome.Game.Platform
{
    /// <summary>
    /// Core's platform interfaces for Unity (YARD-17b: the wallets were the first Core code to need them on a peer).
    /// - Files: Godot's user:// folder, a root directory (the game: Application.persistentDataPath; tests: a temp
    ///   folder), with Core's relative paths under it; WriteAtomic writes "path.tmp" then swaps it in.
    /// - Run info from the command line (--lab=, --dedicated, --short-rounds; the user args are every "--" argument).
    /// - Crypto: SHA-256 and HMAC-SHA-256 as lowercase hex (Godot's sha256_text / hex_encode), the OS random source.
    /// - Clock: Unix time, a process stopwatch, the local UTC offset in minutes.
    /// No key or token is in the repo: the server's wallet secret and a player's token are made on first use, in the
    /// root folder.
    /// </summary>
    public sealed class UnityPlatform : IClock, IFiles, ILog, IRunInfo, ICrypto
    {
        public readonly string Root;
        readonly string[] _args;
        static readonly Stopwatch _sw = Stopwatch.StartNew();

        public UnityPlatform(string root, string[]? userArgs = null)
        {
            Root = root;
            Directory.CreateDirectory(root);
            if (userArgs == null)
            {
                var a = new List<string>();
                foreach (var s in Environment.GetCommandLineArgs())
                    if (s.StartsWith("--", StringComparison.Ordinal))
                        a.Add(s);
                userArgs = a.ToArray();
            }
            _args = userArgs;
        }

        /// <summary>The game's: Unity's persistent data folder.</summary>
        public static UnityPlatform Default() => new UnityPlatform(UnityEngine.Application.persistentDataPath);

        string P(string path) => Path.Combine(Root, path.Replace('/', Path.DirectorySeparatorChar));

        // ---- IClock
        public double UnixNow() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
        public long TicksMsec() => _sw.ElapsedMilliseconds;
        public int TimeZoneBiasMinutes() => (int)Math.Round(TimeZoneInfo.Local.GetUtcOffset(DateTime.Now).TotalMinutes);

        // ---- IFiles
        public string? ReadOrNull(string path)
        {
            try { return File.Exists(P(path)) ? File.ReadAllText(P(path), Encoding.UTF8) : null; }
            catch (IOException) { return null; }
        }

        public void WriteAtomic(string path, string text)
        {
            string p = P(path);
            Directory.CreateDirectory(Path.GetDirectoryName(p)!);
            // (a temp name of this process's own: two games on one machine share the folder, e.g. several clients
            // keeping the same server's backup at once; with one shared ".tmp" one process moved the other's away)
            string tmp = p + "." + Process.GetCurrentProcess().Id + ".tmp";
            File.WriteAllText(tmp, text, new UTF8Encoding(false));
            for (int k = 0; ; k++)
            {
                try
                {
                    if (File.Exists(p))
                        File.Delete(p);
                    File.Move(tmp, p);
                    return;
                }
                catch (IOException) when (k < 3)
                {
                    // another process swapped its copy in between: try again
                }
            }
        }

        public bool Exists(string path) => File.Exists(P(path)) || Directory.Exists(P(path));
        public void Delete(string path) { if (File.Exists(P(path))) File.Delete(P(path)); }
        public void MakeDir(string path) => Directory.CreateDirectory(P(path));

        public string[] List(string dir)
        {
            if (!Directory.Exists(P(dir)))
                return Array.Empty<string>();
            var o = new List<string>();
            foreach (var f in Directory.GetFiles(P(dir)))
                o.Add(Path.GetFileName(f));
            o.Sort(StringComparer.Ordinal);
            return o.ToArray();
        }

        // ---- ILog
        public void Line(string text) => UnityEngine.Debug.Log(text);
        public void Warn(string text) => UnityEngine.Debug.LogWarning(text);

        // ---- IRunInfo
        string Arg(string name)
        {
            foreach (var a in _args)
                if (a.StartsWith(name + "=", StringComparison.Ordinal))
                    return a.Substring(name.Length + 1);
            return "";
        }

        public string Lab => Arg("--lab");
        public bool Dedicated => Array.IndexOf(_args, "--dedicated") >= 0;
        public bool ShortRounds => Array.IndexOf(_args, "--short-rounds") >= 0;
        public string[] UserArgs => _args;

        // ---- ICrypto
        static string Hex(byte[] b)
        {
            var sb = new StringBuilder(b.Length * 2);
            foreach (var x in b) sb.Append(x.ToString("x2"));
            return sb.ToString();
        }

        public string Sha256Hex(string text)
        {
            using var h = SHA256.Create();
            return Hex(h.ComputeHash(Encoding.UTF8.GetBytes(text)));
        }

        public string HmacSha256Hex(byte[] key, string text)
        {
            using var h = new HMACSHA256(key);
            return Hex(h.ComputeHash(Encoding.UTF8.GetBytes(text)));
        }

        public byte[] RandomBytes(int n)
        {
            var b = new byte[n];
            using var r = RandomNumberGenerator.Create();
            r.GetBytes(b);
            return b;
        }
    }
}
