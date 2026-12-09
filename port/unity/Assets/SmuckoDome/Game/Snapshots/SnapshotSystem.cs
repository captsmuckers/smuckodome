using System;
using System.Collections.Generic;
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

    /// <summary>One snapshot row on the wire: id, pos (3 floats), quat (4 floats), flags (game.gd:745-747).</summary>
    public struct SnapshotRow
    {
        public int Eid;
        public System.Numerics.Vector3 Position;
        public System.Numerics.Quaternion Rotation;
        public int Flags;
    }

    public static class SnapshotRules
    {
        public const double Interval = 1.0 / 30.0;   // game.gd:47
        public const double HudInterval = 0.2;       // game.gd:48
        public const int Chunk = 32;                 // game.gd:712
        public const int FullEvery = 30;             // game.gd:713
        public const double Jump = 8.0;              // game.gd:778
        public const double MoveEpsSq = 0.000004;    // game.gd:741
        public const double RotDot = 0.99999;        // game.gd:742
    }
}
