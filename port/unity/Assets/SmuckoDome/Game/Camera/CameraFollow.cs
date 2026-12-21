using System;
using SmuckoDome.Core.Feel;
using SmuckoDome.Core.Gd;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Game.Camera
{
    /// <summary>
    /// TODO-L2 (card L2-02, Core/Feel/CameraFollow.cs with golden data): minimal hand port of camera_rig.gd:226-241
    /// _profile_follow: the body's drawn velocity, the lead ahead of travel, the drop while falling and the speed FOV.
    /// Party has none of them (lead 0, fall_drop 0, speed_fov 0). Godot space.
    /// </summary>
    public sealed class CameraFollow
    {
        Vec3 _bodyPrev = GdVec.Inf;
        Vec3 _bodyV;
        public Vec3 Lead;
        public double Drop;
        public double SpeedFov;

        public void Reset()
        {
            _bodyPrev = GdVec.Inf;
            Lead = Vec3.Zero;
            Drop = 0.0;
            SpeedFov = 0.0;
        }

        public void Step(Vec3 bp, CamProfile pc, double walk, bool onFoot, double dt)
        {
            if (!float.IsFinite(_bodyPrev.X) || Vec3.Distance(bp, _bodyPrev) > 3f || dt <= 0.0)
            {
                _bodyPrev = bp;
                return;
            }
            _bodyV = Vec3.Lerp(_bodyV, (bp - _bodyPrev) / (float)dt, (float)(1.0 - Math.Exp(-10.0 * dt)));
            _bodyPrev = bp;
            var hv = new Vec3(_bodyV.X, 0, _bodyV.Z);
            var leadWant = onFoot ? hv * 0.15f : Vec3.Zero;
            if (leadWant.Length() > pc.Lead)
                leadWant = leadWant.Length() > 0f ? Vec3.Normalize(leadWant) * (float)pc.Lead : Vec3.Zero;
            Lead = Vec3.Lerp(Lead, leadWant, (float)(1.0 - Math.Exp(-4.0 * dt)));
            double fall = onFoot ? GdMath.Clamp((-_bodyV.Y - 2.0) / 6.0, 0.0, 1.0) : 0.0;
            Drop = GdMath.Lerp(Drop, pc.FallDrop * fall, 1.0 - Math.Exp(-4.0 * dt));
            double fast = onFoot ? GdMath.Clamp((hv.Length() - walk * 1.1) / (walk * 0.25), 0.0, 1.0) : 0.0;
            SpeedFov = GdMath.Lerp(SpeedFov, pc.SpeedFov * fast, 1.0 - Math.Exp(-6.0 * dt));
        }
    }
}
