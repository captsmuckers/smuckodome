using System;
using System.Numerics;

namespace SmuckoDome.Core.Gd
{
    /// <summary>
    /// Godot Quaternion methods for System.Numerics.Quaternion (32-bit floats, Godot space). Formulas follow Godot 4.7
    /// core/math/quaternion.cpp / quaternion.h. Never use System.Numerics' own <c>Quaternion.Normalize</c>,
    /// <c>Slerp</c> or the <c>/</c> operator (that one is quaternion division, not a scale) in ported code.
    /// Checked against Godot by port/tests/Net/SnapshotTests.cs (golden/snap/quat).
    /// </summary>
    public static class GdQuat
    {
        public static readonly Quaternion Identity = new Quaternion(0, 0, 0, 1);

        /// <summary><c>dot(q)</c>.</summary>
        public static float DotGd(this Quaternion a, Quaternion b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z + a.W * b.W;

        /// <summary><c>length()</c>.</summary>
        public static float LengthGd(this Quaternion q) => MathF.Sqrt(q.DotGd(q));

        /// <summary><c>normalized()</c>: <c>*this / length()</c>, where <c>/ s</c> is <c>* (1.0f / s)</c>.
        /// A zero quaternion gives NaNs, as in Godot.</summary>
        public static Quaternion NormalizedGd(this Quaternion q)
        {
            float k = 1.0f / q.LengthGd();
            return new Quaternion(q.X * k, q.Y * k, q.Z * k, q.W * k);
        }

        /// <summary><c>slerp(to, weight)</c> (quaternion.cpp Quaternion::slerp; shortest way, linear when
        /// the two are closer than CMP_EPSILON).</summary>
        public static Quaternion SlerpGd(this Quaternion from, Quaternion to, double weight)
        {
            float w = (float)weight;
            float cosom = from.DotGd(to);
            Quaternion to1 = to;
            if (cosom < 0.0f)
            {
                cosom = -cosom;
                to1 = new Quaternion(-to.X, -to.Y, -to.Z, -to.W);
            }
            float scale0, scale1;
            if ((1.0f - cosom) > (float)GdMath.CMP_EPSILON)
            {
                float omega = MathF.Acos(cosom);
                float sinom = MathF.Sin(omega);
                scale0 = (float)(Math.Sin((1.0 - w) * omega) / sinom);
                scale1 = MathF.Sin(w * omega) / sinom;
            }
            else
            {
                scale0 = 1.0f - w;
                scale1 = w;
            }
            return new Quaternion(
                scale0 * from.X + scale1 * to1.X,
                scale0 * from.Y + scale1 * to1.Y,
                scale0 * from.Z + scale1 * to1.Z,
                scale0 * from.W + scale1 * to1.W);
        }

        /// <summary>One sign for q and -q (they are the same rotation): the first non-zero of w, x, y, z is made
        /// positive. Godot's Basis round trips may flip the sign; tests compare canonical forms.</summary>
        public static Quaternion Canonical(this Quaternion q)
        {
            float s = q.W != 0f ? q.W : q.X != 0f ? q.X : q.Y != 0f ? q.Y : q.Z;
            return s < 0f ? new Quaternion(-q.X, -q.Y, -q.Z, -q.W) : q;
        }
    }
}
