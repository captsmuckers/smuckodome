using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;

namespace SmuckoDome.Core.PropHunt
{
    /// <summary>
    /// games/prop_hunt/procgen.gd part B: generate (:419-434), _try (:437-610), _set_kind, _all_fit, _relocate (:629-694),
    /// _inner_normal (:698-703), _kind_ok (:707-716), _fp (:719-720), _fits (:745-774), validate (:814-863),
    /// reachable (:867-879), grid (:883-892). Part A (PropHuntProcgen.cs) has the tables, the plan and obb_overlap.
    /// The walk grid is the private <see cref="WalkGrid"/> below (the subset of scripts/procgen/walk.gd this file uses);
    /// switch to port/core/Procgen/Walk.cs once card L1-17 lands, if its API matches.
    /// </summary>
    public sealed partial class PropHuntProcgen
    {
        /// <summary>A working member: <c>[k, x, z, yaw, base_y, classic index (-1 = added)]</c> (procgen.gd:445).</summary>
        sealed class Mem
        {
            public int K;
            public double X, Z, Yaw, BaseY;
            public int Idx;
            public Mem Copy() => (Mem)MemberwiseClone();
        }

        /// <summary>A working cluster (procgen.gd:461-462).</summary>
        sealed class Work
        {
            public List<Mem> Mem = new List<Mem>();
            public string Mode = "";
            public int Line;
            public int Kind, Orig;
            public string Room = "", Reg = "";
        }

        /// <summary>A placed footprint <c>[c, half, yaw rad, base_y, home]</c> (procgen.gd:510, _fp :719-720).</summary>
        sealed class Placed
        {
            public Vector2 C, Half;
            public double Yaw, BaseY;
            public bool Home;
        }

        static readonly string[] RelocRooms = { "living", "bath", "kitchen", "garage", "yard" };

        /// <summary>:419-434 generate(s): seed 0 = the classic house; MAX_ATT failures = the classic house, fallback.</summary>
        public GenerateResult Generate(long s)
        {
            if (s == 0)
            {
                UsePlan(ClassicPlan);
                return ClassicResult(0, false, new GdDict<string, int>());
            }
            var fails = new GdDict<string, int>();
            for (int att = 0; att < MaxAtt; att++)
            {
                var r = Try(s, att, out string why);
                if (r == null)
                {
                    fails[why] = fails.Get(why, 0) + 1;
                    continue;
                }
                r.Attempt = att;
                r.Fallback = false;
                r.Fails = fails;
                return r;
            }
            UsePlan(ClassicPlan);
            return ClassicResult(MaxAtt, true, fails);
        }

        GenerateResult ClassicResult(int attempt, bool fallback, GdDict<string, int> fails)
        {
            var res = new GenerateResult { Attempt = attempt, Fallback = fallback, Fails = fails, Plan = new List<int>(ClassicPlan) };
            foreach (var c in Classic)
                res.Rows.Add(new PieceRow(c.K, c.X, c.Z, c.Yaw, c.BaseY));
            return res;
        }

        static bool Fixed(string mode) => mode == "top" || mode == "table";

