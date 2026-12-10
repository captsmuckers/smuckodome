using System;
using System.Numerics;

namespace SmuckoDome.Core.Modes.Elevator
{
    /// <summary>
    /// A Godot Transform3D in 32-bit floats, row-major like Godot's Basis (rows[r][c]), with the few operations
    /// elevator.gd uses: Basis.from_euler (YXZ), Basis(axis, angle), basis * basis, xform * vector, xform * xform and
    /// affine_inverse. The arithmetic follows core/math/basis.cpp / transform_3d.cpp term by term.
    /// </summary>
    public readonly struct ElvXf
    {
        public readonly float M00, M01, M02, M10, M11, M12, M20, M21, M22;
        public readonly Vector3 Origin;

        public ElvXf(float m00, float m01, float m02, float m10, float m11, float m12, float m20, float m21, float m22, Vector3 origin)
        {
            M00 = m00; M01 = m01; M02 = m02;
            M10 = m10; M11 = m11; M12 = m12;
            M20 = m20; M21 = m21; M22 = m22;
            Origin = origin;
        }

        /// <summary>Transform3D() / Transform3D(Basis(), origin).</summary>
        public static ElvXf Identity(Vector3 origin = default) => new ElvXf(1, 0, 0, 0, 1, 0, 0, 0, 1, origin);

        /// <summary>basis.x (the first column).</summary>
        public Vector3 X => new Vector3(M00, M10, M20);
        /// <summary>basis.y (the second column).</summary>
        public Vector3 Y => new Vector3(M01, M11, M21);
        /// <summary>basis.z (the third column).</summary>
        public Vector3 Z => new Vector3(M02, M12, M22);

        public ElvXf WithOrigin(Vector3 o) => new ElvXf(M00, M01, M02, M10, M11, M12, M20, M21, M22, o);

        /// <summary>Basis.from_euler(e) with the default order YXZ: ymat * xmat * zmat (basis.cpp).</summary>
        public static ElvXf FromEuler(Vector3 e, Vector3 origin = default)
        {
            float c = MathF.Cos(e.X), s = MathF.Sin(e.X);
            var xm = new ElvXf(1, 0, 0, 0, c, -s, 0, s, c, default);
            c = MathF.Cos(e.Y); s = MathF.Sin(e.Y);
            var ym = new ElvXf(c, 0, s, 0, 1, 0, -s, 0, c, default);
            c = MathF.Cos(e.Z); s = MathF.Sin(e.Z);
            var zm = new ElvXf(c, -s, 0, s, c, 0, 0, 0, 1, default);
            return BasisMul(BasisMul(ym, xm), zm).WithOrigin(origin);
        }

        /// <summary>Basis(axis, angle) (Basis::set_axis_angle; the axis is a unit vector).</summary>
        public static ElvXf AxisAngle(Vector3 axis, float angle, Vector3 origin = default)
        {
            var sq = new Vector3(axis.X * axis.X, axis.Y * axis.Y, axis.Z * axis.Z);
            float cosine = MathF.Cos(angle);
            float m00 = sq.X + cosine * (1.0f - sq.X);
            float m11 = sq.Y + cosine * (1.0f - sq.Y);
            float m22 = sq.Z + cosine * (1.0f - sq.Z);
            float sine = MathF.Sin(angle);
            float t = 1 - cosine;
            float xyzt = axis.X * axis.Y * t;
            float zyxs = axis.Z * sine;
            float m01 = xyzt - zyxs;
            float m10 = xyzt + zyxs;
            xyzt = axis.X * axis.Z * t;
            zyxs = axis.Y * sine;
            float m02 = xyzt + zyxs;
            float m20 = xyzt - zyxs;
            xyzt = axis.Y * axis.Z * t;
            zyxs = axis.X * sine;
            float m12 = xyzt - zyxs;
            float m21 = xyzt + zyxs;
            return new ElvXf(m00, m01, m02, m10, m11, m12, m20, m21, m22, origin);
        }

        /// <summary>Basis * Basis (Basis::operator*: tdotx/tdoty/tdotz of each row).</summary>
        public static ElvXf BasisMul(ElvXf a, ElvXf b) => new ElvXf(
            b.M00 * a.M00 + b.M10 * a.M01 + b.M20 * a.M02, b.M01 * a.M00 + b.M11 * a.M01 + b.M21 * a.M02, b.M02 * a.M00 + b.M12 * a.M01 + b.M22 * a.M02,
            b.M00 * a.M10 + b.M10 * a.M11 + b.M20 * a.M12, b.M01 * a.M10 + b.M11 * a.M11 + b.M21 * a.M12, b.M02 * a.M10 + b.M12 * a.M11 + b.M22 * a.M12,
            b.M00 * a.M20 + b.M10 * a.M21 + b.M20 * a.M22, b.M01 * a.M20 + b.M11 * a.M21 + b.M21 * a.M22, b.M02 * a.M20 + b.M12 * a.M21 + b.M22 * a.M22,
            default);

        /// <summary>basis.xform(v): each row dotted with v.</summary>
        public Vector3 BasisXform(Vector3 v) => new Vector3(
            M00 * v.X + M01 * v.Y + M02 * v.Z,
            M10 * v.X + M11 * v.Y + M12 * v.Z,
            M20 * v.X + M21 * v.Y + M22 * v.Z);

        /// <summary>xf * v.</summary>
        public static Vector3 operator *(ElvXf a, Vector3 v) => a.BasisXform(v) + a.Origin;

        /// <summary>xf * xf (Transform3D::operator*=: origin = xform(b.origin), basis = a.basis * b.basis).</summary>
        public static ElvXf operator *(ElvXf a, ElvXf b) => BasisMul(a, b).WithOrigin(a * b.Origin);

        /// <summary>affine_inverse(): Basis::invert (cofactors) and origin = inv.xform(-origin).</summary>
        public ElvXf AffineInverse()
        {
            float co0 = M11 * M22 - M12 * M21;
            float co1 = M12 * M20 - M10 * M22;
            float co2 = M10 * M21 - M11 * M20;
            float det = M00 * co0 + M01 * co1 + M02 * co2;
            float s = 1.0f / det;
            var inv = new ElvXf(
                co0 * s, (M02 * M21 - M01 * M22) * s, (M01 * M12 - M02 * M11) * s,
                co1 * s, (M00 * M22 - M02 * M20) * s, (M02 * M10 - M00 * M12) * s,
                co2 * s, (M01 * M20 - M00 * M21) * s, (M00 * M11 - M01 * M10) * s,
                default);
            return inv.WithOrigin(inv.BasisXform(-Origin));
        }
    }

