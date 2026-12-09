// scripts/modes/mode.gd (awards, titles, MVP, match pay, ranking, lives, teams) -> port/core/Modes/Scoring.cs, against
// golden/rounds scoring, match_pay and team_of (tools/port_export/rounds.gd runs the real mode.gd functions), plus a few
// direct checks of the tie rules the golden data depends on.
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes
{
    public class ModeScoringTests
    {
        static readonly int[] Ids = { 1, 2, 3, 900, 901, 950, 77, 4, 5 };

        /// <summary>The exporter's _roster: [pid, kind, name] rows; lab on or off.</summary>
        static FakeRoster Roster(GoldenItem item)
        {
            var r = new FakeRoster { LabName = item.In.Str("lab") };
            foreach (var row in item.In.List("roster"))
            {
                string kind = row.Str(1);
                var b = r.Join(row.Int(0), row.Str(2), kind);
                if (b != null && kind != "human")
                    b.PName = row.Str(2) + "B";
            }
            return r;
        }

        static GdDict<int, double> Doubles(JsonElement e)
        {
            var d = new GdDict<int, double>();
            foreach (var p in e.EnumerateArray())
                d[p[0].GetInt32()] = p[1].GetDouble();
            return d;
        }

        static GdDict<int, long> Longs(JsonElement e)
        {
            var d = new GdDict<int, long>();
            foreach (var p in e.EnumerateArray())
                d[p[0].GetInt32()] = p[1].GetInt64();
            return d;
        }

        static List<(int, T)> Pairs<T>(GdDict<int, T> d) => d.Select(kv => (kv.Key, kv.Value)).ToList();
        static List<(int, string, string)> Rows(ModeScoring s) => s.Awarded.Select(a => (a.Peer, a.Title, a.Kind)).ToList();

        [Test]
        public void Scoring() => Golden.Run("rounds", "scoring", item =>
        {
            var roster = Roster(item);
            var s = new ModeScoring(roster);
            string fmt = item.In.Str("fmt"), kind = item.In.Str("kind"), rk = item.In.Str("rk_fmt");
            var lines = new List<string>();
            object dOut, ranking;
            int top, won;
            if (item.In.Bool("ints"))
            {
                var d = Longs(item.In.Get("d"));
                foreach (var b in item.In.List("bumps"))
                {
                    int pid = b.Int(0);
                    long v = d.Get(pid, 0L) + (long)b.Double(1);   // the exporter's int bump: erase, then re-add
                    d.Remove(pid);
                    d[pid] = v;
                }
                top = s.TopOf(d);
                won = s.AwardTop(lines, d, fmt, kind);
                dOut = Pairs(d);
                ranking = s.Ranking(d, rk);
            }
            else
            {
                var d = Doubles(item.In.Get("d"));
                foreach (var b in item.In.List("bumps"))
                    ModeScoring.Bump(d, b.Int(0), b.Double(1));
                top = s.TopOf(d);
                won = s.AwardTop(lines, d, fmt, kind);
                dOut = Pairs(d);
                ranking = s.Ranking(d, rk);
            }
            foreach (var kv in Doubles(item.In.Get("damage")))
                s.DamageBy[kv.Key] = kv.Value;
            foreach (var kv in Longs(item.In.Get("lives")))
                s.Lives[kv.Key] = kv.Value;
            return new
            {
                d = dOut, top, won, lines, awarded = Rows(s),
                detail = s.AwardDetail.Select(kv => (kv.Key, kv.Value)).ToList(),
                bots = Ids.Select(s.IsBotId).ToList(),
                blame = s.BlameLines(), ranking, alive = s.AliveCount(), lives_text = s.LivesText(),
            };
        });

        /// <summary>match_pay / mvp_score / match_humans. Needs WalletRules.LengthPay / MvpPay (card L1-26).</summary>
        [Test]
        public void MatchPay() => Golden.Run("rounds", "match_pay", item =>
        {
            var s = new ModeScoring(Roster(item));
            foreach (var kv in Doubles(item.In.Get("play_time")))
                s.PlayTime[kv.Key] = kv.Value;
            foreach (var n in item.In.List("notes"))
                s.Note(n.Int(0), n.Str(1), n.Str(2));
            var tb = Doubles(item.In.Get("tb"));
            foreach (var kv in tb)
                (item.In.Bool("tb_scores") ? s.Scores : s.CreditBy)[kv.Key] = kv.Value;
            var teams = new GdDict<int, int>();
            foreach (var p in item.In.List("teams"))
                teams[p.Int(0)] = p.Int(1);
            s.PaysLength = item.In.Bool("pays_length");
            s.PaysMvp = item.In.Bool("pays_mvp");
            // round_mode mvp_tiebreak: match_points (empty here), else mode.gd's: scores, else credit_by.
            var tiebreak = !s.Scores.IsEmpty ? s.Scores : s.CreditBy;
            double Mvp(int pid) => s.DefaultMvpScore(pid, tiebreak);
            var mvps = Ids.Take(8).Select(Mvp).ToList();
            var humans = s.MatchHumans();
            var lines = s.MatchPay(Mvp, teams, TeamRules.DefaultTeamName);
            return new { mvp_scores = mvps, humans, lines, awarded = Rows(s) };
        });

        [Test]
        public void TeamOf() => Golden.Run("rounds", "team_of", item =>
        {
            var plan = new GdDict<int, int>();
            foreach (var p in item.In.List("plan"))
                plan[p.Int(0)] = p.Int(1);
            var teams = new GdDict<int, int>();
            foreach (var p in item.In.List("teams"))
                teams[p.Int(0)] = p.Int(1);
            var got = item.In.IntList("seq").Select(pid => TeamRules.TeamOf(teams, plan, pid)).ToList();
            var names = new[] { -3, -1, 0, 1, 2, 5 }.Select(TeamRules.DefaultTeamName).ToList();
            return new { got, teams = Pairs(teams), names };
        });

        // ---- direct checks

        static (FakeRoster, ModeScoring) People(params int[] pids)
        {
            var r = new FakeRoster();
            foreach (int p in pids)
                r.Join(p, "P" + p, "human");
            return (r, new ModeScoring(r));
        }

        [Test]
        public void BumpMovesToEndSoFirstToReachWinsTies()
        {
            var (_, s) = People(1, 2, 3);
            var d = new GdDict<int, double>();
            ModeScoring.Bump(d, 1);   // 1 reaches 1 first
            ModeScoring.Bump(d, 2);
            ModeScoring.Bump(d, 2);   // 2 reaches 2 first
            ModeScoring.Bump(d, 1);   // 1 reaches 2 second: moves behind 2
            Assert.That(d.Keys(), Is.EqualTo(new[] { 2, 1 }));
            Assert.That(s.TopOf(d), Is.EqualTo(2));
            var plain = new GdDict<int, double> { [1] = 2, [2] = 2 };   // d[pid] += 1 keeps first-scored order
            Assert.That(s.TopOf(plain), Is.EqualTo(1));
        }

        [Test]
        public void TopOfSkipsBotsAndMinusOne()
        {
            var r = new FakeRoster();
            r.Join(1, "A", "human");
            r.Join(2, "Bot", "botclient");
            r.Join(900, "Filler", "bot");
            var s = new ModeScoring(r);
            Assert.That(s.TopOf(new GdDict<int, double> { [2] = 9, [900] = 8, [1] = -1 }), Is.EqualTo(0));
            Assert.That(s.TopOf(new GdDict<int, double> { [2] = 9, [900] = 8, [1] = -0.5 }), Is.EqualTo(1));
            r.LabName = "round_tie";   // labs: a body without a roster entry is a stand-in person
            Assert.That(s.IsBotId(900), Is.False);
            Assert.That(s.IsBotId(2), Is.True);
            Assert.That(s.IsBotId(12345), Is.True);
        }

        [Test]
        public void AwardLineAndDetail()
        {
            var (_, s) = People(1, 2);
            var lines = new List<string>();
            int b = s.AwardTop(lines, new GdDict<int, double> { [1] = 3.0, [2] = 12.75 }, "Most Outs: %s (%d outs)", AwardKind.Shame);
            Assert.That(b, Is.EqualTo(2));
            Assert.That(lines, Is.EqualTo(new[] { "Most Outs: P2 (12 outs)" }));
            Assert.That(s.Awarded.Single(), Is.EqualTo(new Award(2, "Most Outs", "shame")));
            Assert.That(s.AwardDetail["2|Most Outs"], Is.EqualTo("12 outs"));
            Assert.That(s.AwardTop(lines, new GdDict<int, double>(), "X: %s"), Is.EqualTo(0));
        }

        [Test]
        public void PayKinds()
        {
            Assert.That(AwardKind.Pay(17), Is.EqualTo("pay:17"));
            Assert.That(AwardKind.PayOf("pay:17"), Is.EqualTo(17));
            Assert.That(AwardKind.PayOf("pay:-4"), Is.EqualTo(0));
            Assert.That(AwardKind.PayOf("pay:x"), Is.EqualTo(0));
            Assert.That(AwardKind.PayOf("fame"), Is.EqualTo(-1));
        }

        [Test]
        public void MvpScoreIsAwardPointsPlusHalfTheTiebreakShare()
        {
            var (_, s) = People(1, 2);
            s.Note(1, "A", AwardKind.Win);
            s.Note(1, "B", AwardKind.Fame);
            s.Note(2, "C", AwardKind.Shame);
            s.Note(2, "D", AwardKind.Pay(50));
            var tb = new GdDict<int, double> { [1] = 5, [2] = 10 };
            Assert.That(s.DefaultMvpScore(1, tb), Is.EqualTo(4.25));
            Assert.That(s.DefaultMvpScore(2, tb), Is.EqualTo(0.5));
            Assert.That(s.DefaultMvpScore(3, tb), Is.EqualTo(0.0));
        }
    }
}
