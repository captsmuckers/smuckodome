// team_line_tower_wars.gd _send_state (the text part) / _peer_state -> port/core/TowerWars/TltwRules.NetPeer.cs, against
// golden/tltw_more/net (tools/port_export/tltw_more.gd). Card P4-TW-22b.
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class TltwNetPeerTests
    {
        [Test]
        public void Peer()
        {
            foreach (var item in Golden.Items("tltw_more", "net"))
            {
                var m = TltwNetData.Match(item);
                var cs = TltwRules.ClientState(m);
                Golden.Check(item, TltwNetData.TextJson(TltwRules.TextPart(cs)), "text", Tol.Exact);
                int j = 0;
                foreach (var p in item.Out.List("peers"))
                {
                    Golden.Check(item, TltwNetData.CsJson(TltwRules.PeerState(cs, p.Long("pid"))), "peers[" + j + "].peer", Tol.Exact);
                    j++;
                }
            }
        }
    }
}
