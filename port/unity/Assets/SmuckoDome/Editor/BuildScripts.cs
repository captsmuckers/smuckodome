using System;
using UnityEditor;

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
        public static void WindowsClient() => throw new NotImplementedException();
        public static void LinuxClient() => throw new NotImplementedException();
        public static void WindowsServer() => throw new NotImplementedException();
        public static void LinuxServer() => throw new NotImplementedException();
        /// <summary>All four, stopping at the first failure (exit code 1 for CI).</summary>
        public static void All() => throw new NotImplementedException();
    }
}
