using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Game;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>port/PHASE2.md 4.3 step 10: prematch_lab.gd prematch_ready and prematch_net (practice is off in the slice:
    /// the net lab readies instead of voting practice).</summary>
    public class PrematchLabTests
    {
        /// <summary>prematch_lab.gd:151-177 prematch_ready: 3 stand-ins + a --bot (always ready). 3 of 4 people ready:
        /// MOST (the clock drops to 20), no countdown; the 4th readies: MATCH IN 5; one un-readies: it stops; ready
        /// again: the match ("ready"), 4.5-5.6 s later.</summary>
        [UnityTest]
        public IEnumerator PrematchReady()
        {
            PrematchNode.Played.Clear();   // (static per process, like prematch.gd:68: a fresh screen, not a repeat)
            using var srv = SessionPeer.Server(LabPort.At(6), dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            srv.Session.PrematchOn = true;
            var gs = srv.Session;
            gs.ServerLoadMode("sprinkler_jump");
            Assert.AreEqual("intro", gs.State, "the screen is up");
            var pg = gs.PrematchN!;
            var players = (GdDict<int, RosterEntry>)gs.Roster.Players;
            for (int k = 0; k < 3; k++)
                players[901 + k] = new RosterEntry { Name = "Stand" + k };
            players[950] = new RosterEntry { Name = "Bot", Bot = true };
            var log = new Dictionary<string, object>();
            int phase = 1;
            double clock = 0, mark = 0;
            int ticks = 0;
            while (phase < 99 && ticks < 120 * 60)
            {
                for (int i = 0; i < 30 && phase < 99; i++, ticks++)
                {
                    gs.Tick();
                    clock += 1.0 / 60.0;
                    bool Since(double t) => clock - mark >= t;
                    void Next() { phase++; mark = clock; }
                    if (phase == 1 && Since(1.0))
                    {
                        foreach (int pid in new[] { 1, 901, 902 })
                            pg.Ask(pid, "ready");
                        Next();
                    }
                    else if (phase == 2 && Since(0.5))
                    {
                        log["most"] = pg.Clock.MostOn;
                        log["t_most"] = Math.Round(pg.Clock.ClockLeft(), 1);
                        log["no_countdown"] = pg.Clock.GoT < 0.0;
                        log["bot_ready"] = pg.Clock.Ready.Has(950);
                        pg.Ask(903, "ready");
                        Next();
                    }
                    else if (phase == 3 && Since(0.5))
                    {
                        log["countdown"] = pg.Clock.GoT > 0.0 && pg.Clock.GoWhy == "ready";
                        pg.Ask(903, "ready");   // (a toggle: un-ready)
                        log["cancelled"] = pg.Clock.GoT < 0.0;
                        pg.Ask(903, "ready");
                        Next();
                    }
                    else if (phase == 4 && gs.State == "play")
                    {
                        log["after"] = Math.Round(clock - mark, 1);
                        log["how"] = pg.Clock.How;
                        log["practicing"] = pg.Clock.Practicing;
                        phase = 99;
                    }
                }
                yield return null;
            }
            var parts = new List<string>();
            foreach (var kv in log)
                parts.Add(kv.Key + "=" + Convert.ToString(kv.Value, System.Globalization.CultureInfo.InvariantCulture));
            Debug.Log("PCLAB prematch_ready: " + string.Join(" ", parts) + " events=" + string.Join(",", pg.Events));
            Assert.AreEqual(99, phase, "reached the match");
            Assert.IsTrue((bool)log["most"] && (double)log["t_most"] <= PrematchClock.Most && (double)log["t_most"] > PrematchClock.Most - 1.0, "MOST: a 20 s clock");
            Assert.IsTrue((bool)log["no_countdown"], "3 of 4: no countdown yet");
            Assert.IsTrue((bool)log["bot_ready"], "the --bot is always ready");
            Assert.IsTrue((bool)log["countdown"], "everyone ready: MATCH IN 5");
            Assert.IsTrue((bool)log["cancelled"], "an un-ready stops it");
            Assert.AreEqual("ready", (string)log["how"]);
            Assert.That((double)log["after"], Is.InRange(4.5, 5.6), "MATCH IN 5");
            Assert.IsFalse((bool)log["practicing"]);
        }

        /// <summary>prematch_net (slice subset): a real client sees the screen (its HUD message), readies with a message
        /// next to the host: the match starts on the server and the client hears "play".</summary>
        [UnityTest]
        public IEnumerator PrematchNet()
        {
            PrematchNode.Played.Clear();   // (static per process, like prematch.gd:68: a fresh screen, not a repeat)
            using var srv = SessionPeer.Server(LabPort.At(7), dedicated: false, modes: new ModeRegistry());
            srv.Session.PrematchOn = true;
            var node = SmuckoDome.Net.NetNode.Client("cl_Pm", allowMultiple: true);
            SessionPeer.RegisterAll(node.Facade);
            var r = new Roster(node.Facade) { LocalName = "Pm" };
            r.StartClient();
            node.Facade.Ready += r.SendRegister;
            using var cl = new SessionPeer(node, r, new ModeRegistry());
            cl.Node.StartClient("127.0.0.1", LabPort.At(7));
            yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 2, 10, "the client registered");
            srv.Session.RequestMode("sprinkler_jump");
            yield return NetHandshakeTests.Until(() => cl.Session.LastPrematch != null && cl.Session.LastPrematch.Open, 10, "the client sees the screen");
            var seen = cl.Session.LastPrematch!;
            Assert.AreEqual("sprinkler_jump", seen.Mode);
            Assert.AreEqual(2, seen.Humans);
            cl.Session.AskPrematch("ready");
            yield return NetHandshakeTests.Until(() => cl.Session.LastPrematch!.MeReady, 5, "the server has the client READY");
            srv.Session.AskPrematch("ready");
            float t0 = Time.realtimeSinceStartup;
            yield return NetHandshakeTests.Until(() => srv.Session.State == "play", 10, "the match starts");
            float after = Time.realtimeSinceStartup - t0;
            yield return NetHandshakeTests.Until(() => cl.Session.State == "play", 5, "the client hears it");
            Debug.Log(GdFormat.F("PCLAB prematch_net: client saw mode=%s humans=%d, client ready ok, match after %.1f s (how=%s), client state %s",
                seen.Mode, (long)seen.Humans, after, srv.Session.PrematchN!.Clock.How, cl.Session.State));
            Assert.AreEqual("ready", srv.Session.PrematchN!.Clock.How);
        }
    }
}
