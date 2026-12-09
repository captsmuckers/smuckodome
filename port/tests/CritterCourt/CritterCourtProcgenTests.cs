// games/critter_court/procgen.gd -> port/core/CritterCourt/CritterCourtProcgen.A.cs / .B.cs, against golden/critter_court
// (tools/port_export/critter_court.gd). Two classes = two cards: CritterCourtProcgenATests (L1-20a), CritterCourtProcgenBTests (L1-20b).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.CritterCourt;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.CritterCourt
{
    static class CcJson
    {
        public static float[] Out(Vector2 v) => new[] { v.X, v.Y };
        public static float[] Out(Rect2 r) => new[] { r.Position.X, r.Position.Y, r.Size.X, r.Size.Y };
        public static List<float[]> Out(IEnumerable<Vector2> vs) => vs.Select(Out).ToList();
        public static CcItem Item(JsonElement e) => new CcItem(e.Str("k"), e.Double("x"), e.Double("z"), e.Double("yaw"));
        public static List<CcItem> Items(JsonElement e) => e.EnumerateArray().Select(Item).ToList();
        public static List<object> Out(IEnumerable<CcItem> items)
            => items.Select(i => (object)new { k = i.K, x = i.X, z = i.Z, yaw = i.Yaw }).ToList();
    }

    /// <summary>Card L1-20a: geometry, footprints, fence, mirror, RED's half (no walk grid).</summary>
    public class CritterCourtProcgenATests
    {
        [Test]
        public void Court() => Golden.Run("critter_court", "court", item =>
        {
            var g = CritterCourtProcgen.Geom(item.In.Int("size"));
            var spawns = new Dictionary<string, object>();
            for (int t = 0; t < 2; t++)
                for (int n = 1; n <= 8; n++)
                    spawns[t + "_" + n] = CcJson.Out(CritterCourtProcgen.Spawns(g, t, n));
            return new
            {
                geom = new { i = g.I, hx = g.Hx, hz = g.Hz, cz = g.Cz, gold = g.Gold, band = CcJson.Out(g.Band) },
                spawns,
                golds = new[] { CcJson.Out(CritterCourtProcgen.Golds(g, 0)), CcJson.Out(CritterCourtProcgen.Golds(g, 1)) },
                landing = new[] { CcJson.Out(CritterCourtProcgen.Landing(g, 0)), CcJson.Out(CritterCourtProcgen.Landing(g, 1)) },
                classic = CcJson.Out(CritterCourtProcgen.Classic(g)),
                side = new[] { CritterCourtProcgen.Side(0), CritterCourtProcgen.Side(1) },
            };
        }, Tol.Float32);

        [Test]
        public void Fence() => Golden.Run("critter_court", "fence", item =>
            CritterCourtProcgen.FenceBoxes().Select(b => new { c = CcJson.Out(b.C), s = CcJson.Out(b.S), yaw = b.Yaw }).ToList(),
            Tol.Float32);

        [Test]
        public void RectOf() => Golden.Run("critter_court", "rect_of", item =>
            CcJson.Out(CritterCourtProcgen.RectOf(CcJson.Item(item.In.Get("it")))), Tol.Float32);

        [Test]
        public void Half() => Golden.Run("critter_court", "half", item =>
        {
            var r = new Seeded(item.In.Long("s"), new object[] { "cc_cover", item.In.Long("round"), item.In.Long("size"), item.In.Long("a") });
            var half = CritterCourtProcgen.Half(r, CritterCourtProcgen.Geom(item.In.Int("size")));
            return new { half = CcJson.Out(half), mirrored = CcJson.Out(CritterCourtProcgen.Mirrored(half)), state = r.Rng.State };
        }, Tol.Exact);
    }

    /// <summary>Card L1-20b: check (walk grid, lanes, sight) and generate.</summary>
    public class CritterCourtProcgenBTests
    {
        [Test]
        public void Check() => Golden.Run("critter_court", "check", item =>
        {
            string why = CritterCourtProcgen.Check(CcJson.Items(item.In.Get("items")), item.In.Int("size"), out double sight);
            return new { why, sight };
        });

        [Test]
        public void Generate() => Golden.Run("critter_court", "generate", item =>
        {
            var c = CritterCourtProcgen.Generate(item.In.Long("s"), item.In.Int("round"), item.In.Int("size"));
            var why = new Dictionary<string, int>();
            foreach (var kv in c.Why)
                why[kv.Key] = kv.Value;
            return new { items = CcJson.Out(c.Items), tries = c.Tries, why, fallback = c.Fallback };
        }, Tol.Exact);
    }
}
