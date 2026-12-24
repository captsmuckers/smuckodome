using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Game;
using SmuckoDome.Net;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>Hosting while another game on this computer has the port: the host is told, and nothing says it's listening.</summary>
    public class HostPortTests
    {
        const BindingFlags Own = BindingFlags.NonPublic | BindingFlags.Instance;

        [UnityTest]
        public IEnumerator ATakenPortIsNoticed()
        {
            ushort port = LabPort.At(1);
            using var first = SessionPeer.Server(port);   // (it says it's listening, and is)
            LogAssert.Expect(LogType.Error, new Regex("Server failed to start"));
            using (var second = NetNode.Server("srv2", port, false, allowMultiple: true))
                Assert.IsFalse(second.StartServer(port), "the port is taken");
            yield return null;
            using var ann = SessionPeer.Client("Ann");
            ann.Node.StartClient("127.0.0.1", port);
            yield return NetHandshakeTests.Until(() => first.Roster.Players.Count == 1, 10, "the first one goes on");
        }

        [UnityTest]
        public IEnumerator TheHostIsToldAndNotLeftAlone()
        {
            ushort port = LabPort.At(2);
            using var other = new System.Net.Sockets.UdpClient(port);   // (the other game)
            var go = new GameObject("app");
            go.SetActive(false);   // (no Awake: it would read the test run's command line)
            var app = go.AddComponent<AppEntry>();
            app.AllowMultiple = true;
            var log = new List<string>();
            void Heard(string text, string stack, LogType type) => log.Add(text);
            Application.logMessageReceived += Heard;
            try
            {
                LogAssert.Expect(LogType.Error, new Regex("Server failed to start"));
                LogAssert.Expect(LogType.Error, new Regex("could not listen on port"));
                typeof(AppEntry).GetMethod("StartServer", Own)!.Invoke(app, new object?[] { false, (int)port, "Host" });
                Assert.AreEqual("Another game is already running on this PC, so friends can't join this one. Close it and host again.", typeof(AppEntry).GetField("_dropped", Own)!.GetValue(app));
                Assert.IsFalse(log.Exists(l => l.Contains("listening")), "nothing says it listens");
            }
            finally
            {
                Application.logMessageReceived -= Heard;
                typeof(AppEntry).GetMethod("Shutdown", Own)!.Invoke(app, null);
                Object.Destroy(go);
            }
            yield return null;
        }
    }
}
