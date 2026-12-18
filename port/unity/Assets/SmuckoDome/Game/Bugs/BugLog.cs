using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace SmuckoDome.Game.Bugs
{
    /// <summary>
    /// scripts/bug_log.gd: the last lines this process logged and the last errors it hit, for bug reports (Unity's log
    /// callback; any thread, so it locks), and the report files (one JSON line per report).
    /// </summary>
    public static class BugLog
    {
        public const int Keep = 120;
        public const int KeepErr = 20;
        static readonly List<string> _lines = new List<string>(), _errs = new List<string>();
        static readonly object _lock = new object();
        static bool _on;

        /// <summary>Start capturing (idempotent).</summary>
        public static void Install()
        {
            if (_on)
                return;
            _on = true;
            Application.logMessageReceivedThreaded += OnLog;
        }

        static void Push(List<string> a, string line, int keep)
        {
            a.Add(line.Length > 400 ? line.Substring(0, 400) : line);
            if (a.Count > keep)
                a.RemoveAt(0);
        }

        /// <summary>bug_log.gd _log_message / _log_error: each line kept; errors and exceptions also as errors (a warning
        /// isn't one).</summary>
        public static void OnLog(string msg, string stack, LogType type)
        {
            string s = (msg ?? "").TrimEnd();
            if (s == "")
                return;
            lock (_lock)
            {
                bool err = type == LogType.Error || type == LogType.Exception || type == LogType.Assert;
                string kind = type == LogType.Exception ? "SCRIPT ERROR: " : err ? "ERROR: " : type == LogType.Warning ? "WARNING: " : "";
                var parts = s.Split('\n');
                for (int i = 0; i < parts.Length; i++)
                    Push(_lines, (i == 0 ? kind : "") + parts[i], Keep);
                if (err)
                    Push(_errs, kind + parts[0], KeepErr);
            }
        }

        public static List<object?> Recent(int n)
        {
            lock (_lock)
                return new List<object?>(_lines.GetRange(Mathf.Max(0, _lines.Count - n), Mathf.Min(n, _lines.Count)));
        }

        public static List<object?> Errors(int n)
        {
            lock (_lock)
                return new List<object?>(_errs.GetRange(Mathf.Max(0, _errs.Count - n), Mathf.Min(n, _errs.Count)));
        }

        /// <summary>Tests: forget what was captured.</summary>
        public static void Clear()
        {
            lock (_lock)
            {
                _lines.Clear();
                _errs.Clear();
            }
        }

        /// <summary>bug_log.gd:78-86 append_line.</summary>
        public static bool AppendLine(string path, string line)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.AppendAllText(path, line + "\n", new UTF8Encoding(false));
                return true;
            }
            catch (IOException)
            {
                Debug.LogWarning("Can't write bug report to " + path);
                return false;
            }
        }

        /// <summary>bug_log.gd:89-99 count_lines: the non-blank lines.</summary>
        public static int CountLines(string path)
        {
            if (!File.Exists(path))
                return 0;
            int n = 0;
            foreach (var l in File.ReadLines(path))
                if (l.Trim() != "")
                    n++;
            return n;
        }
    }
}
