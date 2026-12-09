// Scenario tests for port/core/RoomManager with fake processes, clock, files and HTTP: the command line, setup,
// spawning, reaping, rooms quitting when idle, closing, the GitHub self-update, the file watch, the HTTP pages and the
// build installer. The wire format and the room table are checked against Godot in RoomManagerGoldenTests.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.RoomManager;
using Manager = SmuckoDome.Core.RoomManager.RoomManager;

namespace SmuckoDome.Core.Tests.RoomManager
{
    public class RoomManagerScenarioTests
    {
        FakeProcesses _procs = null!;
        FakeHost _host = null!;
        FakeFiles _files = null!;
        FakeHttp _http = null!;
        List<(string To, string Json)> _sent = null!;
        Manager _m = null!;

        const string Client = "10.0.0.5:40000";
        const string Local = "127.0.0.1:50001";

        [SetUp]
        public void Fresh()
        {
            _procs = new FakeProcesses();
            _host = new FakeHost();
            _files = new FakeFiles();
            _http = new FakeHttp();
            _sent = new List<(string, string)>();
            _m = new Manager(_procs, _host, _files, _http);
        }

        static ManagerConfig Cfg(params string[] args) => ManagerConfig.FromArgs(LaunchArgs.Parse(args), false, p => p.StartsWith("/") ? p : "/srv/" + p);

        int Setup(ManagerConfig c, ServerBuild? build = null, bool udpOk = true, bool httpOk = true)
            => _m.Setup(c, p => udpOk, p => httpOk, build);

        static ServerBuild Build(string version = "0.11.0") => new ServerBuild { Dir = "/srv/run/build-1", Exe = "/srv/run/build-1/SmuckoDomeServer.x86_64", Version = version };

        void Pkt(string from, string json) => _m.HandlePacket(new FakePeer(from, _sent), json);

        GdDict<string, object?> LastSent() => (GdDict<string, object?>)GdJson.Parse(_sent[_sent.Count - 1].Json)!;

        static string Beat(int port, string name, int players) =>
            GdJson.Stringify(new GdDict<string, object?> { ["op"] = "beat", ["port"] = (long)port, ["name"] = name, ["players"] = (long)players, ["max"] = 12L, ["mode"] = "THE YARD", ["locked"] = false, ["version"] = "0.11.0" });

        static string Create(string name, string nonce, string pw = "") =>
            GdJson.Stringify(new GdDict<string, object?> { ["op"] = "create", ["name"] = name, ["pass"] = pw, ["nonce"] = nonce });

        void Ticks(int n, double dt)
        {
            for (int i = 0; i < n; i++)
                _m.Tick(dt);
        }

        // ------------------------------------------------------------------ command line and setup

        [Test]
        public void CommandLine_StartScriptFlags()
        {
            var c = Cfg("--directory", "--port=7884", "--rooms=7885-7889", "--max-rooms=19", "--idle-exit=300", "--content=server.zip",
                "--http-port=7889", "--watch=server.zip", "--update-from=owner/repo", "--log-file=server.log", "--bug-file=bugs.jsonl");
            Assert.AreEqual(7884, c.Port);
            Assert.AreEqual(7885, c.PortLo);
            Assert.AreEqual(7889, c.PortHi);
            Assert.AreEqual(5, c.MaxRooms, "max-rooms is clamped to the number of room ports (directory.gd:100)");
            Assert.AreEqual(300, c.IdleExit);
            Assert.AreEqual("/srv/server.zip", c.Content);
            Assert.AreEqual("/srv/server.zip", c.Watch);
            Assert.AreEqual("owner/repo", c.UpdateFrom);
            Assert.AreEqual("SmuckoDomeServer-linux-x64.zip", c.UpdateAsset);
            Assert.AreEqual("/srv/server.log", c.LogFile);
            Assert.AreEqual("/srv/bugs.jsonl", c.BugFile);
            Assert.IsTrue(c.HttpOn);
            Assert.AreEqual("SmuckoDomeServer-windows-x64.zip", ManagerConfig.FromArgs(LaunchArgs.Parse(new string[0]), true, p => p).UpdateAsset);
        }

