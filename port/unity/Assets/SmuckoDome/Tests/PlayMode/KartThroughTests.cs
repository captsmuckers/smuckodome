using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.World;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Modes.Kart;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// Karts collide in discrete steps (KartDrive: no hitch at whatever they brush), so nothing but the look-ahead keeps a fast one on this side of a
    /// thin wall. Here every kart of a field is thrown at the walls, at the best boost there is, from all round the lap and at six angles:
    /// its middle never crosses a standing surface from one tick to the next.
    /// </summary>
    public class KartThroughTests
    {
        const float Fast = 32f;

        [UnityTest]
        public IEnumerator NoKartGoesThroughAWall([Values("court", "park", "volcano", "snow", "factory", "harbour", "alley", "haunted", "jungle", "space", "neon", "beach")] string track)
        {
            KartRaceMode.LabOverride = "kart";
            KartRaceMode.TrackArg = track;
            KartRaceMode.CupState = null;
            KartRaceMode.ItemsOff = true;
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("kart");
                var m = (KartRaceMode)srv.Session.Mode!;
                for (int i = 0; i < 60 * 15 && m.Race!.State != "race"; i++)
                    srv.Session.Tick();
                Assert.AreEqual("race", m.Race!.State);
                var shots = new Queue<(double S, float Turn)>();
                for (double s = 0.0; s < m.T!.LapLen; s += 12.0)
                    foreach (float a in new[] { -90f, -50f, -22f, 22f, 50f, 90f })
                        shots.Enqueue((s, a));
                var through = new List<string>();
                int thrown = 0, met = 0;
                float top = 0f;
                var scene = srv.Session.PhysicsScene;
                int mask = PhysicsLayers.UnityMaskOf(1);
                while (shots.Count > 0)
                {
                    var flying = new List<(KartRaceMode.Racer R, Rigidbody Rb, string What)>();
                    foreach (var r in m.Racers)
                    {
                        if (shots.Count == 0 || !r.Kart.Valid)
                            break;
                        var (s, turn) = shots.Dequeue();
                        var at = m.Race.RoadAt(s, 0.0).ToUnity() + Vector3.up * 0.5f;
                        var way = m.Race.RoadAt((s + 3.0) % m.T.LapLen, 0.0).ToUnity() + Vector3.up * 0.5f - at;
                        way.y = 0f;
                        var dir = Quaternion.Euler(0f, turn, 0f) * way.normalized;
                        var rb = r.Kart.GetComponent<Rigidbody>();
                        rb.position = at;
                        rb.rotation = Quaternion.LookRotation(dir);
                        r.Kart.transform.SetPositionAndRotation(at, rb.rotation);
                        rb.linearVelocity = dir * Fast;
                        rb.angularVelocity = Vector3.zero;
                        r.R.C.Give(1.5, 1.6);
                        r.R.Laps = 0;
                        flying.Add((r, rb, s.ToString("0") + " m, " + turn + " deg"));
                        thrown++;
                    }
                    Physics.SyncTransforms();
                    var was = new Vector3[flying.Count];
                    var hitWall = new bool[flying.Count];
                    for (int k = 0; k < was.Length; k++)
                        was[k] = flying[k].Rb.position;
                    for (int i = 0; i < 40; i++)
                    {
                        srv.Session.Tick();
                        for (int k = 0; k < flying.Count; k++)
                        {
                            if (!flying[k].R.Kart.Valid)
                                continue;
                            var p = flying[k].Rb.position;
                            var d = p - was[k];
                            top = Mathf.Max(top, d.magnitude < 3f ? d.magnitude * 60f : 0f);
                            hitWall[k] |= flying[k].R.D.WallT > 0.0;
                            // (a rescue is a jump, not a drive)
                            if (d.magnitude > 0.02f && d.magnitude < 3f
                                && scene.Raycast(was[k] + Vector3.up * 0.3f, d.normalized, out var h, d.magnitude, mask, QueryTriggerInteraction.Ignore)
                                && h.collider.attachedRigidbody == null && Mathf.Abs(h.normal.y) < 0.5f)
                                through.Add(flying[k].What + ": " + h.collider.name + " at " + h.point.ToString("0.0") + ", " + (d.magnitude * 60f).ToString("0") + " m/s");
                            was[k] = p;
                        }
                    }
                    foreach (bool b in hitWall)
                        met += b ? 1 : 0;
                    yield return null;
                }
                Debug.Log("PCLAB kart_through " + track + ": " + thrown + " throws, " + met + " met a wall, fastest " + top.ToString("0.0") + " m/s, through: " + through.Count + " " + string.Join("; ", through.GetRange(0, Math.Min(12, through.Count))));
                Assert.Greater(met, thrown / 10, "it did throw them at walls");
                Assert.Greater(top, 25f, "fast enough to mean something");
                Assert.IsEmpty(through);
            }
            finally
            {
                KartRaceMode.ItemsOff = false;
                KartRaceMode.LabOverride = "";
                KartRaceMode.TrackArg = "";
            }
        }
    }
}
