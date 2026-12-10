using System.Collections.Generic;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// The player's collider swap (card S-FW, first used by Prop Hunt, games/prop_hunt/game.gd:949-1025): a convex hull from
    /// a point list (the disguise shape) in place of the capsule, and back; and the axis lock (Godot axis_lock_angular_xyz:
    /// no turning at all, which _upright then leaves alone). Server and client alike; the kinematic mover keeps its capsule
    /// (TODO-L2: hull for "kin" bodies).
    /// </summary>
    public sealed partial class PlayerBody
    {
        MeshCollider? _hull;
        /// <summary>Godot axis_lock_angular_x/y/z on: the body never turns (Upright skips its own constraints).</summary>
        public bool AxisLock { get; private set; }
        /// <summary>The swapped-in hull's points (null = the capsule), for labs and tests.</summary>
        public List<Vec3>? HullPoints { get; private set; }

        /// <summary>The collider becomes the convex hull of <paramref name="points"/> centred at <paramref name="center"/>
        /// (Godot: cs.shape = ConvexPolygonShape3D(points); cs.position = center).</summary>
        public void SetHull(List<Vec3> points, Vec3 center)
        {
            var cap = GetComponent<CapsuleCollider>();
            if (_hull == null)
            {
                _hull = gameObject.AddComponent<MeshCollider>();
                _hull.sharedMaterial = _mat;
            }
            var verts = new Vector3[points.Count];
            for (int i = 0; i < points.Count; i++)
                verts[i] = new Vector3(points[i].X + center.X, points[i].Y + center.Y, -(points[i].Z + center.Z));
            // (PhysX cooks the convex hull from the vertices; the triangles only have to be valid indices)
            var tris = new List<int>();
            for (int i = 1; i + 1 < verts.Length; i++)
                tris.AddRange(new[] { 0, i, i + 1 });
            var mesh = new Mesh { name = "hull", vertices = verts, triangles = tris.ToArray() };
            _hull.convex = true;
            _hull.sharedMesh = mesh;
            _hull.enabled = true;
            if (cap != null)
                cap.enabled = false;
            HullPoints = new List<Vec3>(points);
        }

        /// <summary>Back to the capsule.</summary>
        public void RestoreHull()
        {
            if (_hull != null)
                _hull.enabled = false;
            var cap = GetComponent<CapsuleCollider>();
            if (cap != null)
                cap.enabled = true;
            HullPoints = null;
        }

        /// <summary>Godot axis_lock_angular_x and _z only (Critter Court's animals stay on their feet but turn).</summary>
        public void SetTiltLocks(bool x, bool z) =>
            Rb.constraints = (x ? RigidbodyConstraints.FreezeRotationX : 0) | (z ? RigidbodyConstraints.FreezeRotationZ : 0);

        /// <summary>Godot collision_mask on a player (layer 1 world, 2 the player-only walls): the default mask's layers this
        /// one leaves out are excluded.</summary>
        public void SetCollisionMask(uint godotMask) =>
            Rb.excludeLayers = SmuckoDome.Game.World.PhysicsLayers.UnityMaskOf(CollisionMask) & ~SmuckoDome.Game.World.PhysicsLayers.UnityMaskOf(godotMask);

        /// <summary>Godot axis_lock_angular_x/y/z = on.</summary>
        public void SetAxisLock(bool on)
        {
            AxisLock = on;
            if (on)
            {
                Rb.constraints = RigidbodyConstraints.FreezeRotation;
                AngularVelocity = Vec3.Zero;
            }
            else
            {
                Rb.constraints = RigidbodyConstraints.None;
                _upOwn = false;
            }
        }
    }
}
