using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Game.World;
using UnityEngine;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>A corner without a normal is a white flash once the bloom has it: every mesh tool's meshes are healed as they're made.</summary>
    public class MeshCheckTests
    {
        [Test]
        public void EveryCornerGetsADirection()
        {
            // a bevel of a tenth of a millimetre, a face without a surface, one that isn't a number, a short one, a good one
            var v = new List<Vector3>
            {
                Vector3.zero, new Vector3(0, 0, 1e-4f), new Vector3(1e-4f, 0, 0),
                Vector3.one, Vector3.one, Vector3.one,
                Vector3.zero, Vector3.up, Vector3.right,
            };
            var n = new List<Vector3>
            {
                Vector3.zero, Vector3.zero, Vector3.zero,
                Vector3.zero, new Vector3(float.NaN, 0, 0), Vector3.zero,
                new Vector3(0, 0, -1e-6f), Vector3.back, Vector3.back,
            };
            var t = new List<int> { 0, 1, 2, 3, 4, 5, 6, 7, 8 };
            Assert.AreEqual(7, MeshCheck.Bad(n));
            Assert.AreSame(n, MeshCheck.Heal(v, n, t));
            Assert.AreEqual(0, MeshCheck.Bad(n));
            for (int i = 0; i < 3; i++)
                Assert.Less(Vector3.Angle(n[i], Vector3.up), 0.1f, "the bevel's own side");
            Assert.Less(Vector3.Angle(n[6], Vector3.back), 0.1f, "a short one keeps its direction");
            Assert.AreEqual(Vector3.back, n[7], "a good one stays as it was");
        }

        [Test]
        public void AFinishedMeshIsHealedToo()
        {
            var m = new Mesh();
            m.SetVertices(new List<Vector3> { Vector3.zero, new Vector3(0, 0, 1e-4f), new Vector3(1e-4f, 0, 0), Vector3.one });
            m.SetTriangles(new List<int> { 0, 1, 2, 3, 3, 3 }, 0);
            m.SetNormals(new List<Vector3> { Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero });
            MeshCheck.Heal(m);
            Assert.AreEqual(0, MeshCheck.Bad(new List<Vector3>(m.normals)));
            Assert.Less(Vector3.Angle(m.normals[0], Vector3.up), 0.1f);
            Object.DestroyImmediate(m);
        }
    }
}
