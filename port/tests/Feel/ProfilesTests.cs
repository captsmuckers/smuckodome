// scripts/feel/profiles.gd -> port/core/Feel/Profiles.cs, against golden/feel/profile_*.json (tools/port_export/feel.gd).
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Feel;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Feel
{
    public class ProfilesTests
    {
        static object MoveJson(MoveProfile m) => new
        {
            walk = m.Walk, sprint = m.Sprint, accel = m.Accel, t_full = m.TFull, t_stop = m.TStop, strafe = m.Strafe,
            back = m.Back, turn = m.Turn, turn_gain = m.TurnGain, turn_max = m.TurnMax, air_steer = m.AirSteer, ads = m.Ads,
        };

        static object CamJson(CamProfile c) => new
        {
            fov = c.Fov, follow = c.Follow, speed_fov = c.SpeedFov, lead = c.Lead, fall_drop = c.FallDrop, dist = c.Dist,
            pitch = c.Pitch, shoulder = new[] { c.Shoulder.X, c.Shoulder.Y }, shoulder_ads = new[] { c.ShoulderAds.X, c.ShoulderAds.Y },
        };

        [Test]
        public void Rows()
        {
            // Same rows, same order as MOVE / CAM.
            var names = new List<string>();
            foreach (var item in Golden.Items("feel", "profile_rows"))
                names.Add(item.In.Str("name"));
            Assert.That(Profiles.Move.Keys(), Is.EqualTo(names));
            Assert.That(Profiles.Cam.Keys(), Is.EqualTo(names));
            Golden.Run("feel", "profile_rows", item =>
            {
                string n = item.In.Str("name");
                return new { move = MoveJson(Profiles.Move[n]), cam = CamJson(Profiles.Cam[n]) };
            }, Tol.Exact);
        }

        [Test]
        public void Lookup() => Golden.Run("feel", "profile_lookup", item =>
        {
            var v = item.In.Get("move_profile").ToObject();
            string? n = v as string;
            return new { name_of = Profiles.NameOf(n), move = MoveJson(Profiles.MoveOf(n)), cam = CamJson(Profiles.CamOf(n)) };
        }, Tol.Exact);
    }
}
