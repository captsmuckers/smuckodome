using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace SmuckoDome.Editor
{
    /// <summary>
    /// P4-S-AUD-01: the sound banks stay where they are in the Godot tree (CONVENTIONS "Assets": never committed twice).
    /// On editor load and before a build this copies the repo's audio/&lt;event&gt;/*.ogg (the events, audio/music/ and
    /// music.txt) and games/&lt;id&gt;/*.ogg into the git-ignored Assets/External/Resources/Audio/ with the same names, and
    /// writes Audio/manifest.txt ("event|clip" per line; games' own sounds as "games/&lt;id&gt;|clip"), which the runtime
    /// (Game/Audio/AudioSystem) loads through Resources. Only changed files are copied (size + time).
    /// </summary>
    [InitializeOnLoad]
    public static class AssetSync
    {
        public const string Dest = "Assets/External/Resources/Audio";

        static AssetSync()
        {
            try
            {
                if (Sync() > 0)
                    AssetDatabase.Refresh();
            }
            catch (Exception e)
            {
                Debug.LogWarning("AssetSync: " + e.Message);
            }
        }

        /// <summary>The Godot project's root (port/unity/../..).</summary>
        public static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));

        /// <summary>Copy what changed and rewrite the manifest. Returns how many files were copied.</summary>
        public static int Sync()
        {
            string root = RepoRoot;
            string src = Path.Combine(root, "audio");
            string dest = Path.GetFullPath(Path.Combine(Application.dataPath, "..", Dest));
            if (!Directory.Exists(src))
                return 0;
            int copied = 0;
            var manifest = new StringBuilder();
            foreach (var dir in SortedDirs(src))
            {
                string ev = Path.GetFileName(dir);
                foreach (var f in SortedFiles(dir, "*.ogg"))
                {
                    copied += Copy(f, Path.Combine(dest, ev, Path.GetFileName(f)));
                    manifest.Append(ev).Append('|').Append(Path.GetFileNameWithoutExtension(f)).Append('\n');
                }
            }
            string mt = Path.Combine(src, "music.txt");
            if (File.Exists(mt))
                copied += Copy(mt, Path.Combine(dest, "music.txt"));
            string games = Path.Combine(root, "games");
            if (Directory.Exists(games))
                foreach (var g in SortedDirs(games))
                    foreach (var f in SortedFiles(g, "*.ogg"))
                    {
                        string id = Path.GetFileName(g);
                        copied += Copy(f, Path.Combine(dest, "games", id, Path.GetFileName(f)));
                        manifest.Append("games/").Append(id).Append('|').Append(Path.GetFileNameWithoutExtension(f)).Append('\n');
                    }
            string mf = Path.Combine(dest, "manifest.txt");
            string text = manifest.ToString();
            if (!File.Exists(mf) || File.ReadAllText(mf) != text)
            {
                Directory.CreateDirectory(dest);
                File.WriteAllText(mf, text);
                copied++;
            }
            return copied;
        }

        static List<string> SortedDirs(string d)
        {
            var l = new List<string>(Directory.GetDirectories(d));
            l.Sort(StringComparer.Ordinal);
            return l;
        }

        static List<string> SortedFiles(string d, string pat)
        {
            var l = new List<string>(Directory.GetFiles(d, pat));
            l.Sort(StringComparer.Ordinal);
            return l;
        }

        static int Copy(string from, string to)
        {
            var fi = new FileInfo(from);
            var ti = new FileInfo(to);
            if (ti.Exists && ti.Length == fi.Length && ti.LastWriteTimeUtc >= fi.LastWriteTimeUtc)
                return 0;
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.Copy(from, to, true);
            File.SetLastWriteTimeUtc(to, fi.LastWriteTimeUtc);
            return 1;
        }
    }
}
