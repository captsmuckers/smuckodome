using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.App.Lobby;
using UnityEngine;
using UnityEngine.TestTools;
using P = SmuckoDome.Core.Casino.PachinkoRules;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>What a STEEL RAIN cabinet shows is what the server dealt: a ball is seen going into the cup it's paid for and stays behind its plate, a lost one goes by; and
    /// FEVER and TILT end on the screen when they end.</summary>
    public class PachinkoLookTests
    {
        [Test]
        public void ABallEndsBehindThePlateItIsPaidFor()
        {
            var rng = new System.Random(4);
            var seen = new int[4];
            for (int i = 0; i < 1500; i++)
            {
                var r = P.Sim(rng.Next(1024), rng.Next(256), rng.Next(65536));
                var b = new PachinkoTable.Ball { Cab = 0, Path = r.Path, End = r.End, Pocket = r.Pocket };
                int cup = PachinkoTable.CupOf(b);
                seen[cup + 1]++;
                double end = PachinkoTable.EndT(b);
                Assert.Less(Vec2.Distance(PachinkoTable.Seen(b, end - 1e-6), PachinkoTable.Seen(b, end + 1e-6)), 0.02f, "no leap at the pocket");
                var last = PachinkoTable.Seen(b, end + 0.35);
                if (cup < 0)
                {
                    Assert.AreEqual("out", r.Pocket);
                    Assert.Less(last.Y, PachinkoTable.FieldLow - (float)P.BallR + 0.10f, "a lost ball is gone below");
                    continue;
                }
                var m = PachinkoTable.Mouth(cup);
                float R = (float)P.BallR;
                Assert.Less(Math.Abs(last.X - m.X), P.CatchW + 0.001, "it falls into that cup");
                Assert.Less(last.Y + R, m.Y + PachinkoTable.PlateTop + 0.002f, "and is behind its plate, the top");
                Assert.Greater(last.Y + R, m.Y + PachinkoTable.PlateLow, "not out below it");
            }
            foreach (int n in seen)
                Assert.Greater(n, 3, "all four ends were seen: " + string.Join(", ", seen));
        }

        [Test]
        public void NothingStandsInTheBallsWay()
        {
            Assert.Greater(PachinkoTable.CupX - 0.005f, P.BoardX + 2.0 * P.BallR, "the plates are in front of the balls");
            Assert.Greater(PachinkoTable.GlassX - 0.002f, PachinkoTable.CupX + 0.005f, "the glass in front of the plates");
            foreach (var p in P.Pins())
                Assert.IsTrue(Math.Abs(p.X) < PachinkoTable.FieldHalf && p.Y > PachinkoTable.FieldLow && p.Y < PachinkoTable.FieldTop, "a pin on the field");
            // up the rail and over the top: inside the field's round corner
            var path = P.Sim(900, 100, 5).Path;
            for (double t = 0; t < P.LaunchT; t += 0.005)
            {
                var u = PachinkoTable.BallAt(path, t);
                float cx = PachinkoTable.FieldHalf - 0.18f, cy = PachinkoTable.FieldTop - 0.18f, R = (float)P.BallR;
                Assert.Less(Math.Abs(u.X) + R, PachinkoTable.FieldHalf + 0.001f);
                Assert.Less(u.Y + R, PachinkoTable.FieldTop);
                if (Math.Abs(u.X) > cx && u.Y > cy)
                    Assert.Less(Math.Sqrt((Math.Abs(u.X) - cx) * (Math.Abs(u.X) - cx) + (u.Y - cy) * (u.Y - cy)) + R, 0.181, "round the corner at " + t);
            }
        }

        /// <summary>The server's countdown reaches the screens without a ball being fired.</summary>
        [UnityTest]
        public IEnumerator FeverAndTiltEndOnTheScreen()
        {
            using var srv = SessionPeer.Server(LabPort.At(17), dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            var gs = srv.Session;
            gs.ServerLoadMode("lobby");
            for (int i = 0; i < 600 && !(gs.Mode is LobbyMode && gs.PlayersByPeer.ContainsKey(1)); i++)
            {
                gs.Tick();
                yield return null;
            }
            var y = (LobbyMode)gs.Mode!;
            y.Area.Keep = true;
            var k = y.Area.Make().Pachinko!;
            void Run(double s)
            {
                for (int i = 0; i < s * 60; i++)
                {
                    gs.Tick();
                    k.ClientTick(1.0 / 60.0);
                }
            }
            Run(0.5);
            k.Cabs[0].Fever = 2.5;
            k.Cabs[2].Tilt = 3.5;
            Run(0.2);
            Assert.IsTrue(k.TulipWide[0], "FEVER opens the cups");
            Assert.AreEqual("FEVER 3!", k.CabSign[0]);
            Assert.IsFalse(k.TulipLit[2], "TILT puts the lights out");
            Run(1.0);
            Assert.AreEqual("FEVER 2!", k.CabSign[0], "it counts down");
            Run(3.0);
            Assert.IsFalse(k.TulipWide[0], "FEVER is over");
            Assert.IsTrue(k.TulipLit[2], "TILT is over");
            Assert.AreEqual("STEEL RAIN", k.CabSign[0]);
            Assert.AreEqual("STEEL RAIN", k.CabSign[2]);
        }
    }
}
