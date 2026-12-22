// More rows of hooks (port-only: port/core/Kart/KartHookRows.cs): every track, classic and seeded, has about six rows a lap by the
// rows' own rules, well spread, the box rows among them.
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Kart;

namespace SmuckoDome.Core.Tests.Kart
{
    public class KartHookRowTests
    {
        /// <summary>Pads and rails keep out of each other's way: no row is on a pad, and a kart up in the air off a jump pad (the Speedway's comes 9 to
        /// 15 m before a row) still takes its hook and is well under the beam.</summary>
        [Test]
        public void PadsAndHooksKeepApart()
        {
            var bad = new HashSet<string>();
            foreach (var id in KartRace.TrackIds)
                for (long seed = 0; seed <= 60; seed++)
                {
                    var t = KartTracks.Make(id)!;
                    t.ApplyRows(seed);
                    foreach (var row in t.HookRows)
                        foreach (var pad in t.Pads)
                        {
                            double past = t.RowS(row) - t.LapOf(pad.C);
                            past -= Math.Round(past / t.LapLen) * t.LapLen;
                            if (past > -4.0 && past < 4.0)
                                bad.Add($"{id}: {(pad.Jump ? "jump" : "boost")} pad at {t.LapOf(pad.C):0}, row {past:0.0} m past it");
                        }
                }
            Assert.IsEmpty(bad, string.Join("\n", bad));
            foreach (var tune in new[] { KartTune.Fast, KartTune.Wild })
            {
                double up = tune.JumpV * tune.JumpV / (2.0 * 9.8 * tune.Gravity);
                Assert.Less(up, 1.9, "a hook reaches 2.2 m up and down");
            }
        }

        [Test]
        public void EveryTrackHasPlentyOfHooks()
        {
            var log = new List<string>();
            foreach (var id in KartRace.TrackIds)
            {
                int least = 99, most = 0;
                double wide = 0.0, tight = 1e9;
                var seen = new HashSet<string>();
                KartTrack t = null!;
                for (long seed = 0; seed <= 60; seed++)
                {
                    t = KartTracks.Make(id)!;
                    t.ApplyRows(seed);
                    var rows = t.HookRows;
                    CollectionAssert.IsSubsetOf(t.BoxRows, rows);
                    var s = rows.Select(t.RowS).ToList();
                    CollectionAssert.IsOrdered(s);
                    for (int i = 0; i < s.Count; i++)
                    {
                        double gap = i + 1 < s.Count ? s[i + 1] - s[i] : s[0] + t.LapLen - s[i];
                        wide = Math.Max(wide, gap);
                        if (!t.BoxRows.Contains(rows[i]) || !t.BoxRows.Contains(rows[(i + 1) % rows.Count]))
                            tight = Math.Min(tight, gap);
                        if (!t.BoxRows.Contains(rows[i]))
                            Assert.AreEqual("", t.HookRowOk(rows[i]), id + " seed " + seed);
                    }
                    least = Math.Min(least, rows.Count);
                    most = Math.Max(most, rows.Count);
                    seen.Add(string.Join(" ", s.Select(x => x.ToString("0"))));
                }
                Assert.GreaterOrEqual(least, 5, id);
                Assert.LessOrEqual(most, 7, id);
                Assert.GreaterOrEqual(tight, KartTrack.HookGap - 0.01, id);
                Assert.Less(wide, t.LapLen * 0.5, id + ": no half lap without one");
                Assert.Greater(seen.Count, 50, id + ": the seed moves them");
                log.Add($"{id}: lap {t.LapLen:0} m, {t.BoxRows.Count} box rows, {least}-{most} rows of {t.HookRowsWanted}, gaps {tight:0}-{wide:0} m, {seen.Count} layouts");
            }
            TestContext.WriteLine(string.Join("\n", log));
        }
    }
}
