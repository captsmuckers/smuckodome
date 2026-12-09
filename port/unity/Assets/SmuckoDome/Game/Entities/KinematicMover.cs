using System;
using SmuckoDome.Core.Feel;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Space;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// Everything KinematicMover.Step reads (port/PHASE2.md 2.3, risk R6): a replay is exact only if every timer is
    /// here. Written to OwnStateMsg.State with <see cref="Write"/> / <see cref="Read"/> (same order both ways).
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

        public Vec3 Position => Pos;
        public Vec3 Velocity => Vel;

        public void Write(NetWriter w)
        {
            w.Vec3(Pos); w.Vec3(Vel);
            w.Vec3(Crisp.Own); w.Vec3(Crisp.Nv); w.Long(Crisp.Frame); w.Vec3(Crisp.Dv);
            w.Double(JumpBuf); w.Double(JumpCd); w.Double(AirT); w.Double(AirCap);
            w.Bool(Rise); w.Long(Frame); w.Int(PrevButtons);
        }

        public void Read(NetReader r)
        {
            Pos = r.Vec3(); Vel = r.Vec3();
            Crisp.Own = r.Vec3(); Crisp.Nv = r.Vec3(); Crisp.Frame = r.Long(); Crisp.Dv = r.Vec3();
            JumpBuf = r.Double(); JumpCd = r.Double(); AirT = r.Double(); AirCap = r.Double();
            Rise = r.Bool(); Frame = r.Long(); PrevButtons = r.Int();
        }
    }

    /// <summary>
    /// The kinematic player step (port/PHASE2.md 2.2-2.3), run by the server on the body and by the owner to predict
    /// it (Core PredictionClient). Godot space. Crisp rows only (shooter / platformer): CrispMove.Push on the ground,
    /// CrispMove.Air in the air, CrispMove.Vertical gravity + jump cut, CrispMove.JumpSpeed take-off; coyote 0.12 s,
    /// jump buffer 0.13 s, cooldown 0.22 s (player.gd:72-74). Ground = the 1.1 m centre ray (player.gd:819-830,
    /// normal.y &gt; 0.6) against static colliders. Collide-and-slide: capsule casts against static colliders (no
    /// Rigidbody) only, up to 3 slides. Reads only the input, its own state and static geometry.
    /// Step 7 scope, TODO-L2-10: the four feet rays, no-wall-push (_unwall), moving floors, step-up, mods (speed,
    /// boost, grip, lag, sway), frozen bodies as obstacles, parkour (mantle/climb: phase 4).
    /// </summary>
    public sealed class KinematicMover : IPredictedMover<PlayerMoveState>
    {
        public const double Gravity = 9.8;
        public const double CoyoteT = 0.12, JumpBufferT = 0.13, JumpCooldown = 0.22;
        public const float Radius = 0.38f, HalfH = 0.85f, Skin = 0.01f;

        public PlayerMoveState S;
        public MoveProfile Pf;
        readonly Func<PhysicsScene> _scene;
        readonly Collider? _self;
        readonly RaycastHit[] _hits = new RaycastHit[16];

        public KinematicMover(Func<PhysicsScene> scene, MoveProfile pf, Collider? self, Vec3 pos)
        {
            _scene = scene;
            Pf = pf;
            _self = self;
            S = new PlayerMoveState { Pos = pos, Crisp = CrispState.Fresh };
        }

        public PlayerMoveState Capture() => S;
        public void Restore(in PlayerMoveState s) => S = s;

        bool Static(Collider c) => c != _self && c.attachedRigidbody == null && !c.isTrigger;

        /// <summary>The nearest static hit along a ray (Godot space in, distance out).</summary>
        bool Ray(Vec3 from, Vec3 dir, float len, out RaycastHit best)
        {
            best = default;
            int n = _scene().Raycast(from.ToUnity(), dir.ToUnity(), _hits, len, ~0, QueryTriggerInteraction.Ignore);
            float bd = float.MaxValue;
            bool any = false;
            for (int i = 0; i < n; i++)
                if (Static(_hits[i].collider) && _hits[i].distance < bd)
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
            int n = _scene().CapsuleCast(a, b, Radius - Skin, dir.ToUnity(), _hits, len + Skin, ~0, QueryTriggerInteraction.Ignore);
            float bd = float.MaxValue;
            bool any = false;
            for (int i = 0; i < n; i++)
                if (Static(_hits[i].collider) && _hits[i].distance > 0f && _hits[i].distance < bd)
                {
                    bd = _hits[i].distance;
                    best = _hits[i];
                    any = true;
                }
            return any;
        }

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

            bool hasGround = Ray(s.Pos, new Vec3(0, -1, 0), 1.1f, out var gh) && gh.normal.y > 0.6f;
            bool ground = hasGround && !s.Rise && s.Vel.Y <= 0.5f;
            double spd = Pf.Walk;
            if ((b & 16) != 0 && ground)
                spd *= Pf.Sprint;
            var hv = new Vec3(s.Vel.X, 0, s.Vel.Z);
            s.JumpCd = Math.Max(s.JumpCd - dt, 0.0);
            s.JumpBuf = Math.Max(s.JumpBuf - dt, 0.0);
            if ((pressed & 1) != 0)
                s.JumpBuf = JumpBufferT;
            s.AirT = ground ? 0.0 : s.AirT + dt;
            bool takeoff = s.JumpBuf > 0.0 && s.JumpCd <= 0.0 && s.AirT <= CoyoteT;
            Vec3 nv;
            if (ground && !takeoff)
            {
                s.AirCap = hv.Length();
                nv = CrispMove.Push(mv, hv, spd, Pf, dt, s.Frame, ref s.Crisp);
            }
            else
            {
                if (ground)
                    s.AirCap = hv.Length();
                nv = CrispMove.Air(mv, hv, Pf.Walk, s.AirCap, Pf, dt);
                s.Crisp.Frame = -10;
            }
            double vy = CrispMove.Vertical(s.Vel.Y, (b & 1) != 0, ground, Gravity, dt, ref s.Rise);
            if (takeoff)
            {
                vy = CrispMove.JumpSpeed(hv.Length(), Pf);
                s.Rise = true;
                s.JumpCd = JumpCooldown;
                s.JumpBuf = 0.0;
                s.AirT = CoyoteT + 1.0;
                ground = false;
            }
            if (ground && vy < 0.0)
                vy = 0.0;

            // horizontal: collide and slide
            var move = new Vec3(nv.X, 0, nv.Z) * dtf;
            var pos = s.Pos;
            for (int it = 0; it < 3 && move.LengthSquared() > 1e-10f; it++)
            {
                float len = move.Length();
                var dir = move / len;
                if (!Cast(pos, dir, len, out var hit))
                {
                    pos += move;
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
                nv -= n * Math.Min(Vec3.Dot(nv, n), 0f);
                move = rest;
            }
            // vertical: fall onto the floor, stand on it
            float dy = (float)(vy * dt);
            if (dy < 0f && Ray(pos, new Vec3(0, -1, 0), HalfH - dy + 0.05f, out var fh) && fh.normal.y > 0.6f)
            {
                float floorY = fh.point.y;
                if (pos.Y + dy - HalfH <= floorY)
                {
                    pos.Y = floorY + HalfH;
                    vy = 0.0;
                    dy = 0f;
                }
            }
            else if (dy > 0f && Ray(pos, new Vec3(0, 1, 0), HalfH + dy, out var ch))
            {
                pos.Y = ch.point.y - HalfH;
                vy = Math.Min(vy, 0.0);
                dy = 0f;
            }
            pos.Y += dy;
            if (ground && hasGround && dy == 0f)
                pos.Y = gh.point.y + HalfH;   // (stick to the floor)
            s.Pos = pos;
            s.Vel = new Vec3(nv.X, (float)vy, nv.Z);
            S = s;
        }
    }
}
