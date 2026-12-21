using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Platform;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// P4-S-RM-05 inside Unity: Editor BuildScripts.ZipBuild (reached by reflection: the editor assembly is not a
    /// reference of the PlayMode tests) zips a build folder into Builds/Release/&lt;asset&gt; with version.txt, under the
    /// names the room manager and the client updater install; BuildInfo reads the version back from the unpacked
    /// folder. port/tests/RoomManager/ReleaseZipTests feeds the same zips to the manager; tools/unity_rooms.sh does it
    /// with the real Unity build.
    /// </summary>
    public class ReleaseZipTests
    {
        static MethodInfo ZipBuild()
        {
            var t = Type.GetType("SmuckoDome.Editor.BuildScripts, SmuckoDome.Editor");
            Assert.IsNotNull(t, "editor assembly (PlayMode tests run in the editor)");
            return t!.GetMethod("ZipBuild", BindingFlags.Public | BindingFlags.Static)!;
        }

        [Test]
        public void ServerAndClientZipsHaveTheReleaseLayout()
        {
            string root = Path.Combine(Path.GetTempPath(), "smucko_rz_" + Guid.NewGuid().ToString("N"));
            try
            {
                string srv = Path.Combine(root, "Builds", "LinuxServer");
                Directory.CreateDirectory(Path.Combine(srv, "SmuckoDomeServer_Data"));
                File.WriteAllText(Path.Combine(srv, "SmuckoDomeServer.x86_64"), "elf");
                File.WriteAllText(Path.Combine(srv, "SmuckoDomeServer_Data", "globalgamemanagers"), "g");
                string cli = Path.Combine(root, "Builds", "WindowsClient");
                Directory.CreateDirectory(Path.Combine(cli, "SmuckoDome_Data"));
                File.WriteAllText(Path.Combine(cli, "SmuckoDome.exe"), "mz");
                File.WriteAllText(Path.Combine(cli, "SmuckoDome_Data", "level0"), "l");
                Directory.CreateDirectory(Path.Combine(cli, "SmuckoDome_BurstDebugInformation_DoNotShip"));
                File.WriteAllText(Path.Combine(cli, "SmuckoDome_BurstDebugInformation_DoNotShip", "a.pdb"), "p");

                var zb = ZipBuild();
                string sz = (string)zb.Invoke(null, new object[] { srv, true, false, "0.32.0" });
                string cz = (string)zb.Invoke(null, new object[] { cli, false, true, "0.32.0" });
                Assert.AreEqual(Path.Combine(root, "Builds", "Release", "SmuckoDomeServer-linux-x64.zip"), sz);
                Assert.AreEqual(Path.Combine(root, "Builds", "Release", "SmuckoDome-windows-x64.zip"), cz);
                using (var z = ZipFile.OpenRead(sz))
                    CollectionAssert.AreEquivalent(new[] { "SmuckoDomeServer.x86_64", "SmuckoDomeServer_Data/globalgamemanagers", "version.txt" }, z.Entries.Select(e => e.FullName));
                using (var z = ZipFile.OpenRead(cz))
                    CollectionAssert.AreEquivalent(new[] { "SmuckoDome/SmuckoDome.exe", "SmuckoDome/SmuckoDome_Data/level0", "SmuckoDome/version.txt" }, z.Entries.Select(e => e.FullName));
                string un = Path.Combine(root, "unpacked");
                ZipFile.ExtractToDirectory(cz, un);
                Assert.AreEqual("0.32.0", BuildInfo.Read(Path.Combine(un, "SmuckoDome")), "the client reads its version from the zip's version.txt");
                Assert.AreEqual(UpdateCheck.ClientAsset(true), Path.GetFileName(cz), "the updater downloads this name");
            }
            finally
            {
                if (Directory.Exists(root))
                    Directory.Delete(root, true);
            }
        }

        [Test]
        public void ReleaseVersionDefaultsToDev()
        {
            var t = Type.GetType("SmuckoDome.Editor.BuildScripts, SmuckoDome.Editor")!;
            string v = (string)t.GetMethod("ReleaseVersion")!.Invoke(null, null);
            string env = Environment.GetEnvironmentVariable("SMUCKO_VERSION") ?? "";
            Assert.AreEqual(env.Trim() != "" ? env.Trim() : "dev", v);
        }
    }
}
