using System;
using System.Numerics;

namespace SmuckoDome.Core.Gd
{
    /// <summary>
    /// Godot Vector2 / Vector3 methods for System.Numerics vectors (32-bit floats, like Godot's real_t).
    /// Formulas follow Godot 4.7 core/math/vector3.h, vector2.h and basis.cpp so results match to the last bit in
    /// most cases; golden tests compare vectors with a 1e-5 tolerance anyway (SIMD may sum a dot product in a
    /// different order). All vectors in game logic are in GODOT space (right-handed, -Z forward); see CONVENTIONS.
    /// Use the GDScript name: <c>v.Normalized()</c>, <c>v.Rotated(axis, a)</c>, <c>v.LimitLength(1)</c>...
    /// </summary>
    public static class GdVec
    {
        public static readonly Vector3 Up = new Vector3(0, 1, 0);
        public static readonly Vector3 Down = new Vector3(0, -1, 0);
        /// <summary>Godot Vector3.FORWARD is (0, 0, -1).</summary>
        public static readonly Vector3 Forward = new Vector3(0, 0, -1);
        public static readonly Vector3 Back = new Vector3(0, 0, 1);
        public static readonly Vector3 Left = new Vector3(-1, 0, 0);
        public static readonly Vector3 Right = new Vector3(1, 0, 0);
        public static readonly Vector3 Inf = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);

        // ------------------------------------------------------------------ Vector3

        /// <summary><c>normalized()</c>: the zero vector stays zero (System.Numerics.Vector3.Normalize gives NaN).</summary>
        public static Vector3 Normalized(this Vector3 v)
        {
            float l = v.X * v.X + v.Y * v.Y + v.Z * v.Z;
            if (l == 0f) return Vector3.Zero;
            l = MathF.Sqrt(l);
            return new Vector3(v.X / l, v.Y / l, v.Z / l);
        }

        public static float LengthGd(this Vector3 v) => MathF.Sqrt(v.X * v.X + v.Y * v.Y + v.Z * v.Z);
        public static float DistanceTo(this Vector3 a, Vector3 b) => (b - a).LengthGd();
        public static float DistanceSquaredTo(this Vector3 a, Vector3 b) => (b - a).LengthSquared();
        public static float Dot(this Vector3 a, Vector3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        public static Vector3 Cross(this Vector3 a, Vector3 b)
            => new Vector3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);

        /// <summary><c>lerp(to, w)</c>: per component, unclamped.</summary>
        public static Vector3 Lerp(this Vector3 a, Vector3 b, double w)
        {
            float t = (float)w;
            return new Vector3(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t);
        }

        /// <summary><c>limit_length(len = 1.0)</c>.</summary>
        public static Vector3 LimitLength(this Vector3 v, double len = 1.0)
        {
            float l = v.LengthGd();
            float m = (float)len;
            if (l > 0f && m < l) { v /= l; v *= m; }
            return v;
        }

        /// <summary><c>move_toward(to, delta)</c>.</summary>
        public static Vector3 MoveToward(this Vector3 v, Vector3 to, double delta)
        {
            Vector3 vd = to - v;
            float len = vd.LengthGd();
            return len <= (float)delta || len < (float)GdMath.CMP_EPSILON ? to : v + vd / len * (float)delta;
        }

        /// <summary><c>rotated(axis, angle)</c>: builds Basis(axis, angle) like basis.cpp set_axis_angle. axis must be normalized.</summary>
        public static Vector3 Rotated(this Vector3 v, Vector3 axis, double angle)
        {
            float a = (float)angle;
            float xx = axis.X * axis.X, yy = axis.Y * axis.Y, zz = axis.Z * axis.Z;
            float c = MathF.Cos(a), s = MathF.Sin(a), t = 1f - c;
            float r00 = xx + c * (1f - xx), r11 = yy + c * (1f - yy), r22 = zz + c * (1f - zz);
            float xyzt = axis.X * axis.Y * t, zyxs = axis.Z * s;
            float r01 = xyzt - zyxs, r10 = xyzt + zyxs;
            xyzt = axis.X * axis.Z * t; zyxs = axis.Y * s;
            float r02 = xyzt + zyxs, r20 = xyzt - zyxs;
            xyzt = axis.Y * axis.Z * t; zyxs = axis.X * s;
            float r12 = xyzt - zyxs, r21 = xyzt + zyxs;
            return new Vector3(r00 * v.X + r01 * v.Y + r02 * v.Z, r10 * v.X + r11 * v.Y + r12 * v.Z, r20 * v.X + r21 * v.Y + r22 * v.Z);
        }

