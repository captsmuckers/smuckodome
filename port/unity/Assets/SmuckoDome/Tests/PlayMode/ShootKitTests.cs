using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Feel;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game;
using SmuckoDome.Game.Feel;
using UnityEngine;
using UnityEngine.TestTools;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// S-SHOOT (cards P4-S-SHOOT-01/02): the shared shooter kit in SmuckoDome.Game.Feel. Geometry (capsule / head /
    /// big head, ray vs cylinder), the lag-rewind history and its limits, local shot cuts on a refusal (local_shot.gd),
    /// the recoil kick and its recovery (recoil.gd), the hit marker's predict / confirm / give-up rules (hitmarker.gd),
    /// the predicted gun timers (staged reload, cooldown, rounds in flight), and the round trip measured over a real
    /// FishNet pair behind a 60 ms fake-lag relay. LabPort +11.
    /// </summary>
    public class ShootKitTests
    {
        sealed class FakeRig : ICameraRig
        {
            public float Yaw { get; set; }
            public float PitchDeg { get; set; }
            public float Distance { get; set; } = 3f;
            public Vec3 Aim() => new Vec3(0, 0, -1);
            public Vec3 CamPosition => Vec3.Zero;
        }

        [Test]
        public void CapsuleAndRays()
        {
            var body = new Vec3(0, 1, -5);
            var up = new Vec3(0, 1, 0);
            var chest = ShotGeom.CapsuleHit(new Vec3(0, 1, 0), new Vec3(0, 1, -10), body, up, false);
            Assert.IsNotNull(chest, "a shot through the chest hits");
            Assert.IsFalse(chest!.Value.Head, "the chest is not the head");
            Assert.AreEqual(5.0 - 0.42, chest.Value.T * 10.0, 0.02, "entry at the capsule's front");
            var head = ShotGeom.CapsuleHit(new Vec3(0, 1.75f, 0), new Vec3(0, 1.75f, -10), body, up, false);
            Assert.IsTrue(head != null && head.Value.Head, "a shot at head height is a headshot");
            Assert.IsNull(ShotGeom.CapsuleHit(new Vec3(1, 1, 0), new Vec3(1, 1, -10), body, up, false), "a shot a metre wide misses");
            Assert.IsNull(ShotGeom.CapsuleHit(new Vec3(0, 1.75f, 0), new Vec3(0, 1.75f, -10), body, up, true), "crouched: over the head");
            var big = ShotGeom.CapsuleHit(new Vec3(0.5f, 2.1f, 0), new Vec3(0.5f, 2.1f, -10), body, up, false, bigHead: true);
            Assert.IsTrue(big != null && big.Value.Head, "BIG HEAD: the extra sphere counts as a head");
            double tc = ShotGeom.RayCyl(new Vec3(0, 1, 0), new Vec3(0, 0, -1), new Vec2(0, -5), 0.5, 0, 1.8);
            Assert.AreEqual(4.5, tc, 1e-4, "ray vs upright cylinder");
            Assert.AreEqual(-1.0, ShotGeom.RayCyl(new Vec3(0, 2.5f, 0), new Vec3(0, 0, -1), new Vec2(0, -5), 0.5, 0, 1.8), "over its top");
            Assert.AreEqual(4.7, ShotGeom.RaySphere(new Vec3(0, 0, 0), new Vec3(0, 0, -1), new Vec3(0, 0, -5), 0.3), 1e-4);
            // the seeded wobble: the same seed draws the same ray (client and server agree)
            var a = new Vec3(0, 0, -1);
            var w1 = ShotGeom.Wobble(a, 0.05, WeaponFeel.ShotRng(3, 7, 0));
            var w2 = ShotGeom.Wobble(a, 0.05, WeaponFeel.ShotRng(3, 7, 0));
            Assert.AreEqual(w1, w2, "same shot seed, same ray");
            Assert.Less(Math.Acos(Math.Clamp(w1.Z * -1.0, -1, 1)), 0.0501 * 1.5, "inside the cone");
        }

        [Test]
        public void RewindHistory()
        {
            var lr = new LagRewind();
            for (int i = 0; i <= 40; i++)
                lr.Record(7, i / 60.0, new Vec3(i * 0.1f, 1, 0), new Vec3(0, 1, 0), false);
            Assert.AreEqual(30, lr.Samples(7), "HIST_LEN samples kept");
            var p = lr.At(7, 35.5 / 60.0)!;
            Assert.AreEqual(3.55, p.Pos.X, 1e-3, "between two ticks: interpolated");
            Assert.AreEqual(4.0, lr.At(7, 5.0)!.Pos.X, 1e-4, "newer than the ring: the newest");
            Assert.AreEqual(1.1, lr.At(7, 0.0)!.Pos.X, 1e-4, "older: the oldest kept");
            Assert.IsNull(lr.At(8, 0.0), "no history");
            Assert.AreEqual(0.0, LagRewind.RewindFor(0), "no round trip: no rewind");
            Assert.AreEqual(0.11, LagRewind.RewindFor(60), 1e-9, "60 ms + the 50 ms smoothing");
            Assert.AreEqual(0.25, LagRewind.RewindFor(900), 1e-9, "capped");
            Assert.AreEqual(0.16, LagRewind.ViewLag(0.06, 10, 0.5, false), 1e-9, "a crowd packet period + the round trip");
            Assert.AreEqual(0.1, LagRewind.ViewLag(0.06, 10, 0.5, true), 1e-9, "the host's own player");
            Assert.AreEqual(0.45, LagRewind.ViewLag(2.0, 10, 0.5, false), 1e-9, "capped under the history");
        }

        [Test]
        public void LocalShotCutsRefusedShots()
        {
            long now = 0;
            var ls = new LocalShot { Usec = () => now };
            for (int i = 0; i < 3; i++)
            {
                ls.Begin();
                ls.Sound("dl_rifle");
                ls.Track(null, "tracer", 0.2);
                now += 100_000;
            }
            ls.End();
            Assert.AreEqual(3, ls.N);
            // the server fired 1 of them; the newest one (100 ms ago) is still on its way
            int cut = ls.RefuseAt(1, now - 150_000);
            Assert.AreEqual(1, cut, "shot 2 was seen by the server and never fired: cut");
            Assert.AreEqual(2, ls.N, "in step: 1 fired + 1 still in flight");
            Assert.AreEqual(1, ls.Stats["cut_shots"]);
            Assert.AreEqual(3, ls.Tally["dl_rifle"], "every played sound counted");
            Assert.AreEqual(0, ls.Alive(2) - CountShot(ls, 2), "the cut shot's effects are gone");
        }

        static int CountShot(LocalShot ls, int n) => ls.Alive(n);

        [Test]
        public void RecoilKicksAndRecovers()
        {
            var rig = new FakeRig { PitchDeg = -5f, Yaw = 0.3f };
            var rc = new Recoil();
            double t = 0;
            for (int i = 0; i < 5; i++)
            {
                rc.Shot(rig, WeaponFeel.Deadline, "AR-7 RIFLE", t);
                t += 0.1;
            }
            Assert.AreEqual(5, rc.Kicks);
            Assert.Greater(rig.PitchDeg, -5f, "the burst climbs");
            for (int i = 0; i < 120; i++)
            {
                t += 1.0 / 60.0;
                rc.Tick(rig, 1.0 / 60.0, t);
            }
            Assert.AreEqual(-5.0, rig.PitchDeg, 0.05, "recovered to where the burst began");
            rc.Nudge(rig, Vec3.Zero, new Vec3(5, 0, 0));
            float y0 = rig.Yaw;
            rc.Tick(rig, 0.07, t);
            Assert.AreNotEqual(y0, rig.Yaw, "a hit nudges the view");
        }

        [Test]
        public void HitmarkerRules()
        {
            double now = 10;
            var hm = new Hitmarker { Now = () => now };
            var snd = new List<int>();
            hm.SoundCb = k => snd.Add(k);
            hm.Predict(Hitmarker.WindowFor(0.06));
            Assert.AreEqual("pred", hm.Showing());
            now += 0.05;
            hm.Confirm(Hitmarker.Kill);
            Assert.AreEqual(1, hm.Stats["confirmed"]);
            Assert.AreEqual(1, hm.Stats["upgraded"], "a kill upgrades the predicted tick");
            CollectionAssert.AreEqual(new[] { 0, 2 }, snd);
            hm.Predict(0.1);
            now += 0.2;
            hm.Tick();
            Assert.AreEqual(1, hm.Stats["cancelled"], "no word in the window: given up");
            Assert.AreEqual("", hm.Showing(), "the given-up prediction's marker went");
            hm.Confirm(Hitmarker.Hit);
            Assert.AreEqual(1, hm.Stats["late"], "a late confirmation takes the given-up one");
            hm.Predict();
            hm.CancelPending();
            Assert.AreEqual(2, hm.Stats["cancelled"]);
        }

        [Test]
        public void GunTimers()
        {
            long ms = 0;
            var g = new GunPredict { Mag = 2, Res = 30, Ms = () => ms };
            var bits = new[] { (4, "fire"), (128, "reload") };
            g.Edges(4, 1 / 60.0, bits);
            Assert.IsTrue(g.Want("fire") && g.Ready(false));
            g.TakeShot(0.2, 1, 0.003, 0.02);
            Assert.AreEqual(1, g.Mag);
            Assert.IsFalse(g.Ready(false), "cooling down");
            for (int i = 0; i < 13; i++)
                g.Edges(4, 1 / 60.0, bits);
            Assert.IsTrue(g.Ready(false), "0.2 s later");
            g.StartReload(WeaponFeel.Deadline, "AR-7 RIFLE", 2.0, 0.0);
            bool went = false;
            int ticks = 0;
            while (g.Reloading && ticks < 400)
            {
                g.Edges(0, 1 / 60.0, bits);
                if (g.ReloadStep(1 / 60.0))
                {
                    went = true;
                    g.MagIn(30);
                    Assert.Less(g.T, 2.0, "the magazine goes in before the reload ends (staged)");
                }
                ticks++;
            }
            Assert.IsTrue(went);
            Assert.AreEqual(30, g.Mag);
            Assert.AreEqual(1, g.Res);
            ms = 1000;
            g.TakeShot(0.1, 3, 0, 1);
            Assert.AreEqual(3, g.InFlight(0.1), "3 rounds on their way");
            ms = 1200;
            Assert.AreEqual(0, g.InFlight(0.1), "landed after a round trip");
        }

        /// <summary>The round trip each side sees through a 60 ms fake-lag relay (Godot read ENet's; FishNet has none per
        /// connection, so RttTracker pings).</summary>
        [UnityTest]
        public IEnumerator RoundTripThroughFakeLag()
        {
            var spec = FakeLagSpec.Parse("60,0,0", new GodotRng(77))!;
            using var srv = SessionPeer.Server(LabPort.At(11), dedicated: true);
            using var proxy = new UdpFakeLagProxy(spec);
            int relay = proxy.Start("127.0.0.1", LabPort.At(11));
            var node = Net.NetNode.Client("cl_rtt", allowMultiple: true);
            SessionPeer.RegisterAll(node.Facade);
            var r = new Roster(node.Facade) { LocalName = "Rtt" };
            r.StartClient();
            node.Facade.Ready += r.SendRegister;
            using var cl = new SessionPeer(node, r);
            var st = new RttTracker { Period = 0.2 };
            var ct = new RttTracker();
            st.Attach(srv.Net);
            ct.Attach(cl.Net);
            cl.Node.StartClient("127.0.0.1", (ushort)relay);
            srv.AfterTick += st.ServerTick;
            yield return NetHandshakeTests.Until(() => srv.Net.Audience.Count == 1, 10, "the client joined");
            int pid = srv.Net.Audience[0];
            yield return NetHandshakeTests.Until(() => st.Pongs >= 8 && ct.Mine > 0, 10, "pings answered");
            double rtt = st.Of(pid);
            Debug.Log("PCLAB shoot_rtt server " + rtt.ToString("0.000") + " client " + ct.Mine.ToString("0.000") + " (fake lag 60 ms)");
            // (the relay's 60 ms plus a tick of message handling on each side: Godot's ENet figure included those too)
            Assert.That(rtt, Is.InRange(0.055, 0.13), "the server's round trip to the client");
            Assert.AreEqual(rtt, ct.Mine, 0.03, "the client knows the same round trip");
            Assert.AreEqual(0.0, st.Of(1), "the host: none");
            st.LabRtt[pid] = 0.2;
            Assert.AreEqual(0.2, st.Of(pid), "a lab's pinned value");
            srv.AfterTick -= st.ServerTick;
            st.Dispose();
            ct.Dispose();
        }
    }
}
