using System;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.LunchWars
{
    /// <summary>lunch_wars.gd 1796-1974 (P4-LW-16): towers (HP by team size; the look is the engine's), damage on them
    /// (fortify, backdoor protection, recess, the rewards), and their aim and shots (League-style aggro, the ramp on a
    /// kid, the roof's two targets, the inner sprinkler's splash).</summary>
    public sealed partial class LunchRules
    {
        public const double TOWER_CHARGE = 0.3;

        partial void BuildTower(int t, int i)
        {
            string kind = TOWERS[i].Kind;
            double h = kind == "roof" ? 3.4 : 3.0;
            int eid = E.SpawnTower(t, i, kind, At(t, TOWERS[i].Pos, h * 0.5));
            TowerAt[eid] = (t, i);
            double mx = TOWER_HP[kind] * (1.0 + TOWER_PER_KID * Math.Max(0, TeamSize - 3));
            Towers[t][i] = new LunchTower { Eid = eid, Kind = kind, Lane = TOWERS[i].Lane, Hp = mx, Max = mx, Cd = 1.0 };
        }

        public void DamageTower(ILunchBody b, double dmg, int byTeam, int byPid = 0)
        {
            var ti = TowerAt[b.Eid];
            int t = ti.T;
            var tw = Towers[t][ti.I];
            if (tw == null || tw.Eid != b.Eid || byTeam == t || !TowerOpen(t, ti.I))
                return;
            if (Clock < FORTIFY_UNTIL)
                dmg *= 0.5;
            // Backdoor protection: with none of the attackers' toys near, a tower takes 75% less.
            if (ToysNearCount(byTeam, b.Position, tw.Kind == "roof" ? 16.0 : 10.0) == 0)
                dmg *= 0.25;
            if (Recess)
                dmg *= 1.5;
            tw.Hp -= dmg;
            int st = HpState(tw.Hp, tw.Max);
            E.SetState(b.Eid, st);
            if (tw.Hp > 0.0)
            {
                if (SndOk($"tower|{b.Eid}", 0.25))
                    E.Sfx("lw_tower_hit", b.Position + GdVec.Up, 1.0, 1.0 - 0.05 * st, -1, 0);
                if (SndOk($"alert|{t}|{ti.I}", 8.0))
                    E.TeamCue(t, "lw_alert", 0.8);
            }
            if (tw.Hp <= 0.0)
            {
                Towers[t][ti.I] = null;
                TowersDown[byTeam] += 1;
                E.Fx("boom", b.Position, 1.6);
                E.Sfx("lw_wall_break", b.Position + GdVec.Up, 1.6, 0.8, -1, 0);
                E.TeamCue(t, "lw_lost", 0.9);
                E.TeamCue(byTeam, "lw_gain", 0.8);
                E.Despawn(b.Eid);
                if (FirstTowerT < 0.0)
                    FirstTowerT = Clock;
                foreach (var s in Slots[byTeam])
                    Earn(s, 120.0 + (s.Pid == byPid ? 50.0 : 0.0));
                ShareXp(byTeam, b.Position, 20.0, 100.0 * 1.0);
                Feed("tower", byPid, -1, byTeam);
                int lane = TOWERS[ti.I].Lane;
                if (lane >= 0 && LaneBroken(t, lane) && FirstBrokenT < 0.0)
                    FirstBrokenT = Clock;
            }
        }

        public void TowersTick(double dt)
        {
            for (int t = 0; t < 2; t++)
            {
                for (int i = 0; i < TOWERS.Length; i++)
                {
                    var tw = Towers[t][i];
                    if (tw == null)
                        continue;
                    var b = E.Entity(tw.Eid);
                    if (b == null)
                    {
                        Towers[t][i] = null;
                        continue;
                    }
                    tw.Cd -= dt;
                    if (tw.Cd > 0.0)
                    {
                        var tg = tw.Tgt;
                        if (tw.Cd <= TOWER_CHARGE && tw.Cd + dt > TOWER_CHARGE && tg != null && tg.Valid && Near2(tg.Position, b.Position, TowerRange(tw, tg) + 0.5))
                            E.Sfx("lw_tower_charge", b.Position + GdVec.Up * 1.7f, 0.8, 1.0 + 0.12 * tw.Ramp, -1, 0);
                        continue;
                    }
                    Vector3 pos = b.Position;
                    var tgt = TowerTarget(t, tw, pos, null);
                    if (tgt == null)
                    {
                        tw.Ramp = 0;
                        continue;
                    }
                    tw.Cd = 1.0;
                    TowerShoot(t, tw, pos, tgt);
                    if (tw.Kind == "roof")
                    {
                        var t2 = TowerTarget(t, tw, pos, tgt);
                        if (t2 != null)
                            TowerShoot(t, tw, pos, t2);
                    }
                }
            }
        }

        public double TowerRange(LunchTower tw, ILunchBody? q)
        {
            double r = TOWER_RANGE[tw.Kind];
            if (tw.Kind == "roof" && q != null && q.IsPlayer && InYard(q.Position, 1 - Teams.Get(q.PeerId, 0)))
                r = TOWER_KIDS_YARD;
            return r;
        }

        /// <summary>Tower aggro: a kid who just hit one of ours in range, else the current target while in range, else the
        /// nearest enemy toy, else the nearest enemy kid.</summary>
        ILunchBody? TowerTarget(int t, LunchTower tw, Vector3 pos, ILunchBody? skip)
        {
            int e = 1 - t;
            var f = tw.Force;
            if (f != null && f != skip && Clock < tw.ForceT && f.Valid && f.Knocked <= 0.0 && Near2(f.Position, pos, TowerRange(tw, f) + 0.5))
                return f;
            var cur = tw.Tgt;
            if (cur != null && cur != skip && cur.Valid && TowerOk(t, cur) && Near2(cur.Position, pos, TowerRange(tw, cur) + 0.5))
                return cur;
            ILunchBody? best = null;
            double bd = 1e9;
            foreach (var kv in Toys)
            {
                var o = kv.Value;
                if (o.T != e || !o.B.Valid || o.B == skip)
                    continue;
                double dd = o.B.Position.DistanceTo(pos);
                if (dd < TOWER_RANGE[tw.Kind] + 0.5 && dd < bd)
                {
                    bd = dd;
                    best = o.B;
                }
            }
            if (best == null)
            {
                foreach (var p in E.Players())
                {
                    if (p == skip || !TowerOk(t, p))
                        continue;
                    double dd = new Vector2(p.Position.X - pos.X, p.Position.Z - pos.Z).LengthGd();
                    if (dd < TowerRange(tw, p) && dd < bd)
                    {
                        bd = dd;
                        best = p;
                    }
                }
            }
            return best;
        }

        bool TowerOk(int t, ILunchBody q)
        {
            if (q.IsPlayer)
                return Teams.Get(q.PeerId, -1) == 1 - t && q.Knocked <= 0.0 && !InTent(q) && CanSee(t, q);
            return Toys.Has(q.Eid);
        }

        void TowerShoot(int t, LunchTower tw, Vector3 pos, ILunchBody tgt)
        {
            if (tgt == tw.Tgt && tgt.IsPlayer)
                tw.Ramp = Math.Min(tw.Ramp + 1, 3);
            else
                tw.Ramp = 0;
            if (tw.Tgt != tgt && tgt != tw.Tgt2)
                tw.Tgt = tgt;
            var top = pos + GdVec.Up * 1.7f;
            Vector3 to = tgt.Position + GdVec.Up * 0.3f;
            E.ShotFx(top, to, top.DistanceTo(to) / 26.0, tw.Kind == "outer" ? "dart" : "water");
            bool kid = tgt.IsPlayer;
            double dmg = tw.Kind == "roof" ? 45.0 : (kid ? 40.0 : 50.0);
            if (kid)
            {
                dmg *= 1.0 + 0.3 * tw.Ramp;
                HitFlags = LunchHeroes.HF_TOWER;
                HurtKid(tgt, dmg, t, 0);
                HitFlags = 0;
            }
            else if (Toys.TryGetValue(tgt.Eid, out var o))
            {
                dmg *= o.U.Fly != null ? 2.0 : (o.U.Boss ? 0.7 : 1.0);
                HurtToy(tgt.Eid, dmg, t);
            }
            if (tw.Kind == "inner")
            {
                Vector3 at = to;
                E.Fx("splash", at, 0.9);
                foreach (int id in Toys.Keys())
                {
                    if (Toys.TryGetValue(id, out var x) && x.T == 1 - t && x.B.Valid && x.B != tgt && Near2(x.B.Position, at, 2.0))
                    {
                        var mb = x.B;
                        mb.ApplyImpulse((new Vector3(mb.Position.X - at.X, 0, mb.Position.Z - at.Z).Normalized() * 2.5f + GdVec.Up) * Math.Min(mb.Mass, 30.0f));
                        HurtToy(id, dmg * 0.4, t);
                    }
                }
            }
        }
    }
}
