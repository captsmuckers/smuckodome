using System;
using System.Collections;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Modes.Bumper;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>Wave 3: the Yoga Ball Sumo labs (games/bumper/game.gd:1271-1461) on RoundModeBase + Core BumperMatch /
    /// BumperBall / BumperFloor, ball vehicles (S-VEH), as a host (pid 1) ticked by hand, and a real client. Godot 4180e4f7
    /// baselines (headless, --fixed-fps 60): bumper_knock plain 2.16, dash 5.37, braced 1.73, headon 2.71 m; bumper_pies
    /// ball speed 5.16, credited; bumper_stages tramp, deck, pool (3 rounds); bumper_overtime one winner, 3.7 s; pool / tramp /
    /// deck / big: one winner after 4 rounds, 20-45 knock-offs. (The labs share LabPort +19.)</summary>
    public class BumperLabTests
    {
        static IEnumerator Run(string lab, double maxSecs, Action<BumperMode> check)
        {
            BumperMode.LabOverride = lab;
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("bumper");
                var m = (BumperMode)srv.Session.Mode!;
                int ticks = 0;
                while (!m.LabDone && ticks < maxSecs * 60 && srv.Session.Mode == m)
                {
                    for (int i = 0; i < 120 && !m.LabDone; i++, ticks++)
                        srv.Session.Tick();
                    yield return null;
                }
                var d = new GdDict<string, object?>();
                foreach (var kv in m.LabM)
                    if (!kv.Key.StartsWith("_", StringComparison.Ordinal))
                        d[kv.Key] = kv.Value;
                Debug.Log("PCLAB " + lab + ": " + GdJson.Stringify(d) + " game_s=" + (ticks / 60.0).ToString("F1"));
                Assert.IsTrue(m.LabDone, lab + " reported: " + GdJson.Stringify(d));
                Assert.IsFalse(m.LabM.Has("FAIL"), lab + ": " + GdJson.Stringify(d));
                check(m);
            }
            finally
            {
                BumperMode.LabOverride = "";
            }
        }

        [UnityTest] public IEnumerator BumperKnock() => Run("bumper_knock", 60, m => Assert.Greater((double)m.LabM["dash"]!, (double)m.LabM["plain"]!));
        [UnityTest] public IEnumerator BumperPies() => Run("bumper_pies", 30, m => Assert.AreEqual(1L, m.LabM["credited"]));
        [UnityTest] public IEnumerator BumperStages() => Run("bumper_stages", 300, m => Assert.GreaterOrEqual((long)m.LabM["rounds"]!, 2L));
        [UnityTest] public IEnumerator BumperOvertime() => Run("bumper_overtime", 120, m => Assert.AreEqual(1L, m.LabM["winners"]));
        [UnityTest] public IEnumerator BumperPool() => Run("bumper_pool", 400, m => Assert.AreEqual(1L, m.LabM["winners"]));
        [UnityTest] public IEnumerator BumperTramp() => Run("bumper_tramp", 400, m => Assert.AreEqual(1L, m.LabM["winners"]));
        [UnityTest] public IEnumerator BumperDeck() => Run("bumper_deck", 400, m => Assert.AreEqual(1L, m.LabM["winners"]));
        [UnityTest] public IEnumerator BumperBig() => Run("bumper_big", 400, m => Assert.AreEqual(16L, m.LabM["players"]));

        /// <summary>Server + a real client (FishNet, real time): the client loads the arenas, sees every ball where the
        /// server has it, with its rider seated on it.</summary>
        [UnityTest]
        public IEnumerator BumperNet()
        {
            using var srv = SessionPeer.Server(LabPort.At(0), dedicated: false, modes: new ModeRegistry());
            var node = SmuckoDome.Net.NetNode.Client("cl_Bm", allowMultiple: true);
            SessionPeer.RegisterAll(node.Facade);
            var r = new Roster(node.Facade) { LocalName = "Bm" };
            r.StartClient();
            node.Facade.Ready += r.SendRegister;
            using var cl = new SessionPeer(node, r, new ModeRegistry());
            cl.Node.StartClient("127.0.0.1", LabPort.At(0));
            yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 2, 10, "the client registered");
            srv.Session.RequestMode("bumper");
            yield return NetHandshakeTests.Until(() => cl.Session.ModeId == "bumper", 10, "the client loads the arenas");
            var m = (BumperMode)srv.Session.Mode!;
            yield return NetHandshakeTests.Until(() => m.AliveBalls().Count == 2, 10, "two balls");
            yield return new WaitForSeconds(0.6f);
            float worst = 0f;
            foreach (var b in m.AliveBalls())
            {
                Assert.IsTrue(cl.Session.Entities.ContainsKey(b.Eid), "the client has the ball");
                worst = Math.Max(worst, System.Numerics.Vector3.Distance(b.Position, ((EntityBase)cl.Session.Entities[b.Eid]).Position));
            }
            var clientMe = cl.Session.PlayersByPeer[2]!;
            var myBall = m.BallOf(2)!;
            float seat = System.Numerics.Vector3.Distance(clientMe.Position, myBall.Position);
            Debug.Log(GdFormat.F("PCLAB bumper_net: %d balls, worst server-client gap %.2f m, the client's body %.2f m from its ball on the server", (long)m.AliveBalls().Count, (double)worst, (double)seat));
            Assert.Less(worst, 0.6f);
            Assert.Less(seat, 2.2f, "the client sees itself riding its ball");
        }
    }
}