        [Test]
        public void CommandLine_DefaultsAndSinglePort()
        {
            var d = Cfg("--directory");
            Assert.AreEqual(9960, d.Port);
            Assert.AreEqual(19, d.MaxRooms);
            Assert.IsFalse(d.HttpOn, "Godot opened the HTTP port only with --content");
            var one = Cfg("--rooms=7886", "--max-rooms=4");
            Assert.AreEqual(7886, one.PortLo);
            Assert.AreEqual(7886, one.PortHi);
            Assert.AreEqual(1, one.MaxRooms);
            Assert.IsTrue(Cfg("--http-port=7889").HttpOn);
        }

        [Test]
        public void Setup_LogsLikeGodot()
        {
            Assert.AreEqual(Manager.Ok, Setup(Cfg("--port=7884", "--rooms=7885-7888", "--content=server.zip", "--http-port=7889"), Build()));
            var lines = _m.Logs.Select(e => e.Line).ToList();
            Assert.AreEqual("Room manager on UDP 7884. Rooms use UDP 7885-7888 (max 4).", lines[0]);
            Assert.AreEqual("[12:00:00] Room manager on UDP 7884. Rooms use UDP 7885-7888 (max 4).", _host.Printed[0]);
            Assert.AreEqual("{\"http_port\":7889,\"url\":\"\",\"version\":\"0.11.0\"}", GdJson.Stringify(_m.ContentInfo));
            Assert.AreEqual("/srv/run/build-1/SmuckoDomeServer.x86_64", _m.RoomExe);
        }

        [Test]
        public void Setup_Failures()
        {
            Assert.AreEqual(Manager.ErrInUse, Setup(Cfg("--port=7884"), udpOk: false));
            Fresh();
            Assert.AreEqual(Manager.ErrCantOpen, Setup(Cfg("--port=7884", "--content=x.zip", "--http-port=7889"), Build(), httpOk: false));
            Fresh();
            Assert.AreEqual(Manager.ErrFileNotFound, Setup(Cfg("--port=7884", "--content=x.zip"), new ServerBuild { Error = "missing" }));
            Fresh();
            // With auto-update on, a missing build is not fatal: the first update installs it.
            Assert.AreEqual(Manager.Ok, Setup(Cfg("--port=7884", "--content=x.zip", "--watch=x.zip", "--update-from=o/r"), new ServerBuild { Error = "missing" }));
            Assert.AreEqual("dev", _m.ContentVersion);
            Assert.That(_host.Errors.Any(e => e.Contains("No usable server build")));
            Fresh();
            Setup(Cfg("--port=7884", "--update-from=o/r"));
            Assert.AreEqual("", _m.UpdateRepo, "--update-from without --watch turns updates off (directory.gd:108-110)");
        }

        [Test]
        public void Setup_RotatesBigLogFile()
        {
            _files.Text["/srv/server.log"] = new string('x', 5_000_001);
            Setup(Cfg("--port=7884", "--log-file=server.log"));
            Assert.IsTrue(_files.Exists("/srv/server.log.old"));
            Assert.That(_files.ReadText("/srv/server.log"), Does.StartWith("[12:00:00] manager        Room manager on UDP 7884."));
        }

        // ------------------------------------------------------------------ spawning, reaping, idle exit

