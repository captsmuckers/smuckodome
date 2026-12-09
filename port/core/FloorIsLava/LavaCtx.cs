// games/floor_is_lava/procgen.gd class Ctx (procgen.gd:1720-1985): the parts the generated floors use (the hand-made
// piece library is off since the room layouts, USE_LIB = false). A Ctx turns native (classic room) coordinates into
// placed ones; the generated pieces use _ident() (no turning), whose float32 arithmetic is kept as is.
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.FloorIsLava
{
    /// <summary>procgen.gd:1720 Ctx.</summary>
    public sealed class LavaCtx
    {
        public const double HX = 12.5;
        public const double HZ = 7.5;
        public const double FH = 9.0;
        public const double CLEAR = 8.7;
        public const double TOPP = CLEAR - 1.8;

        public List<Rec> Recs = new List<Rec>();
        public List<List<double>> Holes = new List<List<double>>();
        public List<List<Waypoint>> Routes = new List<List<Waypoint>>();
        public List<LavaDecoy> Decoys = new List<LavaDecoy>();
        public string Home = "n";
        public string Wall = "n";
        public double M = 1.0;
        public double Du = 0.0;
        public double Db = 0.0;
        public double S = 1.0;
        public bool Swap;
        public List<double> Nh = new List<double>();

        /// <summary>procgen.gd:1745 O.</summary>
        public static Vector2 O(string w)
        {
            switch (w)
            {
                case "s": return new Vector2(0, (float)HZ);
                case "w": return new Vector2((float)-HX, 0);
                case "e": return new Vector2((float)HX, 0);
            }
            return new Vector2(0, (float)-HZ);
        }

        /// <summary>procgen.gd:1755 T.</summary>
        public static Vector2 T(string w)
        {
            switch (w)
            {
                case "s": return new Vector2(-1, 0);
                case "w": return new Vector2(0, -1);
                case "e": return new Vector2(0, 1);
            }
            return new Vector2(1, 0);
        }

        /// <summary>procgen.gd:1765 Nn.</summary>
        public static Vector2 Nn(string w)
        {
            switch (w)
            {
                case "s": return new Vector2(0, -1);
                case "w": return new Vector2(1, 0);
                case "e": return new Vector2(-1, 0);
            }
            return new Vector2(0, 1);
        }

        /// <summary>Vector2.dot (real_t math).</summary>
        static double Dot(Vector2 a, Vector2 b) => (float)((float)(a.X * b.X) + (float)(a.Y * b.Y));

        /// <summary>procgen.gd:1798 setup.</summary>
        public void Setup(string h, string w, double mirror, double slideU, double slideB, double stretch)
        {
            Home = h;
            Wall = w;
            M = mirror;
            Du = slideU;
            Db = slideB;
            S = stretch;
            Swap = (h == "n" || h == "s") != (w == "n" || w == "s");
        }

        /// <summary>procgen.gd:1808 P: native (classic room) point -> placed.</summary>
        public Vector2 P(double x, double z)
        {
            var d = new Vector2((float)x, (float)z) - O(Home);
            double a = Dot(d, T(Home)) * S * M + Du;
            double b = Dot(d, Nn(Home)) + Db;
            return O(Wall) + T(Wall) * (float)a + Nn(Wall) * (float)b;
        }

        /// <summary>procgen.gd:1814 P3.</summary>
        public Vector3 P3(Vector3 v)
        {
            var p = P(v.X, v.Z);
            return new Vector3(p.X, v.Y, p.Y);
        }

        /// <summary>procgen.gd:1819 V: native direction -> placed.</summary>
        public Vector3 V(Vector3 v)
        {
            var d = new Vector2(v.X, v.Z);
            var r = T(Wall) * (float)(Dot(d, T(Home)) * M) + Nn(Wall) * (float)Dot(d, Nn(Home));
            return new Vector3(r.X, v.Y, r.Y);
        }

        /// <summary>procgen.gd:1824 Sz.</summary>
        public Vector2 Sz(double w, double d) => Swap ? new Vector2((float)d, (float)w) : new Vector2((float)w, (float)d);

        /// <summary>procgen.gd:1917 rope.</summary>
        public void Rope(double x, double z, double y0, double y1 = FH + 0.3, bool pipe = false)
        {
            var p = P(x, z);
            Recs.Add(new Rec { F = "rope", X = p.X, Z = p.Y, Y0 = y0, Y1 = y1, Pipe = pipe });
        }

        /// <summary>procgen.gd:1929 hatch: the piece's hatch (in the ceiling).</summary>
        public void Hatch(double x, double z, double w, double d)
        {
            Nh = new List<double> { x, z, w, d };
            var p = P(x, z);
            var sz = Sz(w, d);
            Holes.Add(new List<double> { p.X, p.Y, sz.X, sz.Y });
        }

        /// <summary>procgen.gd:1958 go.</summary>
        public Waypoint Go(double x, double y, double z) =>
            new Waypoint { A = "go", P = P3(new Vector3((float)x, (float)y, (float)z)) };

        /// <summary>procgen.gd:1961 jp.</summary>
        public Waypoint Jp(double x, double y, double z) =>
            new Waypoint { A = "jump", P = P3(new Vector3((float)x, (float)y, (float)z)) };

        /// <summary>procgen.gd:1964 clmb.</summary>
        public Waypoint Clmb(double x, double y, double z, Vector3 n, double y0, double top, Vector3? c = null)
        {
            var cc = c ?? new Vector3((float)x, (float)top, (float)z);
            return new Waypoint { A = "climb", P = P3(new Vector3((float)x, (float)y, (float)z)), N = V(n), C = P3(cc), T = top, B = y0 };
        }

        /// <summary>procgen.gd:1968 up.</summary>
        public Waypoint Up(double x, double z) =>
            new Waypoint { A = "up", P = P3(new Vector3((float)x, (float)FH, (float)z)) };

        /// <summary>procgen.gd:1971 route.</summary>
        public void Route(List<Waypoint> wps) => Routes.Add(wps);
    }
}
