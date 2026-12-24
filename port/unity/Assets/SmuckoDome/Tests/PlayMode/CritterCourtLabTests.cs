using System.Collections;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Modes.CritterCourt;
using UnityEngine;
using UnityEngine.TestTools;
using Pg = SmuckoDome.Core.CritterCourt.CritterCourtProcgen;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>P4-CC-13: Critter Court's static level (game.gd:291-472) as a hand-ticked host. For court sizes 0-2
    /// (_apply_size): a player-only ray across the court at 3 m stops at that size's hedge wall (x = hx) and no other; the
    /// net is a player-only wall at x 0 that world rays (rockets) pass; the court's top is at 0.06; the Pen's platform top is
    /// at PEN_Y with a 6 m radius, and shrinking it to 3 m lets a ray at 4.5 m down to the mud. The seed (a non-seeded lab:
    /// 0) gives the Tab card "critter_court:0" with "Classic court" in its chip. (LabPort +9.)</summary>
    public class CritterCourtLabTests
    {
        /// <summary>A Critter Court lab as a host (pid 1) ticked by hand until it reports (game.gd lab_report).</summary>
        static IEnumerator RunLab(string lab, double maxSecs)
        {
            CritterCourtMode.LabOverride = lab;
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(9), dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("critter_court");
                var m = (CritterCourtMode)srv.Session.Mode!;
                int ticks = 0;
                while (!m.LabDone && ticks < maxSecs * 60 && srv.Session.Mode == m)
                {
                    for (int i = 0; i < 120 && !m.LabDone; i++, ticks++)
                        srv.Session.Tick();
                    yield return null;
                }
                var d = new GdDict<string, object?>();
                foreach (var kv in m.LabM)
                    if (!kv.Key.StartsWith("_", System.StringComparison.Ordinal))
                        d[kv.Key] = kv.Value is int i32 ? (long)i32 : kv.Value;
                Debug.Log("PCLAB " + lab + ": " + GdJson.Stringify(d) + " game_s=" + (ticks / 60.0).ToString("F1"));
                Assert.IsTrue(m.LabDone, lab + " reported: " + GdJson.Stringify(d));
                Assert.AreEqual("ok", m.LabM.Get("result", ""), lab + ": " + GdJson.Stringify(d));
            }
            finally
            {
                CritterCourtMode.LabOverride = "";
            }
        }

        // Godot baselines (headless, --fixed-fps 60): critter_rocket ok, critter_pen ok, critter_reload ok (first 2.02 s, full 8.07,
        // behind 1.35), critter_balance ok (112 fights), critter_match_2 / _3 / _16 ok, critter_match FAIL once (a 26.9 s round).
        [UnityTest] public IEnumerator Rocket() => RunLab("critter_rocket", 60);
        [UnityTest] public IEnumerator Pen() => RunLab("critter_pen", 60);
        [UnityTest] public IEnumerator Reload() => RunLab("critter_reload", 60);
        [UnityTest] public IEnumerator Ui() => RunLab("critter_ui", 60);
        [UnityTest] public IEnumerator Match2() => RunLab("critter_match_2", 900);
        [UnityTest] public IEnumerator Match3() => RunLab("critter_match_3", 900);
        [UnityTest] public IEnumerator Match() => RunLab("critter_match", 1200);
        [UnityTest] public IEnumerator Match16() => RunLab("critter_match_16", 1500);
        [UnityTest] public IEnumerator Balance() => RunLab("critter_balance", 3000);

        [UnityTest]
        public IEnumerator Static()
        {
            CritterCourtMode.LabOverride = "critter_rocket";
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(9), dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                var gs = srv.Session;
                gs.ServerLoadMode("critter_court");
                var m = (CritterCourtMode)gs.Mode!;
                for (int i = 0; i < 30; i++) gs.Tick();
                yield return null;
                var ph = (SessionPhysics)gs.Physics;
                var hits = new double[3];
                for (int i = 0; i < 3; i++)
                {
                    m.ApplySize(i);
                    Physics.SyncTransforms();
                    float cz = (float)CritterCourtMode.CourtCz(i);
                    hits[i] = ph.Ray(new Vec3(0.6f, 3, cz), new Vec3(30, 3, cz), 2u) is RayHit h ? h.Position.X : 99;
                    Assert.AreEqual(CritterCourtMode.SizeOf(i).Hx, hits[i], 0.02, GdFormat.F("size %d: the hedge wall at hx", (long)i));
                }
                float czb = (float)CritterCourtMode.CourtCz(2);
                double net = ph.Ray(new Vec3(-5, 3, czb), new Vec3(5, 3, czb), 2u) is RayHit n ? n.Position.X : 99;
                bool netWorld = ph.Ray(new Vec3(-5, 3, czb), new Vec3(5, 3, czb), 1u) != null;
                double court = ph.Ray(new Vec3(-4, 5, czb), new Vec3(-4, -1, czb), 1u) is RayHit c ? c.Position.Y : -9;
                var pen = Pg.Pen;
                double plat = ph.Ray(pen + new Vec3(0, 6, 0), pen + new Vec3(0, -1, 0), 1u) is RayHit p ? p.Position.Y : -9;
                float pr = (float)SmuckoDome.Core.Modes.CritterCourt.CourtRules.PenR(m.S);   // (the host's tick keeps the platform at the rules' radius)
                double edge = ph.Ray(pen + new Vec3(pr - 0.5f, 6, 0), pen + new Vec3(pr - 0.5f, -1, 0), 1u) is RayHit e ? e.Position.Y : -9;
                m.SetPenRadius(pr - 1.0);
                Physics.SyncTransforms();
                double edgeSmall = ph.Ray(pen + new Vec3(pr - 0.5f, 6, 0), pen + new Vec3(pr - 0.5f, -1, 0), 1u) is RayHit e2 ? e2.Position.Y : -9;
                var tc = m.TabCard()!;
                Debug.Log(GdFormat.F("PCLAB cc_static: hedge walls at x %.2f / %.2f / %.2f (hx 9 / 12 / 15); net wall x %.2f, world ray blocked by the net %s; court top %.2f; pen top %.2f (r %.1f), 0.5 m inside the edge %.2f -> %.2f (r - 1); seed %d, tab %s / %s",
                    hits[0], hits[1], hits[2], net, netWorld.ToString(), court, plat, (double)pr, edge, edgeSmall, m.LevelSeed, tc.Id, tc.Team));
                Assert.AreEqual(-0.5, net, 0.02, "the net's player-only wall (1 m thick at x 0)");
                Assert.IsFalse(netWorld, "rockets (world rays) fly over / through the net");
                Assert.AreEqual(0.06, court, 0.01, "the court's top");
                Assert.AreEqual(CritterCourtMode.PenY, plat, 0.02, "the Pen platform's top");
                Assert.AreEqual(CritterCourtMode.PenY, edge, 0.02, "0.5 m inside the edge is platform");
                Assert.Less(edgeSmall, 0.2, "1 m smaller: the same spot is the mud");
                Assert.AreEqual(0L, m.LevelSeed, "a lab that isn't seeded plays the classic court");
                Assert.AreEqual("critter_court:0", tc.Id);
                Assert.AreEqual("Teams  ·  " + m.CourtName(), tc.Team);
            }
            finally
            {
                CritterCourtMode.LabOverride = "";
            }
        }

        /// <summary>P4-CC-17 (the looks part, animals.gd:70-323): every animal and Pete as animals.gd builds them (part and
        /// tag counts), the team hat, and the wiggle: a walking animal's legs bob (a still one's don't), the bee's wings flap;
        /// Pete's prop part list has its collider first.</summary>
        [UnityTest]
        public IEnumerator AnimalLooks()
        {
            var root = new GameObject("cc_looks").transform;
            try
            {
                // parts, wing, leg, tail, shell (animals.gd)
                var want = new (int Parts, int Wing, int Leg, int Tail, int Shell)[]
                {
                    (11, 2, 0, 0, 0), (13, 0, 4, 3, 0), (12, 2, 2, 1, 0), (15, 0, 4, 1, 0), (11, 0, 0, 0, 3),
                    (15, 0, 8, 0, 0), (14, 0, 4, 1, 0), (12, 0, 6, 0, 0), (12, 0, 4, 1, 0),
                };
                var lines = new System.Collections.Generic.List<string>();
                for (int k = 0; k <= CcAnimalLooks.Pete; k++)
                {
                    var look = CcAnimalLooks.Build(root, k, new Rgba(0.9f, 0.2f, 0.2f));
                    int n = look.Root.childCount;
                    var w = want[k];
                    lines.Add(GdFormat.F("%s %d", k < 8 ? CcAnimalLooks.Kinds[k] : "pete", (long)(n - 2)));
                    Assert.AreEqual(w.Parts + 2, n, "parts + the hat and its brim, kind " + k);
                    Assert.AreEqual(w.Wing, look.Tags["wing"].Count, "wings, kind " + k);
                    Assert.AreEqual(w.Leg, look.Tags["leg"].Count, "legs, kind " + k);
                    Assert.AreEqual(w.Tail, look.Tags["tail"].Count, "tails, kind " + k);
                    Assert.AreEqual(w.Shell, look.Tags["shell"].Count, "shells, kind " + k);
                }
                var goat = CcAnimalLooks.Build(root, 3, new Rgba(0, 0, 0, 0));
                Assert.AreEqual(15, goat.Root.childCount, "no hat when its colour is clear");
                var leg = goat.Tags["leg"][0];
                CcAnimalLooks.Animate(goat, 0.1, 0.0);
                float still = leg.Part.localPosition.y;
                CcAnimalLooks.Animate(goat, 0.1, 4.0);
                float walking = leg.Part.localPosition.y;
                var bee = CcAnimalLooks.Build(root, 0, new Rgba(0, 0, 0, 0));
                var wing = bee.Tags["wing"][0].Part;
                CcAnimalLooks.Animate(bee, 0.0, 0.0);
                var w0 = wing.localRotation;
                CcAnimalLooks.Animate(bee, 0.2, 0.0);   // (once a second: slow enough not to flicker)
                float flap = Quaternion.Angle(w0, wing.localRotation);
                var pp = CcAnimalLooks.PropParts(CcAnimalLooks.Pete);
                Debug.Log(GdFormat.F("PCLAB cc_looks: parts %s; goat leg y still %.3f, walking %.3f; bee wing flaps %.1f deg in 0.2 s; Pete prop parts %d",
                    string.Join(", ", lines), (double)still, (double)walking, (double)flap, (long)pp.Count));
                Assert.AreEqual(-0.36f, still, 0.001f, "a still goat's leg at rest");
                Assert.Greater(walking, still + 0.01f, "a walking goat's leg bobs");
                Assert.Greater(flap, 20f, "the bee's wings flap");
                Assert.AreEqual(13, pp.Count, "Pete's prop: the collider, then 12 look parts");
                Assert.IsTrue(((GdDict<string, object?>)pp[0]!).ContainsKey("size") && !((GdDict<string, object?>)pp[0]!).ContainsKey("nocol"), "the collider first");
            }
            finally
            {
                Object.Destroy(root.gameObject);
            }
            yield return null;
        }

        /// <summary>P4-CC-14: the server wiring on Core CourtRules. A host alone (no lab): filler bots even the teams to 2 v 2
        /// (_balance), the small court (size 0) is applied, the seed's cover is laid (classic: 2 bushes + a chair a side; else
        /// procgen's mirrored set) and the size's golds placed; then bot play (BotInput for the fillers) fires rockets and makes animals, and the host gets the state
        /// (_c_state) and the rockets / booms / turns through the fx path.</summary>
        [UnityTest]
        public IEnumerator Spawns()
        {
            using var srv = SessionPeer.Server(LabPort.At(9), dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            var gs = srv.Session;
            gs.ServerLoadMode("critter_court");
            var m = (CritterCourtMode)gs.Mode!;
            for (int i = 0; i < 60; i++) gs.Tick();
            yield return null;
            int t0 = CritterCourtMode.TeamIdsOf(m, 0), t1 = CritterCourtMode.TeamIdsOf(m, 1);
            int covers = m.CoverProps.Count, coverItems = m.CoverItems.Count, golds = m.S.Golds.Count, size = m.S.SizeI, bots = m.S.MyBots.Count;
            int ticks = 0;
            while (ticks < 60 * 40 && m.S.Shots < 4)
            {
                for (int i = 0; i < 60; i++, ticks++) gs.Tick();
                yield return null;
            }
            for (int i = 0; i < 60 * 15; i++, ticks++) gs.Tick();
            yield return null;
            int turned = m.S.Turned[0] + m.S.Turned[1];
            Debug.Log(GdFormat.F("PCLAB cc_spawns: teams %d v %d (%d filler bots), size %d, cover %d, golds %d; after %.1f s: shots %d, turned %d, calls %d, fx %d; host got states %d, rockets %d, booms %d, turns %d; phase %s round %d",
                (long)t0, (long)t1, (long)bots, (long)size, (long)covers, (long)golds, ticks / 60.0, (long)m.S.Shots, (long)turned, (long)m.CallsRun, (long)m.FxSent,
                (long)m.StatesGot, (long)m.RocketsGot, (long)m.BoomsGot, (long)m.TurnsGot, m.Phase.ToString(), (long)m.RoundN));
            Assert.AreEqual(2, t0, "team 0 filled to 2");
            Assert.AreEqual(2, t1, "team 1 filled to 2");
            Assert.AreEqual(3, bots, "three filler bots with the host");
            Assert.AreEqual(0, size, "4 players: the small court");
            // (no lab: the level seed is random, so the cover is generated for (seed, round, size) unless the seed is 0)
            Assert.AreEqual(coverItems, covers, "every cover item laid as a prop");   // (read together: a later round lays new cover)
            Assert.GreaterOrEqual(covers, 4, "cover on both halves");
            if (m.LevelSeed == 0)
                Assert.AreEqual(6, covers, "the classic cover: two bushes and a chair a side");
            Assert.AreEqual(Pg.Sizes[0].Gold / 2 * 2, golds, "the size's golds");
            Assert.Greater(m.S.Shots, 0, "the bots fire");
            Assert.Greater(m.StatesGot, 10, "the host gets the state");
            Assert.AreEqual(m.S.Shots, m.RocketsGot, "every rocket goes out through _c_rocket");
            Assert.Greater(m.BoomsGot, 0, "booms");
        }

        /// <summary>P4-CC-24 (game.gd:4324-4422 cc_seed_net, S-SMOKE): a seeded lab host plays a generated court; two real
        /// clients (one joining a second later) get the seed through the shared message, generate the same set for the round
        /// and size they see, see every cover prop where that set puts it (the late joiner: within 1.5 m, bots may have
        /// shoved it), and show the court's name in their Tab chip. (The clients' report is read here directly instead of the
        /// _lab_seed_rep rpc.)</summary>
        [UnityTest]
        public IEnumerator SeedNet()
        {
            CritterCourtMode.LabOverride = "cc_seed_net";
            var kids = new System.Collections.Generic.List<SessionPeer>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(8), dedicated: false, modes: new ModeRegistry());
                srv.Session.RequestMode("critter_court");
                yield return NetHandshakeTests.Until(() => srv.Session.Mode is CritterCourtMode hm && hm.CoverProps.Count > 0, 15, "the host laid the cover");
                var m = (CritterCourtMode)srv.Session.Mode!;
                SessionPeer Join(int i)
                {
                    var node = SmuckoDome.Net.NetNode.Client("cl_CcSeed" + i, allowMultiple: true);
                    SessionPeer.RegisterAll(node.Facade);
                    var r = new Roster(node.Facade) { LocalName = "CcSeed" + i };
                    r.StartClient();
                    node.Facade.Ready += r.SendRegister;
                    var cl = new SessionPeer(node, r, new ModeRegistry());
                    cl.Node.StartClient("127.0.0.1", LabPort.At(8));
                    kids.Add(cl);
                    return cl;
                }
                static string Hash(System.Collections.Generic.List<SmuckoDome.Core.CritterCourt.CcItem> items)
                {
                    var sb = new System.Text.StringBuilder();
                    foreach (var it in items) sb.Append(GdFormat.F("%s,%.3f,%.3f,%.3f;", it.K, it.X, it.Z, it.Yaw));
                    return sb.ToString();
                }
                bool Ready(SessionPeer c)
                {
                    if (!(c.Session.Mode is CritterCourtMode cm) || cm.LevelSeed < 0 || cm.ClRound < 1 || cm.ClSize < 0)
                        return false;
                    var want = Pg.Generate(cm.LevelSeed, cm.ClRound, cm.ClSize).Items;
                    int n = 0;
                    foreach (var e in c.Session.Entities.Values())
                        if (e is SmuckoDome.Game.Entities.PropBody pb && pb.Data != null && pb.Data.ContainsKey("cc")) n++;
                    return n >= want.Count;
                }
                Join(0);
                yield return NetHandshakeTests.Until(() => Ready(kids[0]), 20, "the first client sees the court");
                yield return new WaitForSeconds(1.0f);
                Join(1);
                yield return NetHandshakeTests.Until(() => kids.TrueForAll(Ready), 20, "the late joiner sees the court");
                string mine = Hash(m.CoverItems);
                var lines = new System.Collections.Generic.List<string>();
                for (int k = 0; k < kids.Count; k++)
                {
                    var c = kids[k];
                    var cm = (CritterCourtMode)c.Session.Mode!;
                    var items = Pg.Generate(cm.LevelSeed, cm.ClRound, cm.ClSize).Items;
                    double maxOff = 0;
                    int seen = 0;
                    foreach (var e in c.Session.Entities.Values())
                    {
                        if (!(e is SmuckoDome.Game.Entities.PropBody pb) || pb.Data == null || !pb.Data.TryGetValue("cc", out var ck))
                            continue;
                        seen++;
                        int idx = (int)GdVar.Int(ck);
                        if (idx < items.Count)
                            maxOff = System.Math.Max(maxOff, System.Math.Sqrt(System.Math.Pow(pb.Position.X - items[idx].X, 2) + System.Math.Pow(pb.Position.Z - items[idx].Z, 2)));
                    }
                    string chip = cm.TabCard()?.Team ?? "";
                    lines.Add(GdFormat.F("client %d: seed %d round %d size %d, %d props, max off %.2f m, chip '%s'", (long)k, cm.LevelSeed, (long)cm.ClRound, (long)cm.ClSize, (long)seen, maxOff, chip));
                    Assert.AreEqual(m.LevelSeed, cm.LevelSeed, "seed");
                    if (cm.ClRound == m.RoundN && cm.ClSize == m.S.SizeI)
                        Assert.AreEqual(mine, Hash(items), "same round and size: the host's set");
                    Assert.AreEqual(items.Count, seen, "every cover prop of the set");
                    Assert.Less(maxOff, k == 0 ? 0.35 : 1.5, "where the set puts it");
                    StringAssert.Contains(m.CourtName(), chip, "the Tab chip names the court");
                }
                Debug.Log(GdFormat.F("PCLAB cc_seed_net: host seed %d round %d size %d, %d pieces; ", m.LevelSeed, (long)m.RoundN, (long)m.S.SizeI, (long)m.CoverItems.Count) + string.Join("; ", lines));
                Assert.Greater(m.LevelSeed, 0L, "a seeded lab plays a generated court");
            }
            finally
            {
                foreach (var k in kids) k.Dispose();
                CritterCourtMode.LabOverride = "";
            }
        }
    }
}
