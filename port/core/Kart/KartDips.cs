using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Kart
{
    /// <summary>A stretch of road that goes underground and comes back up (port-only, Ghoul Manor's catacombs): level at Depth
    /// between two ramps. Each ramp eases in and out with a steady curve (no kink for a kart to fly off or scrape on).</summary>
    public sealed class KartDip
    {
        public string Id = "";
        /// <summary>The lap distances where the road leaves ground level and where it's back on it.</summary>
        public double S0, S1;
        public double Depth = 8.0;
        /// <summary>The ramps' steepest slope (rise over run), and the metres over which it comes on at the top and goes off at the
        /// bottom.</summary>
        public double Grade = 0.3, Crest = 10.0, Sag = 8.0;
        /// <summary>The floor is flat across to HalfW from the centre line (the walls stand there), at ground level beyond.</summary>
        public double HalfW = 9.0;
        /// <summary>Where the floor is at least this far down there's a roof over the road, with the ground on top of it.</summary>
        public double RoofAt = 7.2;

        /// <summary>One ramp's length along the road.</summary>
        public double RampLen => Depth / Grade + (Crest + Sag) * 0.5;

        /// <summary>How far down the road is, s metres along the lap.</summary>
        public double DepthAt(double s)
        {
            double x = Math.Min(s - S0, S1 - s);   // (in from the nearer end)
            if (x <= 0.0)
                return 0.0;
            if (x < Crest)
                return Grade * x * x / (2.0 * Crest);
            double left = RampLen - x;
            if (left <= 0.0)
                return Depth;
            return left < Sag ? Depth - Grade * left * left / (2.0 * Sag) : Grade * (x - Crest * 0.5);
        }

        public bool RoofedAt(double s) => DepthAt(s) >= RoofAt;
    }

    public partial class KartTrack
    {
        /// <summary>The stretches of road below the ground (none on most tracks).</summary>
        public List<KartDip> Dips = new List<KartDip>();

        /// <summary>The dip whose floor p is on (in XZ), and how far round the lap that is; null = p is on ordinary ground.</summary>
        public (KartDip? Dip, double S) DipAt(Vector2 p)
        {
            foreach (var dip in Dips)
            {
                double bd = dip.HalfW + 0.5, bs = 0.0;   // (half a metre into the wall: a kart against it is still on the floor)
                bool on = false;
                for (int i = 0; i < Wp.Count; i++)
                {
                    if (Cum[i + 1] <= dip.S0 || Cum[i] >= dip.S1)
                        continue;
                    var r = Seg(p, Wp[i], Wp[(i + 1) % Wp.Count]);
                    double s = GdMath.Lerp(Cum[i], Cum[i + 1], r.T);
                    if (r.D >= bd || s <= dip.S0 || s >= dip.S1)
                        continue;
                    bd = r.D;
                    bs = s;
                    on = true;
                }
                if (on)
                    return (dip, bs);
            }
            return (null, 0.0);
        }

        /// <summary>Has a kart at p, its middle at height y, fallen off the world (into the water, through the floor)? Measured from
        /// the ground where that's below 0, so an underground road isn't a fall.</summary>
        public bool Fallen(Vector2 p, double y)
        {
            if (y >= FallY)
                return false;
            var (dip, s) = DipAt(p);
            return dip == null || y < FallY - dip.DepthAt(s);
        }

        /// <summary>On top of an underground road's roof (or in the air over it): right over the road, but not on it.</summary>
        public bool OnRoof(Vector2 p, double y)
        {
            var (dip, s) = DipAt(p);
            return dip != null && dip.RoofedAt(s) && y > -dip.DepthAt(s) * 0.4;
        }

        /// <summary>The road's centre line from lap distance s0 to s1 (the waypoints between, and both ends), moved lat metres to the
        /// right with mitred corners: where a tunnel's walls stand.</summary>
        public List<Vector2> Offset(double s0, double s1, double lat)
        {
            var c = new List<Vector2> { AtLap(s0) };
            for (int i = 0; i < Wp.Count; i++)
                if (Cum[i] > s0 + 0.01 && Cum[i] < s1 - 0.01)
                    c.Add(Wp[i]);
            c.Add(AtLap(s1));
            var o = new List<Vector2>();
            for (int i = 0; i < c.Count; i++)
            {
                var d0 = (c[Math.Max(i, 1)] - c[Math.Max(i, 1) - 1]).Normalized();
                int j = Math.Min(i, c.Count - 2);
                var d1 = (c[j + 1] - c[j]).Normalized();
                Vector2 n0 = new Vector2(-d0.Y, d0.X), n1 = new Vector2(-d1.Y, d1.X);
                var m = (n0 + n1).Normalized();
                o.Add(c[i] + m * (float)(lat / Math.Max(0.5, (double)m.Dot(n0))));
            }
            return o;
        }

        /// <summary>The point s metres along the lap (0..LapLen).</summary>
        public Vector2 AtLap(double s)
        {
            int i = 0;
            while (i < Wp.Count - 1 && Cum[i + 1] <= s)
                i++;
            return Wp[i].Lerp(Wp[(i + 1) % Wp.Count], (s - Cum[i]) / (Cum[i + 1] - Cum[i]));
        }
    }
}
