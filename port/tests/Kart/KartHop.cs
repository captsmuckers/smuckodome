using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;

namespace SmuckoDome.Core.Tests.Kart
{
    /// <summary>A kart sent along a line over the ground in the real handling (KartHandling; its own sums before 2026-12-21), gas down,
    /// held to it sideways (so what's asked is up and down only), no walls. For "does it clear the lake" and "does it fly off the hill"; the lab kart_jump is the same question in
    /// the engine's physics.</summary>
    static class KartHop
    {
        public sealed class Flight
        {
            /// <summary>Fell under the track's FallY: a splash and a respawn.</summary>
            public bool Fell;
            /// <summary>The longest time off the ground, how far it went in it, how high over the ground it got, where it took off and landed.</summary>
            public double Air, Far, High;
            public Vector2 Off, Down;
            public double TopSpeed;
        }

        /// <summary>Back over the line, going and looking along it, at the speed it has.</summary>
        static void Guide(SimKart k, Vector2 a, Vector2 b)
        {
            var dir = (b - a).Normalized();
            var on = a + dir * (k.At - a).Dot(dir);
            var v = new Vector2(k.Pose.V.X, k.Pose.V.Z);
            float sp = v.LengthGd();
            k.Pose.P = new Vector3(on.X, k.Pose.P.Y, on.Y);
            k.Pose.V = new Vector3(dir.X * sp, k.Pose.V.Y, dir.Y * sp);
            k.Pose.Q = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(GdVec.Up, -k.Nose.AngleTo(dir)) * k.Pose.Q);
        }

        /// <summary>From the start of line at speed v0. top: its top speed; boostAt(p) = (seconds, power) to give there, 0 = none.
        /// ramp(p): a surface over the ground (NaN = none).</summary>
        public static Flight Run(KartTune tune, KartTrack t, List<Vector2> line, double v0, double top, Func<Vector2, (double T, double Pow)> boostAt, Func<Vector2, double> ramp)
        {
            var w = new SimWorld(t, false) { Extra = p => { double r = ramp(p); return double.IsNaN(r) ? r : Math.Max(r, t.GroundH(p)); } };
            var k = new SimKart(1, false, tune);
            var dir = (line[1] - line[0]).Normalized();
            var at = line[0] + dir;
            k.Put(t.G3(at, KartHandling.RideH), KartTrack.YawOf(dir), v0);
            k.R.C.Gnd = true;
            k.R.C.Top = k.R.C.BaseTop = top;
            var o = new Flight();
            int seg = 0;
            double air = 0.0, high = 0.0;
            var off = at;
            for (int tick = 0; tick < 60 * 90; tick++)
            {
                while (seg < line.Count - 2 && KartTrack.Seg(k.At, line[seg], line[seg + 1]).T >= 0.999)
                    seg++;
                if (seg == line.Count - 2 && (k.At.DistanceTo(line[^1]) < 2.0 || (KartTrack.Seg(k.At, line[seg], line[seg + 1]).T >= 0.999 && k.R.C.Gnd)))
                    break;
                var (bt, bp) = boostAt(k.At);
                if (bt > 0.0 && k.R.C.BoostT <= 0.0)
                    k.R.C.Give(bt, bp);
                k.Step(new KartInput { Thr = 1.0 }, KartSim.Dt, w);
                Guide(k, line[seg], line[seg + 1]);
                k.D.Events.Clear();
                o.TopSpeed = Math.Max(o.TopSpeed, k.Speed);
                if (k.R.C.Gnd)
                {
                    if (air > o.Air)
                    {
                        o.Air = air;
                        o.Far = off.DistanceTo(k.At);
                        o.High = high;
                        o.Off = off;
                        o.Down = k.At;
                    }
                    air = high = 0.0;
                    off = k.At;
                }
                else
                {
                    air += KartSim.Dt;
                    high = Math.Max(high, k.Pose.P.Y - w.H(k.At) - KartHandling.RideH);
                }
                if (t.Fallen(k.At, k.Pose.P.Y))
                {
                    o.Fell = true;
                    o.Down = k.At;
                    return o;
                }
            }
            return o;
        }
    }
}
