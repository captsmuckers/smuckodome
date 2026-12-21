using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Game.World
{
    /// <summary>One piece of duct tape (game.gd's Generic6DOFJoint3D with meta "tape" = [a.eid, b.eid], "pivot", "rest",
    /// "by", "strain", "load").</summary>
    public sealed class TapeJoint
    {
        public ConfigurableJoint? J;
        public EntityBase A = null!;
        public EntityBase B = null!;
        public int[] Ids = new int[2];
        /// <summary>Where the joint sits: the midpoint of the two centres when it was made (the joint's global_position).</summary>
        public Vec3 At;
        /// <summary>meta "pivot": the point on A nearest B (_attach_point), the cantilever's hinge.</summary>
        public Vec3 Pivot;
        /// <summary>meta "rest": B's rotation relative to A when taped.</summary>
        public Quat Rest;
        public int By;
        public double Strain;
        public double Load;
        public bool Dropped;
        public bool Has(int eid) => Ids[0] == eid || Ids[1] == eid;
    }

    /// <summary>
    /// S-TAPE-01 (port/PHASE4.md P4-S-TAPE-01): duct tape, scripts/game.gd:924-1066. Server only. GameSession owns one
    /// (GameSession.TapeSys) and forwards Tape / Untape / TapedTogether to it (the fx and the mode hooks stay there).
    /// A tape is a ConfigurableJoint on A connected to B (Godot Generic6DOFJoint3D): linear axes locked at the midpoint of
    /// the two centres, angular axes locked, or limited to +-flex degrees when the mode's TapeFlexDeg &gt; 0 (taped chains
    /// sag and wobble). Every taped body carries the "taped" meta (number of joints holding it). <see cref="Check"/> is
    /// game.gd _check_tape: with the mode's TapeSnapLoad &gt; 0, a body taped at ONE point is a cantilever, and if its
    /// weight plus what stands on it times the distance from the tape is more than the tape takes for TapeSnapTime, it
    /// snaps.
    /// TUNE (PhysX): <see cref="SolverIterations"/> on taped bodies (Jolt's joints need none; PGS lets a lightly built
    /// chain sag under a player). Rope (S-ROPE) keeps its own rigid tapes for now; it can move onto this later.
    /// </summary>
    public sealed class TapeSystem
    {
        readonly GameSession _g;
        readonly List<TapeJoint> _joints = new List<TapeJoint>();
        readonly List<TapeJoint> _live = new List<TapeJoint>();

        /// <summary>TUNE: PhysX value. Solver iterations given to a body while it is taped.</summary>
        public static int SolverIterations = 24;
        public static int SolverVelocityIterations = 8;

        public TapeSystem(GameSession g) { _g = g; }

        static long Taped(EntityBase e) => e.Meta.TryGetValue("taped", out var v) ? GdVar.Int(v) : 0L;

        /// <summary>game.gd:924-948 tape(a, b, by) without the fx and the mode hook: the joint and the metas. null = nothing
        /// taped (same body, or one is gone).</summary>
        public TapeJoint? Tape(EntityBase a, EntityBase b, double flexDeg, int by = 0)
        {
            if (a == null || b == null || ReferenceEquals(a, b) || !a.Valid || !b.Valid)
                return null;
            var at = (a.Position + b.Position) * 0.5f;
            var j = a.gameObject.AddComponent<ConfigurableJoint>();
            j.connectedBody = b.GetComponent<Rigidbody>();
            j.autoConfigureConnectedAnchor = false;
            var u = at.ToUnity();
            j.anchor = a.transform.InverseTransformPoint(u);
            j.connectedAnchor = b.transform.InverseTransformPoint(u);
            j.xMotion = ConfigurableJointMotion.Locked;
            j.yMotion = ConfigurableJointMotion.Locked;
            j.zMotion = ConfigurableJointMotion.Locked;
            var am = flexDeg > 0.0 ? ConfigurableJointMotion.Limited : ConfigurableJointMotion.Locked;
            j.angularXMotion = am;
            j.angularYMotion = am;
            j.angularZMotion = am;
            if (flexDeg > 0.0)
            {
                float f = (float)flexDeg;
                j.lowAngularXLimit = new SoftJointLimit { limit = -f };
                j.highAngularXLimit = new SoftJointLimit { limit = f };
                j.angularYLimit = new SoftJointLimit { limit = f };
                j.angularZLimit = new SoftJointLimit { limit = f };
            }
            j.enableCollision = false;
            foreach (var e in new[] { a, b })
            {
                var rb = e.GetComponent<Rigidbody>();
                rb.solverIterations = Math.Max(rb.solverIterations, SolverIterations);
                rb.solverVelocityIterations = Math.Max(rb.solverVelocityIterations, SolverVelocityIterations);
            }
            var t = new TapeJoint
            {
                J = j, A = a, B = b, Ids = new[] { a.Eid, b.Eid }, At = at, By = by,
                Pivot = AttachPoint(a, b.Position),
                Rest = Quat.Inverse(a.Rotation) * b.Rotation,
            };
            _joints.Add(t);
            a.Meta["taped"] = Taped(a) + 1;
            b.Meta["taped"] = Taped(b) + 1;
            return t;
        }

        /// <summary>game.gd:951-957 tape_joints: the live joints, in the order they were made.</summary>
        public List<TapeJoint> TapeJoints()
        {
            _live.Clear();
            for (int i = _joints.Count - 1; i >= 0; i--)
                if (_joints[i].Dropped || _joints[i].J == null)
                    _joints.RemoveAt(i);
            _live.AddRange(_joints);
            return new List<TapeJoint>(_live);
        }

        public int Count => TapeJoints().Count;

        /// <summary>game.gd:960-965 taped_together.</summary>
        public bool TapedTogether(EntityBase a, EntityBase b)
        {
            foreach (var j in TapeJoints())
                if (j.Has(a.Eid) && j.Has(b.Eid))
                    return true;
            return false;
        }

        /// <summary>game.gd:969-987 taped_group: every body taped to <paramref name="a"/>, directly or through others.</summary>
        public List<EntityBase> TapedGroup(EntityBase a)
        {
            var seen = new HashSet<int> { a.Eid };
            var todo = new List<int> { a.Eid };
            var outl = new List<EntityBase>();
            var joints = TapeJoints();
            while (todo.Count > 0)
            {
                int id = todo[todo.Count - 1];
                todo.RemoveAt(todo.Count - 1);
                foreach (var j in joints)
                {
                    if (!j.Has(id))
                        continue;
                    foreach (int o in j.Ids)
                    {
                        if (!seen.Add(o))
                            continue;
                        todo.Add(o);
                        if (_g.Entities.TryGetValue(o, out var n) && n is EntityBase nb && nb.Valid)
                            outl.Add(nb);
                    }
                }
            }
            return outl;
        }

        /// <summary>game.gd:990-995 _drop_joint.</summary>
        public void DropJoint(TapeJoint j)
        {
            if (j.Dropped)
                return;
            j.Dropped = true;
            foreach (int id in j.Ids)
                if (_g.Entities.TryGetValue(id, out var n) && n is EntityBase nb && nb.Valid)
                    nb.Meta["taped"] = Math.Max(0L, (nb.Meta.TryGetValue("taped", out var v) ? GdVar.Int(v) : 1L) - 1L);
            if (j.J != null)
                UnityEngine.Object.Destroy(j.J);
            j.J = null;
            _joints.Remove(j);
        }

        /// <summary>game.gd:999-1010 untape without the fx and the mode hook: every joint touching <paramref name="a"/>
        /// goes; "taped" = 0. Returns how many.</summary>
        public int Untape(EntityBase a)
        {
            int n = 0;
            foreach (var j in TapeJoints())
                if (j.Has(a.Eid))
                {
                    DropJoint(j);
                    n++;
                }
            a.Meta["taped"] = 0L;
            return n;
        }

        /// <summary>Despawn: the joints on a body that goes away (Godot drops them at the next _check_tape).</summary>
        public void Forget(EntityBase a)
        {
            foreach (var j in TapeJoints())
                if (j.Has(a.Eid))
                    DropJoint(j);
        }

        /// <summary>A new mode: no joints carry over.</summary>
        public void Clear() => _joints.Clear();

        /// <summary>game.gd:1014-1020 _attach_point: the point on <paramref name="a"/> (a box of data "size", if it has
        /// one) nearest <paramref name="toward"/>; else halfway.</summary>
        public static Vec3 AttachPoint(EntityBase a, Vec3 toward)
        {
            if (!(a is PropBody pb) || pb.Data == null || !pb.Data.TryGetValue("size", out var sv) || !(sv is System.Collections.IList sl) || sl.Count < 3)
                return Vec3.Lerp(a.Position, toward, 0.5f);
            var h = new Vec3((float)GdVar.Float(sl[0]), (float)GdVar.Float(sl[1]), (float)GdVar.Float(sl[2])) * 0.5f;
            var l = PlayerBody.ToLocal(a, toward);
            return PlayerBody.ToGlobal(a, Vec3.Clamp(l, -h, h));
        }

        static readonly List<int> _ex = new List<int> { 0 };

        /// <summary>game.gd:1025-1065 _check_tape (server, every play tick after the mode's): with
        /// <paramref name="snapLoad"/> &gt; 0, a joint whose first body is held at that one point only carries the moment
        /// (N m) of that body plus every unfrozen body of 10 kg+ within 5 m standing on it (a ray 1.3 m down hits it)
        /// about the pivot; above the load for longer than <paramref name="snapTime"/> s the tape snaps
        /// (<paramref name="onSnap"/>: a, b, the joint's spot, after it is dropped).</summary>
        public void Check(double dt, double snapLoad, double snapTime, Action<EntityBase, EntityBase, Vec3>? onSnap)
        {
            if (snapLoad <= 0.0)
                return;
            var joints = TapeJoints();
            var count = new Dictionary<int, int>();
            foreach (var j in joints)
                foreach (int id in j.Ids)
                    count[id] = (count.TryGetValue(id, out var c) ? c : 0) + 1;
            foreach (var j in joints)
            {
                var a = j.A;
                var b = j.B;
                if (a == null || b == null || !a.Valid || !b.Valid || !_g.Entities.ContainsKey(a.Eid) || !_g.Entities.ContainsKey(b.Eid))
                {
                    DropJoint(j);
                    continue;
                }
                if (a.Freeze || (count.TryGetValue(a.Eid, out var na) ? na : 0) >= 2)
                {
                    j.Strain = 0.0;
                    continue;
                }
                var hp = new Vec2(j.Pivot.X, j.Pivot.Z);
                double moment = a.Mass * 9.8 * Vec2.Distance(hp, new Vec2(a.Position.X, a.Position.Z));
                foreach (var kv in _g.Entities)
                {
                    if (!(kv.Value is EntityBase n) || !n.Valid || ReferenceEquals(n, a) || n.Freeze || n.Kind == "kinematic" || n.Mass < 10.0f)
                        continue;
                    if (n.GetComponent<Rigidbody>().isKinematic)
                        continue;
                    if (Vec3.Distance(n.Position, a.Position) > 5.0f)
                        continue;
                    _ex[0] = n.Eid;
                    var hit = _g.Physics.Ray(n.Position, n.Position - Vec3.UnitY * 1.3f, 0xFFFFFFFFu, _ex);
                    if (hit != null && ReferenceEquals(hit.Value.Entity, a))
                        moment += n.Mass * 9.8 * Vec2.Distance(hp, new Vec2(n.Position.X, n.Position.Z));
                }
                j.Load = moment;
                j.Strain = moment > snapLoad ? j.Strain + dt : Math.Max(0.0, j.Strain - dt);
                if (j.Strain > snapTime)
                {
                    DropJoint(j);
                    onSnap?.Invoke(a, b, j.At);
                }
            }
        }
    }
}
