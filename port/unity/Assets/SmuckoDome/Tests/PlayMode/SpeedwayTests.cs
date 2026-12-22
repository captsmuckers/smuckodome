using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.Space;
using SmuckoDome.Modes.Kart;
using UnityEngine;
using UnityEngine.TestTools;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>SMUCKODOME SPEEDWAY in the real physics (port-only): nothing solid on the road or its 3 m of runoff, and eight CPUs
    /// race three clean laps of it. (The course's own shape: port/tests/Kart.)</summary>
    public class SpeedwayTests
    {
        static long L(GdDict<string, object?> m, string k) => m.TryGetValue(k, out var v) && v != null ? Convert.ToInt64(v) : 0L;

        static SessionPeer Host(string lab)
        {
            KartRaceMode.LabOverride = lab;
            KartRaceMode.TrackArg = "court";
            KartRaceMode.CupState = null;
            KartRaceMode.LastTrack = "";
            var srv = SessionPeer.Server(LabPort.At(18), dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            srv.Session.ServerLoadMode("kart");
            return srv;
        }

        static void Done()
        {
            KartRaceMode.ItemsOff = false;
            KartRaceMode.LabOverride = "";
            KartRaceMode.TrackArg = "";
            KartRaceMode.CupState = null;
        }

        [UnityTest]
        public IEnumerator TheRoadAndItsRunoffAreClear()
        {
            try
            {
                using var srv = Host("kart_track_none");
                yield return null;
                var m = (KartRaceMode)srv.Session.Mode!;
                var t = m.T!;
                Assert.AreEqual("court", t.Id);
                var ps = srv.Session.PhysicsScene;
                Physics.SyncTransforms();
                var bad = new HashSet<string>();
                var cols = new Collider[32];
                int looked = 0, floor = 0;
                double edge = t.W * 0.5 + 3.0;
                for (int i = 0; i < t.Wp.Count; i++)
                {
                    Vec2 a = t.Wp[i], b = t.Wp[(i + 1) % t.Wp.Count];
                    var d = Vec2.Normalize(b - a);
                    var r = new Vec2(-d.Y, d.X);
                    // (past the ends too: the corners' outsides)
                    for (float s = -7f; s < Vec2.Distance(a, b) + 7f; s += 1f)
                        for (double lat = -8.65; lat <= 8.66; lat += 0.6)
                        {
                            var p = a + d * s + r * (float)lat;
                            if (t.RoadDist(p).D > edge - 0.35 || Math.Abs(p.Y) < 1.0f && Math.Abs(p.X) > 6.0f && Math.Abs(p.X) < 8.0f)
                                continue;   // (off the runoff; the start gate's legs)
                            looked++;
                            foreach (float y in new[] { 0.6f, 2f, 5f, 7.5f })
                            {
                                int n = ps.OverlapSphere(m.transform.TransformPoint(new Vec3(p.X, y, p.Y).ToUnity()), 0.34f, cols, 1, QueryTriggerInteraction.Ignore);
                                for (int k = 0; k < n; k++)
                                    if (cols[k].attachedRigidbody == null && cols[k].bounds.max.y > 0.05f)
                                        bad.Add(cols[k].name + " near " + p + " (" + cols[k].bounds + ")");
                            }
                            if (ps.Raycast(m.transform.TransformPoint(new Vec3(p.X, 0.5f, p.Y).ToUnity()), Vector3.down, 1f, 1, QueryTriggerInteraction.Ignore))
                                floor++;
                        }
                }
                Assert.Greater(looked, 8000, "it looked");
                Assert.AreEqual(looked, floor, "there's a floor everywhere");
                var list = new List<string>(bad);
                Assert.IsEmpty(list, list.Count + " in the way:\n" + string.Join("\n", list.GetRange(0, Math.Min(12, list.Count))));
            }
            finally { Done(); }
        }

        [UnityTest, Category("Slow")]
        public IEnumerator CpusRaceTheSpeedway()
        {
            try
            {
                KartRaceMode.ItemsOff = true;   // (the course alone; whole races with items: KartItemsTests)
                using var srv = Host("kart");
                var m = (KartRaceMode)srv.Session.Mode!;
                for (int tick = 0; !m.LabDone && tick < 330 * 60; tick++)
                {
                    srv.Session.Tick();
                    if (srv.Session.State == "results" && !m.LabDone)
                        break;
                    if (tick % 120 == 0)
                        yield return null;
                }
                Debug.Log("PCLAB speedway: " + GdJson.Stringify(m.LabM));
                Assert.IsTrue(m.LabDone, "the race ended");
                Assert.AreEqual(8L, L(m.LabM, "racers"));
                Assert.AreEqual(8L, L(m.LabM, "finished"), "everyone home");
                Assert.AreEqual(0L, L(m.LabM, "offtrack"), "nobody had to be put back on the road");
                Assert.AreEqual(0L, L(m.LabM, "unstuck"), "nobody got stuck");
                Assert.AreEqual(0L, L(m.LabM, "fell"));
            }
            finally { Done(); }
        }
    }
}
