// games/floor_is_lava/game.gd, the builders as op lists (cards P4-FIL-04..07; exporter + stubs: P4-FIL-01).
//   LavaBuild.cs          state, constants, the engine-call recorders (done), the primitives _blk .. _x_holds   (FIL-04)
//   LavaBuild.Classic.cs  _classic, _f_garage .. _f_attic                                                     (FIL-05)
//   LavaBuild.Shell.cs    _hits_hatch, _slab, _lids, _f_roof                                                   (FIL-06)
//   LavaBuild.Commit.cs   _build_layout (data + hashes), _commit, _busy_on_back_wall, _free_spans, surge_for   (FIL-07)
// The GDScript calls Build.box / Build.collider / Build.cyl / Build.model and makes StaticBody3D nodes; here every
// such call appends a LavaOp (Ops) through the recorders below, in the same order with the same arguments, and the
// records (Fixtures, Climbs, Routes, Decoys, Lids) are kept as game.gd keeps them. `Net.dedicated` is Dedicated.
// _room and _dress (looks only: PC FIL-15 / FIL-18) are one op each; decor.gd on a generated floor is one "decor" op.
// Golden: port/golden/lava_build; tests port/tests/FloorIsLava/LavaBuild*Tests.cs.
using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.FloorIsLava
{
    /// <summary>The Floor Is Lava tower's builders (game.gd 334-343, 459-1392).</summary>
    public sealed partial class LavaBuild
    {
        // ------------------------------------------------------------------ constants (game.gd 95-125, 221; mode.gd 6-13)

        /// <summary>game.gd:95 floor to floor.</summary>
        public const double FH = 9.0;
        /// <summary>game.gd:96</summary>
        public const double Slab = 0.3;
        /// <summary>game.gd:97 ceiling height.</summary>
        public const double Clear = 8.7;
        /// <summary>game.gd:98 the highest perch you still fit on under the ceiling (a hatch rim is 2.1 over it).</summary>
        public const double Topp = Clear - 1.8;
        /// <summary>game.gd:99 floors 0..6 are inside; floor 7 is the roof.</summary>
        public const int NF = 7;
        /// <summary>game.gd:100 half size inside the walls (25 x 15 m).</summary>
        public const double HX = 12.5;
        /// <summary>game.gd:101</summary>
        public const double HZ = 7.5;
        /// <summary>game.gd:102</summary>
        public const double WallT = 0.3;
        /// <summary>game.gd:103</summary>
        public const double RoofY = 63.0;
        /// <summary>game.gd:104</summary>
        public const double TankTop = 68.4;
        /// <summary>game.gd:106-107</summary>
        public static readonly Rgba[] FloorCols = { new Rgba(0.58f, 0.58f, 0.6f), new Rgba(0.9f, 0.87f, 0.8f), new Rgba(0.45f, 0.6f, 0.9f),
            new Rgba(0.55f, 0.8f, 0.95f), new Rgba(0.6f, 0.42f, 0.26f), new Rgba(0.38f, 0.25f, 0.15f), new Rgba(0.55f, 0.4f, 0.25f),
            new Rgba(0.3f, 0.3f, 0.32f) };
        /// <summary>game.gd:108-109</summary>
        public static readonly Rgba[] WallCols = { new Rgba(0.36f, 0.37f, 0.4f), new Rgba(0.96f, 0.9f, 0.7f), new Rgba(0.98f, 0.78f, 0.82f),
            new Rgba(0.7f, 0.9f, 0.88f), new Rgba(0.55f, 0.3f, 0.38f), new Rgba(0.25f, 0.42f, 0.4f), new Rgba(0.66f, 0.52f, 0.36f),
            new Rgba(0.7f, 0.7f, 0.7f) };
        /// <summary>game.gd:112</summary>
        public static readonly Rgba Siding = new Rgba(0.86f, 0.83f, 0.75f);
        /// <summary>game.gd:221 toy block colours (_tower).</summary>
        public static readonly Rgba[] Toy = { new Rgba(0.95f, 0.35f, 0.3f), new Rgba(0.3f, 0.7f, 0.95f), new Rgba(0.98f, 0.85f, 0.25f),
            new Rgba(0.4f, 0.85f, 0.4f), new Rgba(0.75f, 0.45f, 0.9f) };
        /// <summary>mode.gd:6</summary>
        public static readonly Rgba Grass = new Rgba(0.36f, 0.62f, 0.28f);
        /// <summary>mode.gd:7</summary>
        public static readonly Rgba Asphalt = new Rgba(0.22f, 0.22f, 0.24f);
        /// <summary>mode.gd:8</summary>
        public static readonly Rgba Wall = new Rgba(0.93f, 0.88f, 0.78f);
        /// <summary>mode.gd:10</summary>
        public static readonly Rgba Wood = new Rgba(0.55f, 0.38f, 0.22f);
        /// <summary>mode.gd:11</summary>
        public static readonly Rgba DarkWood = new Rgba(0.32f, 0.2f, 0.12f);
        /// <summary>mode.gd:12</summary>
        public static readonly Rgba White = new Rgba(0.95f, 0.95f, 0.95f);
        /// <summary>mode.gd:13</summary>
        public static readonly Rgba Black = new Rgba(0.08f, 0.08f, 0.08f);
        /// <summary>The default ladder colour (game.gd _ladder / _x_ladder: Color(0.78, 0.6, 0.35)).</summary>
        public static readonly Rgba LadderCol = new Rgba(0.78f, 0.6f, 0.35f);
        /// <summary>The default top of a ladder / rope / holds (game.gd: y1 := FH + 0.3).</summary>
        public const double Y1Default = FH + 0.3;

        // ------------------------------------------------------------------ state (game.gd 225-241)

        /// <summary>Net.dedicated: no looks at all (no meshes, no lamps, no decor).</summary>
        public readonly bool Dedicated;
        /// <summary>--fil-old-look (dev): the generated floors as coloured boxes instead of decor.gd. Always false in play.</summary>
        public bool OldLook;
        /// <summary>game.gd:225 static perches.</summary>
        public readonly List<LavaFixture> Fixtures = new List<LavaFixture>();
        /// <summary>game.gd:226 per floor (0..NF): routes, each a list of waypoints.</summary>
        public readonly List<List<List<Waypoint>>> Routes = new List<List<List<Waypoint>>>();
        /// <summary>game.gd:227 per floor (0..NF).</summary>
        public readonly List<List<LavaDecoy>> Decoys = new List<List<LavaDecoy>>();
        /// <summary>game.gd:228 every climb volume.</summary>
        public readonly List<LavaClimb> Climbs = new List<LavaClimb>();
        /// <summary>game.gd:229 per floor (0..NF-1).</summary>
        public readonly List<List<LavaLid>> Lids = new List<List<LavaLid>>();
        /// <summary>game.gd:232 _par: where the builders put things: "root" or "f&lt;k&gt;" (floor k's node).</summary>
        public string Par = "root";
        /// <summary>game.gd:235 -1 until known.</summary>
        public long TowerSeed = -1;
        /// <summary>game.gd:236 the theme on each floor; the roof is 7.</summary>
        public List<int> Order = new List<int> { 0, 1, 2, 3, 4, 5, 6, 7 };
        /// <summary>game.gd:237 per floor (0..NF-1): its hatches [x, z, w, d].</summary>
        public List<List<List<double>>> Holes = LavaProcgen.GameHoles();
        /// <summary>game.gd:238 procgen.gd generate(seed); null for the classic tower.</summary>
        public LavaTower? Layout;
        /// <summary>game.gd:239</summary>
        public string LayoutHash = "";
        /// <summary>game.gd:240 per floor: the surge through it (m/s); empty = SURGE0 + SURGE_STEP k; -1.0 = a fallback floor.</summary>
        public List<double> SurgeK = new List<double>();
        /// <summary>game.gd:241</summary>
        public string BuiltHash = "";
        /// <summary>Every engine call, in order.</summary>
        public readonly List<LavaOp> Ops = new List<LavaOp>();

        /// <summary>game.gd build_static 374-386: the records cleared, a route and decoy list per floor, _par = self.</summary>
        public LavaBuild(bool dedicated)
        {
            Dedicated = dedicated;
            for (int k = 0; k < NF + 1; k++)
            {
                Routes.Add(new List<List<Waypoint>>());
                Decoys.Add(new List<LavaDecoy>());
            }
        }

        /// <summary>The node name of floor k (game.gd _fl[k]).</summary>
        public static string FloorPar(int k) => "f" + k.ToString(System.Globalization.CultureInfo.InvariantCulture);

        // ------------------------------------------------------------------ engine-call recorders (done)

        /// <summary>Build.box(parent, size, pos, color, rot_deg := ZERO, collide := true).</summary>
        public void BuildBox(string par, Vector3 size, Vector3 pos, Rgba col, Vector3 rot = default, bool collide = true) =>
            Ops.Add(LavaOp.Box(par, size, pos, col, rot, collide));

        /// <summary>Build.collider(parent, size, pos, yaw_deg := 0.0).</summary>
        public void BuildCollider(string par, Vector3 size, Vector3 pos, double yaw = 0.0) => Ops.Add(LavaOp.Collider(par, size, pos, yaw));

        /// <summary>Build.cyl(parent, radius, height, pos, color, rot_deg := ZERO, collide := true).</summary>
        public void BuildCyl(string par, double r, double h, Vector3 pos, Rgba col, Vector3 rot = default, bool collide = true) =>
            Ops.Add(LavaOp.Cyl(par, r, h, pos, col, rot, collide));

        /// <summary>Build.model(parent, name, pos, fit := ZERO, yaw_deg := 0.0, stretch := false).</summary>
        public void BuildModel(string par, string name, Vector3 pos, Vector3 fit = default, double yaw = 0.0, bool stretch = false) =>
            Ops.Add(LavaOp.Model(par, name, pos, fit, yaw, stretch));

        /// <summary>game.gd _room(k, gen) 735: looks only (PC FIL-15): one op.</summary>
        public void Room(int k, bool gen = false) => Ops.Add(LavaOp.Room(k, gen));

        /// <summary>game.gd _dress(th, k, recs) 631: looks only (PC FIL-18): one op.</summary>
        public void Dress(int th, int k, List<Rec> recs) => Ops.Add(LavaOp.Dress(th, k, recs.Count));

        // ------------------------------------------------------------------ FIL-04: the primitives (game.gd 334-343, 855-1106)

        /// <summary>game.gd:334-335 _B: the floor's base height.</summary>
        public static double B(int k) => throw new NotImplementedException();

        /// <summary>game.gd:338-340 floor_of: the floor a height (feet) is on: 0..NF.</summary>
        public static int FloorOf(double y) => throw new NotImplementedException();

        /// <summary>game.gd:855-863 _blk: a block from y0 to top (local to floor k); a fixture. show = false: the collider only.</summary>
        public void Blk(int k, double x, double z, double w, double d, double top, Rgba col, double y0 = 0.0, bool show = true) =>
            throw new NotImplementedException();

        /// <summary>game.gd:866-874 _plat: a platform on four posts (the posts are looks only).</summary>
        public void Plat(int k, double x, double z, double w, double d, double top, Rgba col, bool show = true) =>
            throw new NotImplementedException();

        /// <summary>game.gd:877-886 _hang: a platform hung from the ceiling on four chains (looks only).</summary>
        public void Hang(int k, double x, double z, double w, double d, double top, Rgba col, bool show = true) =>
            throw new NotImplementedException();

        /// <summary>game.gd:889-892 _wshelf: a shelf on wall "n" / "s" / "w" / "e" at u along it.</summary>
        public void Wshelf(int k, string wall, double u, double w, double d, double top, Rgba col) =>
            throw new NotImplementedException();

        /// <summary>game.gd:895-904 _wshelf_at: the same from its centre c (y 0) and the wall's outward normal n.</summary>
        public void WshelfAt(int k, Vector3 c, Vector3 n, double w, double d, double top, Rgba col, bool show = true) =>
            throw new NotImplementedException();

        /// <summary>game.gd:907-919 _tower: a stack of toy blocks up to top; colours start at i.</summary>
        public void Tower(int k, double x, double z, double s, double top, int i, bool show = true) =>
            throw new NotImplementedException();

        /// <summary>game.gd:922-930 _on_wall: [point (y 0), outward normal] `off` out from a wall at u along it.</summary>
        public static (Vector3 P, Vector3 N) OnWall(string wall, double u, double off) => throw new NotImplementedException();

        /// <summary>game.gd:933-935 _deco: looks only (not on a dedicated server).</summary>
        public void Deco(int k, Vector3 size, Vector3 localC, Rgba col) => throw new NotImplementedException();

        /// <summary>game.gd:939-940 _solid: a solid prop that isn't a perch.</summary>
        public void Solid(int k, Vector3 size, Vector3 localC, Rgba col) => throw new NotImplementedException();

        /// <summary>game.gd:943-956 _climb_vol: a climb volume (a "climb" op) and its climbs record.</summary>
        public void ClimbVol(Vector3 c, Vector3 size, Vector3 n, double top) => throw new NotImplementedException();

        /// <summary>game.gd:960-968 _wall_at: the point on the wall a hole touches and the wall's outward normal.</summary>
        public static (Vector3 P, Vector3 N) WallAt(IReadOnlyList<double> h, string wall) => throw new NotImplementedException();

        /// <summary>game.gd:972-985 _ladder from y0 up to y1 (local). col null = LadderCol, y1 null = Y1Default.</summary>
        public void Ladder(int k, Vector3 at, Vector3 n, double y0, Rgba? col = null, double y1 = Y1Default, bool show = true) =>
            throw new NotImplementedException();

        /// <summary>game.gd:989-1008 _rope (or a pipe) down to y0, climbable from y0 to y1.</summary>
        public void Rope(int k, double x, double z, double y0, double y1 = Y1Default, bool pipe = false) =>
            throw new NotImplementedException();

        /// <summary>game.gd:1012-1031 _holds: a climbing wall (the holds' look draws from a GodotRng seeded k * 31 + ...).</summary>
        public void Holds(int k, Vector3 at, Vector3 n, double w, double y0, Rgba col, double y1 = Y1Default, bool show = true) =>
            throw new NotImplementedException();

        /// <summary>game.gd:1036-1037 _wp: {"p", "a", "n", "c", "t": INF, "b"}.</summary>
        public Waypoint Wp(int k, double x, double y, double z, string a, Vector3 n = default, Vector3 c = default) =>
            throw new NotImplementedException();

        /// <summary>game.gd:1041-1042 _go</summary>
        public Waypoint Go(int k, double x, double y, double z) => throw new NotImplementedException();

        /// <summary>game.gd:1046-1047 _jp</summary>
        public Waypoint Jp(int k, double x, double y, double z) => throw new NotImplementedException();

        /// <summary>game.gd:1052-1056 _clmb (c null = straight up to top).</summary>
        public Waypoint Clmb(int k, double x, double y, double z, Vector3 n, double y0, double top, Vector3? c = null) =>
            throw new NotImplementedException();

        /// <summary>game.gd:1060-1062 _up: through the hatch over you toward (x, z) on the floor above.</summary>
        public Waypoint Up(int k, double x, double z) => throw new NotImplementedException();

        /// <summary>game.gd:1065-1066 _route</summary>
        public void Route(int k, List<Waypoint> wps) => throw new NotImplementedException();

        /// <summary>game.gd:1071-1072 _decoy</summary>
        public void Decoy(int k, string what, Vector3 top, bool soft = false) => throw new NotImplementedException();

        /// <summary>game.gd:1076-1080 _x_ladder: a ladder up the wall hatch hi touches (col null = LadderCol).</summary>
        public Waypoint XLadder(int k, int hi, string wall, double y0, double y, Rgba? col = null) => throw new NotImplementedException();

        /// <summary>game.gd:1084-1087 _x_rope: a rope (or pipe) down the middle of hatch hi.</summary>
        public Waypoint XRope(int k, int hi, double y0, double y, bool pipe = false) => throw new NotImplementedException();

        /// <summary>game.gd:1092-1100 _x_holds: holds on the wall hatch hi touches; the climber starts at `from` (local x, z).</summary>
        public Waypoint XHolds(int k, int hi, string wall, double w, double off, double y0, double y, Vector2 from, Rgba panel) =>
            throw new NotImplementedException();
    }
}
