namespace SmuckoDome.Core.Gd
{
    /// <summary>
    /// Bit-exact port of Godot 4.7's RandomPCG (core/math/random_pcg.h, thirdparty/misc/pcg.cpp), which backs both
    /// <c>RandomNumberGenerator</c> (used by <c>scripts/procgen/seeded.gd:14</c>) and the global <c>randi()</c>,
    /// <c>randf()</c>, <c>randf_range()</c>, <c>randi_range()</c>, <c>Array.shuffle()</c> and <c>pick_random()</c>.
    ///
    /// Verified against godot 4.7.2 headless on 2026-12-08 (seed 12345):
    ///   Randi x4          = 1321476956, 17539747, 3348728241, 2863338820
    ///   Randf x4          = 0.25204190611839, 0.66667300462723, 0.02308193407953, 0.7422416806221
    ///   RandfRange(-3,7.5)= -0.35355997085571, 4.00006675720215, ...
    ///   RandiRange(0,9)x6 = 6, 7, 1, 0, 6, 9
    ///   seed -5 -> Randi  = 1375664790
    ///   global (seed(12345)): randf() = 0.30768033862114, 0.00408379081637;
    ///     randf_range(-3,7.5) = -0.35356009848337777, 2.45893424877559941; shuffle([0..7]) = [5,6,7,2,0,3,1,4];
    ///     [10,20,30,40,50].pick_random() = 20
    /// These numbers are the first golden test for this file. Do not "simplify" any cast: the float/double
    /// boundaries below are what make it match.
    ///
    /// Two different float APIs exist in Godot and they are NOT the same stream math:
    ///   - RandomNumberGenerator.randf / randf_range: 32-bit float (<see cref="Randf"/>, <see cref="RandfRange"/>).
    ///   - global randf(): (float)rand() / 2^32 (<see cref="GlobalRandf"/>); global randf_range(): 64-bit
    ///     (<see cref="GlobalRandfRange"/>). Port global calls with the Global* methods.
    /// </summary>
    public sealed class GodotRng
    {
        public const ulong DefaultSeed = 12047754176567800795UL;
        public const ulong DefaultInc = 1442695040888963407UL;

        ulong _state;
        ulong _inc;

        /// <summary>The server's stand-in for Godot's global generator (randi(), shuffle()...). Tests replace it
        /// with <c>new GodotRng(seed)</c> to match a Godot run that called <c>seed(n)</c> first.</summary>
        public static GodotRng Global = new GodotRng(unchecked((long)DefaultSeed));

        public GodotRng(long seed)
        {
            Seed(seed);
        }

        /// <summary>GDScript <c>rng.seed = s</c> / global <c>seed(s)</c>. Negative seeds wrap to uint64 like Godot.</summary>
        public void Seed(long seed)
        {
            ulong s = unchecked((ulong)seed);
            _state = 0UL;
            _inc = (DefaultInc << 1) | 1UL;
            Next();
            _state = unchecked(_state + s);
            Next();
        }

        uint Next()
        {
            ulong old = _state;
            _state = unchecked(old * 6364136223846793005UL + _inc);
            uint xorshifted = (uint)(((old >> 18) ^ old) >> 27);
            int rot = (int)(old >> 59);
            return (xorshifted >> rot) | (xorshifted << ((-rot) & 31));
        }

        static int Clz(uint x)
        {
            if (x == 0) return 32;
            int n = 0;
            while ((x & 0x80000000u) == 0) { n++; x <<= 1; }
            return n;
        }

        /// <summary><c>randi()</c>: 0 .. 4294967295 (GDScript returns it as a non-negative int64).</summary>
        public long Randi()
        {
            return Next();
        }

        uint Bounded(uint bound)
        {
            uint threshold = unchecked(0u - bound) % bound;   // (-bound % bound in uint32 arithmetic)
            while (true)
            {
                uint r = Next();
                if (r >= threshold) return r % bound;
            }
        }

        /// <summary><c>randi_range(from, to)</c>, inclusive both ends, either order. Same for the RNG object and the global.</summary>
        public long RandiRange(long from, long to)
        {
            if (from == to) return from;
            long min = from < to ? from : to;
            long max = from < to ? to : from;
            uint diff = unchecked((uint)(max - min));
            if (diff == uint.MaxValue) return Next() + min;
            return Bounded(diff + 1u) + min;
        }

        /// <summary>RandomNumberGenerator.<c>randf()</c>: [0, 1] as a 32-bit float (returned widened to double, as GDScript does).</summary>
        public double Randf()
        {
            return RandfF();
        }

        float RandfF()
        {
            uint proto = Next();
            if (proto == 0) return 0f;
            float v = (float)(Next() | 0x80000001u);
            return Ldexpf(v, -32 - Clz(proto));
        }

        /// <summary>RandomNumberGenerator.<c>randf_range(a, b)</c>: computed in 32-bit float.</summary>
        public double RandfRange(double from, double to)
        {
            float f = (float)from;
            float t = (float)to;
            float r = RandfF() * (t - f) + f;
            return r;
        }

        /// <summary>Godot RandomPCG::randd(): [0, 1] in 64-bit.</summary>
        public double Randd()
        {
            uint proto = Next();
            if (proto == 0) return 0.0;
            ulong sig = (((ulong)Next()) << 32) | Next() | 0x8000000000000001UL;
            return System.Math.Pow(2.0, -64 - Clz(proto)) * (double)sig;
        }

        /// <summary>Global <c>randf()</c>.</summary>
        public double GlobalRandf()
        {
            return (float)Next() / 4294967296f;
        }

        /// <summary>Global <c>randf_range(a, b)</c>: 64-bit (randd).</summary>
        public double GlobalRandfRange(double from, double to)
        {
            return Randd() * (to - from) + from;
        }

        /// <summary><c>Array.shuffle()</c> (global generator): for i = n-1 .. 1: j = rand() % (i + 1); swap.</summary>
        public void Shuffle<T>(System.Collections.Generic.IList<T> list)
        {
            for (int i = list.Count - 1; i >= 1; i--)
            {
                int j = (int)(Next() % (uint)(i + 1));
                T tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }

        /// <summary><c>Array.pick_random()</c>: list[rand() % size]. Throws on an empty list (Godot returns null + error).</summary>
        public T PickRandom<T>(System.Collections.Generic.IList<T> list)
        {
            return list[(int)(Next() % (uint)list.Count)];
        }

        static float Ldexpf(float v, int exp)
        {
            // exact: multiplying by a power of two only changes the exponent (no subnormals in this range)
            return (float)((double)v * System.Math.Pow(2.0, exp));
        }
    }
}
