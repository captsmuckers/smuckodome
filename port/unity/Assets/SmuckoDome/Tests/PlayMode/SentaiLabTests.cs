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
    /// A real client and a late joiner build the same city from the shared seed message. (LAB_PORT 7846, the clients 7847.)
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
                using var srv = SessionPeer.Server(7846, dedicated: false, modes: new ModeRegistry());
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
                using var srv = SessionPeer.Server(7847, dedicated: false, modes: new ModeRegistry());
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
                    cl.Node.StartClient("127.0.0.1", 7847);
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
            using var srv = SessionPeer.Server(7846, dedicated: false, modes: new ModeRegistry());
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
    }
}
