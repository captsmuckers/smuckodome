// games/artillery/terrain.gd, second half -> port/core/Artillery/Terrain.Gen.cs (card L1-08b),
// against golden/artillery/terrain_*.json (tools/port_export/artillery.gd).
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Artillery;
using SmuckoDome.Core.Tests.Harness;
using static SmuckoDome.Core.Tests.Artillery.ArtilleryGolden;

namespace SmuckoDome.Core.Tests.Artillery
{
    public class TerrainGenTests
    {
        [Test]
        public void IslandWidth() => Golden.Run("artillery", "terrain_island_width", item => Terrain.IslandWidth(item.In.Int("n")), Tol.Exact);

        [Test]
        public void GenerateTestMap()
        {
            foreach (var item in Golden.Items("artillery", "terrain_gen_test"))
            {
                var t = Fresh(item.In.Str("map"), item.In.Long("seed"), item.In.Int("squads"));
                Golden.Check(item, Digest(t), "grid", Tol.Exact);
                Golden.Check(item, t.MapId, "map_id");
                Golden.Check(item, t.SeedN, "seed_n");
                Golden.Check(item, t.Squads, "squads");
            }
        }

        [Test]
        public void Islands() => Golden.Run("artillery", "terrain_islands", item =>
        {
            var t = Fresh(item.In.Str("map"), item.In.Long("seed"), item.In.Int("squads"));
            return new { grid = Digest(t), squads = t.Squads, width_m = t.WidthM(), top_y = t.TopY() };
        }, Tol.Exact);

        [Test]
        public void StampsOnIslands() => Golden.Run("artillery", "terrain_stamps_island", item =>
        {
            var t = Fresh(item.In.Str("map"), item.In.Long("seed"), item.In.Int("squads"));
            var chunks = new List<object?>();
            var digests = new List<object>();
            int k = 0;
            foreach (var op in item.In.List("ops"))
            {
                var a = op.List().Skip(1).Select(e => e.GetInt32()).ToList();
                chunks.Add(op.Str(0) == "plate" ? t.PlateQ(a[0], a[1], a[2], a[3]) : t.CraterQ(a[0], a[1], a[2]));
                if (k++ % 5 == 4)
                    digests.Add(Digest(t));
            }
            return new { chunks, digests };
        }, Tol.Exact);

        [Test]
        public void IslandSample() => Golden.Run("artillery", "terrain_island_sample", item =>
        {
            var t = Generated(item.In.Str("map"), item.In.Long("seed"), item.In.Int("squads"));
            double x = item.In.Double("x"), y = item.In.Double("y");
            return new { sample = t.Sample(x, y), normal = V2(t.Normal(x, y)), mat = t.Mat((int)System.Math.Floor(x * 4.0), (int)System.Math.Floor(y * 4.0)), top_at = t.TopAt(x) };
        }, Tol.Exact);

        [Test]
        public void StandSpots() => Golden.Run("artillery", "terrain_stand_spots", item =>
            V2s(Generated(item.In.Str("map"), item.In.Long("seed"), item.In.Int("squads")).StandSpots(item.In.Double("sea"))), Tol.Exact);

        /// <summary>More than 16 spots: Godot's sort_custom (introsort) and GdSort.Custom (stable merge sort) may order
        /// spots with the same x differently, so there is no golden for it; the C# result must still be well formed
        /// and the same every time (every C# peer computes it).</summary>
        [Test]
        public void SpawnsLarge()
        {
            foreach (var (map, seed, squads) in new[] { ("test", 0L, 4), ("island", 42L, 6), ("island", 7L, 4) })
            {
                var t = Generated(map, seed, squads);
                foreach (var (n, u) in new[] { (6, 6), (6, 4), (5, 4) })
                {
                    var a = t.Spawns(seed, n, u);
                    var b = t.Spawns(seed, n, u);
                    Assert.AreEqual(n, a.Count);
                    foreach (var sq in a)
                        Assert.AreEqual(u, sq.Count);
                    Assert.AreEqual(a.Select(V2s).SelectMany(x => x).ToList(), b.Select(V2s).SelectMany(x => x).ToList(), "deterministic");
                    var spots = t.StandSpots();
                    foreach (var p in a.SelectMany(x => x))
                        Assert.IsTrue(spots.Contains(p) || (p.X == (float)(t.WidthM() * 0.5) && p.Y == (float)(t.HeightMeters() - 4.0)), "a stand spot or the fallback");
                }
            }
        }

        [Test]
        public void Spawns() => Golden.Run("artillery", "terrain_spawns", item =>
        {
            var t = Generated(item.In.Str("map"), item.In.Long("seed"), item.In.Int("squads"));
            return t.Spawns(item.In.Long("s"), item.In.Int("n_squads"), item.In.Int("units")).Select(V2s).ToList();
        }, Tol.Exact);
    }
}
