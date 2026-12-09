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

        /// <summary>Server: one tick of the kinematic body.</summary>
        void KinServerStep()
        {
            var gs = (GameSession)Game;
            if (Mover == null)
            {
                Rb.isKinematic = true;
                Rb.interpolation = RigidbodyInterpolation.None;
                Mover = new KinematicMover(() => gs.PhysicsScene, Prof(), GetComponent<CapsuleCollider>(), Position);
            }
            Mover.Pf = Prof();
            if (gs.FreshInputs.TryGetValue(PeerId, out var fresh))
                for (int i = 0; i < fresh.Count; i++)
                {
                    LastInput = fresh[i];
                    Mover.Step(fresh[i], (float)GameSession.Dt);
                }
            Place(Mover.S);
            gs.SendOwnState(PeerId, Mover.S, false);
            NetFlags = (Feel("shadow") ? 64 : 0) | (Feel("jump") ? 128 : 0);
        }

        void Place(in PlayerMoveState s)
        {
            Position = s.Pos;
            var hv = new Vec3(s.Vel.X, 0, s.Vel.Z);
            if (hv.LengthSquared() > 0.01f)
            {
                Facing = Vec3.Normalize(hv);
                Rotation = Quat.CreateFromAxisAngle(Vec3.UnitY, (float)Math.Atan2(-Facing.X, -Facing.Z));
            }
        }

        /// <summary>Owner: switch this puppet to the predicted driver (GameSession.FindPredBody).</summary>
        public void MakePredicted(Func<PhysicsScene> scene, MoveProfile pf)
        {
            PredictedLocally = true;
            Mover = new KinematicMover(scene, pf, GetComponent<CapsuleCollider>(), Position);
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
                Mover.S = new PlayerMoveState { Pos = pos, Crisp = CrispState.Fresh, Frame = Mover.S.Frame };
        }

        /// <summary>Horizontal speed of the mover (labs).</summary>
        public double MoverHSpeed => Mover == null ? 0.0 : new Vec2(Mover.S.Vel.X, Mover.S.Vel.Z).Length();
    }
}
