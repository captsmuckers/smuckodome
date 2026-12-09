using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.PropHunt
{
    /// <summary>One piece of scenery: games/prop_hunt/procgen.gd row <c>[k, x, z, yaw, base_y]</c> (procgen.gd:153, 417).
    /// Yaw in degrees. base_y &gt; 0 = it stands on a counter / cabinet ("top").</summary>
    public sealed class PieceRow
    {
        public int K;
        public double X, Z, Yaw, BaseY;

        public PieceRow(int k, double x, double z, double yaw, double baseY)
        {
            K = k; X = x; Z = z; Yaw = yaw; BaseY = baseY;
        }

        /// <summary>GDScript compares row Arrays by value (procgen.gd:806 <c>a != b</c>): all five fields.</summary>
        public bool SameAs(PieceRow o) => K == o.K && X == o.X && Z == o.Z && Yaw == o.Yaw && BaseY == o.BaseY;
    }

    /// <summary>A cluster of LAYOUT rows (procgen.gd:155, built by _make_clusters :193-252):
    /// m = classic row indices, mode "top" | "table" | "wall" | "free", line = LINES index (-1), group = GROUPS index (-1).</summary>
    public sealed class PieceCluster
    {
        public List<int> M = new List<int>();
        public string Mode = "free";
        public int Line = -1;
        public int Group = -1;
    }

    /// <summary>A fixture box <c>[centre x, z, size x, z]</c> (procgen.gd:101-108 FIXTURES, :370-381 plan_fixtures).</summary>
    public sealed record FixtureBox(double X, double Z, double SizeX, double SizeZ);

    /// <summary>A wall line <c>[axis, at, lo, hi]</c> (procgen.gd:117-122 LINES): axis 0 = along x at z = at, 1 = along z at x = at.</summary>
    public sealed record LineDef(int Axis, double At, double Lo, double Hi);

    /// <summary>A furniture group (procgen.gd:126-135 GROUPS): FIXTURES indices, classic pivot, options <c>[x, z, turn deg]</c>.</summary>
    public sealed record FurnitureGroup(string Id, int[] Fix, Vector2 Pivot, double[][] Opts);

    /// <summary>group_xf result <c>[pivot, to, turn degrees]</c> (procgen.gd:357-360).</summary>
    public sealed class GroupTransform
    {
        public Vector2 Pivot;
        public Vector2 To;
        public double Turn;
    }

    /// <summary>One solid part of an inner wall <c>[x, z0, z1]</c> (procgen.gd:385-391 inner_walls).</summary>
    public sealed record InnerWallSpan(double X, double Z0, double Z1);

    /// <summary>One footprint box of a group <c>[centre, half, yaw rad, room]</c> (procgen.gd:296-311 group_foot).</summary>
    public sealed class Foot
    {
        public Vector2 C;
        public Vector2 Half;
        public double Yaw;
        public string Room = "";
    }

    /// <summary>generate() result (procgen.gd:417-418): rows, plan, attempt, fallback, fails {why: n} (insertion order),
    /// swaps, slides, moves, drops.</summary>
    public sealed class GenerateResult
    {
        public List<PieceRow> Rows = new List<PieceRow>();
        public List<int> Plan = new List<int>();
        public int Attempt;
        public bool Fallback;
        public GdDict<string, int> Fails = new GdDict<string, int>();
        public int Swaps, Slides, Moves, Drops;
    }
}
