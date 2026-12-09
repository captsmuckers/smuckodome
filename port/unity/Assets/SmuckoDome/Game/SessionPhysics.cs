using System.Collections.Generic;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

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

        /// <summary>Godot's default surface for static bodies (StaticBody3D with no material: friction 1.0, bounce 0).
        /// Unity's built-in default is 0.6: every static collider the port builds uses this one (the level builder,
        /// lab platforms).</summary>
        public static readonly PhysicsMaterial StaticDefault = new PhysicsMaterial("godot_static")
        {
            dynamicFriction = 1f,
            staticFriction = 1f,
            bounciness = 0f,
            frictionCombine = PhysicsMaterialCombine.Average,
            bounceCombine = PhysicsMaterialCombine.Average,
        };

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
            return new RayHit { Position = h.point.ToGd(), Normal = h.normal.ToGd(), Entity = EntityOf(h.collider) };
        }

        /// <summary>A sphere swept from <paramref name="from"/> along unit <paramref name="dir"/> (Godot SpringArm3D's
        /// cast): the distance to the first hit outside the excluded entities, or <paramref name="maxDist"/>.</summary>
        public float SphereCast(Vec3 from, Vec3 dir, float radius, float maxDist, uint godotMask, IReadOnlyList<int>? excludeEids = null)
        {
            int n = _scene.SphereCast(from.ToUnity(), radius, dir.ToUnity(), _hits, maxDist, PhysicsLayers.UnityMaskOf(godotMask), QueryTriggerInteraction.Ignore);
            float best = maxDist;
            for (int i = 0; i < n; i++)
            {
                if (Excluded(EntityOf(_hits[i].collider), excludeEids))
                    continue;
                if (_hits[i].distance > 0f && _hits[i].distance < best)
                    best = _hits[i].distance;
            }
            return best;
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
