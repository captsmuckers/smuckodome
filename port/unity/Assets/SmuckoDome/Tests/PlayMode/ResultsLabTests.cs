using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Modes.SprinklerJump;
using SmuckoDome.Core.Modes;
using UnityEngine.UIElements;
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

        /// <summary>Section 7 #12: the whole card (teams, colours, bots, MVP pay, awards) reaches a real client over the
        /// network, so its results card can draw it (the card message used to carry names, ranks and pay only).</summary>
        [UnityTest]
        public IEnumerator CardReachesAClient()
        {
            var kids = new List<SessionPeer>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(10), dedicated: false, modes: new ModeRegistry());
                var gs = srv.Session;
                gs.ServerLoadMode("sprinkler_jump");
                var cl = DeadlineLabTests.Join(LabPort.At(10), "Watcher", kids);
                yield return srv.UntilTicks(() => cl.Session.ModeId == "sprinkler_jump", 20, "the client in the match");
                var card = new ResultsCard { Kind = "match", Mode = "sprinkler_jump", Title = "Sprinkler Jump", Fmt = "Teams", Layout = "teams", Head = "BLUE WINS!", Sub = "2 - 1", Unit = "", Details = "x", Time = 10 };
                for (int i = 0; i < 6; i++)
                {
                    var r = new ResultsRow { Pid = 50 + i, Name = "P" + i, Color = new Rgba(0.1f * i, 0.5f, 0.9f), Team = i % 2, Tcol = i % 2 == 0 ? new Rgba(0.95f, 0.25f, 0.2f) : new Rgba(0.25f, 0.5f, 1.0f),
                        Bot = i > 3, Rank = i + 1, Win = i % 2 == 1, Mvp = i == 1, MvpPay = 25, Val = -1, Pay = 60 - i, Pts = 2, Total = 7, Secs = 90 + i };
                    if (i == 2)
                    {
                        r.Awards.Add(("Pusher", "fame", "7 shoves"));
                        r.Awards.Add(("Soggy", "shame", "fell in 5 times"));
                    }
                    card.Rows.Add(r);
                }
                card.Teams.Add(new ResultsTeam { T = 0, Name = "RED", Color = new Rgba(0.95f, 0.25f, 0.2f), Score = 1, Won = false });
                card.Teams.Add(new ResultsTeam { T = 1, Name = "BLUE", Color = new Rgba(0.25f, 0.5f, 1.0f), Score = 2, Won = true });
                typeof(GameSession).GetMethod("ShowCard", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(gs, new object[] { card, 10.0 });
                yield return srv.UntilTicks(() => cl.Session.LastCard != null && cl.Session.State == "results", 5, "the card on the client");
                var got = cl.Session.LastCard!.ToCard();
                Debug.Log("PCLAB results_net: " + cl.Session.LastCard.Line() + " | teams " + got.Teams.Count + " awards " + got.Rows[2].Awards.Count);
                Assert.AreEqual("teams", got.Layout);
                Assert.AreEqual("Teams", got.Fmt);
                Assert.AreEqual(2, got.Teams.Count);
                Assert.IsTrue(got.Teams[1].Won);
                Assert.AreEqual(6, got.Rows.Count);
                for (int i = 0; i < 6; i++)
                {
                    Assert.AreEqual(card.Rows[i].Team, got.Rows[i].Team);
                    Assert.AreEqual(card.Rows[i].Tcol, got.Rows[i].Tcol);
                    Assert.AreEqual(card.Rows[i].Color, got.Rows[i].Color);
                    Assert.AreEqual(card.Rows[i].Bot, got.Rows[i].Bot);
                    Assert.AreEqual(card.Rows[i].MvpPay, got.Rows[i].MvpPay);
                    Assert.AreEqual(card.Rows[i].Secs, got.Rows[i].Secs);
                    CollectionAssert.AreEqual(card.Rows[i].Awards, got.Rows[i].Awards);
                }
                // and the client's card draws it
                var v = new SmuckoDome.Game.UI.ResultsCardView();
                v.Show(got, 51);
                Assert.AreEqual(59, v.MyPay);
                Assert.IsNotNull(v.Root.Q("banner1"));
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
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
