using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Modes.SprinklerJump;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>port/PHASE2.md 4.3 step 11: results_lab.gd results_card (slice subset: a real Sprinkler Jump match end)
    /// and game.gd:533-551 endmatch: the card on every screen, then the yard after RESULTS_TIME (early: 5 s).</summary>
    public class ResultsLabTests
    {
        [UnityTest]
        public IEnumerator ResultsCardThenYard()
        {
            SprinklerJumpMode.LabOverride = "sj_match";   // (7 filler bots + the host playing like a bot: a whole match)
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(8), dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                var gs = srv.Session;
                gs.ServerLoadMode("sprinkler_jump");
                int ticks = 0, cardTick = -1, yardTick = -1;
                while (yardTick < 0 && ticks < 400 * 60)
                {
                    for (int i = 0; i < 120 && yardTick < 0; i++, ticks++)
                    {
                        gs.Tick();
                        if (cardTick < 0 && gs.State == "results")
                            cardTick = ticks;
                        if (cardTick >= 0 && gs.ModeId == "lobby")
                            yardTick = ticks;
                    }
                    yield return null;
                }
                var c = gs.LastCard;
                Debug.Log("PCLAB results_card: " + (c != null ? c.Kind + " | " + c.Line() : "(none)") + GdFormat.F(" | card at %.1f s, yard %.2f s later",
                    cardTick / 60.0, (yardTick - cardTick) / 60.0));
                Assert.IsNotNull(c, "a card");
                Assert.AreEqual("match", c!.Kind);
                // everyone in the roster is on it, once, by name (filler bots' bodies are rows too: results.gd builds from both)
                foreach (var kv in gs.Roster.Players)
                    Assert.AreEqual(1, c.Rows.FindAll(r => r.Name == kv.Value.Name).Count, kv.Value.Name + " on the card once");
                Assert.GreaterOrEqual(c.Rows.Count, gs.Roster.Players.Count);
                for (int i = 1; i < c.Rows.Count; i++)
                    Assert.LessOrEqual(c.Rows[i - 1].Rank, c.Rows[i].Rank, "places sorted");
                Assert.AreEqual(1, c.Rows[0].Rank, "rank 1 first");
                Assert.AreEqual("lobby", gs.ModeId, "back in the yard");
                Assert.AreEqual(ResultsFlow.ResultsTime, (yardTick - cardTick) / 60.0, 0.1, "after RESULTS_TIME");
            }
            finally
            {
                SprinklerJumpMode.LabOverride = "";
            }
        }

        [UnityTest]
        public IEnumerator EndMatchByHost()
        {
            using var srv = SessionPeer.Server(LabPort.At(9), dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            var gs = srv.Session;
            gs.ServerLoadMode("sprinkler_jump");
            for (int i = 0; i < 60; i++)
                gs.Tick();
            gs.AskEndMatch();
            Assert.AreEqual("results", gs.State);
            var c = gs.LastCard!;
            int t = 0;
            while (gs.ModeId != "lobby" && t < 20 * 60)
            {
                gs.Tick();
                t++;
                if (t % 120 == 0)
                    yield return null;
            }
            Debug.Log(GdFormat.F("PCLAB endmatch: kind=%s head=%s sub=%s rows=%d yard after %.2f s", c.Kind, c.Head, c.Sub, (long)c.Rows.Count, t / 60.0));
            Assert.AreEqual("early", c.Kind);
            Assert.AreEqual("MATCH ENDED EARLY", c.Head);
            Assert.AreEqual("HOST CALLED IT", c.Sub);
            Assert.AreEqual(0, c.Rows.Count);
            Assert.AreEqual("lobby", gs.ModeId);
            Assert.AreEqual(ResultsFlow.EarlyTime, t / 60.0, 0.1);
        }
    }
}
