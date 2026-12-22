using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Players;

namespace SmuckoDome.Core.Modes
{
    /// <summary>A Net.players row as results.gd reads it (net.gd roster): every field may be missing.</summary>
    public sealed class ResultsPeer
    {
        /// <summary>"name" (null = missing).</summary>
        public string? Name;
        /// <summary>"color" (null = missing).</summary>
        public Rgba? Color;
        /// <summary>"look" (null = missing).</summary>
        public string? Look;
        /// <summary>"outfit" (null = missing).</summary>
        public GdDict<string, object?>? Outfit;
    }

    /// <summary>The player body fields results.gd reads (player.gd).</summary>
    public sealed class ResultsBody
    {
        public string PName = "";
        public Rgba Color = new Rgba(190f / 255f, 190f / 255f, 190f / 255f);
        /// <summary>The team hat colour (alpha 0 = no hat).</summary>
        public Rgba Hat = new Rgba(0, 0, 0, 0);
        public int Team = -1;
        public string Look = "";
        public GdDict<string, object?> Outfit = new GdDict<string, object?>();
    }

    /// <summary>Everything results.gd reads from <c>game</c>, <c>mode</c> and <c>Net</c> when a match ends.</summary>
    public sealed class ResultsSource
    {
        /// <summary>game.mode_id.</summary>
        public string ModeId = "";
        /// <summary>mode.title.</summary>
        public string Title = "";
        /// <summary>mode.results_format (mode.gd:498).</summary>
        public string ResultsFormat = "";
        /// <summary>lobby.gd type_of(game.mode_id) ("" = not listed).</summary>
        public string LobbyType = "";
        /// <summary>Registry.meta(game.mode_id).get("type", "") when Registry.has(game.mode_id), else null.</summary>
        public string? RegistryType;
        /// <summary>Net.players (iterated: the card's order before sorting).</summary>
        public GdDict<int, ResultsPeer> Players = new GdDict<int, ResultsPeer>();
        /// <summary>game.players_by_peer.</summary>
        public Dictionary<int, ResultsBody> Bodies = new Dictionary<int, ResultsBody>();
        /// <summary>Net.ledger name -&gt; "pts".</summary>
        public Dictionary<string, long> LedgerPts = new Dictionary<string, long>();
        /// <summary>mode.teams.</summary>
        public GdDict<int, int> Teams = new GdDict<int, int>();
        /// <summary>mode.play_time.</summary>
        public GdDict<int, double> PlayTime = new GdDict<int, double>();
        /// <summary>mode.awarded.</summary>
        public List<Award> Awarded = new List<Award>();
        /// <summary>mode.award_detail ("pid|title" -&gt; detail).</summary>
        public GdDict<string, string> AwardDetail = new GdDict<string, string>();
        /// <summary>mode.results_rank() (mode.gd:501-502: scores, else credit_by).</summary>
        public GdDict<int, double> Rank = new GdDict<int, double>();
        /// <summary>The order they came in, where the mode knows it (a race: pid -> 1, 2, 3 ...). Empty = by <see cref="Results.Better"/>.</summary>
        public GdDict<int, int> Places = new GdDict<int, int>();
        /// <summary>mode.results_unit().</summary>
        public string Unit = "";
        /// <summary>mode.team_score() ([] = none).</summary>
        public List<long> TeamScore = new List<long>();
        /// <summary>mode.team_name(t).</summary>
        public Func<int, string> TeamName = TeamRules.DefaultTeamName;
        /// <summary>mode.is_bot_id(pid).</summary>
        public Func<int, bool> IsBotId = _ => false;
        /// <summary>mode.pname_of(pid).</summary>
        public Func<int, string> PNameOf = _ => "someone";
    }

