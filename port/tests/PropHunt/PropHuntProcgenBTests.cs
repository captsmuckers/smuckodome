// games/prop_hunt/procgen.gd part B (generate, _try, _relocate, _fits, validate, reachable, grid)
// -> port/core/PropHunt/PropHuntProcgen.Generate.cs, against golden/prop_hunt (tools/port_export/prop_hunt.gd).
// Needs part A (PropHuntProcgenATests) and port/core/Procgen/Walk.cs (card L1-17) working first.
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Procgen;
using SmuckoDome.Core.PropHunt;
using SmuckoDome.Core.Tests.Harness;
using static SmuckoDome.Core.Tests.PropHunt.PropHuntGolden;

namespace SmuckoDome.Core.Tests.PropHunt
{
    public class PropHuntProcgenBTests
    {
        [Test]
        public void InnerNormal() => Golden.Run("prop_hunt", "inner_normal", item =>
            V2(PropHuntProcgen.InnerNormal(PropHuntProcgen.Lines[item.In.Int("line")], item.In.Str("room"), V2In(item.In.Get("p")))),
            Tol.Exact);

        /// <summary>One generator, the seeds in golden order (exactly like the export).</summary>
        [Test]
        public void Generate()
        {
            var pg = Make();
            Golden.Run("prop_hunt", "generate", item =>
            {
                var r = pg.Generate(item.In.Long("s"));
                return new
                {
                    rows = Rows(r.Rows),
                    plan = r.Plan,
                    attempt = r.Attempt,
                    fallback = r.Fallback,
                    fails = r.Fails,
                    swaps = r.Swaps,
                    slides = r.Slides,
                    moves = r.Moves,
                    drops = r.Drops,
                    layout_hash = Seeded.LayoutHash(Rows(r.Rows)),
                };
            }, Tol.Exact);
        }

        [Test]
        public void Validate()
        {
            var pg = Make();
            Golden.Run("prop_hunt", "validate", item => pg.Validate(RowsIn(item.In.Get("rows")), item.In.IntList("plan")));
        }
    }
}
