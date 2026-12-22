using System;
using System.Globalization;
using System.IO;
using SmuckoDome.Core.Platform;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SmuckoDome.Editor
{
    /// <summary>
    /// Headless builds for the VM (Unity 6000.3.30f1, run as
    /// <c>Unity -batchmode -nographics -quit -projectPath port/unity -executeMethod SmuckoDome.Editor.BuildScripts.LinuxServer -logFile -</c>).
    /// Targets: Windows and Linux clients, Windows and Linux dedicated servers (Unity's Dedicated Server build profile:
    /// StandaloneBuildSubtarget.Server), and the Docker image built from the Linux server output (port/docker/, phase 2).
    /// Scripting backend: Mono for Windows (IL2CPP for Windows needs a Windows host; the VM is Linux). Linux may use
    /// IL2CPP later; start with Mono everywhere so client and server run the same code paths.
    /// Output under port/unity/Builds/&lt;target&gt;/ (git-ignored). Claude, phase 0/2.
    /// </summary>
    public static class BuildScripts
    {
        const string Scene = "Assets/SmuckoDome/Scenes/Boot.unity";

        public static void WindowsClient() => Exit(Build("WindowsClient", BuildTarget.StandaloneWindows64, false, "SmuckoDome.exe"));
        public static void LinuxClient() => Exit(Build("LinuxClient", BuildTarget.StandaloneLinux64, false, "SmuckoDome.x86_64"));
        public static void WindowsServer() => Exit(Build("WindowsServer", BuildTarget.StandaloneWindows64, true, "SmuckoDomeServer.exe"));
        public static void LinuxServer() => Exit(Build("LinuxServer", BuildTarget.StandaloneLinux64, true, "SmuckoDomeServer.x86_64"));

        /// <summary>All four, stopping at the first failure (exit code 1 for CI).</summary>
        public static void All()
        {
            bool ok = Build("LinuxServer", BuildTarget.StandaloneLinux64, true, "SmuckoDomeServer.x86_64")
                && Build("LinuxClient", BuildTarget.StandaloneLinux64, false, "SmuckoDome.x86_64")
                && Build("WindowsServer", BuildTarget.StandaloneWindows64, true, "SmuckoDomeServer.exe")
                && Build("WindowsClient", BuildTarget.StandaloneWindows64, false, "SmuckoDome.exe");
            Exit(ok);
        }

        /// <summary>One player build into Builds/&lt;dir&gt;/ (Mono; a server is the Dedicated Server subtarget).</summary>
        public static bool Build(string dir, BuildTarget target, bool server, string exe)
        {
            string wrong = server ? "" : SetupCheck.Problem();
            if (wrong != "")
            {
                Debug.LogError("BUILD " + dir + ": refused. " + wrong);
                return false;
            }
            var group = BuildPipeline.GetBuildTargetGroup(target);
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.FromBuildTargetGroup(group), ScriptingImplementation.Mono2x);
            if (server)
                PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Server, ScriptingImplementation.Mono2x);
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { Scene },
                target = target,
                targetGroup = group,
                subtarget = (int)(server ? StandaloneBuildSubtarget.Server : StandaloneBuildSubtarget.Player),
                locationPathName = Path.Combine("Builds", dir, exe),
                options = BuildOptions.CompressWithLz4HC,   // (3.1 GB becomes 1; it starts as fast: 4.2 s to the yard, 6.4 s to a race, cold)
            };
            if (AssetSync.Sync() > 0)   // (P4-S-AUD-01: the sound banks are in the build)
                AssetDatabase.Refresh();
            var report = BuildPipeline.BuildPlayer(opts);
            var sum = report.summary;
            if (sum.result == BuildResult.Succeeded)
                ShipBartender(dir, exe);
            Debug.Log(string.Format(CultureInfo.InvariantCulture, "BUILD {0}: {1}, {2} errors, {3:0.0} MB, {4:0.0} s -> {5}",
                dir, sum.result, sum.totalErrors, sum.totalSize / 1048576.0, sum.totalTime.TotalSeconds, sum.outputPath));
            return sum.result == BuildResult.Succeeded;
        }

        /// <summary>Lilith's shipped files (tools/bartender: the sidecar manifest, her public persona, the lip-sync map) into
        /// the build's StreamingAssets/bartender, where the server's HostBrain looks first. No models, no audio: those are
        /// per-user installs (tools/bartender/install.sh / install.ps1).</summary>
        static void ShipBartender(string dir, string exe)
        {
            string src = Path.GetFullPath(Path.Combine("..", "..", "tools", "bartender"));
            string dst = Path.Combine("Builds", dir, Path.GetFileNameWithoutExtension(exe) + "_Data", "StreamingAssets", "bartender");
            if (!Directory.Exists(src))
                return;
            Directory.CreateDirectory(dst);
            foreach (var f in new[] { "manifest.tsv", "persona.json", "rhubarb_to_arkit.json" })
                if (File.Exists(Path.Combine(src, f)))
                    File.Copy(Path.Combine(src, f), Path.Combine(dst, f), true);
        }

        // ------------------------------------------------------------------ release zips (P4-S-RM-05)

        /// <summary>Build then zip for a GitHub release (port/roommanager/README.md "Updates"): Builds/Release/
        /// SmuckoDomeServer-&lt;os&gt;-x64.zip (the room manager's --content and auto-update) and SmuckoDome-&lt;os&gt;-x64.zip
        /// (the client updater), each with version.txt. The version: <c>-releaseVersion X.Y.Z</c> after the Unity flags,
        /// else the SMUCKO_VERSION environment variable, else "dev" (a dev build never updates and matches every server).
        /// The release notes still need the line "Content version `X.Y.Z`".</summary>
        public static void LinuxServerZip() => Exit(BuildAndZip("LinuxServer", BuildTarget.StandaloneLinux64, true));
        public static void WindowsServerZip() => Exit(BuildAndZip("WindowsServer", BuildTarget.StandaloneWindows64, true));
        public static void LinuxClientZip() => Exit(BuildAndZip("LinuxClient", BuildTarget.StandaloneLinux64, false));
        public static void WindowsClientZip() => Exit(BuildAndZip("WindowsClient", BuildTarget.StandaloneWindows64, false));

        /// <summary>All four release zips, stopping at the first failure.</summary>
        public static void ReleaseZips()
        {
            Exit(BuildAndZip("LinuxServer", BuildTarget.StandaloneLinux64, true)
                && BuildAndZip("LinuxClient", BuildTarget.StandaloneLinux64, false)
                && BuildAndZip("WindowsServer", BuildTarget.StandaloneWindows64, true)
                && BuildAndZip("WindowsClient", BuildTarget.StandaloneWindows64, false));
        }

        /// <summary>-releaseVersion X / SMUCKO_VERSION / "dev".</summary>
        public static string ReleaseVersion()
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < a.Length; i++)
                if (a[i] == "-releaseVersion" && a[i + 1].Trim() != "")
                    return a[i + 1].Trim();
            string env = Environment.GetEnvironmentVariable("SMUCKO_VERSION") ?? "";
            return env.Trim() != "" ? env.Trim() : "dev";
        }

        static bool BuildAndZip(string dir, BuildTarget target, bool server)
        {
            bool windows = target == BuildTarget.StandaloneWindows64;
            string exe = server ? (windows ? ReleaseZip.ServerExeWindows : ReleaseZip.ServerExeLinux) : (windows ? ReleaseZip.ClientExeWindows : ReleaseZip.ClientExeLinux);
            string version = ReleaseVersion();
            string keep = PlayerSettings.bundleVersion;
            PlayerSettings.bundleVersion = version;
            bool built;
            try { built = Build(dir, target, server, exe); }
            finally { PlayerSettings.bundleVersion = keep; }   // (ProjectSettings.asset stays as committed)
            if (!built)
                return false;
            try
            {
                string zip = ZipBuild(Path.Combine("Builds", dir), server, windows, version);
                Debug.Log(string.Format(CultureInfo.InvariantCulture, "ZIP {0}: {1} ({2:0.0} MB, version {3})", dir, zip, new FileInfo(zip).Length / 1048576.0, version));
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogError("ZIP " + dir + " failed: " + e.Message);
                return false;
            }
        }

        /// <summary>Zip an existing build folder to Builds/Release/&lt;asset&gt; (next to <paramref name="buildDir"/>'s
        /// parent): the server at the zip's root, the client inside one folder "SmuckoDome". Returns the zip path.</summary>
        public static string ZipBuild(string buildDir, bool server, bool windows, string version)
        {
            string exe = server ? (windows ? ReleaseZip.ServerExeWindows : ReleaseZip.ServerExeLinux) : (windows ? ReleaseZip.ClientExeWindows : ReleaseZip.ClientExeLinux);
            string asset = server ? ReleaseZip.ServerAsset(windows) : ReleaseZip.ClientAsset(windows);
            string outDir = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(buildDir).TrimEnd('/', '\\')) ?? ".", "Release");
            string zip = Path.Combine(outDir, asset);
            ReleaseZip.Pack(buildDir, zip, version, exe, server ? "" : ReleaseZip.ClientFolder);
            return zip;
        }

        static void Exit(bool ok)
        {
            if (Application.isBatchMode)
                EditorApplication.Exit(ok ? 0 : 1);
        }
    }
}