    /// <summary>One row of the card (results.gd:11-13). Awards are [title, "fame"|"shame", detail].</summary>
    public sealed class ResultsRow
    {
        public int Pid;
        public string Name = "";
        public Rgba Color;
        public string Look = "";
        public GdDict<string, object?> Outfit = new GdDict<string, object?>();
        public int Team;
        public Rgba Tcol;
        public bool Bot;
        public int Rank;
        public bool Win;
        public bool Mvp;
        public long MvpPay;
        public double Val;
        public List<(string Title, string Kind, string Detail)> Awards = new List<(string, string, string)>();
        public long Pts;
        public long Total;
        public long Pay;
        public long Secs;
    }

    /// <summary>A team chip of the card (results.gd:10).</summary>
    public sealed class ResultsTeam
    {
        public int T;
        public string Name = "";
        public Rgba Color;
        public long Score;
        public bool Won;
    }

    /// <summary>The results card (results.gd:8-11): plain data, the HUD draws it.</summary>
    public sealed class ResultsCard
    {
        public string Kind = "match";
        public string Mode = "";
        public string Title = "";
        public string Fmt = "";
        public string Layout = "ffa";
        public string Head = "";
        public string Sub = "";
        public List<ResultsTeam> Teams = new List<ResultsTeam>();
        public string Unit = "";
        public List<ResultsRow> Rows = new List<ResultsRow>();
        public string Details = "";
        public double Time;
    }

    /// <summary>
    /// scripts/results.gd: the end-of-match results card's data (server side), built right after match_pay() and
    /// Net.record_round(). Engine side: game.gd sends it, the HUD draws it (results_card.gd).
    /// </summary>
    public static class Results
    {
        /// <summary>net.gd:509 POINTS.</summary>
        static long Points(string kind) => kind == "win" ? 3 : kind == "fame" ? 1 : 0;

        /// <summary>Godot Color.GRAY (190/255).</summary>
        static readonly Rgba Gray = new Rgba(190f / 255f, 190f / 255f, 190f / 255f);

        /// <summary>results.gd:20-35 format_of: the mode's own, lobby.gd's type, the registry META, else Teams when
        /// both teams 0 and 1 have someone, else Free-for-all.</summary>
        public static string FormatOf(ResultsSource m)
        {
            string f = m.ResultsFormat;
            if (f != "")
                return f;
            f = m.LobbyType;
            if (f == "" && m.RegistryType != null)
                f = m.RegistryType;
            if (f == "")
            {
                bool t0 = false, t1 = false;
                foreach (var kv in m.Teams)
                {
                    if (kv.Value == 0) t0 = true;
                    if (kv.Value == 1) t1 = true;
                }
                f = t0 && t1 ? "Teams" : "Free-for-all";
            }
            return f;
        }

        /// <summary>results.gd:39-50 _ids: connected players, then bodies that played (play time or an award).</summary>
        static List<int> Ids(ResultsSource m)
        {
            var output = new List<int>();
            foreach (var kv in m.Players)
                output.Add(kv.Key);
            foreach (var kv in m.PlayTime)
                if (!output.Contains(kv.Key) && m.Bodies.ContainsKey(kv.Key))
                    output.Add(kv.Key);
            foreach (var a in m.Awarded)
                if (!output.Contains(a.Peer) && m.Bodies.ContainsKey(a.Peer))
                    output.Add(a.Peer);
            return output;
        }

