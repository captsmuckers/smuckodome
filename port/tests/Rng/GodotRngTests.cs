// Godot's RandomNumberGenerator and global random functions, bit-exact against golden/rng
// (tools/port_export/rng.gd). Everything is Tol.Exact except randfn (cos/log differ between C libraries).
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Rng
{
    public class GodotRngTests
    {
        [Test]
        public void Randi() => Golden.Run("rng", "randi", item =>
        {
            var r = new GodotRng(item.In.Long("seed"));
            var draws = Enumerable.Range(0, item.In.Int("n")).Select(_ => r.Randi()).ToList();
            return new { draws, state = r.State, seed = r.Seed };
        }, Tol.Exact);

        [Test]
        public void Randf() => Golden.Run("rng", "randf", item =>
        {
            var r = new GodotRng(item.In.Long("seed"));
            var draws = Enumerable.Range(0, item.In.Int("n")).Select(_ => r.Randf()).ToList();
            return new { draws, state = r.State };
        }, Tol.Exact);

        [Test]
        public void RandfRange() => Golden.Run("rng", "randf_range", item =>
        {
            var r = new GodotRng(item.In.Long("seed"));
            var draws = item.In.List("calls").Select(c => r.RandfRange((float)c.Double(0), (float)c.Double(1))).ToList();
            return new { draws, state = r.State };
        }, Tol.Exact);

        [Test]
        public void RandiRange() => Golden.Run("rng", "randi_range", item =>
        {
            var r = new GodotRng(item.In.Long("seed"));
            // Godot truncates the arguments to 32 bits; so does the C# caller.
            var draws = item.In.List("calls").Select(c => r.RandiRange(unchecked((int)c.Long(0)), unchecked((int)c.Long(1)))).ToList();
            return new { draws, state = r.State };
        }, Tol.Exact);

        [Test]
        public void Mixed() => Golden.Run("rng", "mixed", item =>
        {
            var r = new GodotRng(item.In.Long("seed"));
            var results = new List<object>();
            foreach (var op in item.In.List("ops"))
            {
                switch (op.Str(0))
                {
                    case "randi": results.Add(r.Randi()); break;
                    case "randf": results.Add(r.Randf()); break;
                    case "randf_range": results.Add(r.RandfRange((float)op.Double(1), (float)op.Double(2))); break;
                    case "randi_range": results.Add(r.RandiRange(op.Int(1), op.Int(2))); break;
                    case "set_state": r.State = op.Long(1); results.Add(r.State); break;
                    case "get_state": results.Add(r.State); break;
                    default: throw new ArgumentException("unknown op " + op.Str(0));
                }
            }
            return new { results, state = r.State };
        }, Tol.Exact);

        [Test]
        public void RandWeighted() => Golden.Run("rng", "rand_weighted", item =>
        {
            var r = new GodotRng(item.In.Long("seed"));
            var draws = item.In.List("calls").Select(ws => r.RandWeighted(ws.DoubleList().Select(x => (float)x).ToList())).ToList();
            return new { draws, state = r.State };
        }, Tol.Exact);

        [Test]
        public void Randfn() => Golden.Run("rng", "randfn", item =>
        {
            var r = new GodotRng(item.In.Long("seed"));
            var draws = Enumerable.Range(0, item.In.Int("n")).Select(k => r.Randfn(k % 3, 1 + k % 4)).ToList();
            return new { draws, state = r.State };
        }, Tol.Float32);

        [Test]
        public void Global() => Golden.Run("rng", "global", item =>
        {
            var g = new GodotGlobalRandom(0);
            g.Seed(item.In.Long("seed"));
            var results = new List<object?>();
            foreach (var op in item.In.List("ops"))
            {
                switch (op.Str(0))
                {
                    case "randi": results.Add(g.Randi()); break;
                    case "randf": results.Add(g.Randf()); break;
                    case "randf_range": results.Add(g.RandfRange(op.Double(1), op.Double(2))); break;
                    case "randi_range": results.Add(g.RandiRange(op.Int(1), op.Int(2))); break;
                    case "shuffle":
                        var arr = Enumerable.Range(0, op.Int(1)).ToList();
                        g.Shuffle(arr);
                        results.Add(arr);
                        break;
                    case "pick_random": results.Add(g.PickRandom(Enumerable.Range(0, op.Int(1)).ToList())); break;
                    // randfn is not bit-exact (cos/log); round it so the exact comparison below still holds.
                    case "randfn": results.Add(new Approx(g.Randfn(op.Double(1), op.Double(2)))); break;
                    default: throw new ArgumentException("unknown op " + op.Str(0));
                }
            }
            // Compare everything exactly, except randfn results which are checked with a tolerance.
            var golden = item.Out.List("results");
            for (int k = 0; k < results.Count; k++)
            {
                if (results[k] is Approx a)
                {
                    Golden.Check(item, a.Value, $"results[{k}]", Tol.Float32);
                    results[k] = null;
                }
            }
            return new { results = results.Select((v, k) => v ?? (object)golden[k].GetDouble()).ToList() };
        }, Tol.Exact);

        sealed class Approx
        {
            public readonly double Value;
            public Approx(double v) { Value = v; }
        }

        [Test]
        public void SeedZeroIsNotSpecial()
        {
            // Godot seeds 0 like any other value (no "0 means random").
            var a = new GodotRng(0);
            var b = new GodotRng(0);
            Assert.AreEqual(a.Randi(), b.Randi());
            Assert.AreEqual(0L, a.Seed);
        }
    }
}
