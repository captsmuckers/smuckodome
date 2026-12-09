// games/floor_is_lava/procgen.gd -> port/core/FloorIsLava/LavaProcgen*.cs, against golden/lava_tower
// (tools/port_export/lava_tower.gd). Card L1-23b (the tower generator).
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
    static class TowerJson
    {
        public static float[] V3(Vector3 v) => new[] { v.X, v.Y, v.Z };

        public static Dictionary<string, object?> Wp(Waypoint w)
        {
            var d = new Dictionary<string, object?> { ["a"] = w.A, ["p"] = V3(w.P) };
            if (w.N.HasValue) d["n"] = V3(w.N.Value);
            if (w.C.HasValue) d["c"] = V3(w.C.Value);
            if (w.T.HasValue) d["t"] = w.T.Value;
            if (w.B.HasValue) d["b"] = w.B.Value;
            if (w.Hs.HasValue) d["hs"] = LavaJson.V(w.Hs.Value);
            if (w.Jd.HasValue) d["jd"] = w.Jd.Value;
            if (w.Lunge.HasValue) d["lunge"] = w.Lunge.Value;
            if (w.E.HasValue) d["e"] = V3(w.E.Value);
            if (w.Rb.HasValue) d["rb"] = V3(w.Rb.Value);
            if (w.Way != null) d["way"] = w.Way;
            return d;
        }

        public static List<object> Routes(List<List<Waypoint>> rs) => rs.Select(r => (object)r.Select(Wp).ToList()).ToList();

        public static Dictionary<string, object?> Decoy(LavaDecoy d) =>
            new Dictionary<string, object?> { ["what"] = d.What, ["p"] = V3(d.P), ["soft"] = d.Soft };

        public static List<object> Tops(List<RectTop> l) =>
            l.Select(e => (object)new Dictionary<string, object?> { ["r"] = LavaJson.R(e.R), ["top"] = e.Top }).ToList();

        public static Dictionary<string, object?> Item(LavaItem? it)
        {
            var d = new Dictionary<string, object?>();
            if (it == null)
                return d;
            d["kind"] = it.Kind;
            d["recs"] = it.Recs.Select(LavaJson.Rec).ToList();
            d["rects"] = it.Rects.Select(LavaJson.R).ToList();
            d["routes"] = Routes(it.Routes);
            d["decoys"] = it.Decoys.Select(Decoy).ToList();
            if (it.IsWay)
            {
                d["hole"] = it.Hole;
                d["perches"] = Tops(it.Perches);
                d["iso"] = Tops(it.Iso);
                d["elev"] = Tops(it.Elev);
            }
            return d;
        }

        public static Dictionary<string, object?> Report(LavaReport r)
        {
            var d = new Dictionary<string, object?> { ["ndec"] = r.Ndec };
            if (r.Why != null)
            {
                d["why"] = r.Why;
                if (r.Decoy.HasValue)
                {
                    d["decoy"] = r.Decoy.Value;
                    d["own"] = r.Own;
                }
                return d;
            }
            d["moves"] = r.Moves;
            d["best"] = r.Best;
            d["kinds"] = r.Kinds;
            d["hard"] = r.Hard;
            d["hard_route"] = r.HardRoute;
            d["decoys_open"] = r.DecoysOpen;
            d["t_safe"] = r.TSafe;
            d["t_fast"] = r.TFast;
            d["h_safe"] = r.HSafe;
            d["h_fast"] = r.HFast;
            d["safe_moves"] = r.SafeMoves;
            d["fast_moves"] = r.FastMoves;
            return d;
        }

        public static Dictionary<string, object?> Floor(LavaFloor f)
        {
            var d = new Dictionary<string, object?>
            {
                ["theme"] = f.Theme, ["fallback"] = f.Fallback, ["holes"] = f.Holes, ["recs"] = f.Recs.Select(LavaJson.Rec).ToList(),
                ["routes"] = Routes(f.Routes), ["decoys"] = f.Decoys.Select(Decoy).ToList(), ["moves"] = f.Moves,
                ["attempt"] = f.Attempt, ["fails"] = f.Fails,
            };
            if (f.Fallback)
                return d;
            d["best"] = f.Best;
            d["pieces"] = f.Pieces;
            d["extras"] = f.Extras;
            d["dropped"] = f.Dropped;
            d["ways"] = f.Ways;
            d["hard"] = f.Hard;
            d["hard_route"] = f.HardRoute;
            d["decoys_open"] = f.DecoysOpen;
            d["t_safe"] = f.TSafe;
            d["t_fast"] = f.TFast;
            d["h_safe"] = f.HSafe;
            d["h_fast"] = f.HFast;
            d["safe_moves"] = f.SafeMoves;
            d["fast_moves"] = f.FastMoves;
            return d;
        }

        public static List<List<double>> Holes(JsonElement e) => e.EnumerateArray().Select(h => h.DoubleList()).ToList();

        public static Rect2 Rect(JsonElement e) => new Rect2((float)e[0].GetDouble(), (float)e[1].GetDouble(), (float)e[2].GetDouble(), (float)e[3].GetDouble());
    }

    /// <summary>Card L1-23b: procgen.gd's floors step by step (ways up, false chains, room groups, wall fills), the checks, generate().</summary>
    public class LavaTowerTests
    {
        /// <summary>The floor laid out like _try_floor (no validation), as tools/port_export/lava_tower.gd does it.</summary>
        sealed class Laid
        {
            public LavaProcgen Pg = null!;
            public Seeded Rng = null!;
            public List<object> Steps = new List<object>();
            public List<List<double>> Holes = new List<List<double>>();
            public List<Rec> Recs = new List<Rec>();
            public List<List<Waypoint>> Routes = new List<List<Waypoint>>();
            public List<string> Ways = new List<string>();
            public List<LavaItem> Extra = new List<LavaItem>();
            public List<List<double>> Below = new List<List<double>>();
        }

        static Laid Lay(GoldenItem item, List<Rect2>? reservedIn = null)
        {
            int k = item.In.Int("k");
            int theme = item.In.Int("theme");
            var L = new Laid { Pg = new LavaProcgen(LavaProcgen.GameHoles()), Rng = new Seeded(item.In.Long("s"), new object[] { "fil", "gen", k }) };
            L.Below = TowerJson.Holes(item.In.Get("below"));
            var pg = L.Pg;
            var rng = L.Rng;
            var reserved = reservedIn ?? item.In.List("reserved").Select(TowerJson.Rect).ToList();
            pg.Rm = new LavaRooms(theme, rng);
            var used = new List<Rect2>();
            var routeRects = new List<Rect2>();
            var kinds = new List<string>(LavaProcgen.WaysOf[k]);
            GdSort.Custom(kinds, (a, b) => LavaProcgen.WayOrder[a] < LavaProcgen.WayOrder[b]);
            foreach (var kd in kinds)
            {
                var it = pg.Way(rng, k, theme, kd, used, reserved, L.Holes, routeRects);
                L.Steps.Add(new { what = "way." + kd, item = TowerJson.Item(it), rng = rng.Rng.State });
                if (it != null)
                {
                    used.AddRange(it.Rects);
                    routeRects.AddRange(it.Rects);
                    L.Holes.Add(it.Hole);
                    L.Recs.AddRange(it.Recs);
                    L.Routes.AddRange(it.Routes);
                    L.Ways.Add(kd);
                }
            }
            for (int q = 0; q < LavaProcgen.FalseN[k]; q++)
            {
                var it = pg.Way(rng, k, theme, "false", used, reserved, L.Holes, routeRects);
                L.Steps.Add(new { what = "false", item = TowerJson.Item(it), rng = rng.Rng.State });
                if (it != null)
                {
                    used.AddRange(it.Rects);
                    L.Extra.Add(it);
                }
            }
            var sets = new List<Rect2>();
            var plan = LavaCatalogue.Plan[theme];
            for (int gi = 0; gi < plan.Length; gi++)
            {
                var it = pg.RoomGroup(rng, k, theme, plan[gi], used, reserved, L.Holes, routeRects, sets);
                L.Steps.Add(new { what = GdFormat.F("group %d", gi), item = TowerJson.Item(it), rng = rng.Rng.State });
                if (it != null)
                {
                    used.AddRange(it.Rects);
                    L.Extra.Add(it);
                    if (plan[gi].Kind == "set")
                        sets.Add(it.Rects[0]);
                }
            }
            var fills = pg.FillWalls(rng, theme, used, reserved, routeRects);
            L.Steps.Add(new { what = "fill", item = fills.Select(f => (object)TowerJson.Item(f)).ToList(), rng = rng.Rng.State });
            L.Extra.AddRange(fills);
            return L;
        }

        [Test]
        public void FloorGen() => Golden.Run("lava_tower", "floorgen", item =>
        {
            var L = Lay(item);
            var pg = L.Pg;
            var state = new
            {
                iso = TowerJson.Tops(pg.IsoList), wayp = TowerJson.Tops(pg.Wayp), elev = TowerJson.Tops(pg.ElevList),
                high = pg.High.Select(h => (object)new object[] { LavaJson.R(h.R), h.Top }).ToList(),
                uses = LavaJson.Pairs(pg.Rm!.Uses), idn = LavaJson.Pairs(pg.Rm!.Idn),
            };
            return new { steps = L.Steps, state };
        }, Tol.Exact);

        [Test]
        public void Check() => Golden.Run("lava_tower", "check", item =>
        {
            // the check items have no "reserved": rebuild it the way the exporter did (from below)
            int k = item.In.Int("k");
            var below = TowerJson.Holes(item.In.Get("below"));
            var reserved = new List<Rect2>();
            foreach (var h in below)
                reserved.Add(LavaProcgen.HoleRect(h).Grow(1.0f));
            foreach (var a in LavaProcgen.Arrivals(k, below))
                reserved.Add(new Rect2(a - new Vector2(0.7f, 0.7f), new Vector2(1.4f, 1.4f)));
            if (k == 0)
                reserved.Add(LavaProcgen.Spawn);
            foreach (var cam in LavaProcgen.CamKeep)
                reserved.Add(new Rect2(cam - new Vector2(0.9f, 0.9f), new Vector2(1.8f, 1.8f)));
            var L = Lay(item, reserved);
            var reps = new List<object>();
            foreach (int m in new[] { 0, L.Extra.Count / 2, L.Extra.Count })
                reps.Add(TowerJson.Report(L.Pg.CheckWith(k, L.Recs, new List<LavaDecoy>(), L.Extra, m, L.Holes, L.Routes, L.Ways, L.Below)));
            return new { reps, n = L.Extra.Count };
        }, Tol.Exact);

        [Test]
        public void Tower() => Golden.Run("lava_tower", "tower", item =>
        {
            var t = new LavaProcgen(LavaProcgen.GameHoles()).Generate(item.In.Long("s"));
            return new { seed = t.Seed, order = t.Order, floors = t.Floors.Select(TowerJson.Floor).ToList() };
        }, Tol.Exact);
    }
}