        /// <summary>:437-610 _try: null + why on failure.</summary>
        GenerateResult? Try(long s, int att, out string why)
        {
            why = "";
            var plan = GenPlan(s, att);
            if (plan.Count == 0)
            {
                why = "plan";
                return null;
            }
            UsePlan(plan);
            var rs = new Seeded(s, new object[] { "ph_swap", att });
            var rc = new Seeded(s, new object[] { "ph_count", att });
            var rp = new Seeded(s, new object[] { "ph_place", att });
            var cl = new List<Work>();
            foreach (var c in Clusters)
            {
                var mem = new List<Mem>();
                int gi = c.Group;
                GroupTransform? xf = gi >= 0 ? GroupXf(plan, gi) : null;
                foreach (int i in c.M)
                {
                    var row = Classic[i];
                    var m = new Mem { K = row.K, X = row.X, Z = row.Z, Yaw = row.Yaw, BaseY = row.BaseY, Idx = i };
                    if (gi >= 0 && plan[gi] != 0)   // rides with its furniture group
                    {
                        var q = MovePt(xf!, new Vector2((float)row.X, (float)row.Z));
                        m.X = q.X;
                        m.Z = q.Y;
                        m.Yaw = row.Yaw + xf!.Turn;
                    }
                    mem.Add(m);
                }
                var p0 = new Vector2((float)mem[0].X, (float)mem[0].Z);
                cl.Add(new Work { Mem = mem, Mode = c.Mode, Line = c.Line, Kind = Classic[c.M[0]].K, Orig = Classic[c.M[0]].K,
                    Room = RoomOf(p0.X, p0.Y), Reg = RegionOf(p0.X, p0.Y) });
            }
            // 1. swaps (cluster order shuffled on the stream)
            int swaps = 0;
            var idx = new List<int>();
            for (int i = 0; i < cl.Count; i++)
                idx.Add(i);
            foreach (int ci in rs.Shuffled(idx))
            {
                var c = cl[ci];
                int[]? fam = null;
                foreach (var f in Families)
                    if (Array.IndexOf(f, c.Kind) >= 0)
                        fam = f;
                bool go = rs.Chance(SwapP);
                var opts = new List<int>();
                if (fam != null)
                    foreach (int k in fam)
                        if (k != c.Kind && Array.IndexOf(Suits[c.Room], k) >= 0)
                            opts.Add(k);
                int to = opts.Count > 0 ? rs.Pick(opts) : -1;
                if (Fixed(c.Mode) || fam == null || !go || to < 0)
                    continue;
                int before = c.Kind;
                SetKind(c, to);
                if (KindOk(cl, before))
                    swaps++;
                else
                    SetKind(c, before);
            }
            // 2. counts per region: removals now (additions after placing)
            var want = new Dictionary<string, long>();
            var have = new Dictionary<string, long>();
            foreach (var reg in Regions)
                have[reg] = 0;
            foreach (var c in cl)
                have[c.Reg] += c.Mem.Count;
            foreach (var reg in Regions)
                want[reg] = GdMath.RoundI(have[reg] * (double)rc.F((float)(1.0 - CountVar), (float)(1.0 + CountVar)));
            foreach (var reg in Regions)
            {
                int guard = 40;
                while (have[reg] > want[reg] && guard > 0)
                {
                    guard--;
                    var cands = new List<int>();
                    for (int ci = 0; ci < cl.Count; ci++)
                    {
                        var c = cl[ci];
                        int n = c.Mem.Count;
                        if (c.Reg == reg && !Fixed(c.Mode) && (n >= 4 || n == 1) && KindOk(cl, c.Kind, 1))
                            cands.Add(ci);
                    }
                    if (cands.Count == 0)
                        break;
                    var c2 = cl[rc.Pick(cands)];
                    c2.Mem.RemoveAt(c2.Mem.Count - 1);
                    have[reg]--;
                }
            }
            // 3. place: fixed first (they ride with their group), then the rest in order
            var placed = new List<Placed>();
            int slides = 0, moves = 0, drops = 0;
            for (int passI = 0; passI < 2; passI++)
            {
                foreach (var c in cl)
                {
                    bool fixd = Fixed(c.Mode);
                    if (fixd != (passI == 0) || c.Mem.Count == 0)
                        continue;
                    double jit = c.Mode == "top" ? YawJitTop : (c.Mode == "wall" ? YawJitWall : YawJit);
                    foreach (var m in c.Mem)
                        m.Yaw = m.Yaw + rp.F((float)-jit, (float)jit);
                    if (fixd)
                    {
                        foreach (var m in c.Mem)
                        {
                            if (!Fits(m, Vector2.Zero, placed, c.Room))
                            {
                                why = "place_fixed";
                                return null;
                            }
                        }
                        foreach (var m in c.Mem)
                            placed.Add(Fp(m));
                        continue;
                    }
                    bool done = false;
                    if (!rp.Chance(RelocP))   // stay: slide along the wall / jitter (the last try stands still)
                    {
                        for (int t = 0; t < SlideTries; t++)
                        {
                            var off = Vector2.Zero;
                            if (t < SlideTries - 1)
                            {
                                double sc = 1.0 - (double)t / (double)SlideTries;
                                if (c.Mode == "wall")
                                {
                                    var l = Lines[c.Line];
                                    double a = rp.F((float)-SlideMax, (float)SlideMax) * sc;
                                    off = l.Axis == 0 ? new Vector2((float)a, 0) : new Vector2(0, (float)a);
                                }
                                else
                                {
                                    float ox = rp.F((float)-Jitter, (float)Jitter);
                                    float oz = rp.F((float)-Jitter, (float)Jitter);
                                    off = new Vector2(ox, oz) * (float)sc;
                                }
                            }
                            if (AllFit(c, off, placed))
                            {
                                foreach (var m in c.Mem)
                                {
                                    m.X = m.X + off.X;
                                    m.Z = m.Z + off.Y;
                                }
                                if (off.LengthGd() > 0.05)
                                    slides++;
                                done = true;
                                break;
                            }
                        }
                        if (!done && c.Kind != c.Orig)
                        {
                            SetKind(c, c.Orig);   // (the swapped kind doesn't fit where the old one stood: put it back)
                            done = AllFit(c, Vector2.Zero, placed);
                        }
                    }
                    if (!done)
                    {
                        done = Relocate(c, cl, rp, placed);
                        if (done)
                            moves++;
                    }
                    if (!done)
                    {
                        if (KindOk(cl, c.Kind, c.Mem.Count))
                        {
                            c.Mem = new List<Mem>();   // fits nowhere: gone this round
                            drops++;
                            continue;
                        }
                        why = "place";
                        return null;
                    }
                    foreach (var m in c.Mem)
                        placed.Add(Fp(m));
                }
            }
            // region counts after the moves
            foreach (var reg in Regions)
                have[reg] = 0;
            foreach (var c in cl)
                have[c.Reg] += c.Mem.Count;
            // 4. additions: one step further along a cluster
            foreach (var reg in Regions)
            {
                int guard = 30;
                while (have[reg] < want[reg] && guard > 0)
                {
                    guard--;
                    var cands = new List<int>();
                    for (int ci = 0; ci < cl.Count; ci++)
                    {
                        var c = cl[ci];
                        if (c.Reg == reg && !Fixed(c.Mode) && c.Mem.Count > 0)
                            cands.Add(ci);
                    }
                    if (cands.Count == 0)
                        break;
                    var c3 = cl[rc.Pick(cands)];
                    var mem = c3.Mem;
                    var tail = mem[mem.Count - 1];
                    float sx = rc.F(-1, 1);
                    float sz = rc.F(-1, 1);
                    Vector2 step = new Vector2(sx, sz).Normalized() * 0.8f;
                    if (mem.Count >= 2)
                    {
                        var prev = mem[mem.Count - 2];
                        step = new Vector2((float)(tail.X - prev.X), (float)(tail.Z - prev.Z));
                    }
                    else if (c3.Mode == "wall")
                    {
                        var l = Lines[c3.Line];
                        step = (l.Axis == 0 ? new Vector2(0.8f, 0) : new Vector2(0, 0.8f)) * (rc.Chance(0.5) ? 1.0f : -1.0f);
                    }
                    var sz2 = Sizes[c3.Kind];
                    step = step.Normalized() * (float)ClampF(step.LengthGd(), Math.Max(sz2.X, sz2.Y) + 0.12, 1.1);
                    double nx = tail.X + step.X + rc.F(-0.1f, 0.1f);
                    double nz = tail.Z + step.Y + rc.F(-0.1f, 0.1f);
                    double nyaw = tail.Yaw + rc.F((float)-YawJit, (float)YawJit);
                    var nm = new Mem { K = c3.Kind, X = nx, Z = nz, Yaw = nyaw, BaseY = 0.0, Idx = -1 };
                    if (RoomOf(nm.X, nm.Z) != c3.Room || !Fits(nm, Vector2.Zero, placed, c3.Room))
                    {
                        var head = mem[0];   // the other end
                        nm.X = head.X - step.X;
                        nm.Z = head.Z - step.Y;
                        if (RoomOf(nm.X, nm.Z) != c3.Room || !Fits(nm, Vector2.Zero, placed, c3.Room))
                            continue;
                        mem.Insert(0, nm);
                    }
                    else
                    {
                        mem.Add(nm);
                    }
                    placed.Add(Fp(nm));
                    have[reg]++;
                }
            }
            var rows = new List<PieceRow>();
            foreach (var c in cl)
                foreach (var m in c.Mem)
                    rows.Add(new PieceRow(m.K, GdMath.Snapped(m.X, 0.01), GdMath.Snapped(m.Z, 0.01),
                        GdMath.Snapped(GdMath.Wrapf(m.Yaw, -180.0, 180.0), 0.1), m.BaseY));
            string v = Validate(rows, plan);
            if (v != "")
            {
                why = v;
                return null;
            }
            return new GenerateResult { Rows = rows, Plan = plan, Swaps = swaps, Slides = slides, Moves = moves, Drops = drops };
        }

