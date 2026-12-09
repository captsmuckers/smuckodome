using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// games/deadline/grid.gd: the walk grid over floor.gd's layout (server: the coworkers' flow field and the bots'
    /// paths). Bits of open edges per cell: 1 east (+x), 2 west (-x), 4 south (+z), 8 north (-z).
    /// Layout data and cell helpers come from <see cref="Floor"/>.
    /// </summary>
    public sealed class Grid
    {
        /// <summary>grid.gd:8 room: cell -&gt; room index (-1 = not floor). Length Floor.W * Floor.H.</summary>
        public readonly int[] Room = new int[Floor.W * Floor.H];
        /// <summary>grid.gd:9 open: cell -&gt; open-edge bits.</summary>
        public readonly int[] Open = new int[Floor.W * Floor.H];
        /// <summary>grid.gd:10 door_edges: door index -&gt; edges, each edge = {cell a, bit a-&gt;b, cell b, bit b-&gt;a}.
        /// One entry per Floor.Doors row, then the elevator door last.</summary>
        public readonly List<List<int[]>> DoorEdges = new List<List<int[]>>();

        /// <summary>grid.gd:12-49 _init: rooms per cell, blocked furniture cells, open bits, walls closed
        /// (Floor.Walls then Floor.Outer), door edges collected (all doors start closed).</summary>
        public Grid()
        {
            int n = Floor.W * Floor.H;
            for (int c = 0; c < n; c++)
            {
                Vector2 p = Floor.Center(c);
                Room[c] = Floor.RoomAt(p.X, p.Y);
            }
            var blocked = new HashSet<int>();
            foreach (var b in Floor.AllBlocks())
                for (int x = b[0]; x < b[1]; x++)
                    for (int z = b[2]; z < b[3]; z++)
                    {
                        int c = Floor.CellAt(x + 0.5, z + 0.5);
                        if (c >= 0) blocked.Add(c);
                    }
            for (int c = 0; c < n; c++)
            {
                if (Room[c] < 0 || blocked.Contains(c)) continue;
                int i = c % Floor.W, j = c / Floor.W, bits = 0;
                if (i + 1 < Floor.W && Ok(c + 1, blocked)) bits |= 1;
                if (i > 0 && Ok(c - 1, blocked)) bits |= 2;
                if (j + 1 < Floor.H && Ok(c + Floor.W, blocked)) bits |= 4;
                if (j > 0 && Ok(c - Floor.W, blocked)) bits |= 8;
                Open[c] = bits;
            }
            foreach (var wl in Floor.Walls) CloseLine(wl.Axis, wl.Coord, wl.From, wl.To);
            foreach (var wl in Floor.Outer) CloseLine(wl.Axis, wl.Coord, wl.From, wl.To);
            var all = new List<DoorRow>(Floor.Doors) { Floor.ElevatorDoor };
            foreach (var d in all)
            {
                var edges = new List<int[]>();
                for (int k = d.From; k < d.To; k++)
                {
                    var e = Edge(d.Axis, d.Coord, k);
                    if (e != null && Room[e[0]] >= 0 && Room[e[2]] >= 0 && !blocked.Contains(e[0]) && !blocked.Contains(e[2]))
                        edges.Add(e);
                }
                DoorEdges.Add(edges);
            }
        }

        /// <summary>grid.gd:51-52 _ok.</summary>
        bool Ok(int c, HashSet<int> blocked) => Room[c] >= 0 && !blocked.Contains(c);

        /// <summary>grid.gd:55-66 _edge: null = GDScript [].</summary>
        static int[]? Edge(string axis, int coord, int k)
        {
            if (axis == "z")
            {
                int a = Floor.CellAt(k + 0.5, coord - 0.5), b = Floor.CellAt(k + 0.5, coord + 0.5);
                if (a < 0 || b < 0) return null;
                return new[] { a, 4, b, 8 };
            }
            int a2 = Floor.CellAt(coord - 0.5, k + 0.5), b2 = Floor.CellAt(coord + 0.5, k + 0.5);
            if (a2 < 0 || b2 < 0) return null;
            return new[] { a2, 1, b2, 2 };
        }

        /// <summary>grid.gd:68-74 _close_line.</summary>
        void CloseLine(string axis, int coord, int from, int to)
        {
            for (int k = from; k < to; k++)
            {
                var e = Edge(axis, coord, k);
                if (e == null) continue;
                Open[e[0]] &= ~e[1];
                Open[e[2]] &= ~e[3];
            }
        }

        /// <summary>grid.gd:76-83 set_door.</summary>
        public void SetDoor(int d, bool isOpen)
        {
            foreach (var e in DoorEdges[d])
            {
                if (isOpen) { Open[e[0]] |= e[1]; Open[e[2]] |= e[3]; }
                else { Open[e[0]] &= ~e[1]; Open[e[2]] &= ~e[3]; }
            }
        }

        /// <summary>grid.gd:85-86 walkable.</summary>
        public bool Walkable(int c) => c >= 0 && Open[c] != 0;

        /// <summary>grid.gd:89-116 bfs: distances in cells from every source (unreached = 1 &lt;&lt; 20).</summary>
        public int[] Bfs(IReadOnlyList<int> sources)
        {
            var dist = new int[Floor.W * Floor.H];
            for (int i = 0; i < dist.Length; i++) dist[i] = 1 << 20;
            var q = new List<int>();
            foreach (int s0 in sources)
                if (s0 >= 0 && dist[s0] > 0) { dist[s0] = 0; q.Add(s0); }
            int head = 0;
            while (head < q.Count)
            {
                int c = q[head++];
                int bits = Open[c], nd = dist[c] + 1;
                if ((bits & 1) != 0 && dist[c + 1] > nd) { dist[c + 1] = nd; q.Add(c + 1); }
                if ((bits & 2) != 0 && dist[c - 1] > nd) { dist[c - 1] = nd; q.Add(c - 1); }
                if ((bits & 4) != 0 && dist[c + Floor.W] > nd) { dist[c + Floor.W] = nd; q.Add(c + Floor.W); }
                if ((bits & 8) != 0 && dist[c - Floor.W] > nd) { dist[c - Floor.W] = nd; q.Add(c - Floor.W); }
            }
            return dist;
        }

        /// <summary>grid.gd:120-146 downhill: unit direction toward the lowest neighbour (Vector2: float), or zero.</summary>
        public Vector2 Downhill(int[] dist, double x, double z)
        {
            int c = Floor.CellAt(x, z);
            if (c < 0 || dist[c] >= (1 << 20)) return Vector2.Zero;
            if (dist[c] == 0) return Vector2.Zero;
            int bits = Open[c], best = c, bd = dist[c];
            int[][] st = { new[] { 1, 1 }, new[] { 2, -1 }, new[] { 4, Floor.W }, new[] { 8, -Floor.W } };
            foreach (var s0 in st)
                if ((bits & s0[0]) != 0 && dist[c + s0[1]] < bd) { bd = dist[c + s0[1]]; best = c + s0[1]; }
            int[][] dxs = { new[] { 1, 1, 2 }, new[] { 2, -1, 1 } };
            int[][] dzs = { new[] { 4, Floor.W, 8 }, new[] { 8, -Floor.W, 4 } };
            foreach (var dx in dxs)
                foreach (var dz in dzs)
                {
                    if (!((bits & dx[0]) != 0 && (bits & dz[0]) != 0)) continue;
                    int cx = c + dx[1], cz = c + dz[1], diag = c + dx[1] + dz[1];
                    if ((Open[cx] & dz[0]) != 0 && (Open[cz] & dx[0]) != 0 && dist[diag] < bd) { bd = dist[diag]; best = diag; }
                }
            if (best == c) return Vector2.Zero;
            return GdVec.Normalized(Floor.Center(best) - new Vector2((float)x, (float)z));
        }

        /// <summary>grid.gd:149-181 slide: move from (x, z) by (dx, dz) without crossing closed edges, keeping
        /// `margin` from closed sides. GDScript does the math in 64-bit floats and returns a Vector2 (float).</summary>
        public Vector2 Slide(double x, double z, double dx, double dz, double margin = 0.3)
        {
            int c = Floor.CellAt(x, z);
            if (c < 0 || Open[c] == 0) return new Vector2((float)(x + dx), (float)(z + dz));
            double nx = x + dx;
            int c2 = Floor.CellAt(nx, z);
            if (c2 != c)
            {
                int bit = nx > x ? 1 : 2;
                if ((Open[c] & bit) == 0) nx = bit == 1 ? (Math.Floor(x) + 1.0 - margin) : (Math.Floor(x) + margin);
                else c = c2;
            }
            double nz = z + dz;
            int c3 = Floor.CellAt(nx, nz);
            if (c3 != c)
            {
                int bit2 = nz > z ? 4 : 8;
                if ((Open[c] & bit2) == 0) nz = bit2 == 4 ? (Math.Floor(z) + 1.0 - margin) : (Math.Floor(z) + margin);
                else c = c3;
            }
            double fx = Math.Floor(nx), fz = Math.Floor(nz);
            int bits = c >= 0 ? Open[c] : 15;
            if ((bits & 1) == 0) nx = Math.Min(nx, fx + 1.0 - margin);
            if ((bits & 2) == 0) nx = Math.Max(nx, fx + margin);
            if ((bits & 4) == 0) nz = Math.Min(nz, fz + 1.0 - margin);
            if ((bits & 8) == 0) nz = Math.Max(nz, fz + margin);
            return new Vector2((float)nx, (float)nz);
        }
    }
}
