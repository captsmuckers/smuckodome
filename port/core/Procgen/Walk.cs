using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Procgen
{
    /// <summary>
    /// One item of <see cref="Walk.FromRects"/> other than a plain Rect2 (walk.gd:48-61): either
    /// {"rect": Rect2, "sight": bool} (set <see cref="Rect"/>) or {"c": Vector2, "s": Vector2, "yaw": float, "sight": bool}.
    /// A missing "yaw" was 0.0 and a missing "sight" was true: the defaults here.
    /// </summary>
    public sealed class WalkBox
    {
        public Rect2? Rect;
        public Vector2 C;
        public Vector2 S;
        public double Yaw;
        public bool Sight = true;
    }

    /// <summary>
    /// scripts/procgen/walk.gd: a 2D occupancy grid of a floor plan (x, z) for procedural-level validators and simple
    /// bot routing. Points are Vector2(x, z) (pass a Vector3 as <c>v.Xz()</c>). Two layers per cell: WALK (a body
    /// standing there would overlap an obstacle) and SIGHT (the obstacle itself). Cells are c = cz * W + cx.
    /// Godot types: Vector2 / Rect2 are float32, GDScript float locals are double; keep each value in the type the
    /// GDScript had, or cells on the edge of an obstacle come out different.
    /// </summary>
    public sealed class Walk
    {
        /// <summary>walk.gd:26 WALK.</summary>
        public const int WalkBit = 1;
        /// <summary>walk.gd:27 SIGHT.</summary>
        public const int SightBit = 2;

        /// <summary>walk.gd:29 origin: world x, z of the grid's corner (bounds.position).</summary>
        public Vector2 Origin;
        /// <summary>walk.gd:30 cell.</summary>
        public double Cell = 0.5;
        /// <summary>walk.gd:31 radius.</summary>
        public double Radius = 0.35;
        /// <summary>walk.gd:32 w.</summary>
        public int W;
        /// <summary>walk.gd:33 h.</summary>
        public int H;
        /// <summary>walk.gd:34 snap.</summary>
        public double Snap = 1.0;
        /// <summary>walk.gd:35 grid: per cell WALK | SIGHT bits.</summary>
        public byte[] Grid;
        // walk.gd:36 _bfs: start cell -> steps (-1 unreachable), cleared whenever the grid changes.
        readonly Dictionary<int, int[]> _bfs = new Dictionary<int, int[]>();

        /// <summary>walk.gd:39-45 _init(bounds, cell_size, body_radius).</summary>
        public Walk(Rect2 bounds, double cellSize = 0.5, double bodyRadius = 0.35)
        {
            Origin = bounds.Position;
            Cell = cellSize;
            Radius = bodyRadius;
            W = Math.Max((int)Math.Ceiling(bounds.Size.X / Cell - 0.0001), 1);
            H = Math.Max((int)Math.Ceiling(bounds.Size.Y / Cell - 0.0001), 1);
            Grid = new byte[W * H];
        }

        /// <summary>walk.gd:50-61 from_rects: each item a Rect2 (blocks walk + sight) or a <see cref="WalkBox"/>.
        /// border = true blocks along the bounds first.</summary>
        public static Walk FromRects(Rect2 bounds, IEnumerable<object> rects, double bodyRadius = 0.35, double cellSize = 0.5, bool border = true)
        {
            var g = new Walk(bounds, cellSize, bodyRadius);
            if (border)
                g.BlockBorder();
            foreach (object r in rects)
            {
                if (r is Rect2 rr)
                    g.BlockRect(rr);
                else if (r is WalkBox b && b.Rect.HasValue)
                    g.BlockRect(b.Rect.Value, b.Sight);
                else if (r is WalkBox bb)
                    g.BlockBox(bb.C, bb.S, bb.Yaw, bb.Sight);
            }
            return g;
        }

        /// <summary>walk.gd:67-68 block_rect: an axis-aligned obstacle.</summary>
        public void BlockRect(Rect2 r, bool sight = true) => BlockBox(r.GetCenter(), r.Size, 0.0, sight);

        /// <summary>walk.gd:73-91 block_box: a box of size (x, z) centred at c, turned by yaw; exact round-cornered body
        /// inflation.</summary>
        public void BlockBox(Vector2 c, Vector2 size, double yaw = 0.0, bool sight = true)
        {
            Vector2 cc = c;
            double hx = size.X * 0.5;
            double hz = size.Y * 0.5;
            double cs = Math.Cos(yaw);
            double sn = Math.Sin(yaw);
            Vector2 ext = new Vector2((float)(Math.Abs(hx * cs) + Math.Abs(hz * sn)), (float)(Math.Abs(hx * sn) + Math.Abs(hz * cs)))
                + Vector2.One * (float)(Radius + Cell);
            double touch = Cell * 0.7072;
            EachCell(new Rect2(cc - ext, ext * 2.0f), (k, p) =>
            {
                Vector2 d = p - cc;
                double lx = Math.Abs(d.X * cs - d.Y * sn) - hx;
                double lz = Math.Abs(d.X * sn + d.Y * cs) - hz;
                double o = new Vector2((float)Math.Max(lx, 0.0), (float)Math.Max(lz, 0.0)).LengthGd();
                if (o <= Radius)
                    Grid[k] |= WalkBit;
                if (sight && o < touch)
                    Grid[k] |= SightBit;
            });
            _bfs.Clear();
        }

        /// <summary>walk.gd:95-105 block_circle: a round obstacle.</summary>
        public void BlockCircle(Vector2 c, double r, bool sight = true)
        {
            Vector2 cc = c;
            Vector2 e = Vector2.One * (float)(r + Radius + Cell);
            double touch = Cell * 0.7072;
            EachCell(new Rect2(cc - e, e * 2.0f), (k, p) =>
            {
                double o = p.DistanceTo(cc) - r;
                if (o <= Radius)
                    Grid[k] |= WalkBit;
                if (sight && o < touch)
                    Grid[k] |= SightBit;
            });
            _bfs.Clear();
        }

        /// <summary>walk.gd:109-115 block_border: cells within the body radius of the bounds can't be stood in.</summary>
        public void BlockBorder()
        {
            for (int k = 0; k < W * H; k++)
            {
                Vector2 p = CellCenter(k);
                double e = Math.Min(Math.Min((double)p.X - Origin.X, Origin.X + W * Cell - p.X), Math.Min((double)p.Y - Origin.Y, Origin.Y + H * Cell - p.Y));
                if (e <= Radius)
                    Grid[k] |= WalkBit;
            }
            _bfs.Clear();
        }

        /// <summary>walk.gd:119-123 clear_rect: cells whose centre is in r lose `layers`.</summary>
        public void ClearRect(Rect2 r, int layers = WalkBit | SightBit)
        {
            EachCell(r, (k, p) =>
            {
                if (r.HasPoint(p))
                    Grid[k] &= (byte)~layers;
            });
            _bfs.Clear();
        }

        // walk.gd:126-134 _each_cell
        void EachCell(Rect2 r, Action<int, Vector2> fn)
        {
            int x0 = (int)GdMath.ClampI((long)Math.Floor(((double)r.Position.X - Origin.X) / Cell), 0, W - 1);
            int x1 = (int)GdMath.ClampI((long)Math.Floor(((double)r.End.X - Origin.X) / Cell), 0, W - 1);
            int z0 = (int)GdMath.ClampI((long)Math.Floor(((double)r.Position.Y - Origin.Y) / Cell), 0, H - 1);
            int z1 = (int)GdMath.ClampI((long)Math.Floor(((double)r.End.Y - Origin.Y) / Cell), 0, H - 1);
            for (int cz = z0; cz <= z1; cz++)
                for (int cx = x0; cx <= x1; cx++)
                {
                    int k = cz * W + cx;
                    fn(k, CellCenter(k));
                }
        }

        /// <summary>walk.gd:144-150 cell_at: the cell a point is in; -1 outside the grid.</summary>
        public int CellAt(Vector2 p)
        {
            int cx = (int)Math.Floor(((double)p.X - Origin.X) / Cell);
            int cz = (int)Math.Floor(((double)p.Y - Origin.Y) / Cell);
            if (cx < 0 || cz < 0 || cx >= W || cz >= H)
                return -1;
            return cz * W + cx;
        }

        /// <summary>walk.gd:153-154 cell_center.</summary>
        public Vector2 CellCenter(int k) => Origin + new Vector2((float)((k % W + 0.5) * Cell), (float)((k / W + 0.5) * Cell));

        /// <summary>walk.gd:157-158 walkable.</summary>
        public bool Walkable(int k) => k >= 0 && k < W * H && (Grid[k] & WalkBit) == 0;

        /// <summary>walk.gd:161-162 is_free.</summary>
        public bool IsFree(Vector2 p) => Walkable(CellAt(p));

        /// <summary>walk.gd:166-190 free_cell_near: its own cell, else the nearest walkable one within `snap` m
        /// (maxR &lt; 0) or maxR m; -1 if none.</summary>
        public int FreeCellNear(Vector2 p, double maxR = -1.0)
        {
            int k = CellAt(p);
            if (Walkable(k))
                return k;
            double rr = maxR < 0.0 ? Snap : maxR;
            int best = -1;
            double bd = double.PositiveInfinity;
            int n = (int)Math.Ceiling(rr / Cell) + 1;
            int cx = (int)Math.Floor(((double)p.X - Origin.X) / Cell);
            int cz = (int)Math.Floor(((double)p.Y - Origin.Y) / Cell);
            for (int dz = -n; dz <= n; dz++)
                for (int dx = -n; dx <= n; dx++)
                {
                    int x = cx + dx, z = cz + dz;
                    if (x < 0 || z < 0 || x >= W || z >= H)
                        continue;
                    int q = z * W + x;
                    if ((Grid[q] & WalkBit) != 0)
                        continue;
                    double d = CellCenter(q).DistanceTo(p);
                    if (d <= rr && d < bd)
                    {
                        bd = d;
                        best = q;
                    }
                }
            return best;
        }

        /// <summary>walk.gd:193-198 free_count.</summary>
        public int FreeCount()
        {
            int n = 0;
            for (int k = 0; k < W * H; k++)
                if ((Grid[k] & WalkBit) == 0)
                    n++;
            return n;
        }

        /// <summary>walk.gd:204-239 distances_from_cell: BFS steps (4 neighbours) to every cell, -1 = unreachable.
        /// Cached until the grid changes: don't edit the returned array.</summary>
        public int[] DistancesFromCell(int s)
        {
            if (_bfs.TryGetValue(s, out var cached))
                return cached;
            var dist = new int[W * H];
            for (int i = 0; i < dist.Length; i++)
                dist[i] = -1;
            if (Walkable(s))
            {
                dist[s] = 0;
                var q = new int[W * H];
                q[0] = s;
                int head = 0, tail = 1;
                while (head < tail)
                {
                    int u = q[head++];
                    int du = dist[u] + 1;
                    int ux = u % W;
                    if (ux > 0 && dist[u - 1] < 0 && (Grid[u - 1] & WalkBit) == 0) { dist[u - 1] = du; q[tail++] = u - 1; }
                    if (ux < W - 1 && dist[u + 1] < 0 && (Grid[u + 1] & WalkBit) == 0) { dist[u + 1] = du; q[tail++] = u + 1; }
                    if (u >= W && dist[u - W] < 0 && (Grid[u - W] & WalkBit) == 0) { dist[u - W] = du; q[tail++] = u - W; }
                    if (u + W < W * H && dist[u + W] < 0 && (Grid[u + W] & WalkBit) == 0) { dist[u + W] = du; q[tail++] = u + W; }
                }
            }
            _bfs[s] = dist;
            return dist;
        }

        /// <summary>walk.gd:243-250 distances: from a point (snapped); all -1 if it has no free cell near it.</summary>
        public int[] Distances(Vector2 from)
        {
            int s = FreeCellNear(from);
            if (s < 0)
            {
                var none = new int[W * H];
                for (int i = 0; i < none.Length; i++)
                    none[i] = -1;
                return none;
            }
            return DistancesFromCell(s);
        }

        /// <summary>walk.gd:254-260 dist: walking distance in metres (steps * cell); -1.0 if b can't be reached.</summary>
        public double Dist(Vector2 a, Vector2 b)
        {
            int s = FreeCellNear(a), t = FreeCellNear(b);
            if (s < 0 || t < 0)
                return -1.0;
            int d = DistancesFromCell(s)[t];
            return d >= 0 ? d * Cell : -1.0;
        }

        /// <summary>walk.gd:263-264 connected.</summary>
        public bool Connected(Vector2 a, Vector2 b) => Dist(a, b) >= 0.0;

        /// <summary>walk.gd:268-269 all_connected.</summary>
        public bool AllConnected(IReadOnlyList<Vector2> points) => Unreachable(points).Count == 0;

        /// <summary>walk.gd:273-285 unreachable: indices of the points that can't be reached from points[0].</summary>
        public List<int> Unreachable(IReadOnlyList<Vector2> points)
        {
            var o = new List<int>();
            if (points.Count == 0)
                return o;
            int s = FreeCellNear(points[0]);
            if (s < 0)
            {
                for (int i = 0; i < points.Count; i++)
                    o.Add(i);
                return o;
            }
            var d = DistancesFromCell(s);
            for (int i = 1; i < points.Count; i++)
            {
                int t = FreeCellNear(points[i]);
                if (t < 0 || d[t] < 0)
                    o.Add(i);
            }
            return o;
        }

        /// <summary>walk.gd:289-294 reach_count.</summary>
        public int ReachCount(Vector2 from)
        {
            int n = 0;
            foreach (int v in Distances(from))
                if (v >= 0)
                    n++;
            return n;
        }

        /// <summary>walk.gd:298-316 path: cell centres a -> b (a's cell first); empty if none.</summary>
        public List<Vector2> Path(Vector2 a, Vector2 b)
        {
            var o = new List<Vector2>();
            int s = FreeCellNear(b), t = FreeCellNear(a);
            if (s < 0 || t < 0)
                return o;
            var d = DistancesFromCell(s);
            if (d[t] < 0)
                return o;
            int u = t;
            o.Add(CellCenter(u));
            while (d[u] > 0)
            {
                int ux = u % W;
                int[] cand = { ux > 0 ? u - 1 : -1, ux < W - 1 ? u + 1 : -1, u - W, u + W };
                foreach (int v in cand)
                {
                    if (v >= 0 && v < W * H && d[v] == d[u] - 1)
                    {
                        u = v;
                        break;
                    }
                }
                o.Add(CellCenter(u));
            }
            return o;
        }

        /// <summary>walk.gd:323-352 sees: grid line of sight (Amanatides-Woo); the end cells are not checked.</summary>
        public bool Sees(Vector2 a, Vector2 b)
        {
            Vector2 p = (a - Origin) / (float)Cell;
            Vector2 q = (b - Origin) / (float)Cell;
            int x = (int)Math.Floor((double)p.X);
            int z = (int)Math.Floor((double)p.Y);
            int ex = (int)Math.Floor((double)q.X);
            int ez = (int)Math.Floor((double)q.Y);
            Vector2 d = q - p;
            int sx = d.X > 0.0 ? 1 : -1;
            int sz = d.Y > 0.0 ? 1 : -1;
            double tdx = d.X != 0.0 ? Math.Abs(1.0 / d.X) : double.PositiveInfinity;
            double tdz = d.Y != 0.0 ? Math.Abs(1.0 / d.Y) : double.PositiveInfinity;
            double tx = d.X != 0.0 ? ((sx > 0) ? (Math.Floor((double)p.X) + 1.0 - p.X) : (p.X - Math.Floor((double)p.X))) * tdx : double.PositiveInfinity;
            double tz = d.Y != 0.0 ? ((sz > 0) ? (Math.Floor((double)p.Y) + 1.0 - p.Y) : (p.Y - Math.Floor((double)p.Y))) * tdz : double.PositiveInfinity;
            if (x == ex && z == ez)
                return true;
            int guard = Math.Abs(ex - x) + Math.Abs(ez - z) + 2;
            while (guard > 0)
            {
                guard--;
                if (tx < tz) { x += sx; tx += tdx; }
                else { z += sz; tz += tdz; }
                if (x == ex && z == ez)
                    return true;
                if (x >= 0 && z >= 0 && x < W && z < H && (Grid[z * W + x] & SightBit) != 0)
                    return false;
            }
            return true;
        }

        /// <summary>walk.gd:357-379 visible_cells: cells in the cone (dir, full angle fov_deg, max_dist m) that sees() reaches.
        /// A zero dir looks along (0, -1).</summary>
        public List<int> VisibleCells(Vector2 from, Vector2 dir, double fovDeg, double maxDist)
        {
            var o = new List<int>();
            Vector2 p = from;
            Vector2 fwd = dir.LengthGd() > 0.0 ? dir.Normalized() : new Vector2(0, -1);
            double cosHalf = Math.Cos(GdMath.DegToRad(GdMath.Clamp(fovDeg, 0.0, 360.0) * 0.5));
            double md2 = maxDist * maxDist;
            int x0 = (int)GdMath.ClampI((long)Math.Floor((p.X - maxDist - Origin.X) / Cell), 0, W - 1);
            int x1 = (int)GdMath.ClampI((long)Math.Floor((p.X + maxDist - Origin.X) / Cell), 0, W - 1);
            int z0 = (int)GdMath.ClampI((long)Math.Floor((p.Y - maxDist - Origin.Y) / Cell), 0, H - 1);
            int z1 = (int)GdMath.ClampI((long)Math.Floor((p.Y + maxDist - Origin.Y) / Cell), 0, H - 1);
            for (int cz = z0; cz <= z1; cz++)
                for (int cx = x0; cx <= x1; cx++)
                {
                    int k = cz * W + cx;
                    Vector2 c = CellCenter(k);
                    Vector2 v = c - p;
                    double l2 = v.LengthSquared();   // float32 (length_squared)
                    if (l2 > md2)
                        continue;
                    if (l2 > 1e-6 && fovDeg < 360.0 && v.Dot(fwd) < cosHalf * Math.Sqrt(l2))
                        continue;
                    if (Sees(p, c))
                        o.Add(k);
                }
            return o;
        }

        /// <summary>walk.gd:383-387 centers: cell indices -> their centres.</summary>
        public List<Vector2> Centers(IEnumerable<int> cells)
        {
            var o = new List<Vector2>();
            foreach (int k in cells)
                o.Add(CellCenter(k));
            return o;
        }

        /// <summary>walk.gd:391-399 ascii: '#' sight, 'o' walk only, '.' free; marks = {cell: text}; rows joined by "\n".</summary>
        public string Ascii(IReadOnlyDictionary<int, string>? marks = null)
        {
            var sb = new StringBuilder();
            for (int cz = 0; cz < H; cz++)
            {
                if (cz > 0)
                    sb.Append('\n');
                for (int cx = 0; cx < W; cx++)
                {
                    int k = cz * W + cx;
                    if (marks != null && marks.TryGetValue(k, out var m))
                        sb.Append(m);
                    else
                        sb.Append((Grid[k] & SightBit) != 0 ? '#' : ((Grid[k] & WalkBit) != 0 ? 'o' : '.'));
                }
            }
            return sb.ToString();
        }
    }
}
