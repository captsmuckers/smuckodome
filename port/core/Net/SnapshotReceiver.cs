using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Core.Net
{
    /// <summary>A client's snapshot follower (player.gd / prop.gd / kinematic.gd / vehicle.gd with puppet = true).
    /// Godot space. The Unity entity implements it over its Rigidbody (kinematic on clients).</summary>
    public interface IPuppet
    {
        /// <summary><c>puppet</c> (game.gd:824 checks it before a jump).</summary>
        bool IsPuppet { get; }
        /// <summary><c>global_position</c>: the physics pose (not the drawn one).</summary>
        Vec3 Position { get; set; }
        /// <summary><c>global_basis.get_rotation_quaternion()</c>.</summary>
        Quat Rotation { get; set; }
        /// <summary><c>_tgt_pos</c> (player.gd:235).</summary>
        Vec3 TgtPos { get; set; }
        /// <summary><c>_tgt_rot</c> (player.gd:236).</summary>
        Quat TgtRot { get; set; }
        /// <summary><c>net_flags</c>.</summary>
        int NetFlags { get; set; }
        /// <summary><c>reset_physics_interpolation()</c>: draw it where it is now, no slide from the old pose.</summary>
        void ResetInterpolation();
    }

    /// <summary>
    /// Client side of the snapshots, scripts/game.gd:778-827: <c>_c_snap</c> (teleport over 8 m, else a ramp of the
    /// target from the old target to the new one over one snapshot interval), <c>_apply_ramps</c> and
    /// <c>_apply_jumps</c>; and the puppets' own follow step (<see cref="Follow"/>, player.gd:304-307,
    /// prop.gd:215-218, kinematic.gd:51-54, vehicle.gd:421-424). This is the port's interpolation buffer: Godot's
    /// Interp helper (scripts/interp.gd) is render-rate interpolation between physics ticks, which Unity's
    /// Rigidbody interpolation does (CONVENTIONS "Interpolation").
    /// NEW: a per-entity server tick drops rows older than the newest one applied (Godot dropped stale packets per
    /// ENet channel instead, game.gd:781 unreliable_ordered).
    /// Checked against golden/snap/recv.
    /// </summary>
    public sealed class SnapshotReceiver
    {
        /// <summary>game.gd:805 _jumps (eid -&gt; true), in insertion order.</summary>
        readonly GdDict<int, bool> _jumps = new GdDict<int, bool>();

        /// <summary>game.gd:806 _ramps: eid -&gt; [from pos, from rot, to pos, to rot, progress].</summary>
        public sealed class Ramp
        {
            public Vec3 FromPos;
            public Quat FromRot;
            public Vec3 ToPos;
            public Quat ToRot;
            public double K;
        }

        readonly GdDict<int, Ramp> _ramps = new GdDict<int, Ramp>();
        readonly Dictionary<int, uint> _lastTick = new Dictionary<int, uint>();
        readonly Func<int, IPuppet?> _entity;

        /// <param name="entity">game.gd `entities.get(id)`: the entity, or null (not spawned yet / gone).</param>
        public SnapshotReceiver(Func<int, IPuppet?> entity)
        {
            _entity = entity;
        }

        public bool HasJumps => !_jumps.IsEmpty;
        public bool HasRamps => !_ramps.IsEmpty;
        public List<int> JumpIds() => _jumps.Keys();
        public List<int> RampIds() => _ramps.Keys();
        public Ramp RampOf(int eid) => _ramps[eid];

        /// <summary>A mode load or a despawn: forget the entity's tick (ids are never reused within a session, but
        /// a mode load restarts nothing on the server's id counter either; this only keeps the table small).</summary>
        public void Forget(int eid)
        {
            _lastTick.Remove(eid);
            _ramps.Remove(eid);
            _jumps.Remove(eid);
        }

        /// <summary>Everything gone (game.gd:217 entities.clear()).</summary>
        public void Clear()
        {
            _lastTick.Clear();
            _ramps.Clear();
            _jumps.Clear();
        }

        /// <summary>NEW: the per-entity stale check. False = an older (or the same) tick was already applied for this
        /// entity: skip the row.</summary>
        public bool Fresh(int eid, uint tick)
        {
            if (_lastTick.TryGetValue(eid, out uint t) && (int)(tick - t) <= 0)
                return false;
            _lastTick[eid] = tick;
            return true;
        }

        /// <summary>One snapshot packet: the stale check, then game.gd:782-799 _c_snap for each row.</summary>
        public void Apply(uint tick, IReadOnlyList<SnapRow> rows)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                var n = _entity(r.Eid);
                if (n == null)
                    continue;   // (not spawned here yet: the tick is not remembered, the next row still lands)
                if (!Fresh(r.Eid, tick))
                    continue;
                ApplyRow(n, r);
            }
        }

        /// <summary>game.gd:784-799, one row (no tick check: the golden tests drive it directly).</summary>
        public void ApplyRow(IPuppet n, SnapRow row)
        {
            var p = row.Position;
            var q = row.Rotation.NormalizedGd();
            if (n.Position.DistanceSquaredTo(p) > SnapshotRules.Jump * SnapshotRules.Jump)
            {
                _jumps[row.Eid] = true;   // a teleport (respawn, round reset, unstuck): jump there, don't slide
                _ramps.Remove(row.Eid);
                NetApply(n, p, q, row.Flags);
            }
            else
            {
                var fp = n.TgtPos;
                var fq = n.TgtRot;
                NetApply(n, p, q, row.Flags);
                n.TgtPos = fp;
                n.TgtRot = fq;
                _ramps[row.Eid] = new Ramp { FromPos = fp, FromRot = fq, ToPos = p, ToRot = q, K = 0.0 };
            }
        }

        /// <summary>player.gd:290-293 net_apply (the same in prop.gd:205, kinematic.gd:38, vehicle.gd:286).</summary>
        static void NetApply(IPuppet n, Vec3 p, Quat q, int fl)
        {
            n.TgtPos = p;
            n.TgtRot = q;
            n.NetFlags = fl;
        }

        /// <summary>The start of every client physics tick (game.gd:356-359): jumps, then ramps.</summary>
        public void TickBegin(double dt)
        {
            if (!_jumps.IsEmpty)
                ApplyJumps();
            if (!_ramps.IsEmpty)
                ApplyRamps(dt);
        }

        readonly List<int> _keys = new List<int>();

        /// <summary>game.gd:807-818 _apply_ramps.</summary>
        public void ApplyRamps(double dt)
        {
            _keys.Clear();
            foreach (var kv in _ramps)
                _keys.Add(kv.Key);
            for (int i = 0; i < _keys.Count; i++)
            {
                int id = _keys[i];
                var n = _entity(id);
                var r = _ramps[id];
                r.K = Math.Min(1.0, r.K + dt / SnapshotRules.Interval);
                if (n == null)
                {
                    _ramps.Remove(id);
                    continue;
                }
                n.TgtPos = r.FromPos.Lerp(r.ToPos, r.K);
                n.TgtRot = r.FromRot.SlerpGd(r.ToRot, r.K);
                if (r.K >= 1.0)
                    _ramps.Remove(id);
            }
        }

        /// <summary>game.gd:821-827 _apply_jumps.</summary>
        public void ApplyJumps()
        {
            foreach (var kv in _jumps)
            {
                var n = _entity(kv.Key);
                if (n != null && n.IsPuppet)
                {
                    n.Position = n.TgtPos;
                    n.Rotation = n.TgtRot;
                    n.ResetInterpolation();
                }
            }
            _jumps.Clear();
        }

        /// <summary>A puppet's own physics step (player.gd:305-307, rate 18; prop.gd:216-218, 18; kinematic.gd:52-54 and
        /// vehicle.gd:422-424, 20): ease the pose toward the target.</summary>
        public static void Follow(IPuppet n, double rate, double dt)
        {
            double a = 1.0 - Math.Exp(-rate * dt);
            n.Position = n.Position.Lerp(n.TgtPos, a);
            n.Rotation = n.Rotation.SlerpGd(n.TgtRot, a);
        }
    }
}
