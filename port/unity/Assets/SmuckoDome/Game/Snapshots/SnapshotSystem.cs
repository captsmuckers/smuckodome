using System;
using System.Collections.Generic;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Entities;
using SmuckoDome.Net;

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

    /// <summary>
    /// <see cref="ISnapshotSystem"/> over Core's SnapshotSender / SnapshotReceiver / SnapshotMsg / InterestZones
    /// (port/PHASE2.md 1.5). Server: the 30 Hz accumulator of game.gd:393-396, then game.gd:718-770 through the
    /// sender, each chunk to its zone's recipients (peer 1 never gets one). Client: the per-entity stale drop and
    /// game.gd:784-827 through the receiver; GameSession calls <see cref="ClientTick"/> at the start of every tick and
    /// each puppet follows in its own Step.
    /// </summary>
    public sealed class SnapshotSystem : ISnapshotSystem, IDisposable
    {
        readonly INetFacade _net;
        readonly SnapshotSender _sender = new SnapshotSender();
        readonly SnapshotReceiver _receiver;
        readonly Action<List<SnapEntity>> _collect;
        readonly Func<bool> _zoned;
        readonly Func<int, string> _peerZone;
        readonly Func<int, bool> _connected;
        readonly List<SnapEntity> _list = new List<SnapEntity>();
        readonly List<int> _rec = new List<int>();
        readonly HashSet<int> _recSet = new HashSet<int>();
        readonly Func<int, bool> _isRecipient;
        readonly SnapshotMsg _msg = new SnapshotMsg();
        readonly Action<SnapChunk> _out;
        readonly IDisposable? _sub;
        double _snapT;

        /// <summary>Client: every snapshot as it arrives, before it is applied (labs and tests).</summary>
        public event Action<SnapshotMsg>? Arrived;
        /// <summary>Server: snapshots sent so far (game.gd:715 _snap_n).</summary>
        public int SnapN => _sender.SnapN;
        public SnapshotReceiver Receiver => _receiver;
        /// <summary>Rows per packet: min(32, what fits in the transport MTU) (game.gd:708-712).</summary>
        public int ChunkRows { get; }

        /// <param name="collect">Fill the list with every entity in game.gd `entities` order (server).</param>
        /// <param name="puppet">entities.get(eid) as a puppet, or null (client).</param>
        public SnapshotSystem(INetFacade net, Action<List<SnapEntity>> collect, Func<bool> zoned, Func<int, string> peerZone,
            Func<int, bool> connected, Func<int, IPuppet?> puppet)
        {
            _net = net;
            _collect = collect;
            _zoned = zoned;
            _peerZone = peerZone;
            _connected = connected;
            _receiver = new SnapshotReceiver(puppet);
            _isRecipient = pid => _recSet.Contains(pid);
            _out = Output;
            ChunkRows = SnapshotCodec.RowsFor(net.UnreliableMtu);
            if (ChunkRows < SnapshotRules.Chunk)
                UnityEngine.Debug.LogWarning("SnapshotSystem: the transport MTU fits only " + ChunkRows
                    + " rows but Core's SnapshotSender always chunks at " + SnapshotRules.Chunk + " (packets will fragment)");
            if (!net.IsServer)
                _sub = net.OnClient<SnapshotMsg>(OnSnapshot);
        }

        public void Dispose() => _sub?.Dispose();

        /// <summary>Server, every tick after the mode's tick (game.gd:393-396).</summary>
        public void ServerTick(double dt)
        {
            _snapT += dt;
            if (_snapT >= SnapshotRules.Interval)
            {
                _snapT = 0.0;
                Send();
            }
        }

        void Send()
        {
            _list.Clear();
            _collect(_list);
            _sender.Send(_list, _zoned(), _out);
        }

        /// <summary>One chunk: game.gd:760-770 _snap_out (recipients by zone) + :781-782 the send.</summary>
        void Output(SnapChunk chunk)
        {
            InterestZones.Recipients(chunk.Zone, _net.Audience, _connected, _peerZone, _rec);
            if (_rec.Count > 0)
            {
                _recSet.Clear();
                for (int i = 0; i < _rec.Count; i++)
                    _recSet.Add(_rec[i]);
                _msg.Tick = _net.Tick;
                _msg.Rows.Clear();
                _msg.Rows.AddRange(chunk.Rows);
                _net.ToSome(_isRecipient, _msg, Delivery.Unreliable);
            }
            _sender.Recycle(chunk);
        }

        /// <summary>game.gd:774-775 snap_refresh.</summary>
        public void Refresh() => _sender.Refresh();

        /// <summary>A mode load (game.gd:217 entities.clear()): both sides forget.</summary>
        public void Reset()
        {
            _sender.Reset();
            _receiver.Clear();
            _snapT = 0.0;
        }

        /// <summary>Client: a despawn (game.gd:290-298).</summary>
        public void Forget(int eid) => _receiver.Forget(eid);

        /// <summary>Client, the start of every tick (game.gd:355-359): jumps, then ramps.</summary>
        public void ClientTick(double dt) => _receiver.TickBegin(dt);

        void OnSnapshot(SnapshotMsg m)
        {
            Arrived?.Invoke(m);
            _receiver.Apply(m.Tick, m.Rows);
        }
    }

    // SnapshotRow and SnapshotRules moved to port/core/Net (SnapRow, SnapshotRules) in phase 2, with the engine-free
    // sender (SnapshotSender), receiver (SnapshotReceiver), wire format (SnapshotCodec) and interest zones
    // (InterestZones). The Unity SnapshotSystem is a thin adapter over those: port/PHASE2.md "Snapshots".
}
