// Godot's global random functions (seed, randi, randf, randf_range, randi_range, randfn) and the
// Array.shuffle() / Array.pick_random() that use the same hidden global generator.
// In C# there is no hidden global: create one GodotGlobalRandom and pass it to whatever needs it.
using System.Collections.Generic;

namespace SmuckoDome.Core.Rng
{
    /// <summary>
    /// The global generator, after `seed(x)`. Only matters for code that calls seed() and then expects a
    /// repeatable result (a few labs, big_rick --br-seed, deadline labs). Everything else that uses the
    /// global functions is unseeded in Godot, so any GodotGlobalRandom will do.
    /// CAREFUL, these differ from RandomNumberGenerator (GodotRng):
    ///   randf()            -> Randf(): rand() / 4294967296f, 1 draw (GodotRng.Randf uses 2 draws, other math)
    ///   randf_range(a, b)  -> RandfRange(double, double): the 64-bit path, 3 draws (GodotRng: float, 2 draws)
    ///   arr.shuffle()      -> Shuffle(list): j = rand() % (i + 1) (Seeded.Shuffled uses randi_range)
    ///   arr.pick_random()  -> PickRandom(list): list[rand() % count]
    /// </summary>
    public sealed class GodotGlobalRandom
    {
        readonly Pcg32 _pcg;

        public GodotGlobalRandom(long seed)
        {
            _pcg = new Pcg32((ulong)seed);
        }

        /// <summary>seed(x).</summary>
        public void Seed(long seed) => _pcg.SetSeed(unchecked((ulong)seed));

        /// <summary>randi(): 0 .. 4294967295.</summary>
        public uint Randi() => _pcg.Next();

        /// <summary>randf(): Math::randf = (float)rand() / (float)UINT32_MAX (which is 4294967296f).</summary>
        public float Randf()
        {
            uint r = _pcg.Next();
            float f = (float)(double)r; // uint -> double exact, one rounding to float
            return (float)(f / 4294967296f);
        }

        /// <summary>randf_range(a, b): double math (RandomPCG::random(double, double)).</summary>
        public double RandfRange(double from, double to) => _pcg.Random(from, to);

        /// <summary>randi_range(a, b): Godot truncates both to 32 bits first, so pass (int)a, (int)b.</summary>
        public int RandiRange(int from, int to) => _pcg.Random(from, to);

        /// <summary>randfn(mean, dev): double Box-Muller. Close, not bit-exact.</summary>
        public double Randfn(double mean, double deviation) => _pcg.Randfn(mean, deviation);

        /// <summary>Array.shuffle() in place: for i = n-1 .. 1: j = rand() % (i + 1); swap.</summary>
        public void Shuffle<T>(IList<T> list)
        {
            int n = list.Count;
            if (n < 2)
                return;
            for (int i = n - 1; i >= 1; i--)
            {
                int j = (int)(_pcg.Next() % (uint)(i + 1));
                T t = list[i];
                list[i] = list[j];
                list[j] = t;
            }
        }

        /// <summary>Array.pick_random(): list[rand() % count]. Godot returns null on an empty array (no draw);
        /// here that is default(T).</summary>
        public T PickRandom<T>(IList<T> list)
        {
            if (list.Count == 0)
                return default!;
            return list[(int)(_pcg.Next() % (uint)list.Count)];
        }
    }
}
