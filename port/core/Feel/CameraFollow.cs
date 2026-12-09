using System;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Feel
{
    /// <summary>
    /// scripts/camera_rig.gd:228-241 _profile_follow and its state (camera_rig.gd:54-58): the camera profile's moving
    /// parts, on foot only (party has none of them): the body's drawn velocity, the lead ahead of travel (platformer),
    /// the drop while falling (platformer) and the speed FOV (sprinting, sliding). The engine rig owns one and calls
    /// <see cref="ProfileFollow"/> every drawn frame.
    /// </summary>
    public sealed class CameraFollow
    {
        /// <summary>camera_rig.gd:54 _body_prev (INF until the first frame).</summary>
        public Vector3 BodyPrev = GdVec.Inf;
        /// <summary>camera_rig.gd:55 _body_v: your body's drawn velocity, smoothed.</summary>
        public Vector3 BodyV = Vector3.Zero;
        /// <summary>camera_rig.gd:56 _lead.</summary>
        public Vector3 Lead = Vector3.Zero;
        /// <summary>camera_rig.gd:57 _drop.</summary>
        public double Drop;
        /// <summary>camera_rig.gd:58 _sfov.</summary>
        public double SFov;

        /// <summary>camera_rig.gd:228-241 _profile_follow(bp, pc, on_foot, dt). <paramref name="walk"/> =
        /// Profiles.move(game.mode).walk (the mode's MoveProfile.Walk).</summary>
        public void ProfileFollow(Vector3 bp, CamProfile pc, double walk, bool onFoot, double dt)
        {
            if (BodyPrev == GdVec.Inf || bp.DistanceTo(BodyPrev) > 3.0 || dt <= 0.0)
            {
                BodyPrev = bp;   // (first frame, or a teleport: no velocity spike)
                return;
            }
            BodyV = BodyV.Lerp((bp - BodyPrev) / (float)dt, 1.0 - Math.Exp(-10.0 * dt));
            BodyPrev = bp;
            Vector3 hv = new Vector3(BodyV.X, 0f, BodyV.Z);
            Vector3 leadWant = onFoot ? hv * 0.15f : Vector3.Zero;
            Lead = Lead.Lerp(leadWant.LimitLength(pc.Lead), 1.0 - Math.Exp(-4.0 * dt));
            double fall = onFoot ? GdMath.Clamp((-(double)BodyV.Y - 2.0) / 6.0, 0.0, 1.0) : 0.0;
            Drop = GdMath.Lerp(Drop, pc.FallDrop * fall, 1.0 - Math.Exp(-4.0 * dt));
            double fast = onFoot ? GdMath.Clamp((hv.LengthGd() - walk * 1.1) / (walk * 0.25), 0.0, 1.0) : 0.0;
            SFov = GdMath.Lerp(SFov, pc.SpeedFov * fast, 1.0 - Math.Exp(-6.0 * dt));
        }
    }
}
