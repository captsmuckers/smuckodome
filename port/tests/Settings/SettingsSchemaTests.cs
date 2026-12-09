// scripts/prematch_settings.gd -> port/core/Settings/Settings.cs SettingsSchema, against golden/settings
// (tools/port_export/settings.gd). Fake hooks/memory/run: SettingsFixture.cs.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Settings;
using SmuckoDome.Core.Tests.Harness;
using static SmuckoDome.Core.Tests.Settings.SettingsFixture;

namespace SmuckoDome.Core.Tests.Settings
{
    public class SettingsSchemaTests
    {
        static readonly Dictionary<string, SettingsSchema> Cache = new Dictionary<string, SettingsSchema>();

        /// <summary>One schema per scenario (lab "x": no remembered values), like the export.</summary>
        static SettingsSchema Sch(string scenario)
        {
            if (!Cache.TryGetValue(scenario, out var s))
                Cache[scenario] = s = NewSchema(scenario, new FakeMemory(), new FakeRun());
            return s;
        }

        static (SettingsSchema S, string Mode, SettingRow R) RowOf(GoldenItem item)
        {
            var sc = item.In.Str("scenario");
            var s = Sch(sc);
            var mode = ModeOf(sc);
            var r = s.Row(mode, item.In.Str("row"));
            Assert.IsNotNull(r, item.Where + ": Row() returned null");
            return (s, mode, r!);
        }

        static List<object?> Choices3(IEnumerable<(object? Value, string Label, string WhyNot)> cs) =>
            cs.Select(c => (object?)new List<object?> { c.Value, c.Label, c.WhyNot }).ToList();

        [Test]
        public void Schema() => Golden.Run("settings", "schema", item =>
        {
            var sc = item.In.Str("scenario");
            var s = Sch(sc);
            var mode = ModeOf(sc);
            var rows = s.Schema(mode);
            var d = s.Defaults(mode);
            var has = new[] { "map", "bots", "rounds", "level", "nope", "", "big", "laps" }.Select(id => s.Row(mode, id) != null).ToList();
            return new
            {
                rows = rows.Select(RowJson).ToList(),
                first_choice = rows.Select(SettingsSchema.FirstChoice).ToList(),
                default_keys = d.Keys(),
                defaults = d.ToDictionary(kv => kv.Key, kv => kv.Value),
                has,
                default_rows = s.DefaultRows(mode).Select(r => r.ToDictionary(kv => kv.Key, kv => kv.Value)).ToList(),
            };
        });

        [Test]
        public void Choices() => Golden.Run("settings", "choices", item =>
        {
            var (s, mode, r) = RowOf(item);
            var per = new Dictionary<string, object?>();
            foreach (int n in new[] { 0, 1, 2, 3, 4, 5, 6, 8, 10, 11, 12, 13, 16, 17 })
                per[n.ToString()] = Choices3(s.Choices(mode, r, n));
            return per;
        });

        [Test]
        public void LabelOf() => Golden.Run("settings", "label_of", item =>
        {
            var (s, mode, r) = RowOf(item);
            return item.In.List("values").Select(v => s.LabelOf(mode, r, v.ToObject())).ToList();
        });

        [Test]
        public void FitReason() => Golden.Run("settings", "fit_reason", item =>
        {
            var (s, mode, r) = RowOf(item);
            var players = item.In.IntList("players");
            return item.In.List("values").Select(v => players.Select(n => s.FitReason(mode, r, v.ToObject(), n)).ToList()).ToList();
        });

        [Test]
        public void Same() => Golden.Run("settings", "same", item =>
            SettingsSchema.Same(item.In.Get("a").ToObject(), item.In.Get("b").ToObject()));

        [Test]
        public void Parse() => Golden.Run("settings", "parse", item =>
        {
            var (s, mode, r) = RowOf(item);
            return item.In.StrList("texts").Select(t => s.Parse(mode, r, t)).ToList();
        });

        [Test]
        public void Shown() => Golden.Run("settings", "shown", item =>
        {
            var (_, _, r) = RowOf(item);
            return item.In.List("value_sets").Select(vs => SettingsSchema.Shown(r, LooseDict(vs))).ToList();
        });

        [Test]
        public void Check() => Golden.Run("settings", "check", item =>
        {
            var sc = item.In.Str("scenario");
            var s = Sch(sc);
            var mode = ModeOf(sc);
            var id = item.In.Str("row");
            var sets = item.In.List("value_sets").Select(LooseDict).ToList();
            var got = new List<string>();
            foreach (var v in item.In.List("values"))
                foreach (int n in item.In.IntList("players"))
                    foreach (var vs in sets)
                        got.Add(s.Check(mode, id, v.ToObject(), n, vs));
            return got;
        });

        [Test]
        public void Cmdline() => Golden.Run("settings", "cmdline", item =>
        {
            var sc = item.In.Str("scenario");
            return Keyed(Sch(sc).Cmdline(ModeOf(sc), item.In.StrList("args").ToArray()));
        });

        [Test]
        public void Resolve() => Golden.Run("settings", "resolve", item =>
        {
            var sc = item.In.Str("scenario");
            var mode = ModeOf(sc);
            var run = new FakeRun { Lab = "x" };
            var s = NewSchema(sc, FakeMemory.With(mode, item.In.Get("memory")), run);
            foreach (var p in item.In.Get("lab_defaults").EnumerateObject())
                s.SetMapDefault(p.Name, p.Value.GetString()!);   // (lab "x": the in-memory lab defaults)
            run.Lab = item.In.Str("lab");
            var v = s.Resolve(mode);
            return new { values = Keyed(v), map_default = s.MapDefault(mode), use_remembered = s.UseRemembered() };
        });

        [Test]
        public void Memory() => Golden.Run("settings", "memory", item =>
        {
            var sc = item.In.Str("scenario");
            var mode = ModeOf(sc);
            var mem = FakeMemory.With(mode, item.In.Get("memory"));
            mem.Sections["other"] = new GdDict<string, object?> { ["rounds"] = "1" };
            var s = NewSchema(sc, mem, new FakeRun { Lab = item.In.Str("lab") });
            var after = new List<object>();
            foreach (var op in item.In.List("ops"))
            {
                switch (op.Str(0))
                {
                    case "remember": s.Remember(mode, op.Str(1), op[2].ToObject()); break;
                    case "forget": s.Forget(mode); break;
                    case "set_map_default": s.SetMapDefault(mode, op.Str(1)); break;
                }
                after.Add(new { memory = Keyed(mem.Remembered(mode)), other = Keyed(mem.Remembered("other")), map_default = s.MapDefault(mode) });
            }
            return after;
        });
    }
}
