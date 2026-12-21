using System;
using SmuckoDome.Core.Feel;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// Everything KinematicMover.Step reads (port/PHASE2.md 2.3, risk R6): a replay is exact only if every timer is
    /// here. Written to OwnStateMsg.State with <see cref="Write"/> / <see cref="Read"/> (same order both ways).
    /// The parkour part (cards P4-S-CLIMB-01..03: mantle, climb, step-up) is the player.gd fields of the same names.
    /// </summary>
    public struct PlayerMoveState : IMoverState
    {
        public Vec3 Pos;
        public Vec3 Vel;
        public CrispState Crisp;
        public double JumpBuf, JumpCd, AirT, AirCap;
        public bool Rise;
        public long Frame;
        public int PrevButtons;
        // platformer air (player.gd:97-100, :191-196)
        public int AirKind;
        public long JumpFrame;
        /// <summary>vy after the last step: a rise since then that our step didn't make is a launch (rise_dv).</summary>
        public double LastVy;
        // parkour (player.gd:175-189): on/off is the server's (the mode's), carried in the state
        public bool Parkour;
        public bool Mantling;
        public Vec3 MTop, MDir;
        public double MT, MTT, MRise, MHs;
        public bool MStep;
        /// <summary>The climb volume you're on (ClimbVolume.Id; -1 = none).</summary>
        public int Climb;
        public double PushT, Regrab;
        public int LeapFrom;
        public double LeapFromT;
        public bool Lunge;
        public Vec3 CatchDir;
        public double CatchT;

        public Vec3 Position => Pos;
        public Vec3 Velocity => Vel;

        public static PlayerMoveState At(Vec3 pos, bool parkour) => new PlayerMoveState
        {
            Pos = pos, Crisp = CrispState.Fresh, JumpFrame = -10, Parkour = parkour, Climb = -1, LeapFrom = -1,
        };

        public void Write(NetWriter w)
        {
            w.Vec3(Pos); w.Vec3(Vel);
            w.Vec3(Crisp.Own); w.Vec3(Crisp.Nv); w.Long(Crisp.Frame); w.Vec3(Crisp.Dv);
            w.Double(JumpBuf); w.Double(JumpCd); w.Double(AirT); w.Double(AirCap);
            w.Bool(Rise); w.Long(Frame); w.Int(PrevButtons);
            w.Int(AirKind); w.Long(JumpFrame); w.Double(LastVy);
            w.Bool(Parkour); w.Bool(Mantling);
            if (Mantling)
            {
                w.Vec3(MTop); w.Vec3(MDir); w.Double(MT); w.Double(MTT); w.Double(MRise); w.Double(MHs); w.Bool(MStep);
            }
            w.Int(Climb); w.Double(PushT); w.Double(Regrab); w.Int(LeapFrom); w.Double(LeapFromT); w.Bool(Lunge);
            w.Vec3(CatchDir); w.Double(CatchT);
        }

        public void Read(NetReader r)
        {
            Pos = r.Vec3(); Vel = r.Vec3();
            Crisp.Own = r.Vec3(); Crisp.Nv = r.Vec3(); Crisp.Frame = r.Long(); Crisp.Dv = r.Vec3();
            JumpBuf = r.Double(); JumpCd = r.Double(); AirT = r.Double(); AirCap = r.Double();
            Rise = r.Bool(); Frame = r.Long(); PrevButtons = r.Int();
            AirKind = r.Int(); JumpFrame = r.Long(); LastVy = r.Double();
            Parkour = r.Bool(); Mantling = r.Bool();
            if (Mantling)
            {
                MTop = r.Vec3(); MDir = r.Vec3(); MT = r.Double(); MTT = r.Double(); MRise = r.Double(); MHs = r.Double(); MStep = r.Bool();
            }
            Climb = r.Int(); PushT = r.Double(); Regrab = r.Double(); LeapFrom = r.Int(); LeapFromT = r.Double(); Lunge = r.Bool();
            CatchDir = r.Vec3(); CatchT = r.Double();
        }
    }

    /// <summary>player.gd:197 pk_stats (labs): counted by the mover (the server's is the real one).</summary>
    public sealed class PkStats
    {
        public int Jumps, Mantles, Climbs, Tops, Steps;
    }

    /// <summary>
    /// The kinematic player step (port/PHASE2.md 2.2-2.3), run by the server on the body and by the owner to predict
    /// it (Core PredictionClient). Godot space. player.gd:321-590 _server_step's movement for crisp rows (shooter /
    /// platformer) on a body that is never knocked, seated or holding anything (those suspend prediction):
    /// the centre ground ray (1.1 m) and the four feet rays (:819-839), coyote 0.12 s, jump buffer 0.13 s, cooldown
    /// 0.22 s, air kinds (own jump / fall / launch, :909-926), crisp ground control (:989-1024), the platformer air
    /// (:962-971), gravity and the jump cut (:1026-1053), the jump (:872-893), and with Parkour on (FIL) the climb
    /// and mantle moves in KinematicMover.Parkour/Mantle/Climb.cs (:1056-1389).
    /// The body moves by collide-and-slide: capsule casts (r 0.38, h 1.7) against everything solid except its own
    /// collider, other players' climb volumes and the lurkers' layer; a lip up to <see cref="StepUp"/> is ridden over
    /// (Godot's rounded feet), a capsule resting on an edge slides off it along the contact. Velocities are set, not
    /// forces: Jolt's semi-implicit step (v += a dt; x += v dt) is what the GDScript forces produced.
    /// Not here: mods (speed, boost, grip, lag, sway), moving floors, outside pushes (the server kicks the state:
    /// <see cref="Kick"/>).
    /// </summary>
    public sealed partial class KinematicMover : IPredictedMover<PlayerMoveState>
    {
        public const double Gravity = 9.8;
        public const double CoyoteT = 0.12, JumpBufferT = 0.13, JumpCooldown = 0.22;
        public const float Radius = 0.38f, HalfH = 0.85f, Skin = 0.01f, FeetR = 0.26f;
        /// <summary>m: a lip this high the capsule rides over by itself (the rounded feet; climb.gd step_low 0.15).</summary>
        public const float StepUp = 0.2f;
        /// <summary>m: Jolt's speculative contact distance (a wall this close stops your speed into it).</summary>
        public const float SpecDist = 0.02f;
        public const double PkAirAccel = 7.5, AirAccel = 3.0;
        /// <summary>Godot's default_linear_damp (project 0.1): v *= 1 - 0.1 dt each tick, also on a crisp or set velocity
        /// (Godot's 5.99 m/s walk, its 1.42 m jump).</summary>
        public const double LinearDamp = 0.1;
        public const int AirNone = 0, AirJump = 1, AirFall = 2, AirLaunch = 3;
        /// <summary>Unity layer of a lurker (FIL LURK_LAYER): nobody stands on or bumps into one.</summary>
        public const int LurkLayer = 9;

        public PlayerMoveState S;
        public MoveProfile Pf;
        public readonly PkStats Stats = new PkStats();
        /// <summary>The "jump" feel part (feel_off): off = the plain jump, no platformer gravity.</summary>
        public bool FeelJump = true;
        readonly Func<PhysicsScene> _scene;
        readonly Collider? _self;
        readonly RaycastHit[] _hits = new RaycastHit[32];
        readonly Collider[] _cols = new Collider[32];
        int _solidMask;

        public KinematicMover(Func<PhysicsScene> scene, MoveProfile pf, Collider? self, Vec3 pos, bool parkour = false)
        {
            _scene = scene;
            Pf = pf;
            _self = self;
            S = PlayerMoveState.At(pos, parkour);
            _solidMask = ~((1 << ClimbVolume.Layer) | (1 << LurkLayer) | (1 << PhysicsLayers.ButtonPick) | (1 << 2));
        }

        /// <summary>Knocked (server, while the body is suspended): no control at all, as player.gd's knocked rigid body:
        /// in the air it keeps its speed, on the ground friction (0.8 g) slows it; no jump.</summary>
        public bool NoControl;

        public PlayerMoveState Capture() => S;
        public void Restore(in PlayerMoveState s) => S = s;

        /// <summary>The server set this body's velocity (a hot foot, a shove): the next step sees a launch.</summary>
        public void Kick(Vec3 v)
        {
            S.Vel = v;
        }

        // ------------------------------------------------------------------ queries (Godot space)

        bool Solid(Collider c, bool noPlayers)
        {
            if (c == _self || c.isTrigger)
                return false;
            if (noPlayers && c.attachedRigidbody != null && c.attachedRigidbody.GetComponent<PlayerBody>() != null)
                return false;
            return true;
        }

        /// <summary>The nearest solid hit along a ray. worldOnly: Godot mask 1 (no barriers, no players).</summary>
        bool Ray(Vec3 from, Vec3 dir, float len, out RaycastHit best, bool worldOnly = false, bool noPlayers = false)
        {
            best = default;
            int mask = worldOnly ? _solidMask & ~(1 << PhysicsLayers.Barrier) : _solidMask;
            int n = _scene().Raycast(from.ToUnity(), dir.ToUnity(), _hits, len, mask, QueryTriggerInteraction.Ignore);
            float bd = float.MaxValue;
            bool any = false;
            for (int i = 0; i < n; i++)
                if (Solid(_hits[i].collider, noPlayers) && _hits[i].distance < bd)
                {
                    bd = _hits[i].distance;
                    best = _hits[i];
                    any = true;
                }
            return any;
        }

        bool Cast(Vec3 pos, Vec3 dir, float len, out RaycastHit best)
        {
            best = default;
            var c = pos.ToUnity();
            var a = c + Vector3.up * (HalfH - Radius);
            var b = c - Vector3.up * (HalfH - Radius);
            int n = _scene().CapsuleCast(a, b, Radius - Skin, dir.ToUnity(), _hits, len + Skin, _solidMask, QueryTriggerInteraction.Ignore);
            float bd = float.MaxValue;
            bool any = false;
            for (int i = 0; i < n; i++)
                if (Solid(_hits[i].collider, false) && _hits[i].distance > 0f && _hits[i].distance < bd)
                {
                    bd = _hits[i].distance;
                    best = _hits[i];
                    any = true;
                }
            return any;
        }

        /// <summary>player.gd:819-826 _ground(): the centre ray, 1.1 m down (no normal test, as Godot).</summary>
        public bool Ground(Vec3 pos, out RaycastHit hit) => Ray(pos, new Vec3(0, -1, 0), 1.1f, out hit);

        /// <summary>player.gd:831-839 _feet_ground(): four rays 0.26 m out, normal.y &gt; 0.6.</summary>
        public bool FeetGround(Vec3 pos)
        {
            for (int i = 0; i < 4; i++)
            {
                var o = i == 0 ? new Vec3(FeetR, 0, 0) : i == 1 ? new Vec3(-FeetR, 0, 0) : i == 2 ? new Vec3(0, 0, FeetR) : new Vec3(0, 0, -FeetR);
                if (Ray(pos + o, new Vec3(0, -1, 0), 1.1f, out var h) && h.normal.y > 0.6f)
                    return true;
            }
            return false;
        }

        /// <summary>Push the capsule out of anything it overlaps (a prop moved into it, a respawn in a corner).</summary>
        Vec3 Depenetrate(Vec3 pos)
        {
            var c = pos.ToUnity();
            var a = c + Vector3.up * (HalfH - Radius);
            var b = c - Vector3.up * (HalfH - Radius);
            int n = _scene().OverlapCapsule(a, b, Radius, _cols, _solidMask, QueryTriggerInteraction.Ignore);
            if (n == 0 || _self == null)
                return pos;
            var at = c;
            var rot = Quaternion.identity;
            for (int i = 0; i < n; i++)
            {
                var o = _cols[i];
                if (!Solid(o, false))
                    continue;
                if (Physics.ComputePenetration(_self, at, rot, o, o.transform.position, o.transform.rotation, out var dir, out float dist) && dist > 0f)
                    at += dir * Math.Min(dist, 0.5f);
            }
            return at.ToGd();
        }

        // ------------------------------------------------------------------ the step

        public void Step(in InputFrame input, float dtf)
        {
            double dt = dtf;
            var s = S;
            s.Frame++;
            var m = input.Move;
            var mv = new Vec3(m.X, 0, m.Y);
            if (mv.LengthSquared() > 1f)
                mv = Vec3.Normalize(mv);
            int b = (int)input.Held;
            int pressed = b & ~s.PrevButtons;
            s.PrevButtons = b;
            double riseDv = s.Vel.Y - s.LastVy;
            s.Pos = Depenetrate(s.Pos);

            bool ground = Ground(s.Pos, out var gh);
            double spd = Pf.Walk;
            if ((b & 16) != 0 && ground)
                spd *= Pf.Sprint;
            var hv = new Vec3(s.Vel.X, 0, s.Vel.Z);
            bool crisp = Pf.TFull > 0.0;
            s.JumpCd = Math.Max(s.JumpCd - dt, 0.0);
            s.JumpBuf = Math.Max(s.JumpBuf - dt, 0.0);
            if ((pressed & 1) != 0)
                s.JumpBuf = JumpBufferT;
            s.AirT = ground || FeetGround(s.Pos) ? 0.0 : s.AirT + dt;
            S = s;

            if (s.Parkour && !NoControl && ParkourStep(mv, hv, ground, (b & 16) != 0, dt))
            {
                s = S;
                s.AirCap = 0.0;
                s.Rise = false;
                s.AirKind = AirJump;
                s.JumpFrame = s.Frame;
                Finish(ref s, s.Vel, dt, false);
                return;
            }
            s = S;
            if (s.Vel.X != hv.X || s.Vel.Z != hv.Z)
                hv = new Vec3(s.Vel.X, 0, s.Vel.Z);   // (a mantle just let go of you at its exit speed)

            // the walk: crisp on the ground, the old spring in the air (a launch; own jumps / falls: _pk_air below)
            Vec3 nv;
            double accel = ground ? Pf.Accel : (s.Parkour ? PkAirAccel : AirAccel);
            if (crisp && ground)
                nv = CrispMove.Push(mv, hv, spd, Pf, dt, s.Frame, ref s.Crisp);
            else
                nv = hv + (mv * (float)spd - hv) * (float)(accel * dt);
            if (NoControl)
            {
                float hl = hv.Length();
                // (friction only in contact: the ground ray still sees the floor for the first ticks of a knock up into the
                // air, where Godot's rigid body already flies free)
                bool contact = ground && s.Vel.Y <= 0f && s.Pos.Y - HalfH - gh.point.y < 0.05f;
                float slow = contact ? (float)(0.8 * Gravity * dt) : 0f;
                nv = hl > slow ? hv * ((hl - slow) / hl) : Vec3.Zero;
            }
            bool pkGround = (ground || s.AirT <= 0.0) && !s.Rise;
            AirKindStep(ref s, pkGround, riseDv);
            if (NoControl)
            {
                s.AirKind = AirLaunch;   // player.gd:497-498 knocked: plain physics until you land (old air control after)
                s.Rise = false;
            }
            double vy = s.Vel.Y;
            if (FeelJump && s.AirKind != AirLaunch && !NoControl)
            {
                bool takeoff = s.JumpBuf > 0.0 && s.JumpCd <= 0.0 && s.AirT <= CoyoteT;
                if (pkGround)
                    s.AirCap = hv.Length();
                if (takeoff && pkGround && crisp && ground && mv.LengthSquared() > 0.01f)
                {
                    // (crisp, stick held: the take-off tick still turns you on the ground)
                }
                else if (!pkGround || takeoff || (crisp && s.Vel.Y < -1.5f))
                {
                    nv = CrispMove.Air(mv, hv, spd, s.AirCap, Pf, dt);
                    s.Crisp.Frame = -10;
                    s.Crisp.Dv = Vec3.Zero;
                }
                else if (!ground)
                {
                    double runK = crisp && (b & 16) != 0 ? Pf.Sprint : 1.0;
                    nv = crisp ? CrispMove.Push(mv, hv, spd * runK, Pf, dt, s.Frame, ref s.Crisp) : hv + (mv * (float)spd - hv) * (float)(Pf.Accel * dt);
                }
                // variable height: parkour players hold it (lab scripts without parkour always get the full jump)
                bool held = s.Parkour ? (b & 1) != 0 : true;
                vy = CrispMove.Vertical(vy, held, pkGround, Gravity, dt, ref s.Rise);
            }
            else
                vy -= Gravity * dt;
            if (s.JumpBuf > 0.0 && s.JumpCd <= 0.0 && s.AirT <= CoyoteT && !NoControl)
            {
                // player.gd:872-893 _jump: the take-off speed replaces the vertical (an impulse on a resting body)
                // Godot: this tick's gravity / platformer force still acts on top of the impulse (a resting body takes off
                // at up - g dt; a coyote jump zeroes the fall first)
                bool coyote = !ground;
                double old = s.Vel.Y;
                double baseVy = coyote && old < 0.0 ? 0.0 : old;
                double up = FeelJump ? CrispMove.JumpSpeed(new Vec3(s.Vel.X, 0, s.Vel.Z).Length(), Pf) : PlayerBody.Jump;
                if (FeelJump)
                    s.Rise = true;
                vy = baseVy + (vy - old) + up;
                s.AirKind = AirJump;
                s.JumpFrame = s.Frame;
                s.JumpBuf = 0.0;
                s.JumpCd = JumpCooldown;
                s.AirT = CoyoteT + 1.0;
                Stats.Jumps++;
                ground = false;
            }
            else if (ground && !s.Rise && vy < 0.0 && s.Pos.Y - HalfH - gh.point.y < 0.05f)
                vy = 0.0;   // (resting on the floor: the contact holds you)
            Finish(ref s, new Vec3(nv.X, (float)vy, nv.Z), dt, ground && !s.Rise && s.AirT <= 0.0);
        }

        /// <summary>player.gd:909-926 _air_kind_step.</summary>
        void AirKindStep(ref PlayerMoveState s, bool onGround, double riseDv)
        {
            if (onGround)
                s.AirKind = AirNone;
            else if (s.AirKind == AirNone)
                s.AirKind = s.Vel.Y > 1f ? AirLaunch : AirFall;
            else if (s.AirKind != AirLaunch && riseDv > 0.05 && s.Frame - s.JumpFrame > 2)
                s.AirKind = AirLaunch;
            if (s.AirKind == AirLaunch)
                s.Rise = false;
        }

        /// <summary>Move by v * dt (collide and slide), keep the velocity the walls left, store the state.</summary>
        void Finish(ref PlayerMoveState s, Vec3 v, double dt, bool stick)
        {
            float dtf = (float)dt;
            v *= (float)Math.Max(0.0, 1.0 - LinearDamp * dt);   // (Jolt damps every body's velocity: the project's 0.1)
            var pos = s.Pos;
            var hvel = new Vec3(v.X, 0, v.Z);
            float vy = v.Y;
            // horizontal: collide and slide, riding over low lips
            var move = hvel * dtf;
            for (int it = 0; it < 3 && move.LengthSquared() > 1e-10f; it++)
            {
                float len = move.Length();
                var dir = move / len;
                if (!Cast(pos, dir, len, out var hit))
                {
                    pos += move;
                    break;
                }
                // a lip under the knee: up and over it (the capsule's rounded bottom rides it in Godot)
                if (hit.point.y < pos.Y - HalfH + StepUp + 0.02f && hit.point.y > pos.Y - HalfH + 0.01f
                    && !Cast(pos, new Vec3(0, 1, 0), StepUp, out _) && !Cast(pos + new Vec3(0, StepUp, 0), dir, len, out _))
                {
                    pos += new Vec3(0, StepUp, 0) + move;
                    if (Cast(pos, new Vec3(0, -1, 0), StepUp, out var dn))
                        pos.Y -= Math.Max(dn.distance - Skin, 0f);
                    else
                        pos.Y -= StepUp;
                    break;
                }
                float go = Math.Max(hit.distance - Skin, 0f);
                pos += dir * go;
                var n = hit.normal.ToGd();
                n.Y = 0f;
                if (n.LengthSquared() < 1e-6f)
                    break;
                n = Vec3.Normalize(n);
                var rest = move - dir * go;
                rest -= n * Vec3.Dot(rest, n);
                hvel -= n * Math.Min(Vec3.Dot(hvel, n), 0f);
                move = rest;
            }
            // Jolt's speculative contact: a wall within SpecDist of where you're heading already stops the part of your
            // velocity that goes into it (the rigid body's 0.04 m gap closed on the next tick at zero speed)
            var hd = new Vec3(hvel.X, 0, hvel.Z);
            if (hd.LengthSquared() > 1e-6f && Cast(pos, Vec3.Normalize(hd), SpecDist, out var sc))
            {
                var n = sc.normal.ToGd();
                n.Y = 0f;
                if (n.LengthSquared() > 1e-6f && sc.point.y > pos.Y - HalfH + StepUp + 0.02f)
                {
                    n = Vec3.Normalize(n);
                    hvel -= n * Math.Min(Vec3.Dot(hvel, n), 0f);
                }
            }
            // vertical: land on the floor / a lip, bump the ceiling; on an edge's slope you slide off it
            float dy = vy * dtf;
            if (dy < 0f)
            {
                if (Cast(pos, new Vec3(0, -1, 0), -dy, out var fh))
                {
                    float go = Math.Max(fh.distance - Skin, 0f);
                    var n = fh.normal.ToGd();
                    pos.Y -= go;
                    if (n.Y > 0.6f)
                        vy = 0f;
                    else
                    {
                        // resting on a lip with the side of the feet: slide off it, away from the edge
                        var rest = new Vec3(0, dy + go, 0);
                        rest -= n * Vec3.Dot(rest, n);
                        var side = new Vec3(rest.X, 0, rest.Z);
                        if (side.LengthSquared() > 1e-10f && !Cast(pos, Vec3.Normalize(side), side.Length(), out _))
                            pos += side;
                        vy = Math.Max(vy, -2f);
                    }
                }
                else
                    pos.Y += dy;
            }
            else if (dy > 0f)
            {
                if (Cast(pos, new Vec3(0, 1, 0), dy, out var ch))
                {
                    pos.Y += Math.Max(ch.distance - Skin, 0f);
                    vy = Math.Min(vy, 0f);
                }
                else
                    pos.Y += dy;
            }
            else if (stick && Ray(pos, new Vec3(0, -1, 0), HalfH + 0.12f, out var sh) && sh.normal.y > 0.6f)
                pos.Y = sh.point.y + HalfH;   // (walking down a small step: stay on the floor)
            s.Pos = pos;
            s.Vel = new Vec3(hvel.X, vy, hvel.Z);
            s.LastVy = vy;
            S = s;
        }
    }
}
