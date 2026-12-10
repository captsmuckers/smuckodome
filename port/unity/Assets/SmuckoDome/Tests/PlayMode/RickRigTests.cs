using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Modes.BigRick;
using UnityEngine;
using UnityEngine.TestTools;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// P4-BR-15: Rick's rig (Modes/BigRick/RickRig.cs) against the real Godot rig (games/big_rick/rick.gd, Kenney skeleton).
    /// For every pose, as the boss_mouth_reach lab does (game.gd:2297-2305): a settled idle, then the pose for 150 steps
    /// at 1/60. The mouth must be within 0.35 m of Godot's own sample at that moment (<see cref="GodotSettled"/>: the clip
    /// and the drunk sway move it up to ~0.3 m, which the table's mean leaves out) and inside Godot's 4 s min / max
    /// height band (+/- 0.05 m); after 240 more steps every point equals the table. Then the frame: yaw 90 deg turns +Z
    /// into +X, the hiccup hop lifts the mouth, the rent prop's state bits round-trip, the capsule collider matches
    /// rick.gd's (r 1.45, h 5, centre (0, 2.5, 0.2)).
    /// </summary>
    public class RickRigTests
    {
        /// <summary>GENERATED from big_rick_poses.json "settled".mouth (Godot, 150 steps into the pose).</summary>
        static readonly Dictionary<string, Vec3> GodotSettled = new Dictionary<string, Vec3>
        {
            ["idle"] = new Vec3(-0.1622f, 3.3701f, 3.4723f),
            ["walk"] = new Vec3(-0.1616f, 3.4654f, 3.3546f),
            ["swat_tell"] = new Vec3(-0.3483f, 6.4595f, 1.9354f),
            ["swat"] = new Vec3(-0.4805f, 6.2604f, 2.5606f),
            ["burp_tell"] = new Vec3(-0.205f, 6.5548f, 2.0342f),
            ["burp"] = new Vec3(-0.2408f, 6.1609f, 2.8008f),
            ["laugh"] = new Vec3(-0.0207f, 3.4588f, 4.0902f),
            ["stomp_tell"] = new Vec3(0.415f, 6.2649f, 2.3193f),
            ["stomp"] = new Vec3(-0.3097f, 6.2352f, 4.1328f),
            ["grab_tell"] = new Vec3(0.4377f, 2.6663f, 2.3467f),
            ["lift"] = new Vec3(0.1296f, 3.9611f, 4.1678f),
            ["chew"] = new Vec3(-0.1922f, 3.3519f, 3.4569f),
            ["spit"] = new Vec3(-0.3757f, 5.5552f, 3.2889f),
            ["tipped"] = new Vec3(-0.115f, 2.696f, 2.8693f),
            ["chug"] = new Vec3(-0.2997f, 4.3952f, 4.0808f),
            ["flop_tell"] = new Vec3(-0.2802f, 5.3487f, 3.6656f),
            ["flop_lie"] = new Vec3(-0.2295f, -0.9963f, 6.6757f),
            ["run"] = new Vec3(-0.2506f, 6.0253f, 3.3194f),
            ["cannon_air"] = new Vec3(-0.1306f, 5.7986f, 1.9432f),
            ["pool_sit"] = new Vec3(-0.1293f, 3.8364f, 2.4521f),
            ["finale"] = new Vec3(-0.1324f, 3.3564f, 2.3365f),
            ["out"] = new Vec3(-0.1923f, 2.0761f, -8.5538f),
            ["party"] = new Vec3(-0.2094f, 6.1013f, 2.6894f),
        };

        /// <summary>GENERATED from big_rick_poses.json mouth min.y / max.y over the 4 s after.</summary>
        static readonly Dictionary<string, (double Lo, double Hi)> GodotBand = new Dictionary<string, (double, double)>
        {
            ["idle"] = (3.3335, 3.3843),
            ["walk"] = (3.3634, 3.9428),
            ["swat_tell"] = (6.4027, 6.4656),
            ["swat"] = (6.2134, 6.2652),
            ["burp_tell"] = (6.5316, 6.5564),
            ["burp"] = (6.1277, 6.1729),
            ["laugh"] = (3.402, 3.7548),
            ["stomp_tell"] = (6.2378, 6.2676),
            ["stomp"] = (6.2266, 6.2355),
            ["grab_tell"] = (2.6635, 2.6784),
            ["lift"] = (3.8669, 3.96),
            ["chew"] = (3.3334, 3.3847),
            ["spit"] = (5.5476, 5.5555),
            ["tipped"] = (2.6776, 2.7188),
            ["chug"] = (4.3236, 4.4285),
            ["flop_tell"] = (5.2974, 5.3711),
            ["flop_lie"] = (-1.0611, -0.919),
            ["run"] = (5.8885, 6.0592),
            ["cannon_air"] = (5.7969, 5.8014),
            ["pool_sit"] = (3.8187, 3.8601),
            ["finale"] = (3.3192, 3.3597),
            ["out"] = (2.0748, 2.0863),
            ["party"] = (6.0989, 6.3293),
        };

        [UnityTest]
        public IEnumerator RigMatchesGodotPoses()
        {
            var root = new GameObject("rick_test");
            try
            {
                double worst = 0.0;
                string worstPose = "";
                var lines = new List<string>();
                foreach (var n in RickPoseTable.PoseNames)
                {
                    var r = RickRig.Create(root.transform, true, Vec3.Zero);
                    r.Pose = "idle";
                    for (int k = 0; k < 150; k++) r.Step(1.0 / 60.0);
                    r.Pose = n;
                    for (int k = 0; k < 150; k++) r.Step(1.0 / 60.0);
                    var m = r.MouthWorld();
                    double off = Vec3.Distance(m, GodotSettled[n]);
                    if (off > worst) { worst = off; worstPose = n; }
                    lines.Add(GdFormat.F("%s %.2f", n, off));
                    Assert.Less(off, 0.35, n + ": the mouth 150 steps into the pose vs Godot's");
                    var band = GodotBand[n];
                    Assert.GreaterOrEqual(m.Y, band.Lo - 0.05, n + ": mouth height in Godot's band");
                    Assert.LessOrEqual(m.Y, band.Hi + 0.05, n + ": mouth height in Godot's band");
                    for (int k = 0; k < 240; k++) r.Step(1.0 / 60.0);
                    var p = RickPoseTable.Get(n);
                    Assert.Less(Vec3.Distance(r.MouthWorld(), p.Mouth), 0.001f, n + " mouth = table");
                    Assert.Less(Vec3.Distance(r.HeadWorld(), p.Head), 0.001f, n + " head = table");
                    Assert.Less(Vec3.Distance(r.HandWorld(), p.Hand), 0.001f, n + " hand = table");
                    Assert.Less(Vec3.Distance(r.LapWorld(), new Vec3(p.Lap.X, 0, p.Lap.Z)), 0.001f, n + " lap = table");
                    UnityEngine.Object.Destroy(r.gameObject);
                    yield return null;
                }
                // The frame: yaw 90 deg (+Z -> +X), placed at (5, 0, -3); the hop lifts the mouth.
                var t = RickRig.Create(root.transform, false, new Vec3(5, 0, -3));
                t.Yaw = Math.PI / 2.0;
                for (int k = 0; k < 600; k++) t.Step(1.0 / 60.0);
                var idle = RickPoseTable.Get("idle").Mouth;
                var mw = t.MouthWorld();
                var want = new Vec3(5 + idle.Z, idle.Y, -3 - idle.X);
                Assert.Less(Vec3.Distance(mw, want), 0.001f, "yaw 90: +Z turns into +X");
                Assert.Less(Vec3.Distance(t.Forward(), new Vec3(1, 0, 0)), 0.001f, "forward at yaw 90");
                t.Hop = 0.5;
                Assert.AreEqual(mw.Y + 0.5f, t.MouthWorld().Y, 0.001f, "the hop lifts the mouth");
                int st = RickRig.State("chug", 6);
                var f = RickRig.Create(root.transform, false, Vec3.Zero);
                f.FollowState(st);
                Assert.AreEqual("chug", f.Pose);
                Assert.AreEqual(6, f.Restart);
                Assert.AreEqual(14, RickRig.PoseId("chug"));
                Assert.AreEqual(0.3, RickRig.PoseMouth("chug"), 1e-9);
                Assert.AreEqual("idle", RickRig.PoseName(99));
                Assert.AreEqual(1.45f, t.Body.radius, 1e-6f);
                Assert.AreEqual(5.0f, t.Body.height, 1e-6f);
                Assert.Less(Vector3.Distance(t.Body.center, new Vector3(0, 2.5f, -0.2f)), 1e-6f, "capsule centre (Godot (0, 2.5, 0.2))");
                Debug.Log(GdFormat.F("PCLAB rick_rig: 23 poses, worst mouth vs Godot at 150 steps %.3f m (%s); ", worst, worstPose) + string.Join(", ", lines));
            }
            finally
            {
                UnityEngine.Object.Destroy(root);
            }
        }
    }
}
