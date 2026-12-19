using NUnit.Framework;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>WorldText.FaceViewer: 3D signs read the right way round from wherever the camera is. Fire Wars' floor
    /// "RED SIDE" read upside down from the blue side and Team Tower Wars' yard signs read mirrored from the yard across
    /// the road (playtest 2026-12-17). Floor paint spins round its normal, a standing sign turns round its up axis.</summary>
    public class SignFacingTests
    {
        static WorldText Sign(Quaternion rot, Vector3 pos, out GameObject root)
        {
            root = new GameObject("sign root");
            root.transform.position = new Vector3(3, 0, -2);   // (a parent that is moved and turned, as a mode's root may be)
            root.transform.rotation = Quaternion.Euler(0, 30, 0);
            var w = WorldText.Make(root.transform, "RED SIDE", pos, 120, Color.red, billboard: false);
            w.transform.localRotation = rot;
            w.FaceViewer = true;
            return w;
        }

        /// <summary>Reads upright from eye: the face is towards the eye, and the letters' top points away from it (floor)
        /// or up (standing).</summary>
        static bool Reads(WorldText w, Vector3 eye)
        {
            var to = eye - w.transform.position;
            var front = w.transform.rotation * Vector3.back;
            var up = w.transform.rotation * Vector3.up;
            if (Mathf.Abs(front.y) > 0.7f)
                return Vector3.Dot(up, to) < 0f;
            return Vector3.Dot(front, to) > 0f && up.y > 0.7f;
        }

        [Test]
        public void FloorPaintReadsFromBothSides()
        {
            foreach (double yaw in new[] { 0.0, 180.0, 90.0, -90.0 })   // (Fire Wars' two teams; Paintball / Lunch Wars turn theirs)
            {
                var w = Sign(Build.EulerDeg(new Vec3(-90f, (float)yaw, 0)), new Vector3(0, 0.05f, 2.3f), out var root);
                try
                {
                    var p = w.transform.position;
                    var top = w.transform.rotation * Vector3.up;
                    var below = p - top * 12f + Vector3.up * 8f;   // (the side the paint was laid out for)
                    var above = p + top * 12f + Vector3.up * 8f;   // (the other side of the road)
                    Assert.IsFalse(w.FaceTo(below), "yaw " + yaw + ": its own side keeps it as built");
                    Assert.IsTrue(Reads(w, below), "yaw " + yaw + " from its own side");
                    Assert.IsTrue(w.FaceTo(above), "yaw " + yaw + ": turned for the far side");
                    Assert.IsTrue(Reads(w, above), "yaw " + yaw + " from the far side (was upside down)");
                    Assert.IsFalse(w.FaceTo(below));
                    Assert.IsTrue(Reads(w, below));
                    Assert.AreEqual(p.y, w.transform.position.y, 1e-4f, "stays on the floor");
                }
                finally
                {
                    Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void StandingSignIsNeverMirrored()
        {
            var w = Sign(Quaternion.identity, new Vector3(0, 2.6f, 0), out var root);
            try
            {
                var p = w.transform.position;
                var front = w.transform.rotation * Vector3.back;
                Assert.IsFalse(w.FaceTo(p + front * 10f + Vector3.up));
                Assert.IsTrue(Reads(w, p + front * 10f + Vector3.up));
                Assert.IsTrue(w.FaceTo(p - front * 10f + Vector3.up), "seen from behind it turns");
                Assert.IsTrue(Reads(w, p - front * 10f + Vector3.up), "from behind (was mirrored)");
                Assert.IsTrue(Reads(w, p - front * 10f + w.transform.rotation * Vector3.right * 6f), "at an angle from behind");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>A camera running along the sign's edge doesn't flip it every frame; turning it off puts it back.</summary>
        [Test]
        public void EdgeSlackAndOff()
        {
            var w = Sign(Quaternion.identity, new Vector3(0, 2.6f, 0), out var root);
            try
            {
                var p = w.transform.position;
                var front = w.transform.rotation * Vector3.back;
                var built = w.transform.localRotation;
                Assert.IsTrue(w.FaceTo(p - front * 5f));
                Assert.IsTrue(w.FaceTo(p + front * (WorldText.FaceSlack * 0.5f)), "inside the slack: stays turned");
                Assert.IsTrue(w.FaceTo(p - front * (WorldText.FaceSlack * 0.5f)));
                Assert.IsFalse(w.FaceTo(p + front * (WorldText.FaceSlack * 2f)), "past the slack: turns back");
                Assert.IsTrue(w.FaceTo(p - front * 5f));
                w.FaceViewer = false;
                Assert.AreEqual(0f, Quaternion.Angle(built, w.transform.localRotation), 0.01f, "off: back as built");
                Assert.IsFalse(w.FaceTo(p - front * 5f), "off: never turns");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
