using System;
using System.Collections;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Modes.Kart;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// P4-KART-29..32: the Smuckodome Grand Prix's labs (scripts/modes/kart_race.gd:2663-3240, lab.sh) on the ported mode, as a host
    /// (pid 1, on CPU autopilot like Godot's host) ticked by hand. Godot baselines (master 0a3c9aea, headless, --fixed-fps 60,
    /// LAB_PORT 7870-7886), every one ok:
    ///   kart_court: 6/6 finished, best lap 42.0, times 42.0-43.6, unstuck 0. kart_park: 6/6, best 43.05, 43.0-45.7.
    ///   kart_alley: 6/6, best 40.53, 40.5-50.2, unstuck 1. kart_track_beach 39.95, jungle 37.58, factory 44.92,
    ///   harbour 39.77, snow 42.1, neon 39.13, haunted 40.23, volcano 38.88, space 50.08 (6/6 each);
    ///   Mount Kaboom is a new, longer course since 2026-12-21 (710 m, about 55 s here: KaboomTests).
    ///   kart (8 karts, 3 laps; report-only: here every kart home): 8/8, 123.9-131.4 s. kart_solo: 4/4, 134.1-138.9 s. kart_drift: drift_level 2, speed
    ///   12.99 -> 18.1. kart_jump: boosted landed 22.1 m out, plain fell. kart_items: all 12. kart_grid16: 16 slots, gap
    ///   2.77, max back 17.0, 16 got away. kart_rules ok. kart_cup: 4 races, 244 points. kart_procgen: 200 seeds, ok.
    /// The asserts are the labs' own pass conditions ("ok"); the timings are logged (PCLAB lines) for the comparison table.
    /// </summary>
    public class KartLabTests
    {
        public static IEnumerator Run(string lab, double maxSecs, Action<KartRaceMode>? check = null)
        {
            KartRaceMode.LabOverride = lab;
            KartRaceMode.CupState = null;
            KartRaceMode.LastTrack = "";
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("kart");
                var m = (KartRaceMode)srv.Session.Mode!;
                int ticks = 0;
                float wall = Time.realtimeSinceStartup;
                while (!m.LabDone && ticks < maxSecs * 60)
                {
                    for (int i = 0; i < 120 && !m.LabDone; i++, ticks++)
                    {
                        srv.Session.Tick();
                        if (srv.Session.Mode != m)
                        {
                            // (kart_cup: the next race loads: follow it)
                            m = (KartRaceMode)srv.Session.Mode!;
                        }
                        if (srv.Session.State == "results" && !m.LabDone && lab != "kart_cup")
                            break;
                    }
                    if (srv.Session.State == "results" && !m.LabDone)
                        break;
                    yield return null;
                }
                Debug.Log("PCLAB " + lab + ": " + GdJson.Stringify(m.LabM) + GdFormat.F(" game_s=%.1f wall_s=%.1f", ticks / 60.0, (double)(Time.realtimeSinceStartup - wall)));
                Assert.IsTrue(m.LabDone, lab + " reported: " + GdJson.Stringify(m.LabM));
                if (lab == "kart")   // (report-only labs: kart: every kart home (the CPUs are waited for); kart_solo: the
                    // race ends when the one human is home, so the host finished and was ranked)
                    Assert.AreEqual(Convert.ToInt64(m.LabM["racers"]), Convert.ToInt64(m.LabM["finished"]), lab + ": " + GdJson.Stringify(m.LabM));
                else if (lab == "kart_solo")
                    Assert.IsTrue(Convert.ToInt64(m.LabM["finished"]) >= 1 && m.LabM.Has("host_place"), lab + ": " + GdJson.Stringify(m.LabM));
                else
                    Assert.IsTrue(m.LabM.TryGetValue("ok", out var ok) && ok is bool b && b, lab + ": " + GdJson.Stringify(m.LabM));
                check?.Invoke(m);
            }
            finally
            {
                KartRaceMode.LabOverride = "";
                KartRaceMode.CupState = null;
            }
        }

        [UnityTest] public IEnumerator KartProcgen() => Run("kart_procgen", 5);
        [UnityTest] public IEnumerator KartRules() => Run("kart_rules", 30);
        [UnityTest] public IEnumerator KartGrid16() => Run("kart_grid16", 30);
        [UnityTest] public IEnumerator KartDrift() => Run("kart_drift", 30);
        [UnityTest] public IEnumerator KartJump() => Run("kart_jump", 40);
        [UnityTest] public IEnumerator KartItems() => Run("kart_items", 60);
        [UnityTest] public IEnumerator KartFeel() => Run("kart_feel", 200);
        [UnityTest] public IEnumerator KartCourt() => Run("kart_court", 200);
        [UnityTest] public IEnumerator KartPark() => Run("kart_park", 200);
        [UnityTest] public IEnumerator KartAlley() => Run("kart_alley", 200);
        /// <summary>(port) the off-track rescue: a kart cutting across the speedway's infield is put back on the road behind
        /// where it left it, within 3 s; the CPUs racing round never are.</summary>
        [UnityTest] public IEnumerator KartOffTrack() => Run("kart_offtrack", 60);

        [UnityTest, Category("Slow")]
        public IEnumerator KartTrack([Values("beach", "jungle", "factory", "harbour", "snow", "neon", "haunted", "volcano", "space")] string id)
            => Run("kart_track_" + id, 200);

        [UnityTest, Category("Slow")] public IEnumerator Kart() => Run("kart", 330);
        [UnityTest, Category("Slow")] public IEnumerator KartSolo() => Run("kart_solo", 330);
        /// <summary>kart_cup, plus P4-KART-25: the standings board was built for races 1-3 (the screen's model, mine highlighted).</summary>
        [UnityTest, Category("Slow")]
        public IEnumerator KartCup()
        {
            SmuckoDome.Game.UI.StandingsBoard.Log.Clear();
            return Run("kart_cup", 600, m =>
            {
                var log = string.Join(" | ", SmuckoDome.Game.UI.StandingsBoard.Log);
                Debug.Log("PCLAB kart_cup boards: " + log);
                foreach (var r in new[] { "RACE 1/4", "RACE 2/4", "RACE 3/4" })
                    Assert.IsTrue(SmuckoDome.Game.UI.StandingsBoard.Log.Exists(h => h.EndsWith(r, StringComparison.Ordinal)), "the board for " + r + ": " + log);
                var last = SmuckoDome.Game.UI.StandingsBoard.Last!;
                Assert.IsTrue(last.Rows.Count >= 2 && last.Rows.TrueForAll(x => x.Place == last.Rows.IndexOf(x) + 1), "a row per racer, places 1..n");
                Assert.AreEqual(1, last.Rows.FindAll(x => x.Mine).Count, "my own row (the host, pid 1) highlighted once");
            });
        }
    }
}
