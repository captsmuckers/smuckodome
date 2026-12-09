// Card L2-04 (port/PHASE2.md 4.4): scripts/results.gd -> port/core/Modes/Results.cs, against golden/results
// (tools/port_export/results.gd runs the real functions).
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes
{
    public class ResultsTests
    {
        static Rgba Col(JsonElement e) => new Rgba((float)e[0].GetDouble(), (float)e[1].GetDouble(), (float)e[2].GetDouble(), (float)e[3].GetDouble());
        static float[] C(Rgba c) => new[] { c.R, c.G, c.B, c.A };

        static GdDict<string, object?> Outfit(JsonElement e)
        {
            var d = new GdDict<string, object?>();
            foreach (var p in e.EnumerateObject())
                d[p.Name] = p.Value.ToObject();
            return d;
        }

        static object Card(ResultsCard d) => new
        {
            kind = d.Kind,
            mode = d.Mode,
            title = d.Title,
            fmt = d.Fmt,
            layout = d.Layout,
            head = d.Head,
            sub = d.Sub,
            teams = d.Teams.Select(t => new { t = t.T, name = t.Name, color = C(t.Color), score = t.Score, won = t.Won }).ToList(),
            unit = d.Unit,
            rows = d.Rows.Select(r => new
            {
                pid = r.Pid, name = r.Name, color = C(r.Color), look = r.Look, outfit = r.Outfit, team = r.Team, tcol = C(r.Tcol),
                bot = r.Bot, rank = r.Rank, win = r.Win, mvp = r.Mvp, mvp_pay = r.MvpPay, val = r.Val,
                awards = r.Awards.Select(a => new object[] { a.Title, a.Kind, a.Detail }).ToList(),
                pts = r.Pts, total = r.Total, pay = r.Pay, secs = r.Secs,
            }).ToList(),
            details = d.Details,
            time = d.Time,
        };

        static ResultsSource Source(JsonElement inp)
        {
            string id = inp.Str("mode_id");
            var m = new ResultsSource { ModeId = id, Title = inp.Str("title"), ResultsFormat = inp.Str("results_format") };
            if (inp.Has("lobby") && inp.Get("lobby").TryGetProperty(id, out var lt))
                m.LobbyType = lt.GetString()!;
            if (inp.Has("registry") && inp.Get("registry").TryGetProperty(id, out var meta))
                m.RegistryType = meta.TryGetProperty("type", out var ty) ? ty.GetString()! : "";
            foreach (var p in inp.List("teams"))
                m.Teams[p[0].GetInt32()] = p[1].GetInt32();
            return m;
        }

        [Test]
        public void Build() => Golden.Run("results", "build", item =>
        {
            var inp = item.In;
            var m = Source(inp);
            foreach (var r in inp.List("roster"))
            {
                int pid = r.Int("pid");
                var net = r.Get("net");
                if (net.ValueKind == JsonValueKind.Object)
                {
                    var np = new ResultsPeer();
                    if (net.Has("name")) np.Name = net.Str("name");
                    if (net.Has("color")) np.Color = Col(net.Get("color"));
                    if (net.Has("look")) np.Look = net.Str("look");
                    if (net.Has("outfit")) np.Outfit = Outfit(net.Get("outfit"));
                    m.Players[pid] = np;
                }
                var b = r.Get("body");
                if (b.ValueKind == JsonValueKind.Object)
                    m.Bodies[pid] = new ResultsBody
                    {
                        PName = b.Str("pname"), Color = Col(b.Get("color")), Hat = Col(b.Get("hat")), Team = b.Int("team"),
                        Look = b.Str("look"), Outfit = Outfit(b.Get("outfit")),
                    };
            }
            var tnames = inp.StrList("tnames");
            m.TeamName = t => t >= 0 && t < tnames.Count ? tnames[t] : GdFormat.F("TEAM %d", t + 1);
            var bots = inp.IntList("bots");
            m.IsBotId = pid => bots.Contains(pid);
            var pnames = inp.List("pnames").ToDictionary(p => p[0].GetInt32(), p => p[1].GetString()!);
            m.PNameOf = pid => pnames.TryGetValue(pid, out var s) ? s : "someone";
            foreach (var p in inp.Get("ledger").EnumerateObject())
                m.LedgerPts[p.Name] = p.Value.Long("pts");
            foreach (var p in inp.List("play_time"))
                m.PlayTime[p[0].GetInt32()] = p[1].GetDouble();
            foreach (var p in inp.List("rank"))
                m.Rank[p[0].GetInt32()] = p[1].GetDouble();
            foreach (var a in inp.List("awarded"))
                m.Awarded.Add(new Award(a[0].GetInt32(), a[1].GetString()!, a[2].GetString()!));
            foreach (var p in inp.Get("award_detail").EnumerateObject())
                m.AwardDetail[p.Name] = p.Value.GetString()!;
            m.Unit = inp.Str("unit");
            m.TeamScore = inp.LongList("team_score");
            var pay = new GdDict<int, long>();
            foreach (var p in inp.List("pay"))
                pay[p[0].GetInt32()] = p[1].GetInt64();
            return Card(Results.Build(m, inp.Str("details"), pay, inp.Double("seconds")));
        });

        [Test]
        public void Early() => Golden.Run("results", "early", item =>
        {
            var inp = item.In;
            var m = inp.Bool("has_mode") ? Source(inp) : null;
            return Card(Results.Early(inp.Str("mode_id"), m, inp.Bool("by_host"), inp.Int("yes"), inp.Int("of"), inp.Double("seconds")));
        });

        [Test]
        public void ScoreFrom() => Golden.Run("results", "score_from", item => new { score = Results.ScoreFrom(item.In.Str("txt")) });

        [Test]
        public void ShortLine() => Golden.Run("results", "short_line", item => new
        {
            chip = Results.ShortLine(item.In.Str("txt"), item.In.Str("title")),
        });

        [Test]
        public void RanksShareAPlace()
        {
            var m = new ResultsSource { ModeId = "x", ResultsFormat = "Free-for-all" };
            foreach (int pid in new[] { 1, 2, 3 })
                m.Players[pid] = new ResultsPeer { Name = "P" + pid };
            m.Rank[1] = 2.0;
            m.Rank[2] = 5.0;
            m.Rank[3] = 5.0;
            var d = Results.Build(m, "", new GdDict<int, long>(), 8.0);
            Assert.That(d.Rows.Select(r => r.Pid), Is.EqualTo(new[] { 2, 3, 1 }));
            Assert.That(d.Rows.Select(r => r.Rank), Is.EqualTo(new[] { 1, 1, 3 }));
            Assert.That(d.Head, Is.EqualTo("NO WINNER"));
        }
    }
}
