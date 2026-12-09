// Fakes for the room manager tests: processes, clock/console, files and HTTP, all in memory.
using System;
using System.Collections.Generic;
using System.Text;
using SmuckoDome.Core.RoomManager;

namespace SmuckoDome.Core.Tests.RoomManager
{
    /// <summary>Hands out pids 1000, 1001, ... (like the export's FakeOS) and records starts and kills.</summary>
    public sealed class FakeProcesses : IRoomProcesses
    {
        public int NextPid = 1000;
        public bool FailNext;
        public readonly HashSet<int> Running = new HashSet<int>();
        public readonly List<(int Pid, string Exe, List<string> Args)> Started = new List<(int, string, List<string>)>();
        public readonly List<int> Killed = new List<int>();

        public int Start(string exe, IReadOnlyList<string> args)
        {
            if (FailNext)
            {
                FailNext = false;
                return -1;
            }
            int pid = NextPid++;
            Running.Add(pid);
            Started.Add((pid, exe, new List<string>(args)));
            return pid;
        }

        public bool IsRunning(int pid) => Running.Contains(pid);

        public void Kill(int pid)
        {
            Killed.Add(pid);
            Running.Remove(pid);
        }
    }

    public sealed class FakeHost : IManagerHost
    {
        public double Unix = 1_800_000_000.0;
        public readonly List<string> Printed = new List<string>();
        public readonly List<string> Errors = new List<string>();
        public string TimeOfDay() => "12:00:00";
        public double UnixTime() => Unix;
        public void Print(string line) => Printed.Add(line);
        public void PrintError(string line) => Errors.Add(line);
    }

    /// <summary>In-memory files: text per path, an mtime per path, and every AppendLine recorded.</summary>
    public sealed class FakeFiles : IManagerFiles
    {
        public readonly Dictionary<string, string> Text = new Dictionary<string, string>();
        public readonly Dictionary<string, long> Mtime = new Dictionary<string, long>();
        public readonly Dictionary<string, int> Counts = new Dictionary<string, int>();
        public readonly List<(string Path, string Line)> Appended = new List<(string, string)>();
        public long Now = 1_800_000_000;
        public bool FailRename;

        public bool Exists(string path) => Text.ContainsKey(path);
        public long Length(string path) => Text.TryGetValue(path, out var t) ? Encoding.UTF8.GetByteCount(t) : 0;
        public long ModifiedTime(string path) => Text.ContainsKey(path) && Mtime.TryGetValue(path, out var m) ? m : 0;

        public bool AppendLine(string path, string line)
        {
            Appended.Add((path, line));
            Text[path] = (Text.TryGetValue(path, out var t) ? t : "") + line + "\n";
            Mtime[path] = Now;
            return true;
        }

        public int CountLines(string path) => Counts.TryGetValue(path, out var n) ? n : ReadLines(path).Count;

        public List<string> ReadLines(string path)
        {
            var o = new List<string>();
            if (Text.TryGetValue(path, out var t))
                foreach (var l in t.Split('\n'))
                    if (l.Trim().Length > 0)
                        o.Add(l);
            return o;
        }

        public string? ReadText(string path) => Text.TryGetValue(path, out var t) ? t : null;

        public bool WriteText(string path, string text)
        {
            Text[path] = text;
            Mtime[path] = Now;
            return true;
        }

        public bool Rename(string from, string to)
        {
            if (FailRename || !Text.ContainsKey(from))
                return false;
            Text[to] = Text[from];
            Text.Remove(from);
            Mtime[to] = Now;
            return true;
        }

        public void Delete(string path) => Text.Remove(path);

        public string Sha256(string path)
        {
            if (!Text.TryGetValue(path, out var t))
                return "";
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(t))).Replace("-", "").ToLowerInvariant();
        }
    }

    public sealed class FakeJob : IHttpJob
    {
        public string Url = "";
        public string ToFile = "";
        public bool Done { get; set; }
        public int Result { get; set; }
        public int Code { get; set; }
        public byte[] Body { get; set; } = new byte[0];
        public bool Cancelled;
        public void Cancel() => Cancelled = true;
    }

    /// <summary>Records requests; the test finishes them by hand.</summary>
    public sealed class FakeHttp : IHttpFetch
    {
        public readonly List<FakeJob> Jobs = new List<FakeJob>();
        public readonly List<IReadOnlyList<string>> Headers = new List<IReadOnlyList<string>>();

        public IHttpJob Get(string url, IReadOnlyList<string> headers, double timeoutSec)
        {
            var j = new FakeJob { Url = url };
            Jobs.Add(j);
            Headers.Add(headers);
            return j;
        }

        public IHttpJob Download(string url, IReadOnlyList<string> headers, string toFile)
        {
            var j = new FakeJob { Url = url, ToFile = toFile };
            Jobs.Add(j);
            Headers.Add(headers);
            return j;
        }
    }

    /// <summary>A UDP sender: "ip:port" (IPv6 in brackets), its answers go to a shared list.</summary>
    public sealed class FakePeer : IUdpPeer
    {
        readonly string _id;
        readonly List<(string To, string Json)> _out;

        public FakePeer(string id, List<(string, string)> sent)
        {
            _id = id;
            _out = sent;
            string ip = id.Substring(0, id.LastIndexOf(':'));
            if (ip.StartsWith("[", StringComparison.Ordinal))
                ip = ip.Substring(1);
            if (ip.EndsWith("]", StringComparison.Ordinal))
                ip = ip.Substring(0, ip.Length - 1);
            Ip = ip;
        }

        public string Ip { get; }
        public void Send(string json) => _out.Add((_id, json));
    }
}
