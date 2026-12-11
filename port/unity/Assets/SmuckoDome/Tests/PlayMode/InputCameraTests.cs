using System.Collections;
using NUnit.Framework;
using SmuckoDome.Game.Camera;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>Step 4 plumbing: a real client's keyboard -> InputSampler -> InputMsg -> the server's queue -> its party
    /// body walks; the camera rig follows the client's own puppet and gives the aim.</summary>
    public class InputCameraTests
    {
        [UnityTest]
        public IEnumerator ClientKeyboardWalksItsBodyOnTheServer()
        {
            using var srv = SessionPeer.Server(LabPort.At(12));
            using var cl = SessionPeer.Client("Walker");
            var lab = new LabRunner(srv);
            srv.Session.ServerLoadMode("netlab");
            lab.Platform(new Vec3(0, 0, 0));
            var sampler = new InputSampler { IgnoreFocus = true };
            cl.Session.Sampler = sampler;
            var rig = CameraRig.Create(cl.Session, sampler.Controls);
            cl.Session.RigImpl = rig;
            // A headless runner never has focus: by default the Input System then resets and ignores devices.
            var keepBg = InputSystem.settings.backgroundBehavior;
            var keepEd = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var kb = InputSystem.AddDevice<Keyboard>();
            try
            {
                cl.Node.StartClient("127.0.0.1", LabPort.At(12));
                yield return NetHandshakeTests.Until(() => cl.Net.MyId != 0 && cl.Session.PlayersByPeer.ContainsKey(cl.Net.MyId), 5, "own body on the client");
                int pid = cl.Net.MyId;
                var body = (PlayerBody)srv.Session.PlayersByPeer[pid];
                yield return new WaitForSecondsRealtime(0.8f);   // land and settle
                var start = body.Position;
                Assert.AreEqual(Roster0Color(srv, pid), body.Color, "the roster colour went into the spawn data");

                InputSystem.QueueStateEvent(kb, new KeyboardState(Key.W));
                InputSystem.Update();
                yield return new WaitForSecondsRealtime(1.0f);
                var moved = body.Position - start;
                double hs = new Vec2(body.Velocity.X, body.Velocity.Z).Length();
                var inp = srv.Session.Inputs[pid];
                Debug.Log("PCLAB input: moved " + moved + " hs=" + hs.ToString("F2") + " raw=" + inp.Raw + " move=" + inp.Move
                    + " aim=" + inp.Aim + " cam=" + inp.CamOrigin + " client puppet=" + cl.Session.PlayersByPeer[pid].Position);
                Assert.AreEqual(new Vec2(0, -1), inp.Raw, "W = stick up (Godot y down = back)");
                Assert.Less(moved.Z, -2.5f, "walked forward (-Z) with the camera behind");
                Assert.Less(System.Math.Abs(moved.X), 0.3f);
                Assert.AreEqual(4.9, hs, 0.1, "the party walk speed");
                Assert.Less(inp.Aim.Z, -0.8f, "aims forward (camera yaw 0)");
                Assert.Less(inp.Aim.Y, -0.2f, "and down at the default pitch -22");
                Assert.IsTrue(float.IsFinite(inp.CamOrigin.X), "the camera origin travels with the input");
                Assert.Less(Vec3.Distance(inp.CamOrigin, body.Position), 18f, "within CAM_ORIGIN_MAX of the body");

                InputSystem.QueueStateEvent(kb, new KeyboardState(Key.W, Key.LeftShift));
                InputSystem.Update();
                yield return new WaitForSecondsRealtime(1.0f);
                hs = new Vec2(body.Velocity.X, body.Velocity.Z).Length();
                Debug.Log("PCLAB input sprint: hs=" + hs.ToString("F2"));
                Assert.AreEqual(7.36, hs, 0.1, "the party sprint speed");

                InputSystem.QueueStateEvent(kb, new KeyboardState());
                InputSystem.Update();
                yield return new WaitForSecondsRealtime(0.5f);
                Assert.Less(new Vec2(body.Velocity.X, body.Velocity.Z).Length(), 0.25, "stopped");
                var puppet = cl.Session.PlayersByPeer[pid];
                Assert.Less(Vec3.Distance(puppet.Position, body.Position), 0.1f, "the client's puppet is where the server body is");
                Assert.Less(Vec3.Distance(rig.CamPosition, puppet.DrawnPosition), 9f, "the camera follows the own body");
            }
            finally
            {
                InputSystem.RemoveDevice(kb);
                InputSystem.settings.backgroundBehavior = keepBg;
                InputSystem.settings.editorInputBehaviorInPlayMode = keepEd;
                sampler.Dispose();
                Object.Destroy(rig.gameObject);
            }
        }

        static SmuckoDome.Core.Gd.Rgba Roster0Color(SessionPeer srv, int pid) => srv.Roster.Players[pid].Color;
    }
}
