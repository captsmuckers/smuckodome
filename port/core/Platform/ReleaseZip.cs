using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace SmuckoDome.Core.Platform
{
    /// <summary>
    /// The release zips (port/roommanager/README.md "Updates"; P4-S-RM-05), made by Editor/BuildScripts after a player
    /// build: the dedicated server as SmuckoDomeServer-&lt;os&gt;-x64.zip (the build at the top of the zip; the room manager's
    /// --content and its auto-update install it) and the client as SmuckoDome-&lt;os&gt;-x64.zip (inside one folder
    /// "SmuckoDome"; the client's updater installs it). Both carry version.txt beside the executable: the version the
    /// manager reports and clients compare. A build-time tool, so it uses System.IO directly (game code goes through
    /// IFiles). Unity's "do not ship" folders are left out.
    /// </summary>
    public static class ReleaseZip
    {
        public const string ServerExeLinux = "SmuckoDomeServer.x86_64";
        public const string ServerExeWindows = "SmuckoDomeServer.exe";
        public const string ClientExeLinux = "SmuckoDome.x86_64";
        public const string ClientExeWindows = "SmuckoDome.exe";
        public const string ClientFolder = "SmuckoDome";

        public static string ServerAsset(bool windows) => windows ? "SmuckoDomeServer-windows-x64.zip" : "SmuckoDomeServer-linux-x64.zip";

        public static string ClientAsset(bool windows) => UpdateCheck.ClientAsset(windows);

        /// <summary>Unity build output that must not be shipped (debug symbols for Burst / IL2CPP backups).</summary>
        public static bool Skip(string relPath)
        {
            foreach (var part in relPath.Replace('\\', '/').Split('/'))
                if (part.EndsWith("_DoNotShip", StringComparison.Ordinal) || part.EndsWith("_ButDontShipItWithYourGame", StringComparison.Ordinal))
                    return true;
            return false;
        }

        /// <summary>Writes <paramref name="buildDir"/>/version.txt, then zips the folder to <paramref name="zipPath"/>
        /// (replacing it), under <paramref name="topFolder"/> ("" = at the root). Unix entries keep the executable bit
        /// for <paramref name="exe"/>. Returns the number of files zipped.</summary>
        public static int Pack(string buildDir, string zipPath, string version, string exe, string topFolder = "")
        {
            if (!Directory.Exists(buildDir))
                throw new DirectoryNotFoundException(buildDir);
            if (!File.Exists(Path.Combine(buildDir, exe)))
                throw new FileNotFoundException("no " + exe + " in the build", Path.Combine(buildDir, exe));
            File.WriteAllText(Path.Combine(buildDir, "version.txt"), version + "\n");
            string? parent = Path.GetDirectoryName(Path.GetFullPath(zipPath));
            if (parent != null)
                Directory.CreateDirectory(parent);
            string tmp = zipPath + ".part";
            if (File.Exists(tmp))
                File.Delete(tmp);
            var files = new List<string>(Directory.GetFiles(buildDir, "*", SearchOption.AllDirectories));
            files.Sort(StringComparer.Ordinal);
            int n = 0;
            string root = Path.GetFullPath(buildDir).TrimEnd('/', '\\');
            using (var fs = File.Create(tmp))
            using (var z = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                foreach (var f in files)
                {
                    string rel = Path.GetFullPath(f).Substring(root.Length + 1).Replace('\\', '/');
                    if (Skip(rel))
                        continue;
                    string name = topFolder == "" ? rel : topFolder + "/" + rel;
                    var e = z.CreateEntry(name, CompressionLevel.Optimal);
                    // rwxr-xr-x for executables (the game, Unity's .so crash handler), rw-r--r-- otherwise (S_IFREG)
                    bool x = rel == exe || rel.EndsWith(".so", StringComparison.Ordinal) || rel.EndsWith(".x86_64", StringComparison.Ordinal);
                    e.ExternalAttributes = (int)((0x8000u | (x ? 0x1EDu : 0x1A4u)) << 16);
                    using (var src = File.OpenRead(f))
                    using (var dst = e.Open())
                        src.CopyTo(dst);
                    n++;
                }
            }
            MarkUnix(tmp);
            if (File.Exists(zipPath))
                File.Delete(zipPath);
            File.Move(tmp, zipPath);
            return n;
        }

        /// <summary>Every central directory entry says "made by Unix" (host byte 3). Mono's ZipArchive (the Unity
        /// editor's runtime) writes FAT there, and unzip / .NET's extraction then ignore ExternalAttributes: the
        /// executable bit was lost (found by tools/unity_rooms.sh). .NET Core on Unix already writes 3.</summary>
        public static void MarkUnix(string zipPath)
        {
            byte[] b = File.ReadAllBytes(zipPath);
            int eocd = -1;
            for (int i = b.Length - 22; i >= Math.Max(0, b.Length - 22 - 65535); i--)
                if (b[i] == 0x50 && b[i + 1] == 0x4b && b[i + 2] == 0x05 && b[i + 3] == 0x06)
                {
                    eocd = i;
                    break;
                }
            if (eocd < 0)
                throw new InvalidDataException("no end of central directory in " + zipPath);
            int count = b[eocd + 10] | (b[eocd + 11] << 8);
            int p = (int)(b[eocd + 16] | (b[eocd + 17] << 8) | (b[eocd + 18] << 16) | ((uint)b[eocd + 19] << 24));
            for (int e = 0; e < count; e++)
            {
                if (p + 46 > b.Length || b[p] != 0x50 || b[p + 1] != 0x4b || b[p + 2] != 0x01 || b[p + 3] != 0x02)
                    throw new InvalidDataException("bad central directory entry " + e + " in " + zipPath);
                b[p + 5] = 3;   // version made by: host = Unix
                int nl = b[p + 28] | (b[p + 29] << 8), xl = b[p + 30] | (b[p + 31] << 8), cl = b[p + 32] | (b[p + 33] << 8);
                p += 46 + nl + xl + cl;
            }
            File.WriteAllBytes(zipPath, b);
        }
    }
}
