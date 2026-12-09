// scripts/camera_rig.gd _profile_follow -> port/core/Feel/CameraFollow.cs, against golden/camera_follow/follow
// (tools/port_export/camera_follow.gd runs the real function cut out of camera_rig.gd).
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Feel;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Feel
{
    public class CameraFollowTests
    {
        static Vector3 V3(JsonElement e) => new Vector3((float)e[0].GetDouble(), (float)e[1].GetDouble(), (float)e[2].GetDouble());
        static float[] A3(Vector3 v) => new[] { v.X, v.Y, v.Z };

        [Test]
        public void Follow() => Golden.Run("camera_follow", "follow", item =>
        {
            string prof = item.In.Str("profile");
            var pc = Profiles.CamOf(prof) with
            {
                Lead = item.In.Double("lead"),
                FallDrop = item.In.Double("fall_drop"),
                SpeedFov = item.In.Double("speed_fov"),
            };
            double walk = Profiles.MoveOf(prof).Walk;
            var f = new CameraFollow();
            var steps = new List<object>();
            foreach (var fr in item.In.List("frames"))
            {
                f.ProfileFollow(V3(fr[0]), pc, walk, fr[1].GetBoolean(), fr[2].GetDouble());
                steps.Add(new object[] { A3(f.BodyPrev), A3(f.BodyV), A3(f.Lead), f.Drop, f.SFov });
            }
            return new { steps };
        }, Tol.Exact);

        [Test]
        public void FirstFrameAndTeleportOnlyRecordThePosition()
        {
            var f = new CameraFollow();
            var pc = Profiles.CamOf("platformer");
            f.ProfileFollow(new Vector3(1, 2, 3), pc, 6.0, true, 1.0 / 60.0);
            Assert.That(f.BodyPrev, Is.EqualTo(new Vector3(1, 2, 3)));
            Assert.That(f.BodyV, Is.EqualTo(Vector3.Zero));
            f.ProfileFollow(new Vector3(10, 2, 3), pc, 6.0, true, 1.0 / 60.0);
            Assert.That(f.BodyPrev, Is.EqualTo(new Vector3(10, 2, 3)));
            Assert.That(f.BodyV, Is.EqualTo(Vector3.Zero));
            f.ProfileFollow(new Vector3(10.1f, 2, 3), pc, 6.0, true, 0.0);
            Assert.That(f.BodyV, Is.EqualTo(Vector3.Zero));
        }
    }
}
