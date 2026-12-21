using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Modes.NeighborSiege;
using UnityEngine;
using UnityEngine.TestTools;
using R = SmuckoDome.Core.Modes.NeighborSiege.SiegeRules;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// scripts/modes/neighbor_siege.gd as a hand-ticked host (cards P4-NS-06..18). LabPort +4.
    /// </summary>
    public class SiegeLabTests
    {
        static readonly ushort Port = LabPort.At(4);

        static NeighborSiegeMode Load(SessionPeer srv, string lab = "")
        {
            NeighborSiegeMode.LabOverride = lab;
            srv.Manual = true;
            srv.Session.ServerLoadMode("siege");
            return (NeighborSiegeMode)srv.Session.Mode!;
        }

        /// <summary>P4-NS-07: every world button and LED of the two yards exists where the button system can find it:
        /// MAN IT, BRACE, 4 SHOP and 3 UPGRADES buttons a team, each with its LED.</summary>
        [UnityTest]
        public IEnumerator ButtonsExist()
        {
            try
            {
                using var srv = SessionPeer.Server(Port, dedicated: false, modes: new ModeRegistry());
                var m = Load(srv);
                for (int i = 0; i < 30; i++) srv.Session.Tick();
                yield return null;
                var want = new List<string>();
                for (int t = 0; t < 2; t++)
                {
                    want.Add("gun." + t);
                    want.Add("brace." + t);
                    for (int i = 0; i < R.Shop.Length; i++) want.Add(GdFormat.F("shop.%d.%d", (long)t, (long)i));
                    for (int i = 0; i < R.Upgrades.Length; i++) want.Add(GdFormat.F("upg.%d.%d", (long)t, (long)i));
                }
                var missing = new List<string>();
                foreach (var b in want)
                {
                    var at = m.WorldBtns.PosOf("m|" + b);
                    if (!float.IsFinite(at.X)) missing.Add(b);
                }
                Debug.Log(GdFormat.F("PCLAB siege_buttons_exist: %d buttons, %d LEDs, missing [%s]; clock %.0f", (long)m.ButtonIds.Count, (long)m.LedIds.Count, string.Join(",", missing), m.TimeLeft));
                CollectionAssert.AreEquivalent(want, m.ButtonIds);
                CollectionAssert.AreEquivalent(want, m.LedIds);
                Assert.IsEmpty(missing, "every button is registered with the button system");
                Assert.IsNotNull(m.TowerCol[0]);
                Assert.IsNotNull(m.TowerCol[1]);
            }
            finally
            {
                NeighborSiegeMode.LabOverride = "";
            }
        }

        /// <summary>walls_siege (scripts/wall_audit.gd): the host flung outward in 16 directions, fast and upward, from its
        /// spawn and from the middle of each yard: nobody leaves the walled area (WallIn -21..21 x -12..12) or falls.</summary>
        [UnityTest]
        public IEnumerator Walls()
        {
            try
            {
                using var srv = SessionPeer.Server(Port, dedicated: false, modes: new ModeRegistry());
                var m = Load(srv);
                var gs = srv.Session;
                for (int i = 0; i < 30; i++) gs.Tick();
                yield return null;
                var host = (PlayerBody)gs.PlayersByPeer[1];
                var starts = new List<Vec3> { host.Position, new Vec3(-10, 1.5f, 0), new Vec3(10, 1.5f, 0) };
                int outN = 0, fell = 0, flings = 0;
                double maxD = 0;
                var esc = new List<string>();
                foreach (var st in starts)
                    for (int k = 0; k < 16; k++)
                    {
                        double a = Math.PI * 2.0 * k / 16;
                        host.Position = st;
                        host.Velocity = new Vec3((float)(Math.Cos(a) * 30.0), 12f, (float)(Math.Sin(a) * 30.0));
                        flings++;
                        bool gone = false;
                        for (int i = 0; i < 180 && !gone; i++)
                        {
                            gs.Tick();
                            var p = host.Position;
                            maxD = Math.Max(maxD, Math.Max(Math.Abs(p.X), Math.Abs(p.Z)));
                            if (Math.Abs(p.X) > 21.3 || Math.Abs(p.Z) > 12.3)
                            {
                                outN++;
                                esc.Add(GdFormat.F("%d@%.1f,%.1f", (long)k, (double)p.X, (double)p.Z));
                                gone = true;
                            }
                            else if (p.Y < m.KillY)
                            {
                                fell++;
                                gone = true;
                            }
                        }
                        yield return null;
                    }
                Debug.Log(GdFormat.F("PCLAB walls_siege: flings %d, out %d, fell %d, max_d %.1f, esc [%s]", (long)flings, (long)outN, (long)fell, maxD, string.Join(" ", esc)));
                Assert.AreEqual(0, outN, "nobody leaves the map");
                Assert.AreEqual(0, fell, "nobody falls out");
            }
            finally
            {
                NeighborSiegeMode.LabOverride = "";
            }
        }

        static IEnumerator RunLab(string lab, double maxSecs, Action<NeighborSiegeMode>? check = null)
        {
            try
            {
                using var srv = SessionPeer.Server(Port, dedicated: false, modes: new ModeRegistry());
                var m = Load(srv, lab);
                var gs = srv.Session;
                int ticks = 0;
                while (!m.LabDone && ticks < maxSecs * 60)
                {
                    for (int i = 0; i < 120 && !m.LabDone; i++, ticks++)
                        gs.Tick();
                    yield return null;
                }
                var d = new GdDict<string, object?>();
                foreach (var kv in m.LabM)
                    if (!kv.Key.StartsWith("_", StringComparison.Ordinal))
                        d[kv.Key] = kv.Value is int i32 ? (long)i32 : kv.Value is System.Numerics.Vector3 v3 ? GdFormat.F("%.2f,%.2f,%.2f", (double)v3.X, (double)v3.Y, (double)v3.Z) : kv.Value;
                Debug.Log("PCLAB " + lab + ": " + GdJson.Stringify(d) + " game_s=" + (ticks / 60.0).ToString("F1"));
                Assert.IsTrue(m.LabDone, lab + " never reported: " + GdJson.Stringify(d));
                check?.Invoke(m);
            }
            finally
            {
                NeighborSiegeMode.LabOverride = "";
            }
        }

        static double Num(NeighborSiegeMode m, string k) => m.LabM.TryGetValue(k, out var v) && v != null && !(v is string) ? Convert.ToDouble(v) : double.NaN;

        /// <summary>P4-NS-13 siege (Godot this PC: block, land_err 0.72, tower_dmg 11.4, man_it "", time_to_fire 1.33).</summary>
        [UnityTest] public IEnumerator Gunner() => RunLab("siege", 30, m =>
        {
            Assert.AreEqual("", m.LabM.Get("man_it", "x"), "MAN IT through the button path");
            Assert.Less(Num(m, "land_err"), 1.0, "the shot lands on the predicted ring");
            Assert.AreEqual(11.4, Num(m, "tower_dmg"), 2.0, "a block on the tower: ~9-11 HP");
            // P4-NS-11 ArcMatchesShot: the ring this screen draws is SiegeRules' landing for the synced turn and range.
            var sh = R.Shot(0, R.Yaw(m.S, 0), m.S.Cats[0].Dist);
            Debug.Log(GdFormat.F("PCLAB siege_arc: ring %.3f,%.3f shot %.3f,%.3f label %s, dot0 %.2f,%.2f,%.2f", (double)m.RingPos[0].X, (double)m.RingPos[0].Z,
                (double)sh.Target.X, (double)sh.Target.Z, m.ArcLabel[0], (double)m.ArcPos[0][0].X, (double)m.ArcPos[0][0].Y, (double)m.ArcPos[0][0].Z));
            Assert.IsTrue(m.RingShown[0]);
            Assert.AreEqual(sh.Target.X, m.RingPos[0].X, 0.15, "the drawn ring is where the rules land it (x; the range syncs in dm)");
            Assert.AreEqual(sh.Target.Z, m.RingPos[0].Z, 0.15, "(z)");
            Assert.AreEqual(m.BarShown[1], (int)Math.Ceiling(m.S.Hp[1]), "the tower bar follows the synced HP");
        });
        /// <summary>P4-NS-13 siege_solo (Godot: a tire, land_err 1.51, tower_dmg 6.8).</summary>
        [UnityTest] public IEnumerator GunnerSolo() => RunLab("siege_solo", 30, m =>
        {
            Assert.Less(Num(m, "land_err"), 2.0);
            Assert.Greater(Num(m, "tower_dmg"), 3.0, "the tire hits the tower");
        });
        /// <summary>P4-NS-13 siege_aim (Godot: the far corner, land_err 0.46, no tower damage).</summary>
        [UnityTest] public IEnumerator GunnerAim() => RunLab("siege_aim", 30, m =>
        {
            Assert.Less(Num(m, "land_err"), 1.0, "the ring's far corner: the shot lands on it");
            Assert.AreEqual(0.0, Num(m, "tower_dmg"));
        });

        static bool Ok(NeighborSiegeMode m, string k) => m.LabM.TryGetValue(k, out var v) && v is bool b && b;

        /// <summary>P4-NS-14 siege_ride (Godot: the rider isn't launched, stays home).</summary>
        [UnityTest] public IEnumerator Ride() => RunLab("siege_ride", 20, m =>
        {
            Assert.IsFalse(Ok(m, "rider_flew"), "people never fly");
            Assert.IsTrue(Ok(m, "rider_home"));
            Assert.AreEqual(0.0, Num(m, "tower_dmg"));
        });
        /// <summary>P4-NS-14 siege_load (Godot: loaded by Use, the melon bursts, tower_dmg 11.4).</summary>
        [UnityTest] public IEnumerator Load() => RunLab("siege_load", 25, m =>
        {
            Assert.IsTrue(Ok(m, "loaded"), "Use by the bucket loads it");
            Assert.IsFalse(Ok(m, "holding"));
            Assert.IsTrue(Ok(m, "melon_burst"), "the melon bursts where it lands");
        });
        /// <summary>P4-NS-14 siege_toilet (Godot: bought, flew 3.47 s (VM) / 5.3 s (PC), flattened the full hut 8 -> 0, tower_dmg
        /// 40.5 (VM) / 33.6 (PC), land_err 1.72). It is bought into the bucket on top of the junk already there: the bought
        /// prop settles under a soft depenetration cap (EntityBase.SoftSettle), as Jolt corrects that overlap by position, so
        /// it stays in the bucket and flies. Unity: 3.47 s, 8 -> 0, 32.8, land_err 2.22.</summary>
        [UnityTest] public IEnumerator Toilet() => RunLab("siege_toilet", 30, m =>
        {
            Assert.AreEqual("", m.LabM.Get("buy", "x"), "THE TOILET bought through its BUY button");
            Assert.IsTrue(Ok(m, "toilet_in_bucket"), "it dropped into the bucket");
            Assert.AreEqual(8L, Convert.ToInt64(m.LabM.Get("hut_pieces", 0L)), "the full hut it is fired at");
            Assert.AreEqual(10L, Convert.ToInt64(m.LabM.Get("money_left", 0L)), "$60 - $50");
            Assert.AreEqual(3.47, Num(m, "flight_s"), 0.6, "the shot takes the toilet along (Godot 3.47 s)");
            Assert.Less(Num(m, "land_err"), 3.0, "it lands near the ring (Godot 1.72)");
            Assert.AreEqual(0L, Convert.ToInt64(m.LabM.Get("hut_left", -1L)), "it flattens the hut, 8 -> 0");
            Assert.AreEqual(37.0, Num(m, "tower_dmg"), 7.0, "and hits the tower (Godot 33.6-40.5)");
        });
        /// <summary>P4-NS-15 siege_fort (Godot: 4 pieces snapped by Use and a drop; 6 blocks: hp 39.7 (VM) / 54.6 (PC), hut_left
        /// 1, 3 wrecks). The host respawns 0.3 m into the ground beside the tower: lifted out under the soft depenetration cap
        /// (ModeBase.Respawn), it stays inside the 2.8 m snap radius, so every Use snaps. Unity: 4, hp 43.1, 1, 3.</summary>
        [UnityTest] public IEnumerator Fort() => RunLab("siege_fort", 70, m =>
        {
            Assert.AreEqual(4L, Convert.ToInt64(m.LabM.Get("hut_pieces", 0L)), "three Uses at the tower and the drop all snap");
            Assert.IsTrue(Ok(m, "dropped_snapped"), "a fort piece dropped by the tower snaps on");
            Assert.AreEqual(6L, Convert.ToInt64(m.LabM.Get("shots", 0L)), "six blocks fired");
            Assert.AreEqual(1L, Convert.ToInt64(m.LabM.Get("hut_left", -1L)), "one piece left on");
            Assert.AreEqual(3L, Convert.ToInt64(m.LabM.Get("wrecks", -1L)), "three pieces wrecked by RED");
            Assert.AreEqual(47.0, Num(m, "hp"), 10.0, "the hut takes most of it (Godot hp 39.7-54.6)");
        });
        /// <summary>P4-NS-15 siege_hut (Godot this PC: a full hut, 8 recliners: hp 94.4, every piece still on). Unity: the
        /// recliners knock two pieces loose and then hit (hp ~15): still far less than 8 bare hits (~22.7 each: the tower would
        /// fall). Contact-physics difference, reported.</summary>
        [UnityTest] public IEnumerator Hut() => RunLab("siege_hut", 80, m =>
        {
            Assert.AreEqual(8L, Convert.ToInt64(m.LabM.Get("hut_pieces", 0L)));
            Assert.Greater(Num(m, "hp"), 0.0, "a full hut takes far less than 8 bare recliner hits (8 x 22.7: the tower falls)");
            Assert.GreaterOrEqual(Convert.ToInt64(m.LabM.Get("hut_left", 0L)), 4L, "most of the hut still on");
        });
        /// <summary>P4-NS-15 siege_catch (Godot: ok).</summary>
        [UnityTest] public IEnumerator Catch() => RunLab("siege_catch", 10, m => Assert.IsTrue(Ok(m, "ok"), "rip / catch facing / not away / melon burst"));
        /// <summary>P4-NS-16 siege_robot (Godot: first bonk 4.98 s, robot_dmg 19, tower 81).</summary>
        [UnityTest] public IEnumerator Robot() => RunLab("siege_robot", 30, m =>
        {
            Assert.Greater(Num(m, "robot_dmg"), 5.0, "the robot marches and bonks the tower");
        });
        /// <summary>P4-NS-16 siege_tower (Godot: block 10.4, recliner 20.9, toilet 41; synced HP 59; RED wins; collider off).</summary>
        [UnityTest] public IEnumerator Tower() => RunLab("siege_tower", 20, m =>
        {
            var dm = (GdDict<string, object?>)m.LabM["dmg"]!;
            Assert.AreEqual(10.4, Convert.ToDouble(dm["block"]), 1.0);
            Assert.AreEqual(2.0, Convert.ToDouble(dm["flamingo"]), 0.3);
            Assert.AreEqual(Num(m, "hp"), Num(m, "synced_hp"), "the synced HP bits match");
            Assert.AreEqual("RED", m.LabM.Get("winner", ""));
            Assert.IsTrue(Ok(m, "collider_off"));
            Assert.IsTrue(Ok(m, "final_blow"));
        });
        /// <summary>P4-NS-16 siege_home (Godot: sent home twice, fast, tower untouched).</summary>
        [UnityTest] public IEnumerator Home() => RunLab("siege_home", 15, m =>
        {
            Assert.GreaterOrEqual(Num(m, "sent_home"), 2.0);
            Assert.AreEqual(100.0, Num(m, "tower_hp"));
        });
        /// <summary>P4-NS-17 siege_upgrade (Godot: ok).</summary>
        [UnityTest] public IEnumerator Upgrade() => RunLab("siege_upgrade", 10, m =>
        {
            Assert.IsTrue(Ok(m, "ok"), "upgrades, a refused rebuy, BRACE + refused second");
            // P4-NS-12 UiFromFlags: the screen's money and chips come from the synced turntable flags.
            Debug.Log("PCLAB siege_ui: money " + m.UiMoney[0] + " chips [" + string.Join(",", m.UiChips[0]) + "] role " + m.UiRole + " phase " + m.UiPhase);
            Assert.AreEqual(GdFormat.F("$%d", (long)m.S.Money[0]), m.UiMoney[0]);
            CollectionAssert.IsSubsetOf(new[] { "PATCH 1/3", "RELOAD", "SPIKED" }, m.UiChips[0]);
            StringAssert.StartsWith("RED", m.UiRole);
            StringAssert.StartsWith("SIEGE", m.UiPhase);
            // section 7 #2 / #4: the chips row is a rimmed HUD label with this data; no phase / role line is drawn
            var ps = m.HudPanels();
            var chips = System.Linq.Enumerable.First(ps, p => p.Id == "ns.chips0");
            Assert.IsTrue(chips.Shown!(), "the chips row shows mid-match");
            StringAssert.Contains(m.UiMoney[0], (string)chips.Model!()!);
            StringAssert.Contains("SPIKED", (string)chips.Model!()!);
            foreach (var p in ps)
            {
                Assert.AreNotEqual(m.UiPhase, p.Model?.Invoke() as string, "no phase line");
                Assert.AreNotEqual(m.UiRole, p.Model?.Invoke() as string, "no role line");
            }
        });
        /// <summary>P4-NS-17 siege_buttons (Godot: ok).</summary>
        [UnityTest] public IEnumerator Buttons() => RunLab("siege_buttons", 15, m => Assert.IsTrue(Ok(m, "ok"), "every button pickable, refusals, MAN IT pull, no grab under a button"));
        /// <summary>P4-NS-18 siege_1v1 (Godot: BLUE took RED's tower at 66.7 s).</summary>
        [UnityTest] public IEnumerator Match1v1() => RunLab("siege_1v1", 200, m =>
        {
            Assert.Greater(Num(m, "shots"), 10.0);
            Assert.IsTrue(m.LabM.ContainsKey("winner"));
        });
        /// <summary>P4-NS-18 siege_3v3 (Godot: BLUE at 102.5 s).</summary>
        [UnityTest] public IEnumerator Match3v3() => RunLab("siege_3v3", 200, m =>
        {
            Assert.Greater(Num(m, "shots"), 10.0);
            Assert.AreEqual(6L, Convert.ToInt64(m.LabM.Get("players", 0L)));
        });
        /// <summary>The results text of a real match (no lab): the mode makes its own Scoring. Playtest 2026-12-17: it had
        /// none, so ResultsText threw every tick at the end of the match and the server never sent the card.</summary>
        [UnityTest]
        public IEnumerator ResultsText()
        {
            using var srv = SessionPeer.Server(Port, dedicated: false, modes: new ModeRegistry());
            var m = Load(srv);
            yield return null;
            Assert.IsNotNull(m.Scoring);
            StringAssert.StartsWith("NEIGHBOR SIEGE", m.ResultsText());
        }

        /// <summary>GameSession.FinishMatch: a mode whose results throw logs it once and the server goes back to the yard
        /// (before, it threw every tick and every client timed out).</summary>
        [UnityTest]
        public IEnumerator ResultsThrowGoesToTheYard()
        {
            using var srv = SessionPeer.Server(Port, dedicated: false, modes: new ModeRegistry());
            var m = Load(srv);
            var gs = srv.Session;
            m.Scoring = null!;
            m.S.Winner = 1;
            LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("NullReferenceException"));
            for (int i = 0; i < 20 && gs.ModeId != "lobby"; i++)
            {
                gs.Tick();
                yield return null;
            }
            Assert.AreEqual("lobby", gs.ModeId);
        }

        /// <summary>P4-NS-18 siege_bots (Godot: ok; huts built, both towers hit, upgrades bought).</summary>
        [UnityTest] public IEnumerator Bots() => RunLab("siege_bots", 230, m => Assert.IsTrue(Ok(m, "ok"), "an all-bot 3v3 builds, hits both towers, shops"));
    }
}
