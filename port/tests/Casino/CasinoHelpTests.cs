// scripts/lobby/casino/help.gd -> port/core/Casino/Help.cs, against golden/casino/help_*.json (tools/port_export/casino.gd).
using NUnit.Framework;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class CasinoHelpTests
    {
        [Test]
        public void Card() => Golden.Run("casino", "help_card", item =>
        {
            var c = Help.Card(item.In.Str("tid"));
            return new { id = c.Id, title = c.Title, team = c.Team, goal = c.Goal, how = c.How, tip = c.Tip };
        }, names: Renamed.Casino);

        [Test]
        public void Data() => Golden.Run("casino", "help_data", item => new
        {
            casino = new { title = Help.Casino.Name, goal = Help.Casino.Goal, how = Help.Casino.How, tip = Help.Casino.Tip },
            foot = Help.Foot,
            table_ids = Help.Tables.Keys(),
        }, names: Renamed.Casino);
    }
}
