using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Game.UI;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// P4-S-RM-04 engine side: the client updater against a fake release source on 127.0.0.1:7857 (no GitHub): a newer
    /// release turns the symbol on (and chimes once), a click downloads + checks + unpacks the zip and writes the
    /// restart script, the next click launches it and quits; the script then really replaces the install folder.
    /// A wrong checksum installs nothing; an older or equal release shows nothing; a dev build makes no request at all.
    /// </summary>
    public class UpdaterTests
    {
        /// <summary>A tiny HTTP/1.1 server: path -> (status, body). Counts requests.</summary>
        sealed class FakeReleases : IDisposable
        {
            readonly TcpListener _l;
            readonly Thread _t;
            public readonly Dictionary<string, byte[]> Files = new Dictionary<string, byte[]>();
            public int Requests;
            volatile bool _stop;

            public FakeReleases(int port)
            {
                _l = new TcpListener(IPAddress.Loopback, port);
                _l.Start();
                _t = new Thread(Serve) { IsBackground = true };
                _t.Start();
            }

            void Serve()
            {
                while (!_stop)
                {
                    TcpClient c;
                    try { c = _l.AcceptTcpClient(); }
                    catch (SocketException) { return; }
                    catch (ObjectDisposedException) { return; }
                    using (c)
                    {
                        var s = c.GetStream();
                        var head = new StringBuilder();
                        int b;
                        while ((b = s.ReadByte()) >= 0)
                        {
                            head.Append((char)b);
                            if (head.Length >= 4 && head.ToString().EndsWith("\r\n\r\n"))
                                break;
                        }
                        Interlocked.Increment(ref Requests);
                        string path = head.ToString().Split(' ')[1];
                        bool ok = Files.TryGetValue(path, out var body);
                        body ??= Encoding.ASCII.GetBytes("not found");
                        var h = Encoding.ASCII.GetBytes((ok ? "HTTP/1.1 200 OK" : "HTTP/1.1 404 Not Found") + "\r\nContent-Length: " + body.Length + "\r\nConnection: close\r\n\r\n");
                        s.Write(h, 0, h.Length);
                        s.Write(body, 0, body.Length);
                    }
                }
            }

            public void Dispose()
            {
                _stop = true;
                _l.Stop();
            }
        }

        static readonly int Port = LabPort.At(17);
        string _root = "";

        [SetUp]
        public void Dir()
        {
            _root = Path.Combine(Path.GetTempPath(), "smucko_updater_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
        }

        [TearDown]
        public void Clean()
        {
            if (Directory.Exists(_root))
                Directory.Delete(_root, true);
        }

        /// <summary>A client zip as BuildScripts makes it: one top folder with the executable, data and version.txt.</summary>
        static byte[] ClientZip(string version)
        {
            using var ms = new MemoryStream();
            using (var z = new ZipArchive(ms, ZipArchiveMode.Create, true))
            {
                void Add(string name, string text)
                {
                    using var w = new StreamWriter(z.CreateEntry(name).Open());
                    w.Write(text);
                }
                Add("SmuckoDome/version.txt", version + "\n");
                Add("SmuckoDome/SmuckoDome.x86_64", "#!/bin/sh\necho " + version + " > started.txt\n");
                Add("SmuckoDome/SmuckoDome_Data/level0", "data " + version);
            }
            return ms.ToArray();
        }

        static string Hex(byte[] b)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(b)).Replace("-", "").ToLowerInvariant();
        }

        static byte[] Release(string version, string asset, string digest) => Encoding.UTF8.GetBytes(
            "{\"tag_name\":\"v" + version + "\",\"body\":\"Content version `" + version + "`\",\"assets\":[{\"name\":\"" + asset
            + "\",\"browser_download_url\":\"http://127.0.0.1:" + Port + "/dl/" + asset + "\",\"digest\":\"sha256:" + digest + "\"}]}");

        Updater MakeUpdater(string mine)
        {
            var u = new GameObject("updater").AddComponent<Updater>();
            u.Mine = mine;
            u.Windows = false;
            u.InstallDir = Path.Combine(_root, "game");
            u.LatestUrl = "http://127.0.0.1:" + Port + "/latest";
            Directory.CreateDirectory(u.InstallDir);
            File.WriteAllText(Path.Combine(u.InstallDir, "version.txt"), mine + "\n");
            File.WriteAllText(Path.Combine(u.InstallDir, "SmuckoDome.x86_64"), "#!/bin/sh\necho old > started.txt\n");
            return u;
        }

        static IEnumerator Until(Func<bool> c, float secs, string what) => NetHandshakeTests.Until(c, secs, what);

        [UnityTest]
        public IEnumerator NewerReleaseShowsTheSymbolDownloadsAndReplacesOnRestart()
        {
            var zip = ClientZip("0.32.0");
            using var srv = new FakeReleases(Port);
            srv.Files["/latest"] = Release("0.32.0", "SmuckoDome-linux-x64.zip", Hex(zip));
            srv.Files["/dl/SmuckoDome-linux-x64.zip"] = zip;
            var u = MakeUpdater("0.31.0");
            var scr = new GameObject("menu").AddComponent<ServerScreen>();
            scr.SaveSettings = false;
            u.Attach(scr);
            Assert.IsFalse(scr.UpdateAvailable!());
            u.Check();
            yield return Until(() => u.Now != Updater.State.Checking, 10, "the release check");
            Assert.AreEqual(Updater.State.Available, u.Now, u.Reason);
            Assert.IsTrue(scr.UpdateAvailable!(), "the symbol shows");
            Assert.AreEqual(1, u.Chimes, "and the sound plays once");
            Assert.AreEqual("0.32.0", u.Offer!.Version);

            scr.UpdateClicked!();   // the player clicks the symbol
            yield return Until(() => u.Now != Updater.State.Downloading, 10, "the download");
            Assert.AreEqual(Updater.State.Ready, u.Now, u.Reason);
            Assert.AreEqual(1f, scr.UpdateProgress!());
            Assert.IsTrue(scr.UpdateAvailable!(), "the symbol stays (now: restart)");
            Assert.AreEqual(Path.Combine(u.InstallDir, "update", "0.32.0", "SmuckoDome").Replace('\\', '/'), u.NewBuild);
            Assert.AreEqual("0.32.0", File.ReadAllText(Path.Combine(u.NewBuild, "version.txt")).Trim());
            Assert.IsFalse(File.Exists(Path.Combine(u.InstallDir, "update", "SmuckoDome-linux-x64.zip.part")), "no leftovers");
            Assert.IsTrue(File.Exists(u.ScriptPath));

            // restart: the script is launched for this "game" pid, then the game quits
            var game = Process.Start(new ProcessStartInfo("sleep", "0.5") { UseShellExecute = false })!;
            u.Pid = game.Id;
            File.WriteAllText(u.ScriptPath, SmuckoDome.Core.Platform.UpdateCheck.RestartScript(false, game.Id, u.NewBuild, Path.GetFullPath(u.InstallDir), u.ExeName));
            string launched = "";
            bool quit = false;
            u.Launch = s => launched = s;
            u.QuitGame = () => quit = true;
            scr.UpdateClicked!();
            Assert.AreEqual(u.ScriptPath, launched);
            Assert.IsTrue(quit);
            var p = Process.Start(new ProcessStartInfo("/bin/sh", "\"" + launched + "\"") { UseShellExecute = false })!;
            yield return Until(() => p.HasExited, 10, "the restart script");
            Assert.AreEqual(0, p.ExitCode);
            Assert.AreEqual("0.32.0", File.ReadAllText(Path.Combine(u.InstallDir, "version.txt")).Trim(), "replaced");
            Assert.AreEqual("data 0.32.0", File.ReadAllText(Path.Combine(u.InstallDir, "SmuckoDome_Data", "level0")));
            Assert.AreEqual("0.32.0", File.ReadAllText(Path.Combine(u.InstallDir, "started.txt")).Trim(), "the new build started");
            UnityEngine.Object.Destroy(scr.gameObject);
            UnityEngine.Object.Destroy(u.gameObject);
        }

        [UnityTest]
        public IEnumerator BadChecksumInstallsNothing()
        {
            var zip = ClientZip("0.32.0");
            using var srv = new FakeReleases(Port);
            srv.Files["/latest"] = Release("0.32.0", "SmuckoDome-linux-x64.zip", new string('0', 64));
            srv.Files["/dl/SmuckoDome-linux-x64.zip"] = zip;
            var u = MakeUpdater("0.31.0");
            u.Check();
            yield return Until(() => u.Now == Updater.State.Available, 10, "offer");
            u.Click();
            yield return Until(() => u.Now != Updater.State.Downloading, 10, "download");
            Assert.AreEqual(Updater.State.Available, u.Now, "the symbol stays for another try");
            StringAssert.Contains("checksum", u.Reason);
            Assert.IsFalse(Directory.Exists(Path.Combine(u.InstallDir, "update", "0.32.0")));
            Assert.AreEqual("0.31.0", File.ReadAllText(Path.Combine(u.InstallDir, "version.txt")).Trim());
            UnityEngine.Object.Destroy(u.gameObject);
        }

        [UnityTest]
        public IEnumerator SameOrOlderShowsNothingAndDevNeverAsks()
        {
            using var srv = new FakeReleases(Port);
            srv.Files["/latest"] = Release("0.31.0", "SmuckoDome-linux-x64.zip", "");
            var same = MakeUpdater("0.31.0");
            same.Check();
            yield return Until(() => same.Now != Updater.State.Checking, 10, "check");
            Assert.AreEqual(Updater.State.UpToDate, same.Now);
            Assert.IsFalse(same.Available);
            Assert.AreEqual(0, same.Chimes);
            int before = srv.Requests;
            var dev = MakeUpdater("dev");
            dev.Check();
            Assert.AreEqual(Updater.State.UpToDate, dev.Now);
            yield return null;
            Assert.AreEqual(before, srv.Requests, "a dev build makes no request");
            var gone = MakeUpdater("0.30.0");
            gone.LatestUrl = "http://127.0.0.1:" + Port + "/missing";
            gone.Check();
            yield return Until(() => gone.Now != Updater.State.Checking, 10, "check");
            Assert.AreEqual(Updater.State.Failed, gone.Now);
            Assert.IsFalse(gone.Available);
            foreach (var u in new[] { same, dev, gone })
                UnityEngine.Object.Destroy(u.gameObject);
        }
    }
}
