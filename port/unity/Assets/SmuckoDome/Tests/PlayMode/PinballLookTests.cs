using System;
using NUnit.Framework;
using SmuckoDome.App.Lobby;
using SmuckoDome.Game.Space;
using UnityEngine;
using Bld = SmuckoDome.Game.World.Build;
using PS = SmuckoDome.Core.Casino.PinballSim;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>MOONSHINE RUN is drawn where the game plays: the field's frame, the flippers, the ramp under the glass; and a ball moves in every picture of a fast screen.</summary>
    public class PinballLookTests
    {
        static Vector3 Drawn(double u, double v, double h)
        {
            var q = Bld.EulerDeg(new Vec3((float)PinballTable.TiltDeg, 0, 0));
            return PinballTable.W(Vec3.Zero).ToUnity() + PinballTable.FieldO.ToUnity() + q * PinballTable.Fp(u, v, h).ToUnity();
        }

        [Test]
        public void TheFieldIsDrawnWhereTheBallsAre()
        {
            foreach (double u in new[] { 0.0, 0.2, 0.51 })
                foreach (double v in new[] { -0.05, 0.4, 1.08 })
                    Assert.Less(Vector3.Distance(Drawn(u, v, PS.R), PinballTable.OnField(u, v, PS.R).ToUnity()), 1e-4f, u + ", " + v);
        }

        [Test]
        public void TheFlippersPointWhereTheGamesDo()
        {
            for (int s = 0; s < 2; s++)
                foreach (double a in new[] { PS.FlRest, 0.0, PS.FlUp })
                {
                    var tip = PS.FlipTip(s, a);
                    var drawn = PinballTable.Fp(PS.Pivots[s].X, PS.Pivots[s].Y).ToUnity() + PinballView.Turn(s, (float)a) * Vector3.right * (float)PS.FlLen;
                    Assert.Less(Vector3.Distance(drawn, PinballTable.Fp(tip.X, tip.Y).ToUnity()), 5e-4f, "flipper " + s + " at " + a);
                }
        }

        [Test]
        public void ABallOnTheRampStaysUnderTheGlass()
        {
            for (double f = 0; f <= 1.0; f += 0.01)
            {
                var c = PinballTable.FieldToCab(PinballTable.RampAt(f) + new Vec3(0, (float)(PS.R + 0.004), 0));
                Assert.Less(c.Y + (float)PS.R, PinballView.GlassY(c.Z), "at " + f);
            }
        }

        /// <summary>60 ticks a second on a 120, 144 and 60 Hz screen: every picture moves on, evenly, less than a tick behind.</summary>
        [Test]
        public void ABallMovesInEveryPicture([Values(120, 144, 60)] int hz)
        {
            var w = new TickBetween();
            float dt = 1f / hz;
            double clock = 0.0;
            float was = 0f;
            for (int i = 0; i < hz * 2; i++)
            {
                clock += dt;
                long tick = (long)(clock * 60.0 + 1e-6);
                float x = w.At(tick, new Vector3(tick * 0.02f, 0f, 0f), dt).x;
                if (i > 10)
                {
                    Assert.AreEqual(0.02f * 60f / hz, x - was, 0.0035f, "picture " + i);
                    Assert.Less(clock * 1.2 - x, 0.02 * 2.05, "not behind");
                }
                was = x;
            }
            Assert.AreEqual(9f, w.At(100000, new Vector3(9f, 0f, 0f), dt).x, 1e-5f, "a new ball is there at once, not drawn across the field");
        }
    }
}
