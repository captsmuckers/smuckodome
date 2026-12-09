using SmuckoDome.Core.Gd;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Game.Space
{
    /// <summary>
    /// The ONE place where Godot space becomes Unity space (CONVENTIONS "Coordinates").
    /// Godot: right-handed, +Y up, -Z forward. Unity: left-handed, +Y up, +Z forward. Mirroring Z maps one onto the
    /// other with "forward" staying forward: Godot (x, y, z) is Unity (x, y, -z). A Godot yaw of a radians
    /// (rotation.y, counter-clockwise seen from above) is a Unity yaw of -a in degrees (clockwise seen from above).
    /// Game logic never calls these; only engine adapters (Build, entities, physics queries, camera) and visuals do.
    /// </summary>
    public static class GdSpace
    {
        public static Vector3 ToUnity(this Vec3 v) => new Vector3(v.X, v.Y, -v.Z);
        public static Vec3 ToGd(this Vector3 v) => new Vec3(v.x, v.y, -v.z);
        /// <summary>Directions and sizes use the same flip (a size's sign is meaningless: use ToUnitySize for scales).</summary>
        public static Vector3 ToUnitySize(this Vec3 s) => new Vector3(s.X, s.Y, s.Z);
        /// <summary>Godot quaternion (x, y, z, w) to Unity: mirror across Z = negate x and y.</summary>
        public static Quaternion ToUnity(this Quat q) => new Quaternion(-q.X, -q.Y, q.Z, q.W);
        public static Quat ToGd(this Quaternion q) => new Quat(-q.x, -q.y, q.z, q.w);
        /// <summary>Godot yaw (radians) to a Unity rotation about +Y.</summary>
        public static Quaternion YawToUnity(double godotYawRad) => Quaternion.Euler(0f, (float)(-godotYawRad * 180.0 / System.Math.PI), 0f);
        /// <summary>Godot rotation_degrees (default order YXZ: R = Ry * Rx * Rz) to Unity. Unity's Euler applies Z, X, Y,
        /// which is the same R = Ry * Rx * Rz; mirroring Z negates the X and Y angles and keeps Z.
        /// Phase 2 adds a test against Godot Basis.from_euler output before anything relies on it.</summary>
        public static Quaternion EulerDegToUnity(Vec3 rotDeg) => Quaternion.Euler(-rotDeg.X, -rotDeg.Y, rotDeg.Z);
        public static Color ToUnity(this Rgba c) => new Color(c.R, c.G, c.B, c.A);
        public static Rgba ToGd(this Color c) => new Rgba(c.r, c.g, c.b, c.a);
        public static Vector2 ToUnity(this Vec2 v) => new Vector2(v.X, v.Y);
    }
}
