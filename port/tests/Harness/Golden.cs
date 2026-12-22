// Golden-data harness: loads port/golden/<area>/<case>.json (written by tools/port_export.sh from the Godot
// build) and compares C# results against it. See port/HARNESS.md.
//
//   [Test] public void Totals() => Golden.Run("blackjack", "totals", item => {
//       var cards = item.In.IntList("cards");
//       return new { total = BlackjackRules.Points(cards) };     // names must match the "out" keys
//   });
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using NUnit.Framework;

namespace SmuckoDome.Core.Tests.Harness
{
    /// <summary>One golden item: an id, the inputs ("in") and the results Godot produced ("out").</summary>
    public sealed class GoldenItem
    {
        public string File = "";
        public int Index;
        public string Id = "";
        public JsonElement In;
        public JsonElement Out;

        /// <summary>"blackjack/totals.json item #12 id=\"A6\"": put this in any message you write yourself.</summary>
        public string Where => $"{File} item #{Index} id=\"{Id}\"";
    }

    public static class Golden
    {
        /// <summary>port/golden. Override with the SMUCKO_GOLDEN environment variable.</summary>
        public static string Dir
        {
            get
            {
                var env = Environment.GetEnvironmentVariable("SMUCKO_GOLDEN");
                if (!string.IsNullOrEmpty(env))
                    return env!;
                var attr = typeof(Golden).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                    .FirstOrDefault(a => a.Key == "GoldenDir");
                return attr?.Value ?? Path.GetFullPath("../golden");
            }
        }

        static readonly Dictionary<string, List<GoldenItem>> Cache = new Dictionary<string, List<GoldenItem>>();

        /// <summary>All items of port/golden/{area}/{caseName}.json.</summary>
        public static List<GoldenItem> Items(string area, string caseName)
        {
            string rel = area + "/" + caseName + ".json";
            lock (Cache)
            {
                if (Cache.TryGetValue(rel, out var hit))
                    return hit;
                string path = Path.Combine(Dir, area, caseName + ".json");
                if (!System.IO.File.Exists(path))
                    Assert.Fail($"GOLDEN FILE MISSING: {path}\n  Add the case to tools/port_export/{area}.gd and run tools/port_export.sh {area}");
                var doc = JsonDocument.Parse(System.IO.File.ReadAllText(path));
                var list = new List<GoldenItem>();
                int i = 0;
                foreach (var el in doc.RootElement.GetProperty("items").EnumerateArray())
                {
                    list.Add(new GoldenItem
                    {
                        File = rel,
                        Index = i,
                        Id = el.TryGetProperty("id", out var id) ? id.ToString() : i.ToString(),
                        In = el.GetProperty("in"),
                        Out = el.GetProperty("out"),
                    });
                    i++;
                }
                if (list.Count == 0)
                    Assert.Fail($"GOLDEN FILE EMPTY: {path}");
                Cache[rel] = list;
                return list;
            }
        }

        /// <summary>
        /// The usual test: for every item, call compute(item) and compare what it returns with item.Out.
        /// Fails with the first difference (file, item, path, expected, got, inputs) and how many items differ.
        /// An exception inside compute counts as a difference for that item.
        /// </summary>
        public static void Run(string area, string caseName, Func<GoldenItem, object?> compute, Tol? tol = null, Func<GoldenItem, bool>? skip = null,
            (string Old, string New)[]? names = null)
        {
            var t = tol ?? Tol.Default;
            var items = Items(area, caseName);
            if (skip != null)
                items = items.FindAll(i => !skip(i));   // (items the port left behind on purpose: say why at the call)
            if (names != null)   // (things renamed since the recording: Renamed.cs)
                items = items.ConvertAll(i => new GoldenItem { File = i.File, Index = i.Index, Id = i.Id, In = i.In, Out = Renamed.Read(i.Out, names) });
            string? first = null;
            int bad = 0;
            foreach (var item in items)
            {
                string? diff;
                try
                {
                    diff = Compare.First(item.Out, compute(item), "out", t);
                }
                catch (Exception e) when (!(e is AssertionException))
                {
                    diff = $"compute threw {e.GetType().Name}: {e.Message}\n  {FirstStackLine(e)}";
                }
                if (diff != null)
                {
                    bad++;
                    first ??= Report(item, diff);
                }
            }
            if (first != null)
                Assert.Fail($"{bad} of {items.Count} items differ in {area}/{caseName}.json. First one:\n{first}");
        }

        /// <summary>Compare one value against item.Out (path "" = all of it, "draws" or "a.b[3]" = a part).</summary>
        public static void Check(GoldenItem item, object? actual, string path = "", Tol? tol = null)
        {
            var expected = Select(item.Out, path);
            var diff = Compare.First(expected, actual, path == "" ? "out" : "out." + path, tol ?? Tol.Default);
            if (diff != null)
                Assert.Fail(Report(item, diff));
        }

        /// <summary>Walk "a.b[3].c" inside a JSON element.</summary>
        public static JsonElement Select(JsonElement root, string path)
        {
            var el = root;
            if (string.IsNullOrEmpty(path))
                return el;
            foreach (var part in path.Replace("[", ".[").Split(new[] { '.' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (part.StartsWith("["))
                    el = el[int.Parse(part.Trim('[', ']'))];
                else
                    el = el.GetProperty(part);
            }
            return el;
        }

        static string Report(GoldenItem item, string diff)
        {
            string input = item.In.GetRawText();
            if (input.Length > 400)
                input = input.Substring(0, 400) + " ...(" + input.Length + " chars)";
            return $"GOLDEN MISMATCH {item.Where}\n  {diff}\n  input: {input}";
        }

        static string FirstStackLine(Exception e)
        {
            var st = e.StackTrace ?? "";
            var line = st.Split('\n').FirstOrDefault(l => l.Contains(".cs:")) ?? st.Split('\n').FirstOrDefault() ?? "";
            return line.Trim();
        }
    }
}
