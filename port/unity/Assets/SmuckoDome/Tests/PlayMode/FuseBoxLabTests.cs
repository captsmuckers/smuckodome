using System;
using System.Collections;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Modes.FuseBox;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>Wave 2: the Fuse Box labs (games/fuse_box/game.gd:1356-1615) on RoundModeBase + Core FuseRules, as a host
    /// (pid 1) ticked by hand, and a real client. Godot 4180e4f7 baselines (headless, --fixed-fps 60): fb_zap zapped at
    /// 0.58 s, reset to 4, next Sparky; fb_safe flipped at 0.58 s, next Volt at the panel; fb_noslap nothing (host moved
    /// 0.03); fb_wall min z 2.88 / 2.88 (glass 2.4), 13 shoves; fb_turns 10 done, max back 1.2 s, 2 panels; fb_match 8 players,
    /// 4 rounds, 55 presses, 23 zaps; fb_big 16 players, 2 rounds, 80 presses; fb_buttons all as expected (n 4);
    /// fb_overtime 1 overtime, 4.0 s, one winner; fb_double 2 winners, 1 double. (The labs share LabPort +19.)</summary>
    public class FuseBoxLabTests
    {
        static IEnumerator Run(string lab, double maxSecs, Action<FuseBoxMode> check)
        {
            FuseBoxMode.LabOverride = lab;
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("fuse_box");
                var m = (FuseBoxMode)srv.Session.Mode!;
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
                FuseBoxMode.LabOverride = "";
            }
        }

        [UnityTest] public IEnumerator FbZap() => Run("fb_zap", 30, m => Assert.AreEqual(true, m.LabM["all_up"]));
        [UnityTest] public IEnumerator FbSafe() => Run("fb_safe", 30, m => Assert.AreEqual(false, m.LabM["out"]));
        [UnityTest] public IEnumerator FbNoslap() => Run("fb_noslap", 30, m => Assert.AreEqual(0L, m.LabM["flipped"]));
        [UnityTest] public IEnumerator FbWall() => Run("fb_wall", 30, m => Assert.AreEqual(0L, m.LabM["fenced"]));
        [UnityTest] public IEnumerator FbTurns() => Run("fb_turns", 120, m => Assert.GreaterOrEqual((long)m.LabM["max_on"]!, 2L));
        [UnityTest] public IEnumerator FbButtons() => Run("fb_buttons", 30, m => Assert.AreEqual("", m.LabM["press"]));
        [UnityTest] public IEnumerator FbOvertime() => Run("fb_overtime", 60, m => Assert.AreEqual(1L, m.LabM["winners"]));
        [UnityTest] public IEnumerator FbDouble() => Run("fb_double", 30, m => Assert.AreEqual(2L, m.LabM["winners"]));
        [UnityTest] public IEnumerator FbMatch() => Run("fb_match", 600, m => Assert.AreEqual(8L, m.LabM["players"]));
        [UnityTest] public IEnumerator FbBig() => Run("fb_big", 600, m => Assert.AreEqual(16L, m.LabM["players"]));

        /// <summary>Server + a real client (FishNet, real time): the client loads the garage; when a turn starts the
        /// active player is sent to the panel on the server and the client sees them there; the panel's LED counts down
        /// on the client.</summary>
        [UnityTest]
        public IEnumerator FbNet()
        {
            using var srv = SessionPeer.Server(LabPort.At(0), dedicated: false, modes: new ModeRegistry());
            var node = SmuckoDome.Net.NetNode.Client("cl_Fb", allowMultiple: true);
            SessionPeer.RegisterAll(node.Facade);
            var r = new Roster(node.Facade) { LocalName = "Fb" };
            r.StartClient();
            node.Facade.Ready += r.SendRegister;
            using var cl = new SessionPeer(node, r, new ModeRegistry());
            cl.Node.StartClient("127.0.0.1", LabPort.At(0));
            yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 2, 10, "the client registered");
            srv.Session.RequestMode("fuse_box");
            yield return NetHandshakeTests.Until(() => cl.Session.ModeId == "fuse_box", 10, "the client loads the garage");
            var m = (FuseBoxMode)srv.Session.Mode!;
            yield return NetHandshakeTests.Until(() => m.S.Panels.Count > 0 && m.S.Panels[0].Stage == SmuckoDome.Core.Modes.FuseBox.FbStage.Turn, 10, "a turn starts");
            int pid = m.S.Panels[0].Pid;
            yield return new WaitForSeconds(0.5f);
            var sp = srv.Session.PlayersByPeer[pid]!;
            var cp = cl.Session.PlayersByPeer[pid]!;
            float gap = System.Numerics.Vector3.Distance(sp.Position, cp.Position);
            string led = cl.Session.Buttons!.LedShown("m|led.0");
            Debug.Log(GdFormat.F("PCLAB fb_net: turn for %d, server-client gap %.2f m, in the pit on the client %s, client LED '%s'",
                (long)pid, (double)gap, SmuckoDome.Core.Modes.FuseBox.FuseRules.InPit(cp.Position).ToString(), led));
            Assert.IsTrue(SmuckoDome.Core.Modes.FuseBox.FuseRules.InPit(cp.Position), "the client sees the active player at the panel");
            Assert.Less(gap, 0.6f);
            Assert.IsTrue(led != "", "the panel's LED reaches the client");
        }
    }
}
