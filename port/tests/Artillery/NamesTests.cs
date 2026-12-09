// games/artillery/names.gd -> port/core/Artillery/Names.cs, against golden/artillery/names_*.json (tools/port_export/artillery.gd).
using NUnit.Framework;
using SmuckoDome.Core.Artillery;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Artillery
{
    public class NamesTests
    {
        static object Out(SquadNames s) => new { name = s.Name, units = s.Units };

        [Test]
        public void Defaults() => Golden.Run("artillery", "names_defaults", item =>
            Out(Names.Defaults(item.In.Str("pname"), item.In.Int("units"), item.In.Bool("bot"), item.In.Int("k"))));

        [Test]
        public void Clean() => Golden.Run("artillery", "names_clean", item =>
            Names.Clean(item.In.Str("s"), item.In.Int("limit")));

        [Test]
        public void SquadFor() => Golden.Run("artillery", "names_squad_for", item =>
        {
            var player = (GdDict<string, object?>)ArtilleryGolden.Loose(item.In.Get("player").ToObject())!;
            return Out(Names.SquadFor(player, item.In.Str("pname"), item.In.Int("units"), item.In.Bool("bot"), item.In.Int("k")));
        });
    }
}
