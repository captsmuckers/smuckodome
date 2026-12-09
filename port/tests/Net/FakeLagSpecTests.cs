// scripts/fake_lag.gd (parse, label, one_way, lost, Line) -> port/core/Net/FakeLagSpec.cs, against golden/fakelag
// (tools/port_export/fakelag.gd). Card L1-37 (b).
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Net
{
    public class FakeLagSpecTests
    {
        [Test]
        public void Parse() => Golden.Run("fakelag", "parse", item =>
        {
            var l = FakeLagSpec.Parse(item.In.Str("spec"), new GodotRng(1));
            if (l == null)
                return null;
            return new { ms = l.Ms, jitter = l.Jitter, loss = l.Loss, label = l.Label() };
        });

        [Test]
        public void ParseKeepsTheRng()
        {
            var rng = new GodotRng(5);
            var l = FakeLagSpec.Parse("120,25,2", rng);
            Assert.That(l, Is.Not.Null);
            Assert.That(l!.Rng, Is.SameAs(rng));
        }

        [Test]
        public void Draws() => Golden.Run("fakelag", "draws", item =>
        {
            var l = FakeLagSpec.Parse(item.In.Str("spec"), new GodotRng(item.In.Long("seed")))!;
            var got = new List<object>();
            foreach (var op in item.In.StrList("ops"))
                got.Add(op == "one_way" ? (object)l.OneWay() : l.Lost());
            return new { got, state = l.Rng.State };
        });

        [Test]
        public void Line() => Golden.Run("fakelag", "line", item =>
        {
            var l = FakeLagSpec.Parse(item.In.Str("spec"), new GodotRng(item.In.Long("seed")))!;
            var line = new FakeLagLine<string>(l, item.In.Int("legs"));
            var got = new List<object?>();
            foreach (var op in item.In.List("ops"))
            {
                if (op.Str(0) == "push")
                {
                    line.Push(op.Str(1), op.Double(2));
                    got.Add(line.Q.Count);
                }
                else
                    got.Add(line.Pop(op.Double(2)));
            }
            return new { got, state = l.Rng.State };
        });
    }
}
