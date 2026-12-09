// games/grandmas_nap/procgen.gd -> port/core/GrandmasNap/GrandmasNapProcgen.A.cs / .B.cs, against golden/grandmas_nap
// (tools/port_export/grandmas_nap.gd). Two classes = two cards: GrandmasNapProcgenATests (L1-19a), GrandmasNapProcgenBTests (L1-19b).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.GrandmasNap;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.GrandmasNap
{
    static class GnJson
    {
        public static Vector2 V2(JsonElement e) => new Vector2((float)e[0].GetDouble(), (float)e[1].GetDouble());
        public static Rect2 R2(JsonElement e)
            => new Rect2((float)e[0].GetDouble(), (float)e[1].GetDouble(), (float)e[2].GetDouble(), (float)e[3].GetDouble());
        public static float[] Out(Vector2 v) => new[] { v.X, v.Y };
        public static float[] Out(Rect2 r) => new[] { r.Position.X, r.Position.Y, r.Size.X, r.Size.Y };

        public static GnCover Cover(JsonElement e)
            => new GnCover(e.Str("k"), V2(e.Get("p")), e.Double("yaw"), e.Str("r"));
        public static List<GnCover> Covers(JsonElement e) => e.EnumerateArray().Select(Cover).ToList();

        public static List<object> Out(IEnumerable<GnCover> cov)
            => cov.Select(c => (object)new { k = c.K, p = Out(c.P), yaw = c.Yaw, r = c.R }).ToList();

        public static Dictionary<string, object?> Out(GnMeasure m)
        {
            var d = new Dictionary<string, object?>
            {
                ["doors"] = m.Doors, ["seen_frac"] = m.SeenFrac, ["route_m"] = m.RouteM, ["expo_m"] = m.ExpoM,
                ["pockets"] = m.Pockets, ["sealed"] = m.Sealed, ["keep"] = m.Keep, ["route"] = m.Route,
            };
            if (m.TripM.HasValue)
                d["trip_m"] = m.TripM.Value;
            if (m.TripExpoM.HasValue)
                d["trip_expo_m"] = m.TripExpoM.Value;
            return d;
        }
    }

    /// <summary>Card L1-19a: walls, hallway path, cover generator, foot, judge, seg_hits_rect (no walk grid).</summary>
    public class GrandmasNapProcgenATests
    {
        [Test]
        public void Walls() => Golden.Run("grandmas_nap", "walls", item =>
            GrandmasNapProcgen.WallRects().Select(GnJson.Out).ToList(), Tol.Float32);

        [Test]
        public void Rows() => Golden.Run("grandmas_nap", "rows", item =>
            GrandmasNapProcgen.GenRows(item.In.Long("s")));

        [Test]
        public void RowsOk() => Golden.Run("grandmas_nap", "rows_ok", item =>
            GrandmasNapProcgen.RowsOk(item.In.IntList("rows")));

        [Test]
        public void Cover() => Golden.Run("grandmas_nap", "cover", item =>
            GnJson.Out(GrandmasNapProcgen.GenCover(item.In.Long("s"), item.In.Int("att"))), Tol.Exact);

        [Test]
        public void Foot() => Golden.Run("grandmas_nap", "foot", item =>
            GnJson.Out(GrandmasNapProcgen.Foot(GnJson.Cover(item.In.Get("c")))), Tol.Float32);

        [Test]
        public void SegHitsRect() => Golden.Run("grandmas_nap", "seg", item =>
            GrandmasNapProcgen.SegHitsRect(GnJson.V2(item.In.Get("a")), GnJson.V2(item.In.Get("b")), GnJson.R2(item.In.Get("r"))));

        [Test]
        public void Judge() => Golden.Run("grandmas_nap", "judge", item =>
            GrandmasNapProcgen.Judge(new GnMeasure
            {
                Doors = item.In.Bool("doors"), Keep = item.In.Bool("keep"), Sealed = item.In.Int("sealed"),
                Route = item.In.IntList("route"), Pockets = item.In.Int("pockets"),
                ExpoM = item.In.Double("expo_m"), SeenFrac = item.In.Double("seen_frac"),
            }));
    }

    /// <summary>Card L1-19b: measure (walk grid, sight, safest route), generate, bot_route.</summary>
    public class GrandmasNapProcgenBTests
    {
        [Test]
        public void Measure() => Golden.Run("grandmas_nap", "measure", item =>
            GnJson.Out(GrandmasNapProcgen.Measure(GnJson.Covers(item.In.Get("cover")), item.In.Bool("full"))));

        [Test]
        public void Generate() => Golden.Run("grandmas_nap", "generate", item =>
        {
            var L = GrandmasNapProcgen.Generate(item.In.Long("s"));
            var fails = new Dictionary<string, int>();
            foreach (var kv in L.Fails)
                fails[kv.Key] = kv.Value;
            return new
            {
                seed = L.Seed, rows = L.Rows, safe = L.Safe, cover = GnJson.Out(L.Cover), attempt = L.Attempt,
                fallback = L.Fallback, fails, m = GnJson.Out(L.M),
            };
        }, Tol.Exact);

        [Test]
        public void BotRoute() => Golden.Run("grandmas_nap", "bot_route", item =>
            GrandmasNapProcgen.BotRoute(GnJson.Covers(item.In.Get("cover"))).Select(GnJson.Out).ToList(), Tol.Float32);
    }
}
