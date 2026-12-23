using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Camera;
using SmuckoDome.Game.Entities;
using SmuckoDome.Modes.Kart;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>What a kart's camera goes through (a hook's post, a dragon's head: no collider, or it moves) doesn't fill the picture: behind a kart nothing right in front of the lens is
    /// drawn (CameraRig.NearMost). The camera moves exactly as without it, and the road and the walls keep every bit of themselves.</summary>
    public class KartLensTests
    {
        sealed class Run
        {
            public readonly List<(Vector3 P, Quaternion Q, float Fov)> Path = new List<(Vector3, Quaternion, float)>();
            public readonly List<float> Near = new List<float>();
            public int Holes;
            public float AfterWall, AfterYard;
        }

        static Run Drive(float most, bool wall)
        {
            var o = new Run();
            KartRaceMode.LabOverride = "kart_drift";   // (the host goes straight up the road for its first 6 seconds)
            KartRaceMode.CupState = null;
            KartRaceMode.LastTrack = "";
            float was = CameraRig.NearMost;
            CameraRig.NearMost = most;
            GameObject? rigGo = null;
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
                var phys = srv.Session.Physics as SmuckoDome.Game.SessionPhysics;
                for (int f = 0; f < 390; f++)
                {
                    srv.Session.Tick();
                    rig.Frame(1.0 / 60.0, false);
                    o.Path.Add((rig.Cam.transform.position, rig.Cam.transform.rotation, rig.Cam.fieldOfView));
                    o.Near.Add(rig.Cam.nearClipPlane);
                    // the nearest of the world along 45 lines through the picture: never left out
                    for (int x = 0; x < 9; x++)
                        for (int y = 0; y < 5; y++)
                        {
                            var ray = rig.Cam.ViewportPointToRay(new Vector3(x / 8f, y / 4f));
                            var eye = rig.Cam.transform.position;
                            float along = Vector3.Dot(ray.direction, rig.Cam.transform.forward), far = rig.Cam.nearClipPlane / along;
                            var hit = phys!.Ray(SmuckoDome.Game.Space.GdSpace.ToGd(eye), SmuckoDome.Game.Space.GdSpace.ToGd(eye + ray.direction * far), 1u);
                            if (hit != null && hit.Value.Entity == null)
                                o.Holes++;
                        }
                }
                if (wall)
                {
                    var w = new GameObject("wall");
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(w, srv.Session.Mode!.gameObject.scene);
                    w.transform.SetPositionAndRotation(rig.Cam.transform.position + rig.Cam.transform.forward * 1.1f + rig.Cam.transform.right * 1.1f, rig.Cam.transform.rotation);
                    w.AddComponent<BoxCollider>().size = new Vector3(0.6f, 6f, 0.6f);
                    Physics.SyncTransforms();
                    rig.Frame(0.0, false);
                    o.AfterWall = rig.Cam.nearClipPlane;
                }
                srv.Session.ServerLoadMode("lobby");
                for (int i = 0; i < 5; i++)
                {
                    srv.Session.Tick();
                    rig.Frame(1.0 / 60.0, false);
                }
                o.AfterYard = rig.Cam.nearClipPlane;
                return o;
            }
            finally
            {
                if (rigGo != null)
                    UnityEngine.Object.DestroyImmediate(rigGo);
                CameraRig.NearMost = was;
                KartRaceMode.LabOverride = "";
            }
        }

        [UnityTest]
        public IEnumerator WhatTheCameraGoesThroughIsLeftOut()
        {
            var on = Drive(CameraRig.NearMost, true);
            yield return null;
            var off = Drive(0f, false);
            yield return null;
            var open = on.Near.GetRange(240, 150);
            open.Sort();
            Debug.Log(GdFormat.F("PCLAB kart_lens: nothing drawn nearer than %.2f m (middle of 150 pictures), least %.2f, with a wall beside %.2f, back in the yard %.2f, holes %d", (double)open[75], (double)open[0],
                (double)on.AfterWall, (double)on.AfterYard, on.Holes));
            Assert.Greater(open[75], 0.9f, "on the open road");
            Assert.Less(on.AfterWall, 1.0f, "a wall 0.8 m ahead of the lens is drawn");
            Assert.AreEqual(0.05f, on.AfterYard, 1e-4f, "as ever outside a race");
            Assert.AreEqual(0, on.Holes, "nothing of the world itself is left out");
            for (int i = 0; i < on.Path.Count; i++)
            {
                Assert.AreEqual(off.Path[i].P, on.Path[i].P, "the camera goes where it always went, picture " + i);
                Assert.AreEqual(off.Path[i].Q, on.Path[i].Q);
                Assert.AreEqual(off.Path[i].Fov, on.Path[i].Fov);
            }
        }
    }
}
