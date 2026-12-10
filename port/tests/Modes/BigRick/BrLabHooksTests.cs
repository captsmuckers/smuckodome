// The lab hooks on RickState (LabMouthHit, LabTellHit, LabSnackEvent, LabTick): game.gd's Net.lab-gated calls into its
// lab recorders (_lab_m_hit, _lab_t_hit, _ls_event) and the labs' own tick, from inside the rules. Null hooks = the
// goldens, bit-exact; set, they only observe (the goldens stay bit-exact too) and fire where game.gd records.
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Modes.BigRick;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes.BigRick
{
    public class BrLabHooksTests
    {
        /// <summary>Every golden session (items with ops) of big_rick and big_rick_boss.</summary>
        static IEnumerable<GoldenItem> Sessions()
        {
            foreach (var (area, cases) in new[]
            {
                ("big_rick", new[] { "course", "food", "crew" }),
                ("big_rick_boss", new[] { "ai", "attacks", "m4", "snacks", "kegs", "finale", "bots" }),
            })
                foreach (var c in cases)
                    foreach (var item in Golden.Items(area, c))
                        if (item.In.Has("ops"))
                            yield return item;
        }

        static readonly HashSet<string> Hows = new HashSet<string> { "swat", "burp", "grab", "stomp", "flop", "wave", "spat", "" };

        sealed class Log
        {
            public readonly List<string> Mouth = new List<string>();
            public readonly List<(int Pid, string How)> Tells = new List<(int, string)>();
            public readonly List<(string Kind, int Pid)> Snack = new List<(string, int)>();
            public readonly List<double> Ticks = new List<double>();
            public readonly List<string> Bad = new List<string>();

            public void Attach(BrSession ss)
            {
                var s = ss.S;
                s.LabMouthHit = k => Mouth.Add(k);
                s.LabTellHit = (pid, how) =>
                {
                    Tells.Add((pid, how));
                    if (!ss.W.R.Bodies.Has(pid))
                        Bad.Add($"tell {how}: no body {pid}");
                    if (how == "grab" && s.HeldPid != pid)
                        Bad.Add($"grab {pid}: held is {s.HeldPid}");
                    if (how != "swat" && how != "burp" && how != "grab" && !s.Down.Has(pid))
                        Bad.Add($"down {how} {pid}: not DOWN at the call");
                };
                s.LabSnackEvent = (kind, pid) =>
                {
                    Snack.Add((kind, pid));
                    if (!ss.W.R.Bodies.Has(pid))
                        Bad.Add($"snack {kind}: no body {pid}");
                    if (kind == "eaten" && s.EatenPid != pid)
                        Bad.Add($"eaten {pid}: in the mouth is {s.EatenPid}");
                    if (kind == "landed" && s.Spat.Has(pid))
                        Bad.Add($"landed {pid}: still spat");
                };
                s.LabTick = dt => Ticks.Add(dt);
            }
        }

        static object Run(GoldenItem item, Log? log, out BrSession ss)
        {
            ss = new BrSession(item.In.Long("seed"));
            ss.Roster(item.In.Get("roster"));
            log?.Attach(ss);
            return new { steps = ss.Run(item.In.Get("ops")) };
        }

        static int Sum(SmuckoDome.Core.Gd.GdDict<int, int> d) => d.Values().Sum();

        /// <summary>With every hook null the sessions are the goldens, bit-exact; with the observing hooks set, too.</summary>
        [Test]
        public void NullAndSetHooksStayGolden()
        {
            int n = 0;
            foreach (var item in Sessions())
            {
                var plain = Run(item, null, out var ps);
                Assert.IsNull(ps.S.LabMouthHit);
                Assert.IsNull(ps.S.LabTellHit);
                Assert.IsNull(ps.S.LabSnackEvent);
                Assert.IsNull(ps.S.LabTick);
                Assert.IsNull(Compare.First(item.Out, plain, "out", Tol.Exact), item.Where + " (hooks null)");
                var hooked = Run(item, new Log(), out _);
                Assert.IsNull(Compare.First(item.Out, hooked, "out", Tol.Exact), item.Where + " (hooks set)");
                n++;
            }
            Assert.Greater(n, 20, "golden sessions replayed");
        }

        /// <summary>The events fire with plausible args, once per what game.gd tallies next to them.</summary>
        [Test]
        public void EventsFire()
        {
            var mouth = new Dictionary<string, int>();
            var hows = new Dictionary<string, int>();
            var snack = new Dictionary<string, int>();
            int ticks = 0;
            foreach (var item in Sessions())
            {
                var log = new Log();
                Run(item, log, out var ss);
                var s = ss.S;
                Assert.IsEmpty(log.Bad, item.Where + ": " + string.Join("; ", log.Bad));
                foreach (var k in log.Mouth)
                {
                    Assert.That(k, Is.EqualTo("mouth").Or.EqualTo("boop"), item.Where);
                    mouth[k] = mouth.GetValueOrDefault(k) + 1;
                }
                foreach (var (pid, how) in log.Tells)
                {
                    Assert.IsTrue(Hows.Contains(how), item.Where + " how " + how);
                    Assert.Greater(pid, 0, item.Where);
                    hows[how] = hows.GetValueOrDefault(how) + 1;
                }
                foreach (var (kind, pid) in log.Snack)
                {
                    Assert.That(kind, Is.EqualTo("eaten").Or.EqualTo("landed"), item.Where);
                    Assert.Greater(pid, 0, item.Where);
                    snack[kind] = snack.GetValueOrDefault(kind) + 1;
                }
                foreach (double dt in log.Ticks)
                    Assert.Greater(dt, 0.0, item.Where);
                ticks += log.Ticks.Count;
                // one event per tally game.gd keeps beside it (_eat: mouth_hits; _grab_player: grabbed; _swallow: eaten;
                // down_player: downs)
                Assert.AreEqual(Sum(s.MouthHits), log.Mouth.Count(k => k == "mouth"), item.Where + " mouth vs mouth_hits");
                Assert.AreEqual(Sum(s.Grabbed), log.Tells.Count(t => t.How == "grab"), item.Where + " grab vs grabbed");
                Assert.AreEqual(Sum(s.Eaten), log.Snack.Count(e => e.Kind == "eaten"), item.Where + " eaten vs eaten");
                Assert.AreEqual(Sum(s.Downs), log.Tells.Count(t => t.How != "swat" && t.How != "burp" && t.How != "grab"),
                    item.Where + " downs vs down_player tells");
            }
            string Fmt(Dictionary<string, int> d) => string.Join(", ", d.OrderBy(k => k.Key).Select(k => $"'{k.Key}'={k.Value}"));
            TestContext.Progress.WriteLine($"mouth: {Fmt(mouth)} | tells: {Fmt(hows)} | snack: {Fmt(snack)} | lab ticks: {ticks}");
            foreach (var k in new[] { "mouth", "boop" })
                Assert.IsTrue(mouth.ContainsKey(k), "LabMouthHit never fired " + k);
            foreach (var k in new[] { "grab", "stomp" })
                Assert.IsTrue(hows.ContainsKey(k), "LabTellHit never fired " + k);
            Assert.IsTrue(hows.ContainsKey("swat") || hows.ContainsKey("burp"), "LabTellHit never fired from _hit_player");
            foreach (var k in new[] { "eaten", "landed" })
                Assert.IsTrue(snack.ContainsKey(k), "LabSnackEvent never fired " + k);
            Assert.Greater(ticks, 0, "LabTick never ran (round_tick)");
        }
    }
}
