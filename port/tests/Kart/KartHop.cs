using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;

namespace SmuckoDome.Core.Tests.Kart
{
    /// <summary>A kart driven along a line over the ground, up and down only: the handling's own sums (port/unity KartDrive.cs: top speed,
    /// acceleration, boost, gravity x 1.7, the suspension's pull, when it lets go of the ground), no steering and no walls. Good for
    /// "does it clear the lake" and "does it fly off the hill"; the lab kart_jump is the same question in the real physics.</summary>
    static class KartHop
    {
        const double Dt = 1.0 / 60.0, RideH = 0.42, Grav = 9.8 * 1.7, Accel = 1.25, OverDecay = 7.0, BoostAccel = 45.0;

        public sealed class Flight
        {
            /// <summary>Fell under the track's FallY: a splash and a respawn.</summary>
            public bool Fell;
            /// <summary>The longest time off the ground, how far it went in it, how high over the ground it got, where it took off and landed.</summary>
            public double Air, Far, High;
            public Vector2 Off, Down;
            public double TopSpeed;
        }

        /// <summary>From the start of line at speed v0. top: its top speed; boostAt(p) = (seconds, power) to give there, 0 = none.
        /// ramp(p): a surface over the ground (NaN = none).</summary>
        public static Flight Run(KartTrack t, List<Vector2> line, double v0, double top, Func<Vector2, (double T, double Pow)> boostAt, Func<Vector2, double> ramp)
        {
            var cum = new List<double> { 0.0 };
            for (int i = 0; i < line.Count - 1; i++)
                cum.Add(cum[i] + line[i].DistanceTo(line[i + 1]));
            Vector2 At(double s)
            {
                int i = 0;
                while (i < line.Count - 2 && cum[i + 1] <= s)
                    i++;
                return line[i].Lerp(line[i + 1], (s - cum[i]) / (cum[i + 1] - cum[i]));
            }
            double H(double s)
            {
                var p = At(s);
                double r = ramp(p), g = t.GroundH(p);
                return double.IsNaN(r) ? g : Math.Max(g, r);
            }
            var o = new Flight();
            double tilt = 0.0, s = 1.0, y = H(1.0) + RideH, vs = v0, vy = v0 * (H(1.1) - H(1.0)) * 10.0, boost = 0.0, pow = 1.0, air = 0.0, offS = 0.0, high = 0.0;
            bool gnd = true;
            while (s < cum[^1] - 1.0)
            {
                // the wheels, 0.62 m before and behind its middle, square to the kart (lined up with the ground it was last on); one
                // that finds no ground within its ray's length doesn't count (over a lip: the back ones still hold it)
                int hits = 0;
                double d = 0.0, rise = 0.0, bc = Math.Cos(tilt), bs = Math.Sin(tilt);
                foreach (double w in new[] { 0.62, -0.62 })
                {
                    double x = s + w * bc, up = y + w * bs - H(x), k = (H(x + 0.02) - H(x - 0.02)) / 0.04;
                    double r = up / (bc + k * bs);   // (along the kart's own down, to a slope k)
                    if (r > RideH + 0.55 || r < -0.35)
                        continue;
                    hits++;
                    d += r;
                    rise += k;
                }
                d = hits > 0 ? d / hits : 99.0;
                double slope = hits > 0 ? rise / hits : 0.0, cos = 1.0 / Math.Sqrt(1.0 + slope * slope), sin = slope * cos;
                bool was = gnd;
                gnd = d < RideH + (was ? 0.35 : 0.12);
                if (gnd)
                    tilt += (Math.Atan(slope) - tilt) * Math.Min(1.0, 16.0 * Dt);
                if (gnd && !was)
                {
                    if (air > o.Air)
                    {
                        o.Air = air;
                        o.Far = s - offS;
                        o.High = high;
                        o.Off = At(offS);
                        o.Down = At(s);
                    }
                    double hit = -vs * sin + vy * cos;
                    if (hit < 0.0)
                    {
                        vs += hit * sin;
                        vy -= hit * cos;
                    }
                }
                if (!gnd && was)
                {
                    offS = s;
                    air = high = 0.0;
                }
                var (bt, bp) = boostAt(At(s));
                if (bt > 0.0)
                {
                    boost = bt;
                    pow = bp;
                }
                double want = boost > 0.0 ? top * pow : top;
                if (gnd)
                {
                    double vf = vs * cos + vy * sin, vn = -vs * sin + vy * cos;
                    if (boost > 0.0 && vf < want)
                        vf = Math.Min(want, vf + BoostAccel * Dt);
                    if (vf < want)
                        vf = Math.Min(want, vf + Accel * want * GdMath.Clamp(1.0 - vf / (1.25 * want), 0.12, 1.0) * Dt);
                    else
                        vf = Math.Max(want, vf - OverDecay * Dt);
                    vn += GdMath.Clamp(300.0 * (RideH - d) - 34.0 * vn, -30.0, 220.0) * Dt;
                    vs = vf * cos - vn * sin;
                    vy = vf * sin + vn * cos;
                    o.TopSpeed = Math.Max(o.TopSpeed, vf);
                }
                else
                {
                    vy -= Grav * Dt;
                    air += Dt;
                    high = Math.Max(high, y - H(s) - RideH);
                }
                boost = Math.Max(0.0, boost - Dt);
                s += vs * Dt;
                y += vy * Dt;
                if (t.Fallen(At(Math.Min(s, cum[^1])), y))
                {
                    o.Fell = true;
                    o.Down = At(s);
                    return o;
                }
            }
            return o;
        }
    }
}
