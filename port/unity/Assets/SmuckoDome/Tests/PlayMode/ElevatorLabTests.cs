using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Modes.Elevator;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>Wave 3: the Elevator of Doom labs (scripts/modes/elevator.gd:1392-1611) on ModeBase + Core ElevatorRules,
    /// as a host (pid 1) ticked by hand, a real client, and the FLOORS setting. Godot 4180e4f7 baselines (headless,
    /// --fixed-fps 60): elev_tilt balanced 0.83, one off 7.95, crowded 16.88 deg, 4 fell; elev_tiles dropped after
    /// 1.72 s, host out, 15 tiles left; elev_demo dummy on the balcony at 5.48 s, nobody fell; elev_events 6 riders left;
    /// elev_heckle ok; elev_run / mid / crowd / ffa / bots ok ("last"); elev_ot ok ("closest");
    /// elevator_settings floors 6. (The labs share LabPort +19, the client test +0.)</summary>
    public class ElevatorLabTests
    {
        static IEnumerator Run(string lab, double maxSecs, Action<ElevatorMode> check)
        {
            ElevatorMode.LabOverride = lab;
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("elevator");
                var m = (ElevatorMode)srv.Session.Mode!;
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
                check(m);
            }
            finally
            {
                ElevatorMode.LabOverride = "";
            }
        }

        static double D(ElevatorMode m, string k) => GdVar.Float(m.LabM[k]);
        static void Ok(ElevatorMode m) => Assert.AreEqual(true, m.LabM.Get("ok", false), GdJson.Stringify(m.LabM));

        [UnityTest]
        public IEnumerator ElevTilt() => Run("elev_tilt", 20, m =>
        {
            Assert.Less(D(m, "balanced_lean"), 4.0, "a balanced crew barely leans");
            Assert.Greater(D(m, "crowded_lean"), 8.0, "a crowd on one side leans past the green ring");
            Assert.Greater(D(m, "one_off_lean"), D(m, "balanced_lean"), "one step to the edge tilts it");
        });

        [UnityTest]
        public IEnumerator ElevTiles() => Run("elev_tiles", 20, m =>
        {
            Assert.AreEqual(true, m.LabM["host_out"], "the host fell with the tile");
            Assert.That(D(m, "dropped_after_s"), Is.InRange(1.5, 2.2), "the cracked tile drops after ~CRACK_TIME");
            Assert.AreEqual(15L, m.LabM["tiles_left"]);
        });

        [UnityTest]
        public IEnumerator ElevDemo() => Run("elev_demo", 20, m =>
        {
            Assert.AreEqual(true, m.LabM["dummy_gone"], "the dummy left the platform");
            Assert.AreEqual(0L, m.LabM["riders_fell"]);
        });

        [UnityTest] public IEnumerator ElevEvents() => Run("elev_events", 80, m => Assert.Greater((long)m.LabM["riders_left"]!, 0L));
        [UnityTest] public IEnumerator ElevHeckle() => Run("elev_heckle", 20, Ok);
        [UnityTest] public IEnumerator ElevRun() => Run("elev_run", 200, Ok);
        [UnityTest] public IEnumerator ElevMid() => Run("elev_mid", 200, Ok);
        [UnityTest] public IEnumerator ElevCrowd() => Run("elev_crowd", 200, Ok);
        [UnityTest] public IEnumerator ElevFfa() => Run("elev_ffa", 200, Ok);
        [UnityTest] public IEnumerator ElevOt() => Run("elev_ot", 100, Ok);
        [UnityTest] public IEnumerator ElevBots() => Run("elev_bots", 200, Ok);

        /// <summary>mode_settings_lab.gd elevator_settings (probe :98-99): FLOORS 6 in the store, then the reload a level
        /// setting's change does, gives floors / floor_n / the HUD's elev_fl 6 (Godot: before 10/10/10, after 6/6/6).</summary>
        [UnityTest]
        public IEnumerator ElevatorSettings()
        {
            MemorySettings.Process.Clear();
            using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            srv.Session.ServerLoadMode("elevator");
            var store = srv.Session.PrematchN!.Store;
            var rows = new List<string>();
            foreach (var r in store.Rows())
                rows.Add(r.Id);
            var m0 = (ElevatorMode)srv.Session.Mode!;
            string before = GdFormat.F("floors=%d floor_n=%d hud_fl=%d", (long)m0.Rl.Floors, (long)m0.Rl.FloorN, m0.Hud().Extra["elev_fl"]);
            store.Values["floors"] = 6L;
            srv.Session.PrematchN!.Clock.Switching = true;
            srv.Session.ServerLoadMode("elevator");
            var m1 = (ElevatorMode)srv.Session.Mode!;
            string after = GdFormat.F("floors=%d floor_n=%d hud_fl=%d", (long)m1.Rl.Floors, (long)m1.Rl.FloorN, m1.Hud().Extra["elev_fl"]);
            Debug.Log("PCLAB elevator_settings: rows=" + string.Join(",", rows) + " before " + before + " after " + after);
            Assert.AreEqual("floors,bots", string.Join(",", rows));
            Assert.AreEqual("floors=10 floor_n=10 hud_fl=10", before);
            Assert.AreEqual("floors=6 floor_n=6 hud_fl=6", after);
            yield return null;
        }

        /// <summary>Server + a real client (FishNet, real time): the client sees the platform's tiles where the server
        /// poses them (they tilt), and its own body on the platform.</summary>
        [UnityTest]
        public IEnumerator ElevatorNet()
        {
            using var srv = SessionPeer.Server(LabPort.At(0), dedicated: false, modes: new ModeRegistry());
            var node = SmuckoDome.Net.NetNode.Client("cl_Elv", allowMultiple: true);
            SessionPeer.RegisterAll(node.Facade);
            var r = new Roster(node.Facade) { LocalName = "Elv" };
            r.StartClient();
            node.Facade.Ready += r.SendRegister;
            using var cl = new SessionPeer(node, r, new ModeRegistry());
            cl.Node.StartClient("127.0.0.1", LabPort.At(0));
            yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 2, 10, "the client registered");
            srv.Session.RequestMode("elevator");
            yield return NetHandshakeTests.Until(() => cl.Session.ModeId == "elevator", 10, "the client loads the shaft");
            var m = (ElevatorMode)srv.Session.Mode!;
            yield return NetHandshakeTests.Until(() => m.Rl.Begun && cl.Session.PlayersByPeer.ContainsKey(2), 15, "the ride starts");
            yield return new WaitForSeconds(1.0f);
            int tiles = 0;
            float worst = 0f;
            foreach (var e in srv.Session.Entities.Values())
                if (e is KinematicBody kb && kb.Valid && cl.Session.Entities.TryGetValue(kb.Eid, out var ce))
                {
                    tiles++;
                    worst = Math.Max(worst, System.Numerics.Vector3.Distance(kb.Position, ((EntityBase)ce).Position));
                }
            var me = cl.Session.PlayersByPeer[2]!;
            bool onBoard = m.Rl.OnPlatform(me.Position, 3.0);
            Debug.Log(GdFormat.F("PCLAB elevator_net: %d kinematics on the client, worst gap %.2f m, client on the platform %s, floor %d",
                (long)tiles, (double)worst, onBoard ? "yes" : "no", (long)m.Rl.FloorN));
            Assert.Greater(tiles, 16);
            Assert.Less(worst, 0.3f);
            Assert.IsTrue(onBoard, "the client sees itself on the platform");
        }
    }
}
