using System;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Entities;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// P4-S-CLIMB-04: climb_pose.gd's maths against Godot. The wall and rope targets at five points of the cycle are what
    /// Godot 4 printed running climb_pose.gd's own _stroke / _wall_targets / _rope_targets (wall_d 0.5, t 0.7, speed 0.4, a
    /// rope at (0.2, _, 0.5) in skeleton space). Then the behaviour: the IK reaches, the hands hold still on the wall while
    /// the body passes them (only SLIP's share slides), hanging still settles both hands on, a kind switch blends, the
    /// mantle's hands sit on the ledge until you're over it, and skeleton space faces the body's forward.
    /// </summary>
    public class ClimbPoseTests
    {
        static readonly double[,] GodotWall =
        {
            { 0.0, 0.779999971, 3.203664303, 1.007260561, -0.479999989, 2.224100828, 1.007260561, 0.379999995, 0.245147392, 0.807260573, -0.379999995, 0.845147371, 0.807260573 },
            { 0.1, 0.720000029, 3.013664484, 1.007260561, -0.558222830, 2.322901011, 0.842680693, 0.415267110, 0.378081620, 0.630925000, -0.379999995, 0.725147367, 0.807260573 },
            { 0.3, 0.600000024, 2.633664370, 1.007260561, -0.750484526, 2.839700937, 0.740964770, 0.437063396, 0.748074174, 0.521943629, -0.379999995, 0.485147387, 0.807260573 },
            { 0.6, 0.558222830, 2.352464437, 0.842680693, -0.720000029, 2.984100819, 1.007260561, 0.379999995, 0.725147367, 0.807260573, -0.415267110, 0.378081620, 0.630925000 },
            { 0.85, 0.779921353, 2.998464346, 0.780735850, -0.569999993, 2.509100914, 1.007260561, 0.379999995, 0.425147384, 0.807260573, -0.428541034, 0.812629402, 0.564555466 }
        };
        static readonly double[,] GodotRope =
        {
            { 0.0, 0.250000000, 3.158882618, 0.439999998, 0.150000006, 2.208882570, 0.439999998, 0.159999996, 0.449444890, 0.423935443, 0.240000010, 0.449444890, 0.503935456 },
            { 0.1, 0.250000000, 2.968882561, 0.439999998, 0.150000006, 2.307682753, 0.322442949, 0.159999996, 0.665332139, 0.423935443, 0.240000010, 0.665332139, 0.503935456 },
            { 0.3, 0.250000000, 2.588882685, 0.439999998, 0.150000006, 2.824482679, 0.249788687, 0.159999996, 0.316019267, 0.423935443, 0.240000010, 0.316019267, 0.503935456 },
            { 0.6, 0.250000000, 2.307682753, 0.322442949, 0.150000006, 2.968882561, 0.439999998, 0.159999996, 0.665332139, 0.423935443, 0.240000010, 0.665332139, 0.503935456 },
            { 0.85, 0.250000000, 2.953682661, 0.278196603, 0.150000006, 2.493882656, 0.439999998, 0.159999996, 0.233557701, 0.423935443, 0.240000010, 0.233557701, 0.503935456 }
        };

        static ClimbPoseSolver Solver(double ph)
            => new ClimbPoseSolver { Kind = ClimbPoseSolver.Wall, WallD = 0.5, T = 0.7, Speed = 0.4, Phase = ph };

        static void Same(double[,] want, int row, Vec3[] got, string what)
        {
            for (int i = 0; i < 4; i++)
            {
                var w = new Vec3((float)want[row, 1 + i * 3], (float)want[row, 2 + i * 3], (float)want[row, 3 + i * 3]);
                Assert.Less((w - got[i]).Length(), 1e-4f, GdFormat.F("%s phase %s limb %d", what, want[row, 0].ToString("0.00"), (long)i));
            }
        }

        [Test]
        public void WallAndRopeTargetsMatchGodot()
        {
            for (int r = 0; r < GodotWall.GetLength(0); r++)
            {
                var s = Solver(GodotWall[r, 0]);
                Same(GodotWall, r, s.WallTargets(), "wall");
                s.Kind = ClimbPoseSolver.Rope;
                Same(GodotRope, r, s.RopeTargets(new Vec3(0.2f, 0f, 0.5f)), "rope");
            }
        }

        [Test]
        public void Stroke()
        {
            Assert.AreEqual((1.0, 0.0), ClimbPoseSolver.StrokeAt(0.0));
            Assert.AreEqual(0.5, ClimbPoseSolver.StrokeAt(0.25).H, 1e-9);
            Assert.AreEqual(0.5, ClimbPoseSolver.StrokeAt(0.75).H, 1e-9);
            Assert.AreEqual(1.0, ClimbPoseSolver.StrokeAt(0.75).Lift, 1e-9);
            Assert.AreEqual(ClimbPoseSolver.StrokeAt(0.3).H, ClimbPoseSolver.StrokeAt(-0.7).H, 1e-9, "fposmod");
        }

        [Test]
        public void IkReachesAndKeepsBoneLengths()
        {
            var a = new Vec3(0.34f, 2.36f, 0f);
            double l1 = ClimbPoseSolver.UpperArm, l2 = ClimbPoseSolver.Arm - ClimbPoseSolver.UpperArm;
            var t = new Vec3(0.6f, 2.9f, 0.6f);
            var (j, e) = ClimbPoseSolver.Ik(a, l1, l2, t, new Vec3(1f, -0.8f, -0.4f));
            Assert.Less((e - t).Length(), 1e-4f, "reachable: the hand is on the target");
            Assert.AreEqual(l1, (j - a).Length(), 1e-4);
            Assert.AreEqual(l2, (e - j).Length(), 1e-4);
            Assert.Greater(j.X - (a.X + e.X) * 0.5f, 0f, "the elbow bends out toward the pole");
            var far = new Vec3(0.34f, 5f, 0f);
            var (_, e2) = ClimbPoseSolver.Ik(a, l1, l2, far, Vec3.UnitX);
            Assert.AreEqual((l1 + l2) * 0.995, (e2 - a).Length(), 1e-4, "out of reach: a straight arm toward it");
        }

        /// <summary>Climbing a wall at 1 m/s: a hand in its holding half stays put on the wall but for SLIP's share (the
        /// body passes it), and the cycle advances by the travel (the same on every screen).</summary>
        [Test]
        public void HandsHoldWhileTheBodyRises()
        {
            var s = new ClimbPoseSolver { Kind = ClimbPoseSolver.Wall, Influence = 1.0 };
            var rot = Quat.Identity;
            Vec3? last = null;
            var pos = new Vec3(0, 2, 0);
            Func<Vec3, Vec3> toSkel = w => ClimbPoseSolver.ToSkel(w, pos - new Vec3(0, 0.85f, 0), rot);
            s.Frame(1 / 60.0, true, pos, toSkel, ref last);
            s.Phase = 0.02;   // the left hand just took its hold
            var r0 = s.Frame(1 / 60.0, true, pos, toSkel, ref last)!.Value;
            var w0 = ClimbPoseSolver.FromSkel(r0.Targets[0], pos - new Vec3(0, 0.85f, 0), rot);
            double ph0 = s.Phase;
            for (int i = 0; i < 12; i++)
            {
                pos += new Vec3(0, 1f / 60f, 0);
                s.Frame(1 / 60.0, true, pos, toSkel, ref last);
            }
            var r1 = s.Frame(1 / 60.0, true, pos, toSkel, ref last)!.Value;
            var w1 = ClimbPoseSolver.FromSkel(r1.Targets[0], pos - new Vec3(0, 0.85f, 0), rot);
            double rose = 0.2;
            Assert.AreEqual(rose / (2 * ClimbPoseSolver.Stroke * ClimbPoseSolver.Su * ClimbPoseSolver.Slip), s.Phase - ph0, 0.03, "phase by the travel (less the settle pull of the first frames, before the smoothed speed passes 0.3)");
            Assert.Less(Math.Abs(w1.Y - w0.Y), rose * 0.4, "the hand holds (only SLIP's third slides)");
            Assert.Greater(s.Speed, 0.5);
            Debug.Log(GdFormat.F("PCLAB climb_pose hold rose %.2f hand moved %.3f phase %.3f", rose, (double)(w1.Y - w0.Y), s.Phase - ph0));
        }

        [Test]
        public void HangingStillSettlesBothHandsOn()
        {
            var s = new ClimbPoseSolver { Kind = ClimbPoseSolver.Wall, Influence = 1.0, Phase = 0.37 };
            Vec3? last = null;
            var pos = new Vec3(0, 2, 0);
            for (int i = 0; i < 120; i++)
                s.Frame(1 / 60.0, true, pos, w => w, ref last);
            Assert.AreEqual(0.5, s.Phase, 1e-6, "to the nearest half (both hands on)");
        }

        [Test]
        public void KindSwitchBlendsAndLettingGoFades()
        {
            var s = new ClimbPoseSolver { Kind = ClimbPoseSolver.Wall, Influence = 1.0 };
            Vec3? last = null;
            var pos = new Vec3(0, 2, 0);
            var wall = s.Frame(1 / 60.0, true, pos, w => w, ref last)!.Value.Targets;
            s.SetKind(ClimbPoseSolver.Rope);
            Assert.AreEqual(0.0, s.Sw);
            var first = s.Frame(1 / 60.0, true, pos, w => new Vec3(0.2f, 0, 0.5f), ref last)!.Value.Targets;
            Assert.Less((first[0] - wall[0]).Length(), (s.RopeTargets(new Vec3(0.2f, 0, 0.5f))[0] - wall[0]).Length(), "starts from the wall pose");
            int frames = 0;
            while (s.Frame(1 / 60.0, false, pos, w => w, ref last) != null && frames < 60)
                frames++;
            Assert.AreEqual(0.0, s.Influence);
            Assert.AreEqual((int)Math.Ceiling(ClimbPoseSolver.BlendT * 60) - 1, frames, 1, "fades over BLEND_T");
        }

        /// <summary>Mantle: hands where _start_mantle put them (on the ledge) until you're over the top, then down at your
        /// sides; the left knee comes up toward the ledge as it nears your feet.</summary>
        [Test]
        public void MantleHandsOnTheLedge()
        {
            var s = new ClimbPoseSolver { Kind = ClimbPoseSolver.Mantle, Influence = 1.0, LedgeY = 2.0, Edge = new Vec3(0, 2, -0.5f), Fwd = new Vec3(0, 0, -1) };
            s.Hands = new[] { new Vec3(-0.2f, 2.04f, -0.6f), new Vec3(0.2f, 2.04f, -0.6f) };
            var rot = Quat.Identity;
            Func<Vec3, Vec3> sk(Vec3 p) => w => ClimbPoseSolver.ToSkel(w, p - new Vec3(0, 0.85f, 0), rot);
            var low = new Vec3(0, 1.5f, 0);
            var t = s.MantleTargets(sk(low), low);
            Assert.Less((ClimbPoseSolver.FromSkel(t[0], low - new Vec3(0, 0.85f, 0), rot) - s.Hands[0]).Length(), 1e-4f, "left hand on its spot");
            Assert.Greater(t[0].X, 0f, "the left hand is on the rig's left (+x)");
            Assert.Greater(t[0].Z, 0f, "and ahead (+z: the body's forward)");
            var over = new Vec3(0, 3.0f, -1.1f);
            var t2 = s.MantleTargets(sk(over), over);
            Assert.AreEqual(ClimbPoseSolver.Sh - 0.95, t2[0].Y, 1e-4, "arms down at the sides once over");
            Assert.AreEqual(ClimbPoseSolver.Ankle, t2[2].Y, 1e-4, "standing on it");
        }

        [Test]
        public void SkeletonSpaceFacesForward()
        {
            var feet = new Vec3(3, 1, 4);
            var yaw = Quat.CreateFromAxisAngle(Vec3.UnitY, (float)(Math.PI / 2));   // facing -X
            var fwd = ClimbPoseSolver.ToSkel(feet + new Vec3(-1, 0, 0) * (float)ClimbPoseSolver.Su, feet, yaw);
            Assert.Less((fwd - new Vec3(0, 0, 1)).Length(), 1e-5f);
            var p = new Vec3(0.3f, 1.2f, -0.4f);
            Assert.Less((ClimbPoseSolver.ToSkel(ClimbPoseSolver.FromSkel(p, feet, yaw), feet, yaw) - p).Length(), 1e-5f);
        }

        /// <summary>The pose sheet (the card's screenshot, drawn from the solver while the Unity body has no rig): every
        /// limb's root / joint / end in skeleton space for the wall and rope cycles and a mantle's stages, as PCLAB lines.</summary>
        [Test]
        public void PoseSheet()
        {
            void Dump(string tag, ClimbPoseSolver s, Vec3[] t)
            {
                var parts = new System.Collections.Generic.List<string>();
                for (int i = 0; i < 4; i++)
                {
                    var r = ClimbPoseSolver.Roots[i];
                    var (j, e) = ClimbPoseSolver.Ik(r, ClimbPoseSolver.L1(i), ClimbPoseSolver.L2(i), t[i], s.Pole(i));
                    foreach (var v in new[] { r, j, e })
                        parts.Add(GdFormat.F("%.4f %.4f %.4f", (double)v.X, (double)v.Y, (double)v.Z));
                }
                Debug.Log("PCLAB climb_sheet " + tag + " | " + string.Join(" | ", parts));
            }
            foreach (double ph in new[] { 0.0, 0.25, 0.5, 0.75 })
            {
                var s = Solver(ph);
                Dump("wall_" + ph.ToString("0.00"), s, s.WallTargets());
                s.Kind = ClimbPoseSolver.Rope;
                Dump("rope_" + ph.ToString("0.00"), s, s.RopeTargets(new Vec3(0f, 0f, 0.45f)));
            }
            var m = new ClimbPoseSolver { Kind = ClimbPoseSolver.Mantle, LedgeY = 2.0, Edge = new Vec3(0, 2, -0.5f), Fwd = new Vec3(0, 0, -1), T = 0.3 };
            m.Hands = new[] { new Vec3(-0.2f, 2.04f, -0.6f), new Vec3(0.2f, 2.04f, -0.6f) };
            foreach (var (tag, p) in new[] { ("mantle_hang", new Vec3(0, 1.3f, 0)), ("mantle_press", new Vec3(0, 2.2f, -0.2f)), ("mantle_knee", new Vec3(0, 2.6f, -0.45f)), ("mantle_up", new Vec3(0, 3.0f, -1.0f)) })
                Dump(tag, m, m.MantleTargets(w => ClimbPoseSolver.ToSkel(w, p - new Vec3(0, 0.85f, 0), Quat.Identity), p));
        }
    }
}
