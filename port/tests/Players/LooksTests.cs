// scripts/looks.gd -> port/core/Players/Looks.cs, against golden/players (tools/port_export/players.gd).
using NUnit.Framework;
using SmuckoDome.Core.Players;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Players
{
    public class LooksTests
    {
        [Test]
        public void Lookups() => Golden.Run("players", "looks", item =>
        {
            string look = item.In.Str("look");
            var b = Looks.BuildOf(look);
            return new
            {
                valid = Looks.Valid(look),
                index_of = Looks.IndexOf(look),
                nice = Looks.Nice(look),
                build_of = new[] { b.X, b.Y, b.Z },
            };
        }, Tol.Exact);

        [Test]
        public void Resolve() => Golden.Run("players", "looks_resolve", item =>
            Looks.Resolve(item.In.Str("look"), item.In.Str("pname")));
    }
}
