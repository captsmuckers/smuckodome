using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Modes;

namespace SmuckoDome.Game
{
    /// <summary>game.gd:1172 _c_card(d), the slice's card (MessageIds.Card, server -&gt; clients, reliable): the head,
    /// the sub line, and one row per person (name, place, won, MVP, value, pay).</summary>
    public sealed class CardMsg : INetMessage
    {
        public string Kind = "", Mode = "", Title = "", Head = "", Sub = "", Unit = "", Details = "", Fmt = "", Layout = "ffa";
        public double Time;
        public readonly List<(int Pid, string Name, int Rank, bool Win, bool Mvp, double Val, long Pay)> Rows = new List<(int, string, int, bool, bool, double, long)>();
        /// <summary>The rest of each row (section 7 #12: the real card needs all of results.gd's row): colour, team and its
        /// colour, bot, MVP pay, party points, seconds in play, the awards [title, kind, detail].</summary>
        public readonly List<(Rgba Color, int Team, Rgba Tcol, bool Bot, long MvpPay, long Pts, long Total, long Secs, List<(string, string, string)> Awards)> More =
            new List<(Rgba, int, Rgba, bool, long, long, long, long, List<(string, string, string)>)>();
        public readonly List<(int T, string Name, Rgba Color, long Score, bool Won)> Teams = new List<(int, string, Rgba, long, bool)>();
        /// <summary>Each row's look and outfit (slot -&gt; item), for its portrait (portrait.gd).</summary>
        public readonly List<(string Look, List<(string, string)> Outfit)> Looks = new List<(string, List<(string, string)>)>();

        public static CardMsg From(ResultsCard c)
        {
            var m = new CardMsg { Kind = c.Kind, Mode = c.Mode, Title = c.Title, Head = c.Head, Sub = c.Sub, Unit = c.Unit, Details = c.Details, Time = c.Time, Fmt = c.Fmt, Layout = c.Layout };
            foreach (var r in c.Rows)
            {
                m.Rows.Add((r.Pid, r.Name, r.Rank, r.Win, r.Mvp, r.Val, r.Pay));
                m.More.Add((r.Color, r.Team, r.Tcol, r.Bot, r.MvpPay, r.Pts, r.Total, r.Secs, new List<(string, string, string)>(r.Awards)));
                var of = new List<(string, string)>();
                foreach (var kv in r.Outfit)
                    if (kv.Value is string v && v != "")
                        of.Add((kv.Key, v));
                m.Looks.Add((r.Look, of));
            }
            foreach (var t in c.Teams)
                m.Teams.Add((t.T, t.Name, t.Color, t.Score, t.Won));
            return m;
        }

        /// <summary>The card back as Core's ResultsCard (what the results card view draws).</summary>
        public ResultsCard ToCard()
        {
            var c = new ResultsCard { Kind = Kind, Mode = Mode, Title = Title, Head = Head, Sub = Sub, Unit = Unit, Details = Details, Time = Time, Fmt = Fmt, Layout = Layout };
            for (int i = 0; i < Rows.Count; i++)
            {
                var r = Rows[i];
                var row = new ResultsRow { Pid = r.Pid, Name = r.Name, Rank = r.Rank, Win = r.Win, Mvp = r.Mvp, Val = r.Val, Pay = r.Pay, Team = -1 };
                if (i < More.Count)
                {
                    var x = More[i];
                    row.Color = x.Color; row.Team = x.Team; row.Tcol = x.Tcol; row.Bot = x.Bot; row.MvpPay = x.MvpPay; row.Pts = x.Pts; row.Total = x.Total; row.Secs = x.Secs;
                    row.Awards.AddRange(x.Awards);
                }
                if (i < Looks.Count)
                {
                    row.Look = Looks[i].Look;
                    foreach (var (k, v) in Looks[i].Outfit)
                        row.Outfit[k] = v;
                }
                c.Rows.Add(row);
            }
            foreach (var t in Teams)
                c.Teams.Add(new ResultsTeam { T = t.T, Name = t.Name, Color = t.Color, Score = t.Score, Won = t.Won });
            return c;
        }

