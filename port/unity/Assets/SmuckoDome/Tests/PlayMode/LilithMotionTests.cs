using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Game.Entities;
using UnityEngine;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>Her new body (2026-12-21; Lilith.Body.cs, Lilith.Poise.cs). The owner: "she moves like a robot". What made her one:
    /// arms jumping 30 to 60 degrees in a frame where one layer took over from another, and turning her back to walk half a
    /// metre along the counter.</summary>
    public class LilithMotionTests
    {
        static GameObject Her()
        {
            if (!Lilith.NewBody)
                Assert.Ignore("the old body (--lilith-body=0)");
            var prefab = Resources.Load<GameObject>("Models/" + Lilith.Model);
            if (prefab == null || Resources.Load<RuntimeAnimatorController>("Models/lilith/anim") == null)
                Assert.Ignore("the bartender pack or her Mixamo clips aren't installed (Assets/ThirdParty)");
            var her = Object.Instantiate(prefab)!;
            var bounds = new Bounds(her.transform.position, Vector3.zero);
            foreach (var r in her.GetComponentsInChildren<Renderer>())
                bounds.Encapsulate(r.bounds);
            her.transform.localScale *= Lilith.Height / bounds.size.y;
            her.transform.SetPositionAndRotation(Vector3.zero, Quaternion.LookRotation(Vector3.right));
            return her;
        }

        [Test]
        public void ArmsNeverJump()
        {
            var her = Her();
            try
            {
                var b = Lilith.Attach(her);
                var anim = her.GetComponentInChildren<Animator>();
                var bones = new List<Transform>();
                foreach (var h in new[] { HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm })
                    bones.Add(anim.GetBoneTransform(h));
                for (int i = 0; i < 60; i++)
                    b.Step(1f / 60f);
                var last = bones.ConvertAll(t => t.localRotation);
                float worst = 0f;
                string at = "";
                void Run(string what, int frames)
                {
                    for (int i = 0; i < frames; i++)
                    {
                        b.Step(1f / 60f);
                        for (int j = 0; j < bones.Count; j++)
                        {
                            float d = Quaternion.Angle(bones[j].localRotation, last[j]);
                            if (d > worst)
                                (worst, at) = (d, what + " " + bones[j].name + " frame " + i);
                            last[j] = bones[j].localRotation;
                        }
                    }
                }
                // (cut into each other mid-way, with and without something in her hands)
                foreach (bool hold in new[] { false, true })
                    foreach (var a in new[] { "pick_glass", "pour", "wipe_counter", "dry_glass", "pick_up", "nod", "talk" })
                    {
                        b.Play(a);
                        if (hold)
                        {
                            b.LabHold("lab", false);
                            b.LabHold("lab", true);
                        }
                        Run((hold ? "holding " : "") + a, 70);
                    }
                Debug.Log("Lilith arm test: worst " + worst + " deg in a frame (" + at + "), carried over " + b.Unsnapped);
                Assert.Less(worst, 22f, "an arm jumped " + worst + " degrees in one frame: " + at);
            }
            finally
            {
                Object.DestroyImmediate(her);
            }
        }

        /// <summary>Take 9: a hand on its way up to her chin or hair went through her chest and her neck. A minute and a half of her
        /// own pose changes with him in front of her, to her left and to her right.</summary>
        [Test]
        public void HerHandGoesRoundHerNotThroughHer()
        {
            var her = Her();
            var him = new GameObject("him");
            try
            {
                var b = Lilith.Attach(her);
                b.Step(1f / 60f);
                float worst = 0f;
                string at = "";
                var seen = new HashSet<string>();
                foreach (float z in new[] { 0f, 0.9f, -0.9f })
                {
                    him.transform.position = new Vector3(1.5f, 0f, z);
                    b.LabWith(him.transform);
                    for (int i = 0; i < 60 * 45; i++)
                    {
                        b.Step(1f / 60f);
                        seen.Add(b.LabPose);
                        if (i > 60 && b.LabDepth() > worst)
                            (worst, at) = (b.LabDepth(), b.LabWeights + " " + b.LabPose + " at " + (i / 60f).ToString("0.0") + " s, him at z " + z);
                    }
                }
                Debug.Log("Lilith hand test: worst " + (worst * 100f).ToString("0.0") + " cm (" + at + "), poses " + string.Join(" ", seen));
                Assert.Greater(seen.Count, 3, "she went through her poses");
                Assert.Less(worst, 0.02f, "her hand or forearm is " + worst * 100f + " cm inside her: " + at);
            }
            finally
            {
                Object.DestroyImmediate(her);
                Object.DestroyImmediate(him);
            }
        }

        /// <summary>The owner, 2026-12-21: "the drink still spawned off her hand and then flew off to the side." Every serving take: when she
        /// lets go, the glass already stands exactly where it then stays, the clip is on her clock (one ran 1.8 s behind it), and her
        /// hands don't jump.</summary>
        [Test]
        public void TheGlassNeverJumpsOutOfHerHand()
        {
            foreach (var (take, left) in new[] { ("pour", true), ("shake", true), ("setleft", true), ("set", false) })
            {
                var her = Her();
                try
                {
                    var b = Lilith.Attach(her);
                    for (int i = 0; i < 90; i++)
                        b.Step(1f / 60f);
                    var spec = Lilith.TakeOf(take)!;
                    var mark = her.transform.position + her.transform.forward * 0.55f + her.transform.right * spec.MarkRight + Vector3.up * 1.1f;
                    b.LabTake(take, left ? "lab" : "", take == "setleft" ? "" : "lab", "", mark);
                    if (!b.TakeOn)
                        Assert.Ignore("the bartender's clips aren't installed");
                    var (r0, l0) = b.LabHands;
                    float fast = 0f, drift = 0f, jump = -1f;
                    string when = "";
                    for (int i = 0; i < 60 * (spec.Length + 1f); i++)
                    {
                        b.Step(1f / 60f);
                        var (r1, l1) = b.LabHands;
                        float vr = (r1 - r0).magnitude * 60f, vl = (l1 - l0).magnitude * 60f;
                        if (i > 30 && Mathf.Max(vr, vl) > fast)
                            (fast, when) = (Mathf.Max(vr, vl), (vr > vl ? "right" : "left") + " at " + (i / 60f).ToString("0.00") + " s");
                        (r0, l0) = (r1, l1);
                        if (b.TakeOn && i > 30 && Mathf.Abs(b.TakeDrift) < 90f)
                            drift = Mathf.Max(drift, Mathf.Abs(b.TakeDrift));
                        if (jump < 0f && b.Handing is Lilith.Handed h && h.Open)
                            jump = b.LetGoMiss;
                    }
                    Debug.Log("Lilith take " + take + ": jump " + (jump * 1000f).ToString("0.0") + " mm, drift " + drift.ToString("0.000") + " s, fastest hand " + fast.ToString("0.0") + " m/s");
                    Assert.That(jump, Is.InRange(0f, 0.002f), take + ": the glass as she lets go");
                    Assert.Less(drift, 0.05f, take + ": the clip against her clock");
                    Assert.Less(fast, 3.5f, take + ": her hands (" + when + ")");
                }
                finally
                {
                    Object.DestroyImmediate(her);
                }
            }
        }

        /// <summary>Unseen (no camera at all here) she is still animated: her layers never pile up on a frozen pose.</summary>
        [Test]
        public void SheKeepsAnimatingUnseen()
        {
            var her = Her();
            try
            {
                Lilith.Attach(her);
                Assert.AreEqual(AnimatorCullingMode.AlwaysAnimate, her.GetComponentInChildren<Animator>().cullingMode);
            }
            finally
            {
                Object.DestroyImmediate(her);
            }
        }

        /// <summary>Take 9: her raised hands weren't drawn in close-ups (culled by where they hang at rest).</summary>
        [Test]
        public void EveryPartOfHerIsCulledByWhereItIsNow()
        {
            var her = Her();
            try
            {
                Lilith.Attach(her);
                var parts = her.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                Assert.Greater(parts.Length, 1);
                foreach (var r in parts)
                    Assert.IsTrue(r.updateWhenOffscreen, r.name);
            }
            finally
            {
                Object.DestroyImmediate(her);
            }
        }

        [Test]
        public void ShiftsAlongTheCounterWithoutTurningHerBack()
        {
            var her = Her();
            try
            {
                var b = Lilith.Attach(her);
                b.Step(1f / 60f);
                var to = new Vector3(0f, 0f, 0.6f);
                b.LabWalk(new Lilith.WalkSpec { Path = new List<Vector3> { Vector3.zero, to }, EndFwd = Vector3.right, Len = 0.6f, TurnIn = 1.2f, Move = 1.5f, TurnOut = 1.2f });
                float worst = 0f;
                for (int i = 0; i < 60 * 4; i++)
                {
                    b.Step(1f / 60f);
                    worst = Mathf.Max(worst, Vector3.Angle(her.transform.forward, Vector3.right));
                }
                Assert.Less(worst, 5f, "she turned away");
                Assert.Less(Vector3.Distance(her.transform.position, to), 0.02f, "she got there");
            }
            finally
            {
                Object.DestroyImmediate(her);
            }
        }
    }
}
