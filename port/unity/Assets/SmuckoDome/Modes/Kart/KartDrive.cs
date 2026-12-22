using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.Kart
{
    /// <summary>One handling event (kart_drive.gd ev: [name, k]).</summary>
    public readonly struct KartEvent
    {
        public readonly string Name;
        public readonly double K;
        public KartEvent(string name, double k) { Name = name; K = k; }
    }

    /// <summary>
    /// kart_drive.gd:42-47 new_state: the handling state of one kart. The race rules' part (boost, drift tier, ground,
    /// top speed...) is Core's <see cref="KartBoostState"/> (<see cref="B"/>: the same object as the racer's
    /// <c>KartRacer.C</c>); the rest is the handling's own.
    /// </summary>
    public sealed class KartDriveState
    {
        public readonly KartBoostState B;
        /// <summary>The spin-out's turn rate: whole turns in its time (0 = not spinning).</summary>
        public double SpinW;
        public double Steer, HopT, HopWin, AirT, SpinT, AccelK = 1.0, GripK = 1.0, SteerK = 1.0, WallCd, Slip, Wob, WallT;
        public bool Locked;
        public Vec3 WallDir = GdVec.Forward, WallN = GdVec.Back;
        public readonly List<KartEvent> Events = new List<KartEvent>();
        /// <summary>kart_race.gd _pc["pad_cd"] (the predicting client's own pad cooldown).</summary>
        public double PadCd;
        /// <summary>The moving belt under it (Core KartBelts.cs): a factor on <c>B.Top</c>, under a boost like the grass's. Never sent: the server and
        /// the driver's own screen each read it off the race clock where the kart is.</summary>
        public double BeltK = 1.0;

        public KartDriveState(KartBoostState b) { B = b; }
        public KartDriveState(double top) : this(new KartBoostState(top)) { }
    }

    /// <summary>kart_race.gd r.inp: steer (-1 left .. 1 right), thr (-1 .. 1), drift (held), drift_p (pressed this tick).</summary>
    public struct KartInput
    {
        public double Steer, Thr;
        public bool Drift, DriftP;
        public static KartInput From((double Steer, double Thr, bool Drift, bool DriftP) c)
            => new KartInput { Steer = c.Steer, Thr = c.Thr, Drift = c.Drift, DriftP = c.DriftP };
        public static KartInput From(KartBotInput b) => new KartInput { Steer = b.Steer, Thr = b.Thr, Drift = b.Drift, DriftP = b.DriftP };
    }

    /// <summary>
    /// P4-KART-10: scripts/modes/kart/kart_drive.gd (arcade kart handling), ported 1:1 (owner rule: the handling "felt
    /// good" and stays; kart_feel is matched to Godot, not retuned). The kart is a rigid body (VehicleBody) so props
    /// push it, but every tick this sets its velocity and spin outright: raycast suspension, always upright on the
    /// ground under it, a fast pull to top speed, speed-sensitive yaw-rate steering, grip that turns the velocity to the
    /// nose, hop + drift with mini-turbo tiers, walls that glance. The same code runs on the server and on a driver's own
    /// client (prediction). Engine side: PhysX rays and a box overlap in the session's own physics scene; only level
    /// geometry (colliders with no Rigidbody: Godot's StaticBody3D) holds a kart up or turns it on a wall.
    /// </summary>
    public static class KartDrive
    {
        public const double RideH = 0.42;           // body origin over the ground (the kart model's wheels touch down here)
        public static readonly Vec2[] Probes = { new Vec2(-0.45f, -0.62f), new Vec2(0.45f, -0.62f), new Vec2(-0.45f, 0.62f), new Vec2(0.45f, 0.62f) };
        public const double Spring = 300.0;         // suspension (1/s^2); damping is critical
        public const double Damp = 34.0;
        public const double GravScale = 1.7;        // snappy arcade gravity: short hops and jumps that come down cleanly
        public const double Accel = 1.25;           // accel = ACCEL * top * (1 - v / (1.25 * top)) per second: 90 % of top in ~1.3 s
        public const double Brake = 24.0;           // m/s^2
        public const double Coast = 4.0;
        public const double Reverse = 6.0;          // m/s
        public const double OverDecay = 7.0;        // m/s^2 back down to top after a boost (smooth, not a wall)
        public const double GrassDecay = 12.0;      // rolling onto the grass: slow quickly but not dead
        public const double BoostAccel = 45.0;
        public const double Grip = 13.0;            // 1/s: lateral slide removed (grip on); ~5 degrees of slip in a full-lock turn
        public const double DriftGrip = 4.2;        // ~25 degrees of slip angle while drifting
        public const double Keep = 0.92;            // share of the lateral speed grip hands to forward speed (turns don't scrub)
        public const double TurnLow = 2.5;          // yaw rad/s at full lock, around 5 m/s...
        public const double TurnTop = 1.45;         // ...and at top speed (turn radius ~10 m at 14.5 m/s)
        public const double SteerRate = 9.0;        // stick -> steering (full lock in 0.11 s from a key)
        public const double AirTurn = 1.3;
        public const double HopV = 2.4;             // the drift hop: ~0.28 s off the ground
        public const double DriftMinV = 7.0;
        public static readonly double[] DriftTier = { 0.75, 1.6, 2.6 };   // charge for blue, orange, purple (charge: 1.25/s steering into it, 0.9 neutral, 0.6 out)
        public static readonly double[] DriftBoost = { 0.0, 0.55, 1.0, 1.6 };   // seconds of boost per tier
        public const double BoostPow = KartBoostState.BoostPowDefault;   // mini-turbo / pad / start: top speed x this while boosting
        public const double WallGlance = 0.92;      // sin(angle) below this slides along the wall (67 degrees); above = bounce
        /// <summary>ProjectSettings physics/3d/default_gravity.</summary>
        public const double G = 9.8;

        /// <summary>kart_drive.gd:42-47 new_state.</summary>
        public static KartDriveState NewState(double top) => new KartDriveState(top);

        /// <summary>The handling's query box (kart_drive.gd _wall: 1.2 x 0.3 x 1.9), a trigger on the kart used only by
        /// Physics.ComputePenetration.</summary>
        sealed class WallProbe : MonoBehaviour
        {
            public BoxCollider Box = null!;
        }

        /// <summary>kart_drive.gd:52-70 fit_body: one smooth chassis box (no wheel spheres to snag on curbs), frictionless
        /// (the code does the grip), no bounce, arcade gravity (applied here: <see cref="Step"/> adds g x GRAV_SCALE, the
        /// body's own gravity is off), no damping beyond Godot's project default 0.1, never asleep, continuous.</summary>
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
            rb.useGravity = false;   // (GRAV_SCALE: Step adds the arcade gravity itself)
            rb.linearDamping = 0.1f;   // (linear_damp 0 COMBINEs with Godot's project default 0.1)
            rb.angularDamping = 0.1f;
            rb.maxAngularVelocity = 60f;   // (Unity caps it at 7 rad/s by default: a spin-out is 9)
            rb.sleepThreshold = 0f;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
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

        static Vec3 Xf(Vec3 o, Quat q, Vec3 local) => o + Vec3.Transform(local, q);

        /// <summary>kart_drive.gd:85-101 probe: the four suspension rays (hits, mean normal, mean distance).</summary>
        public static (int Hits, Vec3 N, double D) Probe(VehicleBody v)
        {
            var o = v.Position;
            var q = v.Rotation;
            var up = Vec3.Transform(GdVec.Up, q);
            int hits = 0;
            var nsum = Vec3.Zero;
            double dsum = 0.0;
            foreach (var pr in Probes)
            {
                var from = Xf(o, q, new Vec3(pr.X, 0.35f, pr.Y));
                if (!Ray(v, from, from - up * (float)(0.35 + RideH + 0.55), out var hp, out var hn))
                    continue;
                hits += 1;
                nsum += hn;
                dsum += (from - hp).Dot(up) - 0.35;
            }
            if (hits == 0)
                return (0, GdVec.Up, 99.0);
            return (hits, (nsum / hits).Normalized(), dsum / hits);
        }

        static void Ev(KartDriveState c, string name, double k = 1.0) => c.Events.Add(new KartEvent(name, k));

        /// <summary>kart_drive.gd:108-113 drift_level.</summary>
        public static int DriftLevel(double charge)
        {
            int lvl = 0;
            for (int k = 0; k < DriftTier.Length; k++)
                if (charge >= DriftTier[k])
                    lvl = k + 1;
            return lvl;
        }

        /// <summary>Godot angle_difference(from, to).</summary>
        public static double AngleDifference(double from, double to)
        {
            double d = GdMath.FMod(to - from, GdMath.TAU);
            return GdMath.FMod(2.0 * d, GdMath.TAU) - d;
        }

        /// <summary>kart_drive.gd:118-322 step: one physics tick. Writes the body's velocity and spin; events go in c.Events.</summary>
        public static void Step(VehicleBody v, KartDriveState c, KartInput inp, double dt)
        {
            var bs = c.B;
            double g = G;
            var origin = v.Position;
            var rot = v.Rotation;
            var up = Vec3.Transform(GdVec.Up, rot);
            var bz = Vec3.Transform(GdVec.Back, rot);
            var vel = v.Velocity;
            var pr = Probe(v);
            c.HopT = Math.Max(0.0, c.HopT - dt);
            c.HopWin = Math.Max(0.0, c.HopWin - dt);
            c.WallCd = Math.Max(0.0, c.WallCd - dt);
            bs.BogT = Math.Max(0.0, bs.BogT - dt);
            bool wasGnd = bs.Gnd;
            double reach = RideH + (wasGnd ? 0.35 : 0.12);   // (stick over crests once down; land only when close)
            bool gnd = pr.Hits >= 2 && pr.D < reach && !(c.HopT > 0.0 && vel.Dot(up) > 0.0);
            var n = gnd ? pr.N : GdVec.Up;
            double steerIn = GdMath.Clamp(inp.Steer, -1.0, 1.0) * c.SteerK;
            double thr = GdMath.Clamp(inp.Thr, -1.0, 1.0);
            bool driftHeld = inp.Drift;
            bool driftP = inp.DriftP;
            if (c.Locked)
            {
                steerIn = 0.0;
                thr = 0.0;
                driftHeld = false;
                driftP = false;
            }
            bool spinning = c.SpinT > 0.0;
            if (!spinning)
                c.SpinW = 0.0;
            else if (c.SpinW == 0.0)   // (port, 2026-12-21: Godot's 9 rad/s left you facing anywhere, often backwards; it's whole turns now)
                c.SpinW = Math.PI * 2.0 * Math.Max(1.0, Math.Round(9.0 * c.SpinT / (Math.PI * 2.0))) / c.SpinT;
            if (spinning)
            {
                c.SpinT = Math.Max(0.0, c.SpinT - dt);
                steerIn = 0.0;
                thr = 0.0;
                driftHeld = false;
                driftP = false;
            }
            c.Steer = GdMath.MoveToward(c.Steer, steerIn, SteerRate * dt);
            double steer = c.Steer;

            // --- landing
            if (gnd && !wasGnd)
            {
                double vn0 = vel.Dot(n);
                Ev(c, "land", GdMath.Clamp(-vn0 / 8.0, 0.0, 1.0));
                if (vn0 < 0.0)
                    vel -= n * (float)vn0;   // land flat: no bounce, keep all the speed along the ground
                if (c.AirT > 0.0 && driftHeld)
                    c.HopWin = 0.25;
            }
            bs.Gnd = gnd;
            c.AirT = gnd ? 0.0 : c.AirT + dt;

            // --- frame along the ground
            var fwd = -bz;
            fwd = (fwd - n * fwd.Dot(n)).Normalized();
            var right = fwd.Cross(n);
            double vf = vel.Dot(fwd);
            double vr = vel.Dot(right);
            double vn = vel.Dot(n);
            double spd = Math.Abs(vf);
            double top = bs.Top * c.BeltK;
            bool boosting = bs.BoostT > 0.0;
            if (boosting)
            {
                top = Math.Max(top, bs.BaseTop * bs.BoostPow);
                bs.BoostT = Math.Max(0.0, bs.BoostT - dt);
            }

            // --- hop and drift
            if (!bs.Drift)
            {
                if (driftP && gnd)
                {
                    vn = HopV;
                    c.HopT = 0.3;
                    c.HopWin = 0.3;
                    Ev(c, "hop");
                }
                if (driftHeld && c.HopWin > 0.0 && Math.Abs(steerIn) > 0.3 && spd > DriftMinV && vf > 0.0)
                {
                    bs.Drift = true;
                    bs.Dir = GdMath.Sign(steerIn);
                    bs.Charge = 0.0;
                    bs.Lvl = 0;
                    Ev(c, "drift");
                }
            }
            else if (!driftHeld || spd < 5.0 || spinning || vf < 0.0)
            {
                int lvl = DriftLevel(bs.Charge);
                bs.Drift = false;
                bs.Charge = 0.0;
                bs.Lvl = 0;
                if (lvl > 0 && !spinning)
                {
                    bs.BoostT = Math.Max(bs.BoostT, DriftBoost[lvl]);
                    bs.BoostPow = BoostPow;
                    Ev(c, "boost", lvl);
                }
                else
                    Ev(c, "drift_end");
            }

            // --- yaw rate
            double w = 0.0;
            double sgn = vf >= -0.5 ? 1.0 : -1.0;
            double sf = GdMath.Clamp((spd - 5.0) / Math.Max(bs.BaseTop - 5.0, 1.0), 0.0, 1.0);
            if (spinning)
                w = c.SpinW;
            else if (bs.Drift)
            {
                double into = GdMath.Clamp(steer * bs.Dir, -1.0, 1.0);
                w = -bs.Dir * GdMath.Lerp(0.55, 2.55, (into + 1.0) * 0.5) * GdMath.Clamp(spd / 7.0, 0.6, 1.0);
                if (gnd)
                {
                    bs.Charge = bs.Charge + dt * GdMath.Lerp(0.6, 1.25, (into + 1.0) * 0.5);
                    int lvl = DriftLevel(bs.Charge);
                    if (lvl > bs.Lvl)
                    {
                        bs.Lvl = lvl;
                        Ev(c, "tier", lvl);
                    }
                }
            }
            else if (gnd)
                w = -steer * GdMath.Lerp(TurnLow, TurnTop, sf) * GdMath.Clamp(spd / 3.0, 0.0, 1.0) * sgn;
            else
                w = -steer * AirTurn;

            if (Math.Abs(c.Wob) > 0.05)   // a fishtail (oil, shot tires)
            {
                w += c.Wob;
                c.Wob = c.Wob * Math.Exp(-5.0 * dt);
            }

            // --- speed along the nose
            if (gnd)
            {
                if (boosting)
                    vf = vf < top ? GdMath.MoveToward(vf, top, BoostAccel * dt) : vf;
                if (thr > 0.05)
                {
                    double tgt = top * thr;
                    if (vf < tgt)
                    {
                        double a = Accel * top * GdMath.Clamp(1.0 - vf / (1.25 * top), 0.12, 1.0) * c.AccelK;
                        if (bs.BogT > 0.0)
                            a *= 0.35;
                        vf = Math.Min(vf + a * dt, tgt);
                    }
                    else
                        vf = GdMath.MoveToward(vf, tgt, (top < bs.BaseTop * 0.9 ? GrassDecay : OverDecay) * dt);   // (on the grass / after a boost)
                }
                else if (thr < -0.05)
                {
                    if (vf > 0.5)
                        vf = GdMath.MoveToward(vf, 0.0, Brake * dt);
                    else
                        vf = GdMath.MoveToward(vf, -Reverse * -thr, 12.0 * dt);
                }
                else if (!boosting)
                    vf = GdMath.MoveToward(vf, 0.0, (!spinning ? Coast : 9.0) * dt);
                // grip: the sideways slide dies away, and most of it carries on as forward speed
                double k = (bs.Drift ? DriftGrip : Grip) * c.GripK;
                double vr2 = vr * Math.Exp(-k * dt);
                double gained = (vr * vr - vr2 * vr2) * (bs.Drift ? 1.0 : Keep);
                if (vf >= 0.0)
                    vf = !spinning ? Math.Sqrt(vf * vf + gained) : vf;
                vr = vr2;
                if (bs.Drift)
                    vf = Math.Max(0.0, vf - 1.0 * dt);   // a drift scrubs a little
                // suspension: critically damped, gravity cancelled while it carries the kart
                if (c.HopT <= 0.0 || vn <= 0.0)
                {
                    double err = RideH - pr.D;
                    double acc = GdMath.Clamp(Spring * err - Damp * vn, -30.0, 220.0);
                    vn += acc * dt;
                }
                vel = fwd * (float)vf + right * (float)vr + n * (float)vn;
                vel += GdVec.Up * (float)(g * GravScale * dt);
            }
            c.Slip = vr;

            // --- walls: glance off instead of stopping dead
            var tf = new Vec3(fwd.X, 0f, fwd.Z).Normalized();
            if (Wall(v, origin, rot, up, vel, dt, out var nw))
            {
                var hv = new Vec3(vel.X, 0f, vel.Z);
                double hs = hv.LengthGd();
                double intoW = -hv.Dot(nw) / Math.Max(hs, 0.01);
                if (intoW > 0.08 && hs > 1.0)
                {
                    var tang = hv - nw * hv.Dot(nw);
                    var td = tang.LengthGd() > 0.05f ? tang.Normalized() : (tf - nw * tf.Dot(nw)).Normalized();
                    if (td.Dot(tf) < 0.0f && intoW >= WallGlance)
                        td = -td;
                    Vec3 o;
                    if (intoW < WallGlance)
                        o = tang.Normalized() * (float)(hs * (1.0 - 0.5 * intoW * intoW)) + nw * 0.4f;
                    else   // (near head-on: bounce back off it, most of the speed gone)
                    {
                        o = tang * 0.6f + nw * (float)(hs * 0.35);
                        bs.Drift = false;
                        bs.Charge = 0.0;
                        bs.Lvl = 0;
                    }
                    vel = new Vec3(o.X, vel.Y, o.Z);
                    c.WallT = 0.3;
                    c.WallDir = td;
                    c.WallN = nw;
                    if (c.WallCd <= 0.0)
                    {
                        Ev(c, "wall", GdMath.Clamp(intoW * hs / 12.0, 0.1, 1.0));
                        c.WallCd = 0.25;
                    }
                }
            }
            if (c.WallT > 0.0)
            {
                // for a moment after: the nose swings round to run along the wall, and grip can't steer us back in
                c.WallT = c.WallT - dt;
                var wn = c.WallN;
                double ang = tf.SignedAngleTo(c.WallDir, GdVec.Up);
                if (Math.Abs(ang) > 0.03 && tf.Dot(wn) < 0.05f && !spinning)
                    w += GdMath.Clamp(ang * 7.0, -5.0, 5.0);
                double iv = vel.Dot(wn);
                if (iv < 0.0)
                    vel -= wn * (float)iv;
            }

            // --- stay upright: line up with the ground (or the ground we're about to land on), spin about it
            var wantUp = n;
            if (!gnd)
                wantUp = Ray(v, origin, origin + GdVec.Down * 8.0f, out _, out var hn) && hn.Y > 0.6f ? hn : GdVec.Up;
            var align = up.Cross(wantUp) * (gnd ? 16.0f : 5.0f);
            bs.YawW = w;
            // (Godot's integrator adds gravity x gravity_scale to linear_velocity before it moves the body; the body's
            // own gravity is off here, so the step hands PhysX the velocity Godot would move with)
            v.Velocity = vel + GdVec.Down * (float)(g * GravScale * dt);
            v.AngularVelocity = align + wantUp * (float)w;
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
