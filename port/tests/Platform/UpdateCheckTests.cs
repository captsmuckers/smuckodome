// P4-S-RM-04 pure part: the client's update check (owner answer 2) -> port/core/Platform/UpdateCheck.cs + Versions.cs.
// Version order is Godot's directory.gd _ver_key (golden roommanager/versions also runs through RoomText -> Versions).
// The Linux restart script is run for real on a temp install folder: it waits for the game's pid, copies the new build
// over it and starts the new executable.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using NUnit.Framework;
using SmuckoDome.Core.Platform;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Platform
{
    public class UpdateCheckTests
    {
        [Test]
        public void VersionsGolden() => Golden.Run("roommanager", "versions", item =>
        {
            string v = item.In.Str("v");
            var newer = item.In.StrList("others").Select(b => Versions.IsNewer(v, b)).ToList();
            return new { key = Versions.Key(v), newer };
        });

        const string Asset = "SmuckoDome-linux-x64.zip";

        static string Release(string tag, string body, params (string Name, string Url, string Digest)[] assets)
        {
            string a = string.Join(",", assets.Select(x => $"{{\"name\":\"{x.Name}\",\"browser_download_url\":\"{x.Url}\",\"digest\":\"{x.Digest}\"}}"));
            return $"{{\"tag_name\":\"{tag}\",\"body\":\"{body}\",\"assets\":[{a}]}}";
        }

        static readonly string Newer = Release("v0.32.0", "Fixes.\\n\\nContent version `0.32.0`",
            ("SmuckoDomeServer-linux-x64.zip", "https://x/s.zip", "sha256:aa"),
            (Asset, "https://x/c.zip", "sha256:ABCDEF"),
            ("SmuckoDome-windows-x64.zip", "https://x/w.zip", ""));

        [Test]
        public void OffersANewerClient()
        {
            var d = UpdateCheck.Decide(Newer, "0.31.0", Asset);
            Assert.IsNotNull(d.Offer, d.Reason);
            Assert.AreEqual("0.32.0", d.Offer!.Version);
            Assert.AreEqual("v0.32.0", d.Offer.Tag);
            Assert.AreEqual("https://x/c.zip", d.Offer.Url);
            Assert.AreEqual("abcdef", d.Offer.Sha256);
            var w = UpdateCheck.Decide(Newer, "0.31.0", UpdateCheck.ClientAsset(true));
            Assert.AreEqual("https://x/w.zip", w.Offer!.Url);
            Assert.AreEqual("", w.Offer.Sha256);
            Assert.IsNotNull(UpdateCheck.Decide(Newer, "0.32.0-rc.1", Asset).Offer, "a pre-release of the same version is older");
        }

        [Test]
        public void NoOfferCases()
        {
            Assert.AreEqual("up to date (0.32.0)", UpdateCheck.Decide(Newer, "0.32.0", Asset).Reason);
            Assert.AreEqual("GitHub has 0.32.0, this is 0.33.1; keeping it", UpdateCheck.Decide(Newer, "0.33.1", Asset).Reason);
            Assert.AreEqual("this build is 'dev': no updates", UpdateCheck.Decide(Newer, "dev", Asset).Reason);
            Assert.IsNull(UpdateCheck.Decide(Newer, "dev", Asset).Offer);
            Assert.AreEqual("release v0.32.0 has no SmuckoDome-mac.zip", UpdateCheck.Decide(Newer, "0.31.0", "SmuckoDome-mac.zip").Reason);
            Assert.AreEqual("unreadable reply from GitHub", UpdateCheck.Decide("<html>rate limited</html>", "0.31.0", Asset).Reason);
            // no "Content version" line: the tag is the version
            var tagOnly = Release("v0.40.0", "notes", (Asset, "https://x/c.zip", ""));
            Assert.AreEqual("0.40.0", UpdateCheck.Decide(tagOnly, "0.31.0", Asset).Offer!.Version);
            var noUrl = Release("v0.40.0", "notes", (Asset, "", ""));
            Assert.IsNull(UpdateCheck.Decide(noUrl, "0.31.0", Asset).Offer);
        }

        [Test]
        public void UrlsAndAssets()
        {
            Assert.AreEqual("https://api.github.com/repos/captsmuckers/smuckodome/releases/latest", UpdateCheck.LatestUrl(UpdateCheck.DefaultRepo));
            Assert.AreEqual("SmuckoDome-windows-x64.zip", UpdateCheck.ClientAsset(true));
            Assert.AreEqual("SmuckoDome-linux-x64.zip", UpdateCheck.ClientAsset(false));
            Assert.AreEqual("/u/v/SmuckoDome", UpdateCheck.Root("/u/v/", new[] { "SmuckoDome" }, true));
            Assert.AreEqual("/u/v", UpdateCheck.Root("/u/v", new[] { "SmuckoDome.x86_64", "version.txt" }, false));
        }

        [Test]
        public void WindowsScriptWaitsCopiesAndRestarts()
        {
            string s = UpdateCheck.RestartScript(true, 4242, "C:/Games/SmuckoDome/update/0.32.0", "C:/Games/SmuckoDome", "SmuckoDome.exe");
            StringAssert.Contains("tasklist /FI \"PID eq 4242\"", s);
            StringAssert.Contains("xcopy /E /Y /Q /I \"C:\\Games\\SmuckoDome\\update\\0.32.0\\*\" \"C:\\Games\\SmuckoDome\\\"", s);
            StringAssert.Contains("start \"\" /D \"C:\\Games\\SmuckoDome\" \"C:\\Games\\SmuckoDome\\SmuckoDome.exe\"", s);
            Assert.IsTrue(s.Contains("\r\n"));
        }

        [Test]
        public void LinuxScriptReplacesTheGameOnRestart()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                Assert.Ignore("sh script");
            string root = Path.Combine(Path.GetTempPath(), "smucko_upd_" + Guid.NewGuid().ToString("N"));
            string inst = Path.Combine(root, "it's here");   // (a quote in the path)
            string nb = Path.Combine(inst, "update", "0.32.0");
            try
            {
                Directory.CreateDirectory(nb);
                File.WriteAllText(Path.Combine(inst, "version.txt"), "0.31.0\n");
                File.WriteAllText(Path.Combine(inst, "SmuckoDome.x86_64"), "#!/bin/sh\necho old > started.txt\n");
                File.WriteAllText(Path.Combine(inst, "keep.txt"), "settings");
                File.WriteAllText(Path.Combine(nb, "version.txt"), "0.32.0\n");
                File.WriteAllText(Path.Combine(nb, "SmuckoDome.x86_64"), "#!/bin/sh\necho new \"$@\" > started.txt\n");
                Directory.CreateDirectory(Path.Combine(nb, "SmuckoDome_Data"));
                File.WriteAllText(Path.Combine(nb, "SmuckoDome_Data", "data.bin"), "x");
                // the "game": a process that ends a moment after the script starts
                var game = Process.Start(new ProcessStartInfo("sleep", "0.6") { UseShellExecute = false })!;
                string script = Path.Combine(root, "apply-update.sh");
                File.WriteAllText(script, UpdateCheck.RestartScript(false, game.Id, nb, inst, "SmuckoDome.x86_64"));
                var sw = Stopwatch.StartNew();
                var p = Process.Start(new ProcessStartInfo("sh", $"\"{script}\"") { UseShellExecute = false })!;
                Assert.IsTrue(p.WaitForExit(10000), "script finished");
                Assert.AreEqual(0, p.ExitCode);
                Assert.That(sw.ElapsedMilliseconds, Is.GreaterThan(400), "it waited for the game to end");
                Assert.AreEqual("0.32.0", File.ReadAllText(Path.Combine(inst, "version.txt")).Trim());
                Assert.AreEqual("x", File.ReadAllText(Path.Combine(inst, "SmuckoDome_Data", "data.bin")));
                Assert.AreEqual("settings", File.ReadAllText(Path.Combine(inst, "keep.txt")), "other files stay");
                Assert.IsFalse(Directory.Exists(nb), "the unpacked copy is gone");
                Assert.AreEqual("new", File.ReadAllText(Path.Combine(inst, "started.txt")).Trim(), "the new build was started");
                game.WaitForExit();
            }
            finally
            {
                if (Directory.Exists(root))
                    Directory.Delete(root, true);
            }
        }
    }
}
