using System;
using System.Collections.Generic;
using System.Text;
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
        /// <summary>Per row (same index as Rows): the card row's "name" (results.gd row "name"). Missing = "".</summary>
        public List<string> RowNames = new List<string>();
        /// <summary>Per row (same index as Rows): the card row's "bot" flag (mode.is_bot_id). Missing = false.</summary>
        public List<bool> RowBots = new List<bool>();
        /// <summary>The card's unit ("PTS", "$", "FLOOR"...; "" = no value column).</summary>
        public string Unit = "";
        /// <summary>mode.records_stats().</summary>
        public GdDict<string, RecordStat> Stats = new GdDict<string, RecordStat>();
        /// <summary>Not used by record_match (records.gd computes the last MVP itself from the rows).</summary>
        public string MvpLabel = "", MvpName = "", MvpValue = "";
    }

    /// <summary>Wallet keys for peers (records.gd:140-150 key_of): "" for bots and players without a wallet.
    /// KeyOf = the LIVE key only (lab key or Net._wallets key; "" once the player has left): RecordsStore itself
    /// falls back to the keys it remembered (records.gd:148, _match_keys). NameOf = Net.players[pid].name ("" if gone).</summary>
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

        readonly IFiles _files;
        readonly IClock _clock;
        readonly IRecordKeys _keys;
        readonly string _folder;   // records.gd:61-62 dir(): "user://records%s/" % Wallet.lab_tag()

        // records.gd:54-58 static state (looked up only, never iterated: plain Dictionaries).
        readonly Dictionary<string, GdDict<string, object?>> _cache = new Dictionary<string, GdDict<string, object?>>();
        readonly Dictionary<int, (string Key, string Name)> _matchKeys = new Dictionary<int, (string, string)>();
        string _matchMode = "";

        public RecordsStore(IFiles files, IClock clock, IRecordKeys keys, string labTag)
        {
            _files = files;
            _clock = clock;
            _keys = keys;
            _folder = "records" + labTag + "/";
        }

        /// <summary>:66-71 clean_id: [a-z0-9_] only, at most 48 characters.</summary>
        public static string CleanId(string modeId)
        {
            var sb = new StringBuilder();
            foreach (char c in modeId.ToLowerInvariant())
            {
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_')
                    sb.Append(c);
            }
            string s = sb.ToString();
            return s.Length > 48 ? s.Substring(0, 48) : s;
        }

        /// <summary>:82-105 data (loaded once, falls back to the .tmp file; parsed with GdJson.Parse, so numbers read
        /// from a file are double). Path "records{labTag}/{id}.json". An unreadable file is kept as "path.bad"
        /// (IFiles has no rename: read, write path.bad, delete path), for the .json and the .tmp alike.</summary>
        public GdDict<string, object?> Data(string modeId)
        {
            string mid = CleanId(modeId);
            if (_cache.TryGetValue(mid, out var cached))
                return cached;
            string[] paths = { _folder + mid + ".json", _folder + mid + ".json.tmp" };
            object? d = null;
            foreach (string p in paths)
            {
                string? text = _files.ReadOrNull(p);
                if (text == null)
                    continue;
                d = GdJson.Parse(text);
                if (d is GdDict<string, object?>)
                    break;
            }
            var outD = new GdDict<string, object?>();
            outD["v"] = 1L;
            outD["defs"] = new GdDict<string, object?>();
            outD["players"] = new GdDict<string, object?>();
            outD["last_mvp"] = new GdDict<string, object?>();
            if (d is GdDict<string, object?> dd)
            {
                foreach (string k in new[] { "defs", "players", "last_mvp" })
                {
                    if (dd.Get(k, null) is GdDict<string, object?> sub)
                        outD[k] = sub;
                }
            }
            else
            {
                // a file is there but can't be read: keep it aside (.bad) so the next save can't write over it
                foreach (string p in paths)
                {
                    if (_files.Exists(p))
                    {
                        string text = _files.ReadOrNull(p) ?? "";
                        _files.WriteAtomic(p + ".bad", text);
                        _files.Delete(p);
                    }
                }
            }
            _cache[mid] = outD;
            return outD;
        }

        /// <summary>:108-123: GdJson.Stringify(data, " ") through files.WriteAtomic (MakeDir first).</summary>
        public void Save(string modeId)
        {
            string mid = CleanId(modeId);
            if (mid == "" || !_cache.ContainsKey(mid))
                return;
            _files.MakeDir(_folder);
            _files.WriteAtomic(_folder + mid + ".json", GdJson.Stringify(_cache[mid], " "));
        }

        /// <summary>:153-156 match_start: forget the remembered keys when the mode id changed. The caller then calls
        /// <see cref="Remember"/> for every connected peer (records.gd:157-158 loops over Net.players).</summary>
        public void MatchStart(string modeId)
        {
            if (modeId != _matchMode)
            {
                _matchKeys.Clear();
                _matchMode = modeId;
            }
        }

        /// <summary>:162-169 remember: keep [KeyOf(pid), NameOf(pid)] when the key is not "".</summary>
        public void Remember(int pid)
        {
            string k = _keys.KeyOf(pid);
            if (k != "")
                _matchKeys[pid] = (k, _keys.NameOf(pid));
        }

        /// <summary>:182-244 record_match. The row "name"/"bot" are m.RowNames / m.RowBots. key_of (:140-148) is
        /// keys.KeyOf(pid), else the remembered key, else "". _name_of (:172-175) is keys.NameOf(pid) when
        /// keys.KeyOf(pid) != "", else the remembered name. A def built from a RecordStat (_apply :277-283) has the keys
        /// label, fmt, low, prefix, suffix, names (string keys), level, order; the generic score stat (:198-199)
        /// has only label, fmt, prefix, suffix (+ order). "t"/"when" = (long)clock.UnixNow().</summary>
        public void RecordMatch(MatchRecordInput m)
        {
            string mid = CleanId(m.ModeId);
            if (mid == "" || Array.IndexOf(SkipModes, mid) >= 0)
                return;
            var d = Data(mid);
            var defs = Defs(d);
            // records.gd:187-188: the generic counters (a fresh def per store: nothing mutates them, GDScript shares the const)
            defs["wins"] = GenericDef("Wins", 100L);
            defs["mvps"] = GenericDef("Times MVP", 101L);
            defs["played"] = GenericDef("Matches played", 102L);
            string unit = m.Unit;
            GdDict<string, RecordStat> stats = m.Stats;
            RecordStat? score = null;
            if (stats.Count == 0 && unit != "")
            {
                // records.gd:192-199: the generic best, the card's value column (PTS, $, FLOOR...), higher is better.
                var by = new GdDict<int, double>();
                foreach (var r in m.Rows)
                {
                    if (r.Value >= 0.0)
                        by[r.Peer] = r.Value;
                }
                score = new RecordStat
                {
                    Label = unit == "PTS" ? "Best score" : GdFormat.F("Best (%s)", unit),
                    Fmt = "int",
                    Prefix = unit == "$" ? "$" : "",
                    Suffix = unit == "PTS" || unit == "$" ? "" : " " + unit,
                    By = by,
                };
                stats = new GdDict<string, RecordStat>();
                stats["score"] = score;
            }
            // records.gd:200-215: PLAYED +1 for everyone on the card (not bots), WINS / MVP +1.
            var done = new HashSet<string>();
            for (int i = 0; i < m.Rows.Count; i++)
            {
                var r = m.Rows[i];
                if (m.RowBots[i])
                    continue;
                string key = KeyOfLive(r.Peer);
                if (key == "" || done.Contains(key))
                    continue;
                done.Add(key);
                var e = Player(d, key, m.RowNames[i]);
                Add(e, "played", 1);
                if (r.Won)
                    Add(e, "wins", 1);
                if (r.Mvp)
                    Add(e, "mvps", 1);
            }
            // records.gd:216: the mode's stats (the generic score stat gets the short def).
            int order = 0;
            foreach (var kv in stats)
                ApplyOne(d, kv.Key, kv.Value, score == null, ref order);
            // records.gd:217-241: the last MVP: the MVP row(s); with no MVP (one person, the rest bots) the best-placed person.
            var mvps = new List<int>();
            for (int i = 0; i < m.Rows.Count; i++)
            {
                if (m.Rows[i].Mvp && !m.RowBots[i])
                    mvps.Add(i);
            }
            string label = "MVP";
            if (mvps.Count == 0)
            {
                for (int i = 0; i < m.Rows.Count; i++)
                {
                    if (!m.RowBots[i])
                    {
                        mvps.Add(i);
                        label = "TOP PLAYER";
                        break;
                    }
                }
            }
            if (mvps.Count > 0)
            {
                var names = new List<string>();
                foreach (int i in mvps)
                    names.Add(m.RowNames[i]);
                var r0 = m.Rows[mvps[0]];
                string val = "";
                if (mvps.Count == 1)
                {
                    foreach (var kv in stats)   // the mode's first stat they have ("FLOOR 5", "12 outs")...
                    {
                        var s = kv.Value;
                        if (s.By.Has(r0.Peer) && s.Level == "" && (s.By[r0.Peer] > 0.0 || s.Low))
                        {
                            val = Fmt(s, s.By[r0.Peer]);
                            break;
                        }
                    }
                }
                if (val == "" && r0.Value >= 0.0 && unit != "" && mvps.Count == 1)
                {
                    val = unit != "$" ? GdFormat.F("%s %s", NumText(r0.Value), unit) : GdFormat.F("$%s", NumText(r0.Value));
                }
                var lastMvp = new GdDict<string, object?>();
                lastMvp["label"] = label;
                lastMvp["name"] = string.Join(" / ", names);
                lastMvp["value"] = val;
                lastMvp["when"] = (long)_clock.UnixNow();
                d["last_mvp"] = lastMvp;
            }
            Save(mid);
        }

        /// <summary>:246-252 record_stats (mid-match, e.g. each kart cup race). The caller checks mode.practicing.</summary>
        public void RecordStats(string modeId, GdDict<string, RecordStat> stats)
        {
            string mid = CleanId(modeId);
            if (mid == "" || Array.IndexOf(SkipModes, mid) >= 0)
                return;
            var d = Data(mid);
            int order = 0;
            foreach (var kv in stats)
                ApplyOne(d, kv.Key, kv.Value, true, ref order);
            Save(mid);
        }

        /// <summary>:306-342 summary.</summary>
        public RecordsSummary Summary(string modeId, int peerId, string level = "")
        {
            string mid = CleanId(modeId);
            var outS = new RecordsSummary { Mode = mid, Level = level };
            if (mid == "")
                return outS;
            var d = Data(mid);
            string me = KeyOfLive(peerId);
            var defs = Defs(d);
            var ids = new List<string>();
            foreach (var kv in defs)
            {
                var def = kv.Value as GdDict<string, object?>;
                string lvl = def != null && def.Has("level") ? S(def["level"]) : "";
                if (lvl == "" || lvl == level)
                    ids.Add(kv.Key);
            }
            // records.gd:318: by order, then by id (ordinal)
            GdSort.Custom(ids, (a, b) =>
            {
                long oa = OrderOf(defs.Get(a, null) as GdDict<string, object?>);
                long ob = OrderOf(defs.Get(b, null) as GdDict<string, object?>);
                if (oa != ob)
                    return oa < ob;
                return string.CompareOrdinal(a, b) < 0;
            });
            foreach (string id in ids)
            {
                var def = (GdDict<string, object?>)(defs[id]!);
                var table = Table(d, id);
                if (table.Count == 0)
                    continue;
                var stat = StatOf(def);
                string label = def.Has("label") ? S(def["label"]) : id;
                var rows = new List<GdDict<string, object?>>();
                int n = Math.Min(Top, table.Count);
                for (int i = 0; i < n; i++)
                {
                    var t = table[i];
                    rows.Add(new GdDict<string, object?>
                    {
                        ["rank"] = t.Rank,
                        ["name"] = t.Name,
                        ["value"] = Fmt(stat, t.V),
                        ["note"] = t.Note,
                        ["you"] = t.Key == me,
                    });
                }
                outS.Server.Add(new GdDict<string, object?>
                {
                    ["id"] = id,
                    ["label"] = label,
                    ["rows"] = rows,
                });
                if (me != "")
                {
                    foreach (var t in table)
                    {
                        if (t.Key == me)
                        {
                            outS.Personal.Add(new GdDict<string, object?>
                            {
                                ["id"] = id,
                                ["label"] = label,
                                ["value"] = Fmt(stat, t.V),
                                ["note"] = t.Note,
                                ["rank"] = t.Rank,
                            });
                            break;
                        }
                    }
                }
            }
            var lastMvp = (GdDict<string, object?>)(d["last_mvp"]!);
            if (lastMvp.Count > 0)
            {
                var m = lastMvp.Duplicate();
                long when = (long)Num(m.Get("when", 0L));
                m["when"] = when;
                m["ago"] = Ago((long)_clock.UnixNow() - when);
                outS.LastMvp = m;
            }
            return outS;
        }

        /// <summary>:370-385 fmt: a value as the panel shows it (time = m:ss.cc style, see the GDScript).</summary>
        public static string Fmt(RecordStat def, double v)
        {
            foreach (var kv in def.Names)
            {
                if (kv.Key == (long)v && Math.Abs(v - GdMath.Round(v)) < 0.001)
                    return kv.Value;
            }
            string s;
            if (def.Fmt == "time")
            {
                if (v >= 60.0)
                {
                    long m = (long)(v / 60.0);
                    s = GdFormat.F("%d:%04.1f", m, v - m * 60.0);
                }
                else
                {
                    s = GdFormat.F("%.1f s", v);
                }
            }
            else
            {
                s = NumText(v);
            }
            return def.Prefix + s + def.Suffix;
        }

        /// <summary>:391-398 ago: "2 h ago".</summary>
        public static string Ago(long secs)
        {
            if (secs < 60)
                return "just now";
            if (secs < 3600)
                return GdFormat.F("%d min ago", secs / 60);
            if (secs < 86400)
                return GdFormat.F("%d h ago", secs / 3600);
            return GdFormat.F("%d d ago", secs / 86400);
        }

        // ------------------------------------------------------------------ private helpers

        /// <summary>A row of the results card (records.gd:202-227 reads pid/name/win/mvp/bot/val).</summary>
        sealed class TableRow
        {
            public string Key = "";
            public string Name = "?";
            public double V;
            public string Note = "";
            public long T;
            public long Rank;
        }

        /// <summary>The loose-number reader the card names: long stays, double stays, anything else is 0.0.</summary>
        static double Num(object? o) => o is long l ? l : o is double d ? d : 0.0;

        /// <summary>:387-388 _num: "5" / "5.1" (round half away from zero; "%.1f" ties to even on the binary value).</summary>
        static string NumText(double v)
        {
            double r = GdMath.Round(v);
            return Math.Abs(v - r) < 0.05 ? GdFormat.F("%d", (long)r) : GdFormat.F("%.1f", v);
        }

        /// <summary>str(x) for the loose values this file reads (always a string in well-formed data).</summary>
        static string S(object? v) => v is string s ? s : GdFormat.Str(v);

        static GdDict<string, object?> Defs(GdDict<string, object?> d) => (GdDict<string, object?>)(d["defs"]!);

        static GdDict<string, object?> Stats(GdDict<string, object?> e) => (GdDict<string, object?>)(e["s"]!);

        /// <summary>:47-51 GENERIC: {"label", "fmt": "int", "add": true, "order"}.</summary>
        static GdDict<string, object?> GenericDef(string label, long order)
        {
            var def = new GdDict<string, object?>();
            def["label"] = label;
            def["fmt"] = "int";
            def["add"] = true;
            def["order"] = order;
            return def;
        }

        /// <summary>:140-148 key_of: the live key, else the key remembered for this match, else "".</summary>
        string KeyOfLive(int pid)
        {
            string k = _keys.KeyOf(pid);
            if (k == "")
            {
                if (_matchKeys.TryGetValue(pid, out var m))
                    return m.Key;
                return "";
            }
            return k;
        }

        /// <summary>:172-175 _name_of: the live name when the live key is there, else the remembered name, else "".</summary>
        string NameOf(int pid)
        {
            if (_keys.KeyOf(pid) != "")
                return _keys.NameOf(pid);
            if (_matchKeys.TryGetValue(pid, out var m))
                return m.Name;
            return "";
        }

        /// <summary>:255-263 _player: the player entry for a wallet key, created on first sight; the name is kept up to date.</summary>
        static GdDict<string, object?> Player(GdDict<string, object?> d, string key, string nm)
        {
            var players = (GdDict<string, object?>)(d["players"]!);
            if (!players.Has(key))
            {
                var fresh = new GdDict<string, object?>();
                fresh["name"] = nm;
                fresh["s"] = new GdDict<string, object?>();
                players[key] = fresh;
            }
            var e = (GdDict<string, object?>)(players[key]!);
            if (nm != "")
                e["name"] = nm;
            if (!(e.Get("s", null) is GdDict<string, object?>))
                e["s"] = new GdDict<string, object?>();
            return e;
        }

        /// <summary>:266-268 _add: a counter entry {"v": old + n, "note": "", "t": now}.</summary>
        void Add(GdDict<string, object?> e, string stat, long n)
        {
            var s = Stats(e);
            var cur = s.Get(stat, null) as GdDict<string, object?>;
            long v = cur != null ? (long)Num(cur.Get("v", 0L)) : 0;
            s[stat] = new GdDict<string, object?>
            {
                ["v"] = v + n,
                ["note"] = "",
                ["t"] = (long)_clock.UnixNow(),
            };
        }

        /// <summary>:271-301 _apply for one stat: the def (full for a RecordStat, short for the generic score stat),
        /// then every "by" value into the player's stats. `full` false = records.gd:198-199's def (label, fmt, prefix, suffix only).</summary>
        void ApplyOne(GdDict<string, object?> d, string sid, RecordStat s, bool full, ref int order)
        {
            string lvl = s.Level;
            string id = lvl != "" ? sid + "@" + lvl : sid;
            var def = new GdDict<string, object?>();
            def["label"] = s.Label;
            def["fmt"] = s.Fmt;
            if (full)
            {
                def["low"] = s.Low;
                def["prefix"] = s.Prefix;
                def["suffix"] = s.Suffix;
                var names = new GdDict<string, object?>();
                foreach (var kv in s.Names)
                    names[GdFormat.F("%d", kv.Key)] = kv.Value;
                def["names"] = names;
                def["level"] = s.Level;
            }
            else
            {
                def["prefix"] = s.Prefix;
                def["suffix"] = s.Suffix;
            }
            def["order"] = (long)order;
            order++;
            Defs(d)[id] = def;
            foreach (var kv in s.By)
            {
                int pid = kv.Key;
                string key = KeyOfLive(pid);
                if (key == "")
                    continue;
                var e = Player(d, key, NameOf(pid));
                if (def.Has("add") && GdVar.Truthy(def["add"]))
                {
                    Add(e, id, (long)kv.Value);
                    continue;
                }
                double v = kv.Value;
                var es = Stats(e);
                var cur = es.Get(id, null) as GdDict<string, object?>;
                bool low = s.Low;
                if ((v <= 0.0 && !low) || double.IsNaN(v) || double.IsInfinity(v))
                    continue;   // (0 outs is no record; a time of INF never happened)
                if (cur != null && (low ? Num(cur.Get("v", 0L)) <= v : Num(cur.Get("v", 0L)) >= v))
                    continue;
                es[id] = new GdDict<string, object?>
                {
                    ["v"] = v,
                    ["note"] = s.Notes.Has(pid) ? s.Notes[pid] : "",
                    ["t"] = (long)_clock.UnixNow(),
                };
            }
        }

        /// <summary>:345-366 _table: everyone's value for one stat, best first; equal values share a rank.</summary>
        List<TableRow> Table(GdDict<string, object?> d, string id)
        {
            var defs = Defs(d);
            var def = defs.Get(id, null) as GdDict<string, object?> ?? new GdDict<string, object?>();
            bool low = GdVar.Truthy(def.Get("low", false));
            bool add = GdVar.Truthy(def.Get("add", false));
            var players = (GdDict<string, object?>)(d["players"]!);
            var t = new List<TableRow>();
            foreach (var kv in players)
            {
                var pe = kv.Value as GdDict<string, object?>;
                if (pe == null)
                    continue;
                var ps = pe.Get("s", null) as GdDict<string, object?>;
                var s = ps?.Get(id, null) as GdDict<string, object?>;
                if (s == null)
                    continue;
                double v = Num(s.Get("v", 0L));
                if (add && v <= 0.0)
                    continue;
                t.Add(new TableRow
                {
                    Key = kv.Key,
                    Name = pe.Has("name") ? S(pe["name"]) : "?",
                    V = v,
                    Note = s.Has("note") ? S(s["note"]) : "",
                    T = (long)Num(s.Get("t", 0L)),
                });
            }
            GdSort.Custom(t, (a, b) =>
            {
                if (a.V != b.V)
                    return low ? a.V < b.V : a.V > b.V;
                if (a.T != b.T)
                    return a.T < b.T;   // equal: who got there first
                return string.CompareOrdinal(a.Key, b.Key) < 0;
            });
            for (int i = 0; i < t.Count; i++)
            {
                t[i].Rank = (i == 0 || t[i].V != t[i - 1].V) ? (long)(i + 1) : t[i - 1].Rank;
            }
            return t;
        }

        /// <summary>A stored def back into a RecordStat for Fmt (fmt default "int", prefix/suffix default "", names keys parsed back to long).</summary>
        static RecordStat StatOf(GdDict<string, object?> def)
        {
            var st = new RecordStat();
            st.Fmt = def.Has("fmt") ? S(def["fmt"]) : "int";
            st.Prefix = def.Has("prefix") ? S(def["prefix"]) : "";
            st.Suffix = def.Has("suffix") ? S(def["suffix"]) : "";
            st.Low = def.Has("low") && GdVar.Truthy(def["low"]);
            st.Level = def.Has("level") ? S(def["level"]) : "";
            if (def.Get("names", null) is GdDict<string, object?> names)
            {
                foreach (var kv in names)
                    st.Names[GdVar.Int(kv.Key)] = S(kv.Value);
            }
            return st;
        }

        /// <summary>records.gd:318 int(d.defs[a].get("order", 50)): a file's order is a double, a made one a long.</summary>
        static long OrderOf(GdDict<string, object?>? def)
        {
            if (def == null)
                return 50;
            var o = def.Get("order", 50L);
            if (o is long l)
                return l;
            if (o is double d)
                return (long)d;
            return 50;
        }
    }
}