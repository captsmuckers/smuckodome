using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.RoomManager
{
    /// <summary>
    /// The "Bug reports" page of the old server window (scripts/server/bug_page.gd), without the widgets: the newest
    /// 500 reports from the bug file, which ones were marked read (bug_reports_read.json next to the file), and the row
    /// and detail texts. The status page (RoomManager.Http.cs) shows it in a browser.
    /// </summary>
    public sealed class BugReports
    {
        public const int Keep = 500;

        readonly IManagerFiles _files;
        public readonly string Path;
        /// <summary>Oldest first.</summary>
        public readonly List<GdDict<string, object?>> Reports = new List<GdDict<string, object?>>();
        /// <summary>Report number (as text) -> true.</summary>
        public GdDict<string, object?> Read = new GdDict<string, object?>();

        public BugReports(IManagerFiles files, string path)
        {
            _files = files;
            Path = path;
            ReadMarks();
            foreach (var l in files.ReadLines(path))   // bug_log.gd:101-115 load_reports
            {
                if (GdJson.Parse(GdStrings.StripEdges(l)) is GdDict<string, object?> r)
                {
                    Reports.Add(r);
                    if (Reports.Count > Keep)
                        Reports.RemoveAt(0);
                }
            }
        }

        /// <summary>bug_page.gd:71-72.</summary>
        public string ReadPath()
        {
            string dir = System.IO.Path.GetDirectoryName(Path) ?? "";
            return System.IO.Path.Combine(dir, "bug_reports_read.json");
        }

        void ReadMarks()
        {
            var t = _files.ReadText(ReadPath());
            Read = t != null && GdJson.Parse(t) is GdDict<string, object?> d ? d : new GdDict<string, object?>();
        }

        void SaveMarks() => _files.WriteText(ReadPath(), GdJson.Stringify(Read));

        static object? Get(GdDict<string, object?> d, string k, object? fallback) => d.TryGetValue(k, out var v) ? v : fallback;

        public static long N(GdDict<string, object?> r) => GdVar.Int(Get(r, "n", 0L));

        public bool IsRead(GdDict<string, object?> r) => Read.Has(GdFormat.Str(N(r)));

        /// <summary>bug_page.gd:86-91.</summary>
        public int Unread()
        {
            int n = 0;
            foreach (var r in Reports)
                if (!IsRead(r))
                    n++;
            return n;
        }

        /// <summary>bug_page.gd:94-98: a new report from <see cref="RoomManager.BugAdded"/>.</summary>
        public void OnBug(GdDict<string, object?> rep)
        {
            Reports.Add(rep);
            if (Reports.Count > Keep)
                Reports.RemoveAt(0);
        }

        /// <summary>bug_page.gd:101-106 _row (without the unread dot, which the page draws itself).</summary>
        public static string Row(GdDict<string, object?> r)
        {
            string first = GdStrings.Substr(GdStrings.GetSlice(GdVar.Str(Get(r, "details", "")), "\n", 0), 0, 60);
            if (first == "" && r.Has("unstuck"))
                first = GdFormat.F("unstuck in %s", Get(r, "unstuck", null) is GdDict<string, object?> u ? GdVar.Str(Get(u, "mode", "?")) : "?");
            return GdFormat.F("#%d  %s  %s  ·  %s  ·  %s", N(r), GdStrings.Substr(GdVar.Str(Get(r, "time", "")).Replace("T", " "), 5, 11),
                GdVar.Str(Get(r, "player", "?")), GdVar.Str(Get(r, "category", "")), first);
        }

        static readonly string[] HeadKeys = { "n", "time", "player", "peer", "room", "version", "kind", "category", "details", "re", "where" };

        /// <summary>bug_page.gd:121-133 _show: the whole report (the rest of the fields as indented JSON; Godot kept their
        /// order, this sorts the keys).</summary>
        public static string Detail(GdDict<string, object?> r)
        {
            string head = GdFormat.F("#%d  %s  %s  (peer %d, %s)\nRoom: %s   Version: %s   Kind: %s\nCategory: %s\n", N(r), GdVar.Str(Get(r, "time", "")),
                GdVar.Str(Get(r, "player", "?")), GdVar.Int(Get(r, "peer", 0L)), GdVar.Str(Get(r, "where", "")), GdVar.Str(Get(r, "room", "")),
                GdVar.Str(Get(r, "version", "")), GdVar.Str(Get(r, "kind", "")), GdVar.Str(Get(r, "category", "")));
            if (r.Has("re"))
                head += GdFormat.F("A note on report #%d\n", GdVar.Int(r["re"]));
            string details = GdVar.Str(Get(r, "details", ""));
            head += "\n" + (details != "" ? details : "(no text)") + "\n\n";
            var rest = r.Duplicate();
            foreach (var k in HeadKeys)
                rest.Remove(k);
            return head + GdJson.Stringify(rest, "  ");
        }

        /// <summary>bug_page.gd:136-140 "Mark read".</summary>
        public void MarkRead(long n)
        {
            Read[GdFormat.Str(n)] = true;
            SaveMarks();
        }

        /// <summary>bug_page.gd:143-147 "Mark all read".</summary>
        public void MarkAll()
        {
            foreach (var r in Reports)
                Read[GdFormat.Str(N(r))] = true;
            SaveMarks();
        }
    }
}
