// Port of Godot 4's RandomPCG (core/math/random_pcg.h/.cpp, MIT) and the PCG32 core it wraps
// (thirdparty/misc/pcg.cpp, (c) 2014 M.E. O'Neill, Apache 2.0). Bit-exact with Godot 4.7.2: checked by
// tests/Rng against golden/rng (exported from the Godot build).
//
// Everything here is integer math or exact power-of-two scaling, so the results do not depend on the
// runtime (.NET, Mono, IL2CPP) except Randfn, which calls cos/log/sqrt (see Randfn).
using System;

namespace SmuckoDome.Core.Rng
{
    /// <summary>Godot's RandomPCG: PCG32 (XSH RR) plus Godot's float and range helpers.</summary>
    public sealed class Pcg32
    {
        public const ulong DefaultSeed = 12047754176567800795UL;
        public const ulong DefaultInc = 1442695040888963407UL; // PCG_DEFAULT_INC_64
        const ulong Multiplier = 6364136223846793005UL;
        const double CmpEpsilon = 0.00001;                      // Godot's CMP_EPSILON

        ulong _state;
        ulong _inc;
        readonly ulong _seedInc;

        public Pcg32(ulong seed = DefaultSeed, ulong inc = DefaultInc)
        {
            _seedInc = inc;
            SetSeed(seed);
        }

        /// <summary>The seed the current stream started from (Godot: get_seed).</summary>
        public ulong Seed { get; private set; }

        /// <summary>pcg32_srandom_r(seed, inc).</summary>
        public void SetSeed(ulong seed)
        {
            Seed = seed;
            _state = 0UL;
            _inc = (_seedInc << 1) | 1UL;
            Next();
            _state = unchecked(_state + seed);
            Next();
        }

        /// <summary>The raw 64-bit state (Godot: state). Setting it keeps the stream increment.</summary>
        public ulong State
        {
            get => _state;
            set => _state = value;
        }

        /// <summary>pcg32_random_r: one 32-bit draw.</summary>
        public uint Next()
        {
            ulong old = _state;
            _state = unchecked(old * Multiplier + (_inc | 1UL));
            uint xorshifted = (uint)(((old >> 18) ^ old) >> 27);
            int rot = (int)(old >> 59);
            return (xorshifted >> rot) | (xorshifted << ((-rot) & 31));
        }

        /// <summary>pcg32_boundedrand_r: uniform 0 &lt;= r &lt; bound, by rejection (may draw more than once).</summary>
        public uint Next(uint bound)
        {
            uint threshold = unchecked(0u - bound) % bound;
            while (true)
            {
                uint r = Next();
                if (r >= threshold)
                    return r % bound;
            }
        }

        /// <summary>RandomPCG::randf: float in [0, 1]. Draws 2 numbers (1 if the first is 0).</summary>
        public float Randf()
        {
            uint protoExpOffset = Next();
            if (protoExpOffset == 0)
                return 0f;
            uint bits = Next() | 0x80000001u;
            // (float)bits rounds to nearest; the low bit is set so there is never a tie. uint -> double is exact,
            // double -> float rounds once, so this is the same on every runtime.
            float f = (float)(double)bits;
            return f * Pow2F(-32 - Clz32(protoExpOffset));
        }

        /// <summary>RandomPCG::randd: double in [0, 1]. Draws 3 numbers (1 if the first is 0).</summary>
        public double Randd()
        {
            uint protoExpOffset = Next();
            if (protoExpOffset == 0)
                return 0.0;
            ulong hi = Next();
            ulong lo = Next();
            ulong significand = (hi << 32) | lo | 0x8000000000000001UL;
            // (double)significand, rounded to nearest by hand (some runtimes convert ulong -> double badly).
            // Bit 0 is set, so the 11 dropped bits are never exactly half: round up iff bit 10 is set.
            ulong top = significand >> 11;
            if ((significand & 0x400UL) != 0)
                top++;
            double d = (double)top * 2048.0; // top <= 2^53, exact
            return d * Pow2D(-64 - Clz32(protoExpOffset));
        }