        [Test]
        public void Spawn_UnityCommandLine()
        {
            Setup(Cfg("--port=7884", "--rooms=7885-7889", "--idle-exit=120", "--content=s.zip", "--room-logs=logs"), Build());
            Pkt(Client, Create("Fun Room", "n1", "pw"));
            var s = _procs.Started.Single();
            Assert.AreEqual("/srv/run/build-1/SmuckoDomeServer.x86_64", s.Exe);
            CollectionAssert.AreEqual(new[] { "-batchmode", "-nographics", "-logFile", Path.Combine("/srv/logs", "room-7885.log"), "--", "--no-patch", "--server",
                "--port=7885", "--room=Fun Room", "--idle-exit=120", "--dir-port=7884", "--pass=pw" }, s.Args);
            Assert.AreEqual("starting", LastSent()["op"]);
            // the Unity side reads those flags with the shared LaunchArgs
            var a = LaunchArgs.Parse(LaunchArgs.UserArgs(new[] { "exe" }.Concat(s.Args).ToList()));
            Assert.IsTrue(a.Server);
            Assert.AreEqual(7885, a.Port);
            Assert.AreEqual("Fun Room", a.Room);
            Assert.AreEqual(120.0, a.IdleExit);
            Assert.AreEqual(7884, a.DirPort);
            Assert.AreEqual("pw", a.Pass);
        }

        [Test]
        public void Spawn_NoExecutable()
        {
            Setup(Cfg("--port=7884", "--rooms=7885-7889"));
            Pkt(Client, Create("x", "n"));
            Assert.AreEqual("Could not start the server.", LastSent()["msg"]);
            Assert.IsEmpty(_procs.Started);
        }

        [Test]
        public void IdleRoomQuits_IsReapedAndPortReused()
        {
            Setup(Cfg("--port=7884", "--rooms=7885-7885", "--idle-exit=300", "--room-exe=/opt/room"));
            Pkt(Client, Create("A", "1"));
            Pkt(Local, Beat(7885, "A", 0));
            Ticks(4, 0.5);
            Pkt(Client, Create("B", "2"));
            Assert.That(LastSent()["msg"], Does.Contain("No room for another server"));
            _procs.Running.Remove(1000);   // the room hit its --idle-exit and quit by itself (net.gd:167-171)
            Ticks(2, 0.5);
            Assert.That(_m.Logs.Last().Line, Is.EqualTo("Room 'A' (port 7885) closed"));
            Assert.IsEmpty(_procs.Killed);
            Pkt(Client, Create("B", "2"));
            Assert.AreEqual(1001, _m.Rooms[7885].Pid);
        }

        [Test]
        public void Reap_SilentAndNeverStarted()
        {
            Setup(Cfg("--port=7884", "--rooms=7885-7889", "--room-exe=/opt/room"));
            Pkt(Client, Create("hangs", "1"));
            Pkt(Client, Create("never", "2"));
            Pkt(Local, Beat(7885, "hangs", 1));
            Ticks(16, 1.0);
            CollectionAssert.AreEqual(new[] { 1000 }, _procs.Killed);
            Assert.IsFalse(_m.Rooms.Has(7885));
            Ticks(15, 1.0);
            CollectionAssert.AreEqual(new[] { 1000, 1001 }, _procs.Killed);
            Assert.AreEqual(0, _m.Rooms.Count);
        }

        [Test]
        public void Close_KillsOwnRoomAfterFourSeconds_NeverAdopted()
        {
            Setup(Cfg("--port=7884", "--rooms=7885-7889", "--room-exe=/opt/room"));
            Pkt(Client, Create("mine", "1"));
            Pkt(Local, Beat(7885, "mine", 0));
            Pkt(Local, Beat(7886, "adopted", 0));
            _m.CloseRoom(7885);
            _m.CloseRoom(7886);
            Pkt(Local, Beat(7886, "adopted", 0));
            Assert.AreEqual("close", LastSent()["op"]);
            Ticks(7, 0.5);
            Assert.IsEmpty(_procs.Killed);
            Ticks(1, 0.5);
            CollectionAssert.AreEqual(new[] { 1000 }, _procs.Killed);
            Assert.IsTrue(_m.Rooms.Has(7886), "an adopted room is only asked (pid -1: never killed)");
        }

