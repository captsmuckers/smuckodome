using System;
using SmuckoDome.Core.Feel;
using SmuckoDome.Core.Gd;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// The KINEMATIC driver of port/PHASE2.md 2.2 (step 7, lab modes only): spawn data "body": "kin" in a mode with
    /// PredictMovement and a crisp MoveProfile. The server steps a KinematicMover once per fresh input
    /// (GameSession.FreshInputs) and sends OwnState to the owner; the owner predicts it (GameSession.Pred) and draws
    /// it at the predicted position plus the correction offset; everyone else sees a puppet.
    /// TODO-L2: suspension (2.4: grab, carry, knock, seat, frozen -> dynamic and back), hands on a kinematic body.
    /// </summary>
    public sealed partial class PlayerBody
    {
        /// <summary>Spawned as a kinematic mover (spawn data "body": "kin").</summary>
        public bool Kin { get; private set; }
        public KinematicMover? Mover { get; private set; }
        /// <summary>Owner side: drawn from the prediction, its snapshot rows ignored.</summary>
        public bool PredictedLocally { get; private set; }

        void KinSetup(GdDict<string, object?> d)
        {
            Kin = d.TryGetValue("body", out var bv) && bv is string bs && bs == "kin";
        }

        /// <summary>FIL lurkers (gravity_scale 0): the server sets the velocity each tick and the body just follows it.</summary>
        public double GravityScale = 1.0;
        /// <summary>Server: the body is driven by the server, not its input (frozen, eliminated / a lurker): prediction
        /// suspends (OwnStateMsg.Suspended, PHASE2 2.4).</summary>
        public bool KinSuspended => Frozen || Eliminated || GravityScale == 0.0 || Knocked > 0.0;   // (knocked: no control, as player.gd's knocked body; PHASE2 2.4)
        /// <summary>player.gd:197 pk_stats (the server's mover counts them).</summary>
        public PkStats PkStats => Mover?.Stats ?? _noStats;
        static readonly PkStats _noStats = new PkStats();

        void MakeServerMover()
        {
            var gs = (GameSession)Game;
            Rb.isKinematic = true;
            Rb.interpolation = RigidbodyInterpolation.None;
            Mover = new KinematicMover(() => gs.PhysicsScene, Prof(), GetComponent<CapsuleCollider>(), Position, Parkour);
        }

        /// <summary>Server: one tick of the kinematic body. A human's queued inputs are each stepped once (Ordered queue);
        /// the host and bots (no queue: Game.Inputs written directly) step once with this tick's input.</summary>
        void KinServerStep()
        {
            var gs = (GameSession)Game;
            if (Mover == null)
                MakeServerMover();
            var mv = Mover!;
            mv.Pf = Prof();
            mv.FeelJump = Feel("jump");
            mv.S.Parkour = Parkour;
            float dt = (float)GameSession.Dt;
            // player.gd:349-353 (as ServerStep): the knock wears off (a kinematic body never reached ServerStep, so a
            // knocked one stayed without control for good)
            Knocked = Math.Max(Knocked - dt, 0.0);
            SlapImmune = Math.Max(SlapImmune - dt, 0.0);
            if (_slapKo && Knocked <= 0.0)
            {
                _slapKo = false;
                SlapImmune = KnockImmune;
            }
            bool susp = KinSuspended;
            mv.NoControl = Knocked > 0.0;
            float vy0 = mv.S.Vel.Y;
            if (susp)
            {
                if (gs.FreshInputs.TryGetValue(PeerId, out var fr) && fr.Count > 0)
                    LastInput = fr[fr.Count - 1];
                else if (Game.Inputs.TryGetValue(PeerId, out var li))
                    LastInput = li;
                if (GravityScale == 0.0)
                {
                    mv.S.Pos += mv.S.Vel * dt;   // (a lurker: the mode steers it, nothing stops it)
                    mv.S.LastVy = mv.S.Vel.Y;
                    mv.ParkourOff();
                }
                else
                    mv.Step(default, dt);   // frozen / benched: no input, gravity and walls as always
            }
            else if (gs.FreshInputs.TryGetValue(PeerId, out var fresh))
            {
                for (int i = 0; i < fresh.Count; i++)
                {
                    LastInput = fresh[i];
                    mv.Step(fresh[i], dt);
                }
            }
            else
            {
                LastInput = Game.Inputs.TryGetValue(PeerId, out var f) ? f : default;
                mv.Step(LastInput, dt);
            }
            // a kinematic body has no weight of its own: standing on a loose prop (FIL's floating sofa) presses it down
            // with the body's (60 kg), at the foot of the centre ray, as the Godot rigid body did
            if (!susp && mv.Ground(mv.S.Pos, out var gh) && gh.distance <= KinematicMover.HalfH + 0.25f
                && gh.rigidbody != null && !gh.rigidbody.isKinematic && gh.rigidbody.GetComponent<PlayerBody>() == null)
            {
                gh.rigidbody.AddForceAtPosition(Vector3.down * (60f * 9.8f), gh.point, ForceMode.Force);
                if (vy0 < -1f && mv.S.Vel.Y > vy0 + 1f)
                    gh.rigidbody.AddForceAtPosition(Vector3.down * (60f * (mv.S.Vel.Y - vy0)), gh.point, ForceMode.Impulse);   // (landing on it)
            }
            if (LastInput.Aim.LengthSquared() > 0f)
            {
                Aim = LastInput.Aim;
                var af = new Vec3(Aim.X, 0, Aim.Z);
                if (af.Length() > 0.1f)
                    AimFlat = Vec3.Normalize(af);
            }
            Place(mv.S);
            gs.SendOwnState(PeerId, mv.S, susp);
            NetFlags = (Eliminated ? 8 : 0) | (Feel("shadow") ? 64 : 0) | (Feel("jump") ? 128 : 0) | (_placedT > 0.0 ? PlacedFlag : 0)
                | (mv.Climbing ? 1 << 30 : 0) | (mv.Mantling ? 1 << 29 : 0);
        }

        void Place(in PlayerMoveState s)
        {
            base.Position = s.Pos;
            var hv = new Vec3(s.Vel.X, 0, s.Vel.Z);
            if (Mover != null && Mover.Climbing)
                Facing = Mover.Facing;
            else if (hv.LengthSquared() > 0.01f)
                Facing = Vec3.Normalize(hv);
            if (Mover != null && !Mover.Climbing)
                Mover.Facing = Facing;
            Rotation = Quat.CreateFromAxisAngle(Vec3.UnitY, (float)Math.Atan2(-Facing.X, -Facing.Z));
        }

        /// <summary>A kinematic body's position and velocity are its mover's (the mode moves it through these).</summary>
        public override Vec3 Position
        {
            get => Mover != null && !Puppet ? Mover.S.Pos : base.Position;
            set
            {
                base.Position = value;
                if (Mover != null && !Puppet)
                    Mover.S.Pos = value;
            }
        }

        public override Vec3 Velocity
        {
            get => Mover != null && !Puppet ? Mover.S.Vel : base.Velocity;
            set
            {
                if (Mover != null && !Puppet)
                    Mover.Kick(value);
                else
                    base.Velocity = value;
            }
        }

        /// <summary>Owner: switch this puppet to the predicted driver (GameSession.FindPredBody).</summary>
        public void MakePredicted(Func<PhysicsScene> scene, MoveProfile pf)
        {
            PredictedLocally = true;
            Mover = new KinematicMover(scene, pf, GetComponent<CapsuleCollider>(), base.Position);
        }

        /// <summary>Owner: draw at the prediction plus the decaying correction offset.</summary>
        public void ShowPredicted(Vec3 offset)
        {
            if (Mover == null)
                return;
            var s = Mover.S;
            s.Pos += offset;
            Place(s);
        }

        /// <summary>mode.gd:215 last_v = 0 after a respawn; a kinematic body's mover starts over there.</summary>
        public void ResetMotion(Vec3 pos)
        {
            LastV = Vec3.Zero;
            if (Mover != null)
            {
                var st = PlayerMoveState.At(pos, Mover.S.Parkour);
                st.Frame = Mover.S.Frame;
                st.PrevButtons = Mover.S.PrevButtons;
                Mover.S = st;
            }
        }

        /// <summary>Horizontal speed of the mover (labs).</summary>
        public double MoverHSpeed => Mover == null ? 0.0 : new Vec2(Mover.S.Vel.X, Mover.S.Vel.Z).Length();
    }
}
