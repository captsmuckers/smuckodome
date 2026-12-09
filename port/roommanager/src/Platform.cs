using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using SmuckoDome.Core.RoomManager;

namespace SmuckoDome.RoomManagerApp
{
    /// <summary>Room processes with System.Diagnostics.Process. Only processes started here are tracked, so only those
    /// can be killed (adopted rooms have pid -1 in the manager).</summary>
    sealed class SystemProcesses : IRoomProcesses
    {
        readonly Dictionary<int, Process> _mine = new Dictionary<int, Process>();

        public int Start(string exe, IReadOnlyList<string> args)
        {
            try
            {
                if (!File.Exists(exe))
                    return -1;
                var psi = new ProcessStartInfo(exe)
                {
                    UseShellExecute = false,
                    // Windows: no console for the room (Godot's OS.create_process did the same), so Ctrl+C in the manager's
                    // window doesn't reach the rooms and no window pops up.
                    CreateNoWindow = true,
                    WorkingDirectory = Path.GetDirectoryName(exe) ?? ".",
                };
                foreach (var a in args)
                    psi.ArgumentList.Add(a);
                var p = Process.Start(psi);
                if (p == null)
                    return -1;
                _mine[p.Id] = p;
                return p.Id;
            }
            catch (Exception e) when (e is System.ComponentModel.Win32Exception || e is IOException || e is InvalidOperationException)
            {
                Console.Error.WriteLine("ERROR: can't start " + exe + ": " + e.Message);
                return -1;
            }
        }

        public bool IsRunning(int pid)
        {
            if (!_mine.TryGetValue(pid, out var p))
                return false;
            try
            {
                if (!p.HasExited)
                    return true;
            }
            catch (InvalidOperationException) { }
            p.Dispose();
            _mine.Remove(pid);
            return false;
        }

        public void Kill(int pid)
        {
            if (!_mine.TryGetValue(pid, out var p))
                return;   // never a process this manager didn't start
            try { p.Kill(); }
            catch (Exception e) when (e is InvalidOperationException || e is System.ComponentModel.Win32Exception) { }
        }
    }