        /// <summary>Godot clampf (no exception when lo &gt; hi).</summary>
        static double ClampF(double v, double lo, double hi) => v < lo ? lo : (v > hi ? hi : v);

        /// <summary>:613-616 _set_kind.</summary>
        static void SetKind(Work c, int k)
        {
            c.Kind = k;
            foreach (var m in c.Mem)
                m.K = k;
        }

        /// <summary>:619-623 _all_fit.</summary>
        bool AllFit(Work c, Vector2 off, List<Placed> placed)
        {
            foreach (var m in c.Mem)
                if (!Fits(m, off, placed, c.Room))
                    return false;
            return true;
        }

        /// <summary>:629-694 _relocate.</summary>
        bool Relocate(Work c, List<Work> cl, Seeded rp, List<Placed> placed)
        {
            var rooms = new List<string> { c.Room };
            if (rp.Chance(MoveRoomP))
            {
                var other = new List<string>();
                foreach (var r in RelocRooms)
                    if (r != c.Room && Array.IndexOf(Suits[r], c.Kind) >= 0)
                        other.Add(r);
                if (other.Count > 0)
                    rooms.Insert(0, rp.Pick(other));
            }
            var old = new List<Mem>();
            foreach (var m in c.Mem)
                old.Add(m.Copy());
            Vector2 nOld = Vector2.Zero;
            double along0 = 0.0;
            if (c.Mode == "wall")
            {
                var l0 = Lines[c.Line];
                nOld = InnerNormal(l0, c.Room, new Vector2((float)old[0].X, (float)old[0].Z));
                foreach (var m in old)
                    along0 += (l0.Axis == 0 ? m.X : m.Z) / old.Count;
            }
            Vector2 ctr = Vector2.Zero;
            foreach (var m in old)
                ctr += new Vector2((float)m.X, (float)m.Z) / (float)old.Count;
            for (int t = 0; t < RelocTries; t++)
            {
                string room = t * 2 < RelocTries || rooms.Count == 1 ? rooms[0] : rooms[1];
                var mem = new List<Mem>();
                if (c.Mode == "wall")
                {
                    var lines = new List<int>();   // the wall lines that face this room somewhere
                    for (int lj = 0; lj < Lines.Length; lj++)
                    {
                        var lJ = Lines[lj];
                        foreach (double f in new[] { 0.15, 0.5, 0.85 })
                        {
                            double aj = GdMath.Lerp(lJ.Lo, lJ.Hi, f);
                            var pj = lJ.Axis == 0 ? new Vector2((float)aj, (float)lJ.At) : new Vector2((float)lJ.At, (float)aj);
                            if (InnerNormal(lJ, room, pj) != Vector2.Zero)
                            {
                                lines.Add(lj);
                                break;
                            }
                        }
                    }
                    if (lines.Count == 0)
                        continue;
                    int li = rp.Pick(lines);
                    var l = Lines[li];
                    float a = rp.F((float)(l.Lo + 0.6), (float)(l.Hi - 0.6));
                    var probe = l.Axis == 0 ? new Vector2(a, (float)l.At) : new Vector2((float)l.At, a);
                    var n = InnerNormal(l, room, probe);
                    if (n == Vector2.Zero)
                        continue;
                    double turn = nOld != Vector2.Zero ? new Vector3(nOld.X, 0, nOld.Y).SignedAngleTo(new Vector3(n.X, 0, n.Y), GdVec.Up) : 0.0;
                    var l0 = Lines[c.Line];
                    foreach (var m in old)
                    {
                        double al = (l0.Axis == 0 ? m.X : m.Z) - along0;
                        double ac = Math.Abs((l0.Axis == 0 ? m.Z : m.X) - l0.At);
                        Vector2 q = probe + n * (float)ac + (l.Axis == 0 ? new Vector2((float)al, 0) : new Vector2(0, (float)al));
                        mem.Add(new Mem { K = m.K, X = q.X, Z = q.Y, Yaw = m.Yaw + GdMath.RadToDeg(turn), BaseY = m.BaseY, Idx = m.Idx });
                    }
                }
                else
                {
                    var rr = RoomRects[room];
                    float ax = rp.F((float)(rr.Position.X + 0.8), (float)(rr.End.X - 0.8));
                    float az = rp.F((float)(rr.Position.Y + 0.8), (float)(rr.End.Y - 0.8));
                    var at = new Vector2(ax, az);
                    double turn = GdMath.DegToRad(90.0 * rp.I(0, 3));
                    foreach (var m in old)
                    {
                        var d = new Vector3((float)(m.X - ctr.X), 0, (float)(m.Z - ctr.Y)).Rotated(GdVec.Up, turn);
                        mem.Add(new Mem { K = m.K, X = (double)at.X + d.X, Z = (double)at.Y + d.Z, Yaw = m.Yaw + GdMath.RadToDeg(turn), BaseY = m.BaseY, Idx = m.Idx });
                    }
                }
                bool ok = true;
                foreach (var m in mem)
                {
                    if (RoomOf(m.X, m.Z) != room || !Fits(m, Vector2.Zero, placed, room, true))
                    {
                        ok = false;
                        break;
                    }
                }
                if (ok)
                {
                    c.Mem = mem;
                    c.Room = room;
                    c.Reg = RegionOf(mem[0].X, mem[0].Z);
                    return true;
                }
            }
            return false;
        }

