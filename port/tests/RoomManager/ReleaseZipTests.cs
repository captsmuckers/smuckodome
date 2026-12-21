// P4-S-RM-05: the release zips BuildScripts writes (port/core/Platform/ReleaseZip.cs) are what the room manager takes:
// --content= unpacks a packed server build and reads its version, and the manager's GitHub self-update installs a
// packed zip end to end on real files (DiskFiles, temp folder; the HTTP is faked). The client zip has one top folder
// and the client updater's layout. The same check on the real Unity build: tools/unity_rooms.sh.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Platform;
using SmuckoDome.Core.RoomManager;
using Manager = SmuckoDome.Core.RoomManager.RoomManager;

namespace SmuckoDome.Core.Tests.RoomManager
{
    public class ReleaseZipTests
    {
        string _root = "";

        [SetUp]
        public void Dir()
        {
            _root = Path.Combine(Path.GetTempPath(), "rz_test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
        }

        [TearDown]
        public void Clean() => Directory.Delete(_root, true);

        /// <summary>A Unity Linux dedicated-server build as it lands in Builds/LinuxServer/.</summary>
        string FakeServerBuild(string name = "LinuxServer")
        {
            string b = Path.Combine(_root, name);
            Directory.CreateDirectory(Path.Combine(b, "SmuckoDomeServer_Data", "Managed"));
            Directory.CreateDirectory(Path.Combine(b, "SmuckoDomeServer_BurstDebugInformation_DoNotShip"));
            File.WriteAllText(Path.Combine(b, ReleaseZip.ServerExeLinux), "#!/bin/sh\necho room\n");
            File.WriteAllText(Path.Combine(b, "UnityPlayer.so"), "so");
            File.WriteAllText(Path.Combine(b, "SmuckoDomeServer_Data", "Managed", "SmuckoDome.Core.dll"), "dll");
            File.WriteAllText(Path.Combine(b, "SmuckoDomeServer_BurstDebugInformation_DoNotShip", "x.pdb"), "pdb");
            var noise = new byte[4096];
            new Random(name.Length).NextBytes(noise);
            File.WriteAllBytes(Path.Combine(b, "SmuckoDomeServer_Data", "data.unity3d"), noise);   // (the manager refuses downloads under 1 KB)
            return b;
        }

        [Test]
        public void ServerZipIsAcceptedByContent()
        {
            string build = FakeServerBuild();
            string zip = Path.Combine(_root, "Release", ReleaseZip.ServerAsset(false));
            Assert.AreEqual(5, ReleaseZip.Pack(build, zip, "0.32.0", ReleaseZip.ServerExeLinux));
            using (var z = ZipFile.OpenRead(zip))
            {
                var names = z.Entries.Select(e => e.FullName).ToList();
                CollectionAssert.AreEquivalent(new[] { "SmuckoDomeServer.x86_64", "SmuckoDomeServer_Data/Managed/SmuckoDome.Core.dll", "SmuckoDomeServer_Data/data.unity3d", "UnityPlayer.so", "version.txt" }, names);
                var exe = z.GetEntry("SmuckoDomeServer.x86_64")!;
                Assert.AreEqual(0x1ED, (exe.ExternalAttributes >> 16) & 0x1FF, "rwxr-xr-x");
            }
            // the manager's --content=ZIP (Program.cs passes the same arguments)
            var cfg = ManagerConfig.FromArgs(LaunchArgs.Parse(new[] { "--port=7880", "--rooms=7881-7889", "--content=" + zip }), false, p => p);
            var b = BuildInstaller.Prepare(cfg.Content, cfg.RoomExe, false, 1, d => false, _ => { }, _ => { });
            Assert.AreEqual("", b.Error);
            Assert.AreEqual("0.32.0", b.Version);
            Assert.IsTrue(File.Exists(b.Exe));
            Assert.AreEqual(ReleaseZip.ServerExeLinux, Path.GetFileName(b.Exe));
            var m = new Manager(new FakeProcesses(), new FakeHost(), new DiskFiles());
            Assert.AreEqual(Manager.Ok, m.Setup(cfg, p => true, p => true, b));
            Assert.AreEqual("0.32.0", m.ContentInfo["version"]);
            Assert.AreEqual(b.Exe, m.RoomExe);
        }

        [Test]
        public void ClientZipHasOneFolderAndRefusesAMissingExe()
        {
            string b = Path.Combine(_root, "LinuxClient");
            Directory.CreateDirectory(Path.Combine(b, "SmuckoDome_Data"));
            File.WriteAllText(Path.Combine(b, ReleaseZip.ClientExeLinux), "elf");
            File.WriteAllText(Path.Combine(b, "SmuckoDome_Data", "level0"), "l");
            string zip = Path.Combine(_root, ReleaseZip.ClientAsset(false));
            ReleaseZip.Pack(b, zip, "0.32.0", ReleaseZip.ClientExeLinux, ReleaseZip.ClientFolder);
            using (var z = ZipFile.OpenRead(zip))
                CollectionAssert.AreEquivalent(new[] { "SmuckoDome/SmuckoDome.x86_64", "SmuckoDome/SmuckoDome_Data/level0", "SmuckoDome/version.txt" },
                    z.Entries.Select(e => e.FullName));
            Assert.AreEqual("SmuckoDome-linux-x64.zip", ReleaseZip.ClientAsset(false));
            Assert.AreEqual("SmuckoDome-windows-x64.zip", ReleaseZip.ClientAsset(true));
            Assert.AreEqual("SmuckoDomeServer-windows-x64.zip", ReleaseZip.ServerAsset(true));
            Assert.AreEqual(ManagerConfig.DefaultAsset(true), ReleaseZip.ServerAsset(true), "the manager installs this name");
            Assert.AreEqual(ManagerConfig.DefaultAsset(false), ReleaseZip.ServerAsset(false));
            Assert.Throws<FileNotFoundException>(() => ReleaseZip.Pack(b, zip, "1.0.0", ReleaseZip.ServerExeLinux));
            Assert.IsTrue(ReleaseZip.Skip("X_BackUpThisFolder_ButDontShipItWithYourGame/a.cpp"));
            Assert.IsFalse(ReleaseZip.Skip("SmuckoDome_Data/a"));
        }

        sealed class Job : IHttpJob
        {
            public bool Done { get; set; }
            public int Result { get; set; }
            public int Code { get; set; }
            public byte[] Body { get; set; } = new byte[0];
            public string Url = "", ToFile = "";
            public void Cancel() { }
        }

        sealed class Http : IHttpFetch
        {
            public readonly List<Job> Jobs = new List<Job>();
            public IHttpJob Get(string url, IReadOnlyList<string> headers, double timeoutSec) { var j = new Job { Url = url }; Jobs.Add(j); return j; }
            public IHttpJob Download(string url, IReadOnlyList<string> headers, string toFile) { var j = new Job { Url = url, ToFile = toFile }; Jobs.Add(j); return j; }
        }

        /// <summary>The manager's self-update on real files: a release whose asset is a packed server zip is downloaded,
        /// checked against its digest, saved over --watch, the manager restarts, and the next one runs the new build.</summary>
        [Test]
        public void ManagerSelfUpdateInstallsThePackedZip()
        {
            string watch = Path.Combine(_root, "server.zip");
            ReleaseZip.Pack(FakeServerBuild("old"), watch, "0.31.0", ReleaseZip.ServerExeLinux);
            File.SetLastWriteTimeUtc(watch, DateTime.UtcNow.AddHours(-1));
            string newZip = Path.Combine(_root, "dl", ReleaseZip.ServerAsset(false));
            ReleaseZip.Pack(FakeServerBuild("new"), newZip, "0.32.0", ReleaseZip.ServerExeLinux);
            var files = new DiskFiles();
            string sha = files.Sha256(newZip);

            var http = new Http();
            var m = new Manager(new FakeProcesses(), new FakeHost(), files, http);
            var cfg = ManagerConfig.FromArgs(LaunchArgs.Parse(new[] { "--port=7880", "--rooms=7881-7889", "--content=" + watch, "--watch=" + watch, "--update-from=owner/repo" }), false, p => p);
            var old = BuildInstaller.Prepare(watch, "", false, 1, d => false, _ => { }, _ => { });
            Assert.AreEqual("0.31.0", old.Version);
            Assert.AreEqual(Manager.Ok, m.Setup(cfg, p => true, p => true, old));
            bool restart = false;
            m.RestartRequested += () => restart = true;
            m.Tick(1.0);
            var rel = new GdDict<string, object?>
            {
                ["tag_name"] = "v0.32.0", ["body"] = "Content version `0.32.0`",
                ["assets"] = new List<object?> { new GdDict<string, object?> { ["name"] = ReleaseZip.ServerAsset(false), ["browser_download_url"] = "https://example.invalid/s.zip", ["digest"] = "sha256:" + sha } },
            };
            var check = http.Jobs.Single();
            check.Code = 200;
            check.Body = Encoding.UTF8.GetBytes(GdJson.Stringify(rel));
            check.Done = true;
            m.Tick(0.1);
            var dl = http.Jobs[1];
            Assert.AreEqual(watch + ".download", dl.ToFile);
            File.Copy(newZip, dl.ToFile);
            dl.Code = 200;
            dl.Done = true;
            m.Tick(0.1);
            Assert.AreEqual("installed server build 0.32.0; restarting on it", m.UpdateStatus);
            m.Tick(0.1);
            Assert.IsTrue(restart);
            var next = BuildInstaller.Prepare(watch, "", false, 2, d => false, _ => { }, _ => { });
            Assert.AreEqual("", next.Error);
            Assert.AreEqual("0.32.0", next.Version, "the restarted manager runs the new build");
        }
    }
}