        [Test]
        public void Shutdown_KillsOnlyWhenNotWatching()
        {
            Setup(Cfg("--port=7884", "--rooms=7885-7889", "--room-exe=/opt/room"));
            Pkt(Client, Create("a", "1"));
            Pkt(Local, Beat(7887, "adopted", 0));
            _m.Shutdown();
            CollectionAssert.AreEqual(new[] { 1000 }, _procs.Killed);

            Fresh();
            _files.Text["/srv/s.zip"] = "zip";
            Setup(Cfg("--port=7884", "--rooms=7885-7889", "--room-exe=/opt/room", "--watch=s.zip"));
            Pkt(Client, Create("a", "1"));
            _m.Shutdown();
            Assert.IsEmpty(_procs.Killed, "restarting for an update leaves the lobbies for the next manager");
        }

        // ------------------------------------------------------------------ self-update and watch

        const string Watch = "/srv/server.zip";

        int SetupUpdating(string version = "0.11.0")
        {
            _files.Text[Watch] = "old build";
            _files.Mtime[Watch] = 1_700_000_000;
            return Setup(Cfg("--port=7884", "--rooms=7885-7889", "--content=server.zip", "--watch=server.zip", "--update-from=owner/repo"), Build(version));
        }

        static byte[] Release(string body, string asset, string digest, string tag = "v0.12.0")
        {
            var a = new GdDict<string, object?> { ["name"] = asset, ["browser_download_url"] = "https://example.invalid/" + asset, ["digest"] = digest };
            var other = new GdDict<string, object?> { ["name"] = "content.pck", ["browser_download_url"] = "https://example.invalid/content.pck", ["digest"] = "" };
            var rel = new GdDict<string, object?> { ["tag_name"] = tag, ["body"] = body, ["assets"] = new List<object?> { other, a } };
            return Encoding.UTF8.GetBytes(GdJson.Stringify(rel));
        }

        void Finish(FakeJob j, int code, byte[]? body = null)
        {
            j.Code = code;
            j.Body = body ?? new byte[0];
            j.Done = true;
        }

        [Test]
        public void Update_DownloadsVerifiesInstallsAndRestarts()
        {
            Assert.AreEqual(Manager.Ok, SetupUpdating());
            bool restart = false;
            _m.RestartRequested += () => restart = true;
            _m.Tick(0.5);
            Assert.IsEmpty(_http.Jobs);
            _m.Tick(0.5);
            var check = _http.Jobs.Single();
            Assert.AreEqual("https://api.github.com/repos/owner/repo/releases/latest", check.Url);
            CollectionAssert.AreEqual(new[] { "User-Agent: SmuckoDome-server", "Accept: application/vnd.github+json" }, _http.Headers[0]);
            string payload = new string('B', 4096);
            string sha = _files.Sha256Of(payload);
            Finish(check, 200, Release("Notes\n\nContent version `0.12.0`\n", "SmuckoDomeServer-linux-x64.zip", "sha256:" + sha));
            _m.Tick(0.1);
            var dl = _http.Jobs[1];
            Assert.AreEqual("https://example.invalid/SmuckoDomeServer-linux-x64.zip", dl.Url);
            Assert.AreEqual(Watch + ".download", dl.ToFile);
            Assert.That(_m.Logs.Last().Line, Is.EqualTo("Update check: downloading server build 0.12.0 (running 0.11.0)"));
            _files.Text[dl.ToFile] = payload;
            _files.Now = 1_800_000_100;
            Finish(dl, 200);
            _m.Tick(0.1);
            Assert.AreEqual("installed server build 0.12.0; restarting on it", _m.UpdateStatus);
            Assert.AreEqual(payload, _files.Text[Watch]);
            Assert.IsFalse(_files.Exists(Watch + ".download"));
            Assert.IsFalse(restart, "the watch notices on its next look");
            _m.Tick(0.1);
            Assert.IsTrue(restart);
            Assert.That(_m.Logs.Last().Line, Does.Contain("server.zip changed: restarting the manager"));
        }

