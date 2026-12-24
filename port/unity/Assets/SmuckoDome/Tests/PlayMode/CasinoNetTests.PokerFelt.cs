using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Space;
using UnityEngine;
using UnityEngine.TestTools;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    public partial class CasinoNetTests
    {
        /// <summary>P4-CAS-37 view (poker.gd:172-183, 1256-1306, 1405-1411, 1568-1575) through real clients: Gambler buys in
        /// at place 0 and Yardie at place 2. On Gambler's client the hole cards lie where hole_xf puts them (his own face
        /// up, Yardie's face down), the turn ring is at the actor's place, RAISE reads plain RAISE over the blinds. After
        /// the flop the board lies turned to each viewer's own place (Gambler's toward 0, Yardie's toward 2) and RAISE reads
        /// BET BUTTON before anyone bets; Watcher, who builds the casino mid-hand, gets every card laid out at once, all
        /// hole cards face down and the board toward the open floor; when Yardie folds his cards leave every felt.</summary>
        /// <summary>poker.gd:1192-1195 face_of, by hand: a poker card (rank * 4 + suit, the deuce 0) to the atlas (cards.gd: suit
        /// * 13 + A, 2..K).</summary>
        [Test]
        public void PokerFaceOf()
        {
            Assert.AreEqual(-1, HoldemTable.FaceOf(-1), "face down");
            Assert.AreEqual(3 * 13 + 1, HoldemTable.FaceOf(0), "the 2 of suit 0 -> the atlas' last row, \"2\"");
            Assert.AreEqual(2 * 13 + 2, HoldemTable.FaceOf(5), "the 3 of suit 1");
            Assert.AreEqual(0, HoldemTable.FaceOf(51), "the ace of suit 3 -> the atlas' first cell");
            Assert.AreEqual("A", Card.Ranks[HoldemTable.FaceOf(48) % 13], "rank 12 is the ace");
            Assert.AreEqual("K", Card.Ranks[HoldemTable.FaceOf(44) % 13]);
            Assert.AreEqual(1013, HoldemTable.DealOrder("b13", 0) - 0, "the board after every hole card");
            Assert.AreEqual(0 * 10 + 0, HoldemTable.DealOrder("h3_0", 2), "round 0 starts at the dealer's left");
            Assert.AreEqual(1 * 10 + 5, HoldemTable.DealOrder("h2_1", 2), "the dealer is dealt last in a round");
        }

        [UnityTest]
        public IEnumerator PokerFelt()
        {
            Casino.LabChips = true;
            Store.Banned.Clear();
            Store.Keys.Clear();
            var kids = new List<SessionPeer>();
            var m = new Dictionary<string, object?>();
            try
            {
                using var srv = SessionPeer.Server(Port, dedicated: false, modes: new ModeRegistry());
                var gs = srv.Session;
                gs.ServerLoadMode("lobby");
                yield return srv.UntilTicks(() => gs.Mode is LobbyMode, 10, "the yard");
                var y = (LobbyMode)gs.Mode!;
                var A = y.Area;
                var gc = DeadlineLabTests.Join(Port, "Gambler", kids);
                var yc = DeadlineLabTests.Join(Port, "Yardie", kids);
                var wc = DeadlineLabTests.Join(Port, "Watcher", kids);
                int gid = 0, yid = 0, wid = 0;
                yield return srv.UntilTicks(() =>
                {
                    gid = PidOf(srv, "Gambler");
                    yid = PidOf(srv, "Yardie");
                    wid = PidOf(srv, "Watcher");
                    return gid != 0 && yid != 0 && wid != 0 && gs.PlayersByPeer.ContainsKey(gid) && gs.PlayersByPeer.ContainsKey(yid) && gs.PlayersByPeer.ContainsKey(wid)
                        && gc.Session.Mode is LobbyMode && yc.Session.Mode is LobbyMode && wc.Session.Mode is LobbyMode;
                }, 30, "three clients in the yard");
                foreach (var pid in new[] { gid, yid })
                {
                    var b = gs.PlayersByPeer[pid];
                    y.Respawn(b, CasinoArea.DoorSpot());
                    yield return srv.WaitTicks(0.3);
                    A.GoIn(b);
                }
                yield return srv.UntilTicks(() => A.Loaded.ContainsKey(gid) && A.Loaded.ContainsKey(yid) && AreaOf(gc).Casino != null && AreaOf(yc).Casino != null, 15, "both casinos");
                var c = y.Casino!;
                var P = c.Poker;
                var T = P.T;
                foreach (var (pid, i) in new[] { (gid, 0), (yid, 2) })
                {
                    c.WalletOf(pid)!.Chips = 2000;
                    y.Respawn(gs.PlayersByPeer[pid], HoldemTable.SeatPos(i) + Vec3.UnitY);
                }
                yield return srv.WaitTicks(0.5);
                string Pp(int pid, string bid)
                {
                    c.Btn.LabResetRate(pid);
                    return c.Btn.Use(pid, "poker", bid);
                }
                m["buy"] = Pp(gid, "s0.kC") + Pp(gid, "s0.k5") + Pp(gid, "s0.k0") + Pp(gid, "s0.k0") + Pp(gid, "s0.buyin")
                    + Pp(yid, "s2.kC") + Pp(yid, "s2.k5") + Pp(yid, "s2.k0") + Pp(yid, "s2.k0") + Pp(yid, "s2.buyin");
                var gp = AreaOf(gc).Casino!.Poker;
                var yp = AreaOf(yc).Casino!.Poker;
                yield return srv.UntilTicks(() => T.Stage == "bet" && T.Board.Count == 0 && gp.Cs.Get("ph", "") as string == "bet" && gp.Cards.Count == 4, 15, "the deal on Gambler's felt");
                yield return srv.WaitTicks(1.5);   // (4 cards 0.12 s apart, 0.32 s each)
                // the hole cards: where hole_xf puts them, scaled 0.9, mine face up, Yardie's face down
                double err = 0;
                bool busy = false;
                foreach (var kv in gp.Cards)
                {
                    int place = kv.Key[1] - '0', k = kv.Key[3] - '0';
                    var want = HoldemTable.HolePose(place, k);
                    err = Math.Max(err, (kv.Value.transform.position - want.position).magnitude + Quaternion.Angle(kv.Value.transform.rotation, want.rotation) / 1000f);
                    busy |= kv.Value.Busy || kv.Value.Hidden;
                }
                m["hole_pose_err"] = Math.Round(err, 4);
                Assert.Less(err, 0.002, "hole cards at hole_xf");
                Assert.IsFalse(busy, "landed");
                CollectionAssert.AreEquivalent(new[] { "h0_0", "h0_1", "h2_0", "h2_1" }, gp.Cards.Keys);
                Assert.AreEqual(HoldemTable.FaceOf(T.Hs[0].Cards[0]), gp.Cards["h0_0"].Face, "my first hole card face up");
                Assert.AreEqual(HoldemTable.FaceOf(T.Hs[0].Cards[1]), gp.Cards["h0_1"].Face);
                Assert.GreaterOrEqual(gp.Cards["h0_0"].Face, 0);
                Assert.AreEqual(-1, gp.Cards["h2_0"].Face, "Yardie's face down on my felt");
                Assert.AreEqual(-1, yp.Cards["h0_0"].Face, "and mine on his");
                Assert.AreEqual(HoldemTable.FaceOf(T.Hs[2].Cards[0]), yp.Cards["h2_0"].Face, "his own face up on his");
                Assert.AreEqual(0.9f, gp.Cards["h0_0"].transform.localScale.x, 1e-4f, "HOLE_SC");
                // poker.gd hole_xf, independently: the two cards 0.13 apart round rim(i, -0.3), tops toward the middle
                {
                    var a = gp.Cards["h0_0"].transform.position.ToGd();
                    var b = gp.Cards["h0_1"].transform.position.ToGd();
                    var spot = SmuckoDome.Core.Casino.CasinoLayout.At(HoldemTable.PkAt + HoldemTable.Rim(0, -0.3f));
                    var mid2 = (a + b) * 0.5f;
                    m["hole_geometry"] = Math.Abs(Vec3.Distance(new Vec3(a.X, 0, a.Z), new Vec3(b.X, 0, b.Z)) - 0.13) < 0.001
                        && Vec3.Distance(new Vec3(mid2.X, 0, mid2.Z), new Vec3(spot.X, 0, spot.Z)) < 0.001
                        && Vec3.Dot(Vec3.Normalize(gp.Cards["h0_0"].transform.forward.ToGd()), -HoldemTable.OutOf(0)) > 0.999f;
                    Assert.AreEqual(true, m["hole_geometry"]);
                }
                // the turn ring at the actor's place; over the blinds RAISE reads plain RAISE
                yield return srv.WaitTicks(0.3);
                Assert.AreEqual(T.Actor, gp.RingAt, "the ring at the actor's place");
                Assert.AreEqual("", gp.ButtonLabel("s" + T.Actor + ".raise"), "the blinds are bets");
                // call / check round to the flop
                int ActorPid() => T.Actor == 0 ? gid : yid;
                for (int n = 0; n < 6 && T.Board.Count == 0; n++)
                {
                    string r = Pp(ActorPid(), "s" + T.Actor + ".call");
                    if (r != "")
                        Pp(ActorPid(), "s" + T.Actor + ".check");
                    yield return srv.WaitTicks(0.4);
                }
                yield return srv.UntilTicks(() => T.Board.Count == 3 && gp.Cards.ContainsKey("b2") && yp.Cards.ContainsKey("b2") && T.Stage == "bet", 10, "the flop on both felts");
                yield return srv.WaitTicks(1.2);
                double berr = 0;
                for (int k = 0; k < 3; k++)
                {
                    var wg = HoldemTable.BoardPose(k, 0);
                    var wy = HoldemTable.BoardPose(k, 2);
                    berr = Math.Max(berr, (gp.Cards["b" + k].transform.position - wg.position).magnitude + Quaternion.Angle(gp.Cards["b" + k].transform.rotation, wg.rotation) / 1000f);
                    berr = Math.Max(berr, (yp.Cards["b" + k].transform.position - wy.position).magnitude + Quaternion.Angle(yp.Cards["b" + k].transform.rotation, wy.rotation) / 1000f);
                    Assert.AreEqual(HoldemTable.FaceOf(T.Board[k]), gp.Cards["b" + k].Face, "the board face up");
                }
                m["board_pose_err"] = Math.Round(berr, 4);
                Assert.Less(berr, 0.002, "each viewer's board turned to their own place");
                Assert.Greater(Quaternion.Angle(gp.Cards["b0"].transform.rotation, yp.Cards["b0"].transform.rotation), 30f, "so the two felts differ");
                Assert.AreEqual(0.80f, gp.Cards["b0"].transform.localScale.x, 1e-4f, "BOARD_SC (0.92 in Godot; smaller since 2026-12-23: the shared cards nearly touched the hands)");
                yield return srv.WaitTicks(0.3);
                Assert.AreEqual("BET BUTTON", gp.ButtonLabel("s" + T.Actor + ".raise"), "nobody bet this street: RAISE reads BET");
                Assert.AreEqual("", gp.ButtonLabel("s" + T.Actor + ".call"));
                // Watcher builds the casino mid-hand: everything laid out at once, every hole card face down, the board east
                var wb = gs.PlayersByPeer[wid];
                y.Respawn(wb, CasinoArea.DoorSpot());
                yield return srv.WaitTicks(0.3);
                A.GoIn(wb);
                yield return srv.UntilTicks(() => A.Loaded.ContainsKey(wid) && AreaOf(wc).Casino?.Poker.Cards.Count == 7, 15, "Watcher's felt mid-hand");
                var wp = AreaOf(wc).Casino!.Poker;
                bool laid = true, down = true;
                foreach (var kv in wp.Cards)
                {
                    laid &= !kv.Value.Busy && !kv.Value.Hidden;
                    if (kv.Key[0] == 'h')
                        down &= kv.Value.Face == -1;
                }
                m["joiner_laid_out"] = laid;
                Assert.IsTrue(laid, "laid out at once");
                Assert.IsTrue(down, "a watcher sees no hole cards");
                Assert.Less((wp.Cards["b1"].transform.position - HoldemTable.BoardPose(1, -1).position).magnitude, 0.002f, "the board toward the open floor");
                // Yardie folds: his cards leave every felt (swept to the middle)
                int fp = T.Actor;
                string mine = "h" + fp + "_0";
                var folded = gp.Cards[mine];
                Pp(fp == 0 ? gid : yid, "s" + fp + ".fold");
                yield return srv.UntilTicks(() => !gp.Cards.ContainsKey(mine) && !wp.Cards.ContainsKey(mine), 5, "the folded cards gone from the felts");
                var middle = SmuckoDome.Core.Casino.CasinoLayout.At(HoldemTable.PkAt) + new Vec3(0, HoldemTable.Top + 0.01f, 0);
                Assert.Less(Vec3.Distance(folded.To.position.ToGd(), middle), 0.01f, "the folded card is swept to the middle (poker.gd:1262-1269)");
                var parts = new List<string>();
                foreach (var kv in m)
                    parts.Add(kv.Key + "=" + kv.Value);
                Debug.Log("PCLAB poker_felt " + string.Join(" ", parts));
            }
            finally
            {
                Casino.LabChips = false;
                Store.Banned.Clear();
            }
        }
    }
}
