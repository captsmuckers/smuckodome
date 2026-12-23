using System.Collections;
using NUnit.Framework;
using SmuckoDome.App.Lobby;
using SmuckoDome.Game.Entities;
using UnityEngine;
using UnityEngine.TestTools;
using CoreLooks = SmuckoDome.Core.Players.Looks;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>How others see that somebody has had a few (DrunkLook, 2026-12-22): only the drawn figure moves.</summary>
    public class DrunkLookTests
    {
        const double BodyH = 1.7;

        static (GameObject Root, CharacterRig Rig) Stand(float x)
        {
            var root = new GameObject("drunk_test");
            root.transform.position = new Vector3(x, (float)(BodyH * 0.5), 0f);
            var rig = CharacterRig.Build(root.transform, CoreLooks.List[0].Id, BodyH)!;
            rig.Play("idle", 0.0);
            return (root, rig);
        }

        /// <summary>A wasted player beside a sober one: the rig under it (what the hands, the climbing and the tests read) is the same bone for bone, the
        /// avatar sways; sober again it stands as the other does.</summary>
        [UnityTest]
        public IEnumerator OnlyTheDrawnFigureSways()
        {
            if (AvatarSkin.BasePrefab() == null)
                yield break;
            AvatarSkin.Force = true;
            LogAssert.ignoreFailingMessages = true;
            var (ra, a) = Stand(0f);
            var (rb, b) = Stand(3f);
            yield return null;
            var look = DrunkLook.On(rb.transform)!;
            Assert.IsNotNull(look);
            look.Level = 3;
            var ka = a.Model.GetComponentsInChildren<Transform>();
            var kb = b.Model.GetComponentsInChildren<Transform>();
            Assert.AreEqual(ka.Length, kb.Length);
            float rig = 0f, sway = 0f, feet = 0f;
            var foot = b.Skin!.Bone(HumanBodyBones.LeftFoot)!;
            for (float t = 0f; t < 4f; t += Time.deltaTime)
            {
                yield return null;
                for (int i = 0; i < ka.Length; i++)
                    rig = Mathf.Max(rig, Quaternion.Angle(ka[i].localRotation, kb[i].localRotation));
                sway = Mathf.Max(sway, Vector3.Distance(b.Skin.Bone(HumanBodyBones.Head)!.position - rb.transform.position, a.Skin!.Bone(HumanBodyBones.Head)!.position - ra.transform.position));
                feet = Mathf.Max(feet, foot.position.y - a.Skin.Bone(HumanBodyBones.LeftFoot)!.position.y);
            }
            Assert.Less(rig, 0.05f, "the rig under the avatar doesn't know of it (degrees)");
            Assert.That(sway, Is.InRange(0.03f, 0.6f), "the head sways (m)");
            Assert.Less(feet, 0.12f, "its feet stay by the floor");
            look.Level = 0;
            yield return new WaitForSeconds(2f);
            Assert.Less(Vector3.Distance(b.Skin.Bone(HumanBodyBones.Head)!.position - rb.transform.position, a.Skin!.Bone(HumanBodyBones.Head)!.position - ra.transform.position), 0.005f, "sober again");
            Object.Destroy(ra);
            Object.Destroy(rb);
            for (int i = 0; i < 5; i++)
                yield return null;
        }

        /// <summary>Asleep: hands and feet lie where they lie, only the chest breathes.</summary>
        [UnityTest]
        public IEnumerator AsleepIsStill()
        {
            if (AvatarSkin.BasePrefab() == null)
                yield break;
            AvatarSkin.Force = true;
            LogAssert.ignoreFailingMessages = true;
            var (r, rig) = Stand(0f);
            yield return null;
            var look = DrunkLook.On(r.transform)!;
            look.Level = 3;
            yield return new WaitForSeconds(1f);
            look.Level = 4;
            rig.Play("die", 0.0);
            yield return new WaitForSeconds(2.5f);
            var bones = new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.Hips };
            var was = System.Array.ConvertAll(bones, x => rig.Skin!.Bone(x)!.position);
            float legs = 0f, hands = 0f;
            for (float t = 0f; t < 3f; t += Time.deltaTime)
            {
                yield return null;
                for (int i = 0; i < bones.Length; i++)
                {
                    float d = Vector3.Distance(rig.Skin!.Bone(bones[i])!.position, was[i]);
                    if (i == 2 || i == 3) hands = Mathf.Max(hands, d);
                    else legs = Mathf.Max(legs, d);
                }
            }
            Assert.Less(legs, 0.001f, "feet and hips");
            Assert.Less(hands, 0.02f, "hands: no more than the breath lifts them");
            Object.Destroy(r);
            for (int i = 0; i < 5; i++)
                yield return null;
        }
    }
}