        [Test]
        public void Update_UpToDate_ThenAgainAfterTenMinutes()
        {
            SetupUpdating("0.12.0");
            _m.Tick(1.0);
            Finish(_http.Jobs[0], 200, Release("Content version `0.12.0`", "SmuckoDomeServer-linux-x64.zip", ""));
            _m.Tick(0.5);
            Assert.AreEqual("up to date (0.12.0)", _m.UpdateStatus);
            Assert.AreEqual(1, _http.Jobs.Count);
            Ticks(599, 1.0);
            Assert.AreEqual(1, _http.Jobs.Count);
            Ticks(2, 1.0);
            Assert.AreEqual(2, _http.Jobs.Count);
        }

        [Test]
        public void Update_RefusalsAndFailures()
        {
            SetupUpdating("0.13.0");
            _m.Tick(1.0);
            Finish(_http.Jobs[0], 200, Release("Content version `0.12.0`", "SmuckoDomeServer-linux-x64.zip", ""));
            _m.Tick(0.1);
            Assert.AreEqual("GitHub has 0.12.0, running newer 0.13.0; keeping it", _m.UpdateStatus);

            Fresh();
            SetupUpdating();
            _m.Tick(1.0);
            Finish(_http.Jobs[0], 403);
            _m.Tick(0.1);
            Assert.AreEqual("GitHub didn't answer (HTTP 403)", _m.UpdateStatus);

            Fresh();
            SetupUpdating();
            _m.Tick(1.0);
            Finish(_http.Jobs[0], 200, Release("no version line", "SmuckoDomeServer-linux-x64.zip", ""));
            _m.Tick(0.1);
            Assert.AreEqual("latest release v0.12.0 doesn't say its content version; skipping", _m.UpdateStatus);

            Fresh();
            SetupUpdating();
            _m.Tick(1.0);
            Finish(_http.Jobs[0], 200, Release("Content version `0.12.0`", "SmuckoDomeServer-windows-x64.zip", ""));
            _m.Tick(0.1);
            Assert.AreEqual("release v0.12.0 has no SmuckoDomeServer-linux-x64.zip", _m.UpdateStatus);

            Fresh();
            SetupUpdating();
            _m.Tick(1.0);
            Finish(_http.Jobs[0], 200, Release("Content version `0.12.0`", "SmuckoDomeServer-linux-x64.zip", "sha256:" + new string('0', 64)));
            _m.Tick(0.1);
            _files.Text[_http.Jobs[1].ToFile] = new string('B', 4096);
            Finish(_http.Jobs[1], 200);
            _m.Tick(0.1);
            Assert.AreEqual("downloaded file doesn't match GitHub's checksum; not installing", _m.UpdateStatus);
            Assert.AreEqual("old build", _files.Text[Watch]);
            Assert.IsFalse(_files.Exists(Watch + ".download"));

            Fresh();
            SetupUpdating();
            _m.Tick(1.0);
            Finish(_http.Jobs[0], 200, Release("Content version `0.12.0`", "SmuckoDomeServer-linux-x64.zip", ""));
            _m.Tick(0.1);
            _files.Text[_http.Jobs[1].ToFile] = "tiny";
            Finish(_http.Jobs[1], 200);
            _m.Tick(0.1);
            Assert.AreEqual("download failed (HTTP 200)", _m.UpdateStatus, "under 1 KB counts as failed (directory.gd:445)");
        }

        [Test]
        public void Watch_CopyingANewBuildByHandRestarts()
        {
            SetupUpdating();
            bool restart = false;
            _m.RestartRequested += () => restart = true;
            _m.Tick(0.1);
            Assert.IsFalse(restart);
            _files.Mtime[Watch] = 1_700_000_500;
            Ticks(49, 0.1);
            Assert.IsFalse(restart, "looks every 5 s");
            Ticks(2, 0.1);
            Assert.IsTrue(restart);
        }

        // ------------------------------------------------------------------ HTTP

