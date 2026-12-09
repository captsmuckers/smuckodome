using System.Collections.Generic;
using System.Text;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.RoomManager
{
    /// <summary>
    /// HTML for the status pages (replaces the Godot server window, scripts/server/panel.gd and bug_page.gd). Plain
    /// HTML + CSS, no scripts except a confirm() on Close; the dashboard refreshes itself every 5 s.
    /// </summary>
    public static class StatusPage
    {
        public static string Esc(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;").Replace("'", "&#39;");

        const string Css = @"
:root{--bg:#1d1730;--card:#2a2245;--paper:#f4ecd8;--ink:#2a2245;--cream:#f4ecd8;--muted:#b8aed0;--log:#140f22;--yellow:#ffd23f;--green:#7bd389;--red:#e5484d;--blue:#4a90e2;--hot:#ff8fa3;--good:#b5e48c}
*{box-sizing:border-box}body{margin:0;background:var(--bg);color:var(--cream);font:15px/1.4 system-ui,sans-serif}
header{display:flex;gap:12px;align-items:center;padding:14px 20px;background:#151024;flex-wrap:wrap}
header h1{font-size:20px;margin:0 12px 0 0;letter-spacing:.04em}header a{color:var(--cream);text-decoration:none;padding:6px 12px;border-radius:8px;background:#3d335a}
header a.on{background:var(--yellow);color:var(--ink)}.pill{padding:3px 10px;border-radius:10px;background:var(--green);color:#fff;font-weight:700;font-size:13px}
main{padding:16px 20px;display:flex;flex-direction:column;gap:14px}.row{display:flex;gap:14px;flex-wrap:wrap}
.card{background:var(--card);border-radius:14px;padding:12px 16px;flex:1 1 200px;min-width:0}.card h2{font-size:12px;letter-spacing:.1em;color:var(--muted);margin:0 0 4px}
.big{font-size:28px;font-weight:800}.small{font-size:12px;color:var(--muted)}
button{font:inherit;font-size:13px;border:0;border-radius:8px;padding:5px 12px;cursor:pointer;color:#fff;background:var(--blue)}button.red{background:var(--red)}button.dim{background:#3d335a;color:var(--cream)}
.split{display:flex;gap:14px;flex-wrap:wrap;align-items:flex-start}.rooms{flex:1 1 360px;min-width:0}.logbox{flex:2 1 420px;min-width:0;background:var(--log);border-radius:14px;padding:12px 14px}
.room{background:var(--paper);color:var(--ink);border-radius:12px;padding:10px 14px;margin-bottom:10px;display:flex;gap:12px;align-items:center}
.room .name{font-size:19px;font-weight:800;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}.room .who{font-size:13px}.room .info{flex:1;min-width:0}
.tag{display:inline-block;font-size:11px;font-weight:700;padding:1px 7px;border-radius:7px;margin-left:6px;vertical-align:middle;background:#d9d2e9}
.tag.pw{background:var(--yellow)}.tag.st{background:var(--blue);color:#fff}.empty{color:var(--muted);text-align:center;padding:50px 0}
pre{margin:0;white-space:pre-wrap;word-break:break-word;font:13px/1.45 ui-monospace,monospace;color:#e8e2f4}
.t{color:#7a6f8f}.s{font-weight:700}.hot{color:var(--hot)}.good{color:var(--good)}.filters a{color:var(--muted);margin-right:10px;font-size:13px}.filters a.on{color:var(--yellow)}
details{background:var(--card);border-radius:10px;padding:8px 12px;margin-bottom:8px}summary{cursor:pointer}summary.new{color:var(--yellow)}
form{display:inline}";

        static readonly string[] SrcColors = { "#8ecae6", "#b5e48c", "#ffafcc", "#ffc8a2", "#cdb4db", "#a0e7e5" };

        static void Head(StringBuilder sb, RoomManager m, string page, bool refresh)
        {
            sb.Append("<!doctype html><html><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">");
            if (refresh)
                sb.Append("<meta http-equiv=\"refresh\" content=\"5\">");
            sb.Append("<title>SmuckoDome Server</title><style>").Append(Css).Append("</style></head><body><header><h1>SMUCKODOME SERVER</h1><span class=\"pill\">RUNNING</span>");
            string bugs = "Bug reports";
            if (m.Bugs != null)
            {
                int unread = m.Bugs.Unread();
                // panel.gd:398-399
                bugs = unread == 0 ? GdFormat.F("Bug reports (%d)", m.Bugs.Reports.Count) : GdFormat.F("Bug reports (%d new)", unread);
            }
            sb.Append("<a href=\"/\"").Append(page == "dash" ? " class=\"on\"" : "").Append(">Dashboard</a>");
            sb.Append("<a href=\"/bugs\"").Append(page == "bugs" ? " class=\"on\"" : "").Append('>').Append(Esc(bugs)).Append("</a></header><main>");
        }

        /// <summary>panel.gd:303-391 _dashboard + :509-556 _refresh + :600-660 _rebuild_rooms + :662-689 the log.</summary>
        public static string Dashboard(RoomManager m, string filter)
        {
            var sb = new StringBuilder();
            Head(sb, m, "dash", true);
            long n = m.PlayerCount();
            sb.Append("<div class=\"row\">");
            sb.Append("<div class=\"card\"><h2>PLAYERS ONLINE</h2><div class=\"big\">").Append(GdFormat.Str(n)).Append("</div></div>");
            sb.Append("<div class=\"card\"><h2>SERVERS</h2><div class=\"big\">").Append(GdFormat.F("%d / %d", m.Rooms.Count, m.MaxRooms)).Append("</div></div>");
            sb.Append("<div class=\"card\"><h2>VERSION</h2><div class=\"big\">").Append(Esc(RoomText.VText(m.ContentVersion))).Append("</div><div class=\"small\">")
                .Append(Esc(m.UpdateStatusText())).Append("</div>");
            if (m.UpdateRepo != "")
                sb.Append("<form method=\"post\" action=\"/check-update\"><button>Check for updates</button></form>");
            sb.Append("</div>");
            string lan = m.LanAddresses.Count > 0 ? m.LanAddresses[0] : "?";
            long up = (long)(m.UptimeSeconds());
            sb.Append("<div class=\"card\"><h2>ADDRESS</h2><div class=\"big\" style=\"font-size:22px\">LAN  ").Append(Esc(lan)).Append("</div><div class=\"small\">")
                .Append(Esc(GdFormat.F("UDP %d, rooms %d-%d  ·  up %s", m.Port, m.PortLo, m.PortHi, RoomText.Dur(up)))).Append("</div></div>");
            sb.Append("</div><div class=\"split\"><div class=\"rooms card\"><h2>SERVERS</h2>");
            if (m.Rooms.Count == 0)
                sb.Append("<div class=\"empty\">No servers right now.<br>They appear here when friends start them from the game.</div>");
            var ports = m.Rooms.Keys();
            GdSort.Natural(ports);
            foreach (int rp in ports)
            {
                var r = m.Rooms[rp];
                sb.Append("<div class=\"room\"><div class=\"info\"><div class=\"name\">").Append(Esc(r.Name));
                if (r.Locked)
                    sb.Append("<span class=\"tag pw\">PASSWORD</span>");
                if (r.Pid < 0)
                    sb.Append("<span class=\"tag\">FROM BEFORE RESTART</span>");
                if (!r.Ready)
                    sb.Append("<span class=\"tag st\">STARTING</span>");
                if (r.Closing)
                    sb.Append("<span class=\"tag\">CLOSING</span>");
                sb.Append("</div>");
                string mode = r.Mode;
                string up2 = mode.ToUpperInvariant();
                // panel.gd:640-641 (Godot capitalized the mode title; the heartbeat sends it upper case)
                string doing = mode == "" || up2 == "LOBBY" || up2 == "THE YARD" ? "hanging out in the yard" : "playing " + mode;
                long mins = (long)((m.Clock - r.Started) / 60.0);
                sb.Append("<div class=\"small\" style=\"color:#5a5070\">").Append(Esc(GdFormat.F("%d/%d players  ·  %s  ·  port %d  ·  %s  ·  up %s", r.Players, r.Max, doing, rp,
                    RoomText.VText(r.Version), RoomText.Dur(mins * 60)))).Append("</div>");
                if (r.Names is List<object?> names && names.Count > 0)
                {
                    var parts = new List<string>();
                    foreach (var x in names)
                        parts.Add(GdVar.Str(x));
                    sb.Append("<div class=\"who\">").Append(Esc(string.Join(", ", parts))).Append("</div>");
                }
                string ask = r.Players > 0
                    ? GdFormat.F("Close server '%s'? %d player%s will be kicked.", r.Name, r.Players, r.Players == 1 ? "" : "s")
                    : GdFormat.F("Close server '%s'?", r.Name);
                sb.Append("</div><form method=\"post\" action=\"/close?port=").Append(GdFormat.Str(rp)).Append("\" onsubmit=\"return confirm(this.dataset.q)\" data-q=\"")
                    .Append(Esc(ask)).Append("\"><button class=\"red\">Close</button></form></div>");
            }
            sb.Append("</div><div class=\"logbox\"><h2 style=\"font-size:12px;letter-spacing:.1em;margin:0 0 6px\">LOG</h2><div class=\"filters\">");
            var sources = new List<string> { "manager" };
            foreach (int rp in m.Rooms.Keys())
                if (!sources.Contains(m.Rooms[rp].Name))
                    sources.Add(m.Rooms[rp].Name);
            sb.Append("<a href=\"/\"").Append(filter == "" ? " class=\"on\"" : "").Append(">All</a>");
            foreach (var s in sources)
                sb.Append("<a href=\"/?src=").Append(Esc(System.Uri.EscapeDataString(s))).Append('"').Append(filter == s ? " class=\"on\"" : "").Append('>').Append(Esc(s)).Append("</a>");
            sb.Append("</div><pre>");
            var colors = new Dictionary<string, string>();
            int from = m.Logs.Count > 800 ? m.Logs.Count - 800 : 0;
            for (int i = m.Logs.Count - 1; i >= from; i--)   // newest first (the page has no scroll-following)
            {
                var e = m.Logs[i];
                if (filter != "" && e.Source != filter)
                    continue;
                if (!colors.TryGetValue(e.Source, out var c))
                {
                    c = e.Source == "manager" ? "#ffd23f" : SrcColors[colors.Count % SrcColors.Length];
                    colors[e.Source] = c;
                }
                string hot = e.Line.ToLowerInvariant();
                string cls = "";
                if (hot.Contains("error") || hot.Contains("couldn't") || hot.Contains("failed") || hot.Contains("can't"))
                    cls = "hot";
                else if (hot.Contains("joined") || hot.Contains("installed") || hot.Contains("is up"))
                    cls = "good";
                sb.Append("<span class=\"t\">").Append(Esc(e.Time)).Append("</span>  <span class=\"s\" style=\"color:").Append(c).Append("\">").Append(Esc(e.Source))
                    .Append("</span>  <span class=\"").Append(cls).Append("\">").Append(Esc(e.Line)).Append("</span>\n");
            }
            sb.Append("</pre></div></div></main></body></html>");
            return sb.ToString();
        }

        /// <summary>bug_page.gd:30-133: newest first; unread ones highlighted; each opens to the whole report.</summary>
        public static string BugsPage(RoomManager m, string open)
        {
            var sb = new StringBuilder();
            Head(sb, m, "bugs", false);
            var b = m.Bugs;
            if (b == null)
            {
                sb.Append("<p>No bug report file.</p></main></body></html>");
                return sb.ToString();
            }
            sb.Append("<div class=\"row\" style=\"align-items:center\"><div style=\"flex:1\" class=\"small\">From the game's pause menu (Report a bug / Unstuck). Saved in ")
                .Append(Esc(b.Path)).Append("</div><form method=\"post\" action=\"/bugs/read-all\"><button class=\"dim\">Mark all read</button></form></div>");
            if (b.Reports.Count == 0)
                sb.Append("<div class=\"empty\">No bug reports.</div>");
            for (int i = b.Reports.Count - 1; i >= 0; i--)
            {
                var r = b.Reports[i];
                long n = BugReports.N(r);
                bool unread = !b.IsRead(r);
                sb.Append("<details").Append(open == GdFormat.Str(n) ? " open" : "").Append("><summary").Append(unread ? " class=\"new\"" : "").Append('>')
                    .Append(unread ? "● " : "").Append(Esc(BugReports.Row(r))).Append("</summary><pre>").Append(Esc(BugReports.Detail(r))).Append("</pre>");
                if (unread)
                    sb.Append("<p><form method=\"post\" action=\"/bugs/read?n=").Append(GdFormat.Str(n)).Append("\"><button class=\"dim\">Mark read</button></form></p>");
                sb.Append("</details>");
            }
            sb.Append("</main></body></html>");
            return sb.ToString();
        }
    }
}
