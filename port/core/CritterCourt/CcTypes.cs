using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.CritterCourt
{
    /// <summary>A cover piece (games/critter_court/procgen.gd:213, :180 mirrored, :108-110 classic):
    /// {k: kind, x, z, yaw (radians)}. All three numbers are GDScript floats (double). A mirrored piece's x went
    /// through Seeded.mirror_x(Vector3), so it is a float32 value stored back in a double.</summary>
    public sealed class CcItem
    {
        public string K = "";
        public double X;
        public double Z;
        public double Yaw;

        public CcItem() { }
        public CcItem(string k, double x, double z, double yaw) { K = k; X = x; Z = z; Yaw = yaw; }
    }

    /// <summary>procgen.gd:68-76 geom(size_i): {"i", "hx", "hz", "cz", "gold", "band"} (band: Vector2 x = near edge,
    /// y = far edge of the spawn band in |x|).</summary>
    public sealed class CcGeom
    {
        public int I;
        public double Hx;
        public double Hz;
        public double Cz;
        public int Gold;
        public Vector2 Band;
    }

    /// <summary>procgen.gd:137-152 a Pen fence barrier: {"c": Vector2 centre (x, z), "s": Vector2 size, "yaw": radians}.</summary>
    public sealed class CcBox
    {
        public Vector2 C;
        public Vector2 S;
        public double Yaw;
    }

    /// <summary>procgen.gd:155-173 generate(): {"items", "tries" (0 = classic), "why": {reason key: n}, "fallback"
    /// (the key exists only on a fallback: false here otherwise)}.</summary>
    public sealed class CcCover
    {
        public List<CcItem> Items = new List<CcItem>();
        public int Tries;
        public GdDict<string, int> Why = new GdDict<string, int>();
        public bool Fallback;
    }
}
