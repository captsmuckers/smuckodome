using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Platform;
using SmuckoDome.Core.Settings;
using SmuckoDome.Game.Modes;

namespace SmuckoDome.Game
{
    /// <summary>P4-S-FW-07: what Core SettingsSchema needs from the running build: each mode's META "settings" rows (the
    /// ModeRegistry's META), no fits_* rules yet ("" = fits), no map vote yet (TODO-L2: MapVote for paintball / kart).</summary>
    public sealed class SessionSettingsHooks : ISettingsModeHooks
    {
        readonly IModeRegistry _modes;
        public SessionSettingsHooks(IModeRegistry modes) { _modes = modes; }
        public IReadOnlyList<GdDict<string, object?>>? RawRows(string modeId) => _modes.MetaOf(modeId)?.Settings;
        public string Fits(string modeId, string fitsName, object? value, int players) => "";
        public bool HasMaps(string modeId) => false;
        public IReadOnlyList<SettingChoice> MapChoices(string modeId, int players) => Array.Empty<SettingChoice>();
        public IReadOnlyList<MapCard> MapCardsFor(string modeId, int players) => Array.Empty<MapCard>();
        public IReadOnlyList<MapCard> MapDefaultChoices(string modeId) => Array.Empty<MapCard>();
    }

    /// <summary>prematch_settings.gd "remember" (user://prematch.cfg), in memory for this process (TODO-L2: a file per
    /// server, prematch_screen.md 4.4).</summary>
    public sealed class MemorySettings : ISettingsMemory
    {
        public static readonly MemorySettings Process = new MemorySettings();
        readonly Dictionary<string, GdDict<string, object?>> _rem = new Dictionary<string, GdDict<string, object?>>();
        readonly Dictionary<string, string> _maps = new Dictionary<string, string>();
        public GdDict<string, object?> Remembered(string modeId) => _rem.TryGetValue(modeId, out var d) ? d : new GdDict<string, object?>();
        public void Remember(string modeId, string id, object? value)
        {
            if (!_rem.TryGetValue(modeId, out var d))
                _rem[modeId] = d = new GdDict<string, object?>();
            d[id] = value;
        }
        public void Forget(string modeId) => _rem.Remove(modeId);
        public string MapDefault(string modeId) => _maps.TryGetValue(modeId, out var m) ? m : "";
        public void SetMapDefault(string modeId, string id) => _maps[modeId] = id;
        public void Clear() { _rem.Clear(); _maps.Clear(); }
    }

    /// <summary>Net.lab / dedicated / short rounds / the user arguments, for the settings schema (--set=rounds=5).</summary>
    public sealed class SessionRunInfo : IRunInfo
    {
        readonly IRoster _r;
        public SessionRunInfo(IRoster r) { _r = r; }
        public string Lab => _r.Lab;
        public bool Dedicated => _r.Dedicated;
        public bool ShortRounds => _r.ShortRounds;
        public string[] UserArgs
        {
            get
            {
                var a = Environment.GetCommandLineArgs();
                int i = Array.IndexOf(a, "--");
                return i >= 0 ? a[(i + 1)..] : Array.Empty<string>();
            }
        }
    }
}
