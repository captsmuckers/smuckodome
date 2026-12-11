using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.LunchWars
{
    /// <summary>lunch_wars.gd 1228-1335 + 1547-1710 (P4-LW-13): toys breaking (bounty and XP shares, wrecks), armour,
    /// which buildings are open, toys' attacks, damage on anything (_deal, hit_toy, _hurt_toy, hit_building(s)), heals.</summary>
    public sealed partial class LunchRules
    {
        // WOOF WES's pets and the jungle camps (LW-21 / 22) fill these.
        partial void PetGone(LunchToy d);
        partial void CampAggro(int camp, int byPid);

        public void KillToy(int id, int byTeam, int byPid = 0, bool pay = true)
        {
            var d = Toys[id];
            Toys.Remove(id);
            Supply[d.T] = Math.Max(0, Supply[d.T] - 1);
            ToysBroken[d.T] += 1;
            var e = d.B;
            Vector3 at = e.Valid ? e.Position : Vector3.Zero;
            if (e.Valid)
            {
                E.Fx("poof", at, 0.6 + 0.2 * d.U.Size.Y);
                bool big = d.U.Size.Y >= 1.4 || d.U.Boss || d.U.Mega || d.U.Turret;
                double pitch = Rng.RandfRange(0.9, 1.15) / (big ? 1.0 : GdMath.Clamp(d.U.Size.Y, 0.6, 1.4));
                E.Sfx(big ? "lw_toy_crunch" : "lw_toy_pop", at, big ? 1.2 : 0.8, pitch, -1, 0);
                E.Despawn(e.Eid);
            }
            if (byPid != 0)
                ToyKills[byPid] = ToyKills.Get(byPid, 0) + 1;
            if (d.Pet)
                PetGone(d);
            else if (!d.U.Turret && !d.U.Boss && e.Valid)
                Wrecks.Add(new LunchWreck(at, d.U, d.Look, Clock));
            if (pay && byTeam >= 0 && byTeam <= 1 && byTeam != d.T)
            {
                double gold = d.U.Gold * (d.Sent ? SENT_BOUNTY : 1.0);
                ShareBounty(byTeam, at, gold, byPid);
                ShareXp(byTeam, at, XP_R, d.U.Xp);
            }
        }

        /// <summary>A toy's bounty: shared by the team's kids within BOUNTY_R; the killing blow gets +25%.</summary>
        void ShareBounty(int t, Vector3 at, double gold, int byPid)
        {
            var near = new List<int>();
            foreach (var p in E.Players())
                if (Teams.Get(p.PeerId, -1) == t && !Napping(p.PeerId) && Near2(p.Position, at, BOUNTY_R))
                    near.Add(p.PeerId);
            if (byPid > 0 || byPid < 0)
                if (!near.Contains(byPid) && E.PlayerByPeer(byPid) != null)
                    near.Add(byPid);
            if (near.Count == 0)
                return;
            double each = gold / near.Count;
            foreach (int pid in near)
            {
                var s = SlotOf(pid);
                if (s != null)
                    Earn(s, each + (pid == byPid ? gold * LAST_HIT : 0.0), at, pid == byPid);
            }
        }

        /// <summary>XP for the team's kids within r (or only those): each gets xp x (1 + 0.25 x (n - 1)) / n.</summary>
        public void ShareXp(int t, Vector3 at, double r, double xp, List<int>? only = null)
        {
            xp /= 1.0 + XP_BIG_TEAM * Math.Max(0, Slots[t].Count - 3);
            var near = only != null ? new List<int>(only) : new List<int>();
            if (near.Count == 0)
                foreach (var p in E.Players())
                    if (Teams.Get(p.PeerId, -1) == t && !Napping(p.PeerId) && Near2(p.Position, at, r))
                        near.Add(p.PeerId);
            if (near.Count == 0)
                return;
            double each = xp * (1.0 + 0.25 * (near.Count - 1)) / near.Count;
            foreach (int pid in near)
                Heroes!.GiveXp(pid, each);
        }

        public string ArmorOf(ILunchBody tgt)
        {
            if (tgt.IsPlayer)
                return "kid";
            if (Toys.TryGetValue(tgt.Eid, out var o))
                return o.U.Arm;
            return "bldg";
        }

        /// <summary>Can this building be hurt now? (inner towers after the outer, the roof and walls after a broken lane)</summary>
        public bool BldgOpen(ILunchBody b)
        {
            if (TowerAt.TryGetValue(b.Eid, out var ti))
                return TowerOpen(ti.T, ti.I);
            if (PieceOf.TryGetValue(b.Eid, out var info))
                return Pieces[info.T][info.I].On && WallsOpen(info.T);
            return false;
        }

        public bool TowerOpen(int t, int i)
        {
            string kind = TOWERS[i].Kind;
            if (kind == "outer")
                return true;
            if (kind == "inner")
                return Towers[t][i - 1] == null;
            return WallsOpen(t);
        }

        /// <summary>A MEGA ROBOT of team t within MEGA_RALLY_R of pos.</summary>
        public bool MegaNear(int t, Vector3 pos)
        {
            foreach (var kv in Toys)
            {
                var o = kv.Value;
                if (o.T == t && o.U.Mega && o.B.Valid && Near2(o.B.Position, pos, MEGA_RALLY_R))
                    return true;
            }
            return false;
        }

        public double RadiusOf(ILunchBody tgt)
        {
            if (TowerAt.Has(tgt.Eid))
                return 0.8;
            if (PieceOf.Has(tgt.Eid))
                return 1.1;
            if (Toys.TryGetValue(tgt.Eid, out var o))
                return Math.Max(o.U.Size.X, o.U.Size.Z) * 0.5;
            return 0.5;
        }

        public void ToyAttack(int id, LunchToy d, ILunchBody tgt, double mul = 1.0)
        {
            var u = d.U;
            double dmg = (d.Dmg ?? u.Dmg * d.Dmul) * MULT[u.Atk][ArmorOf(tgt)] * mul;
            if (d.Sugar)
                dmg *= RUSH_DMG;
            if (d.Lane >= 0 && !u.Mega && d.Camp == null && MegaNear(d.T, d.B.Position))
                dmg *= 1.0 + MEGA_RALLY;
            if (tgt.IsPlayer)
                dmg *= TOY_KID_MUL;
            Vector3 pos = d.B.Position;
            if (u.Ranged)
                E.ShotFx(pos + GdVec.Up * 0.4f, tgt.Position + GdVec.Up * 0.4f, 0.3, u.Glue ? "glue" : "brick");
            if (u.Stomp)
            {
                E.Fx("boom", pos, 1.2);
                foreach (int oid in Toys.Keys())
                {
                    var o = Toys[oid];
                    if (o.T != d.T && o.B.Valid && o.B.Position.DistanceTo(pos) < 3.0 && o.B != tgt)
                        HurtToy(oid, dmg * 0.5, d.T, d.Owner);
                }
            }
            Deal(tgt, dmg, d.T, d.Owner, pos, u);
            if (tgt.IsPlayer && Toys.Has(id) && Heroes!.ItemStat(tgt.PeerId, "thorns") > 0.0)
                HurtToy(id, dmg * LunchHeroes.THORNS, 1 - d.T, tgt.PeerId);
            if (u.Once && Toys.Has(id))
                KillToy(id, 1 - d.T, 0, false);
        }

        /// <summary>Damage anything: an enemy toy, kid, tower or clubhouse piece. u: the attacker's unit (null = none).</summary>
        public void Deal(ILunchBody tgt, double dmg, int byTeam, int byPid, Vector3 from, LunchUnit? u = null)
        {
            if (tgt.IsPlayer)
            {
                Vector3 push = tgt.Position - from;
                push.Y = 0f;
                bool big = u != null && u.Boss;
                tgt.ApplyImpulse((push.Normalized() * (big ? 3.0f : 0.8f) + GdVec.Up * (big ? 2.0f : 0.3f)) * tgt.Mass);
                if (u != null && u.Hug)
                    tgt.Knock(1.5);
                else if (big)
                    tgt.Knock(0.6);
                if (u != null && u.Glue)
                    Heroes!.Slow(tgt.PeerId, 0.7, 1.5);
                HurtKid(tgt, dmg, byTeam, byPid, false);
            }
            else if (tgt.IsToy)
            {
                Vector3 push2 = tgt.Position - from;
                push2.Y = 0f;
                if (!Toys.TryGetValue(tgt.Eid, out var o) || !o.U.Turret)
                    tgt.ApplyImpulse((push2.Normalized() * 1.5f + GdVec.Up * 0.6f) * Math.Min(tgt.Mass, 30.0f));
                if (u != null && u.Glue && Toys.TryGetValue(tgt.Eid, out var g))
                    g.GluedUntil = Clock + 3.0;
                HurtToy(tgt.Eid, dmg, byTeam, byPid);
            }
            else
                HitBuilding(tgt, dmg, byTeam, byPid);
        }

        /// <summary>A kid's (or ability's) damage on a toy: the push, then the damage.</summary>
        public void HitToy(int id, double dmg, int byTeam, int byPid, Vector3 from, bool push = false)
        {
            if (!Toys.TryGetValue(id, out var d))
                return;
            var e = d.B;
            if (push && e.Valid && !d.U.Turret)
            {
                Vector3 p = e.Position - from;
                p.Y = 0f;
                e.ApplyImpulse((p.Normalized() * 2.5f + GdVec.Up * 1.0f) * Math.Min(e.Mass, 30.0f));
            }
            HurtToy(id, dmg, byTeam, byPid);
        }

        public void HealToys(int t, Vector3 pos, double r, double amt)
        {
            foreach (var kv in Toys)
            {
                var o = kv.Value;
                if (o.T == t && o.Hp < o.Max && o.B.Valid && o.B.Position.DistanceTo(pos) < r)
                {
                    o.Hp = Math.Min(o.Max, o.Hp + amt);
                    E.SetState(o.B.Eid, HpState(o.Hp, o.Max));
                }
            }
        }

        /// <summary>Abilities vs buildings: the enemy's wall pieces and towers within r of pos (in a cone of half-angle deg
        /// round fwd; 180 = all round) take dmg, at most `most`, nearest first. Returns how many.</summary>
        public int HitBuildings(int t, Vector3 pos, Vector3 fwd, double r, double deg, double dmg, int most, int byPid = 0)
        {
            int e = 1 - t;
            double cosv = Math.Cos(GdMath.DegToRad(deg));
            var hits = new List<(double D, int Piece, ILunchBody? Tower)>();
            if (WallsOpen(e))
            {
                for (int i = 0; i < Pieces[e].Count; i++)
                {
                    var pc = Pieces[e][i];
                    if (!pc.On)
                        continue;
                    Vector3 to = pc.Pos - pos;
                    to.Y = 0f;
                    double dd = Math.Max(0.0, to.LengthGd() - 0.6);
                    if (dd < r && (deg >= 180.0 || to.LengthGd() < 0.8 || fwd.Dot(to.Normalized()) >= cosv))
                        hits.Add((dd, i, null));
                }
            }
            for (int i = 0; i < TOWERS.Length; i++)
            {
                var tw = Towers[e][i];
                if (tw == null || !TowerOpen(e, i))
                    continue;
                var b = E.Entity(tw.Eid);
                if (b == null)
                    continue;
                Vector3 to2 = b.Position - pos;
                to2.Y = 0f;
                double dd2 = Math.Max(0.0, to2.LengthGd() - 0.8);
                if (dd2 < r && (deg >= 180.0 || fwd.Dot(to2.Normalized()) >= cosv))
                    hits.Add((dd2, -1, b));
            }
            GdSort.Custom(hits, (a, b) => a.D < b.D);
            int n = 0;
            double bm = (byPid < 0 ? LunchHeroes.BOT_BLDG : 1.0) * (HeroOfPid(byPid) == LunchHeroes.HeroIdx("bea") ? 1.5 : 1.0);
            foreach (var h in hits)
            {
                if (n >= most)
                    break;
                n += 1;
                if (h.Tower == null)
                    DamagePiece(e, h.Piece, dmg * bm, t, byPid);
                else
                    DamageTower(h.Tower, dmg * bm, t, byPid);
            }
            return n;
        }

        public void HitBuilding(ILunchBody b, double dmg, int byTeam, int byPid = 0)
        {
            if (PieceOf.TryGetValue(b.Eid, out var info))
                DamagePiece(info.T, info.I, dmg, byTeam, byPid);
            else if (TowerAt.Has(b.Eid))
                DamageTower(b, dmg, byTeam, byPid);
        }

        /// <summary>Returns true if the toy broke.</summary>
        public bool HurtToy(int id, double dmg, int byTeam, int byPid = 0)
        {
            if (!Toys.TryGetValue(id, out var d))
                return true;
            if (byTeam == d.T)
                return false;
            if (d.Camp != null)
                CampAggro(d.Camp.Value, byPid);
            if (d.Sugar)
                dmg *= RUSH_TAKEN;
            d.Hp -= dmg;
            if (byPid != 0 && dmg >= 1.0 && d.B.Valid)
                E.HitFx(1, id, d.B.Position, GdMath.RoundI(dmg), HitFlags | (d.Hp <= 0.0 ? LunchHeroes.HF_KILL : 0), byPid, 0);
            if (d.Hp <= 0.0)
            {
                KillToy(id, byTeam, byPid);
                return true;
            }
            E.SetState(d.B.Eid, HpState(d.Hp, d.Max));
            return false;
        }
    }
}