        [Test]
        public void Http_VersionForAll_PagesForLanOnly()
        {
            Setup(Cfg("--port=7884", "--rooms=7885-7889", "--content=s.zip", "--http-port=7889", "--room-exe=/opt/room"), Build());
            var v = _m.HandleHttp("GET", "/version", "203.0.113.9", false);
            Assert.AreEqual(200, v.Status);
            Assert.AreEqual("{\"http_port\":7889,\"url\":\"\",\"version\":\"0.11.0\"}", Encoding.UTF8.GetString(v.Body));
            Assert.AreEqual(404, _m.HandleHttp("GET", "/content.pck", "10.0.0.5", false).Status, "no content packs in Unity");
            Assert.AreEqual(404, _m.HandleHttp("GET", "/", "203.0.113.9", false).Status);
            Assert.AreEqual(404, _m.HandleHttp("GET", "/", "192.168.1.20", true).Status, "never through a reverse proxy");
            Assert.AreEqual(200, _m.HandleHttp("GET", "/", "192.168.1.20", false).Status);
            Assert.AreEqual(200, _m.HandleHttp("GET", "/", "::ffff:127.0.0.1", false).Status);
            _m.StatusMode = "local";
            Assert.AreEqual(404, _m.HandleHttp("GET", "/", "192.168.1.20", false).Status);
            Assert.AreEqual(200, _m.HandleHttp("GET", "/", "127.0.0.1", false).Status);
            _m.StatusMode = "off";
            Assert.AreEqual(404, _m.HandleHttp("GET", "/", "127.0.0.1", false).Status);
        }

        [Test]
        public void Http_DashboardAndClose()
        {
            Setup(Cfg("--port=7884", "--rooms=7885-7889", "--room-exe=/opt/room"));
            Pkt(Client, Create("<b>Fun</b> & games", "1", "pw"));
            Pkt(Local, Beat(7885, "<b>Fun</b> & games", 2));
            string html = Encoding.UTF8.GetString(_m.HandleHttp("GET", "/", "127.0.0.1", false).Body);
            Assert.That(html, Does.Contain("&lt;b&gt;Fun&lt;/b&gt; &amp; games"));
            Assert.That(html, Does.Not.Contain("<b>Fun"));
            Assert.That(html, Does.Contain("2/12 players"));
            Assert.That(html, Does.Contain("PASSWORD"));
            var json = (GdDict<string, object?>)GdJson.Parse(Encoding.UTF8.GetString(_m.HandleHttp("GET", "/status.json", "127.0.0.1", false).Body))!;
            Assert.AreEqual(2.0, json["players"]);
            Assert.AreEqual(404, _m.HandleHttp("GET", "/close?port=7885", "127.0.0.1", false).Status, "closing needs a POST");
            var r = _m.HandleHttp("POST", "/close?port=7885", "127.0.0.1", false);
            Assert.AreEqual(303, r.Status);
            Assert.IsTrue(_m.Rooms[7885].Closing);
        }

        [Test]
        public void Http_BugPages()
        {
            Setup(Cfg("--port=7884", "--rooms=7885-7889", "--room-exe=/opt/room", "--bug-file=/srv/bugs.jsonl"));
            _m.DefaultBugFile = "/srv/bugs.jsonl";
            _files.Text["/srv/bugs.jsonl"] = "{\"n\":1,\"player\":\"A\",\"category\":\"Stuck\",\"details\":\"old one\",\"time\":\"2026-12-01T10:00:00\"}\n";
            _m.Bugs = new BugReports(_files, "/srv/bugs.jsonl");
            _m.BugAdded += _m.Bugs.OnBug;
            Pkt(Client, Create("R", "1"));
            Pkt(Local, GdJson.Stringify(new GdDict<string, object?> { ["op"] = "bug", ["port"] = 7885L, ["tag"] = "t1",
                ["line"] = "{\"player\":\"Smucko\",\"category\":\"Bug\",\"details\":\"fell <through>\\nmore\",\"time\":\"2026-12-09T10:11:12\",\"peer\":3}" }));
            Assert.AreEqual("{\"n\":2,\"op\":\"bug_ok\",\"proto\":1,\"tag\":\"t1\"}", _sent.Last().Json);
            Assert.AreEqual(2, _m.Bugs.Unread());
            Assert.AreEqual("#2  12-09 10:11  Smucko  ·  Bug  ·  fell <through>", BugReports.Row(_m.Bugs.Reports[1]));
            Assert.That(BugReports.Detail(_m.Bugs.Reports[1]), Does.StartWith("#2  2026-12-09T10:11:12  Smucko  (peer 3, )\nRoom: R   Version:    Kind: \nCategory: Bug\n\nfell <through>\nmore"));
            string html = Encoding.UTF8.GetString(_m.HandleHttp("GET", "/bugs", "127.0.0.1", false).Body);
            Assert.That(html, Does.Contain("Bug reports (2 new)"));
            Assert.That(html, Does.Contain("fell &lt;through&gt;"));
            _m.HandleHttp("POST", "/bugs/read?n=2", "127.0.0.1", false);
            Assert.AreEqual(1, _m.Bugs.Unread());
            Assert.AreEqual("{\"2\":true}", _files.Text["/srv/bug_reports_read.json"]);
            _m.HandleHttp("POST", "/bugs/read-all", "127.0.0.1", false);
            Assert.AreEqual(0, _m.Bugs.Unread());
            Assert.AreEqual(2, new BugReports(_files, "/srv/bugs.jsonl").Read.Count, "marks are saved next to the file");
        }

