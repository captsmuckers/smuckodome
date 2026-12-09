using System.Globalization;
using System.IO;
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
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(opts);
            var sum = report.summary;
            Debug.Log(string.Format(CultureInfo.InvariantCulture, "BUILD {0}: {1}, {2} errors, {3:0.0} MB, {4:0.0} s -> {5}",
                dir, sum.result, sum.totalErrors, sum.totalSize / 1048576.0, sum.totalTime.TotalSeconds, sum.outputPath));
            return sum.result == BuildResult.Succeeded;
        }

        static void Exit(bool ok)
        {
            if (Application.isBatchMode)
                EditorApplication.Exit(ok ? 0 : 1);
        }
    }
}
