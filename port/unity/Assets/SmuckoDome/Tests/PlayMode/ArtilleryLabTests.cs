using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Artillery;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Modes.Artillery;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>Wave 3: the Artillery labs that need no messages yet (games/artillery/labs.gd), on RoundModeBase + Core
    /// Match + Bot (P4-ART-08), as a host (pid 1) ticked by hand, plus artillery_settings. Godot 4180e4f7 baselines
    /// (headless, --fixed-fps 60): art_empty post at once; art_weapons rocket miss 0.00, grenade fuse 3.02 s, shotgun 2 shots
    /// and the turn ends, airstrike 5 bombs / 5 booms, jump pack +9.94 m, plate solid; art_sudden sea up every turn, 1
    /// drowned, 3 rotations; art_practice starts over clean; art_ffa_2/4/6 1-2 winners (124 / 106 / 295 s).
    /// art_human: walked 1.84 m, jumped, grenade fuse 2 -> 2.02 s, idle turn 8.0 s; art_guard: all ten checks; art_net: see
    /// ArtNet. (The labs share LAB_PORT 7839, art_net 7840.)</summary>
    public class ArtilleryLabTests
    {
        static IEnumerator Run(string lab, double maxSecs, Action<ArtilleryMode> check)
        {
            ArtilleryMode.LabOverride = lab;
            try
            {
                using var srv = SessionPeer.Server(7839, dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("artillery");
                var m = (ArtilleryMode)srv.Session.Mode!;
                int ticks = 0;
                while (!m.LabDone && ticks < maxSecs * 60 && srv.Session.Mode == m)
                {
                    for (int i = 0; i < 240 && !m.LabDone; i++, ticks++)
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
                ArtilleryMode.LabOverride = "";
            }
        }

        [UnityTest] public IEnumerator ArtEmpty() => Run("art_empty", 10, m => Assert.AreEqual(0L, m.LabM["winners"]));
        [UnityTest] public IEnumerator ArtWeapons() => Run("art_weapons", 420, m => Assert.AreEqual(5L, m.LabM["airstrike_bombs"]));
        [UnityTest] public IEnumerator ArtSudden() => Run("art_sudden", 920, m => Assert.GreaterOrEqual((long)m.LabM["drowned"]!, 1L));
        [UnityTest] public IEnumerator ArtPractice() => Run("art_practice", 1820, m => Assert.AreEqual(true, m.LabM["reset_clean"]));
        [UnityTest] public IEnumerator ArtFfa2() => Run("art_ffa_2", 2420, m => Assert.That((long)m.LabM["winners"]!, Is.InRange(1L, 2L)));
        [UnityTest] public IEnumerator ArtFfa4() => Run("art_ffa_4", 2420, m => Assert.That((long)m.LabM["winners"]!, Is.InRange(1L, 2L)));
        [UnityTest] public IEnumerator ArtFfa6() => Run("art_ffa_6", 2420, m => Assert.That((long)m.LabM["winners"]!, Is.InRange(1L, 2L)));

        [UnityTest] public IEnumerator ArtHuman() => Run("art_human", 200, m => Assert.AreEqual(8.0, (double)m.LabM["timeout_s"]!, 0.2));
        [UnityTest] public IEnumerator ArtGuard() => Run("art_guard", 300, m => Assert.AreEqual(true, m.LabM["fix_ok"]));

        /// <summary>labs.gd art_net: the host (ticked by hand, 8 ticks a frame) + two real FishNet clients from the start
        /// + a late joiner once there are craters (it gets the packed grid). Every client's grid matches the host's at
        /// its last hash check; the first client corrupts a chunk on purpose after its first check and must find and heal
        /// it; the others see no mismatch. Godot: first {checks 7, mismatched 1, healed 1}, second / late no mismatch.</summary>
        [UnityTest]
        public IEnumerator ArtNet()
        {
            ArtilleryMode.LabOverride = "art_net";
            var kids = new List<SessionPeer>();
            try
            {
                using var srv = SessionPeer.Server(7840, dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("artillery");
                var m = (ArtilleryMode)srv.Session.Mode!;
                m.SpawnClient = i =>
                {
                    var node = SmuckoDome.Net.NetNode.Client("cl_ArtNet" + i, allowMultiple: true);
                    SessionPeer.RegisterAll(node.Facade);
                    var r = new Roster(node.Facade) { LocalName = "ArtNet" + i };
                    r.StartClient();
                    node.Facade.Ready += r.SendRegister;
                    var cl = new SessionPeer(node, r, new ModeRegistry());
                    cl.Node.StartClient("127.0.0.1", 7840);
                    kids.Add(cl);
                };
                int ticks = 0;
                while (!m.LabDone && ticks < 500 * 60 && srv.Session.Mode == m)
                {
                    for (int i = 0; i < 8 && !m.LabDone; i++, ticks++)
                        srv.Session.Tick();
                    yield return null;
                }
                var d = new GdDict<string, object?>();
                foreach (var kv in m.LabM)
                    if (!kv.Key.StartsWith("_", StringComparison.Ordinal))
                        d[kv.Key] = kv.Value;
                Debug.Log("PCLAB art_net: " + GdJson.Stringify(d) + " game_s=" + (ticks / 60.0).ToString("F1"));
                Assert.IsTrue(m.LabDone, "art_net reported: " + GdJson.Stringify(d));
                Assert.IsFalse(m.LabM.Has("FAIL"), "art_net: " + GdJson.Stringify(d));
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
                ArtilleryMode.LabOverride = "";
            }
        }

        /// <summary>mode_settings_lab.gd artillery_settings (:26): HEALTH 50 in the store, then the reload a setting's
        /// change does, gives opt("hp") 50 and units with 50 hp (Godot: ok, rows map,turn_time,units,hp,sd_rotations,
        /// retreat,hazards,wind,bots).</summary>
        [UnityTest]
        public IEnumerator ArtillerySettings()
        {
            MemorySettings.Process.Clear();
            using var srv = SessionPeer.Server(7839, dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            srv.Session.ServerLoadMode("artillery");
            var store = srv.Session.PrematchN!.Store;
            var rows = new List<string>();
            foreach (var r in store.Rows())
                rows.Add(r.Id);
            var m0 = (ArtilleryMode)srv.Session.Mode!;
            long before = GdVar.Int(m0.M.Opt("hp"));
            store.Values["hp"] = 50L;
            srv.Session.PrematchN!.Clock.Switching = true;
            srv.Session.ServerLoadMode("artillery");
            var m1 = (ArtilleryMode)srv.Session.Mode!;
            for (int i = 0; i < 60 * 8 && !m1.M.Started; i++)
                srv.Session.Tick();
            long after = GdVar.Int(m1.M.Opt("hp"));
            long unitHp = m1.M.Units.Count > 0 ? m1.M.Units[0].Hp : -1;
            Debug.Log(GdFormat.F("PCLAB artillery_settings: rows=%s hp before %d after %d, unit hp %d", string.Join(",", rows), before, after, unitHp));
            Assert.AreEqual("map,turn_time,units,hp,sd_rotations,retreat,hazards,wind,bots", string.Join(",", rows));
            Assert.AreEqual(100L, before);
            Assert.AreEqual(50L, after);
            Assert.AreEqual(50L, unitHp);
            yield return null;
        }
    }
}
