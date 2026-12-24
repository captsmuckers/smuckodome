using System.Collections;
using NUnit.Framework;
using SmuckoDome.Game.Camera;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// The rig's camera is Camera.main, so a billboard (Build.label / Build.hint: Godot's BILLBOARD_ENABLED) turns to it
    /// every frame and is never read from behind (the mirrored "GRIDLOCK" in the kart shots: Camera.main was null
    /// and billboards kept their unrotated facing).
    /// </summary>
    public class CameraRigTests
    {
        [UnityTest]
        public IEnumerator BillboardsFaceTheRigCamera()
        {
            var rig = CameraRig.Create(null!, null);
            var holder = new GameObject("billboard_holder");
            try
            {
                Assert.AreSame(rig.Cam, Camera.main, "the rig's camera is the main camera");
                // the camera looks along Unity +Z from behind the text's readable side (its unrotated facing is the other way)
                rig.Cam.transform.SetPositionAndRotation(new Vector3(0, 1, 10), Quaternion.Euler(0, 180, 0));
                var w = WorldText.Make(holder.transform, "GRIDLOCK", new Vector3(0, 1, 0), 30, Color.yellow, true);
                yield return null;
                yield return null;
                Assert.Less(Quaternion.Angle(w.transform.rotation, rig.Cam.transform.rotation), 0.01f, "turned to the camera");
            }
            finally
            {
                Object.DestroyImmediate(holder);
                Object.DestroyImmediate(rig.gameObject);
            }
        }

        /// <summary>(2026-12-23, bees in the Elevator: the arm went in and out from one picture to the next, and the whole picture flashed.)</summary>
        [Test]
        public void TheArmGoesInAtOnceAndOutOverAMoment()
        {
            var arm = new CameraRig.ArmEase();
            const double dt = 1.0 / 60.0;
            Assert.AreEqual(10f, arm.Step(10f, 0f, dt), "the start: its whole length at once");
            Assert.AreEqual(1f, arm.Step(1f, 0f, dt), "something in the way: in at once");
            float len = 1f;
            for (int i = 0; i < 30; i++)   // (half a second of things crossing it, every other picture)
            {
                float now = arm.Step(i % 2 == 0 ? 10f : 1f, 0f, dt);
                Assert.Less(Mathf.Abs(now - len), 0.2f, "no leap to and fro, picture " + i);
                len = now;
            }
            for (int i = 0; i < 70; i++)
                len = arm.Step(10f, 0.3f, dt);
            Assert.AreEqual(10f, len, "out again within about a second");
            arm.Step(1f, 0f, dt);
            Assert.AreEqual(10f, arm.Step(10f, 25f, dt), "sent elsewhere: at once");
        }

        /// <summary>A small loose thing across the arm doesn't push the view; a big loose one and a wall do.</summary>
        [UnityTest]
        public IEnumerator SmallLooseThingsDontPushTheView()
        {
            var at = new Vector3(400f, 400f, 400f);
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var phys = new SmuckoDome.Game.SessionPhysics(go.scene.GetPhysicsScene());
            try
            {
                float Free(float size, bool loose, bool camera)
                {
                    go.transform.position = at + Vector3.forward * 5f;
                    go.transform.localScale = Vector3.one * size;
                    var rb = go.GetComponent<Rigidbody>();
                    if (loose && rb == null)
                        go.AddComponent<Rigidbody>().isKinematic = true;
                    if (!loose && rb != null)
                        Object.DestroyImmediate(rb);
                    Physics.SyncTransforms();
                    return phys.SphereCast(at.ToGd(), Vector3.forward.ToGd(), 0.25f, 10f, 1u, null, skipPuppets: true, skipSmallMovers: camera);
                }
                yield return null;
                Assert.AreEqual(10f, Free(0.4f, true, true), 0.01f, "a bee: the view stays");
                Assert.Less(Free(0.4f, true, false), 5f, "(everything else still meets it)");
                Assert.Less(Free(2f, true, true), 5f, "something big and loose: in front of it");
                Assert.Less(Free(0.4f, false, true), 5f, "a fixed thing, small as it is");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>(2026-12-23: with a wall behind the winner the lens went through the crown, and the picture flashed gold and white.)</summary>
        [UnityTest]
        public IEnumerator TheLensNeverGoesThroughAHead()
        {
            var body = new GameObject("body");
            var hat = GameObject.CreatePrimitive(PrimitiveType.Sphere).GetComponent<Renderer>();
            var hidden = GameObject.CreatePrimitive(PrimitiveType.Cube).GetComponent<Renderer>();   // (one that's hidden for a reason of its own)
            hat.transform.SetParent(body.transform, false);
            hidden.transform.SetParent(body.transform, false);
            hidden.forceRenderingOff = true;
            try
            {
                void At(float m) => LensClear.Check(body, Vector3.zero, new Vector3(0, 0.9f, m));
                At(3f);
                Assert.IsFalse(hat.forceRenderingOff, "an ordinary view: drawn");
                Assert.IsNull(body.GetComponent<LensClear>());
                At(0.3f);
                Assert.IsTrue(hat.forceRenderingOff, "the lens is in the crown: not drawn");
                At(0.8f);
                Assert.IsTrue(hat.forceRenderingOff, "not to and fro at the edge");
                At(1.2f);
                Assert.IsFalse(hat.forceRenderingOff, "clear again: drawn");
                Assert.IsTrue(hidden.forceRenderingOff, "what others hid stays hidden");
                At(0.3f);
                for (int i = 0; i < 5; i++)
                    yield return null;
                Assert.IsFalse(hat.forceRenderingOff, "nobody asks any more (another camera): drawn");
            }
            finally
            {
                Object.DestroyImmediate(body);
            }
        }
    }
}
