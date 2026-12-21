using System.Collections;
using NUnit.Framework;
using SmuckoDome.Modes.Firefighters;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>fx.gd Fire (FireFx): the window fire's soot on the wall follows drive's burnt (alpha burnt x 0.85, none at
    /// 0); the flames and smoke are flame tongues (taller than wide, the flame sprite), the halo stays round.</summary>
    public class FireFxTests
    {
        [UnityTest]
        public IEnumerator SootAndFlameTongues()
        {
            var root = new GameObject("fire_test");
            try
            {
                var f = FireFx.Make(root.transform, "window", Vector3.zero);
                var soot = f.transform.Find("soot").GetComponent<Renderer>();
                Assert.IsFalse(soot.enabled, "no soot before it burns");
                f.Drive(0.8f, 0.6f);
                Assert.IsTrue(soot.enabled);
                Assert.AreEqual(0.6f * 0.85f, soot.sharedMaterial.color.a, 1e-3f, "soot alpha = burnt x 0.85");
                f.Drive(0f, 1f);
                Assert.AreEqual(0.85f, soot.sharedMaterial.color.a, 1e-3f, "the soot stays once the fire is out");
                var fl = f.transform.Find("flames").GetComponent<ParticleSystem>().main;
                Assert.IsTrue(fl.startSize3D, "flame tongues have their own shape");
                Assert.Greater(fl.startSizeY.constantMax, fl.startSizeX.constantMax, "taller than wide (quad 0.7 x 1.2)");
                Assert.AreEqual("fire_flame", f.transform.Find("flames").GetComponent<ParticleSystemRenderer>().sharedMaterial.mainTexture.name);
                Assert.IsFalse(f.transform.Find("halo").GetComponent<ParticleSystem>().main.startSize3D, "the halo is round");
                var wick = FireFx.Make(root.transform, "wick", Vector3.zero);
                Assert.IsNull(wick.transform.Find("soot"), "a wick leaves no soot");
                yield return null;
            }
            finally
            {
                Object.Destroy(root);
            }
        }
    }
}
