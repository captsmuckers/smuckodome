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
        }

        const double Dt = 1.0 / 60.0;
        static Vec3 Fwd(double head) => new Vec3((float)-Math.Sin(head), 0, (float)-Math.Cos(head));

        [Test]
        public void KartChase()
        {
            double baseSpeed = SmuckoDome.Core.Kart.KartRace.BaseSpeed;
            var rig = new Rig();
            var c = new VehicleChaseCam.Kart();
            var pos = Vec3.Zero;
            double head = 0.0, spd = 12.0;
            // a straight: behind it, the FOV pushed by the speed
            for (int i = 0; i < 120; i++)
            {
                pos += Fwd(head) * (float)(spd * Dt);
                c.Step(rig, pos, Fwd(head), false, baseSpeed, Dt);
            }
            double fovStraight = rig.ExtraFov;
            Assert.AreEqual(0.0, rig.Yaw, 1e-3, "behind the kart on a straight");
            Assert.AreEqual(Math.Clamp(spd / baseSpeed, 0, 1.4) * 5.0, fovStraight, 0.05, "the FOV push: speed / base x 5");
            // a constant left turn (heading up 1.2 rad/s): the camera leads into it. The 7 / s follow alone would trail the
            // nose by ~1.2 / 7 = 0.17 rad; the turn lead (1.2 x 0.14) cancels that, so it stays on the kart's heading
            double maxLead = 0.0, maxGap = 0.0;
            for (int i = 0; i < 120; i++)
            {
                head += 1.2 * Dt;
                pos += Fwd(head) * (float)(spd * Dt);
                c.Step(rig, pos, Fwd(head), false, baseSpeed, Dt);
                if (i > 60)
                {
                    maxLead = Math.Max(maxLead, VehicleChaseCam.AngleDiff(head, rig.Yaw));
                    maxGap = Math.Max(maxGap, Math.Abs(VehicleChaseCam.AngleDiff(head, rig.Yaw)));
                }
            }
            Debug.Log("PCLAB chase_cam: straight fov " + fovStraight.ToString("F2") + ", turn gap " + maxGap.ToString("F3") + " rad (a plain 7 / s follow: ~0.17 behind; "
                + "Godot's lead yr 1.2 x 0.14 = 0.168 cancels it)");
            Assert.Less(maxGap, 0.06, "the turn lead keeps the camera on the kart's heading through a turn (a plain follow trails ~0.17 rad)");
            // looking round wins for 0.9 s
            rig.LookIdle = 0.5;
            float held = rig.Yaw;
            for (int i = 0; i < 30; i++)
            {
                head += 1.2 * Dt;
                pos += Fwd(head) * (float)(spd * Dt);
                c.Step(rig, pos, Fwd(head), false, baseSpeed, Dt);
            }
            Assert.AreEqual(held, rig.Yaw, 1e-6, "mouse look wins for 0.9 s");
            rig.LookIdle = 10.0;
            // a boost: +12 deg, easing back after
            for (int i = 0; i < 60; i++)
            {
                pos += Fwd(head) * (float)(spd * Dt);
                c.Step(rig, pos, Fwd(head), true, baseSpeed, Dt);
            }
            Assert.Greater(rig.ExtraFov, fovStraight + 11.0, "the boost kicks the FOV out");
            double boosted = rig.ExtraFov;
            for (int i = 0; i < 30; i++)
            {
                pos += Fwd(head) * (float)(spd * Dt);
                c.Step(rig, pos, Fwd(head), false, baseSpeed, Dt);
            }
            Assert.Less(rig.ExtraFov, boosted - 3.0, "and eases back");
            Assert.Greater(rig.ExtraFov, fovStraight + 1.0, "slowly (2.5 / s out, 7 / s in)");
        }

        /// <summary>However a spin leaves the kart (here facing back the way it came), the view holds through it, then comes round the
        /// short way at an even pace; a kart put elsewhere takes the view with it in one cut.</summary>
        [Test]
        public void KartChaseHoldsThroughASpin()
        {
            double baseSpeed = SmuckoDome.Core.Kart.KartRace.BaseSpeed;
            var rig = new Rig();
            var c = new VehicleChaseCam.Kart();
            var pos = Vec3.Zero;
            for (int i = 0; i < 120; i++)
                c.Step(rig, pos += Fwd(0.0) * (float)(12.0 * Dt), Fwd(0.0), false, baseSpeed, Dt);
            double head = 0.0, last = rig.Yaw, rate = 0.0;
            for (int i = 0; i < 72; i++)
            {
                head += 9.0 * Dt;
                c.Step(rig, pos += Fwd(head * 0.3) * (float)(6.0 * Dt), Fwd(head), true, baseSpeed, Dt, true);
                Assert.Less(Math.Abs(rig.Yaw), 0.05, "it looks on where the kart was going");
            }
            double gap = Math.Abs(VehicleChaseCam.AngleDiff(rig.Yaw, head)), turned = 0.0;
            for (int i = 0; i < 120; i++)
            {
                c.Step(rig, pos, Fwd(head), false, baseSpeed, Dt);
                rate = Math.Max(rate, Math.Abs(rig.Yaw - last) / Dt);
                turned += Math.Abs(rig.Yaw - last);
                last = rig.Yaw;
            }
            Assert.Less(rate, VehicleChaseCam.Kart.MaxBack + 0.01, "never whipping");
            Assert.AreEqual(gap, turned, 0.1, "the short way, once");
            Assert.AreEqual(0.0, VehicleChaseCam.AngleDiff(rig.Yaw, head), 0.05, "behind it again");
            c.Step(rig, pos + new Vec3(40, 0, 0), Fwd(1.0), false, baseSpeed, Dt);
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
                        if (Math.Abs(VehicleChaseCam.AngleDiff(VehicleChaseCam.Heading(kf), rig.Yaw)) < 0.5)
                            near++;
                    }
                    if (t % 120 == 0)
                        yield return null;
                }
                Debug.Log("PCLAB chase_rig: seated " + seated + " behind " + behind + " near " + near + " max_fov " + maxFov.ToString("F2") + " chase_fov " + m.Chase.Fov.ToString("F2"));
                Assert.Greater(seated, 60, "the host sat in the kart");
                Assert.Greater(maxFov, 2.0, "the kart's chase ran (its FOV push)");
                Assert.Greater(behind, 60, "the camera behind the kart while it drives");
                Assert.GreaterOrEqual(near, behind * 9 / 10, "and turned with it (within 0.5 rad of its heading, 90% of the time)");
                Debug.Log("PCLAB kart_dash: " + string.Join(" / ", m.DashLines));
                Assert.IsTrue(m.DashLines[0].Contains("/"), "the dash on my kart says my place and lap: " + string.Join(" / ", m.DashLines));
            }
            finally
            {
                if (rigGo != null)
                    UnityEngine.Object.Destroy(rigGo);
                KartRaceMode.LabOverride = "";
            }
        }

        /// <summary>P4-KART-26: the dash's two lines from KartMe (drive_prompt_for's information, kart_race.gd:2466-2494).</summary>
        [Test]
        public void KartDash()
        {
            string D(SmuckoDome.Core.Kart.KartMe me) => string.Join(" / ", KartRaceMode.DashOf(me));
            var me = new SmuckoDome.Core.Kart.KartMe { Pos = 2, N = 8, Lap = 1, Laps = 3, State = "grid", Item = "", Drift = -1 };
            Assert.AreEqual("2nd/8 / ", D(me));
            me.State = "race";
            Assert.AreEqual("2nd/8  LAP 1/3 / ", D(me));
            me.Lap = 3;
            me.Item = "rpg";
            Assert.AreEqual("2nd/8  FINAL LAP / ", D(me), "a weapon is a picture on the dash, never words");
            me.Item = "";
            me.Drift = 2;
            Assert.AreEqual("2nd/8  FINAL LAP / DRIFT: ORANGE", D(me));
            me.Fin = true;
            me.Pos = 1;
            Assert.AreEqual("1st  FINISHED / ", D(me));
            Assert.AreEqual(" / ", D(null!));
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
