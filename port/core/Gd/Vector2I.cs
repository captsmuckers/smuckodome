using System;

namespace SmuckoDome.Core.Gd
{
    /// <summary>Godot <c>Vector2i</c> (two 32-bit ints). str() is "(x, y)"; equality by value (GDScript == and Array.has).</summary>
    public readonly struct Vector2I : IEquatable<Vector2I>
    {
        public readonly int X;
        public readonly int Y;

        public Vector2I(int x, int y) { X = x; Y = y; }

        public static readonly Vector2I Zero = new Vector2I(0, 0);

        public bool Equals(Vector2I o) => X == o.X && Y == o.Y;
        public override bool Equals(object? obj) => obj is Vector2I o && Equals(o);
        public override int GetHashCode() => X * 397 ^ Y;
        public static bool operator ==(Vector2I a, Vector2I b) => a.Equals(b);
        public static bool operator !=(Vector2I a, Vector2I b) => !a.Equals(b);

        /// <summary>Godot str(Vector2i(1, -2)) = "(1, -2)".</summary>
        public override string ToString() => "(" + X.ToString(System.Globalization.CultureInfo.InvariantCulture) + ", "
            + Y.ToString(System.Globalization.CultureInfo.InvariantCulture) + ")";
    }
}