        /// <summary>:698-703 _inner_normal: the unit normal of wall line L into `room` at p, or zero.</summary>
        public static Vector2 InnerNormal(LineDef l, string room, Vector2 p)
        {
            var ns = l.Axis == 0 ? new[] { new Vector2(0, 1), new Vector2(0, -1) } : new[] { new Vector2(1, 0), new Vector2(-1, 0) };
            foreach (var n in ns)
            {
                Vector2 q = p + n * 0.6f;
                if (q.X > X0 && q.X < X1 && q.Y > ZB && q.Y < ZY && RoomOf(q.X, q.Y) == room)
                    return n;
            }
            return Vector2.Zero;
        }

        /// <summary>:707-716 _kind_ok.</summary>
        static bool KindOk(List<Work> cl, int k, int drop = 0)
        {
            int n = -drop;
            int suited = -drop;
            foreach (var c in cl)
            {
                if (c.Kind != k)
                    continue;
                n += c.Mem.Count;
                if (Array.IndexOf(Suits[c.Room], k) >= 0)
                    suited += c.Mem.Count;
            }
            return n >= MinCopies && suited >= 1;
        }

        /// <summary>:719-720 _fp.</summary>
        Placed Fp(Mem m) => new Placed
        {
            C = new Vector2((float)m.X, (float)m.Z), Half = Sizes[m.K] * 0.5f, Yaw = GdMath.DegToRad(m.Yaw), BaseY = m.BaseY, Home = IsHome(m.X, m.Z),
        };

