using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.RoomManager
{
    /// <summary>The room build the manager runs: where it is, its executable, its version (Boot.content_version()), or
    /// why it can't be used.</summary>
    public sealed class ServerBuild
    {
        public string Dir = "";
        public string Exe = "";
        public string Version = "dev";
        public string Error = "";
    }

    /// <summary>
    /// Replaces the Godot content-pack handling (boot.gd:27-43 + start-server.bat:26-29: "run from a private copy so
    /// content.pck can be replaced while lobbies are running"). --content is the Unity dedicated server build: a folder,
    /// or the release zip. A zip is unpacked into run/build-STAMP/ next to it, so an update can replace the zip (and the
    /// next manager unpack it) while lobbies keep running from the old folder. Old run/build-* folders are deleted once
    /// no process runs from them. The version is the build's version.txt (written by the Unity build script; "dev" when
    /// missing), as Godot read res://version.txt from the pack.
    /// </summary>
    public static class BuildInstaller
    {
        public const string RunPrefix = "build-";

        /// <param name="content">--content (absolute).</param>
        /// <param name="roomExe">--room-exe: "" = the default name; relative = inside the build folder.</param>
        /// <param name="stamp">unique folder suffix (the program passes unix milliseconds).</param>
        /// <param name="dirInUse">true when a running process has its executable or working folder under that folder.</param>
        /// <param name="makeExecutable">chmod +x (Linux); nothing on Windows.</param>
        public static ServerBuild Prepare(string content, string roomExe, bool windows, long stamp, Func<string, bool> dirInUse,
            Action<string> makeExecutable, Action<string> log)
        {
            var b = new ServerBuild();
            try
            {
                string root;
                if (Directory.Exists(content))
                    root = content;
                else if (File.Exists(content))
                {
                    string run = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(content)) ?? ".", "run");
                    Directory.CreateDirectory(run);
                    string dest = Path.Combine(run, RunPrefix + GdFormat.Str(stamp));
                    if (Directory.Exists(dest))
                        Directory.Delete(dest, true);
                    ZipFile.ExtractToDirectory(content, dest);
                    root = SingleFolder(dest);
                    Cleanup(run, dest, dirInUse, log);
                }
                else
                {
                    b.Error = "missing";
                    return b;
                }
                b.Dir = root;
                string exe = roomExe == "" ? ManagerConfig.DefaultExe(windows) : roomExe;
                b.Exe = Path.IsPathRooted(exe) ? exe : Path.Combine(root, exe);
                if (!File.Exists(b.Exe))
                {
                    b.Error = "no " + Path.GetFileName(b.Exe) + " in it";
                    return b;
                }
                makeExecutable(b.Exe);
                string vt = Path.Combine(root, "version.txt");
                if (File.Exists(vt))
                {
                    string v = GdStrings.StripEdges(File.ReadAllText(vt));
                    if (v != "")
                        b.Version = v;
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is InvalidDataException || e is NotSupportedException)
            {
                b.Error = e.Message;
            }
            return b;
        }

        /// <summary>A zip whose only entry at the top is one folder holds the build in that folder.</summary>
        static string SingleFolder(string dir)
        {
            var dirs = Directory.GetDirectories(dir);
            var files = Directory.GetFiles(dir);
            return dirs.Length == 1 && files.Length == 0 ? dirs[0] : dir;
        }

        /// <summary>Deletes run/build-* folders other than <paramref name="keep"/> that no process uses. On Windows a
        /// folder with a running exe can't be renamed, so it is renamed away first and only then deleted (a half-deleted
        /// build of a running room is never left behind).</summary>
        public static List<string> Cleanup(string run, string keep, Func<string, bool> dirInUse, Action<string> log)
        {
            var gone = new List<string>();
            var dirs = new List<string>(Directory.GetDirectories(run));
            GdSort.Natural(dirs);
            foreach (var d in dirs)
            {
                string name = Path.GetFileName(d);
                if (!name.StartsWith(RunPrefix, StringComparison.Ordinal) || Path.GetFullPath(d) == Path.GetFullPath(keep))
                    continue;
                if (dirInUse(d))
                    continue;
                string trash = Path.Combine(run, "old-" + name);
                try
                {
                    Directory.Move(d, trash);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    continue;   // still in use (Windows)
                }
                try
                {
                    Directory.Delete(trash, true);
                    gone.Add(name);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    log("Couldn't delete old build " + trash + ": " + e.Message);
                }
            }
            foreach (var d in Directory.GetDirectories(run))
            {
                if (!Path.GetFileName(d).StartsWith("old-", StringComparison.Ordinal))
                    continue;
                try { Directory.Delete(d, true); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
            }
            return gone;
        }
    }
}
