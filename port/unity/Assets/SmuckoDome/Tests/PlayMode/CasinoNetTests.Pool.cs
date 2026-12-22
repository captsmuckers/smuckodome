using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using UnityEngine;
using UnityEngine.TestTools;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>Pool over the network (2026-12-22): two clients (one behind 120 ms) agree a stake by clicking their own slates, play, and
    /// every screen has the same balls after every shot; a third who comes down in the middle of a shot does too; nobody else can touch the
    /// game; a forfeit, a drop and a stop leave every chip accounted for.</summary>
    public partial class CasinoNetTests
    {
        sealed class Lounge : IDisposable
        {
            public SessionPeer Srv = null!;
            public GameSession Gs = null!;
            public LobbyMode Y = null!;
            public readonly Dictionary<string, SessionPeer> Peers = new Dictionary<string, SessionPeer>();
            public readonly List<SessionPeer> Kids = new List<SessionPeer>();
            public UdpFakeLagProxy? Proxy;
            public Casino C => Y.Casino!;
            public int Pid(string n) => PidOf(Srv, n);
            public Casino Of(string n) => AreaOf(Peers[n]).Casino!;
            public long Chips(string n) => C.WalletOf(Pid(n))!.Chips;
            public void Dispose()
            {
                foreach (var k in Kids)
                    k.Dispose();
                Proxy?.Dispose();
                Srv?.Dispose();
                Casino.LabChips = false;
                Store.Banned.Clear();
            }

            public IEnumerator Open(params string[] names)
            {
                Casino.LabChips = true;
                Store.Banned.Clear();
                Srv = SessionPeer.Server(Port, dedicated: false, modes: new ModeRegistry());
                Gs = Srv.Session;
                Gs.ServerLoadMode("lobby");
                yield return Srv.UntilTicks(() => Gs.Mode is LobbyMode, 10, "the yard");
                Y = (LobbyMode)Gs.Mode!;
                int relay = 0;
                foreach (var n in names)
                {
                    bool far = n.StartsWith("Far", StringComparison.Ordinal);
                    if (far)
                    {
                        Proxy = new UdpFakeLagProxy(FakeLagSpec.Parse("120,10,0", new GodotRng(340))!);
                        relay = Proxy.StartManual("127.0.0.1", Port);
                        Srv.PumpEachTick(Proxy);
                    }
                    Peers[n] = DeadlineLabTests.Join(Port, n, Kids, far ? relay : 0);
                }
                yield return Srv.UntilTicks(() =>
                {
                    foreach (var kv in Peers)
                        if (Pid(kv.Key) == 0 || !Gs.PlayersByPeer.ContainsKey(Pid(kv.Key)) || !(kv.Value.Session.Mode is LobbyMode))
                            return false;
                    return true;
                }, 30, "everybody in the yard");
            }

            public IEnumerator Down(string n, Vec3 at)
            {
                Y.Respawn(Gs.PlayersByPeer[Pid(n)], CasinoArea.DoorSpot());
                yield return Srv.WaitTicks(0.3);
                Y.Area.GoIn(Gs.PlayersByPeer[Pid(n)]);
                yield return Srv.UntilTicks(() => Y.Area.Loaded.ContainsKey(Pid(n)) && AreaOf(Peers[n]).Casino != null, 30, n + "'s casino");
                Of(n).Btn.LabDrive = true;
                Y.Respawn(Gs.PlayersByPeer[Pid(n)], L.At(at));
                yield return Srv.UntilTicks(() => Vec3.Distance(Peers[n].Session.PlayersByPeer[Pid(n)].Position, L.At(at)) < 0.5f, 5, n + " there");
                yield return Srv.WaitTicks(0.4);
            }

            /// <summary>Their eyes on it, and a click.</summary>
            public IEnumerator Click(string n, Vec3 world, string? hover)
            {
                var c = Of(n);
                var me = Peers[n].Session.PlayersByPeer[Pid(n)];
                var eye = me.Position + new Vec3(0, 0.75f, 0);
                C.Btn.LabResetRate(Pid(n));
                c.Btn.LocalTick(me, eye, world - eye, false, false, false);
                if (hover != null)
                    Assert.AreEqual(hover, c.Btn.Hover, n);
                c.Btn.LocalTick(me, eye, world - eye, true, false, false);
                c.Btn.LocalTick(me, eye, world - eye, false, false, false);
                yield return Srv.WaitTicks(0.6);
            }

            public IEnumerator Cap(string n, string tid, string bid) => Click(n, Of(n).Btn.PosOf(CasinoButtons.Key(tid, bid)), CasinoButtons.Key(tid, bid));
        }

        static readonly Vec3 WestOfPool = new Vec3(16.9f, 1f, 5.9f), EastOfPool = new Vec3(19.95f, 1f, 5.9f);
        static Vec3 PoolHalf(int i) => L.At(CasinoRoom.PoolAt + new Vec3(i == 0 ? -0.3f : 0.3f, 1.0f, -0.6f));

        /// <summary>Both at the table, the same stake agreed, the game on.</summary>
        static IEnumerator PoolGameOn(Lounge t, string a, string b, int ups)
        {
            yield return t.Down(a, WestOfPool);
            yield return t.Down(b, EastOfPool);
            yield return t.Click(a, PoolHalf(0), "@pool|a1");
            yield return t.Click(b, PoolHalf(1), "@pool|b1");
            yield return t.Srv.UntilTicks(() => t.Of(a).Pool.Mine == 0 && t.Of(b).Pool.Mine == 1 && t.Of(a).Pool.V.Pid[1] == t.Pid(b), 4, "both have a place");
            yield return t.Srv.WaitTicks(1.0);   // (they step up to their slates)
            for (int i = 0; i < ups; i++)
                yield return t.Cap(i % 2 == 0 ? a : b, "pool", (i % 2 == 0 ? "a1" : "b1") + ".up");
            yield return t.Srv.UntilTicks(() => t.Of(a).Pool.V.StakeI == ups && t.Of(b).Pool.V.StakeI == ups, 3, "the same stake on both slates");
            yield return t.Cap(a, "pool", "a1.go");
            yield return t.Srv.UntilTicks(() => t.Of(b).Pool.V.Ready[0], 3, "the other sees them ready");
            Assert.AreEqual(DuelStage.Setup, t.C.Pool.D.Stage);
            yield return t.Cap(b, "pool", "b1.go");
            yield return t.Srv.UntilTicks(() => t.Of(a).Pool.V.Stage == DuelStage.Play && t.Of(b).Pool.V.Stage == DuelStage.Play && t.Of(a).Pool.Seen && t.Of(b).Pool.Seen, 4, "the game on both");
        }

        static IEnumerator PoolStill(Lounge t, params string[] who)
        {
            yield return t.Srv.UntilTicks(() =>
            {
                var p = t.C.Pool;
                if (p.Rolling)
                    return false;
                foreach (var n in who)
                    if (t.Of(n).Pool.Playing || t.Of(n).Pool.CShot != p.Shot)
                        return false;
                return true;
            }, 40, "the balls still everywhere", 120f);
            foreach (var n in who)
            {
                Assert.AreEqual(t.C.Pool.Gm.Sim.Hash(), t.Of(n).Pool.C.Sim.Hash(), n + " has the same table");
                Assert.AreEqual(0, t.Of(n).Pool.Wrong, n + " came out the same by itself");
                Assert.AreEqual(t.C.Pool.Gm.Turn, t.Of(n).Pool.C.Turn);
            }
        }

        /// <summary>Whoever's turn it is shoots at a ball they may hit.</summary>
        static void PoolShoot(Lounge t, string a, string b, System.Random r)
        {
            string n = t.C.Pool.Gm.Turn == 0 ? a : b;
            var p = t.Of(n).Pool;
            Assert.IsTrue(p.MyShot, n + " to shoot");
            if (p.C.InHand)
                p.LabPlace(r.NextDouble() - 0.5, -0.6 + r.NextDouble() * 0.05);
            int ball = 0;
            for (int i = 1; i < 16; i++)
                if (p.C.Legal(p.C.Turn, i) && (ball == 0 || r.Next(4) == 0))
                    ball = i;
            p.LabShoot(p.C.Sim.X[ball] - p.C.Sim.X[0], p.C.Sim.Y[ball] - p.C.Sim.Y[0], 0.55 + 0.4 * r.NextDouble(), r.NextDouble() - 0.5, r.NextDouble() * 0.4 - 0.2);
        }

        [UnityTest]
        public IEnumerator PoolForChips()
        {
            using var t = new Lounge();
            yield return t.Open("Ann", "FarBob", "Cat");
            yield return PoolGameOn(t, "Ann", "FarBob", 3);
            t.C.Pool.LabSeed(9);
            long a = t.Chips("Ann"), b = t.Chips("FarBob");
            Assert.AreEqual(50, t.C.Escrow["pool"].Get(t.Pid("Ann"), 0) + t.C.Escrow["pool"].Get(t.Pid("FarBob"), 0));
            // nobody else can: the place, the table, a shot of theirs
            var r = new System.Random(4);
            for (int k = 0; k < 4 && t.C.Pool.D.Stage == DuelStage.Play; k++)
            {
                PoolShoot(t, "Ann", "FarBob", r);
                yield return t.Srv.UntilTicks(() => t.C.Pool.Rolling, 3, "struck");
                if (k == 1)
                {
                    // Cat comes down while the balls run
                    yield return t.Down("Cat", new Vec3(16.6f, 1f, 7.9f));
                    Assert.IsTrue(t.Of("Cat").Pool.Seen);
                    yield return PoolStill(t, "Ann", "FarBob", "Cat");
                    Assert.IsFalse(t.Of("Cat").Pool.ZoneUseful("a1"), "no glow for her: it's taken");
                    int shot = t.C.Pool.Shot, refused = t.C.Pool.Refused2;
                    t.Peers["Cat"].Net.ToServer(new DuelReq { Tid = "pool", Op = "s_shot", Args = new List<object?> { (long)shot, 0L, 0L, 0L, 1000000L, 80000L, 0L, 0L } }, Delivery.Reliable);
                    t.Peers["Cat"].Net.ToServer(new CbtnEnterReq { Tid = "pool", Place = "a1" }, Delivery.Reliable);
                    yield return t.Srv.WaitTicks(0.6);
                    Assert.AreEqual(shot, t.C.Pool.Shot);
                    Assert.IsFalse(t.C.Pool.Rolling);
                    Assert.AreEqual(refused + 1, t.C.Pool.Refused2);
                    Assert.AreEqual(-1, t.C.Pool.D.PlaceOf(t.Pid("Cat")));
                }
                else
                    yield return PoolStill(t, k > 1 ? new[] { "Ann", "FarBob", "Cat" } : new[] { "Ann", "FarBob" });
                if (k == 0)
                {
                    // whoever is to shoot passes out: their clock waits on every screen, and runs on when they come to
                    int up = (int)t.C.Pool.D.P[t.C.Pool.Gm.Turn].Pid;
                    t.C.Bar.Asleep[up] = 2.5;
                    yield return t.Srv.UntilTicks(() => t.Of("Ann").Pool.V.Waits && t.Of("FarBob").Pool.V.Waits, 1.5, "the clock waits");
                    double c0 = t.C.Pool.Gm.Clock, c1 = t.Of("FarBob").Pool.C.Clock;
                    yield return t.Srv.WaitTicks(1.0);
                    Assert.AreEqual(c0, t.C.Pool.Gm.Clock, 1e-6);
                    Assert.AreEqual(c1, t.Of("FarBob").Pool.C.Clock, 1e-6);
                    yield return t.Srv.UntilTicks(() => !t.Of("Ann").Pool.V.Waits && !t.Of("FarBob").Pool.V.Waits, 4, "awake");
                    t.C.Bar.Buzz[up] = 0;
                    yield return t.Srv.WaitTicks(0.5);
                    Assert.Less(t.C.Pool.Gm.Clock, c0 - 0.3);
                    Assert.Less(Math.Abs(t.C.Pool.Gm.Clock - t.Of("FarBob").Pool.C.Clock), 0.5);
                }
            }
            // the 8 down early: whoever shoots loses, the other has the pot
            if (t.C.Pool.D.Stage == DuelStage.Play)
            {
                var g = t.C.Pool.Gm;
                int loser = g.Turn;
                string n = loser == 0 ? "Ann" : "FarBob";
                foreach (var pool in new[] { t.C.Pool.Gm, t.Of("Ann").Pool.C, t.Of("FarBob").Pool.C, t.Of("Cat").Pool.C })
                {
                    for (int i = 1; i < 16; i++)
                        pool.Sim.On[i] = i == 8 || i == 1 || i == 9;
                    pool.Sim.Put(1, -0.3, -0.8);
                    pool.Sim.Put(9, 0.3, -0.8);
                    pool.Sim.Put(8, 0.35, 0.9);
                    pool.Sim.Put(0, 0.35 - 0.227 * 0.9, 0.9 - 0.237 * 0.9);
                    pool.InHand = false;
                    pool.Break = false;
                }
                yield return t.Srv.WaitTicks(0.3);
                var q = PoolTableShape.Pockets[5];
                t.Of(n).Pool.LabShoot(q.X - 0.35, q.Y - 0.9, 0.5);
                yield return t.Srv.UntilTicks(() => t.C.Pool.D.Stage == DuelStage.Over, 25, "decided", 90f);
                Assert.AreEqual(1 - loser, t.C.Pool.D.Winner);
                Assert.IsTrue(t.C.Pool.Last!.EightLost);
                Assert.AreEqual(loser == 0 ? (a, b + 50) : (a + 50, b), (t.Chips("Ann"), t.Chips("FarBob")));
                Assert.AreEqual(0, t.C.Pool.D.Riding);
                yield return t.Srv.UntilTicks(() => t.Of("Cat").Pool.V.Stage == DuelStage.Over && t.Of("Cat").Pool.V.Winner == 1 - loser, 3, "everybody sees who won");
                yield return t.Srv.UntilTicks(() => t.C.Pool.D.Stage == DuelStage.Setup, 10, "the slates again");
            }
        }

        [UnityTest]
        public IEnumerator PoolLeaving()
        {
            using var t = new Lounge();
            yield return t.Open("Ann", "Bob");
            yield return PoolGameOn(t, "Ann", "Bob", 2);
            long all = t.Chips("Ann") + t.Chips("Bob") + 20;
            // Ann walks off, and thinks better of it
            t.Of("Ann").LeaveMachine();
            yield return t.Srv.UntilTicks(() => t.Of("Bob").Pool.V.Away[0], 3, "Bob sees her go");
            Assert.IsFalse(t.Gs.PlayersByPeer[t.Pid("Ann")].Freeze);
            Assert.AreEqual(DuelStage.Play, t.C.Pool.D.Stage);
            yield return t.Srv.WaitTicks(1.0);
            yield return t.Click("Ann", PoolHalf(0), null);
            yield return t.Srv.UntilTicks(() => !t.Of("Bob").Pool.V.Away[0] && t.Of("Ann").Pool.AtIt, 3, "and come back");
            // Bob's connection drops; his stake waits, then it's hers
            int bob = t.Pid("Bob");
            var wb = t.C.WalletOf(bob)!;
            t.Kids.Remove(t.Peers["Bob"]);
            t.Peers["Bob"].Dispose();
            yield return t.Srv.UntilTicks(() => t.C.PlayerOf(bob) == null, 20, "Bob's gone", 60f);
            yield return t.Srv.WaitTicks(2.0);
            Assert.AreEqual(DuelStage.Play, t.C.Pool.D.Stage);
            Assert.AreEqual(20, t.C.HeldAll());
            long was = t.Chips("Ann");
            yield return t.Srv.UntilTicks(() => t.C.Pool.D.Stage == DuelStage.Over, DuelRules.Grace + 3, "forfeited", 90f);
            Assert.AreEqual(was + 20, t.Chips("Ann"));
            Assert.AreEqual(0, t.C.HeldAll());
            Assert.IsTrue(t.C.Pool.D.Forfeit);
            Assert.AreEqual(all, t.Chips("Ann") + wb.Chips);
        }

        [UnityTest]
        public IEnumerator PoolServerStops()
        {
            using var t = new Lounge();
            yield return t.Open("Ann", "Bob");
            yield return PoolGameOn(t, "Ann", "Bob", 4);
            long a = t.Chips("Ann"), b = t.Chips("Bob");
            var wa = t.C.WalletOf(t.Pid("Ann"))!;
            var wb = t.C.WalletOf(t.Pid("Bob"))!;
            t.C.Teardown();
            Assert.AreEqual((a + 50, b + 50), (wa.Chips, wb.Chips));
        }

        /// <summary>Darts for two over the network, one behind 120 ms: the slates, every dart on every screen where the server put it, the scores,
        /// somebody coming down in the middle, the pot.</summary>
        [UnityTest]
        public IEnumerator DartsForChips()
        {
            using var t = new Lounge();
            yield return t.Open("Ann", "FarBob", "Cat");
            float z = CasinoRoom.DartsAt.Z;
            yield return t.Down("Ann", new Vec3(23.8f, 1f, z - 0.5f));
            yield return t.Down("FarBob", new Vec3(23.8f, 1f, z + 0.5f));
            yield return t.Click("Ann", L.At(new Vec3(CasinoRoom.LoungeX1 - 0.15f, 1.75f, z - 0.15f)), "@darts|a1");
            yield return t.Click("FarBob", L.At(new Vec3(CasinoRoom.LoungeX1 - 0.15f, 1.75f, z + 0.2f)), "@darts|b1");
            yield return t.Srv.UntilTicks(() => t.Of("Ann").Darts.Mine == 0 && t.Of("FarBob").Darts.Mine == 1, 4, "both have a place");
            yield return t.Srv.WaitTicks(1.0);
            yield return t.Cap("Ann", "darts", "a1.up");
            yield return t.Cap("Ann", "darts", "a1.up");
            yield return t.Cap("FarBob", "darts", "b1.go");
            yield return t.Cap("Ann", "darts", "a1.go");
            yield return t.Srv.UntilTicks(() => t.Of("Ann").Darts.V.Stage == DuelStage.Play && t.Of("FarBob").Darts.V.Stage == DuelStage.Play, 4, "on");
            long a = t.Chips("Ann"), b = t.Chips("FarBob");
            Assert.AreEqual(20, t.C.HeldAll());
            var g = t.C.Darts;
            g.LabSeed(8);
            for (int k = 0; k < 8; k++)
            {
                yield return t.Srv.UntilTicks(() => !g.Gm.Over || g.D.Stage != DuelStage.Play, 6, "the darts pulled");
                string n = g.Gm.Turn == 0 ? "Ann" : "FarBob";
                yield return t.Srv.UntilTicks(() => t.Of(n).Darts.MyThrow, 12, n + "'s dart " + k);
                yield return t.Srv.WaitTicks(0.9);
                Assert.IsFalse(t.Of(n == "Ann" ? "FarBob" : "Ann").Darts.MyThrow, "one at a time");
                int was = g.ThrownN;
                var (x, y) = DartBoard.Bed(20, 1);
                t.Of(n).Darts.LabThrow(x, y);
                yield return t.Srv.UntilTicks(() => g.ThrownN == was + 1, 3, "thrown");
                Assert.Less(Math.Abs(g.LastDart.X - x) + Math.Abs(g.LastDart.Y - y), 0.16, "about where it was aimed");
                yield return t.Srv.UntilTicks(() => t.Of("Ann").Darts.C.Left[g.Gm.Turn] == g.Gm.Left[g.Gm.Turn] && t.Of("FarBob").Darts.C.Left[g.Gm.Turn] == g.Gm.Left[g.Gm.Turn], 3, "the same score on both");
                if (k == 4)
                {
                    yield return t.Down("Cat", new Vec3(22.4f, 1f, z + 1.6f));
                    Assert.AreEqual(g.Gm.Left[0], t.Of("Cat").Darts.C.Left[0]);
                    Assert.AreEqual(g.Gm.Left[1], t.Of("Cat").Darts.C.Left[1]);
                    int refused = g.Refused2;
                    t.Peers["Cat"].Net.ToServer(new DuelReq { Tid = "darts", Op = "s_throw", Args = new List<object?> { (long)g.No, 0.0, 0.0, 0.0, 0.7, -1.0, -1.0 } }, Delivery.Reliable);
                    yield return t.Srv.WaitTicks(0.4);
                    Assert.AreEqual(refused + 1, g.Refused2, "not her game");
                }
            }
            // down to what the next one can take out
            int w = g.Gm.Turn;
            string wn = w == 0 ? "Ann" : "FarBob";
            for (int k = 0; k < 60 && g.D.Stage == DuelStage.Play; k++)
            {
                yield return t.Srv.UntilTicks(() => !g.Gm.Over || g.D.Stage != DuelStage.Play, 6, "the darts pulled");
                string n = g.Gm.Turn == 0 ? "Ann" : "FarBob";
                yield return t.Srv.UntilTicks(() => t.Of(n).Darts.MyThrow || g.D.Stage != DuelStage.Play, 12, "next");
                if (g.D.Stage != DuelStage.Play)
                    break;
                if (n == wn && g.Gm.Dart == 0)
                    g.Gm.Left[w] = g.Gm.TurnFrom = 20;
                yield return t.Srv.WaitTicks(0.6);
                var (x, y) = n == wn ? DartBoard.Bed(Math.Min(20, g.Gm.Left[w]), 1) : (0.0, 0.3);
                t.Of(n).Darts.LabThrow(x, y);
                yield return t.Srv.WaitTicks(0.4);
            }
            yield return t.Srv.UntilTicks(() => g.D.Stage != DuelStage.Play, 5, "decided");
            Assert.AreEqual(w, g.D.Winner);
            Assert.AreEqual(w == 0 ? (a + 20, b) : (a, b + 20), (t.Chips("Ann"), t.Chips("FarBob")));
            Assert.AreEqual(0, t.C.HeldAll());
        }
    }
}
