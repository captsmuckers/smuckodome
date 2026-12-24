using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Modes.Sentai.Look;
using UnityEngine;
using UnityEngine.TestTools;
using static SmuckoDome.Modes.Sentai.Look.SentaiLook;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// P4-SEN-18..20: the look.gd rigs and fx without the rules (the cards' labs sentai_face / sentai_mech / sentai_hits need
    /// Core SEN-02..15). Checked against look.gd's own conventions, in Godot space: the kaiju faces -Z; a POSITIVE X on a
    /// hanging limb swings it FORWARD and up (pose_kaiju's raise cocks the right claw up over its shoulder); the walk swings the
    /// legs opposite; down drops the body 0.5 m. The final form carries its core, horns and 14 pieces of wreckage, and the
    /// glow swells. The robot's punch drives the fist forward (sentai_mech: "the drawn fist goes FORWARD on a punch") and the
    /// wind-up pulls it back; the guard lifts the forearm; the limbs fly in and lock on in order; the saber shows only in the
    /// FINAL ATTACK, GOLD's pack docks, the BUSTER lights the emblem. The fx free themselves when their tweens end.
    /// </summary>
    public class SentaiLookTests
    {
        [UnityTest]
        public IEnumerator Rigs()
        {
            var root = new GameObject("sentai_look_test").transform;
            try
            {
                // ---- the kaiju
                var k = Kaiju(root, new Rgba(0.3f, 0.6f, 0.3f), new Rgba(0.8f, 0.8f, 0.6f), new Rgba(0.9f, 0.4f, 0.2f));
                var claw = k.Find("Body/ArmR/Claw");
                var snout = k.Find("Body/Head/Snout");
                PoseKaiju(k, 0, 0, 0, 0, 0, 0);
                var c0 = World(claw);
                float snoutZ = World(snout).Z;
                PoseKaiju(k, 0, 0, 1, 0, 0, 0);
                var c1 = World(claw);
                PoseKaiju(k, 1, 0.2, 0, 0, 0, 0);
                float fl = World(k.Find("Body/LegL/Foot")).Z, fr = World(k.Find("Body/LegR/Foot")).Z;
                PoseKaiju(k, 0, 0, 0, 0, 0, 1);
                float downY = World(k.Find("Body")).Y;
                Debug.Log(GdFormat.F("PCLAB sentai_kaiju: snout z %.2f; claw rest %.2f,%.2f -> raised %.2f,%.2f; walking feet z %.2f / %.2f; down body y %.2f",
                    (double)snoutZ, (double)c0.Y, (double)c0.Z, (double)c1.Y, (double)c1.Z, (double)fl, (double)fr, (double)downY));
                Assert.Less(snoutZ, -0.3f, "the kaiju faces -Z");
                Assert.Greater(c1.Y, c0.Y + 0.4f, "raise lifts the claw");
                Assert.AreEqual(-0.2f, c1.Z, 0.3f, "...cocked up over its shoulder (Godot: the claw (0, -0.42, -0.42) turned 2.3 rad about X lands at z -0.03)");
                Assert.Less(fl * fr, 0f, "the walk swings the legs opposite ways");
                Assert.AreEqual(-0.5f, downY, 0.001f, "down drops the body 0.5 m");
                var f = KaijuFinal(root, new Rgba(0.3f, 0.6f, 0.3f), new Rgba(0.8f, 0.8f, 0.6f), new Rgba(0.9f, 0.4f, 0.2f));
                int wreck = 0, horns = 0;
                foreach (var t in f.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "Wreck") wreck++;
                    if (t.name == "Horn") horns++;
                }
                Assert.AreEqual(14, wreck, "11 pieces of wreckage on the body, 3 on the tail");
                Assert.AreEqual(6, horns, "the crown and shoulder horns");
                GlowKaiju(f, 1.0, 0.0);
                Assert.AreEqual(2.6f, f.Find("Body/Core").localScale.x, 0.001f, "the core swells with the charge");
                var bb = BreathBeam(root, 12.0);
                Assert.AreEqual(-6.0f, Pos(bb.Find("BeamCore")).Z, 0.001f, "the breath beam points down -Z");

                // ---- DAI-YARDOH
                var r = RobotRig.Build(root, new Dictionary<string, Rgba>());
                var fist = r.Find("Body/Torso/ArmR/Fore/Fist");
                var fistL = r.Find("Body/Torso/ArmL/Fore/Fist");
                var d = new RobotPose();
                RobotRig.Pose(r, d);
                var guard = World(fist);
                var guardL = World(fistL);
                d.Pt["arm_r"] = RobotRig.PunchWind * 0.98;
                RobotRig.Pose(r, d);
                var wind = World(fist);
                d.Pt["arm_r"] = RobotRig.PunchWind + RobotRig.PunchSnap + 0.05;
                RobotRig.Pose(r, d);
                var punch = World(fist);
                float twist = r.Find("Body/Torso").localEulerAngles.y;
                d.Pt.Clear();
                d.Block["arm_l"] = 1.0;
                RobotRig.Pose(r, d);
                var block = World(fistL);
                Debug.Log(GdFormat.F("PCLAB sentai_robot: right fist guard z %.2f, wind-up %.2f, punch %.2f (y %.2f -> %.2f); left fist guard y %.2f, blocking %.2f",
                    (double)guard.Z, (double)wind.Z, (double)punch.Z, (double)guard.Y, (double)punch.Y, (double)guardL.Y, (double)block.Y));
                Assert.Less(punch.Z, guard.Z - 1.5f, "the punch drives the fist FORWARD");
                Assert.Greater(wind.Z, guard.Z, "the wind-up pulls it back");
                Assert.AreNotEqual(0f, twist, "the torso twists into the punch");
                Assert.Greater(block.Y, guardL.Y + 0.5f, "the guard lifts the forearm");
                d.Block.Clear();
                d.Assemble = 0.0;
                RobotRig.Pose(r, d);
                Assert.Greater(Pos(r.Find("Body/LegL")).Length(), 10f, "assembly 0: the limbs are far away");
                d.Assemble = 0.55;
                RobotRig.Pose(r, d);
                Assert.Less(Vec3.Distance(Pos(r.Find("Body/LegL")), new Vec3(-1.1f, 5.2f, 0)), 0.001f, "leg L locked at 0.5");
                Assert.Greater(Vec3.Distance(Pos(r.Find("Body/Torso/Cannon")), new Vec3(1.6f, 3.8f, 0.6f)), 1f, "the cannon still flying at 0.55");
                d.Assemble = 1.0;
                RobotRig.Pose(r, d);
                Assert.Less(Vec3.Distance(Pos(r.Find("Body/Torso/Cannon")), new Vec3(1.6f, 3.8f, 0.6f)), 0.001f, "everything locked at 1");
                Assert.AreEqual(1.0, RobotRig.LimbLockAt(5), 1e-9);
                Assert.IsFalse(r.Find("Body/Torso/ArmR/Fore/Saber").gameObject.activeSelf, "no saber before the FINAL ATTACK");
                d.FinT = 1.0;
                d.Sup = RobotRig.SuperLock;
                d.Bust = 0.5;
                RobotRig.Pose(r, d);
                Assert.IsTrue(r.Find("Body/Torso/ArmR/Fore/Saber").gameObject.activeSelf, "the saber in the FINAL ATTACK");
                Assert.Less(Vec3.Distance(Pos(r.Find("Body/Torso/Super")), new Vec3(0, 3.0f, 1.4f)), 0.001f, "GOLD's pack docked at SUPER_LOCK");
                Assert.IsTrue(r.Find("Body/Torso/EmblemGlow").gameObject.activeSelf, "the BUSTER lights the emblem");

                // ---- fx
                var boom = SentaiFx.Boom(root, new Vec3(0, 1, 0), new Rgba(1, 0.4f, 0.1f));
                var beam = SentaiFx.Beam(root, new Vec3(0, 1, 0), new Vec3(0, 1, -8), new Rgba(1, 1, 0.5f))!;
                var sparks = SentaiFx.Sparks(root, new Vec3(2, 1, 0), new Vec3(1, 0, 0), new Rgba(0.2f, 0.4f, 1));
                var word = SentaiFx.PopWord(root, new Vec3(0, 2, 0), "COMBO!", new Rgba(1, 1, 0));
                Assert.AreEqual(3, boom.Count);
                Assert.AreEqual(10, sparks.Count, "ten streaks (no white star: nothing flashes)");
                Assert.Greater(Vector3.Dot(beam.forward, new Vec3(0, 0, -1).ToUnityDir()), 0.99f, "the beam points from a to b");
                foreach (var tw in root.GetComponentsInChildren<FxTween>())
                    tw.Step(0.45f);
                // look.gd boom: unshaded, see-through, fading (a lit opaque sphere hid the camera inside it)
                // (no renderers where nothing draws: -nographics)
                if (boom[1].GetComponentInChildren<Renderer>() is Renderer br && br.sharedMaterial is Material bm)
                {
                    Assert.AreNotEqual("Universal Render Pipeline/Lit", bm.shader.name, "the boom is unshaded");
                    Assert.Greater(bm.renderQueue, 2500, "the boom is see-through");
                    Assert.Less(bm.color.a, 1f, "the boom fades");
                }
                float wordY = World(word).Y;
                foreach (var tw in root.GetComponentsInChildren<FxTween>())
                    tw.Step(1.6f);   // (they take longer now: nothing flashes)
                yield return null;
                int left = 0;
                foreach (var t in boom) if (t != null) left++;
                foreach (var t in sparks) if (t != null) left++;
                Debug.Log(GdFormat.F("PCLAB sentai_fx: boom 3, sparks 10, word y 2.00 -> %.2f at 0.45 s; left after 2.05 s: %d", (double)wordY, (long)left));
                Assert.Greater(wordY, 3.0f, "the word floats up");
                Assert.AreEqual(0, left, "the fx free themselves");
                Assert.IsTrue(beam == null, "the beam faded out");
            }
            finally
            {
                Object.Destroy(root.gameObject);
            }
        }
    }

    static class SenLookTestExt
    {
        public static Vector3 ToUnityDir(this Vec3 v) => new Vector3(v.X, v.Y, -v.Z);
    }
}
