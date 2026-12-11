using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd:1331-1339 _shot: log one shot for the clients (4 bytes: lane, cell, id as u16).</summary>
        public static void Shot(LtwMatch m, int i, int c, int id)
        {
            if (m.NShots >= 120)
                return;
            m.Shots.Add((byte)i);
            m.Shots.Add((byte)c);
            m.Shots.Add((byte)(id & 0xFF));
            m.Shots.Add((byte)((id >> 8) & 0xFF));   // encode_u16 is little-endian
            m.NShots += 1;
        }

        /// <summary>line_tower_wars.gd:1397-1500 _towers_tick: every gadget's cooldown, target pick and hit.</summary>
        public static void TowersTick(LtwMatch m, double dt)
        {
            // by_lane: lane -> its pests, built once from creeps in order. It is NOT rebuilt when pests die,
            // so every loop re-checks m.Creeps.Has(d.Id) where the GDScript does.
            var byLane = new GdDict<int, List<LtwPest>>();
            foreach (var kv in m.Creeps)
            {
                var d = kv.Value;
                if (!byLane.Has(d.Lane))
                    byLane[d.Lane] = new List<LtwPest>();
                byLane[d.Lane].Add(d);
            }
            foreach (var l in m.Lanes)
            {
                if (!l.Alive)
                    continue;
                var list = byLane.Get(l.I, new List<LtwPest>());
                var auras = l.Aura;
                foreach (var kv in l.Towers)
                {
                    int c = kv.Key;
                    var tw = kv.Value;
                    tw.Cd -= dt;
                    if (tw.Cd > 0.0 || list.Count == 0 || (tw.Bt ?? 0.0) > 0.0)
                        continue;
                    var s = Stat(tw.K, l.Lvls[c]);
                    if (!(LtwTables.Num(s.Get("dmg", 0.0)) > 0.0))   // Races.shoots(S)
                    {
                        tw.Cd = 1.0;
                        continue;
                    }
                    var boost = auras.Get(c, Vector2.One);
                    double mul = boost.X;
                    var at = LtwGrid.CellCenter(c);
                    double rng = LtwTables.Num(s["rng"]);
                    double r2 = rng * rng;
                    var dmt = Races.Mult[(string)s["dt"]!];
                    bool air = (bool)s["air"]!;
                    if ((bool)s.Get("pulse", false)!)
                    {
                        // Kiddie pool / vines / freezer...: everything walking in range, every tick.
                        tw.Cd = LtwTables.Num(s["cd"]) * boost.Y;
                        foreach (var d in list)
                        {
                            if (m.Creeps.Has(d.Id) && !LtwTables.Creeps[d.K].Fly && DistSq(at, d.X, d.Z) < r2)
                            {
                                double slow = LtwTables.Num(s.Get("slow", 0.0));
                                if (slow > 0.0)
                                {
                                    d.Slow = Math.Max(d.SlowT > 0.0 ? d.Slow : 0.0, slow * (LtwTables.Creeps[d.K].Heavy ? 0.5 : 1.0));
                                    d.SlowT = 0.4;
                                }
                                OnHit(d, s, mul, l.I, m.Creeps);
                                if (m.Creeps.Has(d.Id))
                                    Hurt(m, d.Id, LtwTables.Num(s["dmg"]) * LtwTables.Num(s["cd"]) * mul * dmt[LtwTables.Creeps[d.K].Arm], l.I);
                            }
                        }
                        continue;
                    }
                    long back = (long)LtwTables.Num(s.Get("back", 0L));
                    // Everything else: the pest in range closest to the door.
                    LtwPest? best = null;
                    double bp = double.PositiveInfinity;
                    var inr = new List<LtwPest>();
                    foreach (var d in list)
                    {
                        if (!m.Creeps.Has(d.Id))
                            continue;
                        var cd = LtwTables.Creeps[d.K];
                        if (cd.Fly && !air)
                            continue;
                        if (back > 0 && (cd.Boss || cd.Heavy || d.Imm > 0.0))
                            continue;
                        if (DistSq(at, d.X, d.Z) > r2)   // (strict >: equal is in range)
                            continue;
                        inr.Add(d);
                        double pr = Progress(d, l);
                        if (pr < bp)
                        {
                            bp = pr;
                            best = d;
                        }
                    }
                    if (best == null)
                    {
                        tw.Cd = 0.1;
                        continue;
                    }
                    tw.Cd = LtwTables.Num(s["cd"]) * boost.Y;
                    Shot(m, l.I, c, best.Id);
                    double dmg = LtwTables.Num(s["dmg"]) * mul;
                    double splash = LtwTables.Num(s.Get("splash", 0.0));
                    if (splash > 0.0)
                    {
                        var bpos = new Vector2((float)best.X, (float)best.Z);
                        bool flyOk = LtwTables.Creeps[best.K].Fly;
                        foreach (var d in list)
                        {
                            if (m.Creeps.Has(d.Id) && LtwTables.Creeps[d.K].Fly == flyOk && MathF.Sqrt(DistSq(bpos, d.X, d.Z)) < splash)
                            {
                                OnHit(d, s, mul, l.I, m.Creeps);
                                if (m.Creeps.Has(d.Id))
                                    Hurt(m, d.Id, dmg * dmt[LtwTables.Creeps[d.K].Arm], l.I);
                            }
                        }
                    }
                    else if (back > 0)
                    {
                        var targets = (bool)s.Get("multi", false)! ? inr : new List<LtwPest> { best };
                        foreach (var d in targets)
                        {
                            if (m.Creeps.Has(d.Id))
                            {
                                Bounce(d, l, (int)back);
                                Hurt(m, d.Id, dmg * dmt[LtwTables.Creeps[d.K].Arm], l.I);
                            }
                        }
                    }
                    else if ((long)LtwTables.Num(s.Get("chain", 0L)) > 1)
                    {
                        // Bug zapper / jumper cables: the zap jumps to the next nearest pests (within 2.5 m of the last one).
                        long chain = (long)LtwTables.Num(s.Get("chain", 0L));
                        var hit = new List<LtwPest> { best };
                        var last = best;
                        for (long j = 0; j < chain - 1; j++)
                        {
                            LtwPest? nb = null;
                            double nd = 6.25;
                            foreach (var d in list)
                            {
                                if (m.Creeps.Has(d.Id) && !hit.Contains(d) && (air || !LtwTables.Creeps[d.K].Fly))
                                {
                                    float dd = ChainDistSq(d, last);
                                    if (dd < nd)
                                    {
                                        nd = dd;
                                        nb = d;
                                    }
                                }
                            }
                            if (nb == null)
                                break;
                            hit.Add(nb);
                            last = nb;
                        }
                        foreach (var d in hit)
                        {
                            OnHit(d, s, mul, l.I, m.Creeps);
                            if (m.Creeps.Has(d.Id))
                                Hurt(m, d.Id, dmg * dmt[LtwTables.Creeps[d.K].Arm], l.I);
                        }
                    }
                    else
                    {
                        OnHit(best, s, mul, l.I, m.Creeps);
                        if (m.Creeps.Has(best.Id))
                            Hurt(m, best.Id, dmg * dmt[LtwTables.Creeps[best.K].Arm], l.I);
                    }
                }
            }
        }

        /// <summary>:1428/:1449 at.distance_squared_to(Vector2(d.x, d.z)): Godot's Vector2 is 32-bit, so the
        /// difference and the sum of squares are float; the comparison against r2 (double) widens the result.</summary>
        static float DistSq(Vector2 at, double x, double z)
        {
            float dx = at.X - (float)x;
            float dz = at.Y - (float)z;
            return dx * dx + dz * dz;
        }

        /// <summary>:1484 Vector2(d.x - last.x, d.z - last.z).length_squared(): the difference is computed in
        /// double, each component cast to float, the sum of squares in float.</summary>
        static float ChainDistSq(LtwPest d, LtwPest last)
        {
            float dx = (float)(d.X - last.X);
            float dz = (float)(d.Z - last.Z);
            return dx * dx + dz * dz;
        }
    }
}