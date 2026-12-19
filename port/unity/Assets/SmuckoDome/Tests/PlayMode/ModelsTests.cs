using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// The optional art models (Game/World/Models.cs, Assets/ThirdParty): without a pack (git has none) Build.Model is
    /// null and Build.BoxOrModel is the plain box with its collider; fit_scale as models.gd.
    /// </summary>
    public class ModelsTests
    {
        [Test]
        public void NoPackFallsBackToTheBox()
        {
            var root = new GameObject("models test");
            try
            {
                Assert.IsNull(Models.Load("test/not_a_model"));
                Assert.IsNull(Build.Model(root.transform, "test/not_a_model", new Vec3(0, 0, 0), new Vec3(1, 1, 1)));
                var b = Build.BoxOrModel("test/not_a_model", root.transform, new Vec3(2, 1, 1), new Vec3(1, 0.5f, 0), new Rgba(1, 0, 0));
                Assert.IsNotNull(b.GetComponent<Collider>(), "the box still collides");
                Assert.AreEqual(new Vector3(2, 1, 1), b.transform.localScale);
                Assert.AreEqual(0, b.transform.childCount, "no model");
            }
            finally
            {
                Object.Destroy(root);
            }
        }

        [Test]
        public void FitScaleAsModelsGd()
        {
            var b = new Vector3(2, 1, 4);
            Assert.AreEqual(Vector3.one, Models.FitScale(b, Vector3.zero, false));
            Assert.AreEqual(Vector3.one * 0.5f, Models.FitScale(b, new Vector3(1, 0, 0), false), "one axis: uniform");
            Assert.AreEqual(Vector3.one * 0.25f, Models.FitScale(b, new Vector3(1, 1, 1), false), "the smallest ratio");
            Assert.AreEqual(new Vector3(0.5f, 2f, 0.5f), Models.FitScale(b, new Vector3(1, 2, 0), true), "stretch: free z follows the smallest");
        }
    }
}
