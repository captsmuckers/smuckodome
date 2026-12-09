using System;
using System.Collections;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Procgen
{
    /// <summary>
    /// scripts/procgen/seeded.gd:136-231, the symmetry helpers (team-fair / seat-fair layouts). No draws, so they never
    /// shift a stream. Typed overloads for Vector3 (world), Vector2 (x, z floor plan: .Y is z), Rect2 (x, z floor rect)
    /// and Aabb; the <c>object</c> overloads take any of those or a list of them (copied element-wise into a
    /// <c>List&lt;object&gt;</c>), like the GDScript Array case. Yaws are Node3D.rotation.y (radians; facing -Z at 0).
    /// Mirrors compute in double (GDScript float) and store to float, exactly as Godot does: bit-exact.
    /// </summary>
    public sealed partial class Seeded
    {
        // ---------------------------------------------------------------- mirror_x (seeded.gd:141-155)

        /// <summary>seeded.gd:144-145 mirror_x on a Vector3: x -> 2*at - x.</summary>
        public static Vector3 MirrorX(Vector3 v, double at = 0.0) => new Vector3((float)(2.0 * at - v.X), v.Y, v.Z);

        /// <summary>seeded.gd:146-147 mirror_x on a Vector2.</summary>
        public static Vector2 MirrorX(Vector2 v, double at = 0.0) => new Vector2((float)(2.0 * at - v.X), v.Y);

        /// <summary>seeded.gd:148-149 mirror_x on a Rect2 (the rect's far edge becomes its near edge).</summary>
        public static Rect2 MirrorX(Rect2 v, double at = 0.0)
            => new Rect2((float)(2.0 * at - v.Position.X - v.Size.X), v.Position.Y, v.Size.X, v.Size.Y);

        /// <summary>seeded.gd:150-151 mirror_x on an AABB.</summary>
        public static Aabb MirrorX(Aabb v, double at = 0.0)
            => new Aabb(new Vector3((float)(2.0 * at - v.Position.X - v.Size.X), v.Position.Y, v.Position.Z), v.Size);

        /// <summary>seeded.gd:141-155 mirror_x on a loose value: Vector3 / Vector2 / Rect2 / Aabb, or a list of them
        /// (seeded.gd:152-153, element-wise, returns List&lt;object&gt;). Anything else: returned unchanged (Godot push_error).</summary>
        public static object MirrorX(object v, double at = 0.0)
        {
            switch (v)
            {
                case Vector3 a: return MirrorX(a, at);
                case Vector2 a: return MirrorX(a, at);
                case Rect2 a: return MirrorX(a, at);
                case Aabb a: return MirrorX(a, at);
                case IEnumerable list:
                    var o = new List<object>();
                    foreach (object e in list)
                        o.Add(MirrorX(e, at));
                    return o;
            }
            return v;
        }

        // ---------------------------------------------------------------- mirror_z (seeded.gd:158-172)

        /// <summary>seeded.gd:161-162 mirror_z on a Vector3: z -> 2*at - z.</summary>
        public static Vector3 MirrorZ(Vector3 v, double at = 0.0) => new Vector3(v.X, v.Y, (float)(2.0 * at - v.Z));

        /// <summary>seeded.gd:163-164 mirror_z on a Vector2 (its .Y is z).</summary>
        public static Vector2 MirrorZ(Vector2 v, double at = 0.0) => new Vector2(v.X, (float)(2.0 * at - v.Y));

        /// <summary>seeded.gd:165-166 mirror_z on a Rect2.</summary>
        public static Rect2 MirrorZ(Rect2 v, double at = 0.0)
            => new Rect2(v.Position.X, (float)(2.0 * at - v.Position.Y - v.Size.Y), v.Size.X, v.Size.Y);

        /// <summary>seeded.gd:167-168 mirror_z on an AABB.</summary>
        public static Aabb MirrorZ(Aabb v, double at = 0.0)
            => new Aabb(new Vector3(v.Position.X, v.Position.Y, (float)(2.0 * at - v.Position.Z - v.Size.Z)), v.Size);

        /// <summary>seeded.gd:158-172 mirror_z on a loose value (see <see cref="MirrorX(object, double)"/>).</summary>
        public static object MirrorZ(object v, double at = 0.0)
        {
            switch (v)
            {
                case Vector3 a: return MirrorZ(a, at);
                case Vector2 a: return MirrorZ(a, at);
                case Rect2 a: return MirrorZ(a, at);
                case Aabb a: return MirrorZ(a, at);
                case IEnumerable list:
                    var o = new List<object>();
                    foreach (object e in list)
                        o.Add(MirrorZ(e, at));
                    return o;
            }
            return v;
        }

        // ---------------------------------------------------------------- yaws

        /// <summary>seeded.gd:176-177 yaw_mirror_x: -yaw.</summary>
        public static double YawMirrorX(double yaw) => -yaw;

        /// <summary>seeded.gd:181-182 yaw_mirror_z: wrapf(PI - yaw, -PI, PI).</summary>
        public static double YawMirrorZ(double yaw) => GdMath.Wrapf(GdMath.PI - yaw, -GdMath.PI, GdMath.PI);

        /// <summary>seeded.gd:213-214 yaw_rotate_n: wrapf(yaw + k * TAU / n, -PI, PI) (k posmod n, n at least 1).</summary>
        public static double YawRotateN(double yaw, int k, int n)
        {
            long m = Math.Max(n, 1);
            return GdMath.Wrapf(yaw + GdMath.TAU * (double)GdMath.PosMod(k, m) / (double)m, -GdMath.PI, GdMath.PI);
        }

        // ---------------------------------------------------------------- rotate_n (seeded.gd:188-209)

        /// <summary>seeded.gd:189 the turn angle: TAU * posmod(k, max(n, 1)) / max(n, 1).</summary>
        static double TurnAngle(int k, int n)
        {
            long m = Math.Max(n, 1);
            return GdMath.TAU * (double)GdMath.PosMod(k, m) / (double)m;
        }

        /// <summary>seeded.gd:191-192 rotate_n on a Vector3: (v - center) turned about +Y by the slice angle, + center,
        /// snapped to 1e-6 (seeded.gd:226-227 _snap_v3).</summary>
        public static Vector3 RotateN(Vector3 v, int k, int n, Vector3 center = default)
            => SnapV3((v - center).Rotated(GdVec.Up, TurnAngle(k, n)) + center);

        /// <summary>seeded.gd:193-195 rotate_n on a Vector2 (x, z): +a about +Y is -a in the x-y plane; snapped
        /// (seeded.gd:230-231 _snap_v2). Only center.X and center.Z are used.</summary>
        public static Vector2 RotateN(Vector2 v, int k, int n, Vector3 center = default)
        {
            var c2 = new Vector2(center.X, center.Z);
            return SnapV2((v - c2).Rotated(-TurnAngle(k, n)) + c2);
        }

        /// <summary>seeded.gd:196-200 rotate_n on a Rect2: the box round its four turned corners (position first, then
        /// (end.x, pos.y), end, (pos.x, end.y)).</summary>
        public static Rect2 RotateN(Rect2 v, int k, int n, Vector3 center = default)
        {
            var r = new Rect2(RotateN(v.Position, k, n, center), Vector2.Zero);
            Vector2 end = v.End;
            r = r.Expand(RotateN(new Vector2(end.X, v.Position.Y), k, n, center));
            r = r.Expand(RotateN(end, k, n, center));
            r = r.Expand(RotateN(new Vector2(v.Position.X, end.Y), k, n, center));
            return r;
        }

        /// <summary>seeded.gd:201-205 rotate_n on an AABB: the box round its eight turned corners (endpoint 0 first).</summary>
        public static Aabb RotateN(Aabb v, int k, int n, Vector3 center = default)
        {
            var b = new Aabb(RotateN(v.Position, k, n, center), Vector3.Zero);
            for (int e = 1; e < 8; e++)
                b = b.Expand(RotateN(v.GetEndpoint(e), k, n, center));
            return b;
        }

        /// <summary>seeded.gd:188-209 rotate_n on a loose value (Vector3 / Vector2 / Rect2 / Aabb or a list of them,
        /// element-wise into a List&lt;object&gt;). Anything else: returned unchanged.</summary>
        public static object RotateN(object v, int k, int n, Vector3 center = default)
        {
            switch (v)
            {
                case Vector3 a: return RotateN(a, k, n, center);
                case Vector2 a: return RotateN(a, k, n, center);
                case Rect2 a: return RotateN(a, k, n, center);
                case Aabb a: return RotateN(a, k, n, center);
                case IEnumerable list:
                    var o = new List<object>();
                    foreach (object e in list)
                        o.Add(RotateN(e, k, n, center));
                    return o;
            }
            return v;
        }

        // ---------------------------------------------------------------- ring (seeded.gd:218-222)

        /// <summary>seeded.gd:218-222 ring: all max(n, 1) copies rotate_n(v, k, n, center), k = 0 .. n-1.</summary>
        public static List<T> Ring<T>(T v, int n, Vector3 center = default) where T : notnull
        {
            var o = new List<T>();
            for (int k = 0; k < Math.Max(n, 1); k++)
                o.Add((T)RotateN((object)v, k, n, center));
            return o;
        }

        static Vector3 SnapV3(Vector3 v)
            => new Vector3((float)GdMath.Snapped(v.X, 1e-6), (float)GdMath.Snapped(v.Y, 1e-6), (float)GdMath.Snapped(v.Z, 1e-6));

        static Vector2 SnapV2(Vector2 v) => new Vector2((float)GdMath.Snapped(v.X, 1e-6), (float)GdMath.Snapped(v.Y, 1e-6));
    }
}
