using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class TltwRules
    {
        /// <summary>team_line_tower_wars.gd:1442-1556 _towers_tick: every tower's cooldown, target pick and hit.</summary>
        public static void TowersTick(TltwMatch m, double dt)
        {
            if (m.AuraDirty)
                Auras(m);
            var byLane = new GdDict<int, List<TltwCreep>>();
            foreach (var kv in m.Creeps)
            {
                var cr = kv.Value;
                if (!byLane.Has(cr.L))
                    byLane[cr.L] = new List<TltwCreep>();
                byLane[cr.L].Add(cr);
            }
            foreach (var tkv in m.Towers)
            {
                int key = tkv.Key;
                var tw = tkv.Value;
                tw.Cd -= dt;
                if (tw.Cd > 0.0 || IsBusy(tw))
                    continue;
                if (!byLane.Has(tw.L))
                {
                    tw.Cd = 0.1;
                    continue;
                }
                var list = byLane[tw.L];
                var u = Ts(tw.K, tw.Lvl);
                if (!(TltwTables.Num(u.Get("dmg", 0.0)) > 0.0))
                {
                    tw.Cd = 1.0;
                    continue;
                }
                var boost = m.Aura.Get(key, System.Numerics.Vector2.One);
                double rng = TltwTables.Num(u["rng"]);
                bool airOk = (bool)u["air"]!;
                long back = (long)TltwTables.Num(u.Get("back", 0L));
                bool soak = (bool)u.Get("soak", false)!;
                bool pulse = (bool)u.Get("pulse", false)!;
                bool area = soak || pulse;
                TltwCreep? best = null;
                long bp = 1L << 30;
                var near = new List<TltwCreep>();
                var p = tw.Pos;
                foreach (var cr in list)
                {
                    if (cr.Air && !(airOk && !pulse))
                        continue;
                    if (!m.Creeps.Has(cr.Id))
                        continue;
                    double dx = cr.X - p.X;
                    double dz = cr.Z - p.Y;
                    if (dx * dx + dz * dz > rng * rng)
                        continue;
                    near.Add(cr);
                    if (back > 0 && (cr.B != null || cr.Air))
                        continue;
                    long pr = cr.Prog;
                    if (back > 0 && cr.Boss)
                        pr += 1000;
                    if (pr < bp)
                    {
                        bp = pr;
                        best = cr;
                    }
                }
                if (best == null && !(area && near.Count > 0))
                {
                    tw.Cd = 0.1;
                    continue;
                }
                int t = tw.L / TltwGrid.MaxLanes;
                double mul = boost.X * (1.0 + TltwTables.PressureBonus * m.Pressure[t]);
                double dmg = TltwTables.Num(u["dmg"]) * mul;
                double rate = TltwTables.Num(u["rate"]);
                tw.Cd = rate * boost.Y;
                long who = TwPid(m, tw);
                string dt2 = (string)u["dt"]!;
                if (area)
                {
                    double per = soak ? dmg : dmg * rate;
                    double sf = TltwTables.Num(u.Get("slow", 0.0));
                    foreach (var cr in near)
                    {
                        if (sf > 0.0)
                        {
                            cr.SlowF = cr.SlowT > 0.0 ? Math.Max(cr.SlowF, sf) : sf;
                            cr.SlowT = soak ? 1.6 : 0.5;
                        }
                        OnHit(m, cr, u, mul, who);
                        Hurt(m, cr, per, who, dt2);
                    }
                    if (soak && m.Shots.Count < 160 && best != null)
                    {
                        m.Shots.Add(key | (tw.K << 12));
                        m.Shots.Add(best.Id);
                    }
                    continue;
                }
                if (m.Shots.Count < 160)
                {
                    m.Shots.Add(key | (tw.K << 12));
                    m.Shots.Add(best!.Id);
                }
                long chain = (long)TltwTables.Num(u.Get("chain", 0L));
                if (chain > 1)
                {
                    var hit = new List<TltwCreep> { best! };
                    var last = best!;
                    for (long j = 0; j < chain - 1; j++)
                    {
                        TltwCreep? nb = null;
                        double nd = 6.25;
                        foreach (var cr in list)
                            if (m.Creeps.Has(cr.Id) && !hit.Contains(cr) && (airOk || !cr.Air))
                            {
                                var v = new System.Numerics.Vector2((float)(cr.X - last.X), (float)(cr.Z - last.Z));
                                double dd = v.X * v.X + v.Y * v.Y;
                                if (dd < nd)
                                {
                                    nd = dd;
                                    nb = cr;
                                }
                            }
                        if (nb == null)
                            break;
                        hit.Add(nb);
                        last = nb;
                    }
                    foreach (var cr in hit)
                    {
                        OnHit(m, cr, u, mul, who);
                        Hurt(m, cr, dmg, who, dt2);
                    }
                }
                else if (back > 0)
                {
                    if (best!.Boss)
                        Hurt(m, best, dmg * 2.0, who, dt2);
                    else
                    {
                        var who2 = (bool)u.Get("multi", false)! ? near : new List<TltwCreep> { best };
                        foreach (var cr in who2)
                            if (m.Creeps.Has(cr.Id) && !cr.Boss && !cr.Air && cr.B == null)
                            {
                                Bounce(m, cr, (int)back);
                                Hurt(m, cr, dmg, who, dt2);
                            }
                    }
                }
                else if (u.Has("splash") && TltwTables.Num(((Array)u["splash"]!).GetValue(0)) > 0.0)
                {
                    var sp = (Array)u["splash"]!;
                    foreach (var cr in near)
                    {
                        if (cr == best)
                        {
                            OnHit(m, cr, u, mul, who);
                            Hurt(m, cr, dmg, who, dt2);
                        }
                        else if (cr.Air == best!.Air && new System.Numerics.Vector2((float)(cr.X - best.X), (float)(cr.Z - best.Z)).LengthGd() < TltwTables.Num(sp.GetValue(0)))
                        {
                            OnHit(m, cr, u, mul, who);
                            Hurt(m, cr, dmg * TltwTables.Num(sp.GetValue(1)), who, dt2);
                        }
                    }
                }
                else
                {
                    OnHit(m, best!, u, mul, who);
                    Hurt(m, best!, dmg, who, dt2);
                }
            }
        }
    }
}
