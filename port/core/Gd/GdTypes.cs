using System;
using System.Numerics;

namespace SmuckoDome.Core.Gd
{
    /// <summary>Godot <c>AABB</c> (position + size, 32-bit). Godot space. has_point is inclusive of the far end.</summary>
    public struct Aabb
    {
        public Vector3 Position;
        public Vector3 Size;

        public Aabb(Vector3 position, Vector3 size) { Position = position; Size = size; }

        public Vector3 End => Position + Size;
        public Vector3 GetCenter() => Position + Size * 0.5f;

        public bool HasPoint(Vector3 p)
            => !(p.X < Position.X || p.Y < Position.Y || p.Z < Position.Z
                 || p.X > (float)(Position.X + Size.X) || p.Y > (float)(Position.Y + Size.Y) || p.Z > (float)(Position.Z + Size.Z));

        public Aabb Grow(float by)
            => new Aabb(Position - new Vector3(by, by, by), Size + new Vector3(by, by, by) * 2f);

        /// <summary><c>merge(with)</c>: the box round both (a default AABB() at the origin counts as a point there).</summary>
        public Aabb Merge(Aabb o)
        {
            Vector3 beg = Vector3.Min(Position, o.Position);
            Vector3 end = Vector3.Max(End, o.End);
            return new Aabb(beg, end - beg);
        }

        /// <summary><c>expand(point)</c>.</summary>
        public Aabb Expand(Vector3 p)
        {
            Vector3 beg = Vector3.Min(Position, p);
            Vector3 end = Vector3.Max(End, p);
            return new Aabb(beg, end - beg);
        }

        public bool Intersects(Aabb o)
            => !(Position.X >= (float)(o.Position.X + o.Size.X) || (float)(Position.X + Size.X) <= o.Position.X
                 || Position.Y >= (float)(o.Position.Y + o.Size.Y) || (float)(Position.Y + Size.Y) <= o.Position.Y
                 || Position.Z >= (float)(o.Position.Z + o.Size.Z) || (float)(Position.Z + Size.Z) <= o.Position.Z);

        /// <summary><c>get_endpoint(i)</c>, i = 0..7: bit 2 = x, bit 1 = y, bit 0 = z (Godot's order).</summary>
        public Vector3 GetEndpoint(int i)
            => new Vector3((i & 4) != 0 ? End.X : Position.X, (i & 2) != 0 ? End.Y : Position.Y, (i & 1) != 0 ? End.Z : Position.Z);

        public override string ToString() => GdFormat.Str(this);
    }

    /// <summary>Godot <c>Rect2</c>. In this codebase usually an (x, z) floor rectangle. has_point EXCLUDES the far edges.
    /// The far edge (position + size) is cast to float before every compare (here and in Aabb): Unity's Mono JIT keeps
    /// float sums in double precision unless told otherwise, so an uncast sum compared on the spot can come out on the
    /// other side of a touching edge from Godot's float32 math (FIL procgen: 10 of 40 sweep seeds).</summary>
    public struct Rect2
    {
        public Vector2 Position;
        public Vector2 Size;

        public Rect2(Vector2 position, Vector2 size) { Position = position; Size = size; }
        public Rect2(float x, float y, float w, float h) { Position = new Vector2(x, y); Size = new Vector2(w, h); }

        public Vector2 End => Position + Size;
        public Vector2 GetCenter() => Position + Size * 0.5f;

        public bool HasPoint(Vector2 p)
            => p.X >= Position.X && p.Y >= Position.Y && p.X < (float)(Position.X + Size.X) && p.Y < (float)(Position.Y + Size.Y);

        public Rect2 Grow(float by)
            => new Rect2(Position - new Vector2(by, by), Size + new Vector2(by, by) * 2f);

        public Rect2 Expand(Vector2 p)
        {
            Vector2 beg = Vector2.Min(Position, p);
            Vector2 end = Vector2.Max(End, p);
            return new Rect2(beg, end - beg);
        }

        public Rect2 Merge(Rect2 o)
        {
            Vector2 beg = Vector2.Min(Position, o.Position);
            Vector2 end = Vector2.Max(End, o.End);
            return new Rect2(beg, end - beg);
        }

        /// <summary><c>intersects(b)</c> (touching edges do not count).</summary>
        public bool Intersects(Rect2 o)
            => !(Position.X >= (float)(o.Position.X + o.Size.X) || (float)(Position.X + Size.X) <= o.Position.X
                 || Position.Y >= (float)(o.Position.Y + o.Size.Y) || (float)(Position.Y + Size.Y) <= o.Position.Y);

        public float GetArea() => Size.X * Size.Y;

        public override string ToString() => GdFormat.Str(this);
    }

    /// <summary>Godot <c>Color</c> (r, g, b, a as 32-bit floats). Engine-free; SmuckoDome.Game converts it to UnityEngine.Color.</summary>
    public struct Rgba
    {
        public float R, G, B, A;

        public Rgba(float r, float g, float b, float a = 1f) { R = r; G = g; B = b; A = a; }

        public static readonly Rgba White = new Rgba(1, 1, 1);
        public static readonly Rgba Black = new Rgba(0, 0, 0);
        public static readonly Rgba Transparent = new Rgba(0, 0, 0, 0);

        public Rgba Lerp(Rgba to, double w)
        {
            float t = (float)w;
            return new Rgba(R + (to.R - R) * t, G + (to.G - G) * t, B + (to.B - B) * t, A + (to.A - A) * t);
        }

        /// <summary><c>darkened(amount)</c>: rgb * (1 - amount).</summary>
        public Rgba Darkened(double amount)
        {
            float k = 1f - (float)amount;
            return new Rgba(R * k, G * k, B * k, A);
        }

        /// <summary><c>lightened(amount)</c>: rgb + (1 - rgb) * amount.</summary>
        public Rgba Lightened(double amount)
        {
            float k = (float)amount;
            return new Rgba(R + (1f - R) * k, G + (1f - G) * k, B + (1f - B) * k, A);
        }

        /// <summary><c>Color.from_hsv(h, s, v, a)</c> (color.cpp set_hsv, float math).</summary>
        public static Rgba FromHsv(double h, double s, double v, double a = 1.0)
        {
            float fh = (float)h, fs = (float)s, fv = (float)v;
            if (fs == 0f) return new Rgba(fv, fv, fv, (float)a);
            fh *= 6f;
            fh %= 6f;
            int i = (int)MathF.Floor(fh);
            float f = fh - i;
            float p = fv * (1f - fs);
            float q = fv * (1f - fs * f);
            float t = fv * (1f - fs * (1f - f));
            switch (i)
            {
                case 0: return new Rgba(fv, t, p, (float)a);
                case 1: return new Rgba(q, fv, p, (float)a);
                case 2: return new Rgba(p, fv, t, (float)a);
                case 3: return new Rgba(p, q, fv, (float)a);
                case 4: return new Rgba(t, p, fv, (float)a);
                default: return new Rgba(fv, p, q, (float)a);
            }
        }

        public bool IsEqualApprox(Rgba o)
            => GdMath.IsEqualApprox(R, o.R) && GdMath.IsEqualApprox(G, o.G) && GdMath.IsEqualApprox(B, o.B) && GdMath.IsEqualApprox(A, o.A);

        public override string ToString() => GdFormat.Str(this);
    }
}
