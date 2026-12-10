using System;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Artillery
{
    /// <summary>One chunk's triangle arrays (terrain_mesh.gd build: ARRAY_VERTEX / ARRAY_NORMAL / ARRAY_COLOR, three
    /// vertices per triangle, no index buffer). Godot winding; the Unity view flips what its handedness needs.</summary>
    public sealed class TerrainChunkMesh
    {
        public Vector3[] Vertices = Array.Empty<Vector3>();
        public Vector3[] Normals = Array.Empty<Vector3>();
        public Rgba[] Colors = Array.Empty<Rgba>();
    }

    /// <summary>games/artillery/terrain_mesh.gd:46-203 (card P4-ART-05): the density grid drawn in 3D, one mesh per
    /// CHUNK x CHUNK block.</summary>
    public static class TerrainMesh
    {
        public static TerrainChunkMesh? Build(Terrain t, int cid) => throw new NotImplementedException();
    }
}
