using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.FloorIsLava;
using SmuckoDome.Modes.FloorIsLava;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>The Floor Is Lava stands in a foundry (2026-12-23): every model a tower can ask for has a machine that stands for it, and the
    /// card says nothing of a house any more.</summary>
    public class LavaFoundryTests
    {
        [Test]
        public void TheCardIsOfAFoundry()
        {
            var m = FloorIsLavaMode.MetaTable;
            Assert.AreEqual("THE FLOOR IS LAVA", m.Name);
            foreach (var t in new List<string>(m.Card.How) { m.Card.Goal, m.Card.Tip })
                foreach (var w in new[] { "house", "garage", "kitchen", "furniture", "attic" })
                    StringAssert.DoesNotContain(w, t.ToLowerInvariant());
        }

        /// <summary>Forty towers and the hand-built one: how many of their things fall back to a plain crate that weren't boxes before.</summary>
        [Test]
        public void EveryModelHasItsMachine()
        {
            var names = new SortedSet<string>();
            for (long seed = 0; seed <= 40; seed++)
            {
                var b = new LavaBuild(false);
                b.BuildLayout(seed);
                foreach (var o in b.Ops)
                    if (o.Kind == "model")
                        names.Add(o.Name);
                if (b.Layout == null)
                    continue;
                foreach (var f in b.Layout.Floors)
                    foreach (var r in f.Recs)
                    {
                        if (r.F == "prop" && r.M != null)
                            names.Add(r.M);
                        if (r.Parts != null)
                            foreach (var p in r.Parts)
                                names.Add(p.M);
                    }
            }
            Assert.Greater(names.Count, 60);
            var odd = new List<string>();
            foreach (var n in names)
            {
                string l = n.ToLowerInvariant();
                if (LavaLooks.KindOf(n) == "crate" && !l.Contains("box") && !l.Contains("crate") && !l.Contains("trunk") && !l.Contains("chest"))
                    odd.Add(n);
            }
            Assert.IsEmpty(odd, string.Join(", ", odd));
        }
    }
}