        /// <summary>results.gd:53-124 build: rows best first with shared ranks, the head line and, for Teams with
        /// both teams present, the team chips. <paramref name="pay"/> = Smuckbucks paid per peer.</summary>
        public static ResultsCard Build(ResultsSource m, string details, GdDict<int, long> pay, double seconds)
        {
            string fmt = FormatOf(m);
            var rankD = m.Rank;
            var rows = new List<ResultsRow>();
            foreach (int pid in Ids(m))
            {
                m.Bodies.TryGetValue(pid, out var body);
                var np = m.Players.Get(pid, null!) ?? new ResultsPeer();
                string nm = body != null && body.PName != "" ? body.PName : (np.Name ?? m.PNameOf(pid));
                int t = m.Teams.Get(pid, -1);
                Rgba tcol = Rgba.White;
                if (t >= 0)
                {
                    tcol = t < TeamRules.TeamColors.Length ? TeamRules.TeamColors[t] : Rgba.White;
                    if (body != null && body.Hat.A > 0.0f && body.Team == t)
                        tcol = new Rgba(body.Hat.R, body.Hat.G, body.Hat.B, 1.0f);
                }
                var row = new ResultsRow
                {
                    Pid = pid,
                    Name = nm,
                    Color = np.Color ?? (body != null ? body.Color : Gray),
                    Look = Looks.Resolve(body != null ? body.Look : (np.Look ?? ""), nm),
                    Outfit = (body != null ? body.Outfit : (np.Outfit ?? new GdDict<string, object?>())).Duplicate(),
                    Team = t,
                    Tcol = tcol,
                    Bot = m.IsBotId(pid),
                    Val = rankD.Has(pid) ? rankD[pid] : -1.0,
                    Total = m.Players.Has(pid) ? m.LedgerPts.TryGetValue(nm, out long lp) ? lp : 0 : 0,
                    Pay = pay.Has(pid) ? pay[pid] : -1,
                    Secs = (long)m.PlayTime.Get(pid, 0.0),
                };
                foreach (var a in m.Awarded)
                {
                    if (a.Peer != pid)
                        continue;
                    string kind = a.Kind;
                    if (kind == "win")
                    {
                        row.Win = true;
                        row.Pts += Points("win");
                    }
                    else if (kind == "fame" || kind == "shame")
                    {
                        row.Pts += Points(kind);
                        row.Awards.Add((a.Title, kind, m.AwardDetail.Get(GdFormat.F("%d|%s", pid, a.Title), "")));
                    }
                    else if (GdStrings.BeginsWith(kind, "pay:") && a.Title == "MVP")
                    {
                        row.Mvp = true;
                        row.MvpPay = GdVar.Int(kind.Substring(4));
                    }
                }
                rows.Add(row);
            }
            GdSort.Custom(rows, Better);
            // Ranks: equal (win, value, points) share a place ("1, 1, 3").
            for (int i = 0; i < rows.Count; i++)
                rows[i].Rank = i == 0 || Better(rows[i - 1], rows[i]) ? i + 1 : rows[i - 1].Rank;
            if (!m.Places.IsEmpty)
            {   // (whoever isn't in the order comes after it)
                GdSort.Custom(rows, (a, b) => m.Places.Get(a.Pid, int.MaxValue) < m.Places.Get(b.Pid, int.MaxValue));
                foreach (var r in rows)
                {
                    r.Rank = m.Places.Get(r.Pid, m.Places.Count + 1);
                    r.Win = r.Rank == 1;   // (whoever came first, a CPU too; the best person's pay and record go by the award, as ever)
                }
            }
            var d = new ResultsCard
            {
                Kind = "match", Mode = m.ModeId, Title = m.Title, Fmt = fmt, Layout = "ffa", Head = "", Sub = "",
                Unit = m.Unit, Rows = rows, Details = details, Time = seconds,
            };
            var winners = new List<ResultsRow>();
            foreach (var r in rows)
                if (r.Win)
                    winners.Add(r);
            var hasT = new bool[2];
            foreach (var r in rows)
                if (r.Team == 0 || r.Team == 1)
                    hasT[r.Team] = true;
            if (fmt == "Teams" && hasT[0] && hasT[1])
            {
                d.Layout = "teams";
                var won = new GdDict<int, bool>();
                foreach (var r in winners)
                    if (r.Team >= 0)
                        won[r.Team] = true;
                List<long> sc = m.TeamScore;
                if (sc.Count < 2)
                    sc = ScoreFrom(details);
                for (int t = 0; t < 2; t++)
                {
                    Rgba col = TeamRules.TeamColors[t];
                    foreach (var r in rows)
                    {
                        if (r.Team == t)
                        {
                            col = r.Tcol;
                            break;
                        }
                    }
                    d.Teams.Add(new ResultsTeam
                    {
                        T = t, Name = m.TeamName(t), Color = col, Score = sc.Count >= 2 ? sc[t] : -1,
                        Won = won.Count == 1 && won.Has(t),
                    });
                }
                d.Head = won.Count == 1 ? GdFormat.F("%s WINS", m.TeamName(won.Keys()[0])) : "DRAW";
                if (sc.Count >= 2)
                    d.Sub = GdFormat.F("%d - %d", sc[0], sc[1]);
            }
            else if (fmt == "Co-op")
            {
                d.Head = winners.Count > 0 ? "NAILED IT!" : "GAME OVER";
                d.Sub = ShortLine(details, m.Title);
            }
            else
            {
                d.Head = winners.Count == 0 ? "NO WINNER" : (winners.Count == 1 ? "WINNER" : "WINNERS");
            }
            return d;
        }

