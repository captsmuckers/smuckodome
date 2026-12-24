using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.App.Yard;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Entities;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>The look of the yard's four games is a look only: what's solid is where it was when they were coloured boxes, what's drawn for a ball, a
    /// pin, a sack or a can has no collider and is as big as its body, and the net moves for a ball and comes to rest.</summary>
    public class YardGamesLookTests
    {
        /// <summary>Every solid part (yard metres: middle, size), as built before 2026-12-23.</summary>
        static readonly float[][] Solids =
        {
            new[] { 23f, 1.9f, -19.45f, 0.2f, 3.8f, 0.2f }, new[] { 23f, 3.35f, -18.95f, 1.8f, 1.1f, 0.08f },
            new[] { 28f, 0.03f, 13.6f, 2f, 0.06f, 14.8f }, new[] { 26.92f, 0.16f, 12.75f, 0.16f, 0.32f, 15.5f }, new[] { 29.08f, 0.16f, 12.75f, 0.16f, 0.32f, 15.5f },
            new[] { 28f, 0.6f, 5f, 2.4f, 1.2f, 0.25f }, new[] { 30.2f, 0.2f, 21.5f, 0.7f, 0.4f, 0.7f },
            new[] { -27.43f, 0.15f, -13f, 0.44f, 0.3f, 2.2f }, new[] { -26.57f, 0.15f, -13f, 0.44f, 0.3f, 2.2f },
            new[] { -27f, 0.15f, -13.955f, 0.42f, 0.3f, 0.29f }, new[] { -27f, 0.15f, -12.645f, 0.42f, 0.3f, 1.49f },
            new[] { -20f, 0.95f, -13f, 3f, 0.1f, 0.45f }, new[] { -21.2f, 0.45f, -13f, 0.15f, 0.9f, 0.5f }, new[] { -18.8f, 0.45f, -13f, 0.15f, 0.9f, 0.5f },
            new[] { -20f, 0.8f, -14.6f, 4f, 1.6f, 0.1f },
        };

        [UnityTest]
        public IEnumerator WhatIsSolidIsWhereItWas()
        {
            using var srv = SessionPeer.Server(LabPort.At(4), dedicated: false, modes: new ModeRegistry());
            srv.Session.ServerLoadMode("lobby");
            yield return null;
            var yard = ((LobbyMode)srv.Session.Mode!).transform;
            var all = new List<BoxCollider>(yard.GetComponentsInChildren<BoxCollider>());
            bool At(BoxCollider c, Vector3 p, Vector3 s) => c.transform.parent == yard && (c.transform.position - p).magnitude < 0.002f
                && (Vector3.Scale(c.size, c.transform.lossyScale) - s).magnitude < 0.002f && c.enabled && !c.isTrigger;
            foreach (var a in Solids)
                Assert.AreEqual(1, all.FindAll(c => At(c, new Vector3(a[0], a[1], -a[2]), new Vector3(a[3], a[4], a[5]))).Count, "at " + a[0] + ", " + a[1] + ", " + a[2]);
            var rim = all.FindAll(c => c.transform.parent == yard && (c.size - new Vector3(0.28f, 0.05f, 0.05f)).magnitude < 0.001f);
            Assert.AreEqual(10, rim.Count);
            foreach (var c in rim)
                Assert.AreEqual(0.5f, (c.transform.position - new Vector3(23f, 2.9f, 18.4f)).magnitude, 0.002f);
            var lane = all.Find(c => At(c, new Vector3(28f, 0.03f, -13.6f), new Vector3(2f, 0.06f, 14.8f)));
            Assert.AreEqual(0.15f, lane.sharedMaterial.dynamicFriction, 1e-4f);
            Assert.AreEqual(PhysicsMaterialCombine.Minimum, lane.sharedMaterial.frictionCombine);
        }

        [Test]
        public void EveryLooseThingHasALookOfItsOwnSize()
        {
            YardGamesLook.Register();
            foreach (var (toy, size) in new[] { ("basketball", new Vector3(0.38f, 0.38f, 0.38f)), ("bowling", new Vector3(0.44f, 0.44f, 0.44f)), ("pin", new Vector3(0.22f, 0.56f, 0.22f)),
                ("beanbag", new Vector3(0.32f, 0.12f, 0.32f)), ("can", new Vector3(0.14f, 0.22f, 0.14f)) })
                for (int i = 0; i < 5; i++)
                {
                    var model = (string)YardProps.Data("prop", toy)["model"]!;
                    Assert.IsTrue(PropBody.Made.TryGetValue(model, out var made), toy + " asks for " + model);
                    var g = new GameObject("body");
                    try
                    {
                        made(g.transform);
                        Assert.IsNull(g.GetComponentInChildren<Collider>(), model);
                        var b = g.GetComponentInChildren<MeshFilter>().sharedMesh.bounds;
                        for (int k = 0; k < 3; k++)
                            Assert.AreEqual(size[k], b.size[k], 0.03f, model + " axis " + k);
                        Assert.AreEqual(-size.y * 0.5f, b.min.y, 0.008f, model + " stands on the ground");
                    }
                    finally { Object.DestroyImmediate(g); }
                }
        }

        [UnityTest]
        public IEnumerator TheNetGivesWayAndComesToRest()
        {
            YardGamesLook.Register();
            var ring = new GameObject("ring");
            var ball = new GameObject("ball");
            float keep = Time.captureDeltaTime;
            Time.captureDeltaTime = 1f / 60f;
            try
            {
                var net = ring.AddComponent<HoopNet>();
                net.Weave(new Material(SmuckoDome.Game.World.Mats.Template(SmuckoDome.Game.World.Mats.LitName)), Vector2.zero);
                ball.transform.position = new Vector3(0.1f, 0.4f, 0f);
                PropBody.Made["yard/basketball"](ball.transform);
                yield return null;
                float most = 0f, v = 2f;
                for (int i = 0; i < 60; i++)
                {
                    v += 9.8f / 60f;
                    ball.transform.position += Vector3.down * (v / 60f);
                    yield return null;
                    most = Mathf.Max(most, net.Swing);
                }
                Assert.Greater(most, 0.05f, "it moved");
                Assert.Less(most, 0.45f, "not out of its place");
                for (int i = 0; i < 240; i++)
                    yield return null;
                Assert.Less(net.Swing, 0.003f, "and hangs still");
            }
            finally
            {
                Time.captureDeltaTime = keep;
                Object.DestroyImmediate(ring);
                Object.DestroyImmediate(ball);
            }
        }

        [Test]
        public void TheScoresReadAsTheRulesWriteThem()
        {
            Assert.AreEqual(("7", "Ann"), ScoreFace.Read("BEST STREAK\n7 by Ann", true));
            Assert.AreEqual(("Ann: B", "STRIKE!"), ScoreFace.Read("LAST ROLL\nAnn: B: STRIKE!", false));
            Assert.AreEqual(("0", "nobody yet"), ScoreFace.Read("BEST STREAK\n-", true));
            Assert.AreEqual(("", "- - -"), ScoreFace.Read("LAST ROLL\n-", false));
        }
    }
}
