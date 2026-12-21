using System;
using SmuckoDome.Core.Gd;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Game.Camera
{
    /// <summary>
    /// TODO-L2 (card L2-01, Core/Feel/CameraMath.cs with golden data): minimal hand port of camera_rig.gd's static math
    /// (:244-285, :305-308) so the rig works now. Replace with the core version when the card lands; the signatures
    /// here follow the GDScript so the swap is mechanical. Godot space.
    /// </summary>
    public static class CameraMath
    {
        public const double PitchMin = -70.0;
        public const double PitchMax = 40.0;
        public const double UpShorten = 0.4;
        public const double UpRaise = 0.7;
        public const double DistMin = 2.5;
        public const double DistMax = 16.0;
        public const double RoomMargin = 0.35;

        /// <summary>camera_rig.gd:305-306 _up: 0 at level or below, 1 looking up at PITCH_MAX.</summary>
        public static double Up(double pitchDeg) => GdMath.Clamp(pitchDeg / PitchMax, 0.0, 1.0);

        /// <summary>The rig's basis as Basis.from_euler(Vector3(pitch, yaw, 0)) (YXZ: R = Ry * Rx).</summary>
        public static Quat Basis(double yawRad, double pitchDeg, double rollRad = 0.0)
            => Quat.CreateFromAxisAngle(Vec3.UnitY, (float)yawRad)
               * Quat.CreateFromAxisAngle(Vec3.UnitX, (float)(pitchDeg * Math.PI / 180.0))
               * Quat.CreateFromAxisAngle(Vec3.UnitZ, (float)rollRad);

        /// <summary>camera_rig.gd:277-283 view: [camera position, aim] for a body at body_pos on open ground.</summary>
        public static (Vec3 Cam, Vec3 Aim) View(Vec3 bodyPos, double yawRad, double pitchDeg, double arm = 7.5)
        {
            pitchDeg = GdMath.Clamp(pitchDeg, PitchMin, PitchMax);
            double up = Up(pitchDeg);
            var b = Basis(yawRad, pitchDeg);
            var bz = Vec3.Transform(Vec3.UnitZ, b);
            var pivot = bodyPos + Vec3.UnitY * (float)(0.9 + UpRaise * up);
            return (pivot + bz * (float)(arm * GdMath.Lerp(1.0, UpShorten, up)), -bz);
        }

        /// <summary>camera_rig.gd:308-310 to_world: the stick (x right, y back) turned by the camera yaw.</summary>
        public static Vec2 ToWorld(Vec2 stick, double yawRad)
        {
            var w = Vec3.Transform(new Vec3(stick.X, 0, stick.Y), Quat.CreateFromAxisAngle(Vec3.UnitY, (float)yawRad));
            return new Vec2(w.X, w.Z);
        }

        /// <summary>camera_rig.gd:258-261 room_clamp.</summary>
        public static Vec3 RoomClamp(Vec3 p, Aabb box, double m)
        {
            var lo = box.Position + Vec3.One * (float)m;
            var hi = box.Position + box.Size - Vec3.One * (float)m;
            return new Vec3((float)GdMath.Clamp(p.X, lo.X, Math.Max(lo.X, hi.X)), (float)GdMath.Clamp(p.Y, lo.Y, Math.Max(lo.Y, hi.Y)),
                (float)GdMath.Clamp(p.Z, lo.Z, Math.Max(lo.Z, hi.Z)));
        }

        /// <summary>camera_rig.gd:265-272 room_exit.</summary>
        public static double RoomExit(Vec3 o, Vec3 d, Aabb box, double m)
        {
            double t = double.PositiveInfinity;
            var end = box.Position + box.Size;
            for (int a = 0; a < 3; a++)
            {
                double da = a == 0 ? d.X : a == 1 ? d.Y : d.Z;
                double oa = a == 0 ? o.X : a == 1 ? o.Y : o.Z;
                double ea = a == 0 ? end.X : a == 1 ? end.Y : end.Z;
                double pa = a == 0 ? box.Position.X : a == 1 ? box.Position.Y : box.Position.Z;
                if (da > 1e-6)
                    t = Math.Min(t, (ea - m - oa) / da);
                else if (da < -1e-6)
                    t = Math.Min(t, (pa + m - oa) / da);
            }
            return Math.Max(t, 0.0);
        }
    }
}
