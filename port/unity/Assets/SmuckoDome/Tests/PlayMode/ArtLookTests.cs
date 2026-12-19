using NUnit.Framework;
using SmuckoDome.Game.World;
using UnityEngine;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// The look (Game/World/ArtLook.cs): C "Chunky" is the default (no flag, a bad value); --art=0 is the old flat look,
    /// --art=A|B the rejected test looks; nothing draws a look where nothing draws (the -nographics test run); the chamfered box keeps the
    /// Cube primitive's -0.5..0.5 bounds with outward normals; the lathe is closed and faces out.
    /// </summary>
    public class ArtLookTests
    {
        [Test]
        public void FlagPicksALookAndDefaultsToChunky()
        {
            Assert.AreEqual("C", ArtLook.Parse(new[] { "game", "--look=character-male-a" }), "--look is the character, not the art");
            Assert.AreEqual("C", ArtLook.Parse(new[] { "game" }));
            Assert.AreEqual("", ArtLook.Parse(new[] { "game", "--art=0" }), "--art=0: the old look");
            Assert.AreEqual("", ArtLook.Parse(new[] { "game", "--art=old" }));
            Assert.AreEqual("C", ArtLook.Parse(new[] { "game", "--art=Z" }));
            Assert.AreEqual("A", ArtLook.Parse(new[] { "game", "--art=a" }));
            Assert.AreEqual("C", ArtLook.Parse(new[] { "game", "--join=x", "--art=C" }));
            if (Mats.NoGraphics)
                Assert.IsFalse(ArtLook.On, "no look where nothing draws");
            var m = Mats.Template(Mats.LitName);
            Assert.AreEqual(Mats.LitShader, m.shader.name, "C keeps URP Lit");
        }

        [Test]
        public void ExposurePerModeRoofAndCasino()
        {
            float b = ArtLook.BaseExposure;
            Assert.AreEqual(b, ArtLook.ExposureFor("sprinkler_jump", "", false), 1e-5f, "an outdoor mode: the base");
            Assert.AreEqual(b + ArtLook.RoofExposure, ArtLook.ExposureFor("sprinkler_jump", "", true), 1e-5f, "under a roof: brighter");
            Assert.Greater(ArtLook.ExposureFor("elevator", "", false), b, "the night shaft: brighter");
            Assert.AreEqual(b + ArtLook.PlaceExposure["casino"], ArtLook.ExposureFor("lobby", "casino", true), 1e-5f,
                "the casino has its own exposure (no roof extra on top)");
        }

        [Test]
        public void BevelBoxFitsTheCube()
        {
            var size = new Vector3(4f, 0.2f, 1f);
            var m = ArtMesh.Box(size);
            Assert.AreEqual(44, m.triangles.Length / 3, "6 face quads + 12 edge quads + 8 corner triangles");
            var b = m.bounds;
            Assert.AreEqual(Vector3.zero.x, b.center.x, 1e-4f);
            Assert.AreEqual(1f, b.size.x, 1e-4f);
            Assert.AreEqual(1f, b.size.y, 1e-4f);
            Assert.AreEqual(1f, b.size.z, 1e-4f);
            var v = m.vertices;
            var n = m.normals;
            var t = m.triangles;
            for (int i = 0; i < t.Length; i += 3)
            {
                var a = Vector3.Scale(v[t[i]], size);
                var c = Vector3.Cross(Vector3.Scale(v[t[i + 1]], size) - a, Vector3.Scale(v[t[i + 2]], size) - a);
                var nw = new Vector3(n[t[i]].x / size.x, n[t[i]].y / size.y, n[t[i]].z / size.z);
                Assert.Greater(Vector3.Dot(c, nw), 0f, "triangle " + i / 3 + " winds to its normal");
                Assert.Greater(Vector3.Dot(a, nw), 0f, "triangle " + i / 3 + " faces out");
            }
            Assert.AreSame(m, ArtMesh.Box(size), "one mesh per size");
        }

        [Test]
        public void LatheFacesOut()
        {
            var m = ArtMesh.Lathe(new[] { new Vector2(0.3f, 0), new Vector2(0.35f, 0.5f), new Vector2(0.3f, 1f) }, 12);
            var v = m.vertices;
            var t = m.triangles;
            var mid = new Vector3(0, 0.5f, 0);
            for (int i = 0; i < t.Length; i += 3)
            {
                var c = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                var centre = (v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f;
                if (c.sqrMagnitude < 1e-12f)
                    continue;
                Assert.Greater(Vector3.Dot(c, centre - mid), 0f, "triangle " + i / 3 + " faces out");
            }
        }
    }
}
