using System;
using System.Collections;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Game.Modes;
using UnityEngine.TestTools;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// The modes' own unstuck rules (games/*/game.gd unstuck_point / unstuck_allowed), on a host's body in each game:
    /// Bumper (round the rink; not on a ball), Deadline (not up: the balcony; down / riding the elevator: refused),
    /// Sprinkler Jump (out: the porch; soaked or mid-round: refused), Fuse Box (your bleacher; your turn / zapped:
    /// refused), Lawn Chairs (round the ring; seated / held / the scramble: refused), Patio Panic (out: the lounge;
    /// else the nearest boards still up), Yard Sale (in front of your blanket).
    /// </summary>
    public class UnstuckModesTests
    {
        static float Flat(Vec3 a, Vec3 b) => new System.Numerics.Vector2(a.X - b.X, a.Z - b.Z).Length();

        static IEnumerator Load(SessionPeer srv, string id)
        {
            srv.Session.ServerLoadMode(id);
            yield return NetHandshakeTests.Until(() => srv.Session.ModeId == id && srv.Session.PlayersByPeer.ContainsKey(1), 15, id + " with a body");
        }

        [UnityTest]
        public IEnumerator EachModesRules()
        {
            using var srv = SessionPeer.Server(LabPort.At(0), dedicated: false, modes: new ModeRegistry());

            // Bumper
            yield return Load(srv, "bumper");
            {
                var m = (SmuckoDome.Modes.Bumper.BumperMode)srv.Session.Mode!;
                var p = srv.Session.PlayersByPeer[1];
                var at = m.UnstuckPoint(p);
                var c = SmuckoDome.Core.Modes.Bumper.BumperMatch.MapC(m.S.MapId);
                bool ring = Math.Abs(Flat(at, c) - 15.5f) < 0.05f;
                bool spawn = Flat(at, m.SpawnPoint(1, 0)) < 0.05f;
                Assert.IsTrue(ring || spawn, "round the rink (R_MAX + 5) or a spawn: " + at);
                var had = m.S.BallOf.Get(1, null);
                m.S.BallOf[1] = had ?? new SmuckoDome.Core.Modes.Bumper.BmBall();
                Assert.AreEqual("You're on a ball: roll your way out!", m.UnstuckAllowed(p));
                m.S.BallOf.Remove(1);
                Assert.AreEqual("", m.UnstuckAllowed(p), "off the ball: fine");
                if (had != null)
                    m.S.BallOf[1] = had;
            }

            // Deadline
            yield return Load(srv, "deadline");
            {
                var m = (SmuckoDome.Modes.Deadline.DeadlineMode)srv.Session.Mode!;
                var p = srv.Session.PlayersByPeer[1];
                yield return NetHandshakeTests.Until(() => m.S.Pl.ContainsKey(1), 15, "deadline's player row");
                m.S.Stage = "play";
                m.S.Pl[1].St = SmuckoDome.Core.Deadline.DlSt.Down;
                Assert.AreEqual("You're down: a teammate has to revive you.", m.UnstuckAllowed(p));
                var at = m.UnstuckPoint(p);
                var lo = SmuckoDome.Core.Deadline.Floor.BalconyLo;
                var hi = SmuckoDome.Core.Deadline.Floor.BalconyHi;
                Assert.AreEqual((lo.X + hi.X) * 0.5f, at.X, 0.05f, "down: the balcony's middle");
                Assert.AreEqual((lo.Y + hi.Y) * 0.5f, at.Z, 0.05f);
                m.S.Pl[1].St = SmuckoDome.Core.Deadline.DlSt.Up;
                Assert.AreEqual("", m.UnstuckAllowed(p));
                m.S.Stage = "elevator";
                Assert.AreEqual("Hold on: you're riding the elevator.", m.UnstuckAllowed(p));
                var up = m.UnstuckPoint(p);
                Assert.Greater(Flat(up, new Vec3((lo.X + hi.X) * 0.5f, 0, (lo.Y + hi.Y) * 0.5f)), 0.5f, "up: not the balcony");
            }

            // Sprinkler Jump
            yield return Load(srv, "sprinkler_jump");
            {
                var m = (SmuckoDome.Modes.SprinklerJump.SprinklerJumpMode)srv.Session.Mode!;
                var p = srv.Session.PlayersByPeer[1];
                m.S.Out[1] = true;
                var at = m.UnstuckPoint(p);
                var porch = SmuckoDome.Core.Modes.SprinklerJump.SprinklerJumpRules.Porch;
                Assert.IsTrue(Flat(at, porch) < 0.05f || Flat(at, porch + new Vec3(1.5f, 0, 0)) < 0.05f, "out: the porch " + at);
                Assert.AreEqual("", m.UnstuckAllowed(p), "out: always");
                m.S.Out.Remove(1);
                m.S.Pending[1] = 1.0;
                Assert.AreEqual("You're soaked: off to the porch!", m.UnstuckAllowed(p));
                m.S.Pending.Remove(1);
                Assert.Greater(Flat(m.UnstuckPoint(p), porch), 0.5f, "in: the round spawns");
            }

            // Fuse Box
            yield return Load(srv, "fuse_box");
            {
                var m = (SmuckoDome.Modes.FuseBox.FuseBoxMode)srv.Session.Mode!;
                var p = srv.Session.PlayersByPeer[1];
                var at = m.UnstuckPoint(p);
                bool bleacher = false;
                for (int i = 0; i < 24; i++)
                    bleacher |= Flat(at, SmuckoDome.Core.Modes.FuseBox.FuseRules.BleacherSpot(i)) < 0.6f;
                Assert.IsTrue(bleacher, "a bleacher seat " + at);
                bool jittered = true;
                for (int i = 0; i < 24; i++)
                    jittered &= Flat(at, SmuckoDome.Core.Modes.FuseBox.FuseRules.BleacherSpot(i)) > 1e-4f;
                Assert.IsTrue(jittered, "game.gd _bleacher_for: your seat, jittered (not the bare round spawn) " + at);
                m.S.Hold[1] = 1.0;
                Assert.AreEqual("Zap! Wait until you land.", m.UnstuckAllowed(p));
                m.S.Hold.Remove(1);
            }

            // Lawn Chairs
            yield return Load(srv, "lawn_chairs");
            {
                var m = (SmuckoDome.Modes.LawnChairs.LawnChairsMode)srv.Session.Mode!;
                var p = srv.Session.PlayersByPeer[1];
                var at = m.UnstuckPoint(p);
                float rr = (float)(SmuckoDome.Core.Modes.LawnChairs.ChairRules.RingRadius(Math.Max(m.S.Chairs.Count, 1)) + 3.0);
                Assert.AreEqual(rr, Flat(at, Vec3.Zero), 0.05f, "round the ring, 3 m out");
                string was = m.S.Stage;
                m.S.Stage = "sit";
                Assert.AreEqual("Not while everyone's going for a chair!", m.UnstuckAllowed(p));
                m.S.Stage = "walk";
                m.S.HolderOf[7] = 1;
                Assert.AreEqual("Someone's got hold of you!", m.UnstuckAllowed(p));
                m.S.HolderOf.Remove(7);
                Assert.AreEqual("", m.UnstuckAllowed(p));
                m.S.Stage = was;
            }

            // Patio Panic
            yield return Load(srv, "patio_panic");
            {
                var m = (SmuckoDome.Modes.PatioPanic.PatioPanicMode)srv.Session.Mode!;
                var p = srv.Session.PlayersByPeer[1];
                m.S.Out[1] = true;
                var at = m.UnstuckPoint(p);
                var lounge = SmuckoDome.Core.Modes.PatioPanic.PatioRules.Lounge;
                Assert.IsTrue(Flat(at, lounge + new Vec3(0, 0, 0.3f)) < 0.05f || Flat(at, lounge + new Vec3(2, 0, 0.3f)) < 0.05f, "out: the lounge " + at);
                m.S.Out.Remove(1);
                if (m.S.TState.Count > 0)
                {
                    var here = p.Position;
                    float best = float.MaxValue;
                    for (int i = 0; i < m.Tiles.Count && i < m.S.TState.Count; i++)
                        if (m.S.TState[i] == 0)
                            best = Math.Min(best, Vec3.Distance(SmuckoDome.Core.Modes.PatioPanic.PatioRules.TilePos(m.S.Grid, i) + Vec3.UnitY, here));
                    var on = m.UnstuckPoint(p);
                    bool aBoard = false;
                    for (int i = 0; i < m.S.TState.Count; i++)
                        aBoard |= Flat(on, SmuckoDome.Core.Modes.PatioPanic.PatioRules.TilePos(m.S.Grid, i)) < 0.05f;
                    Assert.IsTrue(aBoard, "in: on a board " + on);
                }
            }

            // Yard Sale
            yield return Load(srv, "yard_sale");
            {
                var m = (SmuckoDome.Modes.YardSale.YardSaleMode)srv.Session.Mode!;
                var p = srv.Session.PlayersByPeer[1];
                m.S.Blankets[1] = new Vec3(10, 0, 0);
                var at = m.UnstuckPoint(p);
                Assert.IsTrue(Flat(at, new Vec3(8, 0, 0)) < 0.05f || Flat(at, new Vec3(7, 0, 0)) < 0.05f, "in front of your blanket " + at);
            }
        }
    }
}
