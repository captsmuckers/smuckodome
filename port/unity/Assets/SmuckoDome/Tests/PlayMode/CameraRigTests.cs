using System.Collections;
using NUnit.Framework;
using SmuckoDome.Game.Camera;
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

        /// <summary>One picture of somewhere else, or half a second without a body: the view stays. Really elsewhere: it follows in the next picture.</summary>
        [Test]
        public void TheViewDoesntLeapAwayForOnePicture()
        {
            var h = new CameraRig.FocusHold();
            System.Numerics.Vector3 here = new System.Numerics.Vector3(3, 1, 3), there = new System.Numerics.Vector3(60, 1, 3), middle = new System.Numerics.Vector3(-40, 1, 0);
            const double dt = 1.0 / 60.0;
            double t = 0.0;
            Assert.AreEqual(here, h.Step(true, here, t += dt, dt));
            Assert.AreEqual(here, h.Step(true, there, t += dt, dt), "one picture of somewhere else");
            Assert.AreEqual(here, h.Step(true, here, t += dt, dt), "and back: nothing was seen of it");
            Assert.AreEqual(here, h.Step(false, middle, t += dt, dt), "no body for a moment");
            Assert.AreEqual(here, h.Step(true, here, t += dt, dt));
            Assert.AreEqual(here, h.Step(true, there, t += dt, dt));
            Assert.AreEqual(there, h.Step(true, there, t += dt, dt), "sent there: it follows");
            for (int i = 0; i < 40; i++)
                h.Step(false, middle, t += dt, dt);
            Assert.AreEqual(middle, h.Step(false, middle, t += dt, dt), "gone for good: the mode's middle");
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
