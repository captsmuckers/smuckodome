using NUnit.Framework;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>Map pass 1 (Game/World/Dress.cs): with nothing drawing (tests, servers) every dressing call is a no-op, so
    /// colliders and gameplay are the same with or without the art packs.</summary>
    public class DressTests
    {
        [Test]
        public void NoOpWhereNothingDraws()
        {
            var root = new GameObject("dress test").transform;
            try
            {
                var box = Build.Box(root, new Vec3(4, 2.2f, 3), new Vec3(1, 1.1f, 2), new SmuckoDome.Core.Gd.Rgba(0.5f, 0.5f, 0.5f));
                var before = (box.transform.localPosition, box.transform.localScale, box.GetComponent<BoxCollider>().size);
                Assert.IsFalse(Build.Draws, "tests run headless");
                Assert.IsFalse(Dress.Skin(box, "concrete"));
                Assert.IsNull(Dress.Fit(box, "kit/container"));
                Assert.IsNull(Dress.FitAligned(box, "kit/container"));
                Assert.IsNull(Dress.Tile(box, "kit/concrete_fence", 2.6f, 90f));
                Assert.IsFalse(Dress.Has("kit/container"));
                Assert.AreEqual(before, (box.transform.localPosition, box.transform.localScale, box.GetComponent<BoxCollider>().size));
                Assert.AreEqual(1, root.childCount, "nothing added");
                Assert.AreEqual(Vector3.one, Dress.SizeOf(Build.Collider(root, new Vec3(1, 1, 1), Vec3.Zero)));
            }
            finally
            {
                Object.DestroyImmediate(root.gameObject);
            }
        }
    }
}
