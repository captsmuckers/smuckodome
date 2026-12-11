using System;
using System.Collections;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Modes.YardSale;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>Wave 2: the Yard Sale labs (games/yard_sale/game.gd:1081-1310) on RoundModeBase + Core YardRules, as a host
    /// (pid 1) ticked by hand, and a real client watching the sale. Godot 4180e4f7 baselines (headless, --fixed-fps 60):
    /// ys_bank banked 90 = TV worth, speed 4.9 empty / 2.48 with the TV (ratio 0.51); ys_steal guard held, 20 raided and
    /// stolen, snatched 1; ys_check 15 blankets, late spot gap 3.5, Barb skips the flamingo, the leaver's blanket goes;
    /// ys_overtime 1 overtime, 2.8 s, one winner; ys_match 8 players, 2 rounds, $570 banked, 7 Barb buys, 10 halved, 2 rains;
    /// ys_big 16 players, 3 rounds, $1900 banked. (The labs share LabPort +19: they run one after another.)</summary>
    public class YardSaleLabTests
    {
        static IEnumerator Run(string lab, double maxSecs, Action<YardSaleMode> check)
        {
            YardSaleMode.LabOverride = lab;
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("yard_sale");
                var m = (YardSaleMode)srv.Session.Mode!;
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
                YardSaleMode.LabOverride = "";
            }
        }

        [UnityTest] public IEnumerator YsBank() => Run("ys_bank", 40, m => Assert.AreEqual(90L, m.LabM["banked"]));
        [UnityTest] public IEnumerator YsSteal() => Run("ys_steal", 40, m => Assert.AreEqual(true, m.LabM["snatched"]));
        [UnityTest] public IEnumerator YsCheck() => Run("ys_check", 20, m => Assert.AreEqual(15L, m.LabM["blankets"]));
        [UnityTest] public IEnumerator YsOvertime() => Run("ys_overtime", 60, m => Assert.AreEqual(1L, m.LabM["winners"]));
        [UnityTest] public IEnumerator YsMatch() => Run("ys_match", 400, m => Assert.AreEqual(8L, m.LabM["players"]));
        [UnityTest] public IEnumerator YsBig() => Run("ys_big", 600, m => Assert.AreEqual(16L, m.LabM["players"]));

        /// <summary>Server + a real client (FishNet, real time): the client loads the yard, gets a blanket and the price
        /// tags (the items' values reach it with the spawn), and an item it sees sits where the server has it.</summary>
        [UnityTest]
        public IEnumerator YsNet()
        {
            using var srv = SessionPeer.Server(LabPort.At(0), dedicated: false, modes: new ModeRegistry());
            var node = SmuckoDome.Net.NetNode.Client("cl_Ys", allowMultiple: true);
            SessionPeer.RegisterAll(node.Facade);
            var r = new Roster(node.Facade) { LocalName = "Ys" };
            r.StartClient();
            node.Facade.Ready += r.SendRegister;
            using var cl = new SessionPeer(node, r, new ModeRegistry());
            cl.Node.StartClient("127.0.0.1", LabPort.At(0));
            yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 2, 10, "the client registered");
            srv.Session.RequestMode("yard_sale");
            yield return NetHandshakeTests.Until(() => cl.Session.ModeId == "yard_sale", 10, "the client loads the yard");
            var m = (YardSaleMode)srv.Session.Mode!;
            yield return NetHandshakeTests.Until(() => m.S.Items.Count > 0 && m.S.Blankets.Count == 2, 10, "the tables are stocked, two blankets");
            var it = m.S.Items[0];
            yield return NetHandshakeTests.Until(() => cl.Session.Entities.ContainsKey(it.Eid), 5, "the client has the item");
            yield return new WaitForSeconds(0.3f);
            var ce = (PropBody)cl.Session.Entities[it.Eid];
            var se = (PropBody)srv.Session.Entities[it.Eid];
            float gap = System.Numerics.Vector3.Distance(se.Position, ce.Position);
            int clientBlankets = 0;
            foreach (var kv in m.S.BlanketOf)
                if (cl.Session.Entities.ContainsKey(kv.Value)) clientBlankets++;
            Debug.Log(GdFormat.F("PCLAB ys_net: %d items, client sees %s at $%d (server $%d), gap %.2f m, blankets on the client %d",
                (long)m.S.Items.Count, ce.PName, ce.Value, it.Value, (double)gap, (long)clientBlankets));
            Assert.AreEqual(it.Value, ce.Value, "the price tag reaches the client");
            Assert.AreEqual(2, clientBlankets, "both blankets on the client");
            Assert.Less(gap, 0.5f, "the item sits where the server has it");
        }
    }
}