        /// <summary>results.gd:128-133 early: the card for a match ended by the host or a vote (no ranks, no pay).
        /// <paramref name="m"/> null = no mode.</summary>
        public static ResultsCard Early(string modeId, ResultsSource? m, bool byHost, int yes, int of, double seconds) => new ResultsCard
        {
            Kind = "early", Mode = modeId, Title = m != null ? m.Title : "", Fmt = m != null ? FormatOf(m) : "",
            Layout = "ffa", Head = "MATCH ENDED EARLY", Sub = byHost ? "HOST CALLED IT" : GdFormat.F("VOTE %d / %d", yes, of),
            Unit = "", Details = "", Time = seconds,
        };

        /// <summary>results.gd:137-146 _better: winners, then the mode's value, party points this match, the MVP.</summary>
        public static bool Better(ResultsRow a, ResultsRow b)
        {
            if (a.Win != b.Win)
                return a.Win;
            if (!GdMath.IsEqualApprox(a.Val, b.Val))
                return a.Val > b.Val;
            if (a.Pts != b.Pts)
                return a.Pts > b.Pts;
            if (a.Mvp != b.Mvp)
                return a.Mvp;
            return false;
        }

        static readonly Regex ScoreRe = new Regex("([0-9]+)\\s*-\\s*([0-9]+)", RegexOptions.CultureInvariant);

        /// <summary>results.gd:151-163 _score_from: "RED WINS 3-1" / "DRAW  2 - 2" in the first three lines -&gt;
        /// [red, blue] ("BLUE WINS 3-1": the winner's score first, so swapped). [] = none.</summary>
        public static List<long> ScoreFrom(string txt)
        {
            var lines = SplitNoEmpty(txt);
            for (int i = 0; i < Math.Min(3, lines.Count); i++)
            {
                var mt = ScoreRe.Match(lines[i]);
                if (!mt.Success)
                    continue;
                long a = GdVar.Int(mt.Groups[1].Value);
                long b = GdVar.Int(mt.Groups[2].Value);
                string up = lines[i].ToUpperInvariant();
                if (GdStrings.BeginsWith(up, "BLUE"))
                    return new List<long> { b, a };
                if (GdStrings.BeginsWith(up, "RED") || up.Contains("DRAW"))
                    return new List<long> { a, b };
            }
            return new List<long>();
        }

        /// <summary>results.gd:167-176 _short_line: Co-op's own headline as a chip if 34 characters or fewer.</summary>
        public static string ShortLine(string txt, string title)
        {
            foreach (string l in SplitNoEmpty(txt))
            {
                string s = GdStrings.StripEdges(l);
                if (s == "" || s.ToUpperInvariant() == title.ToUpperInvariant())
                    continue;
                if (s.Contains("MVP") || s.Contains("Smuckbucks"))
                    return "";   // (match_pay's lines: the mode itself said nothing)
                return CodePoints(s) <= 34 ? s.ToUpperInvariant() : "";
            }
            return "";
        }

        /// <summary>String.split("\n", false).</summary>
        static List<string> SplitNoEmpty(string txt)
        {
            var output = new List<string>();
            foreach (string p in txt.Split('\n'))
                if (p != "")
                    output.Add(p);
            return output;
        }

        static int CodePoints(string s)
        {
            int n = 0;
            for (int i = 0; i < s.Length; i++)
            {
                if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
                    i++;
                n++;
            }
            return n;
        }
    }
}
