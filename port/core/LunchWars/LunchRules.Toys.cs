using System;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.LunchWars
{
    /// <summary>lunch_wars.gd 1176-1227 (the logic half of _spawn_toy: supply, lane, HP scale, the toy record) + 1336-1423
    /// (P4-LW-14): what a toy wants to hit, whether a target is still good, stuns; _nearest_kid (3428). The toys' steering
    /// (_toys_tick 1424-1545) is LW-30's, with their look (LW-29).</summary>
    public sealed partial class LunchRules
    {
        /// <summary>Spawn a toy: its eid, 0 if the team is at SUPPLY_MAX (summons with extra.Force go past it).</summary>
        public int SpawnToy(int t, int look, LunchUnit u, Vector3 pos, int owner, int lane = -1, LunchToyExtra? extra = null)
        {
            extra ??= new LunchToyExtra();
            if (Supply[t] >= SUPPLY_MAX && !extra.Force)
                return 0;
            double y = u.Size.Y * 0.5 + 0.05;
            if (u.Fly != null)
                y = u.Fly.Value;
            int eid = E.SpawnToy(t, look, u, new Vector3(pos.X, (float)y, pos.Z), extra, owner);
            var b = E.Entity(eid)!;
            if (lane < 0)
                lane = Math.Abs(pos.Z - ALLEY_Z) > 6.0 ? 0 : 1;
            double off = lane == 0 ? Rng.RandfRange(-3.0, 3.0) : Rng.RandfRange(-1.0, 1.0);
            double sc = (!u.Turret ? ToyScale() : 1.0) * (extra.Mul ?? 1.0);
            double hp = extra.Hp ?? u.Hp * sc;
            var d = new LunchToy
            {
                B = b, T = t, Look = look, U = u, Hp = hp, Max = hp, Lane = lane, Dmul = sc, Wp = 0, Pts = LanePts(t, lane, off),
                Cd = Rng.Randf() * 0.5, Tgt = null, Re = 0.0, Owner = owner, Stuck = 0.0, Hop = Rng.Randf() * 2.0, Sent = extra.Sent,
                Until = extra.Until ?? 0.0, Force = null, ForceT = 0.0,
            };
            if (extra.Dmg != null)
                d.Dmg = extra.Dmg.Value;
            if (extra.Sugar)
                d.Sugar = true;
            Toys[eid] = d;
            Supply[t] += 1;
            ToysMade[t] += 1;
            return eid;
        }

        /// <summary>Lane toys get +4% HP and damage a minute from SCALE_FROM.</summary>
        double ToyScale() => 1.0 + 0.04 * Math.Max(0.0, (Clock - SCALE_FROM) / 60.0);

        /// <summary>What a toy wants to hit: its forced target, the lunch thief, the kid chasing our carrier, enemy toys,
        /// then towers and walls, then kids.</summary>
        public ILunchBody? PickTarget(LunchToy d, Vector3 pos)
        {
            int t = d.T;
            var u = d.U;
            int e = 1 - t;
            if (d.Force != null && Clock < d.ForceT && ValidTarget(d, d.Force) && Near2(d.Force.Position, pos, 9.0))
                return d.Force;
            if (LunchState[t] == 1)
            {
                foreach (int pid in LunchCarriers[t])
                {
                    var c = E.PlayerByPeer(pid);
                    if (c != null && c.Valid && c.Position.DistanceTo(pos) < 25.0)
                        return c;
                }
            }
            if (LunchState[e] == 1 && LunchCarriers[e].Count > 0)
            {
                var cr = E.PlayerByPeer(LunchCarriers[e][0]);
                if (cr != null && cr.Valid && Teams.Get(cr.PeerId, -1) == t && Near2(cr.Position, pos, 12.0))
                {
                    var chaser = NearestKid(e, cr.Position, GUARD_R, t);
                    if (chaser != null)
                        return chaser;
                }
            }
            bool melee = !u.Ranged && u.Fly == null && !u.Turret;
            ILunchBody? best = null;
            double bd = 1e9;
            double toyR = melee ? 5.0 : u.Rng + 1.0;
            foreach (var kv in Toys)
            {
                var o = kv.Value;
                if (o.T == t || !o.B.Valid || o.Camp != null)
                    continue;
                if (melee && (o.U.Fly ?? 0.0) >= 2.0)
                    continue;
                double dd = o.B.Position.DistanceTo(pos);
                if (dd < toyR && dd < bd)
                {
                    bd = dd;
                    best = o.B;
                }
            }
            if (best != null)
                return best;
            bool sieging = d.Wp >= d.Pts.Count;
            bool smash = u.Atk == "smash";
            double bldgR = sieging ? 30.0 : (smash ? 9.0 : 7.0);
            if (u.Turret)
                bldgR = u.Rng + 1.0;
            for (int i = 0; i < TOWERS.Length; i++)
            {
                var tw = Towers[e][i];
                if (tw == null || !TowerOpen(e, i))
                    continue;
                var b = E.Entity(tw.Eid);
                if (b == null)
                    continue;
                double dd = b.Position.DistanceTo(pos);
                if (dd < bldgR && dd < bd)
                {
                    bd = dd;
                    best = b;
                }
            }
            if (WallsOpen(e) && (sieging || Near2(pos, At(e, HOME), 12.0) || u.Turret))
            {
                foreach (var pc in Pieces[e])
                {
                    if (!pc.On)
                        continue;
                    double dd = pc.Pos.DistanceTo(pos) + (pc.Door ? 0.0 : 1.0);
                    if (dd < bldgR && dd < bd)
                    {
                        bd = dd;
                        best = E.Entity(pc.Eid);
                    }
                }
            }
            if (best != null)
                return best;
            double kidR = melee ? 4.5 : u.Rng + 0.5;
            foreach (var p in E.Players())
            {
                if (Teams.Get(p.PeerId, -1) != e || p.Knocked > 0.0 || InTent(p) || !CanSee(t, p))
                    continue;
                double dd = p.Position.DistanceTo(pos);
                if (dd < kidR && dd < bd)
                {
                    bd = dd;
                    best = p;
                }
            }
            return best;
        }

        public bool ValidTarget(LunchToy d, ILunchBody? tgt)
        {
            if (tgt == null || !tgt.Valid)
                return false;
            if (tgt.IsPlayer)
                return tgt.Knocked <= 0.0 && Teams.Get(tgt.PeerId, -1) == 1 - d.T && CanSee(d.T, tgt);
            if (tgt.IsToy)
                return Toys.Has(tgt.Eid);
            return BldgOpen(tgt);
        }

        public void StunToy(int id, double secs)
        {
            if (Toys.TryGetValue(id, out var d))
                d.StunUntil = Clock + secs;
        }

        /// <summary>The nearest awake kid of `team` within r of pos that `seenBy` can see.</summary>
        public ILunchBody? NearestKid(int team, Vector3 pos, double r, int seenBy)
        {
            ILunchBody? best = null;
            double bd = r;
            foreach (var q in E.Players())
            {
                if (Teams.Get(q.PeerId, -1) != team || q.Knocked > 0.0 || InTent(q) || !CanSee(seenBy, q))
                    continue;
                double dd = q.Position.DistanceTo(pos);
                if (dd < bd)
                {
                    bd = dd;
                    best = q;
                }
            }
            return best;
        }
    }
}
