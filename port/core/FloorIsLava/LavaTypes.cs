// Plain-data shapes for the FLOOR IS LAVA room layouts (games/floor_is_lava/catalogue.gd, rooms.gd).
// GDScript keeps them as Dictionaries; here they are small classes whose nullable fields stand for keys a record may
// not have (GDScript `r.has(key)`).
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.FloorIsLava
{
    /// <summary>catalogue.gd:1-8: one furniture entry {"id", "v", "h", "r", "wall", "n", "pair", "perch", "tint", "stack"}
    /// (also a pile made by rooms.gd stack_item).</summary>
    public sealed class CatItem
    {
        public readonly string Id;
        public readonly string[] V;
        public readonly double[] H;
        public readonly double[] R;
        public readonly int Wall;
        public readonly int N;
        public readonly bool Pair;
        public readonly bool Perch;
        public readonly Rgba? Tint;
        public readonly int Stack;

        public CatItem(string id, string[] v, double[] h, double[] r, int wall, int n, bool pair, bool perch, Rgba? tint, int stack)
        {
            Id = id; V = v; H = h; R = r; Wall = wall; N = n; Pair = pair; Perch = perch; Tint = tint; Stack = stack;
        }
    }

    /// <summary>rooms.gd PLAN / FILL run segment [id, nmin, nmax].</summary>
    public sealed record RunSeg(string Id, int Min, int Max);

    /// <summary>rooms.gd:59-62 a plan group: ["run", segs, extra], ["set", name], ["tall", id], ["tease", look].</summary>
    public sealed class RoomGroup
    {
        public readonly string Kind;
        public readonly string Name;          // set / tall / tease: g[1]
        public readonly RunSeg[] Segs;        // run: g[1]
        public readonly string Extra;         // run: g[2]

        public RoomGroup(string kind, string name)
        {
            Kind = kind; Name = name; Segs = new RunSeg[0]; Extra = "";
        }

        RoomGroup(RunSeg[] segs, string extra)
        {
            Kind = "run"; Name = ""; Segs = segs; Extra = extra;
        }

        public static RoomGroup Run(RunSeg[] segs, string extra) => new RoomGroup(segs, extra);
    }

    /// <summary>rooms.gd:549-556 UPPER entry: [id, "hang"/"wall", models, real width, real depth, real thickness,
    /// real look height, cord, roles].</summary>
    public sealed class UpperDef
    {
        public readonly string Id, Kind, Cord;
        public readonly string[] Models, Roles;
        public readonly double W, D, T, Lh;

        public UpperDef(string id, string kind, string[] models, double w, double d, double t, double lh, string cord, string[] roles)
        {
            Id = id; Kind = kind; Models = models; W = w; D = d; T = t; Lh = lh; Cord = cord; Roles = roles;
        }
    }

    /// <summary>rooms.gd:710-713 STACKS entry: [id, models, real height of one, [width, depth] per metre].</summary>
    public sealed class StackDef
    {
        public readonly string Id;
        public readonly string[] Models;
        public readonly double H;
        public readonly double[] R;

        public StackDef(string id, string[] models, double h, double[] r) { Id = id; Models = models; H = h; R = r; }
    }

    /// <summary>A model drawn inside a record: {"m", "x", "z", "y", "w", "h", "d", "yaw"} (+ "tint", "toy", "fit").</summary>
    public sealed class Part
    {
        public string M = "";
        public double X, Z, Y, W, H, D, Yaw;
        public Rgba? Tint;
        public int? Toy;
        public string? Fit;

        public Part Clone() => (Part)MemberwiseClone();
    }

    /// <summary>A record (rooms.gd emit / prop / emit_upper): "blk" (a collider with its parts), "prop" (dressing) or
    /// "skip". Null fields are keys the record does not have.</summary>
    public sealed class Rec
    {
        public string F = "";
        public string? M;
        public double X, Z;
        public double? Y, W, H, D, Top, Y0, Yaw;
        public Rgba? Col;
        public string? Fur;
        public List<Part>? Parts;
        public int? G;          // "_g": which unit / optional group it goes with
        public bool? Hung;

        /// <summary>duplicate(true).</summary>
        public Rec Clone()
        {
            var r = (Rec)MemberwiseClone();
            if (Parts != null)
            {
                r.Parts = new List<Part>(Parts.Count);
                foreach (var p in Parts)
                    r.Parts.Add(p.Clone());
            }
            return r;
        }
    }

    /// <summary>A footprint of a laid-out group: {"rect", "top"} (+ "g", "prop").</summary>
    public sealed class Piece
    {
        public Rect2 Rect;
        public double Top;
        public int? G;
        public bool? Prop;
    }

    /// <summary>rooms.gd layout(): {"recs", "pieces"} + "len", "units" (runs), "wall" (sets backed on a wall).
    /// Also place()'s {"recs", "pieces"}.</summary>
    public sealed class RoomLayout
    {
        public List<Rec> Recs = new List<Rec>();
        public List<Piece> Pieces = new List<Piece>();
        public double? Len;
        public int? Units;
        public bool? Wall;
    }

    /// <summary>rooms.gd perch_pick / alts / piles: {"it", "h"}.</summary>
    public sealed record PerchPick(CatItem It, double H);

    /// <summary>rooms.gd upper_pick: {"o", "w", "d", "t", "lh", "n", "s"}.</summary>
    public sealed record UpperSel(UpperDef O, double W, double D, double T, double Lh, int N, double S);
}
