using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Camera;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Modes.Kart;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>A joined player's camera knows what they drive: it turns with the vehicle, in a race and in the yard, for a passenger too, and is their own again once they're out.
    /// (2026-12-23, the PC: it asked the server's seat, which a joined machine never has, and stayed where it was while the kart turned under it.)</summary>
    public class JoinedDriverCameraTests
    {
        /// <summary>How far the view looks away from where v is heading, degrees.</summary>
        static float Off(CameraRig rig, VehicleBody v)
        {
            Vector3 f = v.transform.forward, c = rig.Cam.transform.forward;
            f.y = c.y = 0f;
            return Vector3.Angle(f, c);
        }

        static float Middle(List<float> l)
        {
            Assert.Greater(l.Count, 40, "it drove");
            l.Sort();
            return l[l.Count / 2];
        }

        static CameraRig RigOf(SessionPeer cl)
        {
            var rig = CameraRig.Create(cl.Session, null);
            rig.enabled = false;
            cl.Session.RigImpl = rig;
            rig.ResetFor(cl.Session.Mode!);
            rig.Cam.aspect = 16f / 9f;
            return rig;
        }

        static readonly InputFrame Ahead = InputFrame.Of(new System.Numerics.Vector2(0f, -1f), Buttons.None);

        [UnityTest]
        public IEnumerator InARaceItTurnsWithTheKart()
        {
            KartRaceMode.LabOverride = "kart_net";
            KartRaceMode.TrackArg = "park";
            KartRaceMode.CupState = null;
            KartRaceMode.LastTrack = "";
            var kids = new List<SessionPeer>();
            GameObject? rigGo = null;
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(1), dedicated: false, modes: new ModeRegistry());
                srv.Session.RequestMode("kart");
                yield return NetHandshakeTests.Until(() => srv.Session.Mode is KartRaceMode, 10, "the mode loaded");
                var cl = DeadlineLabTests.Join(LabPort.At(1), "Driver", kids);
                yield return NetHandshakeTests.Until(() => cl.Session.Mode is KartRaceMode c && c.T != null && c.Own != null, 40, "the friend has a kart");
                var m = (KartRaceMode)cl.Session.Mode!;
                KartLook.On(m.Own!, m);   // (as where it's drawn)
                var rig = RigOf(cl);
                rigGo = rig.gameObject;
                bool drifting = false;
                int held = 0;
                cl.Session.LocalBot = (pid, t) => KartFeelNetTests.Drive(m, ref drifting, ref held);   // (round the track)
                var off = new List<float>();
                float went = 0f, turned = 0f, was = 0f;
                for (float end = Time.realtimeSinceStartup + 80f; went < 25f && Time.realtimeSinceStartup < end;)   // (25 s of driving, round bends)
                {
                    rig.Frame(Time.deltaTime, false);
                    if (m.Own != null && m.Own.Velocity.Length() > 6f)
                    {
                        off.Add(Off(rig, m.Own));
                        went += Time.deltaTime;
                        turned += Mathf.Abs(Mathf.DeltaAngle(was, m.Own.transform.eulerAngles.y));
                        was = m.Own.transform.eulerAngles.y;
                    }
                    yield return null;
                }
                var me = (PlayerBody)cl.Session.PlayersByPeer[cl.Session.Net.MyId];
                float mid = Middle(off);
                Debug.Log("PCLAB joined_camera race: view against heading, middle " + mid.ToString("0") + " degrees; Vehicle " + (me.Vehicle != null) + ", RidingIn " + (me.RidingIn == m.Own));
                Assert.AreSame(m.Own, me.RidingIn);
                Assert.Greater(turned, 150f, "(it went round bends)");
                Assert.Less(mid, 30f, "the view turns with the kart");
                Assert.Greater(rig.Cam.nearClipPlane, 0.3f, "and what's right in front of the lens is left out for a friend too");
            }
            finally
            {
                if (rigGo != null)
                    UnityEngine.Object.Destroy(rigGo);
                foreach (var k in kids)
                    k.Dispose();
                KartRaceMode.LabOverride = KartRaceMode.TrackArg = "";
            }
        }

        [UnityTest]
        public IEnumerator InTheYardForDriverAndPassenger([Values(true, false)] bool drives)
        {
            var kids = new List<SessionPeer>();
            GameObject? rigGo = null;
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(1), dedicated: false, modes: new ModeRegistry());
                srv.Session.RequestMode("lobby");
                yield return NetHandshakeTests.Until(() => srv.Session.ModeId == "lobby", 10, "the yard");
                var cl = DeadlineLabTests.Join(LabPort.At(1), "Friend", kids);
                yield return NetHandshakeTests.Until(() => cl.Session.ModeId == "lobby" && cl.Session.PlayersByPeer.ContainsKey(cl.Session.Net.MyId), 30, "the friend is in it");
                int id = cl.Session.Net.MyId;
                var host = (PlayerBody)srv.Session.PlayersByPeer[1];
                var there = (PlayerBody)srv.Session.PlayersByPeer[id];
                var v = (VehicleBody)srv.Session.SpawnAt("vehicle", new System.Numerics.Vector3(0f, 1.0f, 14f), System.Numerics.Quaternion.Identity, new GdDict<string, object?> { ["kind"] = drives ? "cart" : "hottub" });
                foreach (var p in drives ? new[] { there } : new[] { host, there })
                {
                    p.Position = v.Position + new System.Numerics.Vector3(0f, 0.6f, 0f);
                    Assert.IsTrue(v.Enter(p), "in it");
                }
                Assert.AreSame(drives ? there : host, v.Driver);
                var me = (PlayerBody)cl.Session.PlayersByPeer[id];
                yield return NetHandshakeTests.Until(() => me.RidingIn != null, 5, "the friend's machine knows it");
                Assert.AreEqual(v.Eid, me.RidingIn!.Eid);
                Assert.IsNull(me.Vehicle, "(the server's word, never here)");
                var rig = RigOf(cl);
                rigGo = rig.gameObject;
                rig.Yaw += 2.2f;   // (looking somewhere else as they get in)
                srv.Session.LocalBot = (pid, t) => Ahead;
                cl.Session.LocalBot = (pid, t) => Ahead;
                var off = new List<float>();
                float first = -1f;
                for (float from = Time.realtimeSinceStartup; Time.realtimeSinceStartup < from + 6f;)
                {
                    rig.Frame(Time.deltaTime, false);
                    if (me.RidingIn is { } r)
                    {
                        first = first < 0f ? Off(rig, r) : first;
                        if (Time.realtimeSinceStartup > from + 4.5f)
                            off.Add(Off(rig, r));
                    }
                    yield return null;
                }
                Assert.Greater(first, 80f, "(it began looking elsewhere)");
                float mid = Middle(off);
                Debug.Log("PCLAB joined_camera yard " + (drives ? "driver" : "passenger") + ": view against heading, middle " + mid.ToString("0") + " degrees");
                Assert.Less(mid, 35f, "the view has come round behind the vehicle");
                v.Remove(there, false);
                yield return NetHandshakeTests.Until(() => me.RidingIn == null, 5, "out again, here too");
            }
            finally
            {
                if (rigGo != null)
                    UnityEngine.Object.Destroy(rigGo);
                foreach (var k in kids)
                    k.Dispose();
            }
        }
    }
}
