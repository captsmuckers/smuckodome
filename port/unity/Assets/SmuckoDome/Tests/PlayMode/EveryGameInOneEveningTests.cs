using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.App;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// Every game in one session, as an evening goes: from the yard into each game and back, once in the vote's order and once the other
    /// way round, a host and one joined player on one connection. (2026-12-23: after a race, Lunch Wars couldn't load: two games' messages
    /// had one number, which a test that loads a single game never sees.) No exception or error on either machine, both in the game with
    /// both bodies, both back in the yard.
    /// </summary>
    public class EveryGameInOneEveningTests
    {
        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator EveryGameInOneEvening()
        {
            var kids = new List<SessionPeer>();
            var bad = new List<string>();
            string at = "the start";
            void Heard(string text, string stack, LogType type)
            {
                if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert)
                    bad.Add(at + ": " + text + "\n    " + string.Join("\n    ", stack.Split('\n').Take(4)));
            }
            LogAssert.ignoreFailingMessages = true;   // (gathered instead: one bad game shouldn't hide the next)
            Application.logMessageReceived += Heard;
            try
            {
                ushort port = LabPort.At(4);
                var reg = new ModeRegistry();
                using var srv = SessionPeer.Server(port, dedicated: false, modes: reg);
                var gs = srv.Session;
                gs.ServerLoadMode("lobby");
                yield return srv.UntilTicks(() => gs.Mode is LobbyMode && gs.PlayersByPeer.ContainsKey(1), 15, "the yard");
                var ann = DeadlineLabTests.Join(port, "Ann", kids);
                int aid = 0;
                bool Both(string id) => gs.ModeId == id && ann.Session.ModeId == id && gs.PlayersByPeer.ContainsKey(1) && gs.PlayersByPeer.ContainsKey(aid)
                    && ann.Session.PlayersByPeer.ContainsKey(1) && ann.Session.PlayersByPeer.ContainsKey(aid);
                yield return srv.UntilTicks(() =>
                {
                    foreach (var kv in srv.Roster.Players)
                        if (kv.Value.Name == "Ann") aid = kv.Key;
                    return aid != 0 && Both("lobby");
                }, 30, "Ann in the yard");

                // Loads it on both machines; what goes wrong is written down, and the evening goes on.
                IEnumerator Load(string id)
                {
                    try { gs.ServerLoadMode(id); }
                    catch (Exception e) { bad.Add(at + ": loading " + id + " threw on the host: " + e.Message + "\n    " + string.Join("\n    ", (e.StackTrace ?? "").Split('\n').Take(4))); }
                    float t = Time.realtimeSinceStartup;
                    while (!Both(id) && Time.realtimeSinceStartup - t < 40f)
                        yield return null;
                    if (!Both(id))
                        bad.Add(at + ": " + id + " isn't there after 40 s (host " + gs.ModeId + " with " + gs.PlayersByPeer.Count + " bodies, Ann " + ann.Session.ModeId + " with " + ann.Session.PlayersByPeer.Count + ")");
                    for (int i = 0; i < 20; i++)   // (a moment of the game itself)
                        yield return new WaitForFixedUpdate();
                }

                var games = reg.Ids.Where(id => id != "lobby" && id != "template").ToList();
                Assert.Greater(games.Count, 20, "the games");
                foreach (var (name, list) in new[] { ("in order", games), ("in reverse", Enumerable.Reverse(games).ToList()) })
                {
                    string before = "the yard";
                    foreach (var id in list)
                    {
                        at = name + ", " + id + " after " + before;
                        yield return Load(id);
                        at = name + ", the yard after " + id;
                        yield return Load("lobby");
                        before = id;
                    }
                }
                Debug.Log("PCLAB every_game games " + games.Count + " twice, bad " + bad.Count);
            }
            finally
            {
                Application.logMessageReceived -= Heard;
                LogAssert.ignoreFailingMessages = false;
                foreach (var k in kids)
                    k.Dispose();
            }
            Assert.IsEmpty(bad, bad.Count + " things went wrong:\n" + string.Join("\n", bad.Take(12)));
        }
    }
}
