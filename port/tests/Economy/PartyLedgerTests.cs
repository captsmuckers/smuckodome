// scripts/net.gd:504-585 (party ledger) -> port/core/Economy/Economy.cs PartyLedger, against golden/ledger
// (tools/port_export/ledger.gd). Card L1-28.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Economy
{
    public class PartyLedgerTests
    {
        static object Dump(PartyLedger l)
        {
            var led = new Dictionary<string, object?>();
            foreach (var kv in l.Ledger)
            {
                var e = kv.Value;
                led[kv.Key] = new
                {
                    pts = e.Pts,
                    wins = e.Wins,
                    titles = e.Titles,
                    titles_order = e.Titles.Keys(),
                    shame = e.Shame,
                    shame_order = e.Shame.Keys(),
                };
            }
            return new
            {
                rounds_played = l.RoundsPlayed,
                ledger = led,
                names = l.Ledger.Keys(),
                played = l.PlayedGames,
                played_order = l.PlayedGames.Keys(),
                standings = l.Standings(),
                standings_line = l.StandingsLine(),
                board_text = l.BoardText(),
            };
        }

        [Test]
        public void Rounds() => Golden.Run("ledger", "rounds", item =>
        {
            var l = new PartyLedger();
            var rounds = item.In.List("rounds");
            object? initial = rounds.Count == 0 ? Dump(l) : null;
            var after = new List<object>();
            foreach (var r in rounds)
            {
                var roster = new GdDict<int, string>();
                foreach (var p in r.List("roster"))
                    roster[p.Int(0)] = p.Str(1);
                var aw = r.List("awarded").Select(a => new Award(a.Int(0), a.Str(1), a.Str(2))).ToList();
                l.RecordRound(aw, roster);
                after.Add(Dump(l));
            }
            return new { initial, after };
        });

        [TestCase("win", ExpectedResult = 3)]
        [TestCase("fame", ExpectedResult = 1)]
        [TestCase("shame", ExpectedResult = 0)]
        [TestCase("other", ExpectedResult = 0)]
        [TestCase("pay:5", ExpectedResult = 0)]
        public long Points(string kind) => PartyLedger.Points(kind);
    }
}