        static void Col(NetWriter w, Rgba c) { w.Float(c.R); w.Float(c.G); w.Float(c.B); w.Float(c.A); }
        static Rgba Col(NetReader r) => new Rgba(r.Float(), r.Float(), r.Float(), r.Float());

        public void Write(NetWriter w)
        {
            w.String(Kind); w.String(Mode); w.String(Title); w.String(Head); w.String(Sub); w.String(Unit); w.String(Details); w.Double(Time);
            w.String(Fmt); w.String(Layout);
            w.VarInt(Rows.Count);
            for (int i = 0; i < Rows.Count; i++)
            {
                var r = Rows[i];
                w.VarInt(r.Pid); w.String(r.Name); w.VarInt(r.Rank); w.Bool(r.Win); w.Bool(r.Mvp); w.Double(r.Val); w.Long(r.Pay);
                var x = i < More.Count ? More[i] : (default(Rgba), -1, default(Rgba), false, 0L, 0L, 0L, 0L, new List<(string, string, string)>());
                Col(w, x.Item1); w.VarInt(x.Item2); Col(w, x.Item3); w.Bool(x.Item4); w.Long(x.Item5); w.Long(x.Item6); w.Long(x.Item7); w.Long(x.Item8);
                w.VarInt(x.Item9.Count);
                foreach (var a in x.Item9)
                {
                    w.String(a.Item1); w.String(a.Item2); w.String(a.Item3);
                }
                var lk = i < Looks.Count ? Looks[i] : ("", new List<(string, string)>());
                w.String(lk.Item1);
                w.VarInt(lk.Item2.Count);
                foreach (var (k, v) in lk.Item2)
                {
                    w.String(k); w.String(v);
                }
            }
            w.VarInt(Teams.Count);
            foreach (var t in Teams)
            {
                w.VarInt(t.T); w.String(t.Name); Col(w, t.Color); w.Long(t.Score); w.Bool(t.Won);
            }
        }

        public void Read(NetReader r)
        {
            Kind = r.String(); Mode = r.String(); Title = r.String(); Head = r.String(); Sub = r.String(); Unit = r.String(); Details = r.String(); Time = r.Double();
            Fmt = r.String(); Layout = r.String();
            Rows.Clear();
            More.Clear();
            Looks.Clear();
            Teams.Clear();
            long n = r.VarInt();
            if (n < 0 || n > 64)
                throw new ArgumentException("bad card row count");
            for (long i = 0; i < n; i++)
            {
                Rows.Add(((int)r.VarInt(), r.String(), (int)r.VarInt(), r.Bool(), r.Bool(), r.Double(), r.Long()));
                var col = Col(r);
                int team = (int)r.VarInt();
                var tcol = Col(r);
                bool bot = r.Bool();
                long mvp = r.Long(), pts = r.Long(), total = r.Long(), secs = r.Long();
                long na = r.VarInt();
                if (na < 0 || na > 32)
                    throw new ArgumentException("bad card award count");
                var aw = new List<(string, string, string)>();
                for (long k = 0; k < na; k++)
                    aw.Add((r.String(), r.String(), r.String()));
                More.Add((col, team, tcol, bot, mvp, pts, total, secs, aw));
                string look = r.String();
                long no = r.VarInt();
                if (no < 0 || no > 16)
                    throw new ArgumentException("bad card outfit count");
                var outfit = new List<(string, string)>();
                for (long k = 0; k < no; k++)
                    outfit.Add((r.String(), r.String()));
                Looks.Add((look, outfit));
            }
            long nt = r.VarInt();
            if (nt < 0 || nt > 8)
                throw new ArgumentException("bad card team count");
            for (long i = 0; i < nt; i++)
                Teams.Add(((int)r.VarInt(), r.String(), Col(r), r.Long(), r.Bool()));
        }

        /// <summary>One line for logs and labs: "HEAD | 1. Name (val) W M | 2. ...".</summary>
        public string Line()
        {
            var parts = new List<string> { Head + (Sub != "" ? " / " + Sub : "") };
            foreach (var r in Rows)
                parts.Add(GdFormat.F("%d. %s (%s)%s%s", (long)r.Rank, r.Name, Math.Round(r.Val, 2).ToString(System.Globalization.CultureInfo.InvariantCulture), r.Win ? " WIN" : "", r.Mvp ? " MVP" : ""));
            return string.Join(" | ", parts);
        }
    }

