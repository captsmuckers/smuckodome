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

        /// <summary>Rig part (c): climb_pose.gd's IK on the real bones (RigIk). The solver's wall targets (wall 0.42 m and
        /// wall_0.00) go onto character-female-a's skeleton: each hand and foot reaches its target within 1 cm when it's
        /// within reach, else stops at Godot's clamp (0.995 x the limb); elbows bend toward their pole; the toes point into
        /// the wall; half influence lands between the animation and the pose. The PCLAB line is the reach check Godot's
        /// climb sheet asked about: how far each limb falls short at wall_0.00.</summary>
        [Test]
        public void ClimbIkOnRealBones()
        {
            var rig = Make("character-female-a", out var root);
            try
            {
                string[,] limbs = { { "LeftArm", "LeftForeArm", "LeftHand" }, { "RightArm", "RightForeArm", "RightHand" },
                    { "LeftUpLeg", "LeftLeg", "LeftFoot" }, { "RightUpLeg", "RightLeg", "RightFoot" } };
                var rest = new Dictionary<string, Quaternion>();
                foreach (var n in RigIk.Bones)
                    rest[n] = rig.Bone(n)!.localRotation;
                void Reset()
                {
                    foreach (var kv in rest)
                        rig.Bone(kv.Key)!.localRotation = kv.Value;
                }
                var report = new List<string>();
                int clamped = 0;
                foreach (double wall in new[] { 0.42, 0.0 })
                foreach (double phase in new[] { 0.0, 0.25, 0.5, 0.75 })
                {
                    Reset();
                    var S = new ClimbPoseSolver { Kind = ClimbPoseSolver.Wall, WallD = wall, Phase = phase };
                    var T = S.WallTargets();
                    // the reach each limb has, before the pose (rest lengths)
                    var reach = new float[4];
                    var rootsW = new Vector3[4];
                    for (int i = 0; i < 4; i++)
                    {
                        Vector3 a = rig.Bone(limbs[i, 0])!.position, b = rig.Bone(limbs[i, 1])!.position, c = rig.Bone(limbs[i, 2])!.position;
                        reach[i] = ((b - a).magnitude + (c - b).magnitude) * 0.995f;
                        rootsW[i] = a;
                    }
                    RigIk.Apply(rig, T, ClimbPoseSolver.Wall, phase, 0.0, 0.0, 0.0, 0.0, 1.0);
                    var shorts = new List<string>();
                    for (int i = 0; i < 4; i++)
                    {
                        var end = rig.Bone(limbs[i, 2])!.position;
                        rootsW[i] = rig.Bone(limbs[i, 0])!.position;   // (the spins moved the shoulders / hips: the reach is from where they are now)
                        var tgt = RigIk.ToWorld(rig, T[i]);
                        float want = (tgt - rootsW[i]).magnitude;
                        if (want <= reach[i])
                            Assert.Less((end - tgt).magnitude, 0.01f, "limb " + i + " reaches its target at wall " + wall);
                        else
                        {
                            clamped++;
                            Assert.AreEqual(reach[i], (end - rootsW[i]).magnitude, 0.001f, "limb " + i + " stops at Godot's clamp (0.995 x the limb), toward the target");
                            Assert.Greater(Vector3.Dot((end - rootsW[i]).normalized, (tgt - rootsW[i]).normalized), 0.999f);
                        }
                        shorts.Add(GdFormat.F("%.1f", (double)Mathf.Max(0f, want - reach[i]) * 100.0));
                    }
                    // skeleton +x is the character's left: the left hand (and its target) on the body's left (Unity -X in
                    // the holder's space, as the rest skeleton's left leg)
                    Assert.Less(rig.Holder.InverseTransformPoint(rig.Bone("LeftHand")!.position).x, 0f, "the left hand on the left");
                    Assert.Greater(rig.Holder.InverseTransformPoint(rig.Bone("RightHand")!.position).x, 0f, "the right hand on the right");
                    // elbows toward their pole (out and down); toes into the wall
                    var la = rig.Bone("LeftArm")!.position;
                    var lh = rig.Bone("LeftHand")!.position;
                    var le = rig.Bone("LeftForeArm")!.position;
                    var axis = (lh - la).normalized;
                    var bend = (le - la) - axis * Vector3.Dot(le - la, axis);
                    var pole = RigIk.Dir(rig, new System.Numerics.Vector3(1.0f, -0.8f, -0.4f));
                    pole -= axis * Vector3.Dot(pole, axis);
                    Assert.Greater(Vector3.Dot(bend.normalized, pole.normalized), 0.9f, "the left elbow bends toward its pole");
                    var toes = (rig.Bone("LeftToes")!.position - rig.Bone("LeftFoot")!.position).normalized;
                    Assert.Greater(Vector3.Dot(toes, RigIk.Dir(rig, new System.Numerics.Vector3(0, -0.35f, 1.0f))), 0.999f, "toes into the wall, a bit down");
                    report.Add(GdFormat.F("wall %.2f ph %.2f short_cm [%s]", wall, phase, string.Join(", ", shorts)));
                }
                Assert.Greater(clamped, 0, "some limb reached past its length (the top of the stroke): the clamp was checked");
                // the reach check over a whole stroke: each limb's worst shortfall (cm) at wall 0.42 and wall_0.00
                foreach (double wall in new[] { 0.42, 0.0 })
                {
                    Reset();
                    var worst = new double[4];
                    var reachR = new float[4];
                    var rootR = new Vector3[4];
                    for (int i = 0; i < 4; i++)
                    {
                        Vector3 a0 = rig.Bone(limbs[i, 0])!.position, b0 = rig.Bone(limbs[i, 1])!.position, c0 = rig.Bone(limbs[i, 2])!.position;
                        reachR[i] = ((b0 - a0).magnitude + (c0 - b0).magnitude) * 0.995f;
                        rootR[i] = a0;
                    }
                    for (int k = 0; k < 16; k++)
                    {
                        var Sk2 = new ClimbPoseSolver { Kind = ClimbPoseSolver.Wall, WallD = wall, Phase = k / 16.0 };
                        var Tk = Sk2.WallTargets();
                        for (int i = 0; i < 4; i++)
                            worst[i] = System.Math.Max(worst[i], ((RigIk.ToWorld(rig, Tk[i]) - rootR[i]).magnitude - reachR[i]) * 100.0);
                    }
                    report.Add(GdFormat.F("stroke wall %.2f worst_short_cm [%.1f, %.1f, %.1f, %.1f]", wall, System.Math.Max(0, worst[0]), System.Math.Max(0, worst[1]), System.Math.Max(0, worst[2]), System.Math.Max(0, worst[3])));
                }
                // half influence: between the animation's pose (here the rest) and the IK
                Reset();
                var S2 = new ClimbPoseSolver { Kind = ClimbPoseSolver.Wall, WallD = 0.42, Phase = 0.25 };
                var T2 = S2.WallTargets();
                var hand0 = rig.Bone("LeftHand")!.position;
                RigIk.Apply(rig, T2, ClimbPoseSolver.Wall, 0.25, 0.0, 0.0, 0.0, 0.0, 1.0);
                var hand1 = rig.Bone("LeftHand")!.position;
                Reset();
                RigIk.Apply(rig, T2, ClimbPoseSolver.Wall, 0.25, 0.0, 0.0, 0.0, 0.0, 0.5);
                var handH = rig.Bone("LeftHand")!.position;
                float f = Vector3.Dot(handH - hand0, hand1 - hand0) / (hand1 - hand0).sqrMagnitude;
                Assert.That(f, Is.InRange(0.2f, 0.8f), "half influence: the hand partway");
                Debug.Log("PCLAB rig_climb_ik " + string.Join(" | ", report) + GdFormat.F(" | half_influence %.2f", (double)f));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>Rig part (c): Paintball's two-handed hold (pb_grip.gd) and BIG HEAD (paintball.gd _scale_head) on the real
        /// bones. The gun sits off the right shoulder along the aim (Godot's SEAT, recomputed here), the right hand on its
        /// grip and the left on the foregrip (within 1 cm, or at the 0.999 clamp toward it), the pitch clamped to 55
        /// degrees; the head eases to 2.6x at 4 a second and back.</summary>
        [Test]
        public void PbGripOnRealBones()
        {
            var rig = Make("character-male-b", out var root);
            try
            {
                var gun = new GameObject("gun").transform;
                gun.SetParent(root.transform, false);
                var fwd = new System.Numerics.Vector3(0, 0, -1);   // (the body's facing, Godot space: the holder isn't turned)
                var res = new List<string>();
                foreach (var (kind, pitch) in new[] { ("marker", 0.2), ("slugger", -0.3), ("splatter", 1.5) })
                {
                    var sh = rig.Bone("RightArm")!.position;
                    float ReachOf(string s) => ((rig.Bone(s + "ForeArm")!.position - rig.Bone(s + "Arm")!.position).magnitude
                        + (rig.Bone(s + "Hand")!.position - rig.Bone(s + "ForeArm")!.position).magnitude) * 0.999f;
                    float reachR = ReachOf("Right"), reachL = ReachOf("Left");
                    var r = SmuckoDome.Modes.Paintball.PbGrip.Apply(rig, gun, fwd, pitch, kind)!.Value;
                    double p = System.Math.Clamp(pitch, -55.0 * System.Math.PI / 180.0, 55.0 * System.Math.PI / 180.0);
                    var dir = new Vector3(0, (float)System.Math.Sin(p), (float)System.Math.Cos(p));   // (Unity: forward +Z)
                    var right = new Vector3(1, 0, 0);   // (the body's right, Unity +X)
                    var seat = SmuckoDome.Modes.Paintball.PbGrip.Seat;
                    var at = sh + right * seat.X + Vector3.up * seat.Y + dir * seat.Z;
                    Assert.Less((gun.position - at).magnitude, 0.001f, kind + ": the gun off the right shoulder along the aim");
                    Assert.Greater(Vector3.Dot(gun.forward, dir), 0.9999f, kind + ": pointing where you aim");
                    var hold = SmuckoDome.Modes.Paintball.PbGrip.HoldOf(kind);
                    Vector3 W(System.Numerics.Vector3 l) => gun.TransformPoint(new Vector3(l.X, l.Y, -l.Z));   // (gun-local Godot, -Z the barrel)
                    float eR = 0f, eL = 0f;
                    foreach (var (side, tgt, reach) in new[] { ("Right", W(hold.Grip), reachR), ("Left", W(hold.Fore), reachL) })
                    {
                        var a0 = rig.Bone(side + "Arm")!.position;
                        var end = rig.Bone(side + "Hand")!.position;
                        float want = (tgt - a0).magnitude, err = (end - tgt).magnitude;
                        if (want <= reach)
                            Assert.Less(err, 0.01f, kind + ": the " + side + " hand on its grip");
                        else
                        {
                            Assert.AreEqual(reach, (end - a0).magnitude, 0.002f, kind + ": the " + side + " arm at full stretch toward its grip (pb_grip's 0.999 clamp)");
                            Assert.Greater(Vector3.Dot((end - a0).normalized, (tgt - a0).normalized), 0.999f);
                        }
                        if (side == "Right") eR = Mathf.Max(0f, want - reach); else eL = Mathf.Max(0f, want - reach);
                    }
                    res.Add(GdFormat.F("%s p %.2f right_short_cm %.1f left_short_cm %.1f", kind, p, (double)eR * 100.0, (double)eL * 100.0));
                }
                // pb_grip.gd HOLD, per weapon (gun-local, -Z the barrel)
                Assert.AreEqual(new System.Numerics.Vector3(0, -0.12f, 0.15f), SmuckoDome.Modes.Paintball.PbGrip.HoldOf("slugger").Grip);
                Assert.AreEqual(new System.Numerics.Vector3(0, -0.09f, -0.24f), SmuckoDome.Modes.Paintball.PbGrip.HoldOf("slugger").Fore);
                Assert.AreEqual(new System.Numerics.Vector3(0, -0.12f, 0.12f), SmuckoDome.Modes.Paintball.PbGrip.HoldOf("splatter").Grip);
                Assert.AreEqual(new System.Numerics.Vector3(0, -0.1f, -0.17f), SmuckoDome.Modes.Paintball.PbGrip.HoldOf("splatter").Fore);
                Assert.AreEqual(new System.Numerics.Vector3(0, -0.11f, 0.12f), SmuckoDome.Modes.Paintball.PbGrip.HoldOf("marker").Grip);
                Assert.AreEqual(new System.Numerics.Vector3(0, -0.08f, -0.2f), SmuckoDome.Modes.Paintball.PbGrip.HoldOf("marker").Fore);
                var grip = root.AddComponent<SmuckoDome.Modes.Paintball.PbGrip>();
                grip.HeadWant = SmuckoDome.Modes.Paintball.PbGrip.BigHead;
                for (int i = 0; i < 15; i++)
                    grip.ScaleHead(rig, 1.0 / 60.0);
                float half = rig.Bone("Head")!.localScale.x;
                for (int i = 0; i < 30; i++)
                    grip.ScaleHead(rig, 1.0 / 60.0);
                Assert.AreEqual(2.6f, rig.Bone("Head")!.localScale.x, 1e-4, "BIG HEAD: 2.6x");
                Assert.AreEqual(1.0f + 4f * 0.25f, half, 1e-3, "easing at 4 a second (a quarter second: 1 + 1)");
                grip.HeadWant = 1.0;
                for (int i = 0; i < 60; i++)
                    grip.ScaleHead(rig, 1.0 / 60.0);
                Assert.AreEqual(1.0f, rig.Bone("Head")!.localScale.x, 1e-4, "and back");
                Debug.Log("PCLAB rig_pb_grip " + string.Join(" | ", res) + GdFormat.F(" | head_at_0.25s %.2f", (double)half));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>Rig part (c4): the shop's items on the real bones (cosmetics.gd dress / WearAnchor) and the team tint
        /// (teams.gd dress). Hats and face things ride Head, packs ride Chest; upright in the rest pose, tilting with a nod;
        /// each model fitted to its width; undress takes them off; the team colour lies over the body and what it wears,
        /// and comes off again.</summary>
        [Test]
        public void WearOnRealBones()
        {
            var rig = Make("character-female-a", out var root);
            try
            {
                var outfit = new SmuckoDome.Core.Gd.GdDict<string, string> { ["head"] = "ballcap", ["face"] = "glasses", ["back"] = "backpack" };
                var on = Wear.Dress(rig, outfit);
                Assert.AreEqual(3, on.Count, "three items on");
                var anchors = root.GetComponentsInChildren<WearAnchor>(true);
                Assert.AreEqual(3, anchors.Length);
                foreach (var a in anchors)
                {
                    a.Follow();
                    string want = a.name == "wear_att_back" ? "Chest" : "Head";
                    Assert.AreEqual(want, a.Bone!.name, a.name + " rides " + want);
                    Assert.Less((a.transform.position - a.Bone.position).magnitude, 1e-4f);
                    Assert.Less(Quaternion.Angle(a.transform.rotation, rig.Holder.rotation), 0.01f, a.name + " upright at rest");
                }
                // front and back (cosmetics.gd at.z &lt; 0 = in front; the character faces the holder's +Z): the glasses
                // (at.z -0.14) in front of the head, the pack (+0.13) behind the chest
                float Z(string path) => rig.Holder.InverseTransformPoint(root.transform.Find(path)!.position).z;
                Assert.AreEqual(0.14f, Z("wear_att_face/wear_glasses") - Z("wear_att_face"), 0.001f, "the glasses in front of the face");
                Assert.AreEqual(-0.13f, Z("wear_att_back/wear_backpack") - Z("wear_att_back"), 0.001f, "the pack on the back");
                // the cap: its model fitted to the item's width (0.5 m), on the head
                var capItem = SmuckoDome.Core.Players.Cosmetics.Items["ballcap"];
                var cap = root.transform.Find("wear_att_head/wear_ballcap");
                Assert.IsNotNull(cap, "the cap's holder");
                Assert.Greater(cap!.childCount, 0, "the cap's model is there (AssetSync: models/wear)");
                var cb = CharacterRig.MeshBounds(cap.GetChild(0));
                float width = cb.size.x * cap.GetChild(0).localScale.x;
                Assert.AreEqual((float)capItem.W, width, 0.01f, "fitted to its width");
                // a nod: the head bone turns 30 degrees, the hat with it
                var head = rig.Bone("Head")!;
                head.rotation = Quaternion.AngleAxis(30f, rig.Holder.right) * head.rotation;
                var hatA = System.Array.Find(anchors, x => x.name == "wear_att_head")!;
                hatA.Follow();
                Assert.AreEqual(30f, Quaternion.Angle(hatA.transform.rotation, rig.Holder.rotation), 0.05f, "the hat tilts with the head");
                // the team tint: over the body and what it wears; off again
                int tinted = Wear.Tint(rig, new SmuckoDome.Core.Gd.Rgba(0.95f, 0.25f, 0.2f));
                int renderers = 0, shells = 0;
                bool Has(Renderer x, string nm) => System.Array.Exists(x.sharedMaterials, q => q != null && q.name == nm);
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.name == Wear.ShellName)
                        continue;
                    renderers++;
                    var sh = r.transform.Find(Wear.ShellName)?.GetComponent<Renderer>();
                    var carrier = sh != null ? sh : r;
                    if (sh != null)
                    {
                        shells++;
                        // every submesh is covered: the shell's one submesh holds all the original triangles
                        var src = r is SkinnedMeshRenderer sk ? sk.sharedMesh : r.GetComponent<MeshFilter>().sharedMesh;
                        var dst = sh is SkinnedMeshRenderer ss ? ss.sharedMesh : sh.GetComponent<MeshFilter>().sharedMesh;
                        long want = 0;
                        for (int i = 0; i < src.subMeshCount; i++) want += src.GetIndexCount(i);
                        Assert.AreEqual(1, dst.subMeshCount, r.name + " shell: one submesh");
                        Assert.AreEqual(want, (long)dst.GetIndexCount(0), r.name + " shell: every submesh's triangles");
                        Assert.IsFalse(Has(r, "team_overlay"), r.name + ": the passes are on the shell only");
                    }
                    Assert.IsTrue(Has(carrier, "team_overlay") && Has(carrier, "team_outline"), r.name + " tinted and outlined");
                }
                Assert.AreEqual(renderers, tinted);
                Debug.Log(GdFormat.F("PCLAB rig_tint renderers %d shells %d", (long)renderers, (long)shells));
                Assert.AreEqual(new SmuckoDome.Core.Gd.Rgba(0.95f, 0.25f, 0.2f), Wear.ColorOf(0, null), "team 0's colour");
                Assert.AreEqual(new SmuckoDome.Core.Gd.Rgba(0.1f, 0.9f, 0.1f), Wear.ColorOf(1, new SmuckoDome.Core.Gd.Rgba(0.1f, 0.9f, 0.1f, 1f)), "a mode's hat colour wins");
                Wear.Tint(rig, null);
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    Assert.IsFalse(r.name == Wear.ShellName, "no shells left");
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    Assert.IsFalse(System.Array.Exists(r.sharedMaterials, x => x != null && x.name == "team_overlay"), r.name + " untinted");
                Debug.Log(GdFormat.F("PCLAB rig_wear items %d renderers_tinted %d cap_width %.3f", (long)on.Count, (long)tinted, (double)width));
                // undress (destroyed at the end of the frame: check the worn list)
                Wear.Undress(rig);
                Assert.AreEqual(0, rig.Worn.Count, "undressed");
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

        /// <summary>Rig part (c)'s pose sheet: each piece of posing on the real bones, as PCLAB rigc_sheet lines (the
        /// joints and Godot's target points, in the holder's space, metres) that the sheet is drawn from. Climbing: the 4
        /// stroke phases at both walls, the targets ClimbPoseSolver gives (= Godot's climb_pose.gd). Paintball: the three
        /// holds, the grip / fore points pb_grip.gd puts on the gun, a BIG HEAD on the splatter. Carrying: holding-both at
        /// 1/3 with a ball (r 0.2) at Godot's hold point (player.gd _hold_point: 0.9 ahead, 0.45 up; it must land in front
        /// of the toes). Wearing: a cap, glasses and a pack on their anchors.</summary>
        [Test]
        public void PoseSheetC()
        {
            var lines = new List<string>();
            string Row(CharacterRig rig, string panel, params (string, Vector3)[] marks)
            {
                var parts = new List<string>();
                foreach (var j in Joints)
                {
                    var p = rig.Holder.InverseTransformPoint(rig.Bone(j)!.position);
                    parts.Add(GdFormat.F("%s %.4f %.4f %.4f", j, (double)p.x, (double)p.y, (double)p.z));
                }
                var ms = new List<string>();
                foreach (var (n, w) in marks)
                {
                    var p = rig.Holder.InverseTransformPoint(w);
                    ms.Add(GdFormat.F("%s %.4f %.4f %.4f", n, (double)p.x, (double)p.y, (double)p.z));
                }
                var hs = rig.Bone("Head")!.localScale.x;
                string line = GdFormat.F("PCLAB rigc_sheet %s head %.2f | %s || %s", panel, (double)hs, string.Join(" | ", parts), string.Join(" | ", ms));
                lines.Add(line);
                return line;
            }
            // climbing
            {
                var rig = Make("character-female-a", out var root);
                try
                {
                    var rest = new Dictionary<string, Quaternion>();
                    foreach (var n in RigIk.Bones)
                        rest[n] = rig.Bone(n)!.localRotation;
                    string[] lim = { "L_hand", "R_hand", "L_foot", "R_foot" };
                    foreach (double wall in new[] { 0.42, 0.0 })
                    foreach (double phase in new[] { 0.0, 0.25, 0.5, 0.75 })
                    {
                        foreach (var kv in rest)
                            rig.Bone(kv.Key)!.localRotation = kv.Value;
                        var S = new ClimbPoseSolver { Kind = ClimbPoseSolver.Wall, WallD = wall, Phase = phase };
                        var T = S.WallTargets();
                        RigIk.Apply(rig, T, ClimbPoseSolver.Wall, phase, 0.0, 0.0, 0.0, 0.0, 1.0);
                        var marks = new (string, Vector3)[4];
                        for (int i = 0; i < 4; i++)
                            marks[i] = (lim[i], RigIk.ToWorld(rig, T[i]));
                        Row(rig, GdFormat.F("climb_wall%.2f_ph%.2f", wall, phase), marks);
                    }
                }
                finally { Object.DestroyImmediate(root); }
            }
            // paintball holds (+ a BIG HEAD on the last)
            {
                var rig = Make("character-male-b", out var root);
                try
                {
                    var gun = new GameObject("gun").transform;
                    gun.SetParent(root.transform, false);
                    foreach (var (kind, pitch) in new[] { ("marker", 0.2), ("slugger", -0.3), ("splatter", 0.6) })
                    {
                        var r = SmuckoDome.Modes.Paintball.PbGrip.Apply(rig, gun, new System.Numerics.Vector3(0, 0, -1), pitch, kind)!.Value;
                        var hold = SmuckoDome.Modes.Paintball.PbGrip.HoldOf(kind);
                        Vector3 W(System.Numerics.Vector3 l) => gun.TransformPoint(new Vector3(l.X, l.Y, -l.Z));
                        if (kind == "splatter")
                            rig.Bone("Head")!.localScale = Vector3.one * (float)SmuckoDome.Modes.Paintball.PbGrip.BigHead;
                        Row(rig, "pb_" + kind + (kind == "splatter" ? "_bighead" : ""), ("R_grip", W(hold.Grip)), ("L_fore", W(hold.Fore)), ("gun", gun.position), ("muzzle", gun.position + gun.forward * 0.6f));
                    }
                }
                finally { Object.DestroyImmediate(root); }
            }
            // carrying a ball at Godot's hold point
            {
                var rig = Make("character-female-a", out var root);
                try
                {
                    var st = rig.Anim!["holding-both"];
                    st.clip.SampleAnimation(rig.Anim.gameObject, st.length / 3f);
                    var ball = root.transform.TransformPoint(new Vector3(0f, 0.45f, 0.9f));   // (Godot's (0, 0.45, -0.9) along facing (0, 0, -1); Unity flips Z, CharacterRig's note)
                    var line = Row(rig, "carry_ball", ("ball", ball));
                    var toe = rig.Holder.InverseTransformPoint(rig.Bone("LeftToes")!.position) - rig.Holder.InverseTransformPoint(rig.Bone("LeftFoot")!.position);
                    var b = rig.Holder.InverseTransformPoint(ball) - rig.Holder.InverseTransformPoint(rig.Bone("Hips")!.position);
                    toe.y = 0f; b.y = 0f;
                    Assert.Greater(Vector3.Dot(toe.normalized, b.normalized), 0.5f, "the held ball is in front of the character");   // (front vs behind: the foot points ~28 degrees out)
                }
                finally { Object.DestroyImmediate(root); }
            }
            // wearing
            {
                var rig = Make("character-female-a", out var root);
                try
                {
                    Wear.Dress(rig, new SmuckoDome.Core.Gd.GdDict<string, string> { ["head"] = "ballcap", ["face"] = "glasses", ["back"] = "backpack" });
                    var marks = new List<(string, Vector3)>();
                    foreach (var a in root.GetComponentsInChildren<WearAnchor>(true))
                    {
                        a.Follow();
                        var rs = a.GetComponentsInChildren<Renderer>(true);   // (world boxes: the root isn't turned, so these are the holder's axes, the item's yaw included)
                        var bb = rs[0].bounds;
                        foreach (var r in rs) bb.Encapsulate(r.bounds);
                        string id = a.name.Replace("wear_att_", "");
                        marks.Add((id + "_anchor", a.transform.position));
                        marks.Add((id + "_lo", bb.min));
                        marks.Add((id + "_hi", bb.max));
                    }
                    // Godot 4's boxes for the same outfit on the same character (cosmetics.gd dress on Models.place's holder, probed
                    // headless; its holder space has +x the character's left: x mirrored here)
                    var godot = new Dictionary<string, (Vector3 lo, Vector3 hi)>
                    {
                        ["head"] = (new Vector3(-0.1642f, 1.4882f, -0.2416f), new Vector3(0.1642f, 1.7121f, 0.2584f)),
                        ["face"] = (new Vector3(-0.1850f, 1.3882f, 0.0455f), new Vector3(0.1850f, 1.4957f, 0.2513f)),
                        ["back"] = (new Vector3(-0.2165f, 0.8047f, -0.2142f), new Vector3(0.2165f, 1.2974f, -0.0403f)),
                    };
                    foreach (var kv in godot)
                    {
                        Vector3 M(Vector3 v) => new Vector3(-v.x, v.y, v.z);
                        Vector3 glo = Vector3.Min(M(kv.Value.lo), M(kv.Value.hi)), ghi = Vector3.Max(M(kv.Value.lo), M(kv.Value.hi));
                        var lo = rig.Holder.InverseTransformPoint(marks.Find(x => x.Item1 == kv.Key + "_lo").Item2);
                        var hi = rig.Holder.InverseTransformPoint(marks.Find(x => x.Item1 == kv.Key + "_hi").Item2);
                        Assert.Less((lo - glo).magnitude + (hi - ghi).magnitude, 0.01f, kv.Key + ": where Godot has it");
                        marks.Add(("godot_" + kv.Key + "_lo", rig.Holder.TransformPoint(glo)));
                        marks.Add(("godot_" + kv.Key + "_hi", rig.Holder.TransformPoint(ghi)));
                    }
                    // ... and where each item's mesh is weighted (the mean of its triangle corners, Godot's Mesh.get_faces): a box
                    // can't tell a cap from one turned round (it is centred on its anchor); the brim pulls this forward
                    var means = new Dictionary<string, Vector3>
                    {
                        ["head"] = new Vector3(0.0000f, 1.5686f, 0.0491f), ["face"] = new Vector3(-0.0001f, 1.4454f, 0.2320f), ["back"] = new Vector3(-0.0032f, 1.0315f, -0.1179f),
                    };
                    foreach (var a in root.GetComponentsInChildren<WearAnchor>(true))
                    {
                        string id = a.name.Replace("wear_att_", "");
                        Vector3 sum = Vector3.zero;
                        int n = 0;
                        foreach (var mf in a.GetComponentsInChildren<MeshFilter>(true))
                        {
                            var mesh = mf.sharedMesh;
                            var vs = mesh.vertices;
                            foreach (int ti in mesh.triangles)
                            {
                                sum += rig.Holder.InverseTransformPoint(mf.transform.TransformPoint(vs[ti]));
                                n++;
                            }
                        }
                        Assert.Greater(n, 0, id + " has its mesh");
                        var mean = sum / n;
                        var g = means[id];
                        var gm = new Vector3(-g.x, g.y, g.z);
                        Assert.Less((mean - gm).magnitude, 0.01f, GdFormat.F("%s: weighted where Godot's is (%.3f %.3f %.3f vs %.3f %.3f %.3f)", id, (double)mean.x, (double)mean.y, (double)mean.z, (double)gm.x, (double)gm.y, (double)gm.z));
                        marks.Add((id + "_mean", rig.Holder.TransformPoint(mean)));
                    }
                    Row(rig, "wear_cap_glasses_pack", marks.ToArray());
                }
                finally { Object.DestroyImmediate(root); }
            }
            foreach (var l in lines)
                Debug.Log(l);
            Assert.AreEqual(8 + 3 + 1 + 1, lines.Count);
        }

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
