using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Camera;
using SmuckoDome.Game.Entities;
using SmuckoDome.Modes.Kart;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// The owner, 2026-12-21: "the kart itself gets blurry". It was drawn at its last physics pose, 60 times a second, against a camera that glides at
    /// the screen's own rate. Here the real rig follows a kart flat out up the straight at 60, 144 and 240 frames a second (none of
    /// them quite even), and what's on the kart is measured on a 1080p screen: how far each frame is off the line between its neighbours.
    /// </summary>
    public class KartSharpTests
    {
        static double Jitter(double fps, bool between, out double worstDriver, out double lateBy)
        {
            KartRaceMode.LabOverride = "kart_drift";   // (the host goes straight up the road for its first 6 seconds)
            KartRaceMode.CupState = null;
            KartRaceMode.LastTrack = "";
            KartLook.Between = between;
            GameObject? rigGo = null;
            worstDriver = lateBy = 0.0;
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("kart");
                var m = (KartRaceMode)srv.Session.Mode!;
                var rig = CameraRig.Create(srv.Session, null);
                rigGo = rig.gameObject;
                rig.enabled = false;
                srv.Session.RigImpl = rig;
                rig.ResetFor(m);
                rig.Cam.aspect = 16f / 9f;
                double acc = 0.0, now = 0.0;
                srv.Session.TickClock = () => acc * 60.0;
                var rnd = new System.Random(5);
                KartLook? look = null;
                Transform? spot = null;
                var on = new List<Vector2>();
                var driver = new List<Vector2>();
                for (int f = 0; now < 6.55; f++)
                {
                    double dt = 1.0 / fps * (0.85 + 0.3 * rnd.NextDouble());
                    now += dt;
                    for (acc += dt; acc >= 1.0 / 60.0; acc -= 1.0 / 60.0)
                        srv.Session.Tick();
                    if (!srv.Session.PlayersByPeer.TryGetValue(1, out var p) || !(p.Vehicle is VehicleBody kart))
                        continue;
                    if (look == null)
                    {
                        look = KartLook.On(kart, m);
                        look.enabled = false;
                        kart.GetComponent<KartLookBack>().enabled = false;
                        spot = new GameObject("spot").transform;
                        spot.SetParent(kart.transform, false);
                        spot.localPosition = new Vector3(0.4f, 0.1f, -0.8f);
                    }
                    look.Undo();
                    look.Seat();
                    rig.Frame(dt, false);
                    look.Draw((float)dt);
                    lateBy = Math.Max(lateBy, now > 5.0 ? Vector3.Distance(kart.DrawnPose.position, kart.transform.position) : 0.0);
                    if (now < 5.4 || kart.Velocity.Length() < 18f)
                        continue;
                    Vector2 Px(Vector3 w)
                    {
                        var v = rig.Cam.WorldToViewportPoint(w);
                        return new Vector2(v.x * 1920f, v.y * 1080f);
                    }
                    on.Add(Px(spot!.position));
                    driver.Add(Px(((PlayerBody)p).DrawnPose.position));
                }
                double Worst(List<Vector2> l)
                {
                    double w = 0.0;
                    for (int i = 1; i < l.Count - 1; i++)
                        w = Math.Max(w, (l[i] - (l[i - 1] + l[i + 1]) * 0.5f).magnitude);
                    return w;
                }
                Assert.Greater(on.Count, fps * 0.6, "it drove");
                worstDriver = Worst(driver);
                return Worst(on);
            }
            finally
            {
                if (rigGo != null)
                    UnityEngine.Object.Destroy(rigGo);
                KartRaceMode.LabOverride = "";
                KartLook.Between = true;
            }
        }

        [UnityTest]
        public IEnumerator TheKartIsSharpAtAnyFrameRate()
        {
            var bad = new List<string>();
            foreach (double fps in new[] { 60.0, 144.0, 240.0 })
            {
                double was = Jitter(fps, false, out double wasDriver, out _);
                yield return null;
                double now = Jitter(fps, true, out double nowDriver, out double late);
                yield return null;
                Debug.Log(GdFormat.F("PCLAB kart_sharp %d fps: jitter on a 1080p screen %.2f px drawn at the ticks, %.2f px between them (the driver %.2f / %.2f); drawn at most %.2f m behind the physics", (long)fps, was, now, wasDriver, nowDriver, late));
                if (now > 1.0 || nowDriver > 1.0)
                    bad.Add(fps + " fps: " + now + " / " + nowDriver);
                Assert.Less(late, 0.36, "a tick late at most");
            }
            Assert.IsEmpty(bad, string.Join("; ", bad));
        }

        /// <summary>The PC saw a kart at 26 m/s move 0.24 m in one tick and 0.43 in the next. Eight CPUs race: every tick a kart moves as far as its speed
        /// says, unless a wall, another kart or a rescue had a hand in it.</summary>
        [UnityTest]
        public IEnumerator NoKartHitches([Values("court", "park", "volcano", "snow", "factory", "harbour", "alley", "haunted", "jungle")] string track)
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
                var was = new Dictionary<int, (Vector3 P, Vector3 V, bool Gnd)>();
                var said = new List<string>();
                long steps = 0;
                for (int i = 0; i < 60 * 75; i++)
                {
                    srv.Session.Tick();
                    foreach (var r in m.Racers)
                    {
                        var rb = r.Kart.GetComponent<Rigidbody>();
                        var (p, v) = (rb.position, rb.linearVelocity);
                        if (was.TryGetValue(r.Kart.Eid, out var w) && m.Race!.State == "race" && w.V.magnitude > 10f && v.magnitude > 10f)
                        {
                            bool alone = r.D.WallT <= 0.0 && r.R.HazT <= 0.0 && !m.Racers.Exists(o => o != r && Vector3.Distance(o.Kart.transform.position, p) < 3f);
                            float moved = (p - w.P).magnitude, due = v.magnitude / 60f;
                            if (alone && moved < 3f)
                            {
                                steps++;
                                if (moved < due * 0.8f)
                                    said.Add(p.ToString("0.0") + " moved " + moved.ToString("0.000") + " of " + due.ToString("0.000") + " m, up " + (r.Kart.Position.Y - m.T!.GroundH(new System.Numerics.Vector2(r.Kart.Position.X, r.Kart.Position.Z))).ToString("0.00") + (r.R.C.Gnd ? " on the ground" : " in the air") + (w.Gnd ? "" : ", just landed"));
                            }
                        }
                        was[r.Kart.Eid] = (p, v, r.R.C.Gnd);
                    }
                    if (i % 300 == 0)
                        yield return null;
                }
                Debug.Log("PCLAB kart_hitch " + track + ": " + said.Count + " short steps of " + steps + ": " + string.Join("; ", said.GetRange(0, Math.Min(8, said.Count))));
                Assert.IsEmpty(said);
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
