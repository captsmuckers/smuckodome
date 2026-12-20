using NUnit.Framework;
using SmuckoDome.Game.Entities;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>The casino bartender (Game/Entities/Lilith.cs): the --lilith-face flag, the fallback where the
    /// licensed model isn't there or nothing draws, and (only where the pack is installed) her idle life.</summary>
    public class LilithTests
    {
        [Test]
        public void FaceFlagParses()
        {
            var f = Lilith.ParseFace(new[] { "x", "--lilith-face=jawOpen:1,mouthSmileLeft:0.5,eyeBlinkLeft:7,bad,browInnerUp:x" });
            Assert.AreEqual(3, f.Count);
            Assert.AreEqual(1f, f["jawOpen"]);
            Assert.AreEqual(0.5f, f["mouthSmileLeft"]);
            Assert.AreEqual(1f, f["eyeBlinkLeft"], "weights clamp to 0..1");
            Assert.AreEqual(0, Lilith.ParseFace(new[] { "--art=C" }).Count);
        }

        [Test]
        public void NothingWhereNothingDraws()
        {
            var root = new GameObject("bar");
            try
            {
                // tests run headless: no model loads (Earl's stand-in path), with or without the pack
                Assert.IsNull(Lilith.Place(root.transform, new Vec3(12.45f, 0, -158f), -90f));
                Assert.AreEqual(0, root.transform.childCount);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void IdleKeepsHerFacingAndBlinks()
        {
            var prefab = Resources.Load<GameObject>("Models/" + Lilith.Model);
            if (prefab == null)
                Assert.Ignore("the bartender pack isn't installed (Assets/ThirdParty)");
            var her = Object.Instantiate(prefab);
            try
            {
                her.transform.rotation = Quaternion.Euler(0, -90f, 0);
                var hips = her.GetComponentInChildren<Animator>().GetBoneTransform(HumanBodyBones.Hips);
                var hipsRot = hips.rotation;
                var b = Lilith.Attach(her);
                var face = System.Array.Find(her.GetComponentsInChildren<SkinnedMeshRenderer>(), r => r.sharedMesh.GetBlendShapeIndex("eyeBlinkLeft") >= 0);
                Assert.IsNotNull(face, "the face mesh has the ARKit shapes");
                int blink = face.sharedMesh.GetBlendShapeIndex("eyeBlinkLeft");
                float most = 0f;
                for (int i = 0; i < 300; i++)
                {
                    b.Step(1f / 30f);
                    most = Mathf.Max(most, face.GetBlendShapeWeight(blink));
                }
                Assert.Greater(most, 50f, "she blinks within 10 s");
                Assert.Less(Quaternion.Angle(hips.rotation, hipsRot), 1f, "the pose doesn't turn her round");
            }
            finally
            {
                Object.DestroyImmediate(her);
            }
        }
    }
}
