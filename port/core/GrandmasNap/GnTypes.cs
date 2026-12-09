using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.GrandmasNap
{
    /// <summary>
    /// One cover piece (games/grandmas_nap/procgen.gd:112-118 CLASSIC rows, :248 gen_cover's dict):
    /// {k: kind, p: Vector2 (x, z), yaw: degrees (a GDScript float = double), r: room id}.
    /// </summary>
    public sealed class GnCover
    {
        public string K = "";
        public Vector2 P;
        public double Yaw;
        /// <summary>Room id ("living", "play", "dining"); GDScript reads it with c.get("r", "living").</summary>
        public string R = "living";

        public GnCover() { }
        public GnCover(string k, Vector2 p, double yaw, string r) { K = k; P = p; Yaw = yaw; R = r; }
        public GnCover Clone() => new GnCover(K, P, Yaw, R);
    }

    /// <summary>
    /// procgen.gd:323-386 measure(): the validator numbers. "_route" = Route (cell indices of the safest route).
    /// TripM / TripExpoM are set only when measure(full = true) gets that far (null otherwise).
    /// </summary>
    public sealed class GnMeasure
    {
        public bool Doors;
        public double SeenFrac;
        public double RouteM;
        public double ExpoM;
        public int Pockets;
        public int Sealed;
        public bool Keep;
        public List<int> Route = new List<int>();
        public double? TripM;
        public double? TripExpoM;
    }

    /// <summary>procgen.gd:143-176 generate(): {"seed", "rows", "safe", "cover", "attempt", "fallback", "fails", "m"}.</summary>
    public sealed class GnLayout
    {
        public long Seed;
        public List<int> Rows = new List<int>();
        public int Safe;
        public List<GnCover> Cover = new List<GnCover>();
        public int Attempt;
        public bool Fallback;
        /// <summary>reason -&gt; count, in first-failure order (a GDScript Dictionary).</summary>
        public GdDict<string, int> Fails = new GdDict<string, int>();
        public GnMeasure M = new GnMeasure();
    }
}
