// scripts/lobby/titles.gd:28-57 pick -> port/core/Yard/Titles.cs, against golden/yard_titles (tools/port_export/yard_titles.gd).
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.Yard;

namespace SmuckoDome.Core.Tests.Yard
{
    public class TitlesTests
    {
        [Test]
        public void Pick() => Golden.Run("yard_titles", "pick", item =>
        {
            var names = new GdDict<int, string>();
            foreach (var p in item.In.List("names"))
                names[p.Int(0)] = p.Str(1);
            var ledger = new GdDict<string, LedgerEntry>();
            foreach (var kv in item.In.Get("ledger").EnumerateObject())
            {
                var e = new LedgerEntry();
                if (kv.Value.Has("pts"))
                    e.Pts = kv.Value.Long("pts");
                if (kv.Value.Has("wins"))
                    e.Wins = kv.Value.Long("wins");
                if (kv.Value.Has("shame"))
                    foreach (var s in kv.Value.Get("shame").EnumerateObject())
                        e.Shame[s.Name] = s.Value.GetInt64();
                ledger[kv.Name] = e;
            }
            var played = new GdDict<string, long>();
            foreach (var kv in item.In.Get("played").EnumerateObject())
                played[kv.Name] = kv.Value.GetInt64();
            var (champ, loser) = Titles.Pick(item.In.IntList("pids"), names, ledger, played);
            return new { champ, loser };
        });

        /// <summary>Players (points, wins, rounds played), pids from 1 -> who wears the crown and the cap.</summary>
        static (int Champ, int Loser) Wear(params (long Pts, long Wins, long Played)[] ps)
        {
            var pids = new List<int>();
            var names = new GdDict<int, string>();
            var ledger = new GdDict<string, LedgerEntry>();
            var played = new GdDict<string, long>();
            foreach (var p in ps)
            {
                int pid = pids.Count + 1;
                pids.Add(pid);
                names[pid] = "p" + pid;
                ledger["p" + pid] = new LedgerEntry { Pts = p.Pts, Wins = p.Wins };
                played["p" + pid] = p.Played;
            }
            return Titles.Wear(pids, names, ledger, played);
        }

        [Test]
        public void TheCrownTakesAWinAndTheCapTakesTwo()
        {
            Assert.AreEqual((0, 0), Wear((4, 0, 3)), "alone, 8th of 8, some awards: neither");
            Assert.AreEqual((1, 0), Wear((9, 1, 3)), "alone and won one");
            Assert.AreEqual((1, 2), Wear((9, 1, 3), (2, 0, 3)));
            Assert.AreEqual((0, 2), Wear((9, 0, 3), (2, 0, 3)), "nobody has won yet: no crown, but there is a last");
            Assert.AreEqual((0, 2), Wear((9, 0, 3), (5, 1, 3)), "the leader hasn't won: the crown isn't handed down");
            Assert.AreEqual((1, 0), Wear((9, 1, 3), (0, 0, 0)), "the other one hasn't played");
            Assert.AreEqual((0, 0), Wear((0, 0, 0), (0, 0, 0)));
        }
    }
}
