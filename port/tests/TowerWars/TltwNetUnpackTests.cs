// team_line_tower_wars.gd _c_state (the unpacking) -> port/core/TowerWars/TltwRules.NetUnpack.cs, against
// golden/tltw_more/net (tools/port_export/tltw_more.gd). Card P4-TW-22c.
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class TltwNetUnpackTests
    {
        [Test]
        public void Unpack()
        {
            foreach (var item in Golden.Items("tltw_more", "net"))
            {
                var m = TltwNetData.Match(item);
                var cs = TltwRules.ClientState(m);
                var text = TltwRules.TextPart(cs);
                int j = 0;
                foreach (var p in item.Out.List("peers"))
                {
                    var pk = TltwRules.PeerState(cs, p.Long("pid"));
                    Golden.Check(item, TltwNetData.CsJson(TltwRules.UnpackState(pk, text)), "peers[" + j + "].unpack", Tol.Exact);
                    j++;
                }
            }
        }
    }
}