    /// <summary>
    /// A rigid body the rules read and push: a player (IsPlayer, Pid, PName...) or a prop (the safety-demo dummy, a large
    /// uncle). The engine copies the body's pose in before a tick and applies the logged forces after it. Tag names it in
    /// the call log: "p{pid}" for players, "prop", "uncle{n}".
    /// </summary>
    public sealed class ElvBody
    {
        public string Tag = "";
        public bool IsPlayer;
        public int Pid;
        public string PName = "";
        public Vector3 Pos;
        public Vector3 Vel;
        public double Mass = 60.0;
        public bool Eliminated;
        public bool Benched;
        public bool InVehicle;
        /// <summary>RigidBody3D.freeze (frozen bodies do not weigh on the floor).</summary>
        public bool Freeze;
        public double GravityScale = 1.0;
        public long ButtonMask = -1;
    }

    /// <summary>
    /// One engine call, in order (the PC mode applies them): Kind and its arguments.
    ///   say (Text, B big) / fx (Text kind, V pos, X scale) / sfx (Text kind, X pitch) / spawn (Text kind, V origin,
    ///   Text2 model, X mass; Text2 "" for none) / despawn (Text tag: "tile{i}", "prop", "beam") / force, imp (Text tag,
    ///   V) / knock (Text tag, X) / slip (Text tag, B) / respawn (Text tag, V) / pies (I count) / reskin (I tile, Text
    ///   "crack"/"lava"/"tile") / flag (I tile, B) / event (Text name) / led (Text button id, Text2 text) /
    ///   flash (I pid, Text button id, Text2 text).
    /// </summary>
    public sealed class ElvCall
    {
        public string Kind = "";
        public string Text = "";
        public string Text2 = "";
        public int I;
        public Vector3 V;
        public double X;
        public bool B;
    }
}
