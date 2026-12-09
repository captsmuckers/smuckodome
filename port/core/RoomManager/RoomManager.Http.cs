using System;
using System.Collections.Generic;
using System.Text;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.RoomManager
{
    /// <summary>One HTTP answer (the program writes "HTTP/1.1 {Status} {Reason}", Content-Type, Content-Length and
    /// "Connection: close", as directory.gd:325-332 did).</summary>
    public sealed class HttpReply
    {
        public int Status = 200;
        public string Reason = "OK";
        public string ContentType = "text/plain; charset=utf-8";
        public byte[] Body = new byte[0];
        public string Location = "";

        public static HttpReply NotFound() => new HttpReply { Status = 404, Reason = "Not Found" };

        public static HttpReply Text(string contentType, string body) => new HttpReply { ContentType = contentType, Body = Encoding.UTF8.GetBytes(body) };

        public static HttpReply SeeOther(string where) => new HttpReply { Status = 303, Reason = "See Other", Location = where };
    }

    /// <summary>
    /// The tiny HTTP server on --http-port (directory.gd:307-336 _http_tick). Godot served GET /content.pck and GET
    /// /version. Unity has no content packs (clients update from GitHub Releases), so /content.pck is gone (404) and
    /// /version stays. The old server window (scripts/server/panel.gd, bug_page.gd) becomes pages here:
    ///   GET  /             dashboard: players, servers, version + update status, LAN address, uptime, rooms, log
    ///   GET  /status.json  the same as JSON
    ///   GET  /bugs         bug reports, newest first; POST /bugs/read?n=N, POST /bugs/read-all
    ///   POST /close?port=N close a lobby; POST /check-update
    /// The pages answer only loopback and private (LAN) addresses that did not come through a reverse proxy
    /// (--status=lan, the default), only loopback (--status=local) or nobody (--status=off); everyone else gets 404.
    /// </summary>
    public sealed partial class RoomManager
    {
        /// <summary>--status: lan | local | off.</summary>
        public string StatusMode = "lan";
        /// <summary>The bug report list the pages show (set by the program; null = no bug page).</summary>
        public BugReports? Bugs;
        /// <summary>This machine's LAN addresses (os_tools.gd lan_addresses), set by the program.</summary>
        public List<string> LanAddresses = new List<string>();

        /// <summary>May this address see the status pages?</summary>
        public bool StatusAllowed(string ip, bool proxied)
        {
            if (proxied || StatusMode == "off")
                return false;
            string a = GdStrings.TrimPrefix(ip, "::ffff:");
            if (RoomText.IsLocal(ip) || a == "127.0.0.1")
                return true;
            if (StatusMode != "lan")
                return false;
            string low = a.ToLowerInvariant();
            return RoomText.PrivateRank(a) >= 0 || low.StartsWith("fd", StringComparison.Ordinal) || low.StartsWith("fe80:", StringComparison.Ordinal);
        }

        /// <summary>One request. <paramref name="target"/> is the request line's second word (path and query);
        /// <paramref name="proxied"/> = it carried X-Forwarded-For / X-Real-IP / Forwarded.</summary>
        public HttpReply HandleHttp(string method, string target, string ip, bool proxied)
        {
            string path = target;
            string query = "";
            int q = target.IndexOf('?');
            if (q >= 0)
            {
                path = target.Substring(0, q);
                query = target.Substring(q + 1);
            }
            if (path == "/version")
                return HttpReply.Text("application/json", GdJson.Stringify(ContentInfo));
            if (!StatusAllowed(ip, proxied))
                return HttpReply.NotFound();
            bool post = method == "POST";
            switch (path)
            {
                case "/":
                    return HttpReply.Text("text/html; charset=utf-8", StatusPage.Dashboard(this, QueryArg(query, "src")));
                case "/status.json":
                    return HttpReply.Text("application/json", GdJson.Stringify(StatusJson()));
                case "/bugs":
                    return HttpReply.Text("text/html; charset=utf-8", StatusPage.BugsPage(this, QueryArg(query, "open")));
                case "/bugs.json":
                {
                    var l = new List<object?>();
                    if (Bugs != null)
                        foreach (var r in Bugs.Reports)
                            l.Add(r);
                    return HttpReply.Text("application/json", GdJson.Stringify(l));
                }
                case "/close":
                    if (!post)
                        return HttpReply.NotFound();
                    CloseRoom((int)GdVar.Int(QueryArg(query, "port")));
                    return HttpReply.SeeOther("/");
                case "/check-update":
                    if (!post)
                        return HttpReply.NotFound();
                    if (UpdateRepo != "" && _upd == null)
                        UpdateStatus = "checking...";
                    CheckUpdateNow();
                    return HttpReply.SeeOther("/");
                case "/bugs/read":
                    if (!post || Bugs == null)
                        return HttpReply.NotFound();
                    Bugs.MarkRead(GdVar.Int(QueryArg(query, "n")));
                    return HttpReply.SeeOther("/bugs");
                case "/bugs/read-all":
                    if (!post || Bugs == null)
                        return HttpReply.NotFound();
                    Bugs.MarkAll();
                    return HttpReply.SeeOther("/bugs");
            }
            return HttpReply.NotFound();
        }

        static string QueryArg(string query, string key)
        {
            foreach (var part in query.Split('&'))
            {
                int eq = part.IndexOf('=');
                string k = eq >= 0 ? part.Substring(0, eq) : part;
                if (k == key)
                    return eq >= 0 ? Uri.UnescapeDataString(part.Substring(eq + 1).Replace('+', ' ')) : "";
            }
            return "";
        }

        /// <summary>What the old server window showed (panel.gd:509-556), as JSON.</summary>
        public GdDict<string, object?> StatusJson()
        {
            var rooms = new List<object?>();
            var ports = Rooms.Keys();
            GdSort.Natural(ports);
            foreach (int rp in ports)
            {
                var r = Rooms[rp];
                rooms.Add(new GdDict<string, object?>
                {
                    ["port"] = (long)rp, ["name"] = r.Name, ["players"] = r.Players, ["max"] = r.Max, ["mode"] = r.Mode, ["names"] = r.Names,
                    ["version"] = r.Version, ["ready"] = r.Ready, ["locked"] = r.Locked, ["adopted"] = r.Pid < 0, ["closing"] = r.Closing,
                    ["up_secs"] = (long)(_clock - r.Started),
                });
            }
            var lan = new List<object?>();
            foreach (var a in LanAddresses)
                lan.Add(a);
            return new GdDict<string, object?>
            {
                ["version"] = ContentVersion, ["players"] = PlayerCount(), ["rooms"] = rooms, ["max_rooms"] = (long)MaxRooms,
                ["update_status"] = UpdateStatusText(), ["uptime_secs"] = (long)UptimeSeconds(), ["lan"] = lan,
                ["port"] = (long)Port, ["room_ports"] = GdFormat.F("%d-%d", PortLo, PortHi),
                ["bugs_unread"] = (long)(Bugs?.Unread() ?? 0), ["bugs_total"] = (long)(Bugs?.Reports.Count ?? 0),
            };
        }

        /// <summary>panel.gd:529.</summary>
        public double UptimeSeconds() => _host.UnixTime() - StartedAt;

        /// <summary>panel.gd:520.</summary>
        public string UpdateStatusText() => UpdateStatus != "" ? UpdateStatus : (UpdateRepo != "" ? "auto-update on" : "auto-update off");
    }
}
