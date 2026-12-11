using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Entities;
using UnityEngine;
using CoreLooks = SmuckoDome.Core.Players.Looks;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// Rig part (a): the Kenney characters through glTFast (models/characters/*.glb, AssetSync -&gt; Resources). Every look
    /// loads with Godot's 20 clips; it's fitted like models.gd place (BODY_H tall times the build, bottom-centre at the
    /// feet); its rest skeleton matches what Godot read from the same file (climb_pose.gd's dims, in skeleton units);
    /// it faces the body's forward (Unity +Z) with its left on the body's left (Unity -X); PlayerAnim's clip crossfades
    /// in. PoseSheet logs every clip's skeleton at a few times (the sheet is drawn from it).
    /// </summary>
    public class CharacterRigTests
    {
        const double BodyH = 1.7;

        static CharacterRig Make(string look, out GameObject root)
        {
            root = new GameObject("rig_test");
            var rig = CharacterRig.Build(root.transform, look, BodyH);
            Assert.IsNotNull(rig, "the model loads: " + look);
            return rig!;
        }

        [Test]
        public void EveryLookLoadsWithItsClips()
        {
            var missing = new List<string>();
            foreach (var l in CoreLooks.List)
            {
                var rig = Make(l.Id, out var root);
                try
                {
                    Assert.IsNotNull(rig.Anim, l.Id + " has its animations");
                    foreach (var c in PlayerAnim.KenneyClips)
                        if (rig.Anim![c] == null)
                            missing.Add(l.Id + ":" + c);
                    // models.gd place: BODY_H tall (times the build), bottom on the feet, centred
                    var b = rig.RestBounds;
                    var bd = CoreLooks.BuildOf(l.Id);
                    Assert.AreEqual(BodyH * bd.Y, b.size.y * rig.Fit * bd.Y, 1e-4, l.Id + " height");
                    var bottom = rig.Holder.TransformPoint(rig.Model.localPosition + new Vector3(0, b.min.y * rig.Fit, 0));
                    Assert.AreEqual(-BodyH * 0.5, rig.Holder.localPosition.y, 1e-6);
                    Assert.AreEqual(0.0, rig.Model.localPosition.y + b.min.y * rig.Fit, 1e-5, l.Id + " feet on the holder");
                }
                finally
                {
                    Object.DestroyImmediate(root);
                }
            }
            Assert.IsEmpty(missing, "clips missing");
        }

        static Vector3 Sk(CharacterRig rig, string bone)
        {
            // skeleton units in the model's own space (Godot skeleton space, before the fit scale)
            var t = rig.Bone(bone)!;
            return rig.Model.InverseTransformPoint(t.position);
        }

        /// <summary>The rest skeleton against Godot's own reading of character-female-a.glb (climb_pose.gd _dims, the
        /// numbers ClimbPoseSolver carries) and the facing: toes ahead (+Z), the left leg on -X.</summary>
        [Test]
        public void RestSkeletonMatchesGodotAndFacesForward()
        {
            var rig = Make("character-female-a", out var root);
            try
            {
                Vector3 la = Sk(rig, "LeftArm"), lf = Sk(rig, "LeftForeArm"), lh = Sk(rig, "LeftHand");
                Vector3 lu = Sk(rig, "LeftUpLeg"), ll = Sk(rig, "LeftLeg"), lft = Sk(rig, "LeftFoot");
                Debug.Log(GdFormat.F("PCLAB rig_dims sh %.5f hip %.5f arm %.5f leg %.5f ax %.5f lx %.5f ankle %.5f",
                    (double)la.y, (double)lu.y, (double)((la - lf).magnitude + (lf - lh).magnitude), (double)((lu - ll).magnitude + (ll - lft).magnitude),
                    (double)Mathf.Abs(la.x), (double)Mathf.Abs(lu.x), (double)lft.y));
                Assert.AreEqual(ClimbPoseSolver.Sh, la.y, 1e-4, "shoulder height");
                Assert.AreEqual(ClimbPoseSolver.Hip, lu.y, 1e-4, "hip height");
                Assert.AreEqual(ClimbPoseSolver.Arm, (la - lf).magnitude + (lf - lh).magnitude, 1e-4, "arm length");
                Assert.AreEqual(ClimbPoseSolver.Leg, (lu - ll).magnitude + (ll - lft).magnitude, 1e-4, "leg length");
                Assert.AreEqual(ClimbPoseSolver.Ax, Mathf.Abs(la.x), 1e-4);
                Assert.AreEqual(ClimbPoseSolver.Ankle, lft.y, 1e-4);
                // facing, in the body's (holder's) space
                Vector3 toe = rig.Holder.InverseTransformPoint(rig.Bone("LeftToes")!.position);
                Vector3 foot = rig.Holder.InverseTransformPoint(rig.Bone("LeftFoot")!.position);
                Vector3 hipL = rig.Holder.InverseTransformPoint(rig.Bone("LeftUpLeg")!.position);
                Assert.Greater(toe.z, foot.z, "the toes point the body's forward (Unity +Z = Godot -Z)");
                Assert.Less(hipL.x, 0f, "the left leg is on the body's left (Unity -X)");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PlayerAnimDrivesTheClips()
        {
            var rig = Make("character-male-b", out var root);
            try
            {
                rig.Play("idle", 0.0);
                Assert.IsTrue(rig.Anim!.IsPlaying("idle"));
                rig.Play("walk", PlayerAnim.Blend);
                Assert.IsTrue(rig.Anim.IsPlaying("walk"), "crossfading in");
                Assert.AreEqual(WrapMode.Loop, rig.Anim["walk"].wrapMode, "walk loops (player.gd:2174)");
                Assert.AreEqual(WrapMode.ClampForever, rig.Anim["jump"].wrapMode, "jump plays once");
                rig.Play("no-such-clip", 0.15);   // (a clip the rig lacks changes nothing)
                Assert.IsTrue(rig.Anim.IsPlaying("walk"));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        static readonly string[] Joints = { "Hips", "Spine", "Chest", "UpperChest", "Neck", "Head",
            "LeftShoulder", "LeftArm", "LeftForeArm", "LeftHand", "RightShoulder", "RightArm", "RightForeArm", "RightHand",
            "LeftUpLeg", "LeftLeg", "LeftFoot", "LeftToes", "RightUpLeg", "RightLeg", "RightFoot", "RightToes" };

        /// <summary>The pose sheet, against Godot: every clip of character-female-a sampled at 0, 1/3 and 2/3 of its length;
        /// the joints in the body's space (metres, Unity axes), as PCLAB lines, each within 2 cm of where Godot 4 has it
        /// (Data/rig_poses_godot.txt: AnimationPlayer.seek on the same .glb, placed by models.gd).</summary>
        [Test]
        public void PoseSheet()
        {
            var rig = Make("character-female-a", out var root);
            var godot = new Dictionary<string, Dictionary<string, Vector3>>();
            foreach (var line in System.IO.File.ReadAllLines(System.IO.Path.Combine(Application.dataPath, "SmuckoDome", "Tests", "PlayMode", "Data", "rig_poses_godot.txt")))
            {
                if (line.StartsWith("#")) continue;
                var halves = line.Split(new[] { " | " }, 2, System.StringSplitOptions.None);
                var js = new Dictionary<string, Vector3>();
                foreach (var part in halves[1].Split(new[] { " | " }, System.StringSplitOptions.None))
                {
                    var w = part.Trim().Split(' ');
                    js[w[0]] = new Vector3(float.Parse(w[1], System.Globalization.CultureInfo.InvariantCulture), float.Parse(w[2], System.Globalization.CultureInfo.InvariantCulture), float.Parse(w[3], System.Globalization.CultureInfo.InvariantCulture));
                }
                godot[halves[0].Trim()] = js;
            }
            var off = new List<string>();
            float worst = 0f;
            try
            {
                foreach (var clip in PlayerAnim.KenneyClips)
                {
                    var st = rig.Anim![clip];
                    Assert.IsNotNull(st, clip);
                    foreach (double f in new[] { 0.0, 1.0 / 3.0, 2.0 / 3.0 })
                    {
                        st.clip.SampleAnimation(rig.Anim.gameObject, (float)(st.length * f));
                        var parts = new List<string>();
                        foreach (var j in Joints)
                        {
                            var p = rig.Holder.InverseTransformPoint(rig.Bone(j)!.position);
                            parts.Add(GdFormat.F("%s %.4f %.4f %.4f", j, (double)p.x, (double)p.y, (double)p.z));
                        }
                        Debug.Log(GdFormat.F("PCLAB rig_sheet %s %.2f | %s", clip, f, string.Join(" | ", parts)));
                        string key = GdFormat.F("%s %.2f", clip, f);
                        Assert.IsTrue(godot.ContainsKey(key), key);
                        foreach (var j in Joints)
                        {
                            var p = rig.Holder.InverseTransformPoint(rig.Bone(j)!.position);
                            float d = (p - godot[key][j]).magnitude;
                            worst = Mathf.Max(worst, d);
                            if (d > 0.02f)
                                off.Add(GdFormat.F("%s %s %.3f m", key, j, (double)d));
                        }
                    }
                }
                Debug.Log(GdFormat.F("PCLAB rig_vs_godot worst %.4f m over 60 poses x 22 joints", (double)worst));
                Assert.IsEmpty(off, "joints more than 2 cm from Godot's pose (legacy curves vs Godot's slerp: ~1 cm at most)");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