        /// <summary>:745-774 _fits.</summary>
        bool Fits(Mem m, Vector2 off, List<Placed> placed, string room, bool moved = false)
        {
            Vector2 p = new Vector2((float)m.X, (float)m.Z) + off;
            if (RoomOf(p.X, p.Y) != room)
                return false;
            if (p.X < X0 + 0.2 || p.X > X1 - 0.2 || p.Y < ZB + 0.2 || p.Y > ZY - 0.2)
                return false;
            Vector2 h = Sizes[m.K] * 0.5f;
            double yaw = GdMath.DegToRad(m.Yaw);
            bool top = m.BaseY > 0.0;
            bool home = !moved && IsHome(p.X, p.Y);
            foreach (var w in CurWalls)
                if (!home && ObbOverlap(p, h, yaw, w.GetCenter(), w.Size * 0.5f, 0.0, WallGap))
                    return false;
            if (!top)
            {
                foreach (var f in CurFixtures)
                    if (ObbOverlap(p, h, yaw, new Vector2((float)f.X, (float)f.Z), new Vector2((float)f.SizeX, (float)f.SizeZ) * 0.5f, 0.0, Gap))
                        return false;
                foreach (var r in KeepStrict)
                    if (ObbOverlap(p, h, yaw, r.GetCenter(), r.Size * 0.5f, 0.0, 0.0))
                        return false;
                if (!home)
                    foreach (var r in Keep)
                        if (ObbOverlap(p, h, yaw, r.GetCenter(), r.Size * 0.5f, 0.0, 0.0))
                            return false;
            }
            foreach (var q in placed)
            {
                if ((q.BaseY > 0.0) != top || (home && q.Home))
                    continue;
                if (ObbOverlap(p, h, yaw, q.C, q.Half, q.Yaw, Gap))
                    return false;
            }
            return true;
        }

