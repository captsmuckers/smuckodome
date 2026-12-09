using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.Bumper
{
    /// <summary>One layout tile ([ring, local transform, parts] in game.gd): ring (0 = the centre), origin, basis columns
    /// X and Z (Y is up), and the size of its top part (the centre disc of a round arena: (2r, 0.5, 2r)).</summary>
    public sealed class BpTile
    {
        public int Ring;
        public Vector3 Origin;
        public Vector3 BX = new Vector3(1, 0, 0);
        public Vector3 BZ = new Vector3(0, 0, 1);
        public Vector3 Size;
    }

    /// <summary>A tile as floor-plan data (_feet): ring, centre O (x, z), Kind "disc" (R1) / "sector" (R0, R1, A0, A1) /
    /// "rect" (Rect), and Area.</summary>
    public sealed class BpFoot
    {
        public int Ring;
        public Vector2 O;
        public string Kind = "";
        public double R0;
        public double R1;
        public double A0;
        public double A1;
        public Rect2 Rect;
        public double Area;
    }

    /// <summary>A bump on a ring seam: Kind "bollard" / "noodle", the tile it sits on, P (x, z), Tan (the noodle's
    /// direction) and D (the orbit size).</summary>
    public sealed class BpBump
    {
        public string Kind = "";
        public int Tile;
        public Vector2 P;
        public Vector2 Tan;
        public int D;
    }

    /// <summary>_ring_sym: the largest turn symmetry D of a ring and Next: tile -&gt; the tile one 1/D turn on.</summary>
    public sealed class BpSym
    {
        public int D = 1;
        public GdDict<int, int> Next = new GdDict<int, int>();
    }

    /// <summary>A floor variant (_gen): holes (layout indexes), bumps, the crumble order per ring, the pattern per ring
    /// ("bite" / "bites" / "scatter"), and D per ring. (The bumps' parts are engine side.)</summary>
    public sealed class BpVariant
    {
        public List<int> Holes = new List<int>();
        public List<BpBump> Bumps = new List<BpBump>();
        public GdDict<int, List<int>> Order = new GdDict<int, List<int>>();
        public GdDict<int, string> Pattern = new GdDict<int, string>();
        public GdDict<int, int> D = new GdDict<int, int>();
    }

    /// <summary>_variant's result: V (null = fell back to the classic floor), Tries, Fallback, Why (the last rejection).</summary>
    public sealed class BpResult
    {
        public BpVariant? V;
        public int Tries;
        public bool Fallback;
        public string Why = "";
    }
}
