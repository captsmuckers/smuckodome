using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.BigRick
{
    // P4-BR-13 (group B7, PHASE4 "BrRules.Bots.cs"): the bots: dodge the red, jump the wave, carry the cake, revive
    // friends, work the kegs, feed him.
    public static partial class RickRules
    {
        static readonly string[] DodgeKinds = { "wedge", "circle", "rect", "hand" };

        static RickBotInput In(Vector2? m = null, Vector3? a = null, int? b = null) => new RickBotInput { M = m, A = a, B = b };

        /// <summary>game.gd:1897-2011 bot_input (bot pid at time t). The engine reads M (move), A (aim), B (buttons);
        /// a Throw call means the bot threw what it held this tick. The labs' scripted inputs (boss_tells, boss_snack,
        /// boss_keg: _lt_in) are the engine side's.</summary>
        public static RickBotInput BotInput(RickWorld w, int pid, double t)
        {
            var s = w.S;
            var p = w.Player(pid);
            s.BotSeen[pid] = s.Now;
            if (p == null || s.Phase != "play")
                return In();
            if (s.Down.Has(pid) || s.HeldPid == pid)
                return In(Vector2.Zero, null, (t * 5.0 + pid) % 1.0 < 0.5 ? 1 : 0);   // mash {jump}
            if (p.Knocked > 0.0)
                return In();
            if (!s.Bs.Has(pid))
                s.Bs[pid] = new RickBotBrain { React = w.G.RandfRange(0.2, 0.9) };
            var bs = s.Bs[pid];
            Vector3 pos = p.Pos;
            // 1. Standing in red: get out (after a human-ish reaction delay; sometimes too late).
            foreach (var d in s.Decals)
            {
                if (Array.IndexOf(DodgeKinds, d.K) >= 0 && d.TT - d.T > bs.React && RickAim.InDecal(pos, d))
                {
                    Vector2 away = Flat(pos - d.P);
                    if (d.K == "wedge" || d.K == "rect")
                    {
                        var side = new Vector2((float)Math.Cos(d.Yaw), (float)-Math.Sin(d.Yaw));
                        away = side * (side.Dot(away) >= 0.0f ? 1.0f : -1.0f);
                    }
                    if (away.LengthGd() < 0.1)
                        away = new Vector2(1, 0);
                    away = away.Normalized();
                    return In(away, new Vector3(away.X, 0, away.Y), 16 | (p.Grab != 0 ? 2 : 0));
                }
            }
            bs.React = w.G.RandfRange(0.2, 0.9);
            // The cannonball wave: jump it (not always in time).
            if (s.Wave != null)
            {
                double gap = Flat(pos - Pool).LengthGd() - s.Wave.R;
                if (gap > 0.0 && gap < 1.1 + (pid % 3) * 0.15)
                    return In(Vector2.Zero, null, 1);
            }
            // 4. The cake is out: the crew carries it to his lap.
            if (s.Finale && s.Cake != null && CakeCrew(w).Contains(pid))
            {
                Vector3 cp = s.Cake.Pos;
                Vector3 lap = RickRig.Lap(s);
                if (p.Grab == s.Cake.Eid)
                {
                    Vector2 toLap = Flat(lap - cp);
                    return In(toLap.LengthGd() > 0.3 ? toLap.Normalized() : Vector2.Zero, Flat3(lap - pos).Normalized(), 2);
                }
                if (p.Grab != 0)
                    return In(Vector2.Zero, null, 0);
                // Get on the far side of the cake from his lap, then grab on.
                Vector3 side = Flat3(cp - lap).Normalized();
                Vector3 spot = cp + side.Rotated(GdVec.Up, ((pid % 5) - 2.0) * 0.5) * 1.4f;
                if (Flat(spot - pos).LengthGd() > 0.6)
                    return Go(pos, spot, 0);
                return In(Vector2.Zero, Flat3(cp - pos).Normalized(), 2);
            }
            // 2. A friend is DOWN nearby: go slap them awake.
            foreach (int dpid in s.Down.Keys())
            {
                var q = w.Player(dpid);
                if (q == null || q == p || Flat(q.Pos - pos).LengthGd() > 8.0 || p.Grab != 0)
                    continue;
                Vector3 to = q.Pos - pos;
                if (Flat(to).LengthGd() < 1.1)
                    return In(Vector2.Zero, Flat3(to).Normalized(), (t * 3.0 + pid) % 1.0 < 0.2 ? 4 : 0);
                return Go(pos, q.Pos, 0);
            }
            // 3. MAIN COURSE on: work a keg (hose or pump) if that job is free and this bot has it.
            string job = BotJob(w, pid);
            if (!job.StartsWith("pump", StringComparison.Ordinal) && s.Hover.Get(pid, "") != "")
                AimAt(w, pid, "");   // (a stale hover would make its next {grab} the button's)
            if (job != "")
            {
                int i = job[job.Length - 1] - '0';
                if (job.StartsWith("pump", StringComparison.Ordinal))
                {
                    Vector3 pp = PumpPos(s, i);
                    if (Flat(pp - pos).LengthGd() > 0.9)
                    {
                        AimAt(w, pid, "");
                        return Go(pos, pp, 0);
                    }
                    return BotPump(w, pid, i, pos);
                }
                if (s.HoseBy[i] == pid)
                {
                    Vector3 to = MouthPos(s) - pos;
                    Vector3 aim = to.Normalized();
                    aim.Y = (float)GdMath.Clamp(aim.Y - 0.15 + (Flat(to).LengthGd() > 10.0 ? 0.1 : 0.0), -0.3, Math.Sin(GdMath.DegToRad(RickAim.PitchMax)));
                    Vector2 mv = Vector2.Zero;
                    if (Flat(to).LengthGd() > 11.0 && Flat3(pos - Kegs[i]).LengthGd() < HoseTether - 1.0)
                        mv = Flat(to).Normalized();
                    return In(mv, aim, 4);
                }
                Vector3 hp = HoseHome(i);
                if (Flat(hp - pos).LengthGd() > 1.6)
                    return Go(pos, hp, 0);
                return In(Vector2.Zero, Flat3(hp - pos).Normalized(), (t * 4.0) % 1.0 < 0.5 ? 2 : 0);
            }
            var held = p.Grab > 0 ? s.Ents.Get(p.Grab, null!) : null;
            if (held != null && held.FoodKind != null)
            {
                bs.Hold += 1.0 / 60.0;
                Vector3 r = s.RickPos;
                Vector2 off = Flat(pos - r);
                double dist = off.LengthGd();
                double want = 7.5;
                if (Math.Abs(dist - want) > 1.5 && bs.Hold < 6.0)
                {
                    Vector2 dir = dist > 0.1 ? off.Normalized() : new Vector2(0, 1);
                    Vector3 goal = r + new Vector3(dir.X, 0, dir.Y) * (float)want;
                    return Go(pos, goal, 2);
                }
                float nx = (float)w.G.RandfRange(-1, 1);
                float ny = (float)w.G.RandfRange(-1, 1);
                float nz = (float)w.G.RandfRange(-1, 1);
                Vector3 noise = new Vector3(nx, ny, nz).Normalized() * (float)w.G.RandfRange(0.4, 1.5) * (Wide(s) ? 0.5f : 1.0f);
                BotThrow(w, p, MouthPos(s) + noise);
                bs.Hold = 0.0;
                return In(Vector2.Zero, new Vector3(0, 0, -1), 0);
            }
            bs.Hold = 0.0;
            // Find food: the nearest loose bit on the ground or a table.
            RickEnt? best = null;
            double bd = 1e9;
            foreach (var kv in s.Food)
            {
                var e = s.Ents.Get(kv.Key, null!);
                if (e == null || kv.Value.Fly || e.Grabbers > 0)
                    continue;
                if (e.Pos.Y > 3.5 || (e.Pos.Y > 1.6 && Flat(e.Pos - Grill).LengthGd() < 3.5))
                    continue;
                double d = e.Pos.DistanceTo(pos) + e.Mass * 0.3;
                if (d < bd)
                {
                    bd = d;
                    best = e;
                }
            }
            if (best == null)
                return Go(pos, new Vector3(0, 0, 8), 0);
            Vector3 tb = best.Pos - pos;
            return Go(pos, best.Pos, Flat(tb).LengthGd() < 1.3 ? 2 : 0);
        }

        static void AimAt(RickWorld w, int pid, string key)
        {
            w.S.Hover[pid] = key;
            w.Ev.Calls.Add(new RickCall(RickCallKind.AimAt, pid, 0, key));
        }

        /// <summary>game.gd:2014-2021 _bot_pump: aim at keg i's PUMP button (what a client's hover says), then hold
        /// {grab} on it.</summary>
        public static RickBotInput BotPump(RickWorld w, int pid, int i, Vector3 pos)
        {
            string key = GdFormat.F("m|pump%d", (long)i);
            Vector3 at = w.S.PumpButton[i];
            Vector3 aim = (at - (pos + GdVec.Up * 0.65f)).Normalized();
            if (w.S.Hover.Get(pid, "") != key)
            {
                AimAt(w, pid, key);
                return In(Vector2.Zero, aim, 0);
            }
            return In(Vector2.Zero, aim, 2);
        }

        /// <summary>game.gd:2029-2041 _cake_crew: the bots nearest the cake carry it.</summary>
        public static List<int> CakeCrew(RickWorld w)
        {
            var s = w.S;
            if (s.Now - s.CrewT > 2.0 && s.Cake != null)
            {
                s.CrewT = s.Now;
                var cand = new List<(double D, int K)>();
                foreach (var kv in s.BotSeen)
                {
                    var bp = w.Player(kv.Key);
                    if (bp != null && s.Now - kv.Value < 1.0 && !s.Down.Has(kv.Key))
                        cand.Add((bp.Pos.DistanceTo(s.Cake.Pos) - (s.Crew.Contains(kv.Key) ? 5.0 : 0.0), kv.Key));
                }
                cand.Sort((a, b) => a.D != b.D ? a.D.CompareTo(b.D) : a.K.CompareTo(b.K));
                s.Crew.Clear();
                foreach (var c in cand.Take(CakeNeeded(w.CrewN) + 1))
                    s.Crew.Add(c.K);
            }
            return s.Crew;
        }

        /// <summary>game.gd:2047-2085 _bot_job: keg jobs ("hose0", "pump0", ...), "" none.</summary>
        public static string BotJob(RickWorld w, int pid)
        {
            var s = w.S;
            if (s.Hoses.Count == 0 || s.St == "tipped" || (w.CrewN <= 3 && CourseI(s.RoundN) == 2))   // small crews: dessert is all hands on food
                return "";
            if (s.Now - s.JobsT > 2.0)
            {
                s.JobsT = s.Now;
                var bots = new List<int>();
                foreach (var kv in s.BotSeen)
                    if (s.Now - kv.Value < 1.0 && w.Player(kv.Key) != null)
                        bots.Add(kv.Key);
                var want = new List<string> { "hose0", "hose1" };
                if (w.CrewN > 3)
                    want = new List<string> { "hose0", "pump0", "hose1", "pump1" };
                want = want.Take(Math.Max(1, w.CrewN / 2)).ToList();
                foreach (string j in s.Jobs.Keys())
                    if (!want.Contains(j) || w.Player(s.Jobs[j]) == null || s.Down.Has(s.Jobs[j]))
                        s.Jobs.Remove(j);
                foreach (string j in want)
                {
                    if (s.Jobs.Has(j))
                        continue;
                    int i = j[j.Length - 1] - '0';
                    Vector3 at = j.StartsWith("pump", StringComparison.Ordinal) ? PumpPos(s, i) : HoseHome(i);
                    int best = 0;
                    double bd = 1e9;
                    foreach (int b in bots)
                    {
                        if (s.Jobs.Values().Contains(b) || s.Down.Has(b))
                            continue;
                        var bp = w.Player(b)!;
                        if (bp.Grab != 0)
                            continue;
                        double d = bp.Pos.DistanceTo(at);
                        if (d < bd)
                        {
                            bd = d;
                            best = b;
                        }
                    }
                    if (best != 0)
                        s.Jobs[j] = best;
                }
            }
            foreach (var kv in s.Jobs)
                if (kv.Value == pid)
                    return kv.Key;
            return "";
        }

        /// <summary>game.gd:2101-2105 _go.</summary>
        public static RickBotInput Go(Vector3 pos, Vector3 goal, int b)
        {
            Vector3 to = goal - pos;
            Vector2 m = Flat(to);
            Vector3 aim = m.LengthGd() > 0.05 ? new Vector3(to.X, 0, to.Z).Normalized() : new Vector3(0, 0, -1);
            return In(m.LengthGd() > 0.3 ? m.LimitLength(1.0) : Vector2.Zero, aim, b | (m.LengthGd() > 6.0 ? 16 : 0));
        }

        /// <summary>game.gd:2110-2138 _bot_throw: the best camera aim and wind-up for the held thing to pass target, then
        /// the body's normal throw (a Throw call; the held prop's Vel / LastV are set, the body lets go).</summary>
        public static void BotThrow(RickWorld w, RickBody p, Vector3 target)
        {
            var t = p.Grab > 0 ? w.S.Ents.Get(p.Grab, null!) : null;
            if (t == null)
                return;
            var flat = new Vector3((float)((double)target.X - p.Pos.X), 0, (float)((double)target.Z - p.Pos.Z));
            if (flat.LengthGd() > 0.05)
            {
                p.AimFlat = flat.Normalized();
                p.Facing = p.AimFlat;
            }
            double bestE = 1e9;
            Vector3 bestAim = p.Aim;
            double bestC = 1.0;
            foreach (var av in RickAim.HumanAims(p.AimFlat, 6.0))
            {
                for (int ci = 0; ci < 11; ci++)
                {
                    double c = 0.3 + ci * 0.07;
                    p.Aim = av;
                    double e = Closest(t.Pos, RickAim.ThrowVelocity(Math.Min(c, 1.0), t.Mass, false, p.Vel, p.Aim, p.AimFlat), target);
                    if (e < bestE)
                    {
                        bestE = e;
                        bestAim = av;
                        bestC = Math.Min(c, 1.0);
                    }
                }
            }
            p.Aim = bestAim;
            Vector3 v = RickAim.ThrowVelocity(bestC, t.Mass, false, p.Vel, p.Aim, p.AimFlat);
            p.Grab = 0;
            t.Vel = v;
            t.LastV = v;
            w.Ev.Calls.Add(new RickCall(RickCallKind.Throw, p.Pid, bestC, "", null, 0, v));
        }
    }
}
