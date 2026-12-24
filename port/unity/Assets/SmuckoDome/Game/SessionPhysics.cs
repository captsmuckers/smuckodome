using System.Collections.Generic;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Game
{
    /// <summary>
    /// IPhysicsQuery over a GameSession's own PhysicsScene (port/PHASE2.md step 3 decision: one local physics scene per
    /// session), in Godot space with Godot layer masks (PhysicsLayers). Godot's intersect_ray / intersect_shape:
    /// rays report the nearest hit; a ray that starts inside a collider does not hit that collider (PhysX), which is
    /// also what excluding your own body did in GDScript. Triggers are ignored. No allocations per call.
    /// </summary>
    public sealed class SessionPhysics : IPhysicsQuery
    {
        readonly PhysicsScene _scene;
        readonly RaycastHit[] _hits = new RaycastHit[32];
        readonly Collider[] _cols = new Collider[64];
        readonly List<ShapeHit> _shapeOut = new List<ShapeHit>();
        readonly HashSet<Rigidbody> _seen = new HashSet<Rigidbody>();

        public SessionPhysics(PhysicsScene scene)
        {
            _scene = scene;
        }

        static EntityBase? EntityOf(Collider c) => c.attachedRigidbody != null ? c.attachedRigidbody.GetComponent<EntityBase>() : null;

        static bool Excluded(EntityBase? e, IReadOnlyList<int>? ex)
        {
            if (e == null || ex == null)
                return false;
            for (int i = 0; i < ex.Count; i++)
                if (ex[i] == e.Eid)
                    return true;
            return false;
        }

        public RayHit? Ray(Vec3 from, Vec3 to, uint godotMask, IReadOnlyList<int>? excludeEids = null)
        {
            var a = from.ToUnity();
            var d = to.ToUnity() - a;
            float len = d.magnitude;
            if (len < 1e-6f)
                return null;
            int n = _scene.Raycast(a, d / len, _hits, len, PhysicsLayers.UnityMaskOf(godotMask), QueryTriggerInteraction.Ignore);
            int best = -1;
            for (int i = 0; i < n; i++)
            {
                if (Excluded(EntityOf(_hits[i].collider), excludeEids))
                    continue;
                if (best < 0 || _hits[i].distance < _hits[best].distance)
                    best = i;
            }
            if (best < 0)
                return null;
            var h = _hits[best];
            var ent = EntityOf(h.collider);
            return new RayHit { Position = h.point.ToGd(), Normal = h.normal.ToGd(), Entity = ent,
                Slippery = (ent == null && h.collider.GetComponent<World.SlipperyGround>() != null) || (ent is Entities.KinematicBody kb && kb.Slippery) };
        }

        /// <summary>A sphere swept from <paramref name="from"/> along unit <paramref name="dir"/> (Godot SpringArm3D's
        /// cast): the distance to the first hit outside the excluded entities, or <paramref name="maxDist"/>.
        /// <paramref name="skipPuppets"/>: a client's puppets are not hit (Godot make_puppet: collision_layer 0, so the
        /// orbit camera's arm passes other players, props and vehicles). A sweep doesn't report a collider it starts
        /// inside (Unity: distance 0, and a ray from inside a box misses it), so a ray from the far end back toward
        /// <paramref name="from"/> finds any wall face between them as well.</summary>
        public float SphereCast(Vec3 from, Vec3 dir, float radius, float maxDist, uint godotMask, IReadOnlyList<int>? excludeEids = null,
            bool skipPuppets = false, bool skipSmallMovers = false)
        {
            int mask = PhysicsLayers.UnityMaskOf(godotMask);
            var o = from.ToUnity();
            var d = dir.ToUnity();
            float best = maxDist;
            int n = _scene.SphereCast(o, radius, d, _hits, maxDist, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var e = EntityOf(_hits[i].collider);
                if (Excluded(e, excludeEids) || (skipPuppets && e != null && e.Puppet) || (skipSmallMovers && SmallMover(_hits[i].collider)))
                    continue;
                if (_hits[i].distance > 0f && _hits[i].distance < best)
                    best = _hits[i].distance;
            }
            n = _scene.Raycast(o + d * maxDist, -d, _hits, maxDist, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var e = EntityOf(_hits[i].collider);
                if (Excluded(e, excludeEids) || (skipPuppets && e != null && e.Puppet) || (skipSmallMovers && SmallMover(_hits[i].collider)))
                    continue;
                best = Mathf.Min(best, Mathf.Max(0f, maxDist - _hits[i].distance));
            }
            return best;
        }

        /// <summary>Loose and small (a bee, a ball, thrown food): it flies past the lens and doesn't push the view. A door, a truck, a crate as big as a body do.</summary>
        static bool SmallMover(Collider c) => c != null && c.attachedRigidbody != null && c.bounds.size.sqrMagnitude < 1.3f * 1.3f;

        /// <summary>Is anything (outside the excluded entities) overlapping this box? (cast_motion's "starts inside").</summary>
        public bool OverlapBox(Vec3 center, Vec3 halfExtents, Quat rot, uint godotMask, IReadOnlyList<int>? excludeEids = null)
        {
            int n = _scene.OverlapBox(center.ToUnity(), halfExtents.ToUnitySize(), _cols, rot.ToUnity(), PhysicsLayers.UnityMaskOf(godotMask), QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (!Excluded(EntityOf(_cols[i]), excludeEids))
                    return true;
            return false;
        }

        /// <summary>Is any of the world itself (no player, prop or vehicle) in this box?</summary>
        public bool WorldIn(Vector3 center, Vector3 half, Quaternion rot, uint godotMask)
        {
            int n = _scene.OverlapBox(center, half, _cols, rot, PhysicsLayers.UnityMaskOf(godotMask), QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (EntityOf(_cols[i]) == null)
                    return true;
            return false;
        }

        /// <summary>A box swept along <paramref name="motion"/> (Godot cast_motion): the safe fraction 0..1 of the motion
        /// (1 = nothing hit). Call <see cref="OverlapBox"/> first: a sweep doesn't report what it starts inside.</summary>
        public float BoxCast(Vec3 center, Vec3 halfExtents, Quat rot, Vec3 motion, uint godotMask, IReadOnlyList<int>? excludeEids = null)
        {
            float len = motion.Length();
            if (len < 1e-6f)
                return 1f;
            int n = _scene.BoxCast(center.ToUnity(), halfExtents.ToUnitySize(), (motion / len).ToUnity(), _hits, rot.ToUnity(), len,
                PhysicsLayers.UnityMaskOf(godotMask), QueryTriggerInteraction.Ignore);
            float best = len;
            for (int i = 0; i < n; i++)
            {
                if (Excluded(EntityOf(_hits[i].collider), excludeEids))
                    continue;
                if (_hits[i].distance < best)
                    best = _hits[i].distance;
            }
            return best / len;
        }

        public IReadOnlyList<ShapeHit> Capsule(Vec3 center, float radius, float height, uint godotMask, IReadOnlyList<int>? excludeEids = null, int max = 8)
        {
            _shapeOut.Clear();
            _seen.Clear();
            var c = center.ToUnity();
            float half = Mathf.Max(0f, height * 0.5f - radius);
            int n = _scene.OverlapCapsule(c + Vector3.up * half, c - Vector3.up * half, radius, _cols, PhysicsLayers.UnityMaskOf(godotMask), QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n && _shapeOut.Count < max; i++)
            {
                var col = _cols[i];
                var rb = col.attachedRigidbody;
                var e = EntityOf(col);
                if (Excluded(e, excludeEids))
                    continue;
                if (rb != null)
                {
                    if (!_seen.Add(rb))
                        continue;
                    _shapeOut.Add(new ShapeHit { Entity = e, IsRigid = true });   // (Godot: c is RigidBody3D, frozen or not)
                }
                else
                    _shapeOut.Add(new ShapeHit { Entity = null, IsRigid = false });
            }
            return _shapeOut;
        }
    }
}
