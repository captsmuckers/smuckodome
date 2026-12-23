using System;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Space;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// What every networked body shares (game.gd:19-24 KINDS; prop.gd / player.gd / kinematic.gd / vehicle.gd's common
    /// part): the eid, the puppet switch (prop.gd:198-204 make_puppet), the snapshot target (net_apply, prop.gd:207-210)
    /// and the puppet follow (prop.gd:215-218). A Rigidbody on this GameObject is the physics pose; every property is
    /// Godot space and converts through GdSpace only here. GameSession calls <see cref="Step"/> once per tick (Godot's
    /// _physics_process: the game node first, then its entities), so nothing here runs from Update/FixedUpdate.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public abstract class EntityBase : MonoBehaviour, IEntity, IPuppet
    {
        protected Rigidbody Rb = null!;
        /// <summary>collision_layer / collision_mask on or off as a whole (Godot: both set to 0, e.g. a held tool).</summary>
        public bool Collides { get => Rb.detectCollisions; set => Rb.detectCollisions = value; }
        /// <summary>gravity_scale 0 / 1 (the yard's balloons: tied, let go, back on the post).</summary>
        public bool UseGravity { get => Rb.useGravity; set => Rb.useGravity = value; }
        public IGame Game = null!;

        public int Eid { get; set; }
        public abstract string Kind { get; }
        public bool Puppet { get; private set; }
        public bool IsPuppet => Puppet;
        public bool Valid => this != null && !_gone;
        bool _gone;
        /// <summary>player.gd:121 / prop.gd:11 net_sync: false = never in snapshots.</summary>
        public bool NetSync = true;
        public int NetFlags { get; set; } = 100;
        /// <summary>The follow rate a puppet uses (SnapshotRules.FollowBody 18 or FollowKinematic 20).</summary>
        public virtual double FollowRate => SnapshotRules.FollowBody;
        public GdDict<string, object?> Meta { get; } = new GdDict<string, object?>();
        public Vec3 TgtPos { get; set; }
        public Quat TgtRot { get; set; } = Quat.Identity;
        public Vec3 LastV { get; set; }

        protected virtual void Awake()
        {
            Rb = GetComponent<Rigidbody>();
            Rb.interpolation = RigidbodyInterpolation.None;
        }

        /// <summary>The depenetration cap <see cref="SoftSettle"/> sets (m/s). PhysX lifts overlapping bodies apart with up to
        /// Physics.defaultMaxDepenetrationVelocity (10) and keeps it as velocity; Jolt resolves overlap in its position steps
        /// and leaves none. 3 m/s gives Godot's numbers where Godot overlaps on purpose (port/PHASE2.md, Neighbor Siege).</summary>
        public const float SoftDepenetration = 3f;
        double _settleT;

        /// <summary>For a body placed into an overlap on purpose (a prop spawned into a full bucket): for the next `seconds`
        /// PhysX pushes it out of overlaps at most <see cref="SoftDepenetration"/> m/s (a contact takes the lower cap of
        /// its two bodies), then the project default again. Ticked by GameSession.</summary>
        public void SoftSettle(double seconds = 1.0)
        {
            _settleT = seconds;
            _settleBuried = false;
            Rb.maxDepenetrationVelocity = SoftDepenetration;
        }

        bool _settleBuried;
        static readonly Collider[] _buriedHits = new Collider[8];

        /// <summary>A body teleported into the level (a respawn spot in the ground): if its colliders overlap static level
        /// geometry, the soft cap holds while they still do (at most `seconds`), so it is lifted out instead of flung.
        /// Contacts with other bodies keep the default unless it is buried (a respawn beside someone).</summary>
        public void SoftSettleIfBuried(double seconds = 1.0)
        {
            if (!BuriedInLevel())
                return;
            _settleT = seconds;
            _settleBuried = true;
            Rb.maxDepenetrationVelocity = SoftDepenetration;
        }

        /// <summary>Any of this body's colliders overlaps a solid collider with no Rigidbody (the static level), at the
        /// body's current Rigidbody pose (valid right after a teleport, before the transforms sync).</summary>
        bool BuriedInLevel()
        {
            if (!(Game is GameSession gs) || !Rb.detectCollisions)
                return false;
            var ps = gs.PhysicsScene;
            var pose = new Pose(Rb.position, Rb.rotation);
            foreach (var c in GetComponentsInChildren<Collider>())
            {
                if (!c.enabled || c.isTrigger)
                    continue;
                bool root = c.transform == transform;
                var off = root ? Vector3.zero : transform.InverseTransformPoint(c.transform.position);
                var lrot = root ? Quaternion.identity : Quaternion.Inverse(transform.rotation) * c.transform.rotation;
                int n = 0;
                switch (c)
                {
                    case CapsuleCollider cp:
                    {
                        var ctr = pose.position + pose.rotation * (off + lrot * cp.center);
                        var ax = pose.rotation * lrot * (cp.direction == 0 ? Vector3.right : cp.direction == 2 ? Vector3.forward : Vector3.up);
                        float half = Mathf.Max(cp.height * 0.5f - cp.radius, 0f);
                        n = ps.OverlapCapsule(ctr - ax * half, ctr + ax * half, cp.radius, _buriedHits, Physics.AllLayers, QueryTriggerInteraction.Ignore);
                        break;
                    }
                    case BoxCollider bx:
                        n = ps.OverlapBox(pose.position + pose.rotation * (off + lrot * bx.center), bx.size * 0.5f, _buriedHits,
                            pose.rotation * lrot, Physics.AllLayers, QueryTriggerInteraction.Ignore);
                        break;
                    case SphereCollider sp:
                        n = ps.OverlapSphere(pose.position + pose.rotation * (off + lrot * sp.center), sp.radius, _buriedHits,
                            Physics.AllLayers, QueryTriggerInteraction.Ignore);
                        break;
                }
                for (int i = 0; i < n; i++)
                    if (_buriedHits[i] != null && _buriedHits[i].attachedRigidbody == null && !_buriedHits[i].isTrigger)
                        return true;
            }
            return false;
        }

        /// <summary>GameSession, each tick before <see cref="Step"/>: ends a soft settle.</summary>
        public void SettleTick(double dt)
        {
            if (_settleT <= 0.0)
                return;
            _settleT -= dt;
            if (_settleT <= 0.0 || (_settleBuried && !BuriedInLevel()))
            {
                _settleT = 0.0;
                Rb.maxDepenetrationVelocity = Physics.defaultMaxDepenetrationVelocity;
            }
        }

        /// <summary>Godot setup(data) (prop.gd:109-150): called once before the body is placed.</summary>
        public virtual void Setup(GdDict<string, object?> d) { }

        /// <summary>prop.gd:198-204 make_puppet: kinematic, no collisions, target = where it is.</summary>
        public virtual void MakePuppet()
        {
            Puppet = true;
            Rb.isKinematic = true;
            Rb.detectCollisions = false;
            TgtPos = Position;
            TgtRot = Rotation;
        }

        /// <summary>S-VEH-PRED: a client's own predicted body stops being a puppet (kart_race.gd:1585-1589 _predict_on:
        /// puppet = false, freeze = false): a local physics body that snapshots no longer move (SnapshotReceiver jumps and
        /// follows only touch puppets). <paramref name="worldOnly"/>: it collides with the level only (Godot collision_layer
        /// 0, mask 1); other entities on a client are puppets with no collisions anyway.</summary>
        public void MakeLocal(bool worldOnly = true)
        {
            Puppet = false;
            Rb.isKinematic = _freeze;
            Rb.detectCollisions = true;
            if (worldOnly)
                Rb.excludeLayers = ~PhysicsLayersWorldMask();
            TgtPos = Position;
            TgtRot = Rotation;
        }

        static int PhysicsLayersWorldMask() => World.PhysicsLayers.UnityMaskOf(1);

        /// <summary>One tick (Godot _physics_process). Puppets follow their target (prop.gd:215-218).</summary>
        public virtual void Step(double dt)
        {
            if (Puppet)
                SnapshotReceiver.Follow(this, FollowRate, dt);
        }

        public virtual Vec3 Position
        {
            get => Rb.position.ToGd();
            set
            {
                var u = value.ToUnity();
                Rb.position = u;
                transform.position = u;
            }
        }

        public Quat Rotation
        {
            get => Rb.rotation.ToGd();
            set
            {
                var u = value.ToUnity();
                Rb.rotation = u;
                transform.rotation = u;
            }
        }

        /// <summary>global_basis.get_euler().y for an upright body: atan2 of the rotated -Z... taken from the quaternion's yaw.</summary>
        public float Yaw
        {
            get
            {
                var q = Rotation;
                return (float)System.Math.Atan2(2.0 * (q.W * q.Y + q.X * q.Z), 1.0 - 2.0 * (q.Y * q.Y + q.X * q.X));
            }
        }

        public virtual Vec3 Velocity
        {
            get => Rb.isKinematic ? Vec3.Zero : Rb.linearVelocity.ToGd();
            set { if (!Rb.isKinematic) Rb.linearVelocity = value.ToUnity(); }
        }

        /// <summary>Angular velocity is an axial vector: mirroring Z flips its X and Y (like the quaternion).</summary>
        public Vec3 AngularVelocity
        {
            get { var w = Rb.isKinematic ? Vector3.zero : Rb.angularVelocity; return new Vec3(-w.x, -w.y, w.z); }
            set { if (!Rb.isKinematic) Rb.angularVelocity = new Vector3(-value.X, -value.Y, value.Z); }
        }

        public float Mass
        {
            get => Rb.mass;
            set => Rb.mass = value;
        }

        bool _freeze;
        /// <summary>RigidBody3D.freeze: a frozen body is kinematic (FREEZE_MODE_KINEMATIC/STATIC both hold still).</summary>
        public bool Freeze
        {
            get => _freeze;
            set
            {
                _freeze = value;
                if (!Puppet)
                    Rb.isKinematic = value;
            }
        }

        // ---- drawn between ticks (2026-12-21, the owner: "the kart itself gets blurry")
        // The simulation runs 60 times a second; a screen shows more frames than that, or the same number out of step. Drawn at its last physics
        // pose a fast body stands still and jumps against a camera that glides, and the eye sees a smear. A body with Between on is drawn on its way from
        // the tick before last's pose to the last one's (at most one tick late). Only what's drawn: the physics, the prediction, the hits and
        // transform itself keep the real pose (moving transform would move the Rigidbody), so whoever draws the body asks for DrawnPose.
        bool _between, _ticked;
        Vector3 _p0, _p1, _real;
        // (what a correction from the server moved it by, still to be shown: a soft spring to nothing)
        Vector3 _lag, _lagV, _put;
        const float LagK = 10f;
        Quaternion _q0 = Quaternion.identity, _q1 = Quaternion.identity;
        /// <summary>A jump of more than this in a tick (m) is a teleport: no smear across.</summary>
        const float Jumped = 2.5f;

        public bool Between { get => _between; set { _between = value; _ticked = false; } }

        /// <summary>The prediction has just moved this body by so much (Unity space) to agree with the server: there at once, but drawn on its way there,
        /// over a third of a second or so. (2026-12-22: a joined player's kart jumped by up to 40 cm in a frame when the connection stuttered.)</summary>
        public void Corrected(Vector3 by) => _put += by;
        /// <summary><see cref="WalkDraw"/> draws it.</summary>
        internal bool Walks;
        /// <summary>It rides on another body, at this spot of it (its own space): drawn there, whatever its own pose says.</summary>
        public EntityBase? DrawnOn;
        public Vector3 DrawnSeat;
        /// <summary>The last two ticks found it in the very same place: nothing to draw in between.</summary>
        internal bool AtRest => _ticked && _p0 == _p1 && _q0.Equals(_q1) && transform.position == _p1;
        /// <summary>Drawn at its last tick's pose just now, whatever <see cref="Between"/> says.</summary>
        public virtual bool DrawnStill => false;

        /// <summary>GameSession, after each physics step.</summary>
        internal void Ticked()
        {
            if (!_between)
                return;
            (_p0, _q0) = (_p1, _q1);
            var now = Rb.position;
            bool jump = !_ticked || (now - _real - _put).sqrMagnitude > Jumped * Jumped;
            _real = now;
            _lag -= _put;
            _put = Vector3.zero;
            if (jump || _lag.sqrMagnitude < 1e-8f && _lagV.sqrMagnitude < 1e-6f)
                _lag = _lagV = Vector3.zero;
            else
            {
                const float dt = 1f / 60f;
                _lagV += (-LagK * LagK * _lag - 2f * LagK * _lagV) * dt;
                _lag += _lagV * dt;
            }
            (_p1, _q1) = (now + _lag, Rb.rotation);
            if (jump)
                (_p0, _q0) = (_p1, _q1);
            _ticked = true;
        }

        /// <summary>Where it's drawn this frame (Unity space).</summary>
        public Pose DrawnPose
        {
            get
            {
                if (DrawnOn != null && DrawnOn.Valid)
                {
                    var on = DrawnOn.DrawnPose;
                    return new Pose(on.position + on.rotation * DrawnSeat, on.rotation);
                }
                if (!_between || !_ticked || DrawnStill || !(Game is GameSession gs))
                    return new Pose(transform.position, transform.rotation);
                float k = gs.TickFrac;
                return new Pose(Vector3.LerpUnclamped(_p0, _p1, k), Quaternion.Slerp(_q0, _q1, k));
            }
        }

        public Vec3 DrawnPosition => _between || DrawnOn != null ? DrawnPose.position.ToGd() : transform.position.ToGd();

        public void ApplyCentralImpulse(Vec3 impulse)
        {
            if (!Rb.isKinematic)
                Rb.AddForce(impulse.ToUnity(), ForceMode.Impulse);
        }

        /// <summary>apply_torque (Godot space): torque is an axial vector, so mirroring Z flips its X and Y.</summary>
        public void ApplyTorque(Vec3 t)
        {
            if (!Rb.isKinematic)
                Rb.AddTorque(new Vector3(-t.X, -t.Y, t.Z), ForceMode.Force);
        }

        /// <summary>apply_force(force, position): a force at a WORLD point (Godot: the offset from the body origin in
        /// global coordinates; here the point itself), Godot space.</summary>
        public void ApplyForceAt(Vec3 force, Vec3 worldPoint)
        {
            if (!Rb.isKinematic)
                Rb.AddForceAtPosition(force.ToUnity(), worldPoint.ToUnity(), ForceMode.Force);
        }

        /// <summary>The largest entry of the inverse inertia (player.gd's max row length of
        /// get_inverse_inertia_tensor()): 1 / the smallest principal moment.</summary>
        public double MaxInverseInertia
        {
            get
            {
                var i = Rb.inertiaTensor;
                double mn = Math.Min(i.x, Math.Min(i.y, i.z));
                return mn > 1e-9 ? 1.0 / mn : 1e9;
            }
        }

        /// <summary>linear_damp (the body's own; Godot adds the project default 0.1 on top).</summary>
        public double LinearDamp => Math.Max(0.0, Rb.linearDamping - 0.1);

        /// <summary>linear_damp with its mode: REPLACE = this damp alone (0 = no drag at all), COMBINE = on top of the project
        /// default 0.1 (Godot's default mode).</summary>
        public void SetLinearDamp(double d, bool replace) => Rb.linearDamping = (float)(replace ? d : 0.1 + d);

        /// <summary>apply_impulse(impulse, position): an impulse at a WORLD point, Godot space (Critter Court: a rocket's push on
        /// cover where it hits).</summary>
        public void ApplyImpulseAt(Vec3 impulse, Vec3 worldPoint)
        {
            if (!Rb.isKinematic)
                Rb.AddForceAtPosition(impulse.ToUnity(), worldPoint.ToUnity(), ForceMode.Impulse);
        }

        public void ApplyCentralForce(Vec3 force)
        {
            if (!Rb.isKinematic)
                Rb.AddForce(force.ToUnity(), ForceMode.Force);
        }

        /// <summary>mode.gd:211-212: set the transform (upright, yawed) and reset interpolation.</summary>
        public void Teleport(Vec3 pos, float yaw = 0f)
        {
            Position = pos;
            Rotation = Quat.CreateFromAxisAngle(Vec3.UnitY, yaw);
            ResetInterpolation();
        }

        /// <summary>reset_physics_interpolation(): drawn where it is now, not on the way there (<see cref="Between"/>).</summary>
        public void ResetInterpolation()
        {
            (_p0, _q0) = (_p1, _q1) = (Rb.position, Rb.rotation);
        }

        /// <summary>game.gd:295-298 queue_free on despawn.</summary>
        public void Remove()
        {
            _gone = true;
            // Out of the physics scene now: Destroy waits for the end of the frame, and a frame may run many physics
            // ticks (the tests' manual ticking, FixedUpdate catching up). Godot's queue_free is at most one tick late.
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }
}
