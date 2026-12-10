using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Settings
{
    /// <summary>
    /// One pre-match setting row, expanded (scripts/prematch_settings.gd:8-21 for every key; ROW_DEFAULTS at :51-52
    /// fill the missing ones). Immutable after expansion. Values are loose (<c>object?</c>: long, string, bool) because
    /// a row's value type depends on the row; compare them with <see cref="SettingsSchema.Same"/>.
    /// </summary>
    public sealed record SettingRow
    {
        public string Id { get; init; } = "";
        public string Label { get; init; } = "";
        /// <summary>choice | toggle | int | map | seed | team_mode</summary>
        public string Type { get; init; } = "choice";
        /// <summary>[value, label] pairs for choice / team_mode.</summary>
        public IReadOnlyList<SettingChoice> Choices { get; init; } = Array.Empty<SettingChoice>();
        public long Min { get; init; }
        public long Max { get; init; }
        public long Step { get; init; } = 1;
        public object? Default { get; init; }
        public string Help { get; init; } = "";
        /// <summary>"match" (read at match start) or "level" (the level rebuilds when it differs).</summary>
        public string Applies { get; init; } = "match";
        public bool Remember { get; init; } = true;
        public bool Votable { get; init; }
        public bool Advanced { get; init; }
        public bool Cosmetic { get; init; }
        /// <summary>"show_if": {"team_mode": "teams"}: only shown / used when other rows have these values.</summary>
        public IReadOnlyDictionary<string, object?> ShowIf { get; init; } = new Dictionary<string, object?>();
        /// <summary>"fits": the name of a mode-side check (value, players) -&gt; "" or "NEEDS 6+". Resolved through
        /// <see cref="ISettingsModeHooks.Fits"/>.</summary>
        public string Fits { get; init; } = "";
    }

    /// <summary>A [value, label] choice.</summary>
    public sealed record SettingChoice(object? Value, string Label);

    /// <summary>What the schema needs from a mode without loading it (a static settings() list or META "settings").</summary>
    public interface ISettingsModeHooks
    {
        /// <summary>The raw rows a mode declares (null = no settings(): default_rows), as loose dictionaries in the
        /// GDScript shape ({"use": "rounds"}, {"id": .., "choices": [[v, label]..]}).</summary>
        IReadOnlyList<GdDict<string, object?>>? RawRows(string modeId);
        /// <summary>The mode's fits_* function: "" if value fits `players`, else the reason ("NEEDS 6+").</summary>
        string Fits(string modeId, string fitsName, object? value, int players);
        /// <summary>scripts/map_vote.gd has_maps(mode_id).</summary>
        bool HasMaps(string modeId);
        /// <summary>The MAP row's choices for this mode (map_vote.gd), in order. Not used by SettingsSchema (it needs the
        /// head-count ranges: <see cref="MapCardsFor"/> and <see cref="MapDefaultChoices"/>).</summary>
        IReadOnlyList<SettingChoice> MapChoices(string modeId, int players);
        /// <summary>scripts/map_vote.gd:33-42 choices_for(mode_id, players) (production: <see cref="MapVote.ChoicesFor"/>).</summary>
        IReadOnlyList<MapCard> MapCardsFor(string modeId, int players);
        /// <summary>scripts/map_vote.gd:68-74 default_choices(mode_id) (production: <see cref="MapVote.DefaultChoices"/>).</summary>
        IReadOnlyList<MapCard> MapDefaultChoices(string modeId);
    }

    /// <summary>
    /// One map-vote card (scripts/map_vote.gd:49-74: {"id", "name", "pic", "lo", "hi", "clip", "tracks"?, "ok", "single"?}).
    /// Missing GDScript keys are the defaults here: Tracks empty, Single false.
    /// </summary>
    public sealed record MapCard
    {
        public string Id { get; init; } = "";
        public string Name { get; init; } = "";
        public string Pic { get; init; } = "";
        public long Lo { get; init; }
        public long Hi { get; init; }
        /// <summary>Suits the head count (choices_for sets it).</summary>
        public bool Ok { get; init; }
        /// <summary>A single kart track (a host DEFAULT MAP only).</summary>
        public bool Single { get; init; }
        /// <summary>"clip" = [mode, [levels]]: the mode part.</summary>
        public string ClipMode { get; init; } = "";
        /// <summary>"clip" = [mode, [levels]]: the levels part.</summary>
        public IReadOnlyList<string> ClipLevels { get; init; } = Array.Empty<string>();
        /// <summary>A kart cup's track titles.</summary>
        public IReadOnlyList<string> Tracks { get; init; } = Array.Empty<string>();
    }

    /// <summary>The remembered values file (user://prematch.cfg, prematch_settings.gd:358-415). Engine-free via IFiles.</summary>
    public interface ISettingsMemory
    {
        GdDict<string, object?> Remembered(string modeId);
        void Remember(string modeId, string id, object? value);
        void Forget(string modeId);
        string MapDefault(string modeId);
        void SetMapDefault(string modeId, string id);
    }

    /// <summary>
    /// scripts/prematch_settings.gd: the schema, shared rows, validation, labels, command-line parsing and the order
    /// values are resolved in (default -&gt; remembered -&gt; command line). Static in GDScript; an instance here so the
    /// hooks and memory are injected (one per server).
    /// </summary>
    public sealed class SettingsSchema
    {
        readonly ISettingsModeHooks _hooks;
        readonly ISettingsMemory? _memory;
        readonly Platform.IRunInfo _run;
        readonly Dictionary<string, IReadOnlyList<SettingRow>> _cache = new Dictionary<string, IReadOnlyList<SettingRow>>();
        readonly Dictionary<string, string> _labDefaults = new Dictionary<string, string>();   // :423 (labs without a file)

        public SettingsSchema(ISettingsModeHooks hooks, ISettingsMemory? memory, Platform.IRunInfo run)
        {
            _hooks = hooks;
            _memory = memory;
            _run = run;
        }

        /// <summary>prematch_settings.gd:37-50 SHARED rows by id (map, level, bots, rounds, teams, it).</summary>
        public static IReadOnlyDictionary<string, SettingRow> Shared => SharedRows;
        /// <summary>:56 NO_SCREEN = lobby, lab.</summary>
        public static readonly string[] NoScreen = { "lobby", "lab" };

        /// <summary>:66-100 schema (cached per mode id).</summary>
        public IReadOnlyList<SettingRow> Schema(string modeId)
        {
            if (_cache.TryGetValue(modeId, out var cached))
                return cached;
            var raw = new List<GdDict<string, object?>>();
            if (Array.IndexOf(NoScreen, modeId) < 0)   // :72 (NO_SCREEN: no rows, hooks not called)
            {
                var rows = _hooks.RawRows(modeId);
                if (rows != null)
                    raw.AddRange(rows);
                else
                    raw.AddRange(DefaultRows(modeId));   // :81 (no settings(): default_rows)
            }
            var outRows = new List<SettingRow>();
            foreach (var r in raw)
            {
                var row = Expand(r);   // :83-97
                if (row != null)
                    outRows.Add(row);
            }
            _cache[modeId] = outRows;
            return outRows;
        }

        /// <summary>:103-108 default_rows.</summary>
        public IReadOnlyList<GdDict<string, object?>> DefaultRows(string modeId)
        {
            var outList = new List<GdDict<string, object?>>();
            if (_hooks.HasMaps(modeId))
                outList.Add(new GdDict<string, object?> { ["use"] = "map" });
            outList.Add(new GdDict<string, object?> { ["use"] = "bots" });
            return outList;
        }

        public void ClearCache() => _cache.Clear();

        /// <summary>:132-136 row (null when missing; GDScript returned {}).</summary>
        public SettingRow? Row(string modeId, string id)
        {
            foreach (var r in Schema(modeId))
                if (r.Id == id)
                    return r;
            return null;
        }

        /// <summary>:139-143 defaults.</summary>
        public GdDict<string, object?> Defaults(string modeId)
        {
            var d = new GdDict<string, object?>();
            foreach (var r in Schema(modeId))
                d[r.Id] = r.Default;
            return d;
        }

        /// <summary>:146-160 _first_choice.</summary>
        public static object? FirstChoice(SettingRow r)
        {
            if (r.Choices.Count > 0)
                return r.Choices[0].Value;
            switch (r.Type)
            {
                case "toggle": return false;
                case "int": return r.Min;
                case "seed": return -1L;
                case "map": return "rotation";
                default: return "";
            }
        }

        /// <summary>:166-197 choices: (value, label, whyNot).</summary>
        public IReadOnlyList<(object? Value, string Label, string WhyNot)> Choices(string modeId, SettingRow r, int players = 0)
        {
            var outList = new List<(object? Value, string Label, string WhyNot)>();
            switch (r.Type)
            {
                case "map":
                {
                    outList.Add(("rotation", "ROTATION", ""));
                    var cards = _hooks.MapCardsFor(modeId, players);   // MapVote.choices_for (:173)
                    bool anyOk = false;
                    foreach (var c in cards)
                        if (c.Ok) { anyOk = true; break; }
                    foreach (var c in _hooks.MapDefaultChoices(modeId))   // MapVote.default_choices (:171)
                    {
                        bool ok = players <= 0 || (players >= c.Lo && players <= c.Hi);
                        if (!ok && !anyOk)
                            ok = true;
                        outList.Add((c.Id, c.Name, ok ? "" : GdFormat.F("FITS %d-%d", (long)c.Lo, (long)c.Hi)));
                    }
                    outList.Add(("random", "RANDOM", ""));   // MapVote.RANDOM
                    break;
                }
                case "toggle":
                    outList.Add((false, "OFF", ""));
                    outList.Add((true, "ON", ""));
                    break;
                case "int":
                {
                    long st = Math.Max(r.Step, 1);
                    long v = r.Min;
                    while (v <= r.Max && outList.Count < 200)
                    {
                        outList.Add((v, GdFormat.Str(v), ""));
                        v += st;
                    }
                    break;
                }
                case "seed":
                    outList.Add((-1L, "GENERATED", ""));
                    outList.Add((0L, "CLASSIC", ""));
                    break;
                default:
                    foreach (var c in r.Choices)
                        outList.Add((c.Value, c.Label, ""));
                    break;
            }
            if (r.Fits != "" && players > 0)   // :192 (r.has("fits") is r.Fits != "")
            {
                for (int i = 0; i < outList.Count; i++)
                {
                    var c = outList[i];
                    if (c.Item3 == "")
                        outList[i] = (c.Item1, c.Item2, FitReason(modeId, r, c.Item1, players));
                }
            }
            return outList;
        }

        /// <summary>:200-217 fit_reason.</summary>
        public string FitReason(string modeId, SettingRow r, object? value, int players)
        {
            if (r.Type == "map")
            {
                string vs = GdFormat.Str(value);
                if (vs == "rotation" || vs == "random")   // MapVote.RANDOM
                    return "";
                foreach (var c in Choices(modeId, r, players))
                    if (GdFormat.Str(c.Value) == vs)
                        return c.WhyNot;
                return "UNKNOWN";
            }
            if (r.Fits == "" || players <= 0)   // :209 (f == null is r.Fits == "")
                return "";
            return _hooks.Fits(modeId, r.Fits, value, players);
        }

        /// <summary>:220-227 label_of.</summary>
        public string LabelOf(string modeId, SettingRow r, object? value)
        {
            if (r.Type == "seed")
            {
                long s = GdVar.Int(value);
                return s < 0 ? "GENERATED" : (s == 0 ? "CLASSIC" : GdFormat.F("SEED %d", s));
            }
            foreach (var c in Choices(modeId, r))
                if (Same(c.Value, value))
                    return c.Label;
            return GdFormat.Str(value).ToUpperInvariant();
        }

        /// <summary>:230-236 _same (3 == 3.0, "3" != 3).</summary>
        public static bool Same(object? a, object? b)
        {
            if (a is string || b is string)
                return GdFormat.Str(a) == GdFormat.Str(b);
            if (IsNumber(a) && IsNumber(b))
                return GdMath.IsEqualApprox(GdVar.Float(a), GdVar.Float(b));
            return Equals(a, b);
        }

        /// <summary>:239-268 parse a typed value from text (command line, requests); null when invalid.</summary>
        public object? Parse(string modeId, SettingRow r, string text)
        {
            text = GdStrings.StripEdges(text);
            switch (r.Type)
            {
                case "toggle":
                {
                    string t = text.ToLowerInvariant();
                    if (t == "1" || t == "true" || t == "on" || t == "yes")
                        return true;
                    if (t == "0" || t == "false" || t == "off" || t == "no")
                        return false;
                    return null;
                }
                case "int":
                {
                    if (!IsValidInt(text))
                        return null;
                    long v = GdVar.Int(text);
                    if (v < r.Min || v > r.Max || (v - r.Min) % Math.Max(r.Step, 1) != 0)
                        return null;
                    return v;
                }
                case "seed":
                {
                    string t = text.ToLowerInvariant();
                    if (t == "generated" || t == "random" || t == "-1")
                        return -1L;
                    if (t == "classic" || t == "0")
                        return 0L;
                    if (IsValidInt(text))
                    {
                        long v = GdVar.Int(text);
                        if (v > 0 && v <= 999999)
                            return v;
                    }
                    return null;
                }
            }
            foreach (var c in Choices(modeId, r))
            {
                if (GdFormat.Str(c.Value) == text || c.Label.ToLowerInvariant() == text.ToLowerInvariant())
                    return c.Value;
            }
            return null;
        }

        /// <summary>:271-280 shown (show_if).</summary>
        public static bool Shown(SettingRow r, GdDict<string, object?> values)
        {
            foreach (var kv in r.ShowIf)
            {
                object? cur;
                values.TryGetValue(kv.Key, out cur);   // values.get(k): null when missing
                if (!Same(cur, kv.Value))
                    return false;
            }
            return true;
        }

        /// <summary>:283-303 check: "" or why the value is refused.</summary>
        public string Check(string modeId, string id, object? value, int players, GdDict<string, object?> values)
        {
            var r = Row(modeId, id);
            if (r == null)
                return "unknown row";
            if (value == null)
                return "bad value";
            if (!Shown(r, values))
                return "hidden";
            if (r.Type == "seed")
                return GdVar.Int(value) >= -1 && GdVar.Int(value) <= 999999 ? "" : "bad value";
            bool known = false;
            foreach (var c in Choices(modeId, r))
                if (Same(c.Value, value))
                {
                    known = true;
                    break;
                }
            if (!known)
                return "bad value";
            string why = FitReason(modeId, r, value, players);
            return why != "" ? "doesn't fit: " + why : "";
        }

        /// <summary>:306-336 cmdline: --set=id=value plus the old ALIASES (:54-55).</summary>
        public GdDict<string, object?> Cmdline(string modeId, string[]? args = null)
        {
            var argv = args ?? _run.UserArgs;
            var outDict = new GdDict<string, object?>();
            foreach (var a in argv)
            {
                string s = a;
                string id = "";
                string txt = "";
                if (s.StartsWith("--set=", StringComparison.Ordinal))
                {
                    string kv = s.Substring(6);
                    if (!kv.Contains("=", StringComparison.Ordinal))
                        continue;
                    id = GdStrings.GetSlice(kv, "=", 0);
                    txt = GdStrings.Substr(kv, id.Length + 1);
                }
                else
                {
                    foreach (var al in Aliases)
                    {
                        if (s.StartsWith(al.Prefix, StringComparison.Ordinal))
                        {
                            id = al.Id;
                            txt = GdStrings.Substr(s, al.Prefix.Length);
                        }
                    }
                }
                if (id.Length == 0)
                    continue;
                var r = Row(modeId, id);
                if (r == null)
                    continue;
                var v = Parse(modeId, r, txt);
                if (v == null)
                    continue;   // (GDScript logged it; no ILog here)
                outDict[id] = v;
            }
            return outDict;
        }

        /// <summary>:339-355 resolve: default -&gt; remembered (not in labs) -&gt; command line (Cmdline with the run's
        /// UserArgs). The remembered values are text (memory.Remembered) and go through Parse.</summary>
        public GdDict<string, object?> Resolve(string modeId, int players = 0)
        {
            var v = Defaults(modeId);
            if (UseRemembered() && _memory != null)
            {
                var mem = _memory.Remembered(modeId);
                foreach (var kv in mem)
                {
                    var r = Row(modeId, kv.Key);
                    if (r == null || !r.Remember)
                        continue;
                    var x = Parse(modeId, r, GdFormat.Str(kv.Value));
                    if (x != null)
                        v[kv.Key] = x;
                }
            }
            if (v.Has("map"))
            {
                string mapDef = MapDefault(modeId);   // (labs: the host DEFAULT MAP lives in memory)
                if (mapDef != "")
                    v["map"] = mapDef;
            }
            foreach (var kv in Cmdline(modeId))
                v[kv.Key] = kv.Value;
            return v;
        }

        /// <summary>:361-362 use_remembered: run.Lab == "" or run.Lab == "prematch_settings_remember".</summary>
        public bool UseRemembered() => _run.Lab == "" || _run.Lab == "prematch_settings_remember";

        /// <summary>:391-401 remember: stores GdFormat.Str(value) via memory.Remember (a seed &gt; 0 is stored as -1).
        /// No-op when !UseRemembered(), the row is missing or remember is false. memory null = nothing stored.</summary>
        public void Remember(string modeId, string id, object? value)
        {
            if (!UseRemembered())
                return;
            var r = Row(modeId, id);
            if (r == null || !r.Remember)
                return;
            if (r.Type == "seed" && GdVar.Int(value) > 0)
                value = -1L;
            _memory?.Remember(modeId, id, GdFormat.Str(value));
        }

        /// <summary>:405-411 forget (memory.Forget; no-op when !UseRemembered()).</summary>
        public void Forget(string modeId)
        {
            if (!UseRemembered())
                return;
            _memory?.Forget(modeId);
        }

        /// <summary>:416-420 map_default: !UseRemembered() -&gt; this instance's lab defaults (in memory only, :423);
        /// else the remembered "map" text, with "rotation" read as "".</summary>
        public string MapDefault(string modeId)
        {
            if (!UseRemembered())
                return _labDefaults.TryGetValue(modeId, out var v) ? v : "";
            string val = _memory != null ? GdFormat.Str(_memory.Remembered(modeId).Get("map", (object?)"")) : "";
            return val == "rotation" ? "" : val;
        }

        /// <summary>:426-432 set_map_default: !UseRemembered() -&gt; lab defaults; else memory.Remember(mode, "map",
        /// id != "" ? id : "rotation"). (ISettingsMemory.MapDefault/SetMapDefault are not used by the schema.)</summary>
        public void SetMapDefault(string modeId, string id)
        {
            if (!UseRemembered())
            {
                _labDefaults[modeId] = id;
                return;
            }
            _memory?.Remember(modeId, "map", id != "" ? id : "rotation");
        }

        // ---- private: ROW_DEFAULTS (:51-52), SHARED (:37-50), ALIASES (:54-55) and the row expansion (:83-97)

        static readonly GdDict<string, object?> RowDefaults = new GdDict<string, object?>
        {
            ["type"] = "choice",
            ["applies"] = "match",
            ["remember"] = true,
            ["votable"] = false,
            ["advanced"] = false,
            ["cosmetic"] = false,
            ["help"] = "",
            ["min"] = 0L,
            ["max"] = 0L,
            ["step"] = 1L,
        };

        static readonly GdDict<string, GdDict<string, object?>> SharedLoose = new GdDict<string, GdDict<string, object?>>
        {
            ["map"] = new GdDict<string, object?>
            {
                ["id"] = "map", ["label"] = "MAP", ["type"] = "map", ["default"] = "rotation",
                ["applies"] = "level", ["remember"] = true, ["votable"] = true,
                ["help"] = "Everyone votes. The host can lock it.",
            },
            ["level"] = new GdDict<string, object?>
            {
                ["id"] = "level", ["label"] = "LEVEL", ["type"] = "seed", ["default"] = -1L,
                ["applies"] = "level", ["remember"] = true,
                ["help"] = "GENERATED builds a new level, CLASSIC the hand-built one.",
            },
            ["bots"] = new GdDict<string, object?>
            {
                ["id"] = "bots", ["label"] = "BOTS", ["type"] = "choice", ["default"] = "yard",
                ["applies"] = "level", ["remember"] = true,
                ["choices"] = new List<object?>
                {
                    new List<object?> { "yard", "FOLLOW YARD" },
                    new List<object?> { "on", "ON" },
                    new List<object?> { "off", "OFF" },
                },
                ["help"] = "Fill empty places with bots.",
            },
            ["rounds"] = new GdDict<string, object?>
            {
                ["id"] = "rounds", ["label"] = "ROUNDS", ["type"] = "choice", ["default"] = 3L,
                ["applies"] = "match", ["remember"] = true,
                ["choices"] = new List<object?>
                {
                    new List<object?> { 1L, "ONE ROUND" },
                    new List<object?> { 3L, "BEST OF 3" },
                    new List<object?> { 5L, "BEST OF 5" },
                },
                ["help"] = "How many round wins take the match.",
            },
            ["teams"] = new GdDict<string, object?>
            {
                ["id"] = "teams", ["label"] = "TEAMS", ["type"] = "team_mode", ["default"] = "auto",
                ["applies"] = "level", ["remember"] = true,
                ["choices"] = new List<object?>
                {
                    new List<object?> { "auto", "AUTO BALANCE" },
                    new List<object?> { "shuffle", "SHUFFLE" },
                    new List<object?> { "host", "HOST PICKS" },
                },
                ["help"] = "How the teams are made.",
            },
            ["it"] = new GdDict<string, object?>
            {
                ["id"] = "it", ["label"] = "IT", ["type"] = "choice", ["default"] = "fair",
                ["applies"] = "match", ["remember"] = true,
                ["choices"] = new List<object?>
                {
                    new List<object?> { "fair", "FAIR TURNS" },
                    new List<object?> { "random", "RANDOM" },
                    new List<object?> { "volunteers", "VOLUNTEERS" },
                },
                ["help"] = "Who is IT each round.",
            },
        };

        static readonly (string Prefix, string Id)[] Aliases =
        {
            ("--pb-map=", "map"),
            ("--track=", "map"),
            ("--cup=", "map"),
            ("--deadline-perks=", "perks"),
            ("--fil-seed=", "level"),
            ("--level-seed=", "level"),
            ("--team-size=", "team_size"),
        };

        static readonly Dictionary<string, SettingRow> SharedRows = BuildShared();

        static Dictionary<string, SettingRow> BuildShared()
        {
            var d = new Dictionary<string, SettingRow>();
            foreach (var kv in SharedLoose)
                d[kv.Key] = Expand(kv.Value)!;
            return d;
        }

        /// <summary>Expand one raw row (:83-97): ROW_DEFAULTS, then the shared row when "use" names one, then the raw
        /// row; "use" is dropped; a row without an id is skipped; label defaults to the id upper case; default to the
        /// first choice. null when the row has no id.</summary>
        static SettingRow? Expand(GdDict<string, object?> r)
        {
            var row = new GdDict<string, object?>(RowDefaults);
            if (r.Has("use") && SharedLoose.Has(GdFormat.Str(r["use"])))
                row.Merge(SharedLoose[GdFormat.Str(r["use"])], overwrite: true);
            row.Merge(r, overwrite: true);
            row.Remove("use");
            if (!row.Has("id") || GdFormat.Str(row["id"]) == "")
                return null;
            if (!row.Has("label"))
                row["label"] = GdFormat.Str(row["id"]).ToUpperInvariant();
            if (!row.Has("default"))
                row["default"] = FirstChoiceOf(row);
            return BuildRow(row);
        }

        static SettingRow BuildRow(GdDict<string, object?> row)
        {
            var choices = new List<SettingChoice>();
            if (row.Has("choices") && row["choices"] is List<object?> cl)
            {
                foreach (var pair in cl)
                    if (pair is List<object?> p && p.Count >= 2)
                        choices.Add(new SettingChoice(p[0], GdFormat.Str(p[1])));
            }
            var showIf = new Dictionary<string, object?>();
            if (row.Has("show_if") && row["show_if"] is GdDict<string, object?> si)
                foreach (var kv in si)
                    showIf[kv.Key] = kv.Value;
            return new SettingRow
            {
                Id = GdFormat.Str(row["id"]),
                Label = GdFormat.Str(row["label"]),
                Type = GdFormat.Str(row["type"]),
                Choices = choices,
                Min = GdVar.Int(row["min"]),
                Max = GdVar.Int(row["max"]),
                Step = GdVar.Int(row["step"]),
                Default = row["default"],
                Help = GdFormat.Str(row["help"]),
                Applies = GdFormat.Str(row["applies"]),
                Remember = GdVar.Truthy(row["remember"]),
                Votable = GdVar.Truthy(row["votable"]),
                Advanced = GdVar.Truthy(row["advanced"]),
                Cosmetic = GdVar.Truthy(row["cosmetic"]),
                ShowIf = showIf,
                Fits = row.Has("fits") ? GdFormat.Str(row["fits"]) : "",
            };
        }

        /// <summary>:146-159 _first_choice on a loose (not yet typed) row.</summary>
        static object? FirstChoiceOf(GdDict<string, object?> row)
        {
            if (row.Has("choices") && row["choices"] is List<object?> cs && cs.Count > 0 && cs[0] is List<object?> first && first.Count > 0)
                return first[0];
            string type = row.Has("type") ? GdFormat.Str(row["type"]) : "";
            switch (type)
            {
                case "toggle": return false;
                case "int": return row.Has("min") ? GdVar.Int(row["min"]) : 0L;
                case "seed": return -1L;
                case "map": return "rotation";
                default: return "";
            }
        }

        static bool IsNumber(object? v) => v is long || v is int || v is double || v is float;

        /// <summary>Godot String.is_valid_int(): an optional + or - then one or more digits, nothing else.</summary>
        static bool IsValidInt(string s)
        {
            int i = 0;
            if (i < s.Length && (s[i] == '+' || s[i] == '-'))
                i++;
            if (i >= s.Length)
                return false;
            for (; i < s.Length; i++)
                if (s[i] < '0' || s[i] > '9')
                    return false;
            return true;
        }
    }

    /// <summary>
    /// scripts/prematch_store.gd: the loaded mode's settings on the server: values, votes, locks, flashes, and the
    /// "set:/lock:/default:/reset" requests from the pre-match screen. The map vote is behind IMapVote.
    /// </summary>
    public sealed class SettingsStore
    {
        public const double Flash = 1.0;   // prematch_store.gd:20

        readonly SettingsSchema _s;
        readonly IMapVote? _maps;
        static readonly object NullKey = new object();

        /// <summary>prematch_store.gd:33-34 _init.</summary>
        public SettingsStore(SettingsSchema schema, IMapVote? maps)
        {
            _s = schema;
            _maps = maps;
        }

        /// <summary>Net.players.keys(): who votes on the MAP row when value() gets no humans (prematch_store.gd:66).</summary>
        public IReadOnlyList<int> AllPlayers { get; set; } = Array.Empty<int>();

        public string ModeId { get; private set; } = "";
        public GdDict<string, object?> Values { get; } = new GdDict<string, object?>();
        /// <summary>row id -&gt; {peer: value} (votable rows other than MAP).</summary>
        public GdDict<string, GdDict<int, object?>> Votes { get; } = new GdDict<string, GdDict<int, object?>>();
        public GdDict<string, object?> Locks { get; } = new GdDict<string, object?>();
        /// <summary>row id -&gt; (seconds left, why).</summary>
        public GdDict<string, (double Left, string Why)> Flashes { get; } = new GdDict<string, (double, string)>();
        public GdDict<string, object?> Loaded { get; } = new GdDict<string, object?>();
        public int NFit { get; private set; }
        /// <summary>(labs) [request, result].</summary>
        public List<(string Request, string Result)> Log { get; } = new List<(string, string)>();

        /// <summary>:38-46 open.</summary>
        public void Open(string id, int players)
        {
            ModeId = id;
            SetValues(_s.Resolve(id, players));
            Votes.Clear();
            Locks.Clear();
            Flashes.Clear();
            NFit = players;
            FitAll(players, false);
        }

        /// <summary>values = d (a fresh dictionary: the new order).</summary>
        void SetValues(GdDict<string, object?> d)
        {
            Values.Clear();
            foreach (var kv in d)
                Values[kv.Key] = kv.Value;
        }

        /// <summary>:49-55.</summary>
        public IReadOnlyList<SettingRow> Rows() => _s.Schema(ModeId);
        public bool HasRow(string id) => _s.Row(ModeId, id) != null;

        /// <summary>:58-84 value (votable rows resolve votes; MAP through the map vote).</summary>
        public object? Value(string id, IReadOnlyList<int>? humans = null, string curMap = "")
        {
            var r = _s.Row(ModeId, id);
            if (r == null)
                return null;
            if (!SettingsSchema.Shown(r, Values))
                return r.Default;
            bool noHumans = humans == null || humans.Count == 0;
            if (r.Type == "map")
            {
                if (_maps != null && _maps.Active())
                    return _maps.Leader(noHumans ? AllPlayers : humans!, curMap);
                return Values.Get(id, r.Default);
            }
            if (r.Votable)
            {
                if (Locks.Has(id))
                    return Locks[id];
                var n = new GdDict<object, long>();
                if (Votes.TryGetValue(id, out var vs))
                {
                    foreach (var kv in vs)
                    {
                        if (noHumans || Contains(humans!, kv.Key))
                        {
                            object k = kv.Value ?? NullKey;
                            n[k] = n.Get(k, 0) + 1;
                        }
                    }
                }
                object? best = Values.Get(id, r.Default);
                long top = n.Get(best ?? NullKey, 0);
                foreach (var kv in n)
                {
                    if (kv.Value > top)
                    {
                        top = kv.Value;
                        best = ReferenceEquals(kv.Key, NullKey) ? null : kv.Key;
                    }
                }
                return best;
            }
            return Values.Get(id, r.Default);
        }

        static bool Contains(IReadOnlyList<int> list, int x)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] == x)
                    return true;
            return false;
        }

        /// <summary>:87-94 settled.</summary>
        public GdDict<string, object?> Settled(IReadOnlyList<int>? humans = null, string curMap = "")
        {
            var d = new GdDict<string, object?>();
            foreach (var r in Rows())
                d[r.Id] = Value(r.Id, humans, curMap);
            return d;
        }

        /// <summary>:97-180 ask (+ _ask, _vote :182-201): "" = nothing changed, "ok" = a vote / a change that keeps READY,
        /// "game" = a change that drops READY, "reject: &lt;why&gt;". Appends to Log (not tested: its GDScript entries are
        /// [pid, what, res]); the Net.log_line texts are dropped (no ILog here).</summary>
        public string Ask(int pid, string what, bool editor, int players, string curMap = "")
        {
            string res = AskInner(pid, what, editor, players, curMap);
            Log.Add((what, res));
            if (Log.Count > 50)
                Log.RemoveAt(0);
            return res;
        }

        /// <summary>:107-179 _ask.</summary>
        string AskInner(int pid, string what, bool editor, int players, string curMap)
        {
            if (what == "reset")
            {
                if (!editor)
                    return "reject: not the host";
                SetValues(_s.Defaults(ModeId));
                _s.Forget(ModeId);
                Votes.Clear();
                Locks.Clear();
                _maps?.ClearLock();
                foreach (var row in Rows())
                    Flashes[row.Id] = (Flash, "");
                FitAll(players, false);
                return "game";
            }
            string[] parts = what.Split(new[] { ':' }, 3);
            string verb = parts[0];
            string id = parts.Length > 1 ? parts[1] : "";
            var r = _s.Row(ModeId, id);
            if (r == null)
                return "reject: unknown row";
            if (!SettingsSchema.Shown(r, Values))
                return "reject: hidden";
            switch (verb)
            {
                case "set":
                {
                    if (parts.Length < 3)
                        return "reject: bad value";
                    object? v = _s.Parse(ModeId, r, parts[2]);
                    if (r.Votable)
                        return Vote(pid, r, v, parts[2], players, curMap);
                    if (!editor)
                        return "reject: not the host";
                    string why = _s.Check(ModeId, id, v, players, Values);
                    if (why != "")
                        return "reject: " + why;
                    if (SettingsSchema.Same(Values.Get(id, null), v))
                        return "";
                    Values[id] = v;
                    _s.Remember(ModeId, id, v);
                    Flashes[id] = (Flash, "");
                    return r.Cosmetic ? "ok" : "game";
                }
                case "lock":
                {
                    if (!editor)
                        return "reject: not the host";
                    if (!r.Votable)
                        return "reject: not votable";
                    if (r.Type == "map")
                    {
                        if (_maps == null || !_maps.Active())
                            return "reject: no map vote";
                        _maps.Ask(pid, "map_lock", true, curMap);
                    }
                    else if (Locks.Has(id))
                        Locks.Remove(id);
                    else
                    {
                        object? lv = Values.Get(id, r.Default);
                        if (Votes.TryGetValue(id, out var vs) && vs.TryGetValue(pid, out var pv))
                            lv = pv;
                        Locks[id] = lv;
                    }
                    Flashes[id] = (Flash, "");
                    return "game";
                }
                case "default":
                {
                    if (!editor)
                        return "reject: not the host";
                    object? v = parts.Length > 2 ? _s.Parse(ModeId, r, parts[2]) : null;
                    if (r.Type == "map" && parts.Length > 2 && parts[2] == "")
                        v = "rotation";
                    string why = _s.Check(ModeId, id, v, 0, Values);
                    if (why != "")
                        return "reject: " + why;
                    Values[id] = v;
                    if (r.Type == "map")
                    {
                        string sv = GdFormat.Str(v);
                        _s.SetMapDefault(ModeId, sv == "rotation" ? "" : sv);
                    }
                    else
                        _s.Remember(ModeId, id, v);
                    return "ok";
                }
            }
            return "reject: unknown request";
        }

        /// <summary>:183-201 _vote.</summary>
        string Vote(int pid, SettingRow r, object? v, string txt, int players, string curMap)
        {
            string id = r.Id;
            if (r.Type == "map")
            {
                if (_maps == null || !_maps.Active())
                    return "reject: no map vote";
                if (txt.StartsWith("step", StringComparison.Ordinal))
                {
                    _maps.Ask(pid, GdFormat.F("map_step:%d", txt.EndsWith("+1", StringComparison.Ordinal) ? 1 : -1), false, curMap);
                    return "ok";
                }
                if (!_maps.Ok(txt))
                    return "reject: doesn't fit";
                _maps.SetVote(pid, txt);
                return "ok";
            }
            string why = _s.Check(ModeId, id, v, players, Values);
            if (why != "")
                return "reject: " + why;
            if (!Votes.Has(id))
                Votes[id] = new GdDict<int, object?>();
            Votes[id][pid] = v;
            return "ok";
        }

        /// <summary>:206-235 refit after the head count changed; true if anything changed.</summary>
        public bool Refit(int players)
        {
            if (players == NFit)
                return false;
            NFit = players;
            return FitAll(players, true);
        }

        /// <summary>:213-228 _fit_all.</summary>
        bool FitAll(int players, bool tell)
        {
            bool any = false;
            foreach (var r in Rows())
            {
                string id = r.Id;
                if (r.Votable && Votes.TryGetValue(id, out var vs))
                {
                    foreach (int pid in vs.Keys())
                        if (_s.FitReason(ModeId, r, vs[pid], players) != "")
                            vs.Remove(pid);
                }
                string why = _s.FitReason(ModeId, r, Values.Get(id, r.Default), players);
                if (why != "" && players > 0)
                {
                    Values[id] = _s.FitReason(ModeId, r, r.Default, players) == "" ? r.Default : FirstFit(r, players);
                    if (tell)
                        Flashes[id] = (Flash * 3.0, "CHANGED: " + why);
                    any = true;
                }
            }
            return any;
        }

        /// <summary>:231-235 _first_fit.</summary>
        object? FirstFit(SettingRow r, int players)
        {
            foreach (var c in _s.Choices(ModeId, r, players))
                if (c.WhyNot == "")
                    return c.Value;
            return r.Default;
        }

        /// <summary>:238-245 tick the flashes.</summary>
        public void Tick(double dt)
        {
            foreach (string id in Flashes.Keys())
            {
                var f = Flashes[id];
                f.Left -= dt;
                Flashes[id] = f;
                if (f.Left <= 0.0)
                    Flashes.Remove(id);
            }
        }

        /// <summary>:268-273 level_changed: the first level row whose value differs from Loaded ("" = none).</summary>
        public string LevelChanged(IReadOnlyList<int> humans)
        {
            foreach (var kv in Loaded)
                if (!SettingsSchema.Same(kv.Value, Value(kv.Key, humans)))
                    return kv.Key;
            return "";
        }

        /// <summary>:276-284 hud: {"mode": string, "v": GdDict&lt;string, object?&gt; (copy of Values), "s": Settled(..),
        /// "votes": GdDict&lt;string, GdDict&lt;int, object?&gt;&gt; (copies), "lock": GdDict&lt;string, object?&gt; (copy of Locks),
        /// "flash": GdDict&lt;string, string&gt; (row id -&gt; why), "np": NFit (int)}.</summary>
        public GdDict<string, object?> Hud(IReadOnlyList<int> humans, string curMap)
        {
            var f = new GdDict<string, string>();
            foreach (var kv in Flashes)
                f[kv.Key] = kv.Value.Why;
            var vv = new GdDict<string, GdDict<int, object?>>();
            foreach (var kv in Votes)
                vv[kv.Key] = kv.Value.Duplicate();
            var d = new GdDict<string, object?>();
            d["mode"] = ModeId;
            d["v"] = Values.Duplicate();
            d["s"] = Settled(humans, curMap);
            d["votes"] = vv;
            d["lock"] = Locks.Duplicate();
            d["flash"] = f;
            d["np"] = NFit;
            return d;
        }
    }

    /// <summary>The parts of scripts/map_vote.gd the store uses (a server-side vote over map ids).</summary>
    public interface IMapVote
    {
        /// <summary>map_vote.gd:209-216 winner.</summary>
        string Winner(IReadOnlyList<int> humans, string current);
        /// <summary>map_vote.gd:161-179 ask with current = ""; always returns "".</summary>
        string Ask(int pid, string what, bool editor);
        /// <summary>lock != "".</summary>
        bool Locked { get; }
        /// <summary>map_vote.gd:161-179 ask(pid, what, host, current).</summary>
        void Ask(int pid, string what, bool host, string current);
        /// <summary>map_vote.gd:137-138 active.</summary>
        bool Active();
        /// <summary>map_vote.gd:141-147 _ok.</summary>
        bool Ok(string id);
        /// <summary>map_vote.gd:191-205 leader.</summary>
        string Leader(IReadOnlyList<int> voters, string current);
        /// <summary>votes[pid] = id (prematch_store.gd:193).</summary>
        void SetVote(int pid, string id);
        /// <summary>lock = "" (prematch_store.gd:116).</summary>
        void ClearLock();
    }
}
