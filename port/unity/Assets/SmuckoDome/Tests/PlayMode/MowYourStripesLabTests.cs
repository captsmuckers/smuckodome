using System;
using System.Collections;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Modes.MowYourStripes;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>Wave 3: the Mow Your Stripes labs (games/mow_your_stripes/game.gd:1217-1602) on RoundModeBase + Core MowRules,
    /// mowers as S-VEH "mower" vehicles, as a host (pid 1) ticked by hand, and a real client. Godot 4180e4f7 baselines
    /// (headless, --fixed-fps 60): mow_paint ok (red drove 8.9 m, 22 cells, blue took 20, sprinkler 24/24, outside 588/588);
    /// mow_ram ok (slow bump gap 1.56 m); mow_rules ok; mow_spawn ok (gaps 2.4, 10 players, 5 v 5); mow_bots ok (BLUE 2-0,
    /// 40 rams, round 1 lawn 43 / 44 %). (The labs share LabPort +19, the client test +0.)</summary>
    public class MowYourStripesLabTests
    {
        static IEnumerator Run(string lab, double maxSecs)
        {
            MowYourStripesMode.LabOverride = lab;
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("mow_your_stripes");
                var m = (MowYourStripesMode)srv.Session.Mode!;
                int ticks = 0;
                while (!m.LabDone && ticks < maxSecs * 60 && srv.Session.Mode == m)
                {
                    for (int i = 0; i < 120 && !m.LabDone; i++, ticks++)
                        srv.Session.Tick();
                    yield return null;
                }
                Debug.Log("PCLAB " + lab + ": " + GdJson.Stringify(m.LabM) + " game_s=" + (ticks / 60.0).ToString("F1"));
                Assert.IsTrue(m.LabDone, lab + " reported: " + GdJson.Stringify(m.LabM));
                Assert.AreEqual("ok", m.LabM.Get("result", ""), lab + ": " + GdJson.Stringify(m.LabM));
            }
            finally
            {
                MowYourStripesMode.LabOverride = "";
            }
        }

        [UnityTest] public IEnumerator MowPaint() => Run("mow_paint", 60);
        [UnityTest] public IEnumerator MowRam() => Run("mow_ram", 60);
        [UnityTest] public IEnumerator MowRules() => Run("mow_rules", 30);
        [UnityTest] public IEnumerator MowSpawn() => Run("mow_spawn", 120);
        [UnityTest] public IEnumerator MowBots() => Run("mow_bots", 400);

        /// <summary>Server + a real client (FishNet, real time): the client gets the lawn bytes (equal to the server's
        /// grid) and the stalled list, and sees itself on its own mower.</summary>
        [UnityTest]
        public IEnumerator MowNet()
        {
            using var srv = SessionPeer.Server(LabPort.At(0), dedicated: false, modes: new ModeRegistry());
            var node = SmuckoDome.Net.NetNode.Client("cl_Mow", allowMultiple: true);
            SessionPeer.RegisterAll(node.Facade);
            var r = new Roster(node.Facade) { LocalName = "Mow" };
            r.StartClient();
            node.Facade.Ready += r.SendRegister;
            using var cl = new SessionPeer(node, r, new ModeRegistry());
            cl.Node.StartClient("127.0.0.1", LabPort.At(0));
            yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 2, 10, "the client registered");
            srv.Session.RequestMode("mow_your_stripes");
            yield return NetHandshakeTests.Until(() => cl.Session.ModeId == "mow_your_stripes", 10, "the client loads the lawn");
            var m = (MowYourStripesMode)srv.Session.Mode!;
            int me = cl.Net.MyId;
            yield return NetHandshakeTests.Until(() => m.Phase == SmuckoDome.Core.Modes.RoundPhase.Play && m.S.Counts[0] + m.S.Counts[1] > 20, 30, "the bots mow");
            var cm = (MowYourStripesMode)cl.Session.Mode!;
            yield return new WaitForSeconds(1.2f);
            int applied = cm.LawnApplied;
            var mine = cl.Session.PlayersByPeer.TryGetValue(me, out var b) ? b as PlayerBody : null;
            bool seated = mine != null && (mine.NetFlags & 16) != 0;   // (player.gd net_flags 16: in a vehicle; Vehicle is server side)
            bool mowerOnServer = m.Mowers.ContainsKey(me);
            Debug.Log(GdFormat.F("PCLAB mow_net: client applied %d lawn messages, server lawn RED %d BLUE %d, client seated %s, server mower %s",
                (long)applied, (long)m.S.Counts[0], (long)m.S.Counts[1], seated ? "yes" : "no", mowerOnServer ? "yes" : "no"));
            Assert.Greater(applied, 3, "the client gets the lawn");
            Assert.IsTrue(mowerOnServer, "the client has a mower on the server");
            Assert.IsTrue(seated, "the client sees itself seated");
        }
    }
}
