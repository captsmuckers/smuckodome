using System;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.LunchWars
{
    /// <summary>lunch_heroes.gd 566-690 (P4-LW-06): the basic attack (the press, the release WIND_* later, the hit).</summary>
    public sealed partial class LunchHeroes
    {
        /// <summary>The press: the swing starts now, the hit lands at the release. forced: the target a taunt makes you hit.</summary>
        public void Attack(ILunchBody p, ILunchBody? forced = null)
        {
            int pid = p.PeerId;
            var d = Kid(pid);
            var h = HeroOf(pid);
            double aspd = 1.0 + ItemStat(pid, "aspd");
            double acd = h.Acd / aspd;
            d.Atk = M.Clock + acd;
            d.WindT = M.Clock + (h.Ranged ? WIND_RANGED : WIND_MELEE) / aspd;
            d.HasWindTgt = true;
            d.WindTgt = forced;
            d.HasPressT = true;
            d.PressT = M.Clock;
            var fa = FlatAim(p);
            if (forced != null)
            {
                Vector3 to = forced.Position - p.Position;
                to.Y = 0f;
                if (to.LengthGd() > 0.1)
                    fa = to.Normalized();
            }
            p.Facing = fa;
            p.SlapAnim = 0.25 + d.WindT - M.Clock;
            Stats.Attacks += 1;
        }

        /// <summary>The release: pick what's at the aim now, lunge (melee), roll the crit, land the hit (thrown: when it arrives).</summary>
        public void Release(ILunchBody p)
        {
            int pid = p.PeerId;
            var d = Kid(pid);
            d.WindT = 0.0;
            var h = HeroOf(pid);
            int t = M.TeamOf(pid, 0);
            var fa = FlatAim(p);
            double rng = AttackRange(pid);
            double dmg = AttackDmg(pid);
            double bonus = 0.0;
            bool kb = false;
            ILunchBody? tgt = null;
            if (d.HasWindTgt && d.WindTgt != null)
            {
                tgt = d.WindTgt;
                if (!tgt.Valid || new Vector2(tgt.Position.X - p.Position.X, tgt.Position.Z - p.Position.Z).LengthGd() > rng + 0.8)
                    tgt = null;
                else
                {
                    Vector3 tto = tgt.Position - p.Position;
                    tto.Y = 0f;
                    fa = tto.LengthGd() > 0.1 ? tto.Normalized() : fa;
                }
            }
            if (tgt == null)
                tgt = M.TargetAtAim(t, p.Position, fa, rng, !h.Ranged ? 50.0 : 18.0);
            Stats.Releases = (Stats.Releases ?? 0) + 1;
            Stats.WindSum = (Stats.WindSum ?? 0.0) + (M.Clock - (d.HasPressT ? d.PressT : M.Clock));
            if (M.Clock < d.NextT)
            {
                bonus = d.Next;
                kb = d.NextKb;
                d.NextT = 0.0;
            }
            if (M.Clock < d.SneakT)
            {
                dmg *= 1.5;
                d.SneakT = 0.0;
            }
            bool crit = (double)Rng.Randf() < ItemStat(pid, "crit");
            if (h.Id == "sadie")
            {
                d.Shots += 1;
                if (d.Shots % BIG_ROCK_EVERY == 0)
                    crit = true;
            }
            if (crit)
                dmg *= CRIT_MUL;
            bool pop = M.Clock < d.PopT;
            if (pop && tgt != null && tgt.IsPlayer)
                d.PopT = 0.0;
            else
                pop = false;
            Vector3 from = p.Position + GdVec.Up * 0.5f;
            if (tgt != null)
            {
                Vector3 tto2 = tgt.Position - p.Position;
                tto2.Y = 0f;
                if (tto2.LengthGd() > 0.1)
                    fa = tto2.Normalized();
            }
            p.Facing = fa;
            var sx = ATTACK_SFX.Get(h.Id, ("lw_toss", 1.0, 0.8));
            bool big = crit || bonus > 0.0;
            M.Sfx(sx.Ev, from, sx.Size * (big ? 1.35 : 1.0), sx.Pitch * (big ? 0.85 : 1.0), t, pid);
            if (h.Ranged)
            {
                Vector3 to = tgt != null ? tgt.Position + GdVec.Up * 0.3f : from + fa * (float)rng;
                double dur = from.DistanceTo(to) / 22.0;
                M.ShotFx(from, to, dur, crit ? "rock" : (h.Shot ?? "pebble"));
                if (tgt != null)
                {
                    var tg = tgt;
                    double total = dmg + bonus;
                    bool kb2 = kb, crit2 = crit, pop2 = pop;
                    M.Later(dur, () => Hit(pid, t, tg, total, kb2, from, crit2, pop2));
                }
            }
            else
            {
                p.ApplyImpulse(fa * (float)LUNGE * p.Mass);
                if (tgt != null)
                {
                    Hit(pid, t, tgt, dmg + bonus, kb, from, crit, pop);
                    M.Fx("poof", tgt.Position + GdVec.Up * 0.4f, bonus <= 0.0 && !crit ? 0.35 : 0.9);
                    if (ItemStat(pid, "cleave") > 0.0)
                    {
                        foreach (var e in M.EnemiesIn(t, tgt.Position, fa, CLEAVE_R, 180.0))
                            if (e != tgt && e.IsToy)
                                M.HitToy(e.Eid, (dmg + bonus) * CLEAVE * (1.0 + ItemStat(pid, "toys")), t, pid, from, false);
                    }
                }
            }
        }

        void Hit(int pid, int t, ILunchBody? tgt, double dmg, bool kb, Vector3 from, bool crit = false, bool pop = false)
        {
            if (tgt == null || !tgt.Valid)
                return;
            var d = Kid(pid);
            d.HasLastTgt = true;
            d.LastTgt = tgt;
            d.LastT = M.Clock;
            M.HitFlags = crit ? HF_CRIT : 0;
            if (tgt.IsPlayer)
            {
                Vector3 push = tgt.Position - from;
                push.Y = 0f;
                tgt.ApplyImpulse((push.Normalized() * (float)(kb ? 5.0 : (crit ? 2.4 : 1.6)) + GdVec.Up * (float)(kb ? 2.5 : 0.6)) * tgt.Mass);
                int tpid = tgt.PeerId;
                double hp0 = M.KidHp.Get(tpid, 0.0);
                M.HitKid(tgt, dmg, t, pid);
                if (ItemStat(pid, "sour") > 0.0)
                    Kid(tpid).SourT = M.Clock + SOUR_T;
                if (pop)
                    M.FloatKid(tgt, POP_FLOAT, t, pid);
                double took = hp0 - M.KidHp.Get(tpid, hp0);
                var by = M.PlayerByPeer(pid);
                if (ItemStat(tpid, "thorns") > 0.0 && took > 0.0 && by != null)
                {
                    M.HitFlags = 0;
                    M.HitKid(by, took * THORNS, M.TeamOf(tpid, 0), tpid);
                }
            }
            else if (M.HasToy(tgt.Eid))
                M.HitToy(tgt.Eid, dmg * (1.0 + ItemStat(pid, "toys")), t, pid, from, kb || crit);
            else
            {
                double bm = SLAP_BLDG * (1.0 + ItemStat(pid, "toys")) * (HeroOf(pid).Bldg ?? 1.0) * (pid < 0 ? BOT_BLDG / BOT_DMG : 1.0);
                M.HitBuilding(tgt, dmg * bm, t, pid);
            }
            M.HitFlags = 0;
        }
    }
}
