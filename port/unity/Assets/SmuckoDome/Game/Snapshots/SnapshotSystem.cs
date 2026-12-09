using System;
using System.Collections.Generic;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Entities;

namespace SmuckoDome.Game.Snapshots
{
    /// <summary>
    /// Entity replication, a straight port of scripts/game.gd so behaviour is unchanged (Claude, phase 2):
    /// <list type="bullet">
    /// <item>Spawn / despawn reliable, with a spawn log replayed to late joiners (game.gd:240-298, 55).</item>
    /// <item>Snapshots at 30 Hz (SNAP_INTERVAL, game.gd:47), unreliable-ordered: per entity id, position, rotation and
    /// net_flags; entities that moved less than 2 mm and turned less than |dot| 0.99999 are skipped, except a full
    /// refresh every 30th snapshot (game.gd:712-757); chunks of 32 entities per packet (SNAP_CHUNK) or fewer if the
    /// transport MTU needs it.</item>
    /// <item>Interest zones when the mode turns NetZones on (the yard / casino): one stream per zone (game.gd:731-770).</item>
    /// <item>Client: a snapshot more than 8 m away is a teleport (SNAP_JUMP, game.gd:778-794, applied at the next physics
    /// tick, no slide); otherwise the target ramps from the old to the new pose over one snapshot interval
    /// (game.gd:806-819) and the puppet follows it with exp(-18 dt) smoothing (prop.gd:217-221).</item>
    /// </list>
    /// Uses INetFacade only. FishNet NetworkTransform is NOT used for these entities (it would change the timing,
    /// thresholds and zones); FishNet's own objects are only the session and, in prediction modes, the local player.
    /// </summary>
    public interface ISnapshotSystem
    {
        /// <summary>Server, every physics tick: sends when the 30 Hz timer fires.</summary>
        void ServerTick(double dt);
        /// <summary>game.gd:774 snap_refresh: resend everything next time (someone changed zone).</summary>
        void Refresh();
        /// <summary>Client, every physics tick: apply pending teleports and ramps.</summary>
        void ClientTick(double dt);
    }

    // SnapshotRow and SnapshotRules moved to port/core/Net (SnapRow, SnapshotRules) in phase 2, with the engine-free
    // sender (SnapshotSender), receiver (SnapshotReceiver), wire format (SnapshotCodec) and interest zones
    // (InterestZones). The Unity SnapshotSystem is a thin adapter over those: port/PHASE2.md "Snapshots".
}
