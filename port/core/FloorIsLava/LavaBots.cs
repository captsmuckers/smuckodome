// games/floor_is_lava/game.gd 2838-2884 (_plan_for, _bot_sloppy, _wait_i, _wp_gap) and 3134-3250 (the nav grid:
// _nav_grid, _nav_dir, _nav_sight) (card P4-FIL-13; exporter + stubs: P4-FIL-03). _hash01 is in LavaRules.Lurk.cs.
// bot_input is LavaBots.Input.cs (FIL-14). Golden: port/golden/lava_bots (tools/port_export/lava_bots.gd).
using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.FloorIsLava
{
    public sealed partial class LavaRules
    {
        /// <summary>game.gd:3134 cell size (m).</summary>
        public const double NavCell = 0.5;
        /// <summary>game.gd:3135 (HX * 2 / NAV_CELL)</summary>
        public const int NavW = 50;
        /// <summary>game.gd:3136</summary>
        public const int NavH = 30;
        /// <summary>game.gd:2838 _bot_plan</summary>
        public readonly GdDict<int, LavaBotPlan> BotPlan = new GdDict<int, LavaBotPlan>();
        /// <summary>game.gd:3137 _nav: floor -> grid (1 = blocked), row-major cz * NAV_W + cx.</summary>
        public readonly Dictionary<int, byte[]> Nav = new Dictionary<int, byte[]>();
        /// <summary>game.gd:3138 _nav_c</summary>
        public readonly GdDict<int, LavaNavCache> NavC = new GdDict<int, LavaNavCache>();
        /// <summary>game.gd _bt: the bots' clock (server_tick).</summary>
        public double Bt;
        /// <summary>BotBrain.skill(pid) (bot_brain.gd:24: the roster's skill, else a name hash): given by the game.</summary>
        public Func<int, double> Skill = _ => 1.0;
        /// <summary>"--lava-bot-skill" on the command line (_bot_sloppy in a lab).</summary>
        public bool LavaBotSkillArg;

        /// <summary>game.gd:2841-2862 _plan_for</summary>
        public LavaBotPlan PlanFor(int pid, int k, Vector3 pos = default)
        {
            var pl = BotPlan.Get(pid, null!);
            if (pl == null || pl.K != k)
            {
                var rs = Tower.Routes[k];
                // the least used route on this floor, the nearer the better (ties: by a hash, so not everyone picks the same)
                int r = 0;
                if (rs.Count > 0)
                {
                    var use = new List<double>();
                    for (int i = 0; i < rs.Count; i++)
                    {
                        Vector3 w0 = rs[i][0].P;
                        use.Add(Hash01(pid * 7.3 + k * 1.9 + i) * 0.5 + new Vector2(w0.X - pos.X, w0.Z - pos.Z).LengthGd() / 12.0);
                    }
                    foreach (var q in BotPlan.Keys())
                    {
                        var o = BotPlan[q];
                        if (q != pid && o.K == k && !Toast.Has(q) && o.R < rs.Count)
                            use[o.R] += 1.0;
                    }
                    for (int i = 0; i < rs.Count; i++)
                        if (use[i] < use[r])
                            r = i;
                }
                pl = new LavaBotPlan { K = k, R = r, I = 0, T = 0.0, Wait = 0.2 + Hash01(pid * 1.7 + k) * 1.6, Tries = 0 };
                BotPlan[pid] = pl;
            }
            return pl;
        }

        /// <summary>game.gd:2866-2867 _bot_sloppy</summary>
        public bool BotSloppy() => Lab == "" || LavaBotSkillArg;

        /// <summary>game.gd:2870-2875 _wait_i</summary>
        public static int WaitI(List<Waypoint> route)
        {
            int wi = 0;
            for (int j = 0; j < route.Count - 1; j++)
            {
                string a = route[j].A;
                if (a == "go" || a == "jump" || a == "long")
                    wi = j;
            }
            return wi;
        }

        /// <summary>game.gd:2879-2884 _wp_gap</summary>
        public static double WpGap(Waypoint w, Vector3 pos)
        {
            Vector3 p = w.P;
            if (!w.Hs.HasValue)
                return new Vector2(p.X - pos.X, p.Z - pos.Z).LengthGd();
            Vector2 hs = w.Hs.Value;
            return new Vector2((float)Math.Max(Math.Abs((double)pos.X - p.X) - hs.X, 0.0), (float)Math.Max(Math.Abs((double)pos.Z - p.Z) - hs.Y, 0.0)).LengthGd();
        }

        static Vector2 NavCentre(int cx, int cz) =>
            new Vector2((float)(-LavaBuild.HX + (cx + 0.5) * NavCell), (float)(-LavaBuild.HZ + (cz + 0.5) * NavCell));

        static void NavMark(byte[] g, Rect2 r)
        {
            for (int cx = 0; cx < NavW; cx++)
                for (int cz = 0; cz < NavH; cz++)
                    if (r.HasPoint(NavCentre(cx, cz)))
                        g[cz * NavW + cx] = 1;
        }

        /// <summary>game.gd:3141-3175 _nav_grid (PlayerScript.STEP_MAX = climb.gd T.step_max = 1.15)</summary>
        public byte[] NavGrid(int k)
        {
            if (Nav.TryGetValue(k, out var cached))
                return cached;
            var g = new byte[NavW * NavH];
            double b = LavaBuild.B(k);
            foreach (var f in Tower.Fixtures)
            {
                if (f.K != k)
                    continue;
                Vector3 fp = f.P, fs = f.S;
                double y0 = (double)fp.Y - fs.Y - b;
                if (y0 > 1.6 || fp.Y - b <= 1.15)
                    continue;   // you walk under it, or step onto it
                var r = new Rect2((float)(fp.X - fs.X * 0.5), (float)(fp.Z - fs.Z * 0.5), fs.X, fs.Z).Grow(0.35f);
                NavMark(g, r);
            }
            // and round the ropes / ladders that hang down to the floor
            foreach (var c in Tower.Climbs)
            {
                if (c.K != k)
                    continue;
                Aabb cb = c.Box;
                if (cb.Position.Y - b > 1.0)
                    continue;
                var cr = new Rect2(cb.Position.X, cb.Position.Z, cb.Size.X, cb.Size.Z).Grow(0.35f);
                NavMark(g, cr);
            }
            Nav[k] = g;
            return g;
        }

        /// <summary>game.gd:3178-3239 _nav_dir</summary>
        public Vector3 NavDir(int pid, int k, Vector3 pos, Vector3 target, Vector3 straight)
        {
            var c = NavC.Get(pid, null!);
            if (c != null && c.K == k && c.Goal.DistanceTo(target) < 0.1 && Clock - c.T < 0.3)
                return c.D;
            var g = NavGrid(k);
            int sx = Math.Clamp((int)((pos.X + LavaBuild.HX) / NavCell), 0, NavW - 1);
            int sz = Math.Clamp((int)((pos.Z + LavaBuild.HZ) / NavCell), 0, NavH - 1);
            var prev = new int[NavW * NavH];
            for (int i = 0; i < prev.Length; i++)
                prev[i] = -2;
            int s0 = sz * NavW + sx;
            var tg = new Vector2(target.X, target.Z);
            var q = new List<int>();
            for (int u = 0; u < NavW * NavH; u++)
            {
                if (g[u] == 0 && NavCentre(u % NavW, u / NavW).DistanceTo(tg) < 1.3)
                {
                    prev[u] = 0;
                    q.Add(u);
                }
            }
            int head = 0;
            int[] ddx = { 1, -1, 0, 0 }, ddz = { 0, 0, 1, -1 };
            while (head < q.Count)
            {
                int u = q[head];
                head += 1;
                int ux = u % NavW;
                int uz = u / NavW;
                for (int di = 0; di < 4; di++)
                {
                    int vx = ux + ddx[di];
                    int vz = uz + ddz[di];
                    if (vx < 0 || vz < 0 || vx >= NavW || vz >= NavH)
                        continue;
                    int v = vz * NavW + vx;
                    if (prev[v] != -2 || g[v] == 1)
                        continue;
                    prev[v] = prev[u] + 1;   // (prev holds the steps to the goal: -2 = unreached)
                    q.Add(v);
                }
            }
            Vector3 dir = straight;
            if (prev[s0] != 0)
            {
                var p2 = new Vector2(pos.X, pos.Z);
                int best = -1;
                double bestC = prev[s0] < 0 ? double.PositiveInfinity : prev[s0] * NavCell;
                for (int dz = -6; dz < 7; dz++)
                {
                    for (int dx = -6; dx < 7; dx++)
                    {
                        int vx = sx + dx;
                        int vz = sz + dz;
                        if (vx < 0 || vz < 0 || vx >= NavW || vz >= NavH)
                            continue;
                        int v = vz * NavW + vx;
                        if (prev[v] < 0 || v == s0)
                            continue;
                        Vector2 cv = NavCentre(vx, vz);
                        double cst = prev[v] * NavCell + cv.DistanceTo(p2);
                        if (cst < bestC - 0.01 && NavSight(g, p2, cv, s0))
                        {
                            bestC = cst;
                            best = v;
                        }
                    }
                }
                if (best >= 0)
                {
                    var d3 = new Vector3((float)(-LavaBuild.HX + (best % NavW + 0.5) * NavCell - pos.X), 0f,
                        (float)(-LavaBuild.HZ + (best / NavW + 0.5) * NavCell - pos.Z));
                    if (d3.LengthGd() > 0.05)
                        dir = d3.Normalized();
                }
            }
            NavC[pid] = new LavaNavCache { T = Clock, D = dir, K = k, Goal = target };
            return dir;
        }

        /// <summary>game.gd:3243-3250 _nav_sight</summary>
        public static bool NavSight(byte[] g, Vector2 a, Vector2 b, int s0)
        {
            int n = (int)Math.Ceiling(a.DistanceTo(b) / (NavCell * 0.5));
            for (int i = 1; i < n + 1; i++)
            {
                Vector2 p = a.Lerp(b, (double)i / n);
                int c = Math.Clamp((int)((p.Y + LavaBuild.HZ) / NavCell), 0, NavH - 1) * NavW + Math.Clamp((int)((p.X + LavaBuild.HX) / NavCell), 0, NavW - 1);
                if (c != s0 && g[c] == 1)
                    return false;
            }
            return true;
        }
    }
}
