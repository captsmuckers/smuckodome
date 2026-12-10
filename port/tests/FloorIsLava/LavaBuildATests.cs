// Card P4-FIL-04: games/floor_is_lava/game.gd primitives (_B, floor_of, _blk .. _x_holds) -> port/core/FloorIsLava/
// LavaBuild.cs, against golden/lava_build/prims.json (tools/port_export/lava_build.gd, card P4-FIL-01).
// LavaBuildJson turns the builder's records and ops into the exporter's JSON shapes (shared by the LavaBuild*Tests).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.FloorIsLava;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.FloorIsLava
{
    static class LavaBuildJson
    {
        public static float[] V3(Vector3 v) => new[] { v.X, v.Y, v.Z };
        public static float[] C(Rgba c) => new[] { c.R, c.G, c.B, c.A };
        public static object D(double x) => double.IsPositiveInfinity(x) ? "INF" : (object)x;

        public static Vector3 ReadV3(JsonElement e) => new Vector3((float)e[0].GetDouble(), (float)e[1].GetDouble(), (float)e[2].GetDouble());
        public static Vector2 ReadV2(JsonElement e) => new Vector2((float)e[0].GetDouble(), (float)e[1].GetDouble());
        public static Rgba ReadC(JsonElement e) => new Rgba((float)e[0].GetDouble(), (float)e[1].GetDouble(), (float)e[2].GetDouble(), (float)e[3].GetDouble());
        public static Rect2 ReadR(JsonElement e) => new Rect2((float)e[0].GetDouble(), (float)e[1].GetDouble(), (float)e[2].GetDouble(), (float)e[3].GetDouble());

        public static object?[] Op(LavaOp o)
        {
            switch (o.Kind)
            {
                case "box": return new object?[] { "box", o.Par, V3(o.Size), V3(o.Pos), C(o.Col), V3(o.Rot), o.Collide };
                case "collider": return new object?[] { "collider", o.Par, V3(o.Size), V3(o.Pos), o.Yaw };
                case "cyl": return new object?[] { "cyl", o.Par, o.R, o.H, V3(o.Pos), C(o.Col), V3(o.Rot), o.Collide };
                case "model": return new object?[] { "model", o.Par, o.Name, V3(o.Pos), V3(o.Fit), o.Yaw, o.Stretch };
                case "climb": return new object?[] { "climb", V3(o.Pos), V3(o.Size), V3(o.N), o.Top };
                case "lid": return new object?[] { "lid", o.K, V3(o.Pos), o.W, o.D };
                case "room": return new object?[] { "room", o.K, o.Gen };
                case "dress": return new object?[] { "dress", o.Th, o.K, o.Recs };
                case "decor": return new object?[] { "decor", o.K, o.Th, o.Recs };
            }
            return new object?[] { "?" + o.Kind };
        }

        public static Dictionary<string, object?> Wp(Waypoint w)
        {
            var d = new Dictionary<string, object?> { ["p"] = V3(w.P), ["a"] = w.A };
            if (w.N.HasValue) d["n"] = V3(w.N.Value);
            if (w.C.HasValue) d["c"] = V3(w.C.Value);
            if (w.T.HasValue) d["t"] = D(w.T.Value);
            if (w.B.HasValue) d["b"] = D(w.B.Value);
            if (w.Hs.HasValue) d["hs"] = new[] { w.Hs.Value.X, w.Hs.Value.Y };
            if (w.Jd.HasValue) d["jd"] = w.Jd.Value;
            if (w.Lunge.HasValue) d["lunge"] = w.Lunge.Value;
            if (w.E.HasValue) d["e"] = V3(w.E.Value);
            if (w.Rb.HasValue) d["rb"] = V3(w.Rb.Value);
            if (w.Way != null) d["way"] = w.Way;
            return d;
        }

        /// <summary>The exporter's _recs: fixtures, climbs, routes, decoys, lids, plus "ops".</summary>
        public static Dictionary<string, object?> Recs(LavaBuild m, bool ops = true)
        {
            var d = new Dictionary<string, object?>
            {
                ["fixtures"] = m.Fixtures.Select(f => (object)new Dictionary<string, object?> { ["p"] = V3(f.P), ["s"] = V3(f.S), ["k"] = f.K }).ToList(),
                ["climbs"] = m.Climbs.Select(c => (object)new Dictionary<string, object?>
                {
                    ["box"] = new[] { c.Box.Position.X, c.Box.Position.Y, c.Box.Position.Z, c.Box.Size.X, c.Box.Size.Y, c.Box.Size.Z },
                    ["k"] = c.K,
                }).ToList(),
                ["routes"] = m.Routes.Select(fl => (object)fl.Select(r => (object)r.Select(Wp).ToList()).ToList()).ToList(),
                ["decoys"] = m.Decoys.Select(fl => (object)fl.Select(x => (object)new Dictionary<string, object?>
                {
                    ["what"] = x.What, ["p"] = V3(x.P), ["soft"] = x.Soft,
                }).ToList()).ToList(),
                ["lids"] = m.Lids.Select(fl => (object)fl.Select(l => (object)new Dictionary<string, object?> { ["c"] = V3(l.C), ["size"] = V3(l.Size) }).ToList()).ToList(),
            };
            if (ops)
                d["ops"] = m.Ops.Select(Op).ToList();
            return d;
        }

        /// <summary>The exporter's _x_reset with _par = floor k's node (k in 0..7), else the mode node.</summary>
        public static LavaBuild Fresh(bool dedicated, int? k = null)
        {
            var m = new LavaBuild(dedicated);
            m.Par = k.HasValue && k.Value >= 0 && k.Value <= 7 ? LavaBuild.FloorPar(k.Value) : "root";
            return m;
        }
    }

    public class LavaBuildATests
    {
        static object? Call(LavaBuild m, string fn, List<JsonElement> a)
        {
            int n = a.Count;
            double F(int i) => a[i].GetDouble();
            int I(int i) => a[i].GetInt32();
            bool Bo(int i) => a[i].GetBoolean();
            string S(int i) => a[i].GetString()!;
            Vector3 V(int i) => LavaBuildJson.ReadV3(a[i]);
            Rgba Co(int i) => LavaBuildJson.ReadC(a[i]);
            switch (fn)
            {
                case "_B": return LavaBuild.B(I(0));
                case "floor_of": return LavaBuild.FloorOf(F(0));
                case "_blk": m.Blk(I(0), F(1), F(2), F(3), F(4), F(5), Co(6), F(7), Bo(8)); return null;
                case "_plat": m.Plat(I(0), F(1), F(2), F(3), F(4), F(5), Co(6), Bo(7)); return null;
                case "_hang": m.Hang(I(0), F(1), F(2), F(3), F(4), F(5), Co(6), Bo(7)); return null;
                case "_wshelf": m.Wshelf(I(0), S(1), F(2), F(3), F(4), F(5), Co(6)); return null;
                case "_wshelf_at": m.WshelfAt(I(0), V(1), V(2), F(3), F(4), F(5), Co(6), Bo(7)); return null;
                case "_tower": m.Tower(I(0), F(1), F(2), F(3), F(4), I(5), Bo(6)); return null;
                case "_on_wall": { var r = LavaBuild.OnWall(S(0), F(1), F(2)); return new object[] { LavaBuildJson.V3(r.P), LavaBuildJson.V3(r.N) }; }
                case "_wall_at": { var r = LavaBuild.WallAt(a[0].DoubleList(), S(1)); return new object[] { LavaBuildJson.V3(r.P), LavaBuildJson.V3(r.N) }; }
                case "_deco": m.Deco(I(0), V(1), V(2), Co(3)); return null;
                case "_solid": m.Solid(I(0), V(1), V(2), Co(3)); return null;
                case "_climb_vol": m.ClimbVol(V(0), V(1), V(2), F(3)); return null;
                case "_ladder":
                    if (n > 4) m.Ladder(I(0), V(1), V(2), F(3), Co(4), F(5), Bo(6));
                    else m.Ladder(I(0), V(1), V(2), F(3));
                    return null;
                case "_rope":
                    if (n > 4) m.Rope(I(0), F(1), F(2), F(3), F(4), Bo(5));
                    else m.Rope(I(0), F(1), F(2), F(3));
                    return null;
                case "_holds":
                    if (n > 6) m.Holds(I(0), V(1), V(2), F(3), F(4), Co(5), F(6), Bo(7));
                    else m.Holds(I(0), V(1), V(2), F(3), F(4), Co(5));
                    return null;
                case "_wp": return LavaBuildJson.Wp(m.Wp(I(0), F(1), F(2), F(3), S(4), V(5), V(6)));
                case "_go": return LavaBuildJson.Wp(m.Go(I(0), F(1), F(2), F(3)));
                case "_jp": return LavaBuildJson.Wp(m.Jp(I(0), F(1), F(2), F(3)));
                case "_clmb": return LavaBuildJson.Wp(n > 7 ? m.Clmb(I(0), F(1), F(2), F(3), V(4), F(5), F(6), V(7)) : m.Clmb(I(0), F(1), F(2), F(3), V(4), F(5), F(6)));
                case "_up": return LavaBuildJson.Wp(m.Up(I(0), F(1), F(2)));
                case "_decoy": m.Decoy(I(0), S(1), V(2), Bo(3)); return null;
                case "_x_ladder": return LavaBuildJson.Wp(n > 5 ? m.XLadder(I(0), I(1), S(2), F(3), F(4), Co(5)) : m.XLadder(I(0), I(1), S(2), F(3), F(4)));
                case "_x_rope": return LavaBuildJson.Wp(n > 4 ? m.XRope(I(0), I(1), F(2), F(3), Bo(4)) : m.XRope(I(0), I(1), F(2), F(3)));
                case "_x_holds": return LavaBuildJson.Wp(m.XHolds(I(0), I(1), S(2), F(3), F(4), F(5), F(6), LavaBuildJson.ReadV2(a[7]), Co(8)));
            }
            throw new ArgumentException("no primitive " + fn);
        }

        /// <summary>Every primitive with seeded inputs, on a client and dedicated: what it returns, the ops, the records.</summary>
        [Test]
        public void Prims() => Golden.Run("lava_build", "prims", item =>
        {
            var args = item.In.List("args");
            int? k = args.Count > 0 && args[0].ValueKind == JsonValueKind.Number && args[0].TryGetInt32(out int kk) ? kk : (int?)null;
            var m = LavaBuildJson.Fresh(item.In.Bool("dedicated"), k);
            var ret = Call(m, item.In.Str("fn"), args);
            var d = LavaBuildJson.Recs(m);
            d["ret"] = ret;
            return d;
        }, Tol.Float32);
    }
}
