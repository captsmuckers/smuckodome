using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Modes.Sentai;
using UnityEngine;
using UnityEngine.TestTools;
using Pg = SmuckoDome.Core.Sentai.SentaiProcgen;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// P4-SEN-16: Sentai's static level and the city from the seed (game.gd:345-626). The classic city (a sentai_ lab: seed 0)
    /// and generated city 705798 are built as Godot builds them: the layout hash is Core SentaiProcgen's and both hashes'
    /// first 8 digits equal Godot's own log (headless baselines: classic layout 5098091b built 169403e6; 705798 layout
    /// ba9fdafa built 3b5f8510). Every building is a collider of its size; a flattened one stops colliding and comes back.
    /// A real client and a late joiner build the same city from the shared seed message. (LabPort +6, the clients +7.)
    /// </summary>
    public class SentaiLabTests
    {
        static SentaiMode Load(SessionPeer srv)
        {
            srv.Manual = true;
            srv.Session.ServerLoadMode("sentai");
            return (SentaiMode)srv.Session.Mode!;
        }

        static IEnumerator Static(string lab, long forceSeed, string godotLayout, string godotBuilt)
        {
            SentaiMode.LabOverride = lab;
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(6), dedicated: false, modes: new ModeRegistry());
                if (forceSeed > 0)
                    srv.Session.ReplayLevel = "sentai:" + forceSeed;   // (game.replay_level: rule 1 of level_seed.gd resolve)
                var m = Load(srv);
                for (int i = 0; i < 30; i++) srv.Session.Tick();
                yield return null;
                var L = Pg.Generate(m.LevelSeed);
                var ph = (SessionPhysics)srv.Session.Physics;
                int sizeOk = 0;
                for (int i = 0; i < m.City.Count; i++)
                {
                    var b = m.City[i];
                    var want = L.Bld[i];
                    if (Vec3.Distance(b.P, want.At) < 1e-4f && Vec3.Distance(b.S, want.S) < 1e-4f && b.Hp == want.Hp && b.Body.enabled)
                        sizeOk++;
                }
                var b0 = m.City[0];
                float? Top() => ph.Ray(b0.P + new Vec3(0, 30, 0), b0.P - new Vec3(0, 2, 0), 1u) is RayHit h ? h.Position.Y : (float?)null;
                float up = Top() ?? -9;
                m.ShowBuilding(0, false, false);
                float flat = Top() ?? -9;
                m.ShowBuilding(0, true, false);
                float back = Top() ?? -9;
                Debug.Log(GdFormat.F("PCLAB sentai_static %s: seed %d (%s), %d buildings (%d match the layout), total %.1f, layout %s built %s (Godot %s / %s); building 0 top %.2f, flattened %.2f, back %.2f",
                    lab, m.LevelSeed, m.CityName(), (long)m.City.Count, (long)sizeOk, m.CityTotal, m.LayoutHash.Substring(0, 8), m.BuiltHash.Substring(0, 8), godotLayout, godotBuilt,
                    (double)up, (double)flat, (double)back));
                Assert.AreEqual(forceSeed, m.LevelSeed, "the seed");
                var tc = m.TabCard()!;
                Assert.AreEqual(GdFormat.F("sentai:%d", forceSeed), tc.Id, "tab card id");
                Assert.AreEqual("1 vs All  ·  " + m.CityName(), tc.Team, "tab card chip: the city");
                Assert.AreEqual(L.Hash, m.LayoutHash, "layout hash = SentaiProcgen's");
                Assert.AreEqual(godotLayout, m.LayoutHash.Substring(0, 8), "layout hash = Godot's");
                Assert.AreEqual(godotBuilt, m.BuiltHash.Substring(0, 8), "built hash = Godot's (every body's position and size)");
                Assert.AreEqual(L.Bld.Count, m.City.Count);
                Assert.AreEqual(m.City.Count, sizeOk, "every building where the layout puts it, its size and hit points, colliding");
                Assert.AreEqual(b0.S.Y, up, 0.02, "a building's top");
                Assert.Less(flat, 0.2f, "flattened: the ray reaches the board");
                Assert.AreEqual(b0.S.Y, back, 0.02, "stood up again");
            }
            finally
            {
                SentaiMode.LabOverride = "";
            }
        }

        [UnityTest] public IEnumerator StaticClassic() => Static("sentai_city", 0, "5098091b", "169403e6");
        [UnityTest] public IEnumerator StaticGenerated() => Static("sentai_procgen", 705798, "ba9fdafa", "3b5f8510");

        /// <summary>game.gd:397-416 the seed on the wire: two clients and a late joiner build the host's (generated) city.</summary>
        [UnityTest]
        public IEnumerator SeedNet()
        {
            SentaiMode.LabOverride = "sentai_seed_net";
            var kids = new List<SessionPeer>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(7), dedicated: false, modes: new ModeRegistry());
                srv.Session.RequestMode("sentai");
                yield return NetHandshakeTests.Until(() => srv.Session.Mode is SentaiMode, 10, "the host built the city");
                var m = (SentaiMode)srv.Session.Mode!;
                SessionPeer Join(int i)
                {
                    var node = SmuckoDome.Net.NetNode.Client("cl_SenSeed" + i, allowMultiple: true);
                    SessionPeer.RegisterAll(node.Facade);
                    var r = new Roster(node.Facade) { LocalName = "SenSeed" + i };
                    r.StartClient();
                    node.Facade.Ready += r.SendRegister;
                    var cl = new SessionPeer(node, r, new ModeRegistry());
                    cl.Node.StartClient("127.0.0.1", LabPort.At(7));
                    kids.Add(cl);
                    return cl;
                }
                bool Built(SessionPeer c) => c.Session.Mode is SentaiMode cm && cm.LevelSeed >= 0;
                Join(0);
                Join(1);
                yield return NetHandshakeTests.Until(() => kids.TrueForAll(Built), 15, "two clients built the city");
                yield return new WaitForSeconds(1.0f);
                Join(2);
                yield return NetHandshakeTests.Until(() => kids.TrueForAll(Built), 15, "the late joiner built the city");
                var lines = new List<string>();
                foreach (var c in kids)
                {
                    var cm = (SentaiMode)c.Session.Mode!;
                    lines.Add(GdFormat.F("%d/%s/%s", cm.LevelSeed, cm.LayoutHash.Substring(0, 8), cm.BuiltHash.Substring(0, 8)));
                    Assert.AreEqual(m.LevelSeed, cm.LevelSeed, "seed");
                    Assert.AreEqual(m.LayoutHash, cm.LayoutHash, "layout");
                    Assert.AreEqual(m.BuiltHash, cm.BuiltHash, "built");
                }
                Debug.Log(GdFormat.F("PCLAB sentai_seed_net: host %d/%s/%s, clients %s", m.LevelSeed, m.LayoutHash.Substring(0, 8), m.BuiltHash.Substring(0, 8), string.Join(" ", lines)));
                Assert.Greater(m.LevelSeed, 0L, "a seeded lab gets a generated city");
            }
            finally
            {
                foreach (var k in kids) k.Dispose();
                SentaiMode.LabOverride = "";
            }
        }

        /// <summary>P4-SEN-17: the server wiring on Core SentaiRules. A host alone, BOTS ON: the TV crew fills to FILL_TO (6);
        /// after the first play tick's re-pick there is one kaiju, five heroes in one squad; then the bots fight for 30 s: the
        /// FIGHT!! caption, the 15 Hz state, fx, and the fight moves the kaiju and hurts somebody or something.</summary>
        [UnityTest]
        public IEnumerator Spawns()
        {
            using var srv = SessionPeer.Server(LabPort.At(6), dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            var gs = srv.Session;
            gs.ServerLoadMode("sentai");
            var m = (SentaiMode)gs.Mode!;
            int ticks = 0;
            while (m.Phase != SmuckoDome.Core.Modes.RoundPhase.Play && ticks < 60 * 20)
            {
                for (int i = 0; i < 60; i++, ticks++) gs.Tick();
                yield return null;
            }
            int bodies = gs.PlayersByPeer.Count, fill = m.S.Fill.Count, kaiju = m.S.K.Count, heroes = m.S.HR.Count, squads = m.S.SQ.Count;
            var k0 = new System.Collections.Generic.List<int>(m.S.K.Keys());
            var kpos0 = k0.Count > 0 && gs.PlayersByPeer.TryGetValue(k0[0], out var kb) ? kb.Position : default;
            for (int i = 0; i < 60 * 30; i++, ticks++)
            {
                gs.Tick();
                if (i % 120 == 0) yield return null;
            }
            double moved = k0.Count > 0 && gs.PlayersByPeer.TryGetValue(k0[0], out var kb2) ? Vec3.Distance(kb2.Position, kpos0) : 0;
            int fx = 0;
            foreach (var kv in m.FxN) fx += kv.Value;
            Debug.Log(GdFormat.F("PCLAB sentai_spawns: %d bodies (%d crew), kaiju %d, heroes %d, squads %d; after 30 s: caps [%s], states %d, fx %d, calls %d, flattened %d, kaiju moved %.1f m, dealt %s, phase %s",
                (long)bodies, (long)fill, (long)kaiju, (long)heroes, (long)squads, string.Join(", ", m.Caps), (long)m.StatesGot, (long)fx, (long)m.CallsRun,
                (long)m.S.FlatList.Count, moved, string.Join(",", System.Linq.Enumerable.Select(m.S.Dealt, kv => kv.Key + ":" + kv.Value.ToString("F0"))), m.Phase.ToString()));
            Assert.AreEqual(6, bodies, "filled to FILL_TO");
            Assert.AreEqual(5, fill, "five TV-crew bots with the host");
            Assert.AreEqual(1, kaiju, "one kaiju");
            Assert.AreEqual(5, heroes, "five heroes");
            Assert.AreEqual(1, squads, "one squad");
            CollectionAssert.Contains(m.Caps, "FIGHT!!");
            Assert.Greater(m.StatesGot, 300, "the 15 Hz state");
            Assert.Greater(fx, 0, "fx");
            Assert.Greater(moved, 2.0, "the kaiju moves");
        }

        static IEnumerator RunLab(string lab, double maxSecs, System.Action<SentaiMode>? check = null)
        {
            SentaiMode.LabOverride = lab;
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(6), dedicated: false, modes: new ModeRegistry());
                var m = Load(srv);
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
                        d[kv.Key] = kv.Value is int i32 ? (long)i32 : kv.Value;
                var v = m.View;
                Debug.Log("PCLAB " + lab + ": " + GdJson.Stringify(d) + GdFormat.F(" view: kaiju %d robots %d suited %d hitstops %d impacts %d cards %d shots %d; sounds %d kinds",
                    (long)(v?.KaijuModels ?? -1), (long)(v?.Robots ?? -1), (long)(v?.SuitedCount ?? -1), (long)(v?.NHitstop ?? -1), (long)(v?.NImpact ?? -1),
                    (long)(v?.NCards ?? -1), (long)(v?.NShots ?? -1), (long)m.SndN.Count) + " game_s=" + (ticks / 60.0).ToString("F1") + " phase=" + m.Phase + " round=" + m.Rounds.RoundN + "/" + m.Rounds.RoundCount() + " st=" + m.S.Phase + " mode_same=" + (srv.Session.Mode == m));
                Assert.IsTrue(m.LabDone, lab + " reported: " + GdJson.Stringify(d));
                Assert.AreEqual("ok", m.LabM.Get("result", ""), lab + ": " + GdJson.Stringify(d));
                check?.Invoke(m);
            }
            finally
            {
                SentaiMode.LabOverride = "";
            }
        }

        /// <summary>SEN-27 sentai_match: one whole bot match (the host plays as a bot too): phases in order reaching at least
        /// the giant battle, a winner, 6 players, every key sound on the host's screen. The view (SEN-21..23) drew it.</summary>
        [UnityTest] public IEnumerator Match() => RunLab("sentai_match", 1200, m =>
        {
            Assert.Greater(m.View!.NHitstop, 0, "the view's hit-stops");
        });

        /// <summary>SEN-27 sentai_scale: 12 players: 2 kaiju, 2 squads, 2 robots.</summary>
        [UnityTest] public IEnumerator Scale() => RunLab("sentai_scale", 200);

        // SEN-24..26 over Core's lab hooks (master 41536cab). Game-time caps a little past each lab's own limit.
        [UnityTest] public IEnumerator City() => RunLab("sentai_city", 75);
        [UnityTest] public IEnumerator Foot() => RunLab("sentai_foot", 135);
        [UnityTest] public IEnumerator Hits() => RunLab("sentai_hits", 45);
        [UnityTest] public IEnumerator Grow() => RunLab("sentai_grow", 145);
        [UnityTest] public IEnumerator Combine() => RunLab("sentai_combine", 75);
        [UnityTest] public IEnumerator Robot() => RunLab("sentai_robot", 100);
        [UnityTest] public IEnumerator Final() => RunLab("sentai_final", 95);
        [UnityTest] public IEnumerator Super() => RunLab("sentai_super", 95);
        [UnityTest] public IEnumerator FinishLab() => RunLab("sentai_finish", 135);
        [UnityTest] public IEnumerator Mech() => RunLab("sentai_mech", 105);
        [UnityTest] public IEnumerator Face() => RunLab("sentai_face", 70);

        /// <summary>SEN-28 sentai_net: a real client joins (in-process here; Godot: a --join child), plays a hero against the
        /// bots' kaiju in real time and reports what it saw and heard: all three phases, the robot, SUPER GATTAI, every
        /// key caption and sound. (LabPort +8.)</summary>
        [UnityTest]
        public IEnumerator Net()
        {
            SentaiMode.LabOverride = "sentai_net";
            SessionPeer? cl = null;
            int fps = Application.targetFrameRate;
            Application.targetFrameRate = 60;   // (the client draws at 60 Hz like Godot's --join child; batchmode spins otherwise)
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(8), dedicated: false, modes: new ModeRegistry());
                srv.Session.RequestMode("sentai");
                yield return NetHandshakeTests.Until(() => srv.Session.Mode is SentaiMode, 10, "the host loaded Sentai");
                var m = (SentaiMode)srv.Session.Mode!;
                Assert.IsTrue(m.NetWait, "the host waits for the client");
                var node = SmuckoDome.Net.NetNode.Client("cl_SenNet", allowMultiple: true);
                SessionPeer.RegisterAll(node.Facade);
                var r = new Roster(node.Facade) { LocalName = "Viewer" };
                r.StartClient();
                node.Facade.Ready += r.SendRegister;
                cl = new SessionPeer(node, r, new ModeRegistry());
                cl.Node.StartClient("127.0.0.1", LabPort.At(8));
                float t0 = Time.realtimeSinceStartup;
                int f0 = Time.frameCount;
                while (!m.LabDone && Time.realtimeSinceStartup - t0 < 230f)
                {
                    System.Threading.Thread.Sleep(15);   // (labs.gd _pace: batchmode ignores targetFrameRate and spins; a real client draws ~60 Hz)
                    yield return null;
                }
                var d = new GdDict<string, object?>();
                foreach (var kv in m.LabM)
                    if (!kv.Key.StartsWith("_", StringComparison.Ordinal))
                        d[kv.Key] = kv.Value is int i32 ? (long)i32 : kv.Value;
                Debug.Log("PCLAB sentai_net: " + GdJson.Stringify(d) + GdFormat.F(" real_s=%.1f", (double)(Time.realtimeSinceStartup - t0))
                    + (cl.Session.Mode is SentaiMode cm ? GdFormat.F(" client view: kdraws %d walk_max %.2f kmodels %d steps %d process %d krows %d frames %d", (long)(cm.View?.KDraws ?? -1), cm.View?.WalkMax ?? -1.0, (long)(cm.View?.KaijuModels ?? -1), (long)cm.SndN.Get("st_kaiju_step", 0), (long)(cm.View?.NProcess ?? -1), (long)(cm.View?.KRows ?? -1), (long)(Time.frameCount - f0)) : ""));
                Assert.IsTrue(m.LabDone, "no report from the client: " + GdJson.Stringify(d));
                Assert.AreEqual("ok", m.LabM.Get("result", ""), GdJson.Stringify(d));
            }
            finally
            {
                cl?.Dispose();
                SentaiMode.LabOverride = "";
                Application.targetFrameRate = fps;
            }
        }
    }
}
