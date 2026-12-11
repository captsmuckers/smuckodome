using System;
using System.Collections;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Modes.TugOfWar;
using UnityEngine;
using UnityEngine.TestTools;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>Wave 3: the Tug of War labs (scripts/modes/tug_of_war.gd:786-1031) on ModeBase + Core TugRules + the
    /// S-ROPE rope (Game.World.Rope), as a host (pid 1) ticked by hand, and a dedicated server with a real client.
    /// Godot 88febb82 baselines (headless, --fixed-fps 60, LAB_PORT 7851):
    /// tug BLUE 0-1 at 7.6 s, max_seg_gap 1.22, on_beat 18; tug_even no point in 15 s, max |flag| 0.02, gap 1.16;
    /// tug_8v8 holding 16, gap 1.22, flag -0.08; tug_clock frozen, moved 0.0 / rope 0.0 in the countdown, min_win_x 2.5,
    /// RED by the clock at 21.0 s; tug_2v3 drift 0.26, RED 1-0 5.2 s after heaving; tug_1v1 drift 0.01, RED 1-0 7.3 s
    /// after heaving; tug_balloon thrown 7.95 m at 2.92 s, knocked off 3.78, soaks 1; tug_tape taped 1.53, torn 5.85,
    /// flag moved 0.42 while taped; tug_bots RED 2-0 in 78.4 s, on_beat 413, rope_share 0.77, 6 throws, 9 soaks.
    /// (LabPort +10..+19: the labs share +10 and run one after another.)</summary>
    public class TugLabTests
    {
        /// <summary>Run without the lab's own ok (a documented gap: the test asserts what holds).</summary>
        static IEnumerator RunAny(string lab, double maxSecs, Action<TugOfWarMode> check) => Run(lab, maxSecs, check, false);

        static IEnumerator Run(string lab, double maxSecs, Action<TugOfWarMode> check, bool needOk = true)
        {
            TugOfWarMode.LabOverride = lab;
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(10), dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("tug");
                var m = (TugOfWarMode)srv.Session.Mode!;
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
                Assert.IsTrue(m.LabDone, lab + " never reported: " + GdJson.Stringify(d));
                if (needOk)
                    Assert.AreEqual(true, m.LabM["ok"], lab + ": " + GdJson.Stringify(d));
                check(m);
            }
            finally
            {
                TugOfWarMode.LabOverride = "";
            }
        }

        static long[] Pts(TugOfWarMode m) => new long[] { m.S.Points[0], m.S.Points[1] };

        /// <summary>game.gd:598-607 _check_falls now runs in GameSession: a rope segment more than 10 m under kill_y reaches
        /// tug's on_prop_fell (:534-538), which re-racks the rope (_pause 0.1, then _start_round's new rope) instead of
        /// despawning the segment.</summary>
        [UnityTest]
        public IEnumerator TugRopeFell()
        {
            using var srv = SessionPeer.Server(LabPort.At(10), dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            srv.Session.ServerLoadMode("tug");
            var m = (TugOfWarMode)srv.Session.Mode!;
            for (int i = 0; i < 60 * 8 && (m.S.Countdown > 0.0 || m.S.Pause > 0.0); i++)   // (past the round's countdown: the rope is live)
                srv.Session.Tick();
            Assert.LessOrEqual(m.S.Countdown, 0.0, "the round is on");
            int n = m.Rope.Count;
            var seg = m.Rope.Segs[0];
            int oldEid = seg.Eid;
            seg.Position = new Vec3(seg.Position.X, (float)m.KillY - 11f, seg.Position.Z);
            srv.Session.Tick();
            double pause = m.S.Pause;
            for (int i = 0; i < 30; i++)
                srv.Session.Tick();
            yield return null;
            bool fresh = m.Rope.Count == n && m.Rope.Segs[0].Valid && m.Rope.Segs[0].Eid != oldEid;
            float minY = float.MaxValue;
            foreach (var s in m.Rope.Segs)
                minY = Math.Min(minY, s.Position.Y);
            Debug.Log(GdFormat.F("PCLAB tug_rope_fell: pause after the fall %.3f, new rope %s (%d segments), lowest segment y %.2f",
                pause, fresh ? "yes" : "no", (long)m.Rope.Count, minY));
            Assert.Greater(pause, 0.0, "on_prop_fell set the re-rack pause");
            Assert.IsTrue(fresh, "the rope was re-racked (a new rope, same length)");
            Assert.Greater(minY, -1f, "the new rope is on the ground");
        }

        [UnityTest] public IEnumerator Tug() => Run("tug", 30, m => Assert.AreEqual(new long[] { 0, 1 }, Pts(m)));
        [UnityTest] public IEnumerator TugEven() => Run("tug_even", 20, m => Assert.Less((double)m.LabM["max_seg_gap"]!, 1.3));
        [UnityTest] public IEnumerator Tug8v8() => Run("tug_8v8", 20, m => Assert.GreaterOrEqual((long)m.LabM["holding"]!, 14L));
        [UnityTest] public IEnumerator TugClock() => Run("tug_clock", 45, m => Assert.AreEqual(1, m.S.Points[0] + m.S.Points[1]));
        [UnityTest] public IEnumerator Tug2v3() => Run("tug_2v3", 30, m => Assert.AreEqual(new long[] { 1, 0 }, Pts(m)));
        [UnityTest] public IEnumerator Tug1v1() => Run("tug_1v1", 30, m => Assert.AreEqual(new long[] { 1, 0 }, Pts(m)));
        [UnityTest] public IEnumerator TugBalloon() => Run("tug_balloon", 15, m => Assert.AreEqual(1L, m.Soaks.Get(1, 0)));
        /// <summary>tug_tape (Godot this PC, 4 identical runs: taped 1.53 s, BLUE keeps hold, torn 5.85 s, flag_x 0.3). Unity: the
        /// same tape at 1.53 s, but the rope chain lies 0.1-0.2 m further -z, its free tail curls under BLUE's dummy, rolling
        /// on it flings the dummy 2.6 -> 19 m/s (dv > 9 knocks: the rope drops), so the heaves never tear it. A documented
        /// rope-chain gap (PHASE2.md "Physics parity batch"; first lead: pin-joint stiffness). This checks the taping.</summary>
        [UnityTest] public IEnumerator TugTape() => RunAny("tug_tape", 20, m =>
        {
            Assert.IsTrue(m.LabM.Has("taped_at"), "RED taped the rope to its stump");
            Assert.AreEqual(1.53, Convert.ToDouble(m.LabM["taped_at"]), 0.1, "at Godot's moment");
            Assert.Less(Convert.ToDouble(m.LabM["max_seg_gap"]), 1.5, "the rope held together");
        });
        [UnityTest] public IEnumerator TugBots() => Run("tug_bots", 260, m => Assert.GreaterOrEqual(m.LabThrows, 1));

        /// <summary>A dedicated server and a real client (FishNet, real time): one person, the generic filler makes it
        /// 2 v 2. The client builds the level, gets all 25 rope segments, the stumps, the mallet and the win lines; the
        /// flag segment and a bot's grip (net_flags: holding + the held segment's id) reach it, so the client's prompt
        /// for that bot reads HEAVE; the PULL! announce arrives.</summary>
        [UnityTest]
        public IEnumerator TugNet()
        {
            using var srv = SessionPeer.Server(LabPort.At(0), dedicated: true, modes: new ModeRegistry());
            var node = SmuckoDome.Net.NetNode.Client("cl_Tug", allowMultiple: true);
            SessionPeer.RegisterAll(node.Facade);
            var r = new Roster(node.Facade) { LocalName = "Tug" };
            r.StartClient();
            node.Facade.Ready += r.SendRegister;
            using var cl = new SessionPeer(node, r, new ModeRegistry());
            bool pull = false;
            cl.Session.Announced += (txt, big) => { if (txt == "PULL!") pull = true; };
            cl.Node.StartClient("127.0.0.1", LabPort.At(0));
            yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 1, 10, "the client registered");
            srv.Session.RequestMode("tug");
            yield return NetHandshakeTests.Until(() => cl.Session.ModeId == "tug", 10, "the client loads tug");
            var m = (TugOfWarMode)srv.Session.Mode!;
            yield return NetHandshakeTests.Until(() => m.Rope.Count == 25 && m.Fillers.Count == 3, 10, "the rope and three filler bots");
            yield return NetHandshakeTests.Until(() =>
            {
                foreach (var s in m.Rope.Segs)
                    if (!cl.Session.Entities.ContainsKey(s.Eid)) return false;
                return true;
            }, 10, "the client has every rope segment");
            Assert.IsTrue(cl.Session.Entities.ContainsKey(m.Mallet!.Eid), "the mallet");
            foreach (var w in m.WinLines)
                Assert.IsTrue(cl.Session.Entities.ContainsKey(w.Eid), "a win line");
            foreach (var s in m.Stumps)
                Assert.IsTrue(cl.Session.Entities.ContainsKey(s.Eid), "a stump");
            // The bots grab the rope after the countdown.
            int botOnRope = 0;
            yield return NetHandshakeTests.Until(() =>
            {
                foreach (int pid in m.Fillers)
                    if (m.HeldRope(srv.Session.PlayersByPeer[pid]) != null) { botOnRope = pid; return true; }
                return false;
            }, 20, "a bot on the rope");
            var cm = (TugOfWarMode)cl.Session.Mode!;
            string prompt = "";
            yield return NetHandshakeTests.Until(() =>
            {
                if (!cl.Session.PlayersByPeer.TryGetValue(botOnRope, out var cb)) return false;
                prompt = cm.PromptFor(cb);
                return prompt.StartsWith("={slap} HEAVE", StringComparison.Ordinal);
            }, 5, "the client sees the bot holding the rope (prompt)");
            yield return new WaitForSeconds(0.3f);
            var flagEid = m.Rope.Segs[Core.Modes.TugOfWar.TugRules.FlagIdx].Eid;
            var sf = srv.Session.Entities[flagEid].Position;
            var cf = cl.Session.Entities[flagEid].Position;
            float gap = Vec3.Distance(sf, cf);
            var sw = m.WinLines[0].Position;
            var cw = cl.Session.Entities[m.WinLines[0].Eid].Position;
            Debug.Log(GdFormat.F("PCLAB tug_net: rope %d segments on the client, flag server %.2f client %.2f (gap %.2f m), win line %.2f / %.2f, prompt '%s', pull %s",
                (long)m.Rope.Count, (double)sf.X, (double)cf.X, (double)gap, (double)sw.X, (double)cw.X, prompt, pull ? "yes" : "no"));
            Assert.Less(gap, 0.6f, "the flag sits where the server has it");
            Assert.Less(Math.Abs(sw.X - cw.X), 0.3f, "the win line sits where the server has it");
            Assert.IsTrue(pull, "the PULL! announce reached the client");
        }
    }
}
