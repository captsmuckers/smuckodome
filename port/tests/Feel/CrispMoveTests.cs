// scripts/entities/player.gd _crisp_push / _pk_air -> port/core/Feel/CrispMove.cs, against golden/snap/crisp and
// golden/snap/pk_air (tools/port_export/snap.gd runs the real player.gd methods). _pk_vertical and _jump's take-off
// speed need a live RigidBody in Godot: hand cases from the formulas (player.gd:876-879, 1026-1053).
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Feel;
using SmuckoDome.Core.Tests.Harness;
using static SmuckoDome.Core.Tests.Net.SnapshotTests;

namespace SmuckoDome.Core.Tests.Feel
{
    public class CrispMoveTests
    {
        [Test]
        public void Crisp() => Golden.Run("snap", "crisp", item =>
        {
            var pf = Profiles.MoveOf(item.In.Str("profile"));
            double mass = item.In.Double("mass");
            var st = CrispState.Fresh;
            var outs = new List<object>();
            foreach (var s in item.In.List("steps"))
            {
                var mv = V3(s[0]);
                var hv = V3(s[1]);
                double spd = s[2].GetDouble();
                double dt = s[3].GetDouble();
                bool cont = s[4].GetBoolean();
                long frame = cont ? st.Frame + 1 : st.Frame + 10;
                var nv = CrispMove.Push(mv, hv, spd, pf, dt, frame, ref st);
                outs.Add(new object[] { A(CrispMove.ForceFor(nv, hv, mass, dt)), A(st.Own), A(st.Nv), A(st.Dv) });
            }
            return outs;
        }, Tol.Float32);

        [Test]
        public void PkAir() => Golden.Run("snap", "pk_air", item =>
        {
            var pf = Profiles.MoveOf(item.In.Str("profile"));
            var hv = V3(item.In.Get("hv"));
            double dt = item.In.Double("dt");
            var nv = CrispMove.Air(V3(item.In.Get("mv")), hv, item.In.Double("walk"), item.In.Double("air_cap"), pf, dt);
            return A(CrispMove.ForceFor(nv, hv, item.In.Double("mass"), dt));
        }, Tol.Float32);

        [Test]
        public void VerticalHandCases()
        {
            const double g = 9.8, dt = 1.0 / 60.0;
            bool rise = true;
            // rising, jump held: x1.7 gravity (player.gd:1043)
            Assert.AreEqual(7.0 - g * 1.7 * dt, CrispMove.Vertical(7.0, true, false, g, dt, ref rise), 1e-12);
            Assert.IsTrue(rise);
            // let go while rising fast: cut to 2.0, then x1.7 (player.gd:1031-1035)
            Assert.AreEqual(2.0 - g * 1.7 * dt, CrispMove.Vertical(6.0, false, false, g, dt, ref rise), 1e-12);
            Assert.IsFalse(rise);
            // apex hang with jump held (|vy| < 0.8): x1.0
            Assert.AreEqual(0.5 - g * dt, CrispMove.Vertical(0.5, true, false, g, dt, ref rise), 1e-12);
            // falling: x2.4, capped at -15
            Assert.AreEqual(-3.0 - g * 2.4 * dt, CrispMove.Vertical(-3.0, false, false, g, dt, ref rise), 1e-12);
            Assert.AreEqual(-15.0, CrispMove.Vertical(-14.99, false, false, g, dt, ref rise), 1e-12);
            // on the ground, not rising: plain gravity (the engine's)
            Assert.AreEqual(-g * dt, CrispMove.Vertical(0.0, false, true, g, dt, ref rise), 1e-12);
            // gravity_scale 0: no change in the air
            rise = false;
            Assert.AreEqual(3.0, CrispMove.Vertical(3.0, false, false, 0.0, dt, ref rise), 1e-12);
        }

        [Test]
        public void JumpSpeed()
        {
            var party = Profiles.MoveOf("party");
            Assert.AreEqual(7.0, CrispMove.JumpSpeed(0.0, party), 1e-12);
            Assert.AreEqual(7.3, CrispMove.JumpSpeed(5.5 * 1.45, party), 1e-12);
            Assert.AreEqual(7.15, CrispMove.JumpSpeed(5.5 * 1.225, party), 1e-9);
        }

        [Test]
        public void PlatformerReachesWalkInTFull()
        {
            // The profile lab's crisp check (profile_lab.gd:177): from standing, 95 % of walk speed within t_full + 2 ticks.
            var pf = Profiles.MoveOf("platformer");
            var st = CrispState.Fresh;
            var hv = Vector3.Zero;
            double dt = 1.0 / 60.0;
            int ticks = 0;
            for (long f = 1; f < 100; f++)
            {
                hv = CrispMove.Push(new Vector3(1, 0, 0), hv, pf.Walk, pf, dt, f, ref st);
                ticks++;
                if (hv.X >= 0.95 * pf.Walk)
                    break;
            }
            Assert.LessOrEqual(ticks * dt, pf.TFull + 0.034);
        }
    }
}
