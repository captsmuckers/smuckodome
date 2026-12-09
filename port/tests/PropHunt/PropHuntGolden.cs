// Shared helpers for the prop_hunt procgen tests (not a test class): build the generator from golden
// prop_hunt/house.json and convert C# results to the golden JSON shapes. Part of the spec: do not edit in a port task.
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.PropHunt;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.PropHunt
{
    public static class PropHuntGolden
    {
        /// <summary>A fresh generator from game.gd's LAYOUT, KINDS sizes and walk_points() (golden house.json "in").</summary>
        public static PropHuntProcgen Make()
        {
            var hin = Golden.Items("prop_hunt", "house")[0].In;
            var layout = hin.List("layout").Select(r => (IReadOnlyList<double>)r.DoubleList()).ToList();
            var sizes = hin.List("kind_sizes").Select(V3In).ToList();
            var pts = hin.List("points").Select(V3In).ToList();
            return new PropHuntProcgen(layout, sizes, pts);
        }

        public static Vector3 V3In(JsonElement e) => new Vector3((float)e[0].GetDouble(), (float)e[1].GetDouble(), (float)e[2].GetDouble());
        public static Vector2 V2In(JsonElement e) => new Vector2((float)e[0].GetDouble(), (float)e[1].GetDouble());

        public static List<PieceRow> RowsIn(JsonElement e) => e.EnumerateArray().Select(r =>
            new PieceRow(r[0].GetInt32(), r[1].GetDouble(), r[2].GetDouble(), r[3].GetDouble(), r[4].GetDouble())).ToList();

        public static List<object?> Row(PieceRow r) => new List<object?> { (long)r.K, r.X, r.Z, r.Yaw, r.BaseY };
        public static List<object?> Rows(IEnumerable<PieceRow> rows) => rows.Select(r => (object?)Row(r)).ToList();
        public static double[] V2(Vector2 v) => new double[] { v.X, v.Y };
        public static double[] V3(Vector3 v) => new double[] { v.X, v.Y, v.Z };
        public static double[] Rect(Rect2 r) => new double[] { r.Position.X, r.Position.Y, r.Size.X, r.Size.Y };
        public static double[] Fix(FixtureBox f) => new[] { f.X, f.Z, f.SizeX, f.SizeZ };

        public static object Feet(IEnumerable<Foot> fp) => fp.Select(a => new { c = V2(a.C), half = V2(a.Half), yaw = a.Yaw, room = a.Room }).ToList();

        /// <summary>The plan-dependent state (fixtures, walls, keep_strict, points) as the export writes it.</summary>
        public static object State(PropHuntProcgen pg) => new
        {
            fixtures = pg.CurFixtures.Select(Fix).ToList(),
            walls = pg.CurWalls.Select(Rect).ToList(),
            keep_strict = pg.KeepStrict.Select(Rect).ToList(),
            points = pg.Points.Select(V3).ToList(),
        };
    }
}