        /// <summary>RandomPCG::random(float, float): Randf() * (to - from) + from, in float.</summary>
        public float Random(float from, float to)
        {
            // The explicit casts force float rounding at each step (C# may otherwise keep more precision).
            float r = Randf();
            float span = (float)(to - from);
            float m = (float)(r * span);
            return (float)(m + from);
        }

        /// <summary>RandomPCG::random(double, double): Randd() * (to - from) + from.</summary>
        public double Random(double from, double to)
        {
            double r = Randd();
            return r * (to - from) + from;
        }

        /// <summary>RandomPCG::random(int, int): inclusive, either order. 0 draws when from == to.</summary>
        public int Random(int from, int to)
        {
            if (from == to)
                return from;
            long min = Math.Min(from, to);
            long max = Math.Max(from, to);
            uint diff = unchecked((uint)(max - min));
            if (diff == uint.MaxValue)
                return unchecked((int)((long)Next() + min));
            return unchecked((int)((long)Next(diff + 1u) + min));
        }

        /// <summary>RandomPCG::randfn(double, double): Box-Muller. Uses cos/log/sqrt, so only close
        /// (about 1e-15 relative) to Godot, not bit-exact. Draws 6 numbers.</summary>
        public double Randfn(double mean, double deviation)
        {
            double temp = Randd();
            if (temp < CmpEpsilon)
                temp += CmpEpsilon;
            return mean + deviation * (Math.Cos(Math.PI * 2.0 * Randd()) * Math.Sqrt(-2.0 * Math.Log(temp)));
        }

        /// <summary>RandomPCG::randfn(float, float) (what RandomNumberGenerator.randfn calls). Close, not
        /// bit-exact (cosf/logf differ between C libraries). Draws 4 numbers.</summary>
        public float Randfn(float mean, float deviation)
        {
            float temp = Randf();
            if (temp < CmpEpsilon)
                temp = (float)(temp + CmpEpsilon);
            float c = (float)Math.Cos((float)(Math.PI * 2.0) * Randf());
            double s = Math.Sqrt(-2.0 * (float)Math.Log(temp));
            return (float)(mean + deviation * (c * s));
        }

        /// <summary>RandomPCG::rand_weighted: index by float weights; -1 for an empty or all-zero list.</summary>
        public long RandWeighted(float[] weights)
        {
            if (weights == null || weights.Length == 0)
                return -1;
            float sum = 0f;
            for (int i = 0; i < weights.Length; i++)
                sum = (float)(sum + weights[i]);
            float remaining = (float)(Randf() * sum);
            for (int i = 0; i < weights.Length; i++)
            {
                remaining = (float)(remaining - weights[i]);
                if (remaining < 0)
                    return i;
            }
            for (int i = weights.Length - 1; i >= 0; i--)
            {
                if (weights[i] > 0)
                    return i;
            }
            return -1;
        }

        internal static int Clz32(uint x)
        {
            if (x == 0) return 32;
            int n = 0;
            if ((x & 0xFFFF0000u) == 0) { n += 16; x <<= 16; }
            if ((x & 0xFF000000u) == 0) { n += 8; x <<= 8; }
            if ((x & 0xF0000000u) == 0) { n += 4; x <<= 4; }
            if ((x & 0xC0000000u) == 0) { n += 2; x <<= 2; }
            if ((x & 0x80000000u) == 0) { n += 1; }
            return n;
        }

        // Exact powers of two (normal range only; the exponents used here are -32..-95).
        static float Pow2F(int e) => BitConverter.Int32BitsToSingle((127 + e) << 23);
        static double Pow2D(int e) => BitConverter.Int64BitsToDouble((long)(1023 + e) << 52);
    }
}
