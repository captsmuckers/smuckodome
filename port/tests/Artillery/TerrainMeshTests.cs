// games/artillery/terrain_mesh.gd:46-203 -> port/core/Artillery/TerrainMesh.cs (card P4-ART-05), against
// golden/artillery_mesh/{mesh_island,mesh_cratered,mesh_test}.json (tools/port_export/artillery_mesh.gd): per chunk the
// vertex / normal / colour counts, FNV-1a 32 of each array's float32 bytes and the first three vertices in full.
using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Artillery;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Artillery
{
    public class TerrainMeshTests
    {
        static long Fnv(IEnumerable<float> fs)
        {
            uint h = 2166136261;
            foreach (float f in fs)
            {
                foreach (byte x in BitConverter.GetBytes(f))   // little-endian, as PackedFloat32 to_byte_array()
                    h = unchecked((h ^ x) * 16777619);
            }
            return h;
        }

        static IEnumerable<float> Flat(Vector3[] vs)
        {
            foreach (var v in vs)
            {
                yield return v.X;
                yield return v.Y;
                yield return v.Z;
            }
        }

        static IEnumerable<float> Flat(Rgba[] cs)
        {
            foreach (var c in cs)
            {
                yield return c.R;
                yield return c.G;
                yield return c.B;
                yield return c.A;
            }
        }

        static object Chunk(Terrain t, int cid)
        {
            var m = TerrainMesh.Build(t, cid);
            if (m == null)
                return new { n = 0, nn = 0, nc = 0, v = 0L, nrm = 0L, col = 0L, first = new List<float[]>() };
            var first = new List<float[]>();
            for (int k = 0; k < Math.Min(3, m.Vertices.Length); k++)
            {
                Vector3 v = m.Vertices[k], n = m.Normals[k];
                Rgba c = m.Colors[k];
                first.Add(new[] { v.X, v.Y, v.Z, n.X, n.Y, n.Z, c.R, c.G, c.B, c.A });
            }
            return new
            {
                n = m.Vertices.Length, nn = m.Normals.Length, nc = m.Colors.Length, v = Fnv(Flat(m.Vertices)), nrm = Fnv(Flat(m.Normals)),
                col = Fnv(Flat(m.Colors)), first,
            };
        }

        [Test]
        public void Island() => Golden.Run("artillery_mesh", "mesh_island",
            item => Chunk(ArtilleryGolden.Generated("island", 4242, 2), item.In.Int("cid")), Tol.Exact);

        static Terrain? _cratered;

        static Terrain Cratered(List<System.Text.Json.JsonElement> ops)
        {
            if (_cratered != null)
                return _cratered;
            var t = ArtilleryGolden.Fresh("island", 4242, 2);
            foreach (var op in ops)
            {
                if (op.Str(0) == "crater")
                    t.CraterQ(op.Int(1), op.Int(2), op.Int(3));
                else
                    t.PlateQ(op.Int(1), op.Int(2), op.Int(3), op.Int(4));
            }
            return _cratered = t;
        }

        [Test]
        public void Cratered() => Golden.Run("artillery_mesh", "mesh_cratered",
            item => Chunk(Cratered(item.In.List("ops")), item.In.Int("cid")), Tol.Exact);

        [Test]
        public void TestMap() => Golden.Run("artillery_mesh", "mesh_test",
            item => Chunk(ArtilleryGolden.Generated("test", 0, 2), item.In.Int("cid")), Tol.Exact);

        [Test]
        public void AllAirIsNull()
        {
            var t = new Terrain();
            t.Setup(130, 70);
            for (int cid = 0; cid < t.ChunksX() * t.ChunksY(); cid++)
                Assert.IsNull(TerrainMesh.Build(t, cid));
        }
    }
}
