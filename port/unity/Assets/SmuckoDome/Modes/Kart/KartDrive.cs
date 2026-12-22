using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using System;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.Kart
{
    /// <summary>
    /// The engine side of the karts' handling: the body it drives, and the level as it feels it (PhysX rays and a box overlap in the
    /// session's own physics scene; only level geometry, colliders with no Rigidbody, holds a kart up or turns it on a wall). The
    /// handling itself is Core's <see cref="KartHandling"/> with the numbers of <see cref="KartTune"/>. The same step runs on
    /// the server and on a driver's own client (prediction).
    /// </summary>
    public static class KartDrive
    {
        sealed class World : IKartWorld
        {
            public VehicleBody V = null!;
            public bool Ray(Vec3 from, Vec3 to, out Vec3 pos, out Vec3 nrm) => KartDrive.Ray(V, from, to, out pos, out nrm);
            public bool Wall(in KartPose at, Vec3 up, Vec3 vel, double dt, out Vec3 nrm) => KartDrive.Wall(V, at.P, at.Q, up, vel, dt, out nrm);
        }

        static readonly World _world = new World();

        /// <summary>Where it is and how it moves now.</summary>
        public static KartPose At(VehicleBody v) => new KartPose { P = v.Position, Q = v.Rotation, V = v.Velocity, W = v.AngularVelocity };

        /// <summary>One physics tick: writes the body's velocity and spin; events go in c.Events.</summary>
        public static void Step(VehicleBody v, KartDriveState c, KartInput inp, double dt)
        {
            var at = At(v);
            _world.V = v;
            KartHandling.Step(ref at, c, inp, dt, _world);
            v.Velocity = at.V;
            v.AngularVelocity = at.W;
        }

        /// <summary>The handling's query box (kart_drive.gd _wall: 1.2 x 0.3 x 1.9), a trigger on the kart used only by
        /// Physics.ComputePenetration.</summary>
        sealed class WallProbe : MonoBehaviour
        {
            public BoxCollider Box = null!;
        }

        /// <summary>kart_drive.gd:52-70 fit_body: one smooth chassis box (no wheel spheres to snag on curbs), frictionless
        /// (the code does the grip), no bounce, arcade gravity (the handling's own, the
        /// body's is off), no damping beyond Godot's project default 0.1, never asleep.</summary>
        public static void FitBody(VehicleBody v)
        {
            foreach (var c in v.GetComponentsInChildren<Collider>(true))
                if (c.GetComponent<WallProbe>() == null)
                    UnityEngine.Object.DestroyImmediate(c);
            var box = v.gameObject.AddComponent<BoxCollider>();
            box.size = new Vector3(1.1f, 0.3f, 1.8f);
            box.center = new Vector3(0f, 0.08f, 0f);   // bottom 0.07 under the origin: 35 cm of clearance at RIDE_H, so curbs,
            // kerbs and the trampoline's rim (anything lower) go under it and the suspension probes climb them
            box.sharedMaterial = new PhysicsMaterial("kart")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                bounciness = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Minimum,
            };
            var rb = v.GetComponent<Rigidbody>();
            rb.useGravity = false;   // (the handling adds the arcade gravity itself)
            rb.linearDamping = 0.1f;   // (linear_damp 0 COMBINEs with Godot's project default 0.1)
            rb.angularDamping = 0.1f;
            rb.maxAngularVelocity = 60f;   // (Unity caps it at 7 rad/s by default: a spin-out is 9)
            rb.sleepThreshold = 0f;
            rb.collisionDetectionMode = CollisionDetectionMode.Discrete;   // (continuous stops it short for a tick at whatever it brushes: a hitch. It is 1.8 m long and moves
            // half a metre a tick, and Wall looks a tick and a half ahead: it goes through nothing)
            if (v.GetComponentInChildren<WallProbe>() == null)
            {
                var go = new GameObject("kart_wall_probe");
                go.transform.SetParent(v.transform, false);
                var wp = go.AddComponent<WallProbe>();
                wp.Box = go.AddComponent<BoxCollider>();
                wp.Box.size = new Vector3(1.2f, 0.3f, 1.9f);
                wp.Box.isTrigger = true;
                wp.Box.excludeLayers = ~0;   // (only ComputePenetration uses it: no contacts, no trigger events)
            }
        }

        static readonly RaycastHit[] _hits = new RaycastHit[16];
        static readonly Collider[] _cols = new Collider[32];

        static bool Static(Collider c) => c.attachedRigidbody == null;

        static PhysicsScene SceneOf(VehicleBody v) => ((GameSession)v.Game).PhysicsScene;

        static int WorldMask => PhysicsLayers.UnityMaskOf(1);

        /// <summary>kart_drive.gd:73-82 _ray: only the world (static bodies) holds a kart up: driving over a cone or a trash
        /// can doesn't lift it. Up to three bodies in the way are looked past (the kart itself never counts).</summary>
        static bool Ray(VehicleBody v, Vec3 from, Vec3 to, out Vec3 pos, out Vec3 nrm)
        {
            pos = Vec3.Zero;
            nrm = GdVec.Up;
            var a = from.ToUnity();
            var d = to.ToUnity() - a;
            float len = d.magnitude;
            if (len < 1e-6f)
                return false;
            int n = SceneOf(v).Raycast(a, d / len, _hits, len, WorldMask, QueryTriggerInteraction.Ignore);
            // nearest first (Godot's intersect_ray reports the nearest; it looks past up to 3 non-static bodies)
            int skipped = 0;
            float last = -1f;
            for (int k = 0; k < n && skipped < 3; k++)
            {
                int best = -1;
                for (int i = 0; i < n; i++)
                    if (_hits[i].distance > last && (best < 0 || _hits[i].distance < _hits[best].distance))
                        best = i;
                if (best < 0)
                    break;
                var h = _hits[best];
                last = h.distance;
                if (h.collider.attachedRigidbody != null && h.collider.attachedRigidbody.gameObject == v.gameObject)
                    continue;   // (excl: the kart's own RID)
                if (Static(h.collider))
                {
                    pos = h.point.ToGd();
                    nrm = h.normal.ToGd();
                    return true;
                }
                skipped++;
            }
            return false;
        }

        /// <summary>From a good place toward another in steps of a metre, up and down with the ground, as far as no wall is in the way (a correction from the
        /// server moves a kart by metres: never through anything).</summary>
        public static Vec3 Clear(VehicleBody v, Vec3 from, Vec3 to)
        {
            var flat = new Vec3(to.X - from.X, 0f, to.Z - from.Z);
            float len = flat.Length();
            if (len < 0.01f)
                return to;
            var dir = flat / len;
            var p = from;
            for (float on = 0f; on < len;)
            {
                float step = Math.Min(1f, len - on);
                on += step;
                float y = from.Y + (to.Y - from.Y) * (on / len);
                var q = new Vec3(p.X + dir.X * step, y, p.Z + dir.Z * step);
                if (Ray(v, new Vec3(q.X, Math.Max(p.Y, y) + 0.9f, q.Z), new Vec3(q.X, y - 0.5f, q.Z), out var g, out var gn) && gn.Y > 0.55f)
                    q.Y = Math.Max(y, g.Y + (float)KartHandling.RideH);
                var lift = new Vec3(0f, 0.25f, 0f);
                if (Ray(v, p + lift, q + lift + dir * 1.0f, out _, out var wn) && Math.Abs(wn.Y) <= 0.55f)
                    return p;
                p = q;
            }
            return p;
        }

        /// <summary>kart_drive.gd:326-340 _wall: the nearest wall the chassis will touch this tick (world statics only).
        /// A floor or a ramp (|normal.y| &gt; 0.55) is the suspension's job: no wall.</summary>
        static bool Wall(VehicleBody v, Vec3 origin, Quat rot, Vec3 up, Vec3 vel, double dt, out Vec3 nrm)
        {
            nrm = Vec3.Zero;
            var probe = v.GetComponentInChildren<WallProbe>(true);
            if (probe == null)
                return false;
            var at = (origin + up * 0.08f + new Vec3(vel.X, 0f, vel.Z) * (float)(dt * 1.5)).ToUnity();
            var r = rot.ToUnity();
            var half = new Vector3(0.6f, 0.15f, 0.95f);
            int n = SceneOf(v).OverlapBox(at, half, _cols, r, WorldMask, QueryTriggerInteraction.Ignore);
            float best = -1f;
            Vector3 bestDir = Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                var o = _cols[i];
                if (o == null || !Static(o))
                    continue;   // (Godot: past up to three non-static bodies)
                if (Physics.ComputePenetration(probe.Box, at, r, o, o.transform.position, o.transform.rotation, out var dir, out float dist) && dist > best)
                {
                    best = dist;
                    bestDir = dir;
                }
            }
            if (best < 0f)
                return false;
            var g = bestDir.ToGd();
            if (Math.Abs(g.Y) > 0.55f)
                return false;   // floor or a ramp: the suspension's job
            nrm = new Vec3(g.X, 0f, g.Z).Normalized();
            return true;
        }
    }
}
