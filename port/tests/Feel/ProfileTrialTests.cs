// scripts/feel/profile_lab.gd _hs / _trial / _reverse statistics -> port/core/Feel/ProfileTrial.cs, against
// golden/profile_trial (tools/port_export/profile_trial.gd runs the real lab functions on a scripted fake body).
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Feel;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Feel
{
    public class ProfileTrialTests
    {
        static Vector3 Vec(JsonElement e) => new Vector3((float)e[0].GetDouble(), (float)e[1].GetDouble(), (float)e[2].GetDouble());

        [Test]
        public void Hs() => Golden.Run("profile_trial", "hs", item => new { hs = ProfileTrial.Hs(Vec(item.In.Get("v"))) }, Tol.Exact);

        [Test]
        public void Trial() => Golden.Run("profile_trial", "trial", item =>
        {
            var held = new List<double>();
            foreach (var v in item.In.List("held"))
                held.Add(ProfileTrial.Hs(Vec(v)));
            var released = new List<double>();
            foreach (var v in item.In.List("released"))
                released.Add(ProfileTrial.Hs(Vec(v)));
            // The lab's loops decide the sample counts: the export recorded exactly what they consumed.
            Assert.That(held.Count, Is.EqualTo(ProfileTrial.Ticks(item.In.Double("on"))), item.Id);
            Assert.That(released.Count, Is.EqualTo(ProfileTrial.Ticks(item.In.Double("off"))), item.Id);
            // forward = -global_basis.z
            double face = ProfileTrial.FaceDeg(-Vec(item.In.Get("fwd_z")), Vec(item.In.Get("aim")));
            var r = ProfileTrial.Trial(held, face, released);
            return new { steady = r.Steady, t95 = r.T95, t_stop = r.TStop, face_deg = r.FaceDeg };
        }, Tol.Exact);

        [Test]
        public void Reverse() => Golden.Run("profile_trial", "reverse", item =>
        {
            var hold = item.In.DoubleList("hold_vx");
            Assert.That(hold.Count, Is.EqualTo(ProfileTrial.Ticks(1.2)), item.Id);
            var vx = new List<double>();
            var tilt = new List<double>();
            foreach (var b in item.In.List("back"))
            {
                vx.Add(b[0].GetDouble());
                tilt.Add(ProfileTrial.TiltDeg(Vec(b[1]), b[2].GetDouble() > 0.0));
            }
            Assert.That(vx.Count, Is.EqualTo(ProfileTrial.Ticks(1.2)), item.Id);
            var r = ProfileTrial.Reverse(hold[hold.Count - 1], vx, tilt);
            return new { t_rev = r.TRev, tilt = r.Tilt };
        }, Tol.Exact);

        // ---------------------------------------------------------------- hand cases (profile_lab.gd:316-327 edges)

        [Test]
        public void ShortHoldTailCountsFromTheEnd()
        {
            // 12 held samples: hs.slice(12 - 18) = slice(-6) = the last 6.
            var held = new List<double> { 0, 0, 0, 0, 0, 0, 6, 6, 6, 6, 6, 6 };
            var r = ProfileTrial.Trial(held, 0.0, new List<double>());
            Assert.That(r.Steady, Is.EqualTo(6.0));
            Assert.That(r.T95, Is.EqualTo(GdMathSnap(7 * ProfileTrial.Dt)));
            Assert.That(r.TStop, Is.EqualTo(-1.0));
            // 5 samples: slice(-13) clamps to 0 = all of them.
            r = ProfileTrial.Trial(new List<double> { 1, 2, 3, 4, 5 }, 0.0, new List<double> { 1.0, 0.2 });
            Assert.That(r.Steady, Is.EqualTo(3.0));
            Assert.That(r.TStop, Is.EqualTo(0.033));
        }

        [Test]
        public void TicksFollowTheFloatSum()
        {
            Assert.That(ProfileTrial.Ticks(0.0), Is.EqualTo(0));
            Assert.That(ProfileTrial.Ticks(ProfileTrial.Dt), Is.EqualTo(1));
            Assert.That(ProfileTrial.Ticks(0.5), Is.EqualTo(30).Or.EqualTo(31));
        }

        [Test]
        public void FaceOfAFlatZeroForwardIsZero() =>
            Assert.That(ProfileTrial.FaceDeg(new Vector3(0, 1, 0), new Vector3(1, 0, 0)), Is.EqualTo(0.0));

        static double GdMathSnap(double x) => SmuckoDome.Core.Gd.GdMath.Snapped(x, 0.001);
    }
}
