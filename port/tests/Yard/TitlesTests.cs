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
    }
}
