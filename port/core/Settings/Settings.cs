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
        public SettingsSchema(ISettingsModeHooks hooks, ISettingsMemory? memory, Platform.IRunInfo run) => throw new NotImplementedException();

        /// <summary>prematch_settings.gd:37-50 SHARED rows by id (map, level, bots, rounds, teams, it).</summary>
        public static IReadOnlyDictionary<string, SettingRow> Shared => throw new NotImplementedException();
        /// <summary>:56 NO_SCREEN = lobby, lab.</summary>
        public static readonly string[] NoScreen = { "lobby", "lab" };

        /// <summary>:66-100 schema (cached per mode id).</summary>
        public IReadOnlyList<SettingRow> Schema(string modeId) => throw new NotImplementedException();
        /// <summary>:103-108 default_rows.</summary>
        public IReadOnlyList<GdDict<string, object?>> DefaultRows(string modeId) => throw new NotImplementedException();
        public void ClearCache() => throw new NotImplementedException();
        /// <summary>:132-136 row (null when missing; GDScript returned {}).</summary>
        public SettingRow? Row(string modeId, string id) => throw new NotImplementedException();
        /// <summary>:139-143 defaults.</summary>
        public GdDict<string, object?> Defaults(string modeId) => throw new NotImplementedException();
        /// <summary>:146-160 _first_choice.</summary>
        public static object? FirstChoice(SettingRow r) => throw new NotImplementedException();
        /// <summary>:166-197 choices: (value, label, whyNot).</summary>
        public IReadOnlyList<(object? Value, string Label, string WhyNot)> Choices(string modeId, SettingRow r, int players = 0) => throw new NotImplementedException();
        /// <summary>:200-217 fit_reason.</summary>
        public string FitReason(string modeId, SettingRow r, object? value, int players) => throw new NotImplementedException();
        /// <summary>:220-227 label_of.</summary>
        public string LabelOf(string modeId, SettingRow r, object? value) => throw new NotImplementedException();
        /// <summary>:230-236 _same (3 == 3.0, "3" != 3).</summary>
        public static bool Same(object? a, object? b) => throw new NotImplementedException();
        /// <summary>:239-268 parse a typed value from text (command line, requests); null when invalid.</summary>
        public object? Parse(string modeId, SettingRow r, string text) => throw new NotImplementedException();
        /// <summary>:271-280 shown (show_if).</summary>
        public static bool Shown(SettingRow r, GdDict<string, object?> values) => throw new NotImplementedException();
        /// <summary>:283-303 check: "" or why the value is refused.</summary>
        public string Check(string modeId, string id, object? value, int players, GdDict<string, object?> values) => throw new NotImplementedException();
        /// <summary>:306-336 cmdline: --set=id=value plus the old ALIASES (:54-55).</summary>
        public GdDict<string, object?> Cmdline(string modeId, string[]? args = null) => throw new NotImplementedException();
        /// <summary>:339-355 resolve: default -&gt; remembered (not in labs) -&gt; command line (Cmdline with the run's
        /// UserArgs). The remembered values are text (memory.Remembered) and go through Parse.</summary>
        public GdDict<string, object?> Resolve(string modeId, int players = 0) => throw new NotImplementedException();

        /// <summary>:361-362 use_remembered: run.Lab == "" or run.Lab == "prematch_settings_remember".</summary>
        public bool UseRemembered() => throw new NotImplementedException();
        /// <summary>:391-401 remember: stores GdFormat.Str(value) via memory.Remember (a seed &gt; 0 is stored as -1).
        /// No-op when !UseRemembered(), the row is missing or remember is false. memory null = nothing stored.</summary>
        public void Remember(string modeId, string id, object? value) => throw new NotImplementedException();
        /// <summary>:405-411 forget (memory.Forget; no-op when !UseRemembered()).</summary>
        public void Forget(string modeId) => throw new NotImplementedException();
        /// <summary>:416-420 map_default: !UseRemembered() -&gt; this instance's lab defaults (in memory only, :423);
        /// else the remembered "map" text, with "rotation" read as "".</summary>
        public string MapDefault(string modeId) => throw new NotImplementedException();
        /// <summary>:426-432 set_map_default: !UseRemembered() -&gt; lab defaults; else memory.Remember(mode, "map",
        /// id != "" ? id : "rotation"). (ISettingsMemory.MapDefault/SetMapDefault are not used by the schema.)</summary>
        public void SetMapDefault(string modeId, string id) => throw new NotImplementedException();
    }

    /// <summary>
    /// scripts/prematch_store.gd: the loaded mode's settings on the server: values, votes, locks, flashes, and the
    /// "set:/lock:/default:/reset" requests from the pre-match screen. The map vote is behind IMapVote.
    /// </summary>
    public sealed class SettingsStore
    {
        public const double Flash = 1.0;   // prematch_store.gd:20

        public SettingsStore(SettingsSchema schema, IMapVote? maps) => throw new NotImplementedException();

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
        public void Open(string id, int players) => throw new NotImplementedException();
        /// <summary>:49-55.</summary>
        public IReadOnlyList<SettingRow> Rows() => throw new NotImplementedException();
        public bool HasRow(string id) => throw new NotImplementedException();
        /// <summary>:58-84 value (votable rows resolve votes; MAP through the map vote).</summary>
        public object? Value(string id, IReadOnlyList<int>? humans = null, string curMap = "") => throw new NotImplementedException();
        /// <summary>:87-94 settled.</summary>
        public GdDict<string, object?> Settled(IReadOnlyList<int>? humans = null, string curMap = "") => throw new NotImplementedException();
        /// <summary>:97-180 ask (+ _ask, _vote :182-201): "" = nothing changed, "ok" = a vote / a change that keeps READY,
        /// "game" = a change that drops READY, "reject: &lt;why&gt;". Appends to Log (not tested: its GDScript entries are
        /// [pid, what, res]); the Net.log_line texts are dropped (no ILog here).</summary>
        public string Ask(int pid, string what, bool editor, int players, string curMap = "") => throw new NotImplementedException();
        /// <summary>:206-235 refit after the head count changed; true if anything changed.</summary>
        public bool Refit(int players) => throw new NotImplementedException();
        /// <summary>:238-245 tick the flashes.</summary>
        public void Tick(double dt) => throw new NotImplementedException();
        /// <summary>:268-273 level_changed: the first level row whose value differs from Loaded ("" = none).</summary>
        public string LevelChanged(IReadOnlyList<int> humans) => throw new NotImplementedException();
        /// <summary>:276-284 hud: {"mode": string, "v": GdDict&lt;string, object?&gt; (copy of Values), "s": Settled(..),
        /// "votes": GdDict&lt;string, GdDict&lt;int, object?&gt;&gt; (copies), "lock": GdDict&lt;string, object?&gt; (copy of Locks),
        /// "flash": GdDict&lt;string, string&gt; (row id -&gt; why), "np": NFit (int)}.</summary>
        public GdDict<string, object?> Hud(IReadOnlyList<int> humans, string curMap) => throw new NotImplementedException();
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
