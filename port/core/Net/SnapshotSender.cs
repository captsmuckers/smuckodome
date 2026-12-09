using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Core.Net
{
    /// <summary>The snapshot numbers of scripts/game.gd (port/PHASE2.md "Snapshots").</summary>
    public static class SnapshotRules
    {
        /// <summary>game.gd:47 SNAP_INTERVAL (30 Hz).</summary>
        public const double Interval = 1.0 / 30.0;
        /// <summary>game.gd:48 HUD_INTERVAL.</summary>
        public const double HudInterval = 0.2;
        /// <summary>game.gd:712 SNAP_CHUNK: entities per packet (32 * 36 bytes + overhead &lt; 1392).</summary>
        public const int Chunk = 32;
        /// <summary>game.gd:713 SNAP_FULL_EVERY: snapshots between full refreshes.</summary>
        public const int FullEvery = 30;
        /// <summary>game.gd:778 SNAP_JUMP: metres between a puppet and its snapshot that count as a teleport.</summary>
        public const double Jump = 8.0;
        /// <summary>game.gd:733 distance_squared_to &lt; 0.000004 (2 mm): did not move.</summary>
        public const double MoveEpsSq = 0.000004;
        /// <summary>game.gd:734 absf(dot) &gt; 0.99999: did not turn.</summary>
        public const double RotDot = 0.99999;
        /// <summary>player.gd:305 / prop.gd:216: a puppet follows its target with 1 - exp(-18 dt).</summary>
        public const double FollowBody = 18.0;
        /// <summary>kinematic.gd:53 / vehicle.gd:422: kinematic bodies and vehicles follow with 1 - exp(-20 dt).</summary>
        public const double FollowKinematic = 20.0;
        /// <summary>Wire size of one row: eid (int32), 3 + 4 floats, flags (int32) (game.gd:712 "36 bytes").</summary>
        public const int RowBytes = 36;
    }

    /// <summary>One snapshot row (game.gd:742-744): entity id, position, rotation, net_flags. Godot space.</summary>
    public struct SnapRow
    {
        public int Eid;
        public Vec3 Position;
        public Quat Rotation;
        public int Flags;

        public SnapRow(int eid, Vec3 position, Quat rotation, int flags)
        {
            Eid = eid;
            Position = position;
            Rotation = rotation;
            Flags = flags;
        }
    }

    /// <summary>What the server knows about one entity at snapshot time (one element of game.gd's `entities`, in
    /// that dictionary's order). Zone is <c>mode.net_zone(n)</c> when the mode has net_zones on, else "".</summary>
    public struct SnapEntity
    {
        public int Eid;
        /// <summary><c>n.net_sync</c> (player.gd:121): false = never sent (still counts as existing for the prune).</summary>
        public bool NetSync;
        /// <summary><c>global_transform.origin</c>.</summary>
        public Vec3 Position;
        /// <summary><c>global_transform.basis.get_rotation_quaternion()</c>.</summary>
        public Quat Rotation;
        public int Flags;
        public string Zone;

        public SnapEntity(int eid, bool netSync, Vec3 position, Quat rotation, int flags, string zone = "")
        {
            Eid = eid;
            NetSync = netSync;
            Position = position;
            Rotation = rotation;
            Flags = flags;
            Zone = zone;
        }
    }

    /// <summary>One snapshot packet's rows (game.gd's [ids, f, fl] triple). Rented from and returned to the sender's
    /// pool: the caller encodes it, then calls <see cref="SnapshotSender.Recycle"/>.</summary>
    public sealed class SnapChunk
    {
        public string Zone = "";
        public readonly List<SnapRow> Rows = new List<SnapRow>(SnapshotRules.Chunk);
    }

    /// <summary>
    /// Server side of the snapshots: scripts/game.gd:714-757 <c>_send_snapshot</c> (which bodies go, the skip rule,
    /// the full refresh every 30th, the per-zone buckets and the 32-row chunks) and :774-775 <c>snap_refresh</c>.
    /// Who receives a zone's chunk is <see cref="InterestZones.Receives"/> (game.gd:760-769 <c>_snap_out</c>).
    /// Checked against golden/snap/send (tools/port_export/snap.gd).
    /// </summary>
    public sealed class SnapshotSender
    {
        struct Last
        {
            public Vec3 Pos;
            public Quat Rot;
            public int Flags;
        }

        /// <summary>game.gd:714 _snap_last: id -&gt; what was last sent.</summary>
        readonly GdDict<int, Last> _last = new GdDict<int, Last>();
        /// <summary>game.gd:715 _snap_n.</summary>
        public int SnapN { get; private set; }

        readonly GdDict<string, SnapChunk> _buckets = new GdDict<string, SnapChunk>();
        readonly Stack<SnapChunk> _pool = new Stack<SnapChunk>();
        readonly HashSet<int> _alive = new HashSet<int>();
        readonly List<int> _prune = new List<int>();

        /// <summary>The ids currently remembered as sent (labs and tests).</summary>
        public List<int> Remembered() => _last.Keys();

        /// <summary>game.gd:774-775 snap_refresh: resend everything next time.</summary>
        public void Refresh() => _last.Clear();

        /// <summary>Forget everything (a mode load: game.gd:217 entities.clear(); the GDScript kept _snap_last, whose
        /// stale ids are then pruned at the next full refresh; clearing it at once sends the same rows).</summary>
        public void Reset()
        {
            _last.Clear();
        }

        /// <summary>Give a chunk back after it was encoded.</summary>
        public void Recycle(SnapChunk c)
        {
            c.Rows.Clear();
            c.Zone = "";
            _pool.Push(c);
        }

        SnapChunk Rent(string zone)
        {
            var c = _pool.Count > 0 ? _pool.Pop() : new SnapChunk();
            c.Zone = zone;
            return c;
        }

        /// <summary>
        /// game.gd:718-757: one 30 Hz snapshot. <paramref name="entities"/> in game.gd `entities` order;
        /// <paramref name="zoned"/> = <c>mode.net_zones</c>. Every chunk to send is passed to <paramref name="output"/>
        /// in the GDScript's order (a bucket that reaches 32 rows at once, then the rest by zone, first seen first).
        /// <paramref name="chunk"/>: rows per packet, min(32, SnapshotCodec.RowsFor(mtu)) (PHASE2 1.5); 32 = game.gd.
        /// </summary>
        public void Send(IReadOnlyList<SnapEntity> entities, bool zoned, Action<SnapChunk> output, int chunk = SnapshotRules.Chunk)
        {
            if (chunk < 1 || chunk > SnapshotRules.Chunk) throw new ArgumentOutOfRangeException(nameof(chunk));
            SnapN += 1;
            bool full = SnapN % SnapshotRules.FullEvery == 0;
            _buckets.Clear();
            for (int i = 0; i < entities.Count; i++)
            {
                var n = entities[i];
                if (!n.NetSync)
                    continue;
                var origin = n.Position;
                var q = n.Rotation;
                if (!full && _last.TryGetValue(n.Eid, out var last))
                {
                    if (last.Flags == n.Flags && last.Pos.DistanceSquaredTo(origin) < SnapshotRules.MoveEpsSq
                        && Math.Abs(last.Rot.DotGd(q)) > SnapshotRules.RotDot)
                        continue;
                }
                _last[n.Eid] = new Last { Pos = origin, Rot = q, Flags = n.Flags };
                string z = zoned ? (n.Zone ?? "") : "";
                if (!_buckets.TryGetValue(z, out var b))
                    b = Rent(z);
                b.Rows.Add(new SnapRow(n.Eid, origin, q, n.Flags));
                if (b.Rows.Count >= chunk)
                {
                    output(b);
                    _buckets[z] = Rent(z);
                }
                else
                    _buckets[z] = b;
            }
            foreach (var kv in _buckets)
            {
                if (kv.Value.Rows.Count > 0)
                    output(kv.Value);
                else
                    Recycle(kv.Value);
            }
            _buckets.Clear();
            if (full)
            {
                _alive.Clear();
                for (int i = 0; i < entities.Count; i++)
                    _alive.Add(entities[i].Eid);
                _prune.Clear();
                foreach (var kv in _last)
                    if (!_alive.Contains(kv.Key))
                        _prune.Add(kv.Key);
                for (int i = 0; i < _prune.Count; i++)
                    _last.Remove(_prune[i]);
            }
        }
    }
}
