using System;
using System.Collections;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Modes.GrandmasNap;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>Wave 4: the Grandma's Nap labs that need no bots (games/grandmas_nap/game.gd:1718-1978, 2298-2369) on
    /// RoundModeBase + Core NapRules, as a host (pid 1, Grandma) ticked by hand, and a real client. Godot 4180e4f7 baselines
    /// (headless, --fixed-fps 60): gn_seat drift 0.05, swivel 90 deg/s, looked; gn_catch only the moving kid busted;
    /// gn_noise sprint pings 3, silent 0, crash 1, startled 1, turn error 15 deg; gn_rules ok (wedge 12 m).
    /// gn_run, gn_win, gn_scale and gn_bots wait for Core NapBots (P4-GN-06). (Labs: LAB_PORT 7839, the client 7840.)</summary>
    public class GrandmasNapLabTests
    {
        static IEnumerator Run(string lab, double maxSecs, Action<GrandmasNapMode>? check = null)
        {
            GrandmasNapMode.LabOverride = lab;
            try
            {
                using var srv = SessionPeer.Server(7839, dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("grandmas_nap");
                var m = (GrandmasNapMode)srv.Session.Mode!;
                int ticks = 0;
                while (!m.LabDone && ticks < maxSecs * 60 && srv.Session.Mode == m)
                {
                    for (int i = 0; i < 60 && !m.LabDone; i++, ticks++)
                        srv.Session.Tick();
                    yield return null;
                }
                var d = new GdDict<string, object?>();
                foreach (var kv in m.LabM)
                    if (!kv.Key.StartsWith("_", StringComparison.Ordinal))
                        d[kv.Key] = kv.Value;
                Debug.Log("PCLAB " + lab + ": " + GdJson.Stringify(d) + " game_s=" + (ticks / 60.0).ToString("F1"));
                Assert.IsTrue(m.LabDone, lab + " reported: " + GdJson.Stringify(d));
                Assert.AreEqual("ok", m.LabM.Get("result", ""), lab + ": " + GdJson.Stringify(d));
                check?.Invoke(m);
            }
            finally
            {
                GrandmasNapMode.LabOverride = "";
            }
        }

        [UnityTest] public IEnumerator GnSeat() => Run("gn_seat", 30);
        [UnityTest] public IEnumerator GnCatch() => Run("gn_catch", 30);
        [UnityTest] public IEnumerator GnNoise() => Run("gn_noise", 40);
        [UnityTest] public IEnumerator GnRules() => Run("gn_rules", 20);

        /// <summary>Server + a real client (FishNet, real time): the client builds the same house from the seed and gets
        /// Grandma's state.</summary>
        [UnityTest]
        public IEnumerator GnNet()
        {
            using var srv = SessionPeer.Server(7840, dedicated: false, modes: new ModeRegistry());
            var node = SmuckoDome.Net.NetNode.Client("cl_Gn", allowMultiple: true);
            SessionPeer.RegisterAll(node.Facade);
            var r = new Roster(node.Facade) { LocalName = "Gn" };
            r.StartClient();
            node.Facade.Ready += r.SendRegister;
            using var cl = new SessionPeer(node, r, new ModeRegistry());
            cl.Node.StartClient("127.0.0.1", 7840);
            yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 2, 10, "the client registered");
            srv.Session.RequestMode("grandmas_nap");
            yield return NetHandshakeTests.Until(() => cl.Session.ModeId == "grandmas_nap", 10, "the client loads the house");
            var m = (GrandmasNapMode)srv.Session.Mode!;
            yield return NetHandshakeTests.Until(() => cl.Session.Mode is GrandmasNapMode cm && cm.LevelSeed >= 0 && cm.Cl != null && cm.Cl.Its.Count > 0, 20, "the client has the house and the state");
            var c = (GrandmasNapMode)cl.Session.Mode!;
            Debug.Log(GdFormat.F("PCLAB gn_net: server seed %d layout %s, client seed %d layout %s, its %d, client state its %d phase %s",
                m.LevelSeed, m.LayoutHash, c.LevelSeed, c.LayoutHash, (long)m.S.It.Count, (long)c.Cl!.Its.Count, c.Cl.Ph));
            Assert.AreEqual(m.LevelSeed, c.LevelSeed);
            Assert.AreEqual(m.LayoutHash, c.LayoutHash);
        }
    }
}
