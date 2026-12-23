using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Game;
using SmuckoDome.Modes.DrivewayAvalanche;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>JUNKYARD HILL (Driveway Avalanche till 2026-12-23): its things by their new names, nothing of the driveway left in what's read.</summary>
    public class JunkyardHillTests
    {
        [TestCase("STRIKE! Mick bowled over 3 climbers with one BIN", "STRIKE! Mick bowled over 3 climbers with one OIL DRUM")]
        [TestCase("STRIKE! Mick bowled over 2 climbers with one BEACH BALL", "STRIKE! Mick bowled over 2 climbers with one BUOY")]
        [TestCase("STRIKE! BIN bowled over 2 climbers with one GRILL", "STRIKE! BIN bowled over 2 climbers with one ENGINE BLOCK")]
        [TestCase("STRIKE! Mick bowled over 2 climbers with one TYRE", "STRIKE! Mick bowled over 2 climbers with one TYRE")]
        [TestCase("TAG! Dolly got BIN at the top!", "TAG! Dolly got BIN at the top!")]
        [TestCase("Mick SHOVED BIN back down!", "Mick SHOVED BIN back down!")]
        public void CallsUseTheNewNames(string rules, string shown) => Assert.AreEqual(shown, JunkLooks.Say(rules));

        [Test]
        public void NothingSuburbanIsLeft()
        {
            var m = DrivewayAvalancheMode.MetaTable;
            Assert.AreEqual("driveway_avalanche", m.Id, "(the id stays: votes, settings and saves know it)");
            Assert.AreEqual("JUNKYARD HILL", m.Name);
            var all = new List<string>(m.Card.How) { m.Card.Goal, m.Card.Tip };
            foreach (var t in all)
                foreach (var w in new[] { "driveway", "beach", "grill", "garage", "hedge", "fence", " bin" })
                    StringAssert.DoesNotContain(w, t.ToLowerInvariant());
        }

        /// <summary>A host and two real clients: whoever stands at the top knows what they have picked, and nobody else is told.</summary>
        [UnityTest]
        public IEnumerator OnlyTheItIsToldThePick()
        {
            using var srv = SessionPeer.Server(LabPort.At(12), dedicated: false, modes: new ModeRegistry());
            var peers = new List<SessionPeer>();
            try
            {
                foreach (var name in new[] { "Ann", "Bo" })
                {
                    var node = SmuckoDome.Net.NetNode.Client("cl_" + name, allowMultiple: true);
                    SessionPeer.RegisterAll(node.Facade);
                    var r = new Roster(node.Facade) { LocalName = name };
                    r.StartClient();
                    node.Facade.Ready += r.SendRegister;
                    var cl = new SessionPeer(node, r, new ModeRegistry());
                    peers.Add(cl);
                    cl.Node.StartClient("127.0.0.1", LabPort.At(12));
                }
                yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 3, 10, "both registered");
                srv.Session.RequestMode("driveway_avalanche");
                yield return NetHandshakeTests.Until(() => peers.TrueForAll(p => p.Session.ModeId == "driveway_avalanche"), 10, "both have the hill");
                var m = (DrivewayAvalancheMode)srv.Session.Mode!;
                yield return NetHandshakeTests.Until(() => m.ItIds().Count == 1, 10, "somebody is IT");
                int it = m.ItIds()[0];
                DrivewayAvalancheMode Of(SessionPeer p) => (DrivewayAvalancheMode)p.Session.Mode!;
                int Pick(int pid) => pid == 1 ? m.PickSel : Of(peers.Find(p => p.Session.Net.MyId == pid)!).PickSel;
                yield return NetHandshakeTests.Until(() => Pick(it) == 0, 5, "the IT is told");
                m.S.St[it].Sel = 2;   // (they pick the buoy)
                m.S.St[it].Cd["ball"] = 30.0;
                yield return NetHandshakeTests.Until(() => Pick(it) == 2, 5, "and told again");
                var screen = it == 1 ? m : Of(peers.Find(p => p.Session.Net.MyId == it)!);
                Assert.AreEqual(0, screen.PickReady & (1 << 2), "not ready yet");
                Assert.AreNotEqual(0, screen.PickReady & 1, "the drum is");
                foreach (int pid in new List<int>(srv.Session.PlayersByPeer.Keys()))
                    if (pid != it)
                        Assert.AreEqual(-1, Pick(pid), "player " + pid + " isn't told");
            }
            finally
            {
                foreach (var p in peers)
                    p.Dispose();
            }
        }
    }
}
