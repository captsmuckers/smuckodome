using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.RoomManager;

namespace SmuckoDome.RoomManagerApp
{
    /// <summary>
    /// SmuckoDome room manager (the Godot `--directory`, scripts/directory.gd), as a console program:
    ///   SmuckoDomeRoomManager [--directory] [--port=9960] [--rooms=9961-9979] [--max-rooms=19] [--idle-exit=300]
    ///       [--content=SmuckoDomeServer-windows-x64.zip | DIR] [--room-exe=PATH] [--http-port=9980] [--watch=FILE]
    ///       [--update-from=OWNER/REPO] [--update-asset=NAME] [--content-url=URL] [--log-file=F] [--bug-file=F]
    ///       [--room-logs=DIR] [--status=lan|local|off]
    /// Exit code 3 = "restart me on the new build" (the start scripts loop); 1 = could not start.
    /// </summary>
    static class Program
    {
        static volatile bool _quit;
        static int _exitCode;

        static int Main(string[] argv)
        {
            CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            var all = new List<string> { "SmuckoDomeRoomManager" };
            all.AddRange(argv);
            var args = LaunchArgs.Parse(LaunchArgs.UserArgs(all));
            if (args.Has("help") || args.Has("h"))
            {
                Console.WriteLine("SmuckoDome room manager. See port/roommanager/README.md for the flags.");
                return 0;
            }
            bool windows = OsTools.Windows;
            string baseDir = AppContext.BaseDirectory;
            // Boot.abs_path: relative paths are next to the executable (the start scripts run from that folder anyway).
            string Abs(string p) => p == "" || Path.IsPathRooted(p) ? p : Path.GetFullPath(Path.Combine(baseDir, p));
            var cfg = ManagerConfig.FromArgs(args, windows, Abs);

            var host = new ConsoleHost();
            var files = new DiskFiles();
            var procs = new SystemProcesses();
            var m = new RoomManager(procs, host, files, new HttpFetcher());
            m.Log("SmuckoDome room manager starting (folder " + baseDir.TrimEnd(Path.DirectorySeparatorChar) + ")");

            ServerBuild? build = null;
            if (cfg.HasContent)
            {
                build = BuildInstaller.Prepare(cfg.Content, cfg.RoomExe, windows, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), OsTools.DirInUse,
                    OsTools.MakeExecutable, s => m.Log(s));
                if (build.Error == "")
                    m.Log("Rooms run " + build.Exe + " (version " + build.Version + ")");
            }
            else if (cfg.RoomExe != "")
                cfg.RoomExe = Abs(cfg.RoomExe);
            if (cfg.RoomLogs != "")
            {
                try { Directory.CreateDirectory(cfg.RoomLogs); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { cfg.RoomLogs = ""; }
            }
            m.DefaultBugFile = cfg.BugFile != "" ? cfg.BugFile : Abs("bug_reports.jsonl");

            UdpPort? udp = null;
            HttpPort? http = null;
            int err = m.Setup(cfg, port => (udp = UdpPort.Open(port)) != null, port => (http = HttpPort.Open(port)) != null, build);
            if (err != RoomManager.Ok)
            {
                host.PrintError(string.Format(CultureInfo.InvariantCulture,
                    "The room manager couldn't start (error {0}). Is another SmuckoDome server already running, or is UDP {1} / TCP {2} used by something else?",
                    err, cfg.Port, cfg.HttpPort));
                udp?.Dispose();
                http?.Dispose();
                return 1;
            }
            m.Bugs = new BugReports(files, m.BugFile != "" ? m.BugFile : m.DefaultBugFile);
            m.BugAdded += m.Bugs.OnBug;
            m.LanAddresses = OsTools.LanAddresses();
            m.RestartRequested += () =>
            {
                _exitCode = 3;   // directory.gd:518 get_tree().quit(3): the start script relaunches us
                _quit = true;
            };
            Console.CancelKeyPress += (s, e) =>
            {
                e.Cancel = true;
                _quit = true;
            };
            using var term = PosixSignalRegistration.Create(PosixSignal.SIGTERM, ctx =>
            {
                ctx.Cancel = true;
                _quit = true;
            });

            var clock = Stopwatch.StartNew();
            double last = 0;
            double lanT = 1800;
            while (!_quit)
            {
                udp!.Wait(10_000);
                udp.Drain(m.HandlePacket);
                http?.Poll(m);
                double now = clock.Elapsed.TotalSeconds;
                double dt = now - last;
                last = now;
                m.Tick(dt);
                lanT -= dt;
                if (lanT <= 0)
                {
                    lanT = 1800;
                    m.LanAddresses = OsTools.LanAddresses();
                }
            }
            m.Shutdown();
            udp!.Dispose();
            http?.Dispose();
            return _exitCode;
        }
    }
}
