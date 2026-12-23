using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Game.Entities;
using UnityEngine;
using UnityEngine.TestTools;
using CoreLooks = SmuckoDome.Core.Players.Looks;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// The pack avatar (AvatarSkin; BoZo in the git-ignored Assets/ThirdParty). Without the pack nothing changes: the rig
    /// is the Kenney character with no skin. With it (forced on in batchmode) every look gets an avatar BODY_H-ish tall,
    /// the Kenney meshes are hidden, and the avatar follows the Kenney clip (its feet move while walking).
    /// </summary>
    public class AvatarSkinTests
    {
        const double BodyH = 1.7;

        [TearDown]
        public void Done() => AvatarSkin.Force = false;

        [Test]
        public void WithoutThePackTheRigIsUnchanged()
        {
            if (AvatarSkin.BasePrefab() != null)
                Assert.Ignore("the avatar pack is installed");
            AvatarSkin.Force = true;
            var root = new GameObject("skin_test");
            try
            {
                var rig = CharacterRig.Build(root.transform, CoreLooks.List[0].Id, BodyH);
                Assert.IsNotNull(rig);
                Assert.IsNull(rig!.Skin);
            }
            finally { Object.Destroy(root); }
        }

        [UnityTest]
        public IEnumerator EveryLookGetsAnAvatarThatFollowsTheClip()
        {
            if (AvatarSkin.BasePrefab() == null)
            {
                Assert.Ignore("no avatar pack installed (Assets/ThirdParty)");
                yield break;
            }
            AvatarSkin.Force = true;
            LogAssert.ignoreFailingMessages = true;   // (the pack's outfit system makes RenderTextures: none under -nographics)
            foreach (var l in CoreLooks.List)
            {
                var root = new GameObject("skin_test");
                var rig = CharacterRig.Build(root.transform, l.Id, BodyH);
                Assert.IsNotNull(rig);
                Assert.IsNotNull(rig!.Skin, l.Id + " has the avatar");
                foreach (var r in rig.Model.GetComponentsInChildren<Renderer>(true))
                    Assert.IsFalse(r.enabled, l.Id + ": the Kenney mesh is hidden");
                var head = rig.Skin!.Bone(HumanBodyBones.Head)!;
                var foot = rig.Skin.Bone(HumanBodyBones.LeftFoot)!;
                rig.Play("walk", 0.0);
                yield return null;
                float h = root.transform.InverseTransformPoint(head.position).y + (float)(BodyH * 0.5);
                Assert.That(h, Is.InRange(BodyH * 0.6, BodyH * 1.15), l.Id + " head height");
                var p0 = foot.position;
                float moved = 0f;
                for (int i = 0; i < 12; i++)
                {
                    yield return new WaitForSeconds(0.06f);   // (most of a walk cycle)
                    moved = Mathf.Max(moved, Vector3.Distance(p0, foot.position));
                }
                Assert.Greater(moved, 0.05f, l.Id + ": the avatar's foot moves with the walk clip");
                Object.Destroy(root);
            }
            for (int i = 0; i < 5; i++)
                yield return null;   // (the pack's leftovers settle inside this test)
        }

        /// <summary>Knocked down, it lies still (2026-12-22, the owner: "the hands and legs are twitching"): with its knees bent a lying body was taken
        /// for a seated one on every other picture, and the seated idle shook its arms and legs. Every look, two seconds after it fell.</summary>
        [UnityTest]
        public IEnumerator LyingIsStill()
        {
            if (AvatarSkin.BasePrefab() == null)
                yield break;
            AvatarSkin.Force = true;
            LogAssert.ignoreFailingMessages = true;
            foreach (var l in CoreLooks.List)
            foreach (bool wedged in new[] { false, true })   // (fallen; or tipped over and wedged with its idle on)
            {
                var root = new GameObject("lie_test");
                root.transform.position = new Vector3(0f, (float)(BodyH * 0.5), 0f);
                var rig = CharacterRig.Build(root.transform, l.Id, BodyH);
                rig!.Play("idle", 0.0);
                yield return null;
                if (wedged)
                {
                    root.transform.rotation = Quaternion.Euler(0f, 0f, 87f);
                    root.transform.position = new Vector3(0f, 0.4f, 0f);
                }
                else
                    rig.Play("die", 0.0);
                yield return new WaitForSeconds(1.6f);
                var bones = new[] { HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.Head, HumanBodyBones.Hips };
                var was = System.Array.ConvertAll(bones, b => rig.Skin!.Bone(b)!.position);
                Assert.Less(was[4].y - was[5].y, 0.35f, l.Id + " lies");
                float most = 0f;
                for (int i = 0; i < 40; i++)
                {
                    yield return null;
                    for (int k = 0; k < bones.Length; k++)
                    {
                        var p = rig.Skin!.Bone(bones[k])!.position;
                        most = Mathf.Max(most, Vector3.Distance(p, was[k]) / (wedged ? Mathf.Max(1f, Time.deltaTime * 60f) : 1f));   // (its idle goes on: per 60th of a second, a slow machine's pictures are further apart)
                        was[k] = p;
                    }
                }
                Assert.Less(most, wedged ? 0.004f : 0.0005f, l.Id + (wedged ? " wedged" : "") + ": hands, feet, head and hips stay where they lie");
                if (wedged)
                    Assert.Less(rig.Skin!.SitDrop, 0.01f, l.Id + " wedged: not seated");
                Object.Destroy(root);
            }
            for (int i = 0; i < 5; i++)
                yield return null;
        }

        /// <summary>Seated, the body sits IN the seat, not over it (2026-12-20: the BoZo body floated ~0.37 m over every seat):
        /// a body held where the casino seats a player (LoungeRules: the body's centre SitUp over the seat top) has its hips at
        /// the seat top, for the Kenney rig (--no-avatar) and the BoZo avatar; standing up again the avatar's feet are back on
        /// the floor.</summary>
        [UnityTest]
        public IEnumerator SeatedHipsAreOnTheSeat()
        {
            foreach (bool skin in new[] { false, true })
            {
                if (skin && AvatarSkin.BasePrefab() == null)
                    continue;   // (no avatar pack: the Kenney half is the whole check)
                AvatarSkin.Force = skin;
                LogAssert.ignoreFailingMessages = true;
                foreach (float seat in new[] { 0.8f, 0.45f })   // (a bar stool, a club chair)
                {
                    var root = new GameObject("sit_test");
                    root.transform.position = new Vector3(0f, seat + (float)SmuckoDome.Core.Casino.LoungeRules.SitUp, 0f);
                    var rig = CharacterRig.Build(root.transform, CoreLooks.List[0].Id, BodyH);
                    Assert.IsNotNull(rig);
                    rig!.Play("sit", 0.0);
                    for (int i = 0; i < 20; i++)
                        yield return null;
                    yield return new WaitForSeconds(0.4f);
                    var hips = skin ? rig.Skin!.Bone(HumanBodyBones.Hips)! : rig.Bone("Hips")!;
                    float over = hips.position.y - seat;
                    Assert.That(over, Is.InRange(-0.08f, 0.15f), (skin ? "BoZo" : "Kenney") + " hips over a " + seat + " m seat");
                    if (skin)
                    {
                        rig.Play("idle", 0.0);
                        yield return new WaitForSeconds(0.6f);
                        var foot = rig.Skin!.Bone(HumanBodyBones.LeftFoot)!;
                        float floor = root.transform.position.y - (float)(BodyH * 0.5);
                        Assert.That(foot.position.y - floor, Is.InRange(-0.05f, 0.2f), "standing, the avatar's feet are on the floor again");
                        Assert.Less(rig.Skin.SitDrop, 0.01f);
                    }
                    Object.Destroy(root);
                }
            }
            for (int i = 0; i < 5; i++)
                yield return null;
        }
    }
}
