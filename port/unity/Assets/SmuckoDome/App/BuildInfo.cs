using System.IO;
using UnityEngine;

namespace SmuckoDome.App
{
    /// <summary>
    /// Boot.content_version() for the Unity build: the version.txt that BuildScripts writes next to the executable
    /// (P4-S-RM-05; the room manager reads the same file from the server zip). "dev" when there is none (the editor, a
    /// hand-made build): "dev" matches every version (net.gd:250).
    /// </summary>
    public static class BuildInfo
    {
        static string? _version;

        public static string Version
        {
            get
            {
                if (_version == null)
                    _version = Read(Application.isEditor ? "" : Path.GetDirectoryName(Application.dataPath) ?? "");
                return _version;
            }
        }

        /// <summary>The trimmed first line of DIR/version.txt, or "dev".</summary>
        public static string Read(string dir)
        {
            if (dir == "")
                return "dev";
            try
            {
                string f = Path.Combine(dir, "version.txt");
                if (!File.Exists(f))
                    return "dev";
                string v = File.ReadAllText(f).Trim();
                int nl = v.IndexOf('\n');
                if (nl >= 0)
                    v = v.Substring(0, nl).Trim();
                return v == "" ? "dev" : v;
            }
            catch (IOException) { return "dev"; }
            catch (System.UnauthorizedAccessException) { return "dev"; }
        }

        /// <summary>The folder the game runs from (the executable's folder; the project folder in the editor).</summary>
        public static string InstallDir => Path.GetDirectoryName(Application.dataPath) ?? ".";
    }
}