        /// <summary>:814-863 validate: "" when fine, else why ("kind_count", "kind_room", "total", "spots",
        /// "wall_overlap", "fixture_overlap", "doorway", "piece_overlap", "blocked", "unreachable_piece").
        /// plan null = CLASSIC_PLAN. Leaves that plan in use (it calls _use_plan).</summary>
        public string Validate(IReadOnlyList<PieceRow> rows, IReadOnlyList<int>? plan = null)
        {
            UsePlan(plan ?? ClassicPlan);
            var n = new int[NKinds];
            var suited = new int[NKinds];
            foreach (var r in rows)
            {
                n[r.K]++;
                if (Array.IndexOf(Suits[RoomOf(r.X, r.Z)], r.K) >= 0)
                    suited[r.K]++;
            }
            for (int k = 0; k < NKinds; k++)
            {
                if (n[k] < MinCopies)
                    return "kind_count";
                if (suited[k] < 1)
                    return "kind_room";
            }
            if (Math.Abs((double)rows.Count / (double)Classic.Count - 1.0) > TotalVar)
                return "total";
            if (CountSpots(rows) < (long)(SpotsClassic * SpotsMin))
                return "spots";
            var homes = new bool[rows.Count];
            for (int i = 0; i < rows.Count; i++)
                homes[i] = IsHome(rows[i].X, rows[i].Z);
            for (int i = 0; i < rows.Count; i++)
            {
                var a = rows[i];
                bool top = a.BaseY > 0.0;
                var pa = new Vector2((float)a.X, (float)a.Z);
                var ha = Sizes[a.K] * 0.5f;
                double ya = GdMath.DegToRad(a.Yaw);
                foreach (var w in CurWalls)
                    if (!homes[i] && ObbOverlap(pa, ha, ya, w.GetCenter(), w.Size * 0.5f, 0.0, WallGap))
                        return "wall_overlap";
                if (!top)
                {
                    foreach (var f in CurFixtures)
                        if (ObbOverlap(pa, ha, ya, new Vector2((float)f.X, (float)f.Z), new Vector2((float)f.SizeX, (float)f.SizeZ) * 0.5f, 0.0, Gap))
                            return "fixture_overlap";
                    foreach (var r in KeepStrict)
                        if (ObbOverlap(pa, ha, ya, r.GetCenter(), r.Size * 0.5f, 0.0, 0.0))
                            return "doorway";
                }
                for (int j = i + 1; j < rows.Count; j++)
                {
                    var b = rows[j];
                    if ((b.BaseY > 0.0) != top || homes[i] && homes[j])
                        continue;
                    if (ObbOverlap(pa, ha, ya, new Vector2((float)b.X, (float)b.Z), Sizes[b.K] * 0.5f, GdMath.DegToRad(b.Yaw), Gap))
                        return "piece_overlap";
                }
            }
            var wg = Grid(rows);
            if (wg.Unreachable(Points).Count > 0)
                return "blocked";
            // a hunter can walk up to every piece: a cell he can reach within REACH_R of it
            var d = wg.Distances(Points[0]);
            foreach (var r in rows)
                if (!Reachable(wg, d, new Vector2((float)r.X, (float)r.Z)))
                    return "unreachable_piece";
            return "";
        }

