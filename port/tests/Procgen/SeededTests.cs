// scripts/procgen/seeded.gd -> port/core/Procgen/Seeded.cs, against golden/procgen (tools/port_export/procgen.gd).
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Procgen;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Procgen
{
    public class SeededTests
    {
        [Test]
        public void Mix() => Golden.Run("procgen", "mix", item =>
            Seeded.Mix(item.In.Long("h"), item.In.Long("v")));

        [Test]
        public void Derive() => Golden.Run("procgen", "derive", item =>
        {
            long b = item.In.Long("base");
            var salts = (List<object?>)item.In.Get("salts").ToObject()!;
            return new
            {
                derive = Seeded.Derive(b, salts!),
                seed_used = new Seeded(b, salts!).SeedUsed,
            };
        });

        [Test]
        public void Streams() => Golden.Run("procgen", "streams", item =>
        {
            var salts = (List<object?>)item.In.Get("salts").ToObject()!;
            var sd = new Seeded(item.In.Long("base"), salts!);
            var results = new List<object?>();
            foreach (var op in item.In.List("ops"))
            {
                switch (op.Str(0))
                {
                    case "f": results.Add(sd.F((float)op.Double(1), (float)op.Double(2))); break;
                    case "i": results.Add(sd.I(op.Int(1), op.Int(2))); break;
                    case "chance": results.Add(sd.Chance(op.Double(1))); break;
                    case "on_grid": results.Add(sd.OnGrid(op.Double(1), op.Double(2), op.Double(3))); break;
                    case "pick": results.Add(sd.Pick(Enumerable.Range(0, op.Int(1)).Cast<object?>().ToList())); break;
                    case "pick_weighted": results.Add(sd.PickWeighted(op[1].DoubleList())); break;
                    case "shuffled": results.Add(sd.Shuffled(Enumerable.Range(0, op.Int(1)))); break;
                    case "randf": results.Add(sd.Rng.Randf()); break;
                    default: throw new ArgumentException("unknown op " + op.Str(0));
                }
            }
            return new { seed_used = sd.SeedUsed, results, state = sd.Rng.State };
        }, Tol.Exact);

        [Test]
        public void LayoutHash() => Golden.Run("procgen", "layout_hash", item =>
        {
            var v = item.In.Get("v").ToObject();
            return new { canon = Seeded.Canon(v), hash = Seeded.LayoutHash(v) };
        });
    }
}
