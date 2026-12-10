// The Floor Is Lava builders' records (card P4-FIL-01): what games/floor_is_lava/game.gd's builders leave behind,
// as plain data. The engine side (Modes/FloorIsLava/LavaBuilder.cs, PC FIL-15) plays the ops into colliders and
// primitive meshes; Core keeps the records (fixtures, climbs, routes, decoys, lids) and the two hashes.
// Golden: port/golden/lava_build (tools/port_export/lava_build.gd).
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.FloorIsLava
{
    /// <summary>One engine call of a builder, in order. Kind and the fields it uses (exporter op arrays):
    /// "box" (Par, Size, Pos, Col, Rot, Collide): Build.box;  "collider" (Par, Size, Pos, Yaw): Build.collider;
    /// "cyl" (Par, R, H, Pos, Col, Rot, Collide): Build.cyl;  "model" (Par, Name, Pos, Fit, Yaw, Stretch): Build.model;
    /// "climb" (Pos = c, Size, N, Top): game.gd _climb_vol (a StaticBody3D on CLIMB_LAYER, metas climb_n / climb_top);
    /// "lid" (K, Pos = c, W, D): _lids (a toggled 0.12 m collider at c - 0.06 y, the lid on a hinge at c + (0, -0.02, -d/2),
    /// the daylight spill); "room" (K, Gen): _room (walls, lamps: PC FIL-15); "dress" (Th, K, Recs = recs.size()): _dress
    /// (looks: PC FIL-18); "decor" (K, Th, Recs): decor.gd on a generated floor (PC FIL-18).
    /// Par: "root" (the mode node), "f&lt;k&gt;" (floor k's node), "lid" (a lid's hinge: Pos is local to it).</summary>
    public sealed class LavaOp
    {
        public string Kind = "";
        public string Par = "";
        public Vector3 Size, Pos, Rot, Fit, N;
        public Rgba Col;
        public bool Collide, Stretch, Gen;
        public double R, H, Yaw, Top, W, D;
        public string Name = "";
        public int K, Th, Recs;

        public static LavaOp Box(string par, Vector3 size, Vector3 pos, Rgba col, Vector3 rot, bool collide) =>
            new LavaOp { Kind = "box", Par = par, Size = size, Pos = pos, Col = col, Rot = rot, Collide = collide };

        public static LavaOp Collider(string par, Vector3 size, Vector3 pos, double yaw) =>
            new LavaOp { Kind = "collider", Par = par, Size = size, Pos = pos, Yaw = yaw };

        public static LavaOp Cyl(string par, double r, double h, Vector3 pos, Rgba col, Vector3 rot, bool collide) =>
            new LavaOp { Kind = "cyl", Par = par, R = r, H = h, Pos = pos, Col = col, Rot = rot, Collide = collide };

        public static LavaOp Model(string par, string name, Vector3 pos, Vector3 fit, double yaw, bool stretch) =>
            new LavaOp { Kind = "model", Par = par, Name = name, Pos = pos, Fit = fit, Yaw = yaw, Stretch = stretch };

        public static LavaOp Climb(Vector3 c, Vector3 size, Vector3 n, double top) =>
            new LavaOp { Kind = "climb", Pos = c, Size = size, N = n, Top = top };

        public static LavaOp Lid(int k, Vector3 c, double w, double d) => new LavaOp { Kind = "lid", K = k, Pos = c, W = w, D = d };

        public static LavaOp Room(int k, bool gen) => new LavaOp { Kind = "room", K = k, Gen = gen };

        public static LavaOp Dress(int th, int k, int recs) => new LavaOp { Kind = "dress", Th = th, K = k, Recs = recs };

        public static LavaOp Decor(int k, int th, int recs) => new LavaOp { Kind = "decor", K = k, Th = th, Recs = recs };
    }

    /// <summary>game.gd fixtures: a static perch {"p": top centre (world), "s": size, "k": floor}.</summary>
    public sealed class LavaFixture
    {
        public Vector3 P, S;
        public int K;
    }

    /// <summary>game.gd climbs: every climb volume {"box": AABB (world), "k": floor}.</summary>
    public sealed class LavaClimb
    {
        public Aabb Box;
        public int K;
    }

    /// <summary>game.gd lids[k][i]: a hatch lid {"cs", "piv", "c", "spill"}; Core keeps its centre c and the
    /// collider's size (w, 0.12, d). The engine side owns the nodes.</summary>
    public sealed class LavaLid
    {
        public Vector3 C;
        public Vector3 Size;
    }
}