    sealed class ConsoleHost : IManagerHost
    {
        public string TimeOfDay() => DateTime.Now.ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);
        public double UnixTime() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
        public void Print(string line) => Console.WriteLine(line);
        public void PrintError(string line) => Console.Error.WriteLine(line);
    }

    /// <summary>One request on the thread pool; the manager polls <see cref="Done"/> from its tick.</summary>
    sealed class HttpJob : IHttpJob
    {
        volatile bool _done;
        public readonly CancellationTokenSource Cts = new CancellationTokenSource();
        public bool Done => _done;
        public int Result { get; private set; }
        public int Code { get; private set; }
        public byte[] Body { get; private set; } = new byte[0];
        public void Cancel() => Cts.Cancel();

        public void Finish(int result, int code, byte[]? body)
        {
            Result = result;
            Code = code;
            Body = body ?? new byte[0];
            _done = true;
        }
    }

    /// <summary>HttpClient behind <see cref="IHttpFetch"/>. Result numbers follow Godot's HTTPRequest.Result
    /// (0 success, 4 connection error, 11 can't write the file, 13 timeout).</summary>
    sealed class HttpFetcher : IHttpFetch
    {
        static readonly HttpClient Client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = true, MaxAutomaticRedirections = 8 })
        {
            Timeout = Timeout.InfiniteTimeSpan,
        };

        static HttpRequestMessage Request(string url, IReadOnlyList<string> headers)
        {
            var r = new HttpRequestMessage(HttpMethod.Get, url);
            foreach (var h in headers)
            {
                int c = h.IndexOf(':');
                if (c > 0)
                    r.Headers.TryAddWithoutValidation(h.Substring(0, c).Trim(), h.Substring(c + 1).Trim());
            }
            return r;
        }

        public IHttpJob Get(string url, IReadOnlyList<string> headers, double timeoutSec)
        {
            var job = new HttpJob();
            if (timeoutSec > 0)
                job.Cts.CancelAfter(TimeSpan.FromSeconds(timeoutSec));
            Task.Run(async () =>
            {
                try
                {
                    using (var resp = await Client.SendAsync(Request(url, headers), job.Cts.Token).ConfigureAwait(false))
                    {
                        var body = await resp.Content.ReadAsByteArrayAsync(job.Cts.Token).ConfigureAwait(false);
                        job.Finish(0, (int)resp.StatusCode, body);
                    }
                }
                catch (OperationCanceledException) { job.Finish(13, 0, null); }
                catch (HttpRequestException) { job.Finish(4, 0, null); }
                catch (IOException) { job.Finish(4, 0, null); }
            });
            return job;
        }

        public IHttpJob Download(string url, IReadOnlyList<string> headers, string toFile)
        {
            var job = new HttpJob();
            Task.Run(async () =>
            {
                try
                {
                    using (var resp = await Client.SendAsync(Request(url, headers), HttpCompletionOption.ResponseHeadersRead, job.Cts.Token).ConfigureAwait(false))
                    {
                        if (!resp.IsSuccessStatusCode)
                        {
                            job.Finish(0, (int)resp.StatusCode, null);
                            return;
                        }
                        try
                        {
                            using (var src = await resp.Content.ReadAsStreamAsync(job.Cts.Token).ConfigureAwait(false))
                            using (var dst = new FileStream(toFile, FileMode.Create, FileAccess.Write, FileShare.None))
                                await src.CopyToAsync(dst, 1 << 16, job.Cts.Token).ConfigureAwait(false);
                        }
                        catch (UnauthorizedAccessException) { job.Finish(11, 0, null); return; }
                        job.Finish(0, (int)resp.StatusCode, null);
                    }
                }
                catch (OperationCanceledException) { job.Finish(13, 0, null); }
                catch (HttpRequestException) { job.Finish(4, 0, null); }
                catch (IOException) { job.Finish(11, 0, null); }
            });
            return job;
        }
    }

    static class OsTools
    {
        public static bool Windows => RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

        /// <summary>os_tools.gd:260-274 lan_addresses, from .NET's adapter list.</summary>
        public static List<string> LanAddresses()
        {
            var itfs = new List<KeyValuePair<string, List<string>>>();
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    var addrs = new List<string>();
                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                        if (ua.Address.AddressFamily == AddressFamily.InterNetwork)
                            addrs.Add(ua.Address.ToString());
                    itfs.Add(new KeyValuePair<string, List<string>>(ni.Description + " " + ni.Name, addrs));
                }
            }
            catch (NetworkInformationException) { }
            return RoomText.LanAddresses(itfs);
        }

        /// <summary>Linux: is any process running from (executable or working folder) somewhere under <paramref name="dir"/>?
        /// Windows answers false here: there the folder can't be renamed while a room runs from it (BuildInstaller.Cleanup).</summary>
        public static bool DirInUse(string dir)
        {
            if (Windows || !Directory.Exists("/proc"))
                return false;
            string full = Path.GetFullPath(dir).TrimEnd('/') + "/";
            foreach (var p in Directory.GetDirectories("/proc"))
            {
                string name = Path.GetFileName(p);
                if (name.Length == 0 || !char.IsDigit(name[0]))
                    continue;
                foreach (var link in new[] { "exe", "cwd" })
                {
                    try
                    {
                        string? target = new FileInfo(Path.Combine(p, link)).LinkTarget;
                        if (target != null && (target + "/").StartsWith(full, StringComparison.Ordinal))
                            return true;
                    }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
                }
            }
            return false;
        }

        public static void MakeExecutable(string path)
        {
            if (OperatingSystem.IsWindows())
                return;
            try
            {
                File.SetUnixFileMode(path, File.GetUnixFileMode(path) | UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
        }
    }
}
