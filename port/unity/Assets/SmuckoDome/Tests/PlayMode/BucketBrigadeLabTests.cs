using System;
using System.Collections;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Game;
using SmuckoDome.Modes.BucketBrigade;
using SmuckoDome.Net;
using UnityEngine;
using UnityEngine.TestTools;
using R = SmuckoDome.Core.Modes.BucketBrigade.BucketRules;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>port/PHASE4.md P4-BB-03..09: the Bucket Brigade labs (games/bucket_brigade/game.gd:395-406, 1004-1287)
    /// on RoundModeBase + Core BucketRules, as a host (pid 1) ticked by hand; plus the static level, the client
    /// visuals, and a dedicated server with a FishNet client that sees the buckets, the bots and the pool levels.
    /// LabPort +0..+6.</summary>
    public class BucketBrigadeLabTests
    {
        static IEnumerator Run(string lab, ushort port, double maxSecs, Action<BucketBrigadeMode> check)
        {
            BucketBrigadeMode.LabOverride = lab;
            try
            {
                using var srv = SessionPeer.Server(port, dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("bucket_brigade");
                var m = (BucketBrigadeMode)srv.Session.Mode!;
                int ticks = 0;
                while (!m.LabDone && ticks < maxSecs * 60 && srv.Session.Mode == m)
                {
                    for (int i = 0; i < 120 && !m.LabDone; i++, ticks++)
                        srv.Session.Tick();
                    yield return null;
                }
                Debug.Log("PCLAB " + lab + ": " + GdJson.Stringify(m.LabM) + " game_s=" + (ticks / 60.0).ToString("F1"));
                Assert.IsTrue(m.LabDone, lab + " reported: " + GdJson.Stringify(m.LabM));
                Assert.IsFalse(m.LabM.Has("FAIL"), lab + ": " + GdJson.Stringify(m.LabM));
                check(m);
            }
            finally
            {
                BucketBrigadeMode.LabOverride = "";
            }
        }

        /// <summary>P4-BB-03: build_static (game.gd:170-225): per team a pool water node, a gauge and 16 solid rim
        /// segments; the spigot post is solid, the water streams aren't; the round's buckets are props.</summary>
        [UnityTest]
        public IEnumerator BuildsStatic()
        {
            using var srv = SessionPeer.Server(LabPort.At(0), dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            srv.Session.ServerLoadMode("bucket_brigade");
            var m = (BucketBrigadeMode)srv.Session.Mode!;
            for (int i = 0; i < 5; i++)
                srv.Session.Tick();
            yield return null;   // Destroy() of the look-only colliders lands at the end of the frame
            int rims = 0, streams = 0, solidStreams = 0, water = 0, gauges = 0;
            foreach (Transform c in m.transform)
            {
                if (c.name == "rim" && c.GetComponent<Collider>() != null) rims++;
                if (c.name == "stream") { streams++; if (c.GetComponent<Collider>() != null) solidStreams++; }
                if (c.name == "pool_water") water++;
                if (c.name == "gauge") gauges++;
            }
            var ps = srv.Session.PhysicsScene;
            bool post = ps.Raycast(new Vector3(0, 5, 0), Vector3.down, out var hp, 10f) && Mathf.Abs(hp.point.y - (float)R.PostH) < 0.05f;
            Debug.Log(GdFormat.F("PCLAB bb_static: rims %d, streams %d (solid %d), water %d, gauges %d, post %s, buckets %d, players %d",
                (long)rims, (long)streams, (long)solidStreams, (long)water, (long)gauges, post ? "yes" : "no", (long)m.Buckets.Count, (long)m.Players().Count));
            Assert.AreEqual(32, rims, "16 solid rim segments per pool");
            Assert.AreEqual(4, streams, "a water stream under every tap");
            Assert.AreEqual(0, solidStreams, "the streams don't collide");
            Assert.AreEqual(2, water, "pool water nodes");
            Assert.AreEqual(2, gauges, "gauge nodes");
            Assert.IsNotNull(m.PoolWater[0]);
            Assert.IsNotNull(m.Gauge[1]);
            Assert.IsTrue(post, "the spigot post is solid (top at POST_H)");
            Assert.AreEqual(Math.Clamp(m.Players().Count + 2, 4, 12), m.Buckets.Count, "clamp(players + 2, 4, 12) buckets");
            Assert.AreEqual(m.Buckets.Count, m.S.Buckets.Count);
            Assert.AreEqual(m.TeamIds(0).Count, m.TeamIds(1).Count, "filler bots even the teams");
        }

        /// <summary>P4-BB-08 bucket_deliver (game.gd:1032-1075): the bucket fills to 10 L under a tap, arrives with
        /// &gt;= 6 L, the own pool rises by &gt;= 95% of it and the enemy pool stays empty.</summary>
        [UnityTest] public IEnumerator Deliver() => Run("bucket_deliver", LabPort.At(1), 40, m =>
        {
            Assert.GreaterOrEqual((double)m.LabM["filled_L"]!, R.BucketL - 0.1);
            Assert.GreaterOrEqual((double)m.LabM["arrived_L"]!, 6.0);
            Assert.AreEqual(0.0, (double)m.LabM["other_pool_L"]!);
        });

        /// <summary>P4-BB-08 bucket_spill (game.gd:1081-1184): tipped drains, walking spills little, sprinting is
        /// faster and spills more, a slap spills HIT_SPILL, a thrown bucket splashes and knocks the foe.</summary>
        [UnityTest] public IEnumerator Spill() => Run("bucket_spill", LabPort.At(2), 60, m =>
        {
            Assert.LessOrEqual((double)m.LabM["tipped_left_L"]!, 2.0);
            Assert.LessOrEqual((double)m.LabM["walk_spilt_L"]!, 3.0);
            Assert.Less((double)m.LabM["sprint_s"]!, (double)m.LabM["walk_s"]!);
            Assert.GreaterOrEqual((long)m.LabM["splash_knocked"]!, 1L);
        });

        /// <summary>P4-BB-09 bucket_rules (game.gd:1190-1278): 1 L per slosh with a 2 s cooldown, one steal and the
        /// steal-back refused, a release over your own pool pours, the card says 60 s.</summary>
        [UnityTest] public IEnumerator Rules() => Run("bucket_rules", LabPort.At(3), 40, m =>
        {
            Assert.AreEqual(R.SloshL, (double)m.LabM["slosh_after_2_presses_L"]!, 0.011);
            Assert.AreEqual(1L, (long)m.LabM["steals"]!);
            Assert.AreEqual(0L, (long)m.LabM["own_pool_release_splashes"]!);
            Assert.IsTrue((bool)m.LabM["card_round_time"]!);
        });

        /// <summary>P4-BB-04/09 bucket_bots (game.gd:395-406): 4 a side (the host played by bot_input) finish a match
        /// with a winner and &gt;= 60 L delivered; the results card has the water line.</summary>
        [UnityTest] public IEnumerator Bots() => Run("bucket_bots", LabPort.At(4), 420, m =>
        {
            Assert.AreEqual(8L, (long)m.LabM["players"]!);
            Assert.AreNotEqual("none", m.LabM["winner"]);
            Assert.GreaterOrEqual((double)m.LabM["total_L"]!, 60.0);
            bool water = false;
            foreach (var l in m.ExtraResults())
                if (l.StartsWith("Water poured this match", StringComparison.Ordinal)) water = true;
            Assert.IsTrue(water, "extra_results' water line");
        });

        /// <summary>P4-BB-07: the client visuals (game.gd:756-801) follow the state message (the host's own copy):
        /// pool water and gauge heights, a water disc in every bucket at its level.</summary>
        [UnityTest]
        public IEnumerator Visuals()
        {
            BucketBrigadeMode.LabOverride = "bucket_deliver";
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(5), dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("bucket_brigade");
                var m = (BucketBrigadeMode)srv.Session.Mode!;
                for (int i = 0; i < 60 * 4; i++)   // through the countdown into play
                    srv.Session.Tick();
                Assert.AreEqual(RoundPhase.Play, m.Phase);
                m.LabDone = true;   // (stop the lab driving the host)
                m.S.Pool[0] = m.S.Cap * 0.5;
                m.S.Pool[1] = 0.0;
                var b = m.Buckets[1];
                m.S.Lvl[b.Eid] = 7.0;
                for (int i = 0; i < 8; i++)
                    srv.Session.Tick();
                m.ClientFrame(0.0);
                yield return null;
                Assert.IsTrue(m.ClHas, "the state reached the host's own client side");
                Assert.AreEqual(m.S.Cap * 0.5, m.ClPools[0], 0.11);
                float wantH = (float)(0.5 * (R.RimH - 0.08) + 0.02);
                Assert.AreEqual(wantH * 0.5f, m.PoolWater[0]!.transform.localScale.y, 0.01f, "red water at half the rim");
                Assert.AreEqual(0.02f * 0.5f, m.PoolWater[1]!.transform.localScale.y, 0.01f, "blue water at the bottom");
                Assert.AreEqual((float)(0.5 * R.GaugeH), m.Gauge[0]!.transform.localScale.y, 0.01f, "red gauge half way");
                Assert.IsTrue(m.Discs.ContainsKey(b.Eid), "a disc in the bucket");
                var disc = m.Discs[b.Eid];
                Assert.IsTrue(disc.activeSelf);
                Assert.AreEqual((float)(-R.BH * 0.5 + 0.05 + m.ClLevels[b.Eid] / R.BucketL * (R.BH - 0.1)), disc.transform.localPosition.y, 0.005f, "the disc at the bucket's level");
                Debug.Log(GdFormat.F("PCLAB bb_visuals: water %.3f gauge %.2f disc %.3f (L %.1f)", (double)m.PoolWater[0]!.transform.localScale.y,
                    (double)m.Gauge[0]!.transform.localScale.y, (double)disc.transform.localPosition.y, m.ClLevels[b.Eid]));
            }
            finally
            {
                BucketBrigadeMode.LabOverride = "";
            }
        }

        /// <summary>P4-BB-06/10, the server-authoritative path: a dedicated server plays bucket_bots, a FishNet client
        /// joins (taking a filler bot's place) and gets every bucket and player entity, the buckets move on the
        /// client as on the server, and the pool level and bucket levels (BbStateMsg) reach its mode.</summary>
        [UnityTest]
        public IEnumerator StateReachesClient()
        {
            BucketBrigadeMode.LabOverride = "bucket_bots";
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(6), dedicated: true, modes: new ModeRegistry());
                var node = NetNode.Client("cl_bb", allowMultiple: true);
                SessionPeer.RegisterAll(node.Facade);
                var r = new Roster(node.Facade) { LocalName = "Bucky" };
                r.StartClient();
                node.Facade.Ready += r.SendRegister;
                using var cl = new SessionPeer(node, r, new ModeRegistry());
                srv.Session.ServerLoadMode("bucket_brigade");
                var m = (BucketBrigadeMode)srv.Session.Mode!;
                cl.Node.StartClient("127.0.0.1", LabPort.At(6));
                yield return NetHandshakeTests.Until(() => cl.Session.ModeId == "bucket_brigade", 10, "the client loads bucket_brigade");
                yield return NetHandshakeTests.Until(() =>
                {
                    if (m.Buckets.Count == 0) return false;
                    foreach (var b in m.Buckets)
                        if (b == null || !cl.Session.Entities.Has(b.Eid)) return false;
                    foreach (var p in m.Players())
                        if (!cl.Session.Entities.Has(p.Eid)) return false;
                    return m.Players().Count == 8;
                }, 15, "every bucket and all 8 players on the client");
                var cm = (BucketBrigadeMode)cl.Session.Mode!;
                yield return NetHandshakeTests.Until(() => m.Phase == RoundPhase.Play, 10, "the round starts");
                m.S.Pool[0] += 25.0;   // (a big pour: the client's copy must show it)
                bool poolSeen = false, levelSeen = false, moveSeen = false;
                float t0 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - t0 < 40f && !(poolSeen && levelSeen && moveSeen))
                {
                    if (cm.ClHas && cm.ClPools[0] >= 20.0)
                        poolSeen = true;
                    foreach (var b in m.Buckets)
                    {
                        if (b == null || !b.Valid || !cl.Session.Entities.TryGetValue(b.Eid, out var ce) || ce == null)
                            continue;
                        if (m.S.Lvl.Get(b.Eid, 0.0) > 1.0 && cm.ClLevels.TryGetValue(b.Eid, out var cll) && cll > 0.5)
                            levelSeen = true;
                        var home = R.BucketHome(m.Buckets.IndexOf(b), m.Buckets.Count);
                        if (System.Numerics.Vector3.Distance(b.Position, home) > 2.0f && System.Numerics.Vector3.Distance(ce.Position, b.Position) < 1.0f)
                            moveSeen = true;
                    }
                    yield return null;
                }
                Debug.Log(GdFormat.F("PCLAB bb_client: pool %s (%.1f), level %s, move %s, client entities %d", poolSeen ? "yes" : "no", cm.ClPools[0],
                    levelSeen ? "yes" : "no", moveSeen ? "yes" : "no", (long)cl.Session.Entities.Count));
                Assert.IsTrue(poolSeen, "the pool level reached the client");
                Assert.IsTrue(levelSeen, "a bucket's level reached the client");
                Assert.IsTrue(moveSeen, "a carried bucket moves on the client");
            }
            finally
            {
                BucketBrigadeMode.LabOverride = "";
            }
        }
    }
}
