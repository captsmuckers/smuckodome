using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Kart
{
    /// <summary>A moving belt on the road (port-only, Boom &amp; Sons): a strip that carries a kart along or holds it back. It never pushes: it's a
    /// factor on the kart's top speed, like a shortcut's <see cref="KartShortcut.Speed"/>, so there's nothing to predict or correct. From S0 to S1
    /// metres round the lap, Lat0 to Lat1 m right of the centre line. It turns round every half <see cref="Period"/>, standing still for
    /// <see cref="Stop"/> s first (the warning), off the race clock alone.</summary>
    public sealed class KartBelt
    {
        public string Id = "";
        public double S0, S1, Lat0, Lat1;
        /// <summary>How much it adds or takes (0.2 = x1.2 with the race, x0.8 against it).</summary>
        public double Pull = 0.2;
        public double Period = 16.0, Stop = 1.2;
        /// <summary>Runs with the race in the first half of its period (or in the second).</summary>
        public bool First = true;

        /// <summary>Which way it runs at race time t: 1 with the race, -1 against it, 0 standing still.</summary>
        public int Runs(double t)
        {
            double u = GdMath.FPosMod(t, Period), half = Period * 0.5;
            if (GdMath.FPosMod(u, half) < Stop)
                return 0;
            return (u < half) == First ? 1 : -1;
        }
    }

    public partial class KartTrack
    {
        public List<KartBelt> Belts = new List<KartBelt>();

        /// <summary>The factor on the top speed of a kart at p at race time t: 1 off the belts. (The engine: over the boost, like grass and a
        /// shortcut's.)</summary>
        public double BeltK(Vector2 p, double t)
        {
            foreach (var b in Belts)
                for (int i = 0; i < Wp.Count; i++)
                {
                    if (Cum[i + 1] <= b.S0 || Cum[i] >= b.S1)
                        continue;
                    var r = Seg(p, Wp[i], Wp[(i + 1) % Wp.Count]);
                    double s = GdMath.Lerp(Cum[i], Cum[i + 1], r.T);
                    if (s <= b.S0 || s >= b.S1 || r.D > W * 0.5 + 1.0)
                        continue;
                    var d = (Wp[(i + 1) % Wp.Count] - Wp[i]).Normalized();
                    double lat = (p - Wp[i]).Dot(new Vector2(-d.Y, d.X));
                    if (lat >= b.Lat0 && lat <= b.Lat1)
                        return 1.0 + b.Pull * b.Runs(t);
                }
            return 1.0;
        }
    }

    public partial class KartRace
    {
        /// <summary>A CPU's lane over the belts: where the aim point is on one that runs against it, onto its neighbour that doesn't, close by the middle (the presses bite further out).</summary>
        public Vector2 BotBeltAim(Vector2 aim)
        {
            if (T.BeltK(aim, RaceT) >= 1.0)
                return aim;
            int i = T.RoadDist(aim).I;
            Vector2 a = T.Wp[i], b = T.Wp[(i + 1) % T.Wp.Count];
            var dir = (b - a).Normalized();
            var right = new Vector2(-dir.Y, dir.X);
            double lat = (aim - a).Dot(right);
            var over = aim + right * (float)((lat > 0.0 ? -1.0 : 1.0) * T.W * 0.1 - lat);
            return T.BeltK(over, RaceT) > 1.0 ? over : aim;
        }
    }
}
