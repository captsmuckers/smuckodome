// Godot's RandomNumberGenerator (core/math/random_number_generator.h), as GDScript sees it.
// Use this wherever the GDScript has `var rng := RandomNumberGenerator.new()` + `rng.seed = ...`.
using System.Collections.Generic;

namespace SmuckoDome.Core.Rng
{
    /// <summary>
    /// A seeded RandomNumberGenerator. Bit-exact with Godot 4.7.2 for Seed, State, Randi, Randf, RandfRange,
    /// RandiRange and RandWeighted (tests/Rng). Randfn is close but not bit-exact.
    /// GDScript-to-C# notes:
    ///   rng.seed = x            -> rng.Seed = x            (any GDScript int; negative wraps like Godot)
    ///   rng.randi()             -> rng.Randi()             (uint; GDScript sees 0 .. 4294967295)
    ///   rng.randf()             -> rng.Randf()             (float; GDScript widens it to a 64-bit float)
    ///   rng.randf_range(a, b)   -> rng.RandfRange((float)a, (float)b)   (Godot rounds a and b to float first)
    ///   rng.randi_range(a, b)   -> rng.RandiRange((int)a, (int)b)       (Godot truncates a and b to 32 bits)
    /// </summary>
    public sealed class GodotRng
    {
        readonly Pcg32 _pcg;

        /// <summary>Like RandomNumberGenerator.new() followed by `seed = seed`. (Godot's new() randomizes;
        /// a port never wants that, so a seed is required. Unseeded use: pass any value you like.)</summary>
        public GodotRng(long seed)
        {
            _pcg = new Pcg32((ulong)seed);
        }

        /// <summary>rng.seed. Setting it restarts the stream. Reads back what was set.</summary>
        public long Seed
        {
            get => unchecked((long)_pcg.Seed);
            set => _pcg.SetSeed(unchecked((ulong)value));
        }

        /// <summary>rng.state (GDScript shows it as a signed 64-bit int).</summary>
        public long State
        {
            get => unchecked((long)_pcg.State);
            set => _pcg.State = unchecked((ulong)value);
        }

        public uint Randi() => _pcg.Next();

        public float Randf() => _pcg.Randf();

        public float RandfRange(float from, float to) => _pcg.Random(from, to);

        public int RandiRange(int from, int to) => _pcg.Random(from, to);

        public float Randfn(float mean = 0f, float deviation = 1f) => _pcg.Randfn(mean, deviation);

        public long RandWeighted(IReadOnlyList<float> weights)
        {
            var w = new float[weights.Count];
            for (int i = 0; i < w.Length; i++)
                w[i] = weights[i];
            return _pcg.RandWeighted(w);
        }
    }
}
