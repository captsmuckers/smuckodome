using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Platform;

namespace SmuckoDome.Core.Records
{
    /// <summary>
    /// A stat a mode reports (records_stats(), scripts/records.gd:28-30): label, fmt ("time" | "int"), low (lower is
    /// better), prefix/suffix, names (value shown as a word), level (per-level stat), by {peer: value}, notes {peer: text}.
    /// </summary>
    public sealed class RecordStat
    {
        public string Label = "";
        public string Fmt = "int";
        public bool Low;
        public string Prefix = "";
        public string Suffix = "";
        public GdDict<long, string> Names = new GdDict<long, string>();
        public string Level = "";
        public GdDict<int, double> By = new GdDict<int, double>();
        public GdDict<int, string> Notes = new GdDict<int, string>();
    }

    /// <summary>
    /// The summary a client sees (records.gd:5-17): personal bests, the server's top entries, the last MVP.
    /// Loose dictionaries because it goes straight into the pre-match panel and over the network as data.
    /// </summary>
    public sealed class RecordsSummary
    {
        public string Mode = "";
        public string Level = "";
        public List<GdDict<string, object?>> Personal = new List<GdDict<string, object?>>();
        public List<GdDict<string, object?>> Server = new List<GdDict<string, object?>>();
        public GdDict<string, object?> LastMvp = new GdDict<string, object?>();
    }

    /// <summary>
    /// What a finished match gives the records (records.gd:182-244 read it from game, mode and the results card).
    /// </summary>
    public sealed class MatchRecordInput
    {
        public string ModeId = "";
        public bool Practicing;
        /// <summary>Everyone on the results card: peer, won, mvp, value column.</summary>
        public List<(int Peer, bool Won, bool Mvp, double Value)> Rows = new List<(int, bool, bool, double)>();
        /// <summary>The card's unit ("PTS", "$", "FLOOR"...; "" = no value column).</summary>
        public string Unit = "";
        /// <summary>mode.records_stats().</summary>
        public GdDict<string, RecordStat> Stats = new GdDict<string, RecordStat>();
        /// <summary>The MVP's label ("MVP" | "TOP PLAYER"), name and value text, or empty.</summary>
        public string MvpLabel = "", MvpName = "", MvpValue = "";
    }

    /// <summary>Wallet keys for peers (records.gd:140-150 key_of): "" for bots and players without a wallet.</summary>
    public interface IRecordKeys
    {
        string KeyOf(int pid);
        string NameOf(int pid);
    }

    /// <summary>
    /// scripts/records.gd: per-mode JSON files (one per mode id), top-5 tables with shared ranks, personal bests by
    /// wallet key, counters (wins, mvps, played). Static in GDScript; an instance here (one per server) with injected
    /// files, clock and keys. The file shape (records.gd:39-41) must not change.
    /// </summary>
    public sealed class RecordsStore
    {
        public const int Top = 5;   // records.gd:45
        public static readonly string[] SkipModes = { "lobby", "lab" };

        public RecordsStore(IFiles files, IClock clock, IRecordKeys keys, string labTag) => throw new NotImplementedException();

        /// <summary>:66-71 clean_id: [a-z0-9_] only, at most 48 characters.</summary>
        public static string CleanId(string modeId) => throw new NotImplementedException();
        /// <summary>:82-105 data (loaded once, falls back to the .tmp file).</summary>
        public GdDict<string, object?> Data(string modeId) => throw new NotImplementedException();
        /// <summary>:108-123.</summary>
        public void Save(string modeId) => throw new NotImplementedException();
        /// <summary>:153-170 match_start / remember (a player who leaves before the results still counts).</summary>
        public void MatchStart(string modeId) => throw new NotImplementedException();
        public void Remember(int pid) => throw new NotImplementedException();
        /// <summary>:182-244 record_match.</summary>
        public void RecordMatch(MatchRecordInput m) => throw new NotImplementedException();
        /// <summary>:246-252 record_stats (mid-match, e.g. each kart cup race).</summary>
        public void RecordStats(string modeId, GdDict<string, RecordStat> stats) => throw new NotImplementedException();
        /// <summary>:306-342 summary.</summary>
        public RecordsSummary Summary(string modeId, int peerId, string level = "") => throw new NotImplementedException();
        /// <summary>:370-385 fmt: a value as the panel shows it (time = m:ss.cc style, see the GDScript).</summary>
        public static string Fmt(RecordStat def, double v) => throw new NotImplementedException();
        /// <summary>:391-398 ago: "2 h ago".</summary>
        public static string Ago(long secs) => throw new NotImplementedException();
    }
}
