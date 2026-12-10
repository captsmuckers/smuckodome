using System;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Feel
{
    /// <summary>
    /// The engine-free math of scripts/camera_rig.gd: the orbit limits, the cam_bounds room clamp and exit, the
    /// open-ground view for labs and bots, the stick-to-world turn and the look-up fraction. Godot space; vectors are
    /// 32-bit like Godot's, with the casts where GDScript stores a float into a vector or a Basis.
    /// </summary>
    public static class CameraMath
    {
        /// <summary>camera_rig.gd:7</summary>
        public const double PitchMin = -70.0;
        /// <summary>camera_rig.gd:8 look up to throw / shoot high (Big Rick's mouth, the hoop, the RPG)</summary>
        public const double PitchMax = 40.0;
        /// <summary>camera_rig.gd:9 looking up: at PITCH_MAX the arm is this fraction of `dist`...</summary>
        public const double UpShorten = 0.4;
        /// <summary>camera_rig.gd:10 ...and the pivot this much higher, so the camera swings under you, not into the ground</summary>
        public const double UpRaise = 0.7;
        /// <summary>camera_rig.gd:11</summary>
        public const double DistMin = 2.5;
        /// <summary>camera_rig.gd:12</summary>
        public const double DistMax = 16.0;
        /// <summary>camera_rig.gd:244 the camera keeps this far inside a mode's cam_bounds room (its sphere is 0.25)</summary>
        public const double RoomMargin = 0.35;
        /// <summary>camera_rig.gd:20 the rig's starting yaw (radians; 0 = camera behind, looking toward -Z).</summary>
        public const double DefaultYaw = 0.0;
        /// <summary>camera_rig.gd:21 the rig's starting pitch (degrees).</summary>
        public const double DefaultPitch = -22.0;

        /// <summary>camera_rig.gd:247-251 room_clamp: p moved inside <paramref name="box"/> shrunk by m on every side
        /// (a side thinner than 2 m pins to its low face).</summary>
        public static Vector3 RoomClamp(Vector3 p, Aabb box, double m)
        {
            float mf = (float)m;
            Vector3 lo = box.Position + Vector3.One * mf;
            Vector3 hi = box.End - Vector3.One * mf;
            return new Vector3(
                (float)GdMath.Clamp(p.X, lo.X, Math.Max(lo.X, hi.X)),
                (float)GdMath.Clamp(p.Y, lo.Y, Math.Max(lo.Y, hi.Y)),
                (float)GdMath.Clamp(p.Z, lo.Z, Math.Max(lo.Z, hi.Z)));
        }

        /// <summary>camera_rig.gd:254-262 room_exit: how far from o (inside <paramref name="box"/>) along unit d until
        /// m short of the box's side (+inf for a zero d, never below 0).</summary>
        public static double RoomExit(Vector3 o, Vector3 d, Aabb box, double m)
        {
            double t = double.PositiveInfinity;
            Vector3 end = box.End;
            for (int a = 0; a < 3; a++)
            {
                double da = Comp(d, a);
                if (da > 1e-6)
                    t = Math.Min(t, (Comp(end, a) - m - Comp(o, a)) / da);
                else if (da < -1e-6)
                    t = Math.Min(t, (Comp(box.Position, a) + m - Comp(o, a)) / da);
            }
            return Math.Max(t, 0.0);
        }

        /// <summary>camera_rig.gd:265-267 _up: 0 at level or below, 1 looking up at PITCH_MAX.</summary>
        public static double Up(double pitchDeg) => GdMath.Clamp(pitchDeg / PitchMax, 0.0, 1.0);

        /// <summary>camera_rig.gd:278-284 view: labs and bots: (camera position, aim) this rig gives following a body at
        /// <paramref name="bodyPos"/> (open ground: no spring-arm hit). Pitch is clamped to the camera's range.</summary>
        public static (Vector3 Pos, Vector3 Aim) View(Vector3 bodyPos, double yawRad, double pitchDeg, double arm = 7.5)
        {
            pitchDeg = GdMath.Clamp(pitchDeg, PitchMin, PitchMax);
            double up = GdMath.Clamp(pitchDeg / PitchMax, 0.0, 1.0);
            Vector3 bz = FromEulerYxzZ((float)(pitchDeg * Math.PI / 180.0), (float)yawRad, 0f);
            Vector3 pivot = bodyPos + GdVec.Up * (float)(0.9 + UpRaise * up);
            return (pivot + bz * (float)arm * (float)GdMath.Lerp(1.0, UpShorten, up), -bz);
        }

        /// <summary>camera_rig.gd:305-308 to_world: stick / WASD (x right, y down = back) -> world direction on the
        /// ground, relative to a camera at <paramref name="yaw"/>: Basis(Vector3.UP, yaw) * Vector3(stick.x, 0, stick.y).</summary>
        public static Vector2 ToWorld(double yaw, Vector2 stick)
        {
            // Basis.set_axis_angle with the axis UP, in real_t: rows (c, 0, s), (0, 1, 0), (-s, 0, c).
            float a = (float)yaw;
            float c = MathF.Cos(a);
            float s = MathF.Sin(a);
            float x = stick.X, z = stick.Y;
            float wx = c * x + 0f * 0f + s * z;
            float wz = -s * x + 0f * 0f + c * z;
            return new Vector2(wx, wz);
        }

        static double Comp(Vector3 v, int a) => a == 0 ? v.X : (a == 1 ? v.Y : v.Z);

        /// <summary>Godot Basis.from_euler(v) (order YXZ: ymat * xmat * zmat, in real_t), returning its z column.</summary>
        static Vector3 FromEulerYxzZ(float ex, float ey, float ez)
        {
            float c = MathF.Cos(ex), s = MathF.Sin(ex);
            var xm = new float[,] { { 1, 0, 0 }, { 0, c, -s }, { 0, s, c } };
            c = MathF.Cos(ey);
            s = MathF.Sin(ey);
            var ym = new float[,] { { c, 0, s }, { 0, 1, 0 }, { -s, 0, c } };
            c = MathF.Cos(ez);
            s = MathF.Sin(ez);
            var zm = new float[,] { { c, -s, 0 }, { s, c, 0 }, { 0, 0, 1 } };
            var b = Mul(Mul(ym, xm), zm);
            return new Vector3(b[0, 2], b[1, 2], b[2, 2]);
        }

        /// <summary>Godot Basis operator*: r[i][j] = a[i][0] b[0][j] + a[i][1] b[1][j] + a[i][2] b[2][j] (float).</summary>
        static float[,] Mul(float[,] a, float[,] b)
        {
            var r = new float[3, 3];
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                    r[i, j] = b[0, j] * a[i, 0] + b[1, j] * a[i, 1] + b[2, j] * a[i, 2];
            return r;
        }
    }
}
