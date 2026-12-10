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
    /// 0) gives the Tab card "critter_court:0" with "Classic court" in its chip. (LAB_PORT 7849.)</summary>
    public class CritterCourtLabTests
    {
        [UnityTest]
        public IEnumerator Static()
        {
            CritterCourtMode.LabOverride = "critter_rocket";
            try
            {
                using var srv = SessionPeer.Server(7849, dedicated: false, modes: new ModeRegistry());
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
                double edge = ph.Ray(pen + new Vec3(4.5f, 6, 0), pen + new Vec3(4.5f, -1, 0), 1u) is RayHit e ? e.Position.Y : -9;
                m.SetPenRadius(3.0);
                Physics.SyncTransforms();
                double edgeSmall = ph.Ray(pen + new Vec3(4.5f, 6, 0), pen + new Vec3(4.5f, -1, 0), 1u) is RayHit e2 ? e2.Position.Y : -9;
                var tc = m.TabCard()!;
                Debug.Log(GdFormat.F("PCLAB cc_static: hedge walls at x %.2f / %.2f / %.2f (hx 9 / 12 / 15); net wall x %.2f, world ray blocked by the net %s; court top %.2f; pen top %.2f, at 4.5 m %.2f (r 6) -> %.2f (r 3); seed %d, tab %s / %s",
                    hits[0], hits[1], hits[2], net, netWorld.ToString(), court, plat, edge, edgeSmall, m.LevelSeed, tc.Id, tc.Team));
                Assert.AreEqual(-0.5, net, 0.02, "the net's player-only wall (1 m thick at x 0)");
                Assert.IsFalse(netWorld, "rockets (world rays) fly over / through the net");
                Assert.AreEqual(0.06, court, 0.01, "the court's top");
                Assert.AreEqual(CritterCourtMode.PenY, plat, 0.02, "the Pen platform's top");
                Assert.AreEqual(CritterCourtMode.PenY, edge, 0.02, "4.5 m out is still platform at r 6");
                Assert.Less(edgeSmall, 0.2, "at r 3, 4.5 m out is the mud");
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
                CcAnimalLooks.Animate(bee, 0.04, 0.0);
                float flap = Quaternion.Angle(w0, wing.localRotation);
                var pp = CcAnimalLooks.PropParts(CcAnimalLooks.Pete);
                Debug.Log(GdFormat.F("PCLAB cc_looks: parts %s; goat leg y still %.3f, walking %.3f; bee wing flaps %.1f deg in 0.04 s; Pete prop parts %d",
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
    }
}
