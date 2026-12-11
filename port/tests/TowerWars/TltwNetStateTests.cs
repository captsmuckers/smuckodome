// team_line_tower_wars.gd _client_state -> port/core/TowerWars/TltwRules.NetState.cs, against golden/tltw_more/net
// (tools/port_export/tltw_more.gd). Card P4-TW-22a.
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class TltwNetStateTests
    {
        [Test]
        public void ClientState()
        {
            foreach (var item in Golden.Items("tltw_more", "net"))
            {
                var m = TltwNetData.Match(item);
                Golden.Check(item, TltwNetData.CsJson(TltwRules.ClientState(m)), "cs", Tol.Exact);
            }
        }
    }
}
