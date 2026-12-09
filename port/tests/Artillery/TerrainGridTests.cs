// games/artillery/terrain.gd, first half -> port/core/Artillery/Terrain.Grid.cs (card L1-08a),
// against golden/artillery/terrain_*.json (tools/port_export/artillery.gd). Uses only GenTest(), never Generate().
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Artillery;
using SmuckoDome.Core.Tests.Harness;
using static SmuckoDome.Core.Tests.Artillery.ArtilleryGolden;

namespace SmuckoDome.Core.Tests.Artillery
{
    public class TerrainGridTests
    {
        [Test]
        public void Q() => Golden.Run("artillery", "terrain_q", item => Terrain.Q(item.In.Double("v")));

        [Test]
        public void GenTest()
        {
            foreach (var item in Golden.Items("artillery", "terrain_gen_test"))
            {
                var t = TestMap();
            Golden.Check(item, Digest(t), "grid", Tol.Exact);
                Golden.Check(item, t.ChunksX(), "chunks_x");
                Golden.Check(item, t.ChunksY(), "chunks_y");
                Golden.Check(item, t.WidthM(), "width_m", Tol.Exact);
                Golden.Check(item, t.HeightMeters(), "height_m", Tol.Exact);
                Golden.Check(item, t.TopY(), "top_y", Tol.Exact);
            }
        }

        static object? Stamp(Terrain t, IReadOnlyList<int> op, string kind) =>
            kind == "plate" ? t.PlateQ(op[0], op[1], op[2], op[3]) : t.CraterQ(op[0], op[1], op[2]);

        [Test]
        public void StampsOnEmpty() => Golden.Run("artillery", "terrain_stamps_empty", item =>
        {
            var t = new Terrain();
            t.Setup(item.In.Int("w"), item.In.Int("h"));
            var chunks = new List<object?>();
            foreach (var op in item.In.List("ops"))
                chunks.Add(Stamp(t, op.List().Skip(1).Select(e => e.GetInt32()).ToList(), op.Str(0)));
            return new { chunks, grid = Digest(t), top_y = t.TopY() };
        }, Tol.Exact);

        [Test]
        public void StampsOnTestMap() => Golden.Run("artillery", "terrain_stamps_test", item =>
        {
            var t = TestMap();
            var chunks = new List<object?>();
            var digests = new List<object>();
            int k = 0;
            foreach (var op in item.In.List("ops"))
            {
                chunks.Add(Stamp(t, op.List().Skip(1).Select(e => e.GetInt32()).ToList(), op.Str(0)));
                if (k++ % 5 == 4)
                    digests.Add(Digest(t));
            }
            return new { chunks, digests };
        }, Tol.Exact);

        [Test]
        public void ChunkBytes() => Golden.Run("artillery", "terrain_chunk_bytes", item =>
        {
            var tc = TestMap();
            foreach (var op in item.In.List("craters"))
                tc.CraterQ(op.Int(0), op.Int(1), op.Int(2));
            int cid = item.In.Int("cid");
            byte[] bytes = tc.ChunkBytes(cid);
            var td = TestMap();
            td.SetChunkBytes(cid, bytes);
            var te = TestMap();
            te.SetChunkBytes(cid, bytes.Take(bytes.Length - 1).ToArray());   // wrong size: ignored
            return new { size = bytes.Length, fnv = FnvOf(bytes), after_set = Digest(td), after_bad_set_fnv = FnvOf(te.D) };
        }, Tol.Exact);

        [Test]
        public void ChunksIn() => Golden.Run("artillery", "terrain_chunks_in", item =>
        {
            var t = new Terrain();
            t.Setup(item.In.Int("w"), item.In.Int("h"));
            var b = item.In.IntList("box");
            return t.ChunksIn(b[0], b[1], b[2], b[3]);
        });

        [Test]
        public void Sample() => Golden.Run("artillery", "terrain_sample", item =>
        {
            var t = TestMap();
            double x = item.In.Double("x"), y = item.In.Double("y");
            int i = (int)System.Math.Floor(x * 4.0), j = (int)System.Math.Floor(y * 4.0);
            return new { sample = t.Sample(x, y), solid = t.IsSolid(x, y), normal = V2(t.Normal(x, y)), dens = t.Dens(i, j), mat = t.Mat(i, j), top_at = t.TopAt(x) };
        }, Tol.Exact);

        /// <summary>The hashes are not Godot's (peer-consistency only): FNV-1a 32 as documented on ChunkHash.</summary>
        [Test]
        public void Hashes()
        {
            var a = TestMap();
            var b = TestMap();
            Assert.AreEqual(a.AllHashes(), b.AllHashes(), "same grid, same hashes");
            Assert.AreEqual(a.FullHash(), b.FullHash());
            Assert.AreEqual(a.ChunksX() * a.ChunksY(), a.AllHashes().Length);
            for (int cid = 0; cid < a.ChunksX() * a.ChunksY(); cid++)
                Assert.AreEqual(unchecked((int)Terrain.Fnv1a(a.ChunkBytes(cid))), a.ChunkHash(cid), "chunk " + cid);
            Assert.AreEqual(2166136261u, Terrain.Fnv1a(new byte[0]));
            Assert.AreEqual(0xE40C292Cu, Terrain.Fnv1a(new byte[] { (byte)'a' }));
            Assert.AreEqual(0xBF9CF968u, Terrain.Fnv1a(System.Text.Encoding.ASCII.GetBytes("foobar")));
            Assert.AreEqual((long)Terrain.Fnv1a(a.D) ^ ((long)Terrain.Fnv1a(a.M) * 31), a.FullHash());
            var before = a.AllHashes();
            var touched = a.CraterQ(Terrain.Q(20.0), Terrain.Q(15.0), Terrain.Q(2.5));
            var after = a.AllHashes();
            Assert.IsNotEmpty(touched);
            Assert.AreNotEqual(before, after, "a crater changes some chunk hash");
            Assert.AreNotEqual(b.FullHash(), a.FullHash());
            for (int cid = 0; cid < before.Length; cid++)
                if (!touched.Contains(cid))
                    Assert.AreEqual(before[cid], after[cid], "untouched chunk " + cid + " keeps its hash");
        }
    }
}
