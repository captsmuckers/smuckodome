// games/sentai/procgen.gd -> port/core/Sentai/SentaiProcgen.A.cs / .B.cs, against golden/sentai (tools/port_export/sentai.gd).
// Two classes = two cards: SentaiProcgenATests (L1-21a), SentaiProcgenBTests (L1-21b).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;
using SmuckoDome.Core.Sentai;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Sentai
{
    static class SeJson
    {
        public static Vector3 V3(JsonElement e) => new Vector3((float)e[0].GetDouble(), (float)e[1].GetDouble(), (float)e[2].GetDouble());
        public static Vector2I V2I(JsonElement e) => new Vector2I(e[0].GetInt32(), e[1].GetInt32());
        public static float[] Out(Vector3 v) => new[] { v.X, v.Y, v.Z };
        public static int[] Out(Vector2I v) => new[] { v.X, v.Y };
        public static float[] Out(Rgba c) => new[] { c.R, c.G, c.B, c.A };

        public static Dictionary<string, object?> Out(SentaiLayout L)
        {
            var fails = new Dictionary<string, int>();
            foreach (var kv in L.Fails)
                fails[kv.Key] = kv.Value;
            return new Dictionary<string, object?>
            {
                ["seed"] = L.Seed, ["attempt"] = L.Attempt, ["fallback"] = L.Fallback, ["rot"] = L.Rot,
                ["spawn"] = Out(L.Spawn), ["spread"] = L.Spread,
                ["blocks"] = L.Blocks.Select(b => (object)new { b = Out(b.B), t = b.T, lot = b.Lot }).ToList(),
                ["bld"] = L.Bld.Select(e => (object)new { at = Out(e.At), s = Out(e.S), tint = Out(e.Tint), kind = e.Kind, blk = e.Blk, hp = e.Hp, big = e.Big }).ToList(),
                ["total"] = L.Total, ["near"] = L.Near, ["hits"] = L.Hits, ["fails"] = fails,
                ["trim"] = L.Trim ?? -1.0, ["hash"] = L.Hash,
            };
        }
    }

    /// <summary>Card L1-21a: classic city, generator, totals + hash, helpers (no walk grid).</summary>
    public class SentaiProcgenATests
    {
        [Test]
        public void Classic() => Golden.Run("sentai", "classic", item => SeJson.Out(SentaiProcgen.Classic()), Tol.Exact);

        [Test]
        public void Gen() => Golden.Run("sentai", "gen", item =>
            SeJson.Out(SentaiProcgen.Gen(item.In.Long("s"), item.In.Int("a"))), Tol.Exact);

        [Test]
        public void Helpers() => Golden.Run("sentai", "helpers", item =>
        {
            var at = SeJson.V3(item.In.Get("at"));
            var s = SeJson.V3(item.In.Get("s"));
            var p = SeJson.V3(item.In.Get("p"));
            var b1 = SeJson.V2I(item.In.Get("b1"));
            var b2 = SeJson.V2I(item.In.Get("b2"));
            return new
            {
                bhp = SentaiProcgen.Bhp(item.In.Double("h")),
                value = SentaiProcgen.Value(s),
                fdist = SentaiProcgen.Fdist(at, s, p),
                gap = SentaiProcgen.Gap(at, s, SeJson.V3(item.In.Get("at2")), SeJson.V3(item.In.Get("s2"))),
                block_of = SeJson.Out(SentaiProcgen.BlockOf(SeJson.V3(item.In.Get("bp")))),
                block_of_p = SeJson.Out(SentaiProcgen.BlockOf(p)),
                block_center = SeJson.Out(SentaiProcgen.BlockCenter(b1)),
                cheb = SentaiProcgen.Cheb(b1, b2),
            };
        }, Tol.Float32);

        [Test]
        public void Spawns() => Golden.Run("sentai", "spawns", item =>
        {
            var L = SentaiProcgen.Gen(item.In.Long("s"), item.In.Int("a"));
            var at = new List<float[]>();
            for (int n = 1; n < 5; n++)
                for (int k = 0; k < n; k++)
                    at.Add(SeJson.Out(SentaiProcgen.SpawnAt(L, k, n)));
            return new { spots = SentaiProcgen.SpawnSpots(L).Select(SeJson.Out).ToList(), at };
        }, Tol.Float32);

        /// <summary>Checks the harness side (Seeded.LayoutHash on vectors / colours / Vector2i) against the golden
        /// classic city; passes without the port.</summary>
        [Test]
        public void HashKeyOfGoldenClassic()
        {
            var item = Golden.Items("sentai", "classic")[0];
            var o = item.Out;
            var key = new List<object?> { o.Long("seed"), o.Long("attempt"), o.Long("rot"), SeJson.V3(o.Get("spawn")), o.Double("spread") };
            foreach (var b in o.List("blocks"))
                key.Add(new List<object?> { SeJson.V2I(b.Get("b")), b.Str("t"), b.Bool("lot") });
            foreach (var e in o.List("bld"))
            {
                var t = e.Get("tint");
                var tint = new Rgba((float)t[0].GetDouble(), (float)t[1].GetDouble(), (float)t[2].GetDouble(), (float)t[3].GetDouble());
                key.Add(new List<object?> { SeJson.V3(e.Get("at")), SeJson.V3(e.Get("s")), tint, e.Str("kind"), e.Long("blk"), e.Long("hp") });
            }
            Assert.AreEqual(o.Str("hash"), Seeded.LayoutHash(key));
        }
    }

    /// <summary>Card L1-21b: check / unreachable (walk grid) on generated and mutated layouts, generate.</summary>
    public class SentaiProcgenBTests
    {
        [Test]
        public void Check() => Golden.Run("sentai", "check", item =>
        {
            long s = item.In.Long("s");
            var L = s == 0 ? SentaiProcgen.Classic() : SentaiProcgen.Gen(s, item.In.Int("a"));
            var op = item.In.Get("op");
            switch (op.Str(0))
            {
                case "scale":
                    foreach (var e in L.Bld)
                        if (e.Kind == "b")
                            e.S = new Vector3(e.S.X, (float)(e.S.Y * op.Double(1)), e.S.Z);
                    break;
                case "move":
                {
                    var e = L.Bld[op.Int(1)];
                    e.At = e.At + new Vector3((float)op.Double(2), 0, (float)op.Double(3));
                    break;
                }
                case "grow":
                {
                    var e = L.Bld[op.Int(1)];
                    e.S = new Vector3((float)(e.S.X * op.Double(2)), e.S.Y, (float)(e.S.Z * op.Double(2)));
                    break;
                }
            }
            if (s != 0)
                SentaiProcgen.Finish(L);
            return new { why = SentaiProcgen.Check(L), unreachable = SentaiProcgen.Unreachable(L), hash = L.Hash };
        });

        [Test]
        public void Generate() => Golden.Run("sentai", "generate", item =>
            SeJson.Out(SentaiProcgen.Generate(item.In.Long("s"))), Tol.Exact);
    }
}
