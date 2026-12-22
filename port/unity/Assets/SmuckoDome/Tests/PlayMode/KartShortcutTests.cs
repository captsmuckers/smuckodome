using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game;
using SmuckoDome.Modes.Kart;
using SmuckoDome.Net;
using System.Collections.Generic;
using System.Collections;
using System.Linq;
using System;
using UnityEngine.TestTools;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>Every shortcut on every track is open the whole way, from the road it leaves to the road it comes back to (2026-12-22: Star Station's
    /// waste chute ended at a wall: every track's own test looked only between the shortcut's points, and the wall stood after the last).</summary>
    public class KartShortcutTests
    {
        [UnityTest]
        public IEnumerator OpenFromRoadToRoad([ValueSource(typeof(KartRace), nameof(KartRace.TrackIds))] string track)
        {
            KartRaceMode.LabOverride = "kart";
            KartRaceMode.TrackArg = track;
            KartRaceMode.CupState = null;
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(18), dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("kart");
                var m = (KartRaceMode)srv.Session.Mode!;
                for (int i = 0; i < 30; i++)
                    srv.Session.Tick();
                yield return null;
                var t = m.T!;
                Physics.SyncTransforms();
                var bad = new List<string>();
                foreach (var sc in t.Shortcuts)
                {
                    var way = new List<Vec2>(sc.Pts);
                    way.Insert(0, t.Wp[sc.From]);
                    way.Add(t.Wp[sc.To % t.Wp.Count]);
                    double half = Math.Min(sc.W * 0.5 - 0.4, 2.2);
                    for (int i = 0; i + 1 < way.Count; i++)
                    {
                        var d = Vec2.Normalize(way[i + 1] - way[i]);
                        var right = new Vec2(-d.Y, d.X);
                        float len = Vec2.Distance(way[i], way[i + 1]);
                        for (float s = 0f; s < len - 0.01f; s += 1f)
                            foreach (double lat in new[] { -half, -half * 0.5, 0.0, half * 0.5, half })
                            {
                                Vec2 a = way[i] + d * s + right * (float)lat, b = way[i] + d * Math.Min(len, s + 1f) + right * (float)lat;
                                double ya = t.SurfaceH(a), yb = t.SurfaceH(b);
                                if (Math.Abs(ya - yb) > 0.55)
                                    continue;   // (a jump's edge)
                                foreach (float y in new[] { 0.8f, 1.6f })
                                {
                                    Vec3 p = new Vec3(a.X, (float)ya + y, a.Y), q = new Vec3(b.X, (float)yb + y, b.Y);
                                    if (m.Ray(p, q) < 0.999 || m.Ray(q, p) < 0.999)
                                        bad.Add(string.Format("{0}, leg {1} of {2}, {3:0} m along, {4:0.0} m right, {5:0.0} m up: {6}", sc.Name, i, way.Count - 1, s, lat, y, p));
                                }
                            }
                    }
                }
                Assert.IsEmpty(bad, track + ": " + bad.Count + " places shut:\n" + string.Join("\n", bad.GetRange(0, Math.Min(14, bad.Count))));
            }
            finally
            {
                KartRaceMode.LabOverride = "";
                KartRaceMode.TrackArg = "";
                KartRaceMode.CupState = null;
            }
        }
    }
}
