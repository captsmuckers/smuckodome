using System;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>The one place every Unity test port comes from: LAB_PORT .. LAB_PORT+19 (<see cref="Span"/>). The VM's
    /// Unity range is 7850-7869 (the default when LAB_PORT is unset or unusable); the PC sets LAB_PORT=7800 (its range is
    /// 7800-7849). 7870-7899 belongs to the VM's Godot labs and 9960-9980 to the real game, so a LAB_PORT whose 20
    /// ports would touch 9960-9980 falls back to the default. Test classes run one after another, so classes reuse the
    /// same offsets; inside a class each server/relay picks its own offset.</summary>
    public static class LabPort
    {
        public const int Span = 20;
        public const int Default = 7850;
        public static readonly int Base = Parse(Environment.GetEnvironmentVariable("LAB_PORT"));

        /// <summary>LAB_PORTS: only so many ports are mine (10: offset 19 is the tenth again); all of the span without it.</summary>
        public static readonly int Ports = int.TryParse(Environment.GetEnvironmentVariable("LAB_PORTS"), out int n) && n >= 2 && n < Span ? n : Span;

        public static int Parse(string? s)
        {
            if (!int.TryParse((s ?? "").Trim(), out int p) || p < 1024 || p + Span > 65535) return Default;
            if (p + Span > 9960 && p <= 9980) return Default;
            return p;
        }

        /// <summary>LAB_PORT + offset; offset must be 0..Span-1.</summary>
        public static ushort At(int offset)
        {
            if (offset < 0 || offset >= Span)
                throw new ArgumentOutOfRangeException(nameof(offset), offset, $"lab port offsets are 0..{Span - 1}");
            return (ushort)(Base + offset % Ports);
        }
    }
}
