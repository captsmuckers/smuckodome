// Shared helpers for the artillery golden tests (not a test class). The digest must match tools/port_export/artillery.gd digest().
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SmuckoDome.Core.Artillery;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Tests.Artillery
{
    public static class ArtilleryGolden
    {
        public static float[] V2(Vector2 v) => new[] { v.X, v.Y };

        public static List<float[]> V2s(IEnumerable<Vector2> vs) => vs.Select(V2).ToList();

        /// <summary>JSON input (ToObject) to GDScript-like loose values: objects become GdDict&lt;string, object?&gt;.</summary>
        public static object? Loose(object? v)
        {
            switch (v)
            {
                case Dictionary<string, object?> d:
                {
                    var g = new GdDict<string, object?>();
                    foreach (var kv in d)
                        g[kv.Key] = Loose(kv.Value);
                    return g;
                }
                case List<object?> l:
                    return l.Select(Loose).ToList();
                default:
                    return v;
            }
        }

        static uint Fnv(byte[] b)
        {
            uint h = 2166136261;
            foreach (byte x in b)
                h = unchecked((h ^ x) * 16777619);
            return h;
        }

        /// <summary>{"w", "h", "d_fnv", "m_fnv", "col_sums"}: the grid as the export wrote it.</summary>
        public static object Digest(Terrain t)
        {
            var sums = new List<long>();
            for (int i = 0; i < t.W; i++)
            {
                long s = 0;
                for (int j = 0; j < t.H; j++)
                    s += t.D[j * t.W + i];
                sums.Add(s);
            }
            return new { w = t.W, h = t.H, d_fnv = (long)Fnv(t.D), m_fnv = (long)Fnv(t.M), col_sums = sums };
        }

        public static long FnvOf(byte[] b) => Fnv(b);

        /// <summary>The hand-built map through GenTest() only (card L1-08a: no Generate yet).</summary>
        public static Terrain TestMap()
        {
            var t = new Terrain();
            t.GenTest();
            return t;
        }

        static readonly Dictionary<string, Terrain> Cache = new Dictionary<string, Terrain>();

        /// <summary>Terrain.Generate(map, seed, squads), cached (tests must not change the returned terrain).</summary>
        public static Terrain Generated(string map, long seed, int squads)
        {
            string key = map + "|" + seed + "|" + squads;
            lock (Cache)
            {
                if (!Cache.TryGetValue(key, out var t))
                {
                    t = new Terrain();
                    t.Generate(map, seed, squads);
                    Cache[key] = t;
                }
                return t;
            }
        }

        /// <summary>A fresh (uncached) terrain from Generate.</summary>
        public static Terrain Fresh(string map, long seed, int squads)
        {
            var t = new Terrain();
            t.Generate(map, seed, squads);
            return t;
        }
    }
}
