// games/floor_is_lava/catalogue.gd + rooms.gd + procgen.gd floor_order/hole_rect -> port/core/FloorIsLava/, against
// golden/lava_procgen (tools/port_export/lava_procgen.gd). Card L1-23a (the room layouts).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.FloorIsLava;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.FloorIsLava
{
    /// <summary>C# shapes -> the exporter's JSON shapes (Vector2 -> [x, z], Rect2 -> [x, y, w, h], Color -> [r, g, b, a]).</summary>
    static class LavaJson
    {
        public static readonly Vector2[] Dirs = { new Vector2(1, 0), new Vector2(0, 1), new Vector2(-1, 0), new Vector2(0, -1) };
        public static readonly Rgba[] Cols = { new Rgba(0.45f, 0.48f, 0.52f), new Rgba(0.78f, 0.16f, 0.14f), new Rgba(0.95f, 0.95f, 0.92f), new Rgba(0.32f, 0.2f, 0.12f) };

        public static float[]? C(Rgba? c) => c.HasValue ? new[] { c.Value.R, c.Value.G, c.Value.B, c.Value.A } : null;
        public static float[] V(Vector2 v) => new[] { v.X, v.Y };
        public static float[] R(Rect2 r) => new[] { r.Position.X, r.Position.Y, r.Size.X, r.Size.Y };

        public static Dictionary<string, object?> Item(CatItem it) => new Dictionary<string, object?>
        {
            ["id"] = it.Id, ["v"] = it.V, ["h"] = it.H, ["r"] = it.R, ["wall"] = it.Wall, ["n"] = it.N, ["pair"] = it.Pair,
            ["perch"] = it.Perch, ["tint"] = C(it.Tint), ["stack"] = it.Stack,
        };

        public static Dictionary<string, object?> Part(Part q)
        {
            var d = new Dictionary<string, object?>
            {
                ["m"] = q.M, ["x"] = q.X, ["z"] = q.Z, ["y"] = q.Y, ["w"] = q.W, ["h"] = q.H, ["d"] = q.D, ["yaw"] = q.Yaw,
            };
            if (q.Tint.HasValue) d["tint"] = C(q.Tint);
            if (q.Toy.HasValue) d["toy"] = q.Toy.Value;
            if (q.Fit != null) d["fit"] = q.Fit;
            return d;
        }

        public static Dictionary<string, object?> Rec(Rec r)
        {
            var d = new Dictionary<string, object?> { ["f"] = r.F, ["x"] = r.X, ["z"] = r.Z };
            if (r.M != null) d["m"] = r.M;
            if (r.Y.HasValue) d["y"] = r.Y.Value;
            if (r.W.HasValue) d["w"] = r.W.Value;
            if (r.H.HasValue) d["h"] = r.H.Value;
            if (r.D.HasValue) d["d"] = r.D.Value;
            if (r.Top.HasValue) d["top"] = r.Top.Value;
            if (r.Y0.HasValue) d["y0"] = r.Y0.Value;
            if (r.Yaw.HasValue) d["yaw"] = r.Yaw.Value;
            if (r.Col.HasValue) d["col"] = C(r.Col);
            if (r.Fur != null) d["fur"] = r.Fur;
            if (r.Parts != null) d["parts"] = r.Parts.Select(Part).ToList();
            if (r.G.HasValue) d["_g"] = r.G.Value;
            if (r.Hung.HasValue) d["hung"] = r.Hung.Value;
            if (r.Way.HasValue) d["way"] = r.Way.Value;
            if (r.Y1.HasValue) d["y1"] = r.Y1.Value;
            if (r.Pipe.HasValue) d["pipe"] = r.Pipe.Value;
            return d;
        }

        public static Dictionary<string, object?> Piece(Piece p)
        {
            var d = new Dictionary<string, object?> { ["rect"] = R(p.Rect), ["top"] = p.Top };
            if (p.G.HasValue) d["g"] = p.G.Value;
            if (p.Prop.HasValue) d["prop"] = p.Prop.Value;
            return d;
        }

        public static Dictionary<string, object?> Lay(RoomLayout? l)
        {
            var d = new Dictionary<string, object?>();
            if (l == null)
                return d;
            d["recs"] = l.Recs.Select(Rec).ToList();
            d["pieces"] = l.Pieces.Select(Piece).ToList();
            if (l.Len.HasValue) d["len"] = l.Len.Value;
            if (l.Units.HasValue) d["units"] = l.Units.Value;
            if (l.Wall.HasValue) d["wall"] = l.Wall.Value;
            return d;
        }

        public static Dictionary<string, object?> Sel(UpperSel? s)
        {
            if (s == null)
                return new Dictionary<string, object?>();
            return new Dictionary<string, object?> { ["id"] = s.O.Id, ["w"] = s.W, ["d"] = s.D, ["t"] = s.T, ["lh"] = s.Lh, ["n"] = s.N, ["s"] = s.S };
        }

        public static Dictionary<string, object?> Pick(PerchPick p) => new Dictionary<string, object?> { ["it"] = Item(p.It), ["h"] = p.H };

        public static List<object[]> Pairs<T>(GdDict<string, T> d) => d.Select(kv => new object[] { kv.Key, kv.Value! }).ToList();

        public static Vector2 C2(JsonElement op, int i) => new Vector2((float)op[i].GetDouble(), (float)op[i + 1].GetDouble());
    }

    /// <summary>Card L1-23a: catalogue tables, rooms.gd (layout / place / perches / things hung up / piles), floor_order.</summary>
    public class LavaRoomsTests
    {
        [Test]
        public void Catalogue() => Golden.Run("lava_procgen", "catalogue", item =>
        {
            int th = item.In.Int("th");
            if (th < 0)
            {
                return new
                {
                    dress = LavaCatalogue.Dress.Select(kv => new object[] { kv.Key, kv.Value }).ToList(),
                    hero = LavaJson.Pairs(LavaCatalogue.Hero),
                    stack_n = LavaJson.Pairs(LavaCatalogue.StackN),
                };
            }
            var rm = new LavaRooms(th, new Seeded(1, new object[0]));
            return new
            {
                cat = LavaCatalogue.Cat[th].Select(LavaJson.Item).ToList(),
                hr = LavaCatalogue.Cat[th].Select(LavaRooms.Hr).ToList(),
                fmax = rm.FMax(),
                scale = LavaRooms.RoomScale(th),
                plan = LavaCatalogue.Plan[th].Select(g => g.Kind == "run"
                    ? new object[] { g.Kind, g.Segs.Select(s => new object[] { s.Id, s.Min, s.Max }).ToList(), g.Extra }
                    : new object[] { g.Kind, g.Name }).ToList(),
                fill = LavaCatalogue.Fill[th].Select(g => new object[] { g.Segs.Select(s => new object[] { s.Id, s.Min, s.Max }).ToList(), g.Extra }).ToList(),
                upper = LavaCatalogue.Upper[th].Select(o => new object[] { o.Id, o.Kind, o.Models, o.W, o.D, o.T, o.Lh, o.Cord, o.Roles }).ToList(),
                stacks = LavaCatalogue.Stacks[th].Select(s => new object[] { s.Id, s.Models, s.H, s.R }).ToList(),
            };
        }, Tol.Exact);

        [Test]
        public void Geometry() => Golden.Run("lava_procgen", "geometry", item =>
        {
            int th = item.In.Int("th");
            var it = LavaCatalogue.Cat[th][item.In.Int("i")];
            double h = item.In.Double("h");
            var cj = item.In.Get("c");
            var c = new Vector2((float)cj[0].GetDouble(), (float)cj[1].GetDouble());
            var f = LavaJson.Dirs[item.In.Int("di")];
            var fp = LavaRooms.Foot(it, h, item.In.Int("n"), item.In.Bool("pair"));
            var st = LavaCatalogue.Stacks[th][item.In.Int("si")];
            var pile = new LavaRooms(th, new Seeded(1, new object[0])).StackItem(st, item.In.Double("top"));
            return new
            {
                foot = LavaJson.V(fp),
                rect = LavaJson.R(LavaRooms.RectOf(c, f, fp)),
                yaw = LavaRooms.YawOf(f),
                stack = pile == null ? new Dictionary<string, object?>() : LavaJson.Item(pile),
            };
        }, Tol.Exact);

        [Test]
        public void Plan() => Golden.Run("lava_procgen", "plan", item =>
        {
            int th = item.In.Int("th");
            var rm = new LavaRooms(th, new Seeded(item.In.Long("s"), new object[] { "fil", "rooms", th }));
            var outs = new List<object>();
            int q = 0;
            foreach (var op in item.In.List("ops"))
            {
                int gi = op[1].GetInt32();
                var grp = op[0].GetString() == "plan" ? LavaCatalogue.Plan[th][gi] : LavaCatalogue.Fill[th][gi];
                var c = LavaJson.C2(op, 2);
                var f = LavaJson.Dirs[op[4].GetInt32()];
                var col = LavaJson.Cols[op[5].GetInt32()];
                if (grp.Kind == "tease")
                {
                    var sel = rm.UpperPick("any", false);
                    var ur = sel != null ? rm.EmitUpper(sel, c, 6.0, f, col) : new List<Rec>();
                    outs.Add(new { sel = LavaJson.Sel(sel), recs = ur.Select(LavaJson.Rec).ToList() });
                    q++;
                    continue;
                }
                var lay = rm.Layout(grp, col);
                var o = new Dictionary<string, object?> { ["lay"] = LavaJson.Lay(lay) };
                if (lay != null && q % 4 == 0)
                    o["placed"] = LavaJson.Lay(LavaRooms.Place(lay, c, f));
                outs.Add(o);
                q++;
            }
            return new { ops = outs, uses = LavaJson.Pairs(rm.Uses), idn = LavaJson.Pairs(rm.Idn), state = rm.Rng.Rng.State };
        }, Tol.Exact);

        [Test]
        public void Ways() => Golden.Run("lava_procgen", "ways", item =>
        {
            int th = item.In.Int("th");
            var rm = new LavaRooms(th, new Seeded(item.In.Long("s"), new object[] { "fil", "ways", th }));
            var outs = new List<object>();
            foreach (var op in item.In.List("ops"))
            {
                switch (op[0].GetString())
                {
                    case "perch":
                    {
                        var pk = rm.PerchPickAt(op[1].GetDouble(), op[2].GetDouble(), op[3].GetDouble());
                        if (pk == null)
                        {
                            outs.Add(new { pick = new Dictionary<string, object?>() });
                            break;
                        }
                        int n = rm.PerchN(pk.It, pk.H);
                        var rec = rm.Emit(pk.It, pk.H, n, op[8].GetBoolean(), LavaJson.C2(op, 4), LavaJson.Dirs[op[6].GetInt32()], LavaJson.Cols[op[7].GetInt32()]);
                        outs.Add(new { pick = LavaJson.Pick(pk), n, rec = LavaJson.Rec(rec) });
                        break;
                    }
                    case "alts":
                        outs.Add(new { alts = rm.Alts(op[1].GetDouble(), op[2].GetString()!, op[3].GetBoolean()).Select(LavaJson.Pick).ToList() });
                        break;
                    case "upper":
                    {
                        var sel = rm.UpperPick(op[1].GetString()!, op[2].GetBoolean());
                        var ur = sel != null ? rm.EmitUpper(sel, LavaJson.C2(op, 4), op[3].GetDouble(), LavaJson.Dirs[op[6].GetInt32()], LavaJson.Cols[op[7].GetInt32()]) : new List<Rec>();
                        outs.Add(new { sel = LavaJson.Sel(sel), recs = ur.Select(LavaJson.Rec).ToList() });
                        break;
                    }
                    case "piles":
                        outs.Add(new { piles = rm.Piles(op[1].GetDouble(), op[2].GetDouble()).Select(LavaJson.Pick).ToList() });
                        break;
                }
            }
            return new { ops = outs, uses = LavaJson.Pairs(rm.Uses), idn = LavaJson.Pairs(rm.Idn), state = rm.Rng.Rng.State };
        }, Tol.Exact);

        [Test]
        public void Order() => Golden.Run("lava_procgen", "order", item =>
        {
            if (item.In.Has("h"))
                return LavaJson.R(LavaProcgen.HoleRect(item.In.DoubleList("h")));
            return LavaProcgen.FloorOrder(item.In.Long("s"));
        }, Tol.Exact);
    }
}