    /// <summary>game.gd:520 end_request(pid) from a client (the pause menu's Back to the yard; MessageIds.AskEndMatch).</summary>
    public sealed class EndAskMsg : INetMessage
    {
        public void Write(NetWriter w) => w.Bool(true);
        public void Read(NetReader r) => r.Bool();
    }

    /// <summary>
    /// The end of a match (PHASE2 step 11): game.gd:426-438 finish_match (results text + match pay into Core
    /// Results.Build, the "Round over" log, the card to everyone, RESULTS_TIME on the clock), game.gd:388-392 (the yard
    /// loads when it runs out), game.gd:465-470 end_request by the host (MATCH ENDED EARLY, 5 s, no pay).
    /// TODO-L2: the wallet and the pay it records (pay shows 0 / the length pay lines only), records, the party
    /// ledger, the end-match vote for non-hosts.
    /// </summary>
    public static class ResultsFlow
    {
        public const double ResultsTime = 10.0;   // game.gd:49
        public const double EarlyTime = 5.0;      // game.gd:522

        /// <summary>Everything Results.Build reads, from the session and its mode.</summary>
        public static ResultsSource Source(GameSession g)
        {
            var m = g.Mode!;
            var src = new ResultsSource
            {
                ModeId = g.ModeId, Title = m.Title, ResultsFormat = m.ResultsFormat,
                LobbyType = g.Modes.MetaOf(g.ModeId)?.Type ?? "",
                RegistryType = g.Modes.MetaOf(g.ModeId)?.Type,
                Teams = m.Teams, Rank = m.ResultsRank(), Places = m.ResultsPlaces(), Unit = m.ResultsUnit(),
                TeamName = m.TeamName, IsBotId = pid => m.Scoring != null && m.IsBotId(pid), PNameOf = m.PNameOf,
            };
            foreach (var t in m.TeamScore())
                src.TeamScore.Add(t);
            if (m.Scoring != null)
            {
                src.PlayTime = m.Scoring.PlayTime;
                src.Awarded = m.Scoring.Awarded;
                src.AwardDetail = m.Scoring.AwardDetail;
            }
            foreach (var kv in g.Roster.Players)
                src.Players[kv.Key] = new ResultsPeer { Name = kv.Value.Name, Color = kv.Value.Color, Look = kv.Value.Look };
            foreach (var kv in g.PlayersByPeer)
                if (kv.Value != null)
                    src.Bodies[kv.Key] = new ResultsBody { PName = kv.Value.PName, Team = m.Teams.TryGetValue(kv.Key, out var tt) ? tt : -1 };
            return src;
        }

        /// <summary>game.gd:426-438 finish_match.</summary>
        public static ResultsCard Finish(GameSession g)
        {
            var m = g.Mode!;
            string txt = m.ResultsText();
            if (m.Scoring != null)
            {
                var pay = m.MatchPay();
                if (pay.Count > 0)
                    txt += "\n\n" + string.Join("\n", pay);
            }
            var awarded = m.Scoring != null ? m.Scoring.Awarded : new List<Award>();
            g.Wallets.PayRound(awarded);   // game.gd:434 record_round -> _pay_round
            var ro = (Roster)g.Roster;
            ro.Party.RecordRound(awarded, ro.Names());   // (net.gd:512-533: the party ledger the Hall of Fame board shows)
            ((IRoster)g.Roster).LogLine("Round over:\n" + txt + "\n\n" + ro.Party.StandingsLine());
            var paid = new GdDict<int, long>();
            foreach (var kv in g.Wallets.LastPay) paid[kv.Key] = kv.Value;
            return Results.Build(Source(g), txt, paid, ResultsTime);
        }

        /// <summary>game.gd:509-528 _end_early (the host called it).</summary>
        public static ResultsCard Early(GameSession g, string why, bool practice = false)
        {
            ((IRoster)g.Roster).LogLine((practice ? "Practice ended early: " : "Match ended early: ") + why);
            return Results.Early(g.ModeId, g.Mode != null ? Source(g) : null, true, 0, 0, EarlyTime);
        }
    }
}
