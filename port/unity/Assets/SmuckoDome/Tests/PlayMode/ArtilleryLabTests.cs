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
    /// ArtNet. (The labs share LabPort +19, art_net +0.)</summary>
    public class ArtilleryLabTests
    {
        static IEnumerator Run(string lab, double maxSecs, Action<ArtilleryMode> check, Action<ArtilleryMode>? setup = null)
        {
            ArtilleryMode.LabOverride = lab;
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("artillery");
                var m = (ArtilleryMode)srv.Session.Mode!;
                setup?.Invoke(m);
                int ticks = 0;
                int per = setup != null ? 30 : 240;
                while (!m.LabDone && ticks < maxSecs * 60 && srv.Session.Mode == m)
                {
                    for (int i = 0; i < per && !m.LabDone; i++, ticks++)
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

        /// <summary>The drawing code (ArtilleryView.Draw.cs) on a headless run: art_weapons with the host's view forced to
        /// draw (chunk meshes, units, props, shots, booms, the airstrike, the plate, scenery). No pixels (-nographics);
        /// it proves the code runs without errors and builds what it should.</summary>
        [UnityTest]
        public IEnumerator ArtDrawSmoke() => Run("art_weapons", 420, m =>
        {
            var d = m.View!.Drawn;
            Debug.Log(GdFormat.F("PCLAB art_draw: %d chunk meshes, %d units, %d windsocks, %d props drawn", (long)d.Chunks, (long)d.Units, (long)d.Socks, (long)d.Props));
            Assert.Greater(d.Chunks, 0);
            Assert.AreEqual(m.M.Units.Count, d.Units);
        }, m => m.View!.Visual = true);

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
                using var srv = SessionPeer.Server(LabPort.At(0), dedicated: false, modes: new ModeRegistry());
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
                    cl.Node.StartClient("127.0.0.1", LabPort.At(0));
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

        /// <summary>A person plays a turn from a real client (cards ART-09 + ART-14): the client's squad goes first, its
        /// view sends {move right 1 s, then hold {grab} 0.7 s and let go} as _s_ctl through the test hook, and the server
        /// sees the unit walk and the shot go off; the client's view has the roster, every unit and the state.</summary>
        [UnityTest]
        public IEnumerator ArtClientTurn()
        {
            using var srv = SessionPeer.Server(LabPort.At(0), dedicated: false, modes: new ModeRegistry());
            var node = SmuckoDome.Net.NetNode.Client("cl_ArtTurn", allowMultiple: true);
            SessionPeer.RegisterAll(node.Facade);
            var r = new Roster(node.Facade) { LocalName = "Turn" };
            r.StartClient();
            node.Facade.Ready += r.SendRegister;
            using var cl = new SessionPeer(node, r, new ModeRegistry());
            cl.Node.StartClient("127.0.0.1", LabPort.At(0));
            yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 2, 10, "the client registered");
            srv.Session.RequestMode("artillery");
            yield return NetHandshakeTests.Until(() => srv.Session.Mode is ArtilleryMode && cl.Session.ModeId == "artillery", 10, "the client loads artillery");
            var m = (ArtilleryMode)srv.Session.Mode!;
            int me = cl.Net.MyId;
            m.M.LabCfg["first"] = 1L;        // (the squads are in pid order: 1, then the client)
            m.M.LabCfg["turn_time"] = 10L;
            m.M.LabCfg["units"] = 1L;
            yield return NetHandshakeTests.Until(() => cl.Session.Mode is ArtilleryMode cm && cm.View != null && cm.View.Terrain != null, 10, "the client built the island");
            var view = ((ArtilleryMode)cl.Session.Mode!).View!;
            yield return NetHandshakeTests.Until(() => m.M.Started && m.M.TPhase == "aim" && m.M.ActiveSq >= 0 && m.M.Squads[m.M.ActiveSq].Pid == me, 20, "the client's turn");
            var u = m.M.UnitById(m.M.Active)!;
            double x0 = u.X;
            float t0 = Time.time;
            view.InputOverride = () =>
            {
                float t = Time.time - t0;
                if (t < 1.0f) return (1, 0, null);
                if (t < 1.2f) return (0, 0, null);
                if (t < 1.9f) return (0, 2, new System.Numerics.Vector2((float)u.X + 6f, (float)u.Y + 5f));
                return (0, 0, null);
            };
            yield return NetHandshakeTests.Until(() => m.M.Fired, 8, "the client's shot went off");
            view.InputOverride = null;
            double walked = Math.Abs(u.X - x0);
            Debug.Log(GdFormat.F("PCLAB art_client_turn: walked %.2f m, fired %s, phase %s, client sent %d ctl, view roster %d squads, %d units, state turn %d",
                walked, m.M.Fired ? "yes" : "no", m.M.TPhase, (long)view.Sent, (long)view.Roster.Count, (long)view.UPos.Count, (long)(view.St?.Tn ?? -1)));
            Assert.Greater(walked, 0.5, "the unit walked on the client's input");
            Assert.AreEqual(2, view.Roster.Count);
            Assert.AreEqual(m.M.Units.Count, view.UPos.Count);
        }

        /// <summary>mode_settings_lab.gd artillery_settings (:26): HEALTH 50 in the store, then the reload a setting's
        /// change does, gives opt("hp") 50 and units with 50 hp (Godot: ok, rows map,turn_time,units,hp,sd_rotations,
        /// retreat,hazards,wind,bots).</summary>
        [UnityTest]
        public IEnumerator ArtillerySettings()
        {
            MemorySettings.Process.Clear();
            using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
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
