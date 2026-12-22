using System;
using System.Collections;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Modes.Kart;
using UnityEngine.TestTools;
using SmuckoDome.Game.Camera;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// S-CAM-VEH / P4-KART-28 (camera_rig.gd:166-175, kart_race.gd:661-697): the chase cameras on a stand-in rig. The kart's
    /// trails its kart: behind it on a straight (the FOV pushed by the speed), leading into a turn (the turn rate x 0.14,
    /// clamped 0.3, and between the nose and where it's going), +12 deg FOV on a boost easing back after; looking round
    /// in the last 0.9 s leaves the view alone. The default (any other vehicle) drifts behind once you haven't looked for
    /// 1.2 s.
    /// </summary>
    public class ChaseCamTests
    {
        sealed class Rig : IChaseRig
        {
            public float Yaw { get; set; }
            public double LookIdle { get; set; } = 10.0;
            public double ExtraFov { get; set; }
            public double Pull { get; set; }
        }

        const double Dt = 1.0 / 60.0;
        static Vec3 Fwd(double head) => new Vec3((float)-Math.Sin(head), 0, (float)-Math.Cos(head));

        static readonly SmuckoDome.Core.Kart.KartTune Tune = SmuckoDome.Core.Kart.KartTune.Fast;
        static VehicleChaseCam.Feel Feel => new VehicleChaseCam.Feel { Top = Tune.Top, FovTop = Tune.FovTop, FovBoost = Tune.FovBoost, Back = Tune.CamBoostBack };

        [Test]
        public void KartChase()
        {
            var rig = new Rig();
            var c = new VehicleChaseCam.Kart();
            var pos = Vec3.Zero;
            double head = 0.0, spd = Tune.Top;
            // a straight: behind it, the view wide with the speed
            for (int i = 0; i < 180; i++)
                c.Step(rig, pos += Fwd(head) * (float)(spd * 0.5 * Dt), Fwd(head), false, Feel, Dt);
            double half = rig.ExtraFov;
            for (int i = 0; i < 180; i++)
                c.Step(rig, pos += Fwd(head) * (float)(spd * Dt), Fwd(head), false, Feel, Dt);
            double fovStraight = rig.ExtraFov;
            Assert.AreEqual(0.0, rig.Yaw, 1e-3, "behind the kart on a straight");
            Assert.AreEqual(Tune.FovTop, fovStraight, 0.1, "all of it at the top speed");
            Assert.AreEqual(Tune.FovTop * 0.25, half, 0.1, "a quarter at half of it: the rush comes at the end");
            // a hard left turn, then a drift (the nose 45 degrees inside the way it's going): it looks into the turn, never lags out
            // of it, and the drift doesn't swing it
            foreach (double slip in new[] { 0.0, 0.8 })
            {
                double lag = 0.0, rate = 0.0, last = rig.Yaw;
                for (int i = 0; i < 150; i++)
                {
                    head += 1.6 * Dt;
                    c.Step(rig, pos += Fwd(head) * (float)(spd * Dt), Fwd(head + slip * Math.Min(1.0, i / 8.0)), false, Feel, Dt);
                    rate = Math.Max(rate, Math.Abs(rig.Yaw - last) / Dt);
                    last = rig.Yaw;
                    if (i > 60)
                        lag = Math.Max(lag, Math.Abs(VehicleChaseCam.AngleDiff(head, rig.Yaw)));
                }
                Debug.Log("PCLAB chase_cam: turn, nose " + slip + " inside: within " + lag.ToString("F3") + " rad of the way it's going, at most " + rate.ToString("F2") + " rad/s");
                Assert.Less(lag, 0.3);
                Assert.Less(rate, 3.0, "no swing as the kart breaks loose");
            }
            // looking round wins for 0.9 s
            rig.LookIdle = 0.5;
            float held = rig.Yaw;
            for (int i = 0; i < 30; i++)
                c.Step(rig, pos += Fwd(head += 1.2 * Dt) * (float)(spd * Dt), Fwd(head), false, Feel, Dt);
            Assert.AreEqual(held, rig.Yaw, 1e-6, "mouse look wins for 0.9 s");
            rig.LookIdle = 10.0;
            // a boost: wider and further back, easing home after
            for (int i = 0; i < 60; i++)
                c.Step(rig, pos += Fwd(head) * (float)(spd * Dt), Fwd(head), true, Feel, Dt);
            Assert.Greater(rig.ExtraFov, fovStraight + Tune.FovBoost - 1.0, "the boost kicks the view out");
            Assert.Greater(rig.Pull, Tune.CamBoostBack * 0.9, "and back");
            double boosted = rig.ExtraFov;
            for (int i = 0; i < 30; i++)
                c.Step(rig, pos += Fwd(head) * (float)(spd * Dt), Fwd(head), false, Feel, Dt);
            Assert.Less(rig.ExtraFov, boosted - 3.0, "and eases back");
            Assert.Greater(rig.ExtraFov, fovStraight + 1.0, "slowly");
        }

        /// <summary>However a spin leaves the kart (here facing back the way it came), the view holds through it, then comes round the
        /// short way at an even pace; a kart put elsewhere takes the view with it in one cut.</summary>
        [Test]
        public void KartChaseHoldsThroughASpin()
        {
            var rig = new Rig();
            var c = new VehicleChaseCam.Kart();
            var pos = Vec3.Zero;
            for (int i = 0; i < 120; i++)
                c.Step(rig, pos += Fwd(0.0) * (float)(12.0 * Dt), Fwd(0.0), false, Feel, Dt);
            double head = 0.0, last = rig.Yaw, rate = 0.0;
            for (int i = 0; i < 72; i++)
            {
                head += 9.0 * Dt;
                c.Step(rig, pos += Fwd(head * 0.3) * (float)(6.0 * Dt), Fwd(head), true, Feel, Dt, true);
                Assert.Less(Math.Abs(rig.Yaw), 0.05, "it looks on where the kart was going");
            }
            double gap = Math.Abs(VehicleChaseCam.AngleDiff(rig.Yaw, head)), turned = 0.0;
            for (int i = 0; i < 120; i++)
            {
                c.Step(rig, pos, Fwd(head), false, Feel, Dt);
                rate = Math.Max(rate, Math.Abs(rig.Yaw - last) / Dt);
                turned += Math.Abs(rig.Yaw - last);
                last = rig.Yaw;
            }
            Assert.Less(rate, VehicleChaseCam.Kart.MaxBack + 0.01, "never whipping");
            Assert.AreEqual(gap, turned, 0.1, "the short way, once");
            Assert.AreEqual(0.0, VehicleChaseCam.AngleDiff(rig.Yaw, head), 0.05, "behind it again");
            c.Step(rig, pos + new Vec3(40, 0, 0), Fwd(1.0), false, Feel, Dt);
            Assert.AreEqual(1.0, rig.Yaw, 1e-4, "a rescue: cut");
        }

        /// <summary>The real rig in a kart race (kart_drift: the host drives Elm St, then drifts): seated in the kart, the
        /// kart's chase runs (the FOV pushed), the camera stays behind the kart and turns with it.</summary>
        [UnityTest]
        public IEnumerator RigChasesTheKart()
        {
            KartRaceMode.LabOverride = "kart_drift";
            KartRaceMode.CupState = null;
            KartRaceMode.LastTrack = "";
            GameObject? rigGo = null;
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("kart");
                var m = (KartRaceMode)srv.Session.Mode!;
                var rig = CameraRig.Create(srv.Session, null);
                rigGo = rig.gameObject;
                rig.enabled = false;   // (framed by hand after each tick: sim time, not wall time)
                srv.Session.RigImpl = rig;
                int seated = 0, behind = 0, near = 0;
                double maxFov = 0.0;
                for (int t = 0; t < 60 * 9 && !m.LabDone; t++)
                {
                    srv.Session.Tick();
                    rig.Frame(Dt, false);
                    if (!srv.Session.PlayersByPeer.TryGetValue(1, out var me) || !(me.Vehicle is EntityBase kart))
                        continue;
                    seated++;
                    maxFov = Math.Max(maxFov, rig.ExtraFov);
                    var kp = kart.DrawnPosition;
                    var kf = kart.transform.forward.ToGd();
                    kf.Y = 0;
                    if (kart.Velocity.Length() > 4f && kf.LengthSquared() > 0.01f)
                    {
                        kf = Vec3.Normalize(kf);
                        var back = rig.CamPosition - kp;
                        back.Y = 0;
                        if (Vec3.Dot(back, kf) < 0f)
                            behind++;
                        var go = kart.Velocity;   // (the way it's going: in a drift the nose hangs well inside it)
                        go.Y = 0;
                        if (Math.Abs(VehicleChaseCam.AngleDiff(VehicleChaseCam.Heading(Vec3.Normalize(go)), rig.Yaw)) < 0.5)
                            near++;
                    }
                    if (t % 120 == 0)
                        yield return null;
                }
                Debug.Log("PCLAB chase_rig: seated " + seated + " behind " + behind + " near " + near + " max_fov " + maxFov.ToString("F2") + " chase_fov " + m.Chase.Fov.ToString("F2"));
                Assert.Greater(seated, 60, "the host sat in the kart");
                Assert.Greater(maxFov, 2.0, "the kart's chase ran (its FOV push)");
                Assert.Greater(behind, 60, "the camera behind the kart while it drives");
                Assert.GreaterOrEqual(near, behind * 9 / 10, "and turned with it (within 0.5 rad of where it's going, 90% of the time)");
            }
            finally
            {
                if (rigGo != null)
                    UnityEngine.Object.Destroy(rigGo);
                KartRaceMode.LabOverride = "";
            }
        }

        /// <summary>The pointer thrown to the middle as the cursor is caught, on that frame or any of the next few, never turns the view; nor after Alt-Tab, nor
        /// out of a menu. A hand moving the mouse does, a moment later.</summary>
        [Test]
        public void CatchingTheCursorDoesntTurnTheView()
        {
            foreach (double fps in new[] { 30.0, 60.0, 120.0, 240.0 })
                foreach (int when in new[] { 0, 1, 2, 3, 5, 8, 12 })
                {
                    var c = new MouseCatch();
                    for (int again = 0; again < 3; again++)   // (the first click; back from another window; out of a menu)
                    {
                        for (int i = 0; i < 5; i++)
                            Assert.AreEqual(Vector2.zero, c.Step(false, new Vector2(300, 80), 1.0 / fps));
                        for (int i = 0; i < 20; i++)   // (two leaps, one frame after the other)
                            Assert.AreEqual(Vector2.zero, c.Step(true, i == when || i == when + 1 ? new Vector2(760, -180) : Vector2.zero, 1.0 / fps), "frame " + i);
                        for (double t = 0.0; t < 0.3; t += 1.0 / fps)
                            c.Step(true, Vector2.zero, 1.0 / fps);
                        Assert.AreEqual(new Vector2(12, -3), c.Step(true, new Vector2(12, -3), 1.0 / fps), "a hand");
                        for (double t = 0.0; t < 2.0; t += 1.0 / fps)
                            c.Step(true, Vector2.zero, 1.0 / fps);
                        Assert.AreEqual(120f, c.Step(true, new Vector2(400, 0), 1.0 / fps).x, 0.01f, "a quick flick, later on: as much as ever");
                    }
                }
        }

        [Test]
        public void DefaultChase()
        {
            var rig = new Rig { Yaw = 0f, LookIdle = 1.0 };
            for (int i = 0; i < 60; i++)
                VehicleChaseCam.Default(rig, Fwd(1.0), Dt);
            Assert.AreEqual(0.0, rig.Yaw, 1e-9, "1.0 s since a look: stays");
            rig.LookIdle = 2.0;
            for (int i = 0; i < 180; i++)
                VehicleChaseCam.Default(rig, Fwd(1.0), Dt);
            Assert.AreEqual(1.0, rig.Yaw, 0.01, "drifts in behind the vehicle");
            Assert.AreEqual(-Math.PI * 0.5, VehicleChaseCam.AngleDiff(Math.PI * 0.75, Math.PI * 0.25), 1e-9);
            Assert.AreEqual(0.2, VehicleChaseCam.AngleDiff(Math.PI - 0.1, -Math.PI + 0.1), 1e-9, "the short way round");
        }
    }
}