        // ------------------------------------------------------------------ the build installer (real files in a temp folder)

        [Test]
        public void BuildInstaller_UnpacksZipAndCleansOldFolders()
        {
            string root = Path.Combine(Path.GetTempPath(), "rm_test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                string src = Path.Combine(root, "src", "SmuckoDomeServer");
                Directory.CreateDirectory(Path.Combine(src, "SmuckoDomeServer_Data"));
                File.WriteAllText(Path.Combine(src, "SmuckoDomeServer.x86_64"), "elf");
                File.WriteAllText(Path.Combine(src, "version.txt"), "0.12.0\n");
                File.WriteAllText(Path.Combine(src, "SmuckoDomeServer_Data", "data.unity3d"), "data");
                string zip = Path.Combine(root, "server.zip");
                ZipFile.CreateFromDirectory(Path.Combine(root, "src"), zip);
                string run = Path.Combine(root, "run");
                Directory.CreateDirectory(Path.Combine(run, "build-1"));
                Directory.CreateDirectory(Path.Combine(run, "build-2"));
                Directory.CreateDirectory(Path.Combine(run, "keepme"));
                var made = new List<string>();
                var b = BuildInstaller.Prepare(zip, "", false, 3, d => d.EndsWith("build-2"), made.Add, _ => { });
                Assert.AreEqual("", b.Error);
                Assert.AreEqual("0.12.0", b.Version);
                Assert.AreEqual(Path.Combine(run, "build-3", "SmuckoDomeServer", "SmuckoDomeServer.x86_64"), b.Exe);
                CollectionAssert.AreEqual(new[] { b.Exe }, made);
                Assert.IsFalse(Directory.Exists(Path.Combine(run, "build-1")), "unused old build deleted");
                Assert.IsTrue(Directory.Exists(Path.Combine(run, "build-2")), "a running room's build is kept");
                Assert.IsTrue(Directory.Exists(Path.Combine(run, "keepme")), "only build-* folders are touched");

                var missingExe = BuildInstaller.Prepare(zip, "Other.exe", false, 4, d => false, _ => { }, _ => { });
                Assert.AreEqual("no Other.exe in it", missingExe.Error);
                Assert.AreEqual("missing", BuildInstaller.Prepare(Path.Combine(root, "nope.zip"), "", false, 5, d => false, _ => { }, _ => { }).Error);
                var folder = BuildInstaller.Prepare(src, "", false, 6, d => false, _ => { }, _ => { });
                Assert.AreEqual(Path.Combine(src, "SmuckoDomeServer.x86_64"), folder.Exe, "an unpacked folder is used in place");
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }
    }

    static class FakeFilesExt
    {
        public static string Sha256Of(this FakeFiles f, string text)
        {
            f.Text["__sha"] = text;
            string s = f.Sha256("__sha");
            f.Text.Remove("__sha");
            return s;
        }
    }
}
