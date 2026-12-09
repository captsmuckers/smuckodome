using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Feel;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Procgen
{
    /// <summary>
    /// scripts/procgen/reach.gd part 2 of 2 (card L1-18b, reach.gd:262-590): build() links surfaces / climbs / goals
    /// with the moves a body can make, search() / hard_count() / fastest() walk the graph. Uses part 1 (Reach.Limits.cs):
    /// RectGap, Contains, JumpGap, LongGap, Runway, MoveOf, LerpTab, Hard, Profile.
    /// </summary>
    public static partial class Reach
    {
        /// <summary>reach.gd:470 T_MOVE: seconds for the move itself, by move kind (anything else: 0.2).</summary>
        public static readonly GdDict<string, double> TMove = new GdDict<string, double>
        {
            ["walk"] = 0.05, ["mantle"] = 0.15, ["short"] = 0.2, ["long"] = 0.2, ["band"] = 0.2, ["climb"] = 0.2, ["lunge"] = 0.3,
        };
        /// <summary>reach.gd:471 T_READ: a beat to line up each jump / climb (not a walk), walking ...</summary>
        public const double TRead = 0.15;
        /// <summary>reach.gd:472 T_READ_FAST: ... and when you're sprinting a way you know.</summary>
        public const double TReadFast = 0.1;

        /// <summary>reach.gd:266-359 build(surfaces, climbs, goals, L): the graph. Links are appended in the GDScript
        /// order (per surface: surfaces, then climbs (grab, and "off" onto the climb's list), then goals; then per climb:
        /// hops, then goals).</summary>
        public static ReachGraph Build(IReadOnlyList<ReachSurface> surfaces, IReadOnlyList<ReachClimb> climbs, IReadOnlyList<ReachGoal> goals, ReachLimits l)
        {
            int S = surfaces.Count, C = climbs.Count;
            var g = new ReachGraph { S = S, C = C, G = goals.Count };
            foreach (var s in surfaces)
            {
                g.Adj.Add(new List<ReachEdge>());
                g.Lvl.Add(s.Y);
                g.Lo.Add(s.Y);
                Vector2 c = s.R.GetCenter();
                g.Pos.Add(new Vector3(c.X, (float)s.Y, c.Y));
            }
            foreach (var c in climbs)
            {
                g.Adj.Add(new List<ReachEdge>());
                g.Lvl.Add(c.Y1);
                g.Lo.Add(c.Y0);
                Vector2 cc = c.R.GetCenter();
                g.Pos.Add(new Vector3(cc.X, (float)c.Y1, cc.Y));
            }
            foreach (var gl in goals)
            {
                g.Adj.Add(new List<ReachEdge>());
                g.Lvl.Add(gl.Y);
                g.Lo.Add(gl.Y);
                Vector2 gc = gl.R.GetCenter();
                g.Pos.Add(new Vector3(gc.X, (float)gl.Y, gc.Y));
            }
            var x0 = new double[S];
            var z0 = new double[S];
            var x1 = new double[S];
            var z1 = new double[S];
            var ys = new double[S];
            for (int i = 0; i < S; i++)
            {
                Rect2 r = surfaces[i].R;
                x0[i] = r.Position.X;
                z0[i] = r.Position.Y;
                x1[i] = r.End.X;
                z1[i] = r.End.Y;
                ys[i] = surfaces[i].Y;
            }
            double stp = l.Step;
            double gmax = Math.Max(JumpGap(l, -3.0 + l.Jump[0][0]), l.MantleGap) + 0.01;
            if (l.Long != null)
                gmax = Math.Max(gmax, l.Long[l.Long.Count - 1][1] + 0.01);
            double hopUp = l.HopUp ?? 0.0;
            for (int i = 0; i < S; i++)
            {
                ReachSurface a = surfaces[i];
                Rect2 ra = a.R;
                for (int j = 0; j < S; j++)
                {
                    if (i == j || ys[j] - ys[i] > stp)
                        continue;
                    if (x0[j] - x1[i] > gmax || x0[i] - x1[j] > gmax || z0[j] - z1[i] > gmax || z0[i] - z1[j] > gmax)
                        continue;
                    ReachSurface b = surfaces[j];
                    string kind = Ss(a, b, l);
                    if (kind != "")
                    {
                        double gap = RectGap(ra, b.R);
                        g.Adj[i].Add(new ReachEdge(j, kind, MoveOf(kind, gap, b.Y - a.Y), gap));
                    }
                }
                for (int c = 0; c < C; c++)
                {
                    ReachClimb cl = climbs[c];
                    double gap = RectGap(ra, cl.R);
                    double hLo = cl.Y0 - a.Y;
                    if (cl.Y1 < a.Y + 0.3)
                    {
                    }
                    else if (gap <= l.GrabNear && hLo <= l.GrabUp || gap <= l.GrabFar && hLo <= l.GrabFarUp)
                        g.Adj[i].Add(new ReachEdge(S + c, "grab", MoveOf("grab", gap, hLo), gap));
                    double up = a.Y - cl.Y1;
                    double reachOff = up <= l.OffUp ? l.OffGap : -1.0;
                    if (l.Off != null)
                        reachOff = LerpTab(l.Off, GdMath.Clamp(up, l.Off[0][0], 99.0));
                    if (gap <= reachOff && a.Y >= cl.Y0 - 3.0)
                        g.Adj[S + c].Add(new ReachEdge(i, "off", MoveOf("off", gap, up), gap));
                }
                for (int k = 0; k < goals.Count; k++)
                {
                    ReachGoal gg = goals[k];
                    if (a.Y >= gg.Y - l.RimUp && a.Y < gg.Y && RectGap(ra, gg.R) <= l.RimGap)
                        g.Adj[i].Add(new ReachEdge(S + C + k, "exit", "mantle", RectGap(ra, gg.R)));
                }
            }
            for (int c = 0; c < C; c++)
            {
                ReachClimb cl = climbs[c];
                for (int d = 0; d < C; d++)
                {
                    if (c == d)
                        continue;
                    ReachClimb dd = climbs[d];
                    double gap = RectGap(cl.R, dd.R);
                    double over = dd.Y0 - cl.Y1;
                    if (dd.Y1 < cl.Y0 + 0.5)
                        continue;
                    if (gap <= l.Hop && over <= 0.0 || gap <= 0.5 && over > 0.0 && over <= hopUp)
                        g.Adj[S + c].Add(new ReachEdge(S + d, "hop", MoveOf("hop", gap, 0.0, over), gap));
                }
                for (int k = 0; k < goals.Count; k++)
                {
                    ReachGoal gg = goals[k];
                    double sh = gg.Y - cl.Y1;
                    if (sh <= l.ClimbGoalDy && RectGap(cl.R, gg.R) <= l.ClimbGoalGap)
                        g.Adj[S + c].Add(new ReachEdge(S + C + k, "exit", MoveOf("exit", -1.0, 0.0, sh), RectGap(cl.R, gg.R)));
                }
            }
            return g;
        }

        // reach.gd:363-388 _ss: surface to surface, the kind of move or "".
        static string Ss(ReachSurface a, ReachSurface b, ReachLimits l)
        {
            Rect2 ra = a.R, rb = b.R;
            double dy = b.Y - a.Y;
            if (dy > l.Step)
                return "";
            double gap = RectGap(ra, rb);
            if (gap <= 0.0)
            {
                if (dy > 0.3)
                    return Contains(rb, ra) ? "" : "step";
                if (dy < -0.3)
                    return Contains(ra, rb) ? "" : "drop";
                return "step";
            }
            double run = Runway(ra);
            if (dy > 0.3)
            {
                if (gap <= l.MantleGap)
                    return "step";
                return gap <= JumpGap(l, dy, run) || gap <= LongGap(l, dy, run) ? "jump" : "";
            }
            if (dy < -0.3)
            {
                if (gap <= l.MantleGap)
                    return "drop";
                return gap <= JumpGap(l, dy, run) || gap <= LongGap(l, dy, run) ? "jump" : "";
            }
            if (gap <= 0.35)
                return "step";
            return gap <= JumpGap(l, dy, run) || gap <= LongGap(l, dy, run) ? "jump" : "";
        }

        static bool In(string s, IReadOnlyList<string> list)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] == s)
                    return true;
            return false;
        }

        /// <summary>reach.gd:394-425 search: breadth-first from `starts`; nodes under minLvl (surfaces and climbs only)
        /// are left out; links whose move is in `skip` are not taken.</summary>
        public static ReachSearch Search(ReachGraph g, IReadOnlyList<int> starts, double minLvl = double.NegativeInfinity, IReadOnlyList<string>? skip = null)
        {
            int n = g.Adj.Count;
            var res = new ReachSearch();
            for (int i = 0; i < n; i++)
            {
                res.Dist.Add(-1);
                res.Prev.Add(-1);
                res.How.Add("");
            }
            var q = new List<int>();
            foreach (int s in starts)
            {
                res.Dist[s] = 0;
                q.Add(s);
            }
            int head = 0;
            while (head < q.Count)
            {
                int u = q[head++];
                foreach (var e in g.Adj[u])
                {
                    int v = e.To;
                    if (res.Dist[v] >= 0)
                        continue;
                    if (skip != null && skip.Count > 0 && In(e.Move, skip))
                        continue;
                    if (g.Lvl[v] < minLvl && v < g.S + g.C)
                        continue;
                    res.Dist[v] = res.Dist[u] + 1;
                    res.Prev[v] = u;
                    res.How[v] = e.Kind;
                    q.Add(v);
                }
            }
            return res;
        }

        /// <summary>reach.gd:430-461 hard_count: the fewest HARD moves on any way from `starts` to each node (-1 = none).</summary>
        public static List<int> HardCount(ReachGraph g, IReadOnlyList<int> starts)
        {
            int n = g.Adj.Count;
            var h = new List<int>();
            for (int i = 0; i < n; i++)
                h.Add(-1);
            var dq = new List<int>();
            foreach (int s in starts)
            {
                h[s] = 0;
                dq.Add(s);
            }
            var buckets = new List<List<int>> { dq };
            int b = 0;
            while (b < buckets.Count)
            {
                var q = buckets[b];
                int head = 0;
                while (head < q.Count)
                {
                    int u = q[head++];
                    if (h[u] != b)
                        continue;
                    foreach (var e in g.Adj[u])
                    {
                        int v = e.To;
                        int w = b + (In(e.Move, Hard) ? 1 : 0);
                        if (h[v] >= 0 && h[v] <= w)
                            continue;
                        h[v] = w;
                        while (buckets.Count <= w)
                            buckets.Add(new List<int>());
                        buckets[w].Add(v);
                    }
                }
                b++;
            }
            return h;
        }

        /// <summary>reach.gd:475-499 link_time: estimated seconds for one link (fromPos: where you set off, else g.Pos[u]).
        /// The flat distance is a float32 Vector2 length.</summary>
        public static double LinkTime(ReachGraph g, int u, ReachEdge e, bool sprint, Vector3? fromPos = null)
        {
            int v = e.To;
            MoveProfile mv = Profiles.Move[Profile];
            double speed = mv.Walk * (sprint ? mv.Sprint : 1.0);
            double cv = sprint ? ClimbTable.ClimbSprint : ClimbTable.ClimbSpeed;
            Vector3 a = fromPos ?? g.Pos[u];
            Vector3 b = g.Pos[v];
            double flat = new Vector2((float)((double)b.X - a.X), (float)((double)b.Z - a.Z)).LengthGd();
            string mvk = e.Move;
            double t = flat / speed + TMove.Get(mvk, 0.2);
            if (mvk != "walk")
                t += sprint ? TReadFast : TRead;
            if (mvk == "long" && !sprint)
                t += 1.5 / speed;
            int S = g.S, C = g.C;
            string kind = e.Kind;
            if (v >= S && v < S + C)
                t += Math.Max(u < S ? g.Lvl[v] - g.Lvl[u] : 0.0, 0.0) / cv;
            else if (kind == "exit" && u >= S && u < S + C)
                t += 0.3;
            else if (kind == "exit")
                t += 0.45;
            return t;
        }

        /// <summary>reach.gd:505-562 fastest: the quickest way from `start` to any goal (or goal `goal`) with between hMin
        /// and hMax HARD moves, none of the moves in skip. null when there is none (GDScript {}).</summary>
        public static ReachRoute? Fastest(ReachGraph g, int start, Vector3 startPos, bool sprint, int hMin, int hMax, IReadOnlyList<string>? skip = null, int goal = -1)
        {
            int n = g.Adj.Count;
            int cap = Math.Max(hMin, Math.Min(hMax, 3));
            int S = g.S, C = g.C;
            var bestT = new double[n * (cap + 1)];
            var prev = new int[n * (cap + 1)];
            var how = new string?[n * (cap + 1)];
            for (int i = 0; i < bestT.Length; i++)
            {
                bestT[i] = double.PositiveInfinity;
                prev[i] = -1;
            }
            var open = new List<(double T, int U, int H)> { (0.0, start, 0) };
            bestT[start * (cap + 1)] = 0.0;
            var done = new HashSet<int>();
            while (open.Count > 0)
            {
                int bi = 0;
                for (int i = 0; i < open.Count; i++)
                    if (open[i].T < open[bi].T)
                        bi = i;
                var cur = open[bi];
                open.RemoveAt(bi);
                int u = cur.U, h = cur.H;
                int key = u * (cap + 1) + h;
                if (done.Contains(key))
                    continue;
                done.Add(key);
                if (u >= S + C)
                {
                    if (h >= hMin && h <= hMax && (goal < 0 || u - S - C == goal))
                    {
                        var r = new ReachRoute { T = cur.T, Goal = u - S - C };
                        int k2 = key;
                        while (k2 >= 0)
                        {
                            r.Nodes.Insert(0, k2 / (cap + 1));
                            if (how[k2] != null)
                                r.Moves.Insert(0, how[k2]!);
                            k2 = prev[k2];
                        }
                        return r;
                    }
                    continue;
                }
                foreach (var e in g.Adj[u])
                {
                    int v = e.To;
                    if (skip != null && skip.Count > 0 && In(e.Move, skip))
                        continue;
                    int raw = h + (In(e.Move, Hard) ? 1 : 0);
                    if (raw > hMax)
                        continue;
                    int h2 = Math.Min(raw, cap);
                    double t2 = cur.T + LinkTime(g, u, e, sprint, u == start ? startPos : (Vector3?)null);
                    int k3 = v * (cap + 1) + h2;
                    if (t2 < bestT[k3])
                    {
                        bestT[k3] = t2;
                        prev[k3] = key;
                        how[k3] = e.Move;
                        open.Add((t2, v, h2));
                    }
                }
            }
            return null;
        }

        /// <summary>reach.gd:566-572 path_kinds: the link kinds along the found way to `node` (first move first).</summary>
        public static List<string> PathKinds(ReachSearch res, int node)
        {
            var o = new List<string>();
            int v = node;
            while (v >= 0 && res.Prev[v] >= 0)
            {
                o.Insert(0, res.How[v]);
                v = res.Prev[v];
            }
            return o;
        }

        /// <summary>reach.gd:576-582 path_nodes: the node ids along the way to `node` (start first).</summary>
        public static List<int> PathNodes(ReachSearch res, int node)
        {
            var o = new List<int>();
            int v = node;
            while (v >= 0)
            {
                o.Insert(0, v);
                v = res.Prev[v];
            }
            return o;
        }

        /// <summary>reach.gd:586-590 is_staircase: only steps and drops (no jump, grab, hop, off).</summary>
        public static bool IsStaircase(IReadOnlyList<string> kinds)
        {
            foreach (string k in kinds)
                if (k == "jump" || k == "grab" || k == "hop" || k == "off")
                    return false;
            return true;
        }
    }
}
