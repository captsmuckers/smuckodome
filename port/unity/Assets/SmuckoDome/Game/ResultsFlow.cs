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
        public string Kind = "", Mode = "", Title = "", Head = "", Sub = "", Unit = "", Details = "";
        public double Time;
        public readonly List<(int Pid, string Name, int Rank, bool Win, bool Mvp, double Val, long Pay)> Rows = new List<(int, string, int, bool, bool, double, long)>();

        public static CardMsg From(ResultsCard c)
        {
            var m = new CardMsg { Kind = c.Kind, Mode = c.Mode, Title = c.Title, Head = c.Head, Sub = c.Sub, Unit = c.Unit, Details = c.Details, Time = c.Time };
            foreach (var r in c.Rows)
                m.Rows.Add((r.Pid, r.Name, r.Rank, r.Win, r.Mvp, r.Val, r.Pay));
            return m;
        }

        public void Write(NetWriter w)
        {
            w.String(Kind); w.String(Mode); w.String(Title); w.String(Head); w.String(Sub); w.String(Unit); w.String(Details); w.Double(Time);
            w.VarInt(Rows.Count);
            foreach (var r in Rows)
            {
                w.VarInt(r.Pid); w.String(r.Name); w.VarInt(r.Rank); w.Bool(r.Win); w.Bool(r.Mvp); w.Double(r.Val); w.Long(r.Pay);
            }
        }

        public void Read(NetReader r)
        {
            Kind = r.String(); Mode = r.String(); Title = r.String(); Head = r.String(); Sub = r.String(); Unit = r.String(); Details = r.String(); Time = r.Double();
            Rows.Clear();
            long n = r.VarInt();
            if (n < 0 || n > 64)
                throw new ArgumentException("bad card row count");
            for (long i = 0; i < n; i++)
                Rows.Add(((int)r.VarInt(), r.String(), (int)r.VarInt(), r.Bool(), r.Bool(), r.Double(), r.Long()));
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
    /// ledger, the end-match vote for non-hosts, the card UI.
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
                Teams = m.Teams, Rank = m.ResultsRank(), Unit = m.ResultsUnit(),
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
