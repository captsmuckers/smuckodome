// scripts/procgen/walk.gd -> port/core/Procgen/Walk.cs, against golden/walk/scenes.json and from_rects.json
// (tools/port_export/walk.gd). Grids, cells, distances and sight are exact.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Procgen
{
    public class WalkTests
    {
        static float F(JsonElement e, int i) => (float)e.Double(i);

        static string GridText(Walk wk)
        {
            var sb = new StringBuilder();
            for (int cz = 0; cz < wk.H; cz++)
            {
                if (cz > 0)
                    sb.Append('/');
                for (int cx = 0; cx < wk.W; cx++)
                    sb.Append((char)('0' + wk.Grid[cz * wk.W + cx]));
            }
            return sb.ToString();
        }

        static List<double> V2(Vector2 v) => new List<double> { v.X, v.Y };

        static void Apply(Walk wk, JsonElement op)
        {
            switch (op.Str(0))
            {
                case "border": wk.BlockBorder(); break;
                case "rect": wk.BlockRect(new Rect2(F(op, 1), F(op, 2), F(op, 3), F(op, 4)), op[5].GetBoolean()); break;
                case "box":
                    wk.BlockBox(new Vector2(F(op, 1), F(op, 2)), new Vector2(F(op, 3), F(op, 4)), op.Double(5), op[6].GetBoolean());
                    break;
                case "box3":   // GDScript passed Vector3(x, 1.5, z): only x, z count
                    wk.BlockBox(new Vector3(F(op, 1), 1.5f, F(op, 2)).Xz(), new Vector2(F(op, 3), F(op, 4)), op.Double(5), op[6].GetBoolean());
                    break;
                case "circle": wk.BlockCircle(new Vector2(F(op, 1), F(op, 2)), op.Double(3), op[4].GetBoolean()); break;
                case "clear": wk.ClearRect(new Rect2(F(op, 1), F(op, 2), F(op, 3), F(op, 4)), op.Int(5)); break;
                default: throw new ArgumentException("unknown op " + op.Str(0));
            }
        }

        [Test]
        public void Scenes() => Golden.Run("walk", "scenes", item =>
        {
            var b = item.In.Get("bounds");
            var wk = new Walk(new Rect2(F(b, 0), F(b, 1), F(b, 2), F(b, 3)), item.In.Double("cell"), item.In.Double("radius"));
            foreach (var op in item.In.List("ops"))
                Apply(wk, op);
            var pts = item.In.List("points").Select(p => new Vector2(F(p, 0), F(p, 1))).ToList();
            var cells = pts.Select(v => new
            {
                cell_at = wk.CellAt(v),
                cell_at3 = wk.CellAt(new Vector3(v.X, 7f, v.Y).Xz()),
                is_free = wk.IsFree(v),
                near = wk.FreeCellNear(v),
                near2 = wk.FreeCellNear(v, 2.0),
                near0 = wk.FreeCellNear(v, 0.0),
            }).ToList();
            var idx = item.Out.List("pair_idx");
            var pairs = idx.Select(ab =>
            {
                Vector2 va = pts[ab.Int(0)], vb = pts[ab.Int(1)];
                return new
                {
                    dist = wk.Dist(va, vb),
                    connected = wk.Connected(va, vb),
                    path = wk.Path(va, vb).Select(V2).ToList(),
                    sees = wk.Sees(va, vb),
                    sees3 = wk.Sees(new Vector3(va.X, 0, va.Y).Xz(), new Vector3(vb.X, 0, vb.Y).Xz()),
                };
            }).ToList();
            var visible = item.In.List("vis").Select(v =>
            {
                var from = v.Get("from");
                var dir = v.Get("dir");
                return wk.VisibleCells(new Vector2(F(from, 0), F(from, 1)), new Vector2(F(dir, 0), F(dir, 1)), v.Double("fov"), v.Double("max"));
            }).ToList();
            int n = wk.W * wk.H;
            var marks = new Dictionary<int, string> { [0] = "A" };
            marks[n - 1] = "B";
            return new
            {
                w = wk.W,
                h = wk.H,
                grid = GridText(wk),
                free_count = wk.FreeCount(),
                cells,
                pairs,
                pair_idx = idx.Select(ab => new[] { ab.Int(0), ab.Int(1) }).ToList(),
                unreachable = wk.Unreachable(pts),
                all_connected = wk.AllConnected(pts),
                reach_count = wk.ReachCount(pts[0]),
                distances = wk.Distances(pts[0]),
                visible,
                centers = item.In.IntList("ks").Select(k => V2(wk.CellCenter(k))).ToList(),
                centers_of = wk.Centers(wk.VisibleCells(pts[0], new Vector2(0, -1), 360.0, 3.0)).Select(V2).ToList(),
                ascii = wk.Ascii(marks),
            };
        }, Tol.Exact);

        [Test]
        public void FromRects() => Golden.Run("walk", "from_rects", item =>
        {
            var objs = new List<object>();
            foreach (var s in item.In.List("items"))
            {
                switch (s.Str("kind"))
                {
                    case "rect2":
                    {
                        var r = s.Get("r");
                        objs.Add(new Rect2(F(r, 0), F(r, 1), F(r, 2), F(r, 3)));
                        break;
                    }
                    case "rect":
                    {
                        var r = s.Get("r");
                        objs.Add(new WalkBox { Rect = new Rect2(F(r, 0), F(r, 1), F(r, 2), F(r, 3)), Sight = s.Bool("sight") });
                        break;
                    }
                    case "box":
                    {
                        var c = s.Get("c");
                        var sz = s.Get("s");
                        objs.Add(new WalkBox { C = new Vector2(F(c, 0), F(c, 1)), S = new Vector2(F(sz, 0), F(sz, 1)), Yaw = s.Double("yaw"), Sight = s.Bool("sight") });
                        break;
                    }
                    case "box_default":   // no "yaw" / "sight" keys in GDScript: 0.0 and true
                    {
                        var c = s.Get("c");
                        var sz = s.Get("s");
                        objs.Add(new WalkBox { C = new Vector2(F(c, 0), F(c, 1)), S = new Vector2(F(sz, 0), F(sz, 1)) });
                        break;
                    }
                }
            }
            var wk = Walk.FromRects(new Rect2(-10, -8, 20, 16), objs, item.In.Double("radius"), item.In.Double("cell"), item.In.Bool("border"));
            return new { w = wk.W, h = wk.H, grid = GridText(wk) };
        }, Tol.Exact);
    }
}
