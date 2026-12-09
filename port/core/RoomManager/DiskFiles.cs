using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace SmuckoDome.Core.RoomManager
{
    /// <summary>The real <see cref="IManagerFiles"/> (System.IO). UTF-8 without a BOM, "\n" line ends, as Godot's
    /// FileAccess.store_line writes them.</summary>
    public sealed class DiskFiles : IManagerFiles
    {
        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        public bool Exists(string path) => path != "" && File.Exists(path);

        public long Length(string path)
        {
            try { return new FileInfo(path).Length; }
            catch (Exception) { return 0; }
        }

        public long ModifiedTime(string path)
        {
            try
            {
                if (!File.Exists(path))
                    return 0;
                return new DateTimeOffset(File.GetLastWriteTimeUtc(path)).ToUnixTimeSeconds();
            }
            catch (Exception) { return 0; }
        }

        public bool AppendLine(string path, string line)
        {
            try
            {
                using (var f = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete))
                {
                    var b = Utf8.GetBytes(line + "\n");
                    f.Write(b, 0, b.Length);
                }
                return true;
            }
            catch (Exception) { return false; }
        }

        public int CountLines(string path)
        {
            int n = 0;
            foreach (var l in ReadLines(path))
                n++;
            return n;
        }

        public List<string> ReadLines(string path)
        {
            var o = new List<string>();
            string? t = ReadText(path);
            if (t == null)
                return o;
            foreach (var l in t.Split('\n'))
                if (l.Trim().Length > 0)
                    o.Add(l.TrimEnd('\r'));
            return o;
        }

        public string? ReadText(string path)
        {
            try
            {
                if (!File.Exists(path))
                    return null;
                using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var r = new StreamReader(f, Utf8))
                    return r.ReadToEnd();
            }
            catch (Exception) { return null; }
        }

        public bool WriteText(string path, string text)
        {
            try
            {
                File.WriteAllText(path, text, Utf8);
                return true;
            }
            catch (Exception) { return false; }
        }

        public bool Rename(string from, string to)
        {
            try
            {
                if (File.Exists(to))
                    File.Delete(to);
                File.Move(from, to);
                return true;
            }
            catch (Exception) { return false; }
        }

        public void Delete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); }
            catch (Exception) { }
        }

        public string Sha256(string path)
        {
            try
            {
                using (var f = File.OpenRead(path))
                using (var sha = SHA256.Create())
                {
                    var h = sha.ComputeHash(f);
                    var sb = new StringBuilder(h.Length * 2);
                    foreach (byte b in h)
                        sb.Append(b.ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
                    return sb.ToString();
                }
            }
            catch (Exception) { return ""; }
        }
    }
}
