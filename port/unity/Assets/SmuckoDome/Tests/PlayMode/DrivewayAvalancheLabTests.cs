using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Modes.DrivewayAvalanche;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>Wave 2: the Driveway Avalanche labs (games/driveway_avalanche/game.gd:1156-1313) on RoundModeBase + Core
    /// AvalancheRules, as a host (pid 1) ticked by hand, and a real client watching the junk come down. Godot 4180e4f7
    /// baselines (headless, --fixed-fps 60): da_hit bin knocked, slide 5.41 m, back up 4.32 s, fridge slide 7.97 m, 2 rolls;
    /// da_top climbers win, t 0.52 s; da_rules ok (far climber 3.0 m); da_scale 12 players, 2 ITs, rate 0.7, climbers,
    /// 137 rolls / 68 hits; da_match climbers 3-0, 183 rolls / 54 hits, 8 shoves.</summary>
    public class DrivewayAvalancheLabTests
    {
        static IEnumerator Run(string lab, ushort port, double maxSecs, Action<DrivewayAvalancheMode> check)
        {
            DrivewayAvalancheMode.LabOverride = lab;
            try
            {
                using var srv = SessionPeer.Server(port, dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("driveway_avalanche");
                var m = (DrivewayAvalancheMode)srv.Session.Mode!;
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
                DrivewayAvalancheMode.LabOverride = "";
            }
        }

        [UnityTest] public IEnumerator DaHit() => Run("da_hit", LabPort.At(13), 30, m =>
        {
            Assert.GreaterOrEqual((double)m.LabM["bin_slide_m"]!, 2.0);
            Assert.GreaterOrEqual((double)m.LabM["fridge_slide_m"]!, 2.0);
        });

        [UnityTest] public IEnumerator DaTop() => Run("da_top", LabPort.At(14), 30, m => Assert.AreEqual("climbers", m.LabM["winner"]));

        [UnityTest] public IEnumerator DaRules() => Run("da_rules", LabPort.At(15), 30, m =>
        {
            Assert.AreEqual(true, m.LabM["shove_near"]);
            Assert.AreEqual(false, m.LabM["shove_far_or_immune"]);
        });

        [UnityTest] public IEnumerator DaScale() => Run("da_scale", LabPort.At(16), 120, m =>
        {
            Assert.AreEqual(12L, m.LabM["players"]);
            Assert.AreEqual(2L, m.LabM["its"]);
        });

        [UnityTest] public IEnumerator DaMatch() => Run("da_match", LabPort.At(17), 400, m => Assert.GreaterOrEqual((long)m.LabM["hits"]!, 3L));

        /// <summary>Server + a real client (FishNet, real time): the client loads the hill, and the junk the IT rolls in
        /// da_hit shows up on the client where the server has it.</summary>
        [UnityTest]
        public IEnumerator DaNet()
        {
            DrivewayAvalancheMode.LabOverride = "da_hit";
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(18), dedicated: false, modes: new ModeRegistry());
                var node = SmuckoDome.Net.NetNode.Client("cl_Da", allowMultiple: true);
                SessionPeer.RegisterAll(node.Facade);
                var r = new Roster(node.Facade) { LocalName = "Da" };
                r.StartClient();
                node.Facade.Ready += r.SendRegister;
                using var cl = new SessionPeer(node, r, new ModeRegistry());
                cl.Node.StartClient("127.0.0.1", LabPort.At(18));
                yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 2, 10, "the client registered");
                srv.Session.RequestMode("driveway_avalanche");
                yield return NetHandshakeTests.Until(() => cl.Session.ModeId == "driveway_avalanche", 10, "the client loads the hill");
                var m = (DrivewayAvalancheMode)srv.Session.Mode!;
                yield return NetHandshakeTests.Until(() => m.S.Junk.Count > 0, 10, "the IT rolls junk");
                int eid = m.S.Junk[0];
                yield return NetHandshakeTests.Until(() => cl.Session.Entities.ContainsKey(eid), 5, "the client has the junk");
                yield return new WaitForSeconds(0.4f);
                if (!srv.Session.Entities.TryGetValue(eid, out var se) || !cl.Session.Entities.TryGetValue(eid, out var ce))
                    Assert.Fail("the junk went away too soon");
                else
                {
                    float gap = System.Numerics.Vector3.Distance(((EntityBase)se).Position, ((EntityBase)ce).Position);
                    Debug.Log(GdFormat.F("PCLAB da_net: client bodies %d, junk %d on the client, server-client gap %.2f m",
                        (long)cl.Session.PlayersByPeer.Count, (long)eid, (double)gap));
                    Assert.AreEqual(3, cl.Session.PlayersByPeer.Count, "host, client and BotA");
                    Assert.Less(gap, 2.5f, "the client sees the junk where the server has it");
                }
            }
            finally
            {
                DrivewayAvalancheMode.LabOverride = "";
            }
        }
    }
}
