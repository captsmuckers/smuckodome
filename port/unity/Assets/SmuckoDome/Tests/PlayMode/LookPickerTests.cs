using System.Collections;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.App.Yard;
using SmuckoDome.Game;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.UI;
using UnityEngine;
using UnityEngine.TestTools;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// The mirror's look picker (hud.gd:459-530, menu.gd:228, main.gd:331): the look you pick is kept ([net] look, an
    /// unknown one reads as ""), a client sends its look right after register and the server's roster has it, the host
    /// starts with its own, and while the mirror is open your character faces the close-up camera.
    /// </summary>
    public class LookPickerTests
    {
        [SetUp]
        public void Fresh() => UserSettings.UseMemory();

        [Test]
        public void LookIsKept()
        {
            Assert.AreEqual("", UserSettings.Look, "nothing picked: from the name");
            UserSettings.Look = "character-male-c";
            Assert.AreEqual("character-male-c", UserSettings.Look);
            UserSettings.Look = "nobody";
            Assert.AreEqual("", UserSettings.Look, "an unknown look is a surprise");
            UserSettings.Set("net.look", "zombie-z");
            Assert.AreEqual("", UserSettings.Look, "a stored unknown one reads as empty");
        }

        [Test]
        public void FacesTheCamera()
        {
            foreach (var chest in new[] { new Vec3(-5.5f, 1f, 3.5f), new Vec3(-7f, 1.2f, 2.9f), new Vec3(-3.4f, 0.9f, 4.4f) })
            {
                var (cam, _) = Mirror.CloseUp(chest);
                var to = cam - chest.ToUnity();
                to.y = 0;
                var fwd = Mirror.FaceCamera(chest) * Vector3.forward;
                Assert.Greater(Vector3.Dot(fwd.normalized, to.normalized), 0.999f, "the character's front (+Z in Unity) points at the camera");
                Assert.AreEqual(0, fwd.y, 1e-4f, "only a turn");
            }
        }

        [UnityTest]
        public IEnumerator ClientSendsItsLook()
        {
            using var srv = SessionPeer.Server(LabPort.At(0), dedicated: false, modes: new ModeRegistry(), look: "character-female-d");
            Assert.AreEqual("character-female-d", srv.Roster.Players[1].Look, "net.gd:294 the host starts with its own");
            var node = SmuckoDome.Net.NetNode.Client("cl_Look", allowMultiple: true);
            SessionPeer.RegisterAll(node.Facade);
            var r = new Roster(node.Facade) { LocalName = "Looker", LocalLook = "character-male-b" };
            r.StartClient();
            node.Facade.Ready += r.SendRegister;
            using var cl = new SessionPeer(node, r, new ModeRegistry());
            cl.Node.StartClient("127.0.0.1", LabPort.At(0));
            yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 2, 10, "the client registered");
            int pid = cl.Net.MyId;
            yield return NetHandshakeTests.Until(() => srv.Roster.Players[pid].Look == "character-male-b", 10, "main.gd:331 set_look after register");
            yield return NetHandshakeTests.Until(() => cl.Roster.Players.TryGetValue(pid, out var e) && e.Look == "character-male-b", 10, "everyone gets it");
        }
    }
}
