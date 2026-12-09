using System.Collections.Generic;

namespace SmuckoDome.Core.Net
{
    /// <summary>
    /// Interest areas for snapshots (mode.gd:57-68 net_zones / net_zone / peer_zone; the only zoned mode is the yard,
    /// lobby.gd:72 and :1028-1034, through scripts/lobby/casino_area.gd:551-566). "" means everywhere (a body) or
    /// everything (a peer: a spectator). Checked against golden/snap/zones.
    /// </summary>
    public static class InterestZones
    {
        public const string Casino = "casino";
        public const string Yard = "yard";

        /// <summary>casino_area.gd:551-560 zone_of_entity. <paramref name="metaZone"/> = the entity's meta "zone" (null =
        /// no such meta), <paramref name="dataZone"/> = its spawn data "zone" (null = none).
        /// <paramref name="inCasino"/> = the server's casino zone set (CasinoArea.zones).</summary>
        public static string ZoneOfEntity(bool isPlayer, int peerId, string? metaZone, string? dataZone, ICollection<int> inCasino)
        {
            if (isPlayer)
                return inCasino.Contains(peerId) ? Casino : Yard;
            if (metaZone != null)
                return metaZone;
            if (dataZone == Casino)
                return Casino;
            return Yard;
        }

        /// <summary>casino_area.gd:563-566 zone_of_peer: "" for a peer with no body (a spectator: everything).</summary>
        public static string ZoneOfPeer(int pid, bool hasBody, ICollection<int> inCasino)
        {
            if (!hasBody)
                return "";
            return inCasino.Contains(pid) ? Casino : Yard;
        }

        /// <summary>game.gd:760-769 _snap_out: does a peer in <paramref name="peerZone"/> get zone <paramref name="zone"/>'s
        /// chunk? Zone "" goes to everyone (game.gd:761-763, through _bcast); otherwise a peer with no zone or the
        /// same zone.</summary>
        public static bool Receives(string peerZone, string zone) => zone == "" || peerZone == "" || peerZone == zone;

        /// <summary>game.gd:760-769 + :1113-1117: the peers that get one chunk of zone <paramref name="zone"/>.
        /// <paramref name="audience"/> = Net.audience() (players then spectators, net.gd:372-373); peer 1 (the server's
        /// own player) never gets a packet; <paramref name="connected"/> = multiplayer.get_peers().has(pid).
        /// Fills <paramref name="into"/> (cleared first) in audience order.</summary>
        public static void Recipients(string zone, IReadOnlyList<int> audience, System.Func<int, bool> connected,
            System.Func<int, string> peerZone, List<int> into)
        {
            into.Clear();
            for (int i = 0; i < audience.Count; i++)
            {
                int pid = audience[i];
                if (pid == 1 || !connected(pid))
                    continue;
                if (zone == "" || Receives(peerZone(pid), zone))
                    into.Add(pid);
            }
        }
    }
}
