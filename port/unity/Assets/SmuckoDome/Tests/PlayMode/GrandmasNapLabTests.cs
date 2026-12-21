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
    /// gn_run living 7 / hallway 5 cookies; gn_win crowd at 29.1 s, then Grandma at 90 s; gn_scale 2 ITs, 2 recliners, target 8,
    /// pings both; gn_bots kids 3 rounds, 18 cookies, 18 busts. (The bots: Core NapBots, P4-GN-06.)
    /// (Labs: LabPort +19, the client +0.)</summary>
    public class GrandmasNapLabTests
    {
        static IEnumerator Run(string lab, double maxSecs, Action<GrandmasNapMode>? check = null)
        {
            GrandmasNapMode.LabOverride = lab;
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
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
        [UnityTest] public IEnumerator GnRun() => Run("gn_run", 220);
        [UnityTest] public IEnumerator GnWin() => Run("gn_win", 220);
        [UnityTest] public IEnumerator GnScale() => Run("gn_scale", 120);
        [UnityTest] public IEnumerator GnBots() => Run("gn_bots", 330);

        /// <summary>game.gd:2486-2547 gn_seed_net, the gate of card S-FW-05b (LevelSeedSync): the host picks a random house
        /// (a seeded lab), two real clients join at once and a third late; every one gets the seed through the shared
        /// LevelSeed message (id 40) and builds the same layout and the same colliders.</summary>
        [UnityTest]
        public IEnumerator GnSeedNet()
        {
            GrandmasNapMode.LabOverride = "gn_seed_net";
            var kids = new System.Collections.Generic.List<SessionPeer>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(0), dedicated: false, modes: new ModeRegistry());
                srv.Session.RequestMode("grandmas_nap");
                yield return NetHandshakeTests.Until(() => srv.Session.Mode is GrandmasNapMode, 10, "the host built the house");
                var m = (GrandmasNapMode)srv.Session.Mode!;
                SessionPeer Join(int i)
                {
                    var node = SmuckoDome.Net.NetNode.Client("cl_GnSeed" + i, allowMultiple: true);
                    SessionPeer.RegisterAll(node.Facade);
                    var r = new Roster(node.Facade) { LocalName = "GnSeed" + i };
                    r.StartClient();
                    node.Facade.Ready += r.SendRegister;
                    var cl = new SessionPeer(node, r, new ModeRegistry());
                    cl.Node.StartClient("127.0.0.1", LabPort.At(0));
                    kids.Add(cl);
                    return cl;
                }
                bool Built(SessionPeer c) => c.Session.Mode is GrandmasNapMode cm && cm.LevelSeed >= 0;
                Join(0);
                Join(1);
                yield return NetHandshakeTests.Until(() => kids.TrueForAll(Built), 15, "two clients built the house");
                yield return new WaitForSeconds(1.0f);
                Join(2);
                yield return NetHandshakeTests.Until(() => kids.TrueForAll(Built), 15, "the late joiner built the house");
                var lines = new System.Collections.Generic.List<string>();
                foreach (var c in kids)
                {
                    var cm = (GrandmasNapMode)c.Session.Mode!;
                    lines.Add(GdFormat.F("%d/%s/%s", cm.LevelSeed, cm.LayoutHash, cm.BuiltHash));
                    Assert.AreEqual(m.LevelSeed, cm.LevelSeed, "seed");
                    Assert.AreEqual(m.LayoutHash, cm.LayoutHash, "layout");
                    Assert.AreEqual(m.BuiltHash, cm.BuiltHash, "built");
                }
                Debug.Log(GdFormat.F("PCLAB gn_seed_net: host %d/%s/%s, clients %s", m.LevelSeed, m.LayoutHash, m.BuiltHash, string.Join(" ", lines)));
                Assert.Greater(m.LevelSeed, 0L, "a seeded lab gets a generated house");
            }
            finally
            {
                foreach (var k in kids) k.Dispose();
                GrandmasNapMode.LabOverride = "";
            }
        }

        /// <summary>Server + a real client (FishNet, real time): the client builds the same house from the seed and gets
        /// Grandma's state.</summary>
        [UnityTest]
        public IEnumerator GnNet()
        {
            using var srv = SessionPeer.Server(LabPort.At(0), dedicated: false, modes: new ModeRegistry());
            var node = SmuckoDome.Net.NetNode.Client("cl_Gn", allowMultiple: true);
            SessionPeer.RegisterAll(node.Facade);
            var r = new Roster(node.Facade) { LocalName = "Gn" };
            r.StartClient();
            node.Facade.Ready += r.SendRegister;
            using var cl = new SessionPeer(node, r, new ModeRegistry());
            cl.Node.StartClient("127.0.0.1", LabPort.At(0));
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
