// Shared test fakes for the settings cards (L1-29 SettingsSchema, L1-30 MapVote, L1-31 SettingsStore), built from the
// fixtures in golden/settings (tools/port_export/settings.gd): scenarios.json (a mode id + its raw rows) and maps.json
// (map_vote.gd choices_for / default_choices per mode). Part of the specification: do not edit in a port task.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Platform;
using SmuckoDome.Core.Settings;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Settings
{
    public static class SettingsFixture
    {
        /// <summary>A JSON value as GDScript saw it: long/double/string/bool/null, List&lt;object?&gt;, nested objects as
        /// GdDict&lt;string, object?&gt;.</summary>
        public static object? Loose(JsonElement e)
        {
            switch (e.ValueKind)
            {
                case JsonValueKind.Array:
                    return e.EnumerateArray().Select(Loose).ToList();
                case JsonValueKind.Object:
                {
                    var d = new GdDict<string, object?>();
                    foreach (var p in e.EnumerateObject())
                        d[p.Name] = Loose(p.Value);
                    return d;
                }
                default:
                    return e.ToObject();
            }
        }

        public static GdDict<string, object?> LooseDict(JsonElement e) => (GdDict<string, object?>)Loose(e)!;

        static Dictionary<string, JsonElement>? _scen;
        static Dictionary<string, JsonElement>? _maps;

        static Dictionary<string, JsonElement> Scenarios =>
            _scen ??= Golden.Items("settings", "scenarios").ToDictionary(i => i.In.Str("scenario"), i => i.Out);
        static Dictionary<string, JsonElement> Maps =>
            _maps ??= Golden.Items("settings", "maps").ToDictionary(i => i.In.Str("mode"), i => i.Out);

        public static string ModeOf(string scenario) =>
            Golden.Items("settings", "scenarios").First(i => i.In.Str("scenario") == scenario).In.Str("mode");

        public static MapCard Card(JsonElement c) => new MapCard
        {
            Id = c.Str("id"), Name = c.Str("name"), Pic = c.Str("pic"), Lo = c.Long("lo"), Hi = c.Long("hi"),
            Ok = c.Bool("ok"), Single = c.Bool("single"), ClipMode = c.Get("clip")[0].GetString()!,
            ClipLevels = c.Get("clip")[1].EnumerateArray().Select(x => x.GetString()!).ToList(),
            Tracks = c.StrList("tracks"),
        };

        /// <summary>A card in the golden shape (norm_card in tools/port_export/settings.gd).</summary>
        public static object CardJson(MapCard c) => new Dictionary<string, object?>
        {
            ["id"] = c.Id, ["name"] = c.Name, ["pic"] = c.Pic, ["lo"] = c.Lo, ["hi"] = c.Hi, ["ok"] = c.Ok, ["single"] = c.Single,
            ["clip"] = new List<object?> { c.ClipMode, c.ClipLevels.ToList() }, ["tracks"] = c.Tracks.ToList(),
        };

        public static List<object> CardsJson(IEnumerable<MapCard> cs) => cs.Select(CardJson).ToList();

        /// <summary>{"keys": [in order], "values": {...}} (golden files sort object keys; this keeps the order).</summary>
        public static object Keyed<TV>(GdDict<string, TV> d) => new Dictionary<string, object?>
        {
            ["keys"] = d.Keys(),
            ["values"] = d.ToDictionary(kv => kv.Key, kv => (object?)kv.Value),
        };

        /// <summary>A row in the golden shape (_norm_row in tools/port_export/settings.gd).</summary>
        public static object RowJson(SettingRow r) => new Dictionary<string, object?>
        {
            ["id"] = r.Id, ["label"] = r.Label, ["type"] = r.Type,
            ["choices"] = r.Choices.Select(c => new List<object?> { c.Value, c.Label }).ToList(),
            ["min"] = r.Min, ["max"] = r.Max, ["step"] = r.Step, ["default"] = r.Default, ["help"] = r.Help, ["applies"] = r.Applies,
            ["remember"] = r.Remember, ["votable"] = r.Votable, ["advanced"] = r.Advanced, ["cosmetic"] = r.Cosmetic,
            ["show_if"] = r.ShowIf.ToDictionary(kv => kv.Key, kv => kv.Value), ["fits"] = r.Fits,
        };

        public static SettingsSchema NewSchema(string scenario, FakeMemory? memory, FakeRun run) =>
            new SettingsSchema(new FakeHooks(scenario), memory, run);

        /// <summary>The two fits rules of tools/port_export/settings.gd (fits_big, fits_team), by name.</summary>
        public static string Fits(string name, object? value, int players)
        {
            switch (name)
            {
                case "fits_big":
                    return GdFormat.Str(value) == "big" && players < 6 ? "NEEDS 6+" : "";
                case "fits_team":
                {
                    long v = value switch { long l => l, double d => (long)d, string s => long.TryParse(s, out var p) ? p : 0, _ => 0 };
                    return players < 2 * v ? "NEEDS " + (2 * v) + "+" : "";
                }
            }
            return "";
        }

        public sealed class FakeHooks : ISettingsModeHooks
        {
            readonly string _scenario;
            public FakeHooks(string scenario) { _scenario = scenario; }

            public IReadOnlyList<GdDict<string, object?>>? RawRows(string modeId)
            {
                // the scenario's rows belong to its mode; any other mode id has no settings() (default_rows)
                if (modeId != ModeOf(_scenario))
                    return null;
                var raw = Scenarios[_scenario].Get("raw");
                if (raw.ValueKind == JsonValueKind.Null)
                    return null;
                return raw.EnumerateArray().Select(LooseDict).ToList();
            }

            public string Fits(string modeId, string fitsName, object? value, int players) => SettingsFixture.Fits(fitsName, value, players);

            public bool HasMaps(string modeId) => Maps.TryGetValue(modeId, out var m) ? m.Bool("has_maps") : false;

            public IReadOnlyList<SettingChoice> MapChoices(string modeId, int players) => throw new NotSupportedException("not used");

            public IReadOnlyList<MapCard> MapCardsFor(string modeId, int players)
            {
                if (!Maps.TryGetValue(modeId, out var m))
                    return new List<MapCard>();
                var cf = m.Get("choices_for");
                if (!cf.TryGetProperty(players.ToString(), out var cards))
                {
                    // head counts the fixture lacks: the nearest recorded rule (<= 0 = 0, else recompute from the 0 list)
                    var all = cf.Get("0").EnumerateArray().Select(Card).ToList();
                    if (players <= 0)
                        return all;
                    var withOk = all.Select(c => c with { Ok = players >= c.Lo && players <= c.Hi }).ToList();
                    if (withOk.Count > 0 && !withOk.Any(c => c.Ok))
                        withOk = withOk.Select(c => c with { Ok = true }).ToList();
                    return withOk;
                }
                return cards.EnumerateArray().Select(Card).ToList();
            }

            public IReadOnlyList<MapCard> MapDefaultChoices(string modeId) =>
                Maps.TryGetValue(modeId, out var m) ? m.Get("default_choices").EnumerateArray().Select(Card).ToList() : new List<MapCard>();
        }

        /// <summary>user://prematch.cfg in memory: section (mode id) -&gt; key -&gt; text.</summary>
        public sealed class FakeMemory : ISettingsMemory
        {
            public readonly GdDict<string, GdDict<string, object?>> Sections = new GdDict<string, GdDict<string, object?>>();

            public GdDict<string, object?> Remembered(string modeId) =>
                Sections.Has(modeId) ? Sections[modeId].Duplicate() : new GdDict<string, object?>();

            public void Remember(string modeId, string id, object? value)
            {
                if (!Sections.Has(modeId))
                    Sections[modeId] = new GdDict<string, object?>();
                Sections[modeId][id] = value;
            }

            public void Forget(string modeId) => Sections.Remove(modeId);
            public string MapDefault(string modeId) => throw new NotSupportedException("SettingsSchema.MapDefault reads Remembered");
            public void SetMapDefault(string modeId, string id) => throw new NotSupportedException("SettingsSchema.SetMapDefault uses Remember");

            public static FakeMemory With(string modeId, JsonElement section)
            {
                var m = new FakeMemory();
                m.Sections[modeId] = new GdDict<string, object?>();
                foreach (var p in section.EnumerateObject())
                    m.Sections[modeId][p.Name] = p.Value.GetString();
                return m;
            }
        }

        public sealed class FakeRun : IRunInfo
        {
            public string Lab { get; set; } = "x";
            public bool Dedicated => true;
            public bool ShortRounds => false;
            public string[] UserArgs { get; set; } = Array.Empty<string>();
        }
    }
}
