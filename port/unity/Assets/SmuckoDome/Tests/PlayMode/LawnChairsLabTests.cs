using System;
using System.Collections;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Modes.LawnChairs;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>Wave 2: the Lawn Chairs labs (games/lawn_chairs/game.gd:1422-1815) on RoundModeBase + Core ChairRules /
    /// ChairSeats, as a host (pid 1) ticked by hand, and a real client. Godot 4180e4f7 baselines (headless, --fixed-fps 60):
    /// lc_sit seated in 0.82 s (refused in the music); lc_tug one grab 1.15 s, two grabs 0.37 s, 1 slap holds, 3 slaps
    /// unseat, quick throw blocked, late throw unseats; lc_twists all ok (dog 5.0 s); lc_small 2 players, 3 stops, 39.95 s;
    /// lc_round12 12 players, stops 3, outs 8,2,1, 34.73 s; lc_three outs 1,1; lc_check ok; lc_overtime 1 overtime 5.9 s;
    /// lc_big 16 players, outs 10,3,2, 41.6 s (ok on this PC; GameDev-v3 saw a FAIL in a loaded 8-worker run).
    /// (The labs share LabPort +19.)</summary>
    public class LawnChairsLabTests
    {
        static IEnumerator Run(string lab, double maxSecs, Action<LawnChairsMode> check)
        {
            LawnChairsMode.LabOverride = lab;
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("lawn_chairs");
                var m = (LawnChairsMode)srv.Session.Mode!;
                int ticks = 0;
                while (!m.LabDone && ticks < maxSecs * 60 && srv.Session.Mode == m)
                {
                    for (int i = 0; i < 120 && !m.LabDone; i++, ticks++)
                        srv.Session.Tick();
                    yield return null;
                }
                var d = new GdDict<string, object?>();
                foreach (var kv in m.LabM)
                    if (!kv.Key.StartsWith("_", StringComparison.Ordinal))
                        d[kv.Key] = kv.Value;
                Debug.Log("PCLAB " + lab + ": " + GdJson.Stringify(d) + " game_s=" + (ticks / 60.0).ToString("F1"));
                Assert.IsTrue(m.LabDone, lab + " reported: " + GdJson.Stringify(d));
                Assert.IsFalse(m.LabM.Has("FAIL"), lab + ": " + GdJson.Stringify(d));
                check(m);
            }
            finally
            {
                LawnChairsMode.LabOverride = "";
            }
        }

        [UnityTest] public IEnumerator LcSit() => Run("lc_sit", 30, m => Assert.AreEqual(true, m.LabM["seated"]));
        [UnityTest] public IEnumerator LcTug() => Run("lc_tug", 60, m => Assert.AreEqual(true, m.LabM["late_throw_unseats"]));
        [UnityTest] public IEnumerator LcTwists() => Run("lc_twists", 80, m => Assert.AreEqual(true, m.LabM["dog_dropped"]));
        [UnityTest] public IEnumerator LcCheck() => Run("lc_check", 20, m => Assert.IsTrue(m.LabM.Has("A")));
        [UnityTest] public IEnumerator LcSmall() => Run("lc_small", 120, m => Assert.AreEqual(true, m.LabM["small_mode"]));
        [UnityTest] public IEnumerator LcThree() => Run("lc_three", 120, m => Assert.AreEqual(1L, m.LabM["winners"]));
        [UnityTest] public IEnumerator LcOvertime() => Run("lc_overtime", 120, m => Assert.AreEqual(1L, m.LabM["overtimes"]));
        [UnityTest] public IEnumerator LcRound12() => Run("lc_round12", 200, m => Assert.AreEqual(12L, m.LabM["players"]));
        [UnityTest] public IEnumerator LcBig() => Run("lc_big", 200, m => Assert.AreEqual(16L, m.LabM["players"]));

        /// <summary>Server + a real client (FishNet, real time): the client loads the yard and sees the chairs where the
        /// server has them; the radio's state reaches the client in the prop's flags.</summary>
        [UnityTest]
        public IEnumerator LcNet()
        {
            using var srv = SessionPeer.Server(LabPort.At(0), dedicated: false, modes: new ModeRegistry());
            var node = SmuckoDome.Net.NetNode.Client("cl_Lc", allowMultiple: true);
            SessionPeer.RegisterAll(node.Facade);
            var r = new Roster(node.Facade) { LocalName = "Lc" };
            r.StartClient();
            node.Facade.Ready += r.SendRegister;
            using var cl = new SessionPeer(node, r, new ModeRegistry());
            cl.Node.StartClient("127.0.0.1", LabPort.At(0));
            yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 2, 10, "the client registered");
            srv.Session.RequestMode("lawn_chairs");
            yield return NetHandshakeTests.Until(() => cl.Session.ModeId == "lawn_chairs", 10, "the client loads the yard");
            var m = (LawnChairsMode)srv.Session.Mode!;
            yield return NetHandshakeTests.Until(() => m.S.Stage == "music" && m.S.Chairs.Count > 0, 10, "the music starts");
            yield return new WaitForSeconds(0.5f);
            var c = m.S.Chairs[0];
            yield return NetHandshakeTests.Until(() => cl.Session.Entities.ContainsKey(c.Eid) && cl.Session.Entities.ContainsKey(m.S.Radio), 5, "the client has a chair and the radio");
            var se = (PropBody)srv.Session.Entities[c.Eid];
            var ce = (EntityBase)cl.Session.Entities[c.Eid];
            float gap = System.Numerics.Vector3.Distance(se.Position, ce.Position);
            int radio = (((EntityBase)cl.Session.Entities[m.S.Radio]).NetFlags >> 8) & 0xff;
            Debug.Log(GdFormat.F("PCLAB lc_net: %d chairs, chair gap %.2f m, client radio state %d (server %d), stage %s",
                (long)m.S.Chairs.Count, (double)gap, (long)radio, (long)((PropBody)srv.Session.Entities[m.S.Radio]).State, m.S.Stage));
            Assert.Less(gap, 0.3f);
            Assert.AreEqual(1, radio, "the radio plays on the client");
        }
    }
}
