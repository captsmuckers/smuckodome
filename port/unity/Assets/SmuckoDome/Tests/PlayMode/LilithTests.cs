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
                // (12 since 2026-12-21: at the performers' own pace a sway gets to 8 within 10 s)
            // (5 degrees, not 1: her idles now include hip-led sways (2026-12-20 Rokoko loops), which turn the hips a
                // couple of degrees; turned round would be ~180)
                Assert.Less(Quaternion.Angle(hips.rotation, hipsRot), 12f, "the pose doesn't turn her round");
            }
            finally
            {
                Object.DestroyImmediate(her);
            }
        }

        /// <summary>Her walk (2026-12-20: she glided and slid in the first video): along a path, timed by Core, a long walk
        /// (start clip, the catwalk loop, stop clip) and a short eased one; she arrives where and when it ends, facing the
        /// way it says, and while cruising her ground speed matches the loop's own stride (the root motion) within 12%.</summary>
        [Test]
        public void WalkIsStrideMatchedAndArrives()
        {
            var prefab = Resources.Load<GameObject>("Models/" + Lilith.Model);
            if (prefab == null || Resources.Load<RuntimeAnimatorController>("Models/lilith/anim") == null)
                Assert.Ignore("the bartender pack or her Mixamo clips aren't installed (Assets/ThirdParty)");
            var her = Object.Instantiate(prefab);
            try
            {
                var bounds = new Bounds(her.transform.position, Vector3.zero);
                foreach (var r in her.GetComponentsInChildren<Renderer>())
                    bounds.Encapsulate(r.bounds);
                her.transform.localScale *= Lilith.Height / bounds.size.y;   // (her game size: the walk's numbers are at it)
                var b = Lilith.Attach(her);
                foreach (float len in new[] { 4.2f, 1.3f })
                {
                    her.transform.SetPositionAndRotation(Vector3.zero, Quaternion.LookRotation(Vector3.right));
                    var w = new Lilith.WalkSpec
                    {
                        Path = new System.Collections.Generic.List<Vector3> { Vector3.zero, new Vector3(0, 0, len) }, EndFwd = Vector3.left, Len = len,
                        TurnIn = (float)SmuckoDome.Core.Casino.BarRules.TurnTime(90), Move = (float)SmuckoDome.Core.Casino.BarRules.MoveTime(len),
                        TurnOut = (float)SmuckoDome.Core.Casino.BarRules.TurnTime(90),
                    };
                    int walks = b.Walks;
                    float t0 = b.Clock;
                    b.LabWalk(w, t0 + w.Total);
                    for (int i = 0; i < (int)((w.Total + 1f) * 30f) && b.Walks == walks; i++)
                        b.Step(1f / 30f);
                    Assert.AreEqual(walks + 1, b.Walks, len + " m: the walk ended");
                    Assert.AreEqual(t0 + w.Total, b.Clock, 0.1f, len + " m: on time");
                    Assert.Less(Vector3.Distance(her.transform.position, new Vector3(0, 0, len)), 0.02f, len + " m: arrived");
                    Assert.Less(b.ArriveErr, 0.12f, len + " m: no jump at the end");
                    Assert.Less(Vector3.Angle(her.transform.forward, Vector3.left), 2f, len + " m: facing the work");
                    Assert.Less(b.SlipMax, 0.12f, len + " m: the feet don't slide (cruise " + b.CruiseV + " m/s, stride " + b.StrideV + ")");
                    Debug.Log("Lilith walk test " + len + " m: slip " + b.SlipMax + ", cruise " + b.CruiseV + ", stride " + b.StrideV + ", arrive err " + b.ArriveErr);
                }
            }
            finally
            {
                Object.DestroyImmediate(her);
            }
        }
    }
}