        /// <summary><c>angle_to(to)</c>: unsigned radians.</summary>
        public static float AngleTo(this Vector3 a, Vector3 b) => MathF.Atan2(a.Cross(b).LengthGd(), a.Dot(b));

        /// <summary><c>signed_angle_to(to, axis)</c>.</summary>
        public static float SignedAngleTo(this Vector3 a, Vector3 b, Vector3 axis)
        {
            Vector3 c = a.Cross(b);
            float u = MathF.Atan2(c.LengthGd(), a.Dot(b));
            return c.Dot(axis) < 0f ? -u : u;
        }

        /// <summary><c>slide(n)</c>: v - n * v.dot(n).</summary>
        public static Vector3 Slide(this Vector3 v, Vector3 n) => v - n * v.Dot(n);
        /// <summary><c>reflect(n)</c>: 2 * n * v.dot(n) - v.</summary>
        public static Vector3 Reflect(this Vector3 v, Vector3 n) => 2f * n * v.Dot(n) - v;
        /// <summary><c>bounce(n)</c>: -reflect(n).</summary>
        public static Vector3 Bounce(this Vector3 v, Vector3 n) => -v.Reflect(n);

        public static bool IsEqualApprox(this Vector3 a, Vector3 b)
            => GdMath.IsEqualApprox(a.X, b.X) && GdMath.IsEqualApprox(a.Y, b.Y) && GdMath.IsEqualApprox(a.Z, b.Z);
        public static bool IsFinite(this Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

        /// <summary>The (x, z) floor-plan part, as GDScript writes <c>Vector2(v.x, v.z)</c>.</summary>
        public static Vector2 Xz(this Vector3 v) => new Vector2(v.X, v.Z);

        // ------------------------------------------------------------------ Vector2

        public static Vector2 Normalized(this Vector2 v)
        {
            float l = v.X * v.X + v.Y * v.Y;
            if (l == 0f) return Vector2.Zero;
            l = MathF.Sqrt(l);
            return new Vector2(v.X / l, v.Y / l);
        }

        public static float LengthGd(this Vector2 v) => MathF.Sqrt(v.X * v.X + v.Y * v.Y);
        public static float DistanceTo(this Vector2 a, Vector2 b) => (b - a).LengthGd();
        public static float Dot(this Vector2 a, Vector2 b) => a.X * b.X + a.Y * b.Y;
        /// <summary>2D <c>cross(to)</c>: x * to.y - y * to.x.</summary>
        public static float Cross(this Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;
        /// <summary><c>angle()</c>: atan2(y, x).</summary>
        public static float Angle(this Vector2 v) => MathF.Atan2(v.Y, v.X);
        /// <summary><c>angle_to(to)</c>: atan2(cross, dot).</summary>
        public static float AngleTo(this Vector2 a, Vector2 b) => MathF.Atan2(a.Cross(b), a.Dot(b));

        public static Vector2 Lerp(this Vector2 a, Vector2 b, double w)
        {
            float t = (float)w;
            return new Vector2(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
        }

        public static Vector2 LimitLength(this Vector2 v, double len = 1.0)
        {
            float l = v.LengthGd();
            float m = (float)len;
            if (l > 0f && m < l) { v /= l; v *= m; }
            return v;
        }

        public static Vector2 MoveToward(this Vector2 v, Vector2 to, double delta)
        {
            Vector2 vd = to - v;
            float len = vd.LengthGd();
            return len <= (float)delta || len < (float)GdMath.CMP_EPSILON ? to : v + vd / len * (float)delta;
        }

        /// <summary><c>rotated(angle)</c>.</summary>
        public static Vector2 Rotated(this Vector2 v, double angle)
        {
            float s = MathF.Sin((float)angle), c = MathF.Cos((float)angle);
            return new Vector2(v.X * c - v.Y * s, v.X * s + v.Y * c);
        }

        public static bool IsEqualApprox(this Vector2 a, Vector2 b)
            => GdMath.IsEqualApprox(a.X, b.X) && GdMath.IsEqualApprox(a.Y, b.Y);
    }
}