        /// <summary>:867-879 reachable.</summary>
        static bool Reachable(WalkGrid w, int[] d, Vector2 p)
        {
            int c = w.CellAt(p);
            if (c < 0)
                return false;
            int n = (int)Math.Ceiling(ReachR / w.Cell);
            int cx = c % w.W;
            int cz = c / w.W;
            for (int z = Math.Max(cz - n, 0); z < Math.Min(cz + n + 1, w.H); z++)
            {
                for (int x = Math.Max(cx - n, 0); x < Math.Min(cx + n + 1, w.W); x++)
                {
                    int k = z * w.W + x;
                    if (d[k] >= 0 && w.CellCenter(k).DistanceTo(p) <= ReachR)
                        return true;
                }
            }
            return false;
        }

        /// <summary>:883-892 grid.</summary>
        WalkGrid Grid(IReadOnlyList<PieceRow> rows)
        {
            var g = new WalkGrid(R(X0 - 0.5, ZB - 0.5, X1 - X0 + 1.0, ZY - ZB + 1.0), Cell, 0.3);
            foreach (var w in CurWalls)
                g.BlockRect(w);
            foreach (var f in CurFixtures)
                g.BlockBox(new Vector2((float)f.X, (float)f.Z), new Vector2((float)f.SizeX, (float)f.SizeZ), 0.0);
            foreach (var r in rows)
                if (r.BaseY <= 0.0)
                    g.BlockBox(new Vector2((float)r.X, (float)r.Z), Sizes[r.K], GdMath.DegToRad(r.Yaw));
            return g;
        }

        /// <summary>
        /// The subset of scripts/procgen/walk.gd this file needs (walk layer only; sight is never read here):
        /// _init :39-46, block_rect :67-68, block_box :73-91, _each_cell :126-136, cell_at :144-150, cell_center :153-154,
        /// walkable :157-158, free_cell_near :166-190, distances_from_cell :204-240, distances :243-250, unreachable :273-286.
        /// </summary>
        sealed class WalkGrid
        {
            const byte WalkBit = 1;
            public readonly Vector2 Origin;
            public readonly double Cell;
            public readonly double Radius;
            public readonly int W, H;
            public double Snap = 1.0;
            readonly byte[] _grid;
            readonly Dictionary<int, int[]> _bfs = new Dictionary<int, int[]>();

            public WalkGrid(Rect2 bounds, double cellSize, double bodyRadius)
            {
                Origin = bounds.Position;
                Cell = cellSize;
                Radius = bodyRadius;
                W = Math.Max((int)Math.Ceiling(bounds.Size.X / Cell - 0.0001), 1);
                H = Math.Max((int)Math.Ceiling(bounds.Size.Y / Cell - 0.0001), 1);
                _grid = new byte[W * H];
            }

            public void BlockRect(Rect2 r) => BlockBox(r.GetCenter(), r.Size, 0.0);

            public void BlockBox(Vector2 cc, Vector2 size, double yaw)
            {
                double hx = size.X * 0.5;
                double hz = size.Y * 0.5;
                double cs = Math.Cos(yaw);
                double sn = Math.Sin(yaw);
                Vector2 ext = new Vector2((float)(Math.Abs(hx * cs) + Math.Abs(hz * sn)), (float)(Math.Abs(hx * sn) + Math.Abs(hz * cs)))
                    + Vector2.One * (float)(Radius + Cell);
                var r = new Rect2(cc - ext, ext * 2.0f);
                int x0 = Math.Clamp((int)Math.Floor((r.Position.X - (double)Origin.X) / Cell), 0, W - 1);
                int x1 = Math.Clamp((int)Math.Floor((r.End.X - (double)Origin.X) / Cell), 0, W - 1);
                int z0 = Math.Clamp((int)Math.Floor((r.Position.Y - (double)Origin.Y) / Cell), 0, H - 1);
                int z1 = Math.Clamp((int)Math.Floor((r.End.Y - (double)Origin.Y) / Cell), 0, H - 1);
                for (int cz = z0; cz <= z1; cz++)
                {
                    for (int cx = x0; cx <= x1; cx++)
                    {
                        int k = cz * W + cx;
                        Vector2 d = CellCenter(k) - cc;
                        // into the box's frame: local x axis is (cos, -sin) in (x, z), local z is (sin, cos) (rotation.y)
                        double lx = Math.Abs(d.X * cs - d.Y * sn) - hx;
                        double lz = Math.Abs(d.X * sn + d.Y * cs) - hz;
                        double outside = new Vector2((float)Math.Max(lx, 0.0), (float)Math.Max(lz, 0.0)).LengthGd();
                        if (outside <= Radius)
                            _grid[k] |= WalkBit;
                    }
                }
                _bfs.Clear();
            }

