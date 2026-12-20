using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;

namespace SmuckoDome.Core.Bartender
{
    public sealed record ProcResult(int ExitCode, string Stdout, string Stderr);

    /// <summary>Runs a short command to completion (probes, Rhubarb, qwen-codec). Tests pass a fake.</summary>
    public interface IProcessRunner
    {
        /// <summary>Exit code -1 with Stderr set when the program is missing; -2 on timeout (the process is killed). When
        /// <paramref name="ct"/> fires the process is killed and OperationCanceledException is thrown (2026-12-20 PC take 5: a
        /// quit during the pre-render's lip sync hung the client until it was killed).</summary>
        ProcResult Run(string exe, IReadOnlyList<string> args, int timeoutMs, CancellationToken ct = default);
    }

    /// <summary>A long-running sidecar process this game started.</summary>
    public interface IRunningProcess
    {
        string Name { get; }
        bool HasExited { get; }
        void Stop();
    }

    /// <summary>Starts sidecar processes. Tests pass a fake.</summary>
    public interface IProcessHost
    {
        IRunningProcess Start(ProcSpec spec);
    }

    /// <summary>The real runner (System.Diagnostics.Process; works in Unity Mono players on Windows and Linux).</summary>
    public sealed class SystemProcessRunner : IProcessRunner
    {
        public ProcResult Run(string exe, IReadOnlyList<string> args, int timeoutMs, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            var psi = new ProcessStartInfo(exe, SystemProcessHost.JoinArgs(args))
            {
                UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true,
            };
            Process p;
            try
            {
                p = Process.Start(psi) ?? throw new InvalidOperationException("no process");
            }
            catch (Exception e)
            {
                return new ProcResult(-1, "", e.Message);
            }
            using (p)
            {
                var so = p.StandardOutput.ReadToEndAsync();
                var se = p.StandardError.ReadToEndAsync();
                var sw = Stopwatch.StartNew();
                // (waits in short slices so a cancel is seen within 50 ms; the process is killed on a cancel or a timeout)
                while (!p.WaitForExit(50))
                {
                    if (ct.IsCancellationRequested)
                    {
                        Kill(p);
                        ct.ThrowIfCancellationRequested();
                    }
                    if (sw.ElapsedMilliseconds >= timeoutMs)
                    {
                        Kill(p);
                        return new ProcResult(-2, "", "timeout after " + timeoutMs + " ms");
                    }
                }
                p.WaitForExit();
                return new ProcResult(p.ExitCode, so.Result, se.Result);
            }
        }

        static void Kill(Process p)
        {
            try { if (!p.HasExited) { p.Kill(); p.WaitForExit(2000); } } catch (Exception) { }
        }
    }

    /// <summary>Starts sidecar servers with their output appended to &lt;logDir&gt;/&lt;name&gt;.log. Stop() kills only the
    /// process it started.</summary>
    public sealed class SystemProcessHost : IProcessHost
    {
        readonly string _logDir;

        public SystemProcessHost(string logDir)
        {
            _logDir = logDir;
            Directory.CreateDirectory(logDir);
        }

        /// <summary>Windows-style quoting that both .NET on Windows and Mono on Linux split back correctly.</summary>
        public static string JoinArgs(IReadOnlyList<string> args)
        {
            var sb = new StringBuilder();
            foreach (var a in args)
            {
                if (sb.Length > 0) sb.Append(' ');
                if (a.Length > 0 && a.IndexOfAny(new[] { ' ', '\t', '"' }) < 0) { sb.Append(a); continue; }
                sb.Append('"');
                int bs = 0;
                foreach (char c in a)
                {
                    if (c == '\\') { bs++; continue; }
                    if (c == '"') { sb.Append('\\', bs * 2 + 1); bs = 0; sb.Append('"'); continue; }
                    sb.Append('\\', bs); bs = 0; sb.Append(c);
                }
                sb.Append('\\', bs * 2);
                sb.Append('"');
            }
            return sb.ToString();
        }

        sealed class Running : IRunningProcess
        {
            readonly Process _p;
            readonly StreamWriter _log;
            public string Name { get; }
            public Running(string name, Process p, StreamWriter log) { Name = name; _p = p; _log = log; }
            public bool HasExited { get { try { return _p.HasExited; } catch (Exception) { return true; } } }
            public void Stop()
            {
                try { if (!_p.HasExited) { _p.Kill(); _p.WaitForExit(5000); } } catch (Exception) { }
                try { _p.Dispose(); } catch (Exception) { }
                lock (_log) { try { _log.Dispose(); } catch (Exception) { } }
            }
        }

        public IRunningProcess Start(ProcSpec spec)
        {
            var psi = new ProcessStartInfo(spec.Exe, JoinArgs(spec.Args))
            {
                UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true,
                WorkingDirectory = Path.GetDirectoryName(spec.Exe) ?? "",
            };
            foreach (var kv in spec.Env)
                psi.EnvironmentVariables[kv.Key] = kv.Value;
            var log = new StreamWriter(Path.Combine(_logDir, spec.Name + ".log"), append: true) { AutoFlush = true };
            log.WriteLine("---- start " + spec.Exe + " " + psi.Arguments);
            var p = new Process { StartInfo = psi, EnableRaisingEvents = true };
            DataReceivedEventHandler h = (_, e) => { if (e.Data != null) lock (log) { try { log.WriteLine(e.Data); } catch (Exception) { } } };
            p.OutputDataReceived += h;
            p.ErrorDataReceived += h;
            p.Start();
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            return new Running(spec.Name, p, log);
        }
    }
}
