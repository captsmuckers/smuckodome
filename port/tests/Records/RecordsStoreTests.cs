// scripts/records.gd -> port/core/Records/Records.cs (RecordsStore), against golden/records
// (tools/port_export/records.gd). Card L1-27. Files, clock and keys are in-memory fakes (nested below).
// The golden "t"/"when" stamps made during a sequence are written as NOW = 1800000000 (the fake clock).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Platform;
using SmuckoDome.Core.Records;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Records
{
    public class RecordsStoreTests
    {
        const long Now = 1800000000;

        sealed class MemFiles : IFiles
        {
            public readonly SortedDictionary<string, string> Map = new SortedDictionary<string, string>(StringComparer.Ordinal);
            public string? ReadOrNull(string path) => Map.TryGetValue(path, out var t) ? t : null;
            public void WriteAtomic(string path, string text)
            {
                Map[path] = text;
                Map.Remove(path + ".tmp");   // the real one writes path.tmp and swaps it in: no .tmp is left behind
            }
            public bool Exists(string path) => Map.ContainsKey(path);
            public void Delete(string path) => Map.Remove(path);
            public void MakeDir(string path) { }
            public string[] List(string dir)
            {
                string pre = dir.TrimEnd('/') + "/";
                return Map.Keys.Where(k => k.StartsWith(pre, StringComparison.Ordinal) && k.IndexOf('/', pre.Length) < 0)
                    .Select(k => k.Substring(pre.Length)).ToArray();
            }
        }

        sealed class FakeClock : IClock
        {
            public double UnixNow() => Now + 0.75;
            public long TicksMsec() => 123456;
            public int TimeZoneBiasMinutes() => 0;
        }

        sealed class FakeKeys : IRecordKeys
        {
            public readonly Dictionary<int, (string Key, string Name, bool Bot)> Live = new Dictionary<int, (string, string, bool)>();
            public string KeyOf(int pid) => Live.TryGetValue(pid, out var p) && !p.Bot ? p.Key : "";
            public string NameOf(int pid) => Live.TryGetValue(pid, out var p) ? p.Name : "";
        }

        static RecordStat ReadStat(JsonElement s)
        {
            var st = new RecordStat
            {
                Label = s.Str("label"), Fmt = s.Str("fmt"), Low = s.Bool("low"), Prefix = s.Str("prefix"),
                Suffix = s.Str("suffix"), Level = s.Str("level"),
            };
            foreach (var p in s.Get("names").EnumerateObject())
                st.Names[long.Parse(p.Name)] = p.Value.GetString()!;
            foreach (var p in s.Get("by").EnumerateObject())
                st.By[int.Parse(p.Name)] = p.Value.GetDouble();
            foreach (var p in s.Get("notes").EnumerateObject())
                st.Notes[int.Parse(p.Name)] = p.Value.GetString()!;
            return st;
        }

        static GdDict<string, RecordStat> ReadStats(JsonElement e)
        {
            var d = new GdDict<string, RecordStat>();
            foreach (var p in e.EnumerateObject())
                d[p.Name] = ReadStat(p.Value);
            return d;
        }

        static object SummaryOut(RecordsSummary s) => new
        {
            mode = s.Mode, level = s.Level, personal = s.Personal, server = s.Server, last_mvp = s.LastMvp,
        };

        [Test]
        public void CleanId() => Golden.Run("records", "clean_id", item => RecordsStore.CleanId(item.In.Str("s")));

        [Test]
        public void Ago() => Golden.Run("records", "ago", item => RecordsStore.Ago(item.In.Long("secs")));

        [Test]
        public void Fmt() => Golden.Run("records", "fmt", item =>
        {
            var d = item.In.Get("def");
            var def = new RecordStat();
            if (d.Has("fmt")) def.Fmt = d.Str("fmt");
            if (d.Has("prefix")) def.Prefix = d.Str("prefix");
            if (d.Has("suffix")) def.Suffix = d.Str("suffix");
            if (d.Has("names"))
                foreach (var p in d.Get("names").EnumerateObject())
                    def.Names[long.Parse(p.Name)] = p.Value.GetString()!;
            return RecordsStore.Fmt(def, item.In.Double("v"));
        });

        [Test]
        public void Sequences() => Golden.Run("records", "sequences", item =>
        {
            string mode = item.In.Str("mode");
            string mid = RecordsStore.CleanId(mode);
            var files = new MemFiles();
            foreach (var p in item.In.Get("files").EnumerateObject())
                files.Map["records/" + p.Name] = p.Value.GetString()!;
            var keys = new FakeKeys();
            foreach (var p in item.In.Get("players").EnumerateObject())
                keys.Live[int.Parse(p.Name)] = (p.Value.Str("key"), p.Value.Str("name"), p.Value.Bool("bot"));
            var store = new RecordsStore(files, new FakeClock(), keys, "");
            foreach (var op in item.In.List("ops"))
            {
                switch (op.Str(0))
                {
                    case "start":
                        store.MatchStart(mode);
                        foreach (int pid in keys.Live.Keys.OrderBy(x => x))
                            store.Remember(pid);
                        break;
                    case "leave":
                        store.Remember(op.Int(1));
                        keys.Live.Remove(op.Int(1));
                        break;
                    case "stats":
                        store.RecordStats(mode, ReadStats(op[1]));
                        break;
                    case "match":
                        var m = new MatchRecordInput { ModeId = mode, Unit = op[1].Str("unit"), Stats = ReadStats(op[2]) };
                        foreach (var r in op[1].List("rows"))
                        {
                            m.Rows.Add((r.Int("pid"), r.Bool("win"), r.Bool("mvp"), r.Double("val")));
                            m.RowNames.Add(r.Str("name"));
                            m.RowBots.Add(r.Bool("bot"));
                        }
                        store.RecordMatch(m);
                        break;
                    default:
                        throw new InvalidOperationException("unknown op " + op.Str(0));
                }
            }
            object? file = null;
            string? text = mid == "" ? null : files.ReadOrNull("records/" + mid + ".json");
            if (text != null)
                file = JsonDocument.Parse(text).RootElement.ToObject();
            var summaries = new List<object>();
            foreach (var (pid, level) in new[] { (1, ""), (2, "alley"), (3, "beach"), (901, "") })
                summaries.Add(SummaryOut(store.Summary(mode, pid, level)));
            return new
            {
                data = mid == "" ? new GdDict<string, object?>() : store.Data(mode),
                file,
                files = files.List("records"),
                summaries,
            };
        });

        // records.gd:99-103: an unreadable file is kept aside as .bad (not in the golden data: Godot prints an ERROR).
        [Test]
        public void BrokenFileKeptAsBad()
        {
            var files = new MemFiles();
            files.Map["records/kart_race.json"] = "{ not json";
            var store = new RecordsStore(files, new FakeClock(), new FakeKeys(), "");
            var d = store.Data("kart_race");
            Assert.That(d.Count, Is.EqualTo(4));
            Assert.That(((GdDict<string, object?>)d["players"]!).Count, Is.EqualTo(0));
            Assert.That(files.Map.ContainsKey("records/kart_race.json"), Is.False);
            Assert.That(files.ReadOrNull("records/kart_race.json.bad"), Is.EqualTo("{ not json"));
        }

        [Test]
        public void LabTagFolder()
        {
            var files = new MemFiles();
            var keys = new FakeKeys();
            keys.Live[1] = ("k1", "Ann", false);
            var store = new RecordsStore(files, new FakeClock(), keys, "_lab_7810");
            var m = new MatchRecordInput { ModeId = "Kart_Race" };
            m.Rows.Add((1, true, true, 5.0));
            m.RowNames.Add("Ann");
            m.RowBots.Add(false);
            store.RecordMatch(m);
            Assert.That(files.Map.Keys, Is.EqualTo(new[] { "records_lab_7810/kart_race.json" }));
            var s = store.Summary("kart_race", 1);
            Assert.That(s.LastMvp["when"], Is.EqualTo(Now));
            Assert.That(s.LastMvp["ago"], Is.EqualTo("just now"));
        }
    }
}