            public int CellAt(Vector2 p)
            {
                int cx = (int)Math.Floor((p.X - (double)Origin.X) / Cell);
                int cz = (int)Math.Floor((p.Y - (double)Origin.Y) / Cell);
                if (cx < 0 || cz < 0 || cx >= W || cz >= H)
                    return -1;
                return cz * W + cx;
            }

            public Vector2 CellCenter(int k) => Origin + new Vector2((float)((k % W + 0.5) * Cell), (float)((k / W + 0.5) * Cell));

            bool Walkable(int k) => k >= 0 && k < W * H && (_grid[k] & WalkBit) == 0;

            int FreeCellNear(Vector2 p)
            {
                int k = CellAt(p);
                if (Walkable(k))
                    return k;
                double rr = Snap;
                int best = -1;
                double bd = double.PositiveInfinity;
                int n = (int)Math.Ceiling(rr / Cell) + 1;
                int cx = (int)Math.Floor((p.X - (double)Origin.X) / Cell);
                int cz = (int)Math.Floor((p.Y - (double)Origin.Y) / Cell);
                for (int dz = -n; dz <= n; dz++)
                {
                    for (int dx = -n; dx <= n; dx++)
                    {
                        int x = cx + dx;
                        int z = cz + dz;
                        if (x < 0 || z < 0 || x >= W || z >= H)
                            continue;
                        int q = z * W + x;
                        if ((_grid[q] & WalkBit) != 0)
                            continue;
                        double d = CellCenter(q).DistanceTo(p);
                        if (d <= rr && d < bd)
                        {
                            bd = d;
                            best = q;
                        }
                    }
                }
                return best;
            }

            int[] DistancesFromCell(int s)
            {
                if (_bfs.TryGetValue(s, out var hit))
                    return hit;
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
                        if (ux > 0 && dist[u - 1] < 0 && (_grid[u - 1] & WalkBit) == 0) { dist[u - 1] = du; q[tail++] = u - 1; }
                        if (ux < W - 1 && dist[u + 1] < 0 && (_grid[u + 1] & WalkBit) == 0) { dist[u + 1] = du; q[tail++] = u + 1; }
                        if (u >= W && dist[u - W] < 0 && (_grid[u - W] & WalkBit) == 0) { dist[u - W] = du; q[tail++] = u - W; }
                        if (u + W < W * H && dist[u + W] < 0 && (_grid[u + W] & WalkBit) == 0) { dist[u + W] = du; q[tail++] = u + W; }
                    }
                }
                _bfs[s] = dist;
                return dist;
            }

            public int[] Distances(Vector3 from)
            {
                int s = FreeCellNear(new Vector2(from.X, from.Z));
                if (s < 0)
                {
                    var none = new int[W * H];
                    for (int i = 0; i < none.Length; i++)
                        none[i] = -1;
                    return none;
                }
                return DistancesFromCell(s);
            }

            public List<int> Unreachable(IReadOnlyList<Vector3> points)
            {
                var output = new List<int>();
                if (points.Count == 0)
                    return output;
                int s = FreeCellNear(new Vector2(points[0].X, points[0].Z));
                if (s < 0)
                {
                    for (int i = 0; i < points.Count; i++)
                        output.Add(i);
                    return output;
                }
                var d = DistancesFromCell(s);
                for (int i = 1; i < points.Count; i++)
                {
                    int t = FreeCellNear(new Vector2(points[i].X, points[i].Z));
                    if (t < 0 || d[t] < 0)
                        output.Add(i);
                }
                return output;
            }
        }
    }
}
