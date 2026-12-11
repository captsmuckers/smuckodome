using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.LunchWars
{
    /// <summary>lunch_wars.gd 2100-2268 (P4-LW-18): kids getting hurt (aggro, mitigation, NOT NAP TIME), knocked out (the
    /// bounty, assists, streaks, XP, the nap), the per-tick fountain / sandbox / wake-up, thrown kids' aggro; and the KO
    /// callout's word (6913-6946; the banner itself is the engine's).</summary>
    public sealed partial class LunchRules
    {
        public const double MULTI_T = 10.0;

        public bool InTent(ILunchBody p) => Near2(p.Position, At(Teams.Get(p.PeerId, 0), NAP_TENT), 3.0);

        public bool Napping(int pid) => NapUntil.Has(pid) && Clock < NapUntil[pid];

        /// <summary>Team t can see kid q (PJ PIP's SNEAK hides him further than 4 m).</summary>
        public bool CanSee(int t, ILunchBody q)
        {
            if (Heroes == null || !Heroes.Sneaking(q.PeerId))
                return true;
            foreach (var p in E.Players())
                if (Teams.Get(p.PeerId, -1) == t && Near2(p.Position, q.Position, 4.0))
                    return true;
            return false;
        }

        /// <summary>A kid's hit on a kid (basic attacks and abilities): tower and toy aggro, then the damage.</summary>
        public void HitKid(ILunchBody p, double dmg, int byTeam, int byPid) => HurtKid(p, dmg, byTeam, byPid, true);

        public void HurtKid(ILunchBody p, double dmg, int byTeam, int byPid, bool kidHit = false)
        {
            int pid = p.PeerId;
            int t = Teams.Get(pid, -1);
            if (t == byTeam || t < 0 || Napping(pid) || Heroes == null)
                return;
            if (kidHit && byPid != 0)
                Aggro(E.PlayerByPeer(byPid), p);
            dmg = Heroes.Mitigate(pid, dmg, byPid);
            if (Heroes.TimedOut(pid))
                return;
            KidHurt[pid] = Clock;
            double mx = MaxHp(pid);
            KidHp[pid] = KidHp.Get(pid, mx) - dmg;
            if (dmg >= 1.0)
            {
                int hf = HitFlags;
                if (dmg >= 0.12 * MaxHp(pid))
                    hf |= LunchHeroes.HF_BIG;
                if (KidHp[pid] <= 0.0 && !Heroes.Nonap(pid))
                    hf |= LunchHeroes.HF_KILL;
                E.HitFx(0, pid, p.Position, GdMath.RoundI(dmg), hf, byPid, pid);
            }
            if (KidHp[pid] > 0.0)
                return;
            if (Heroes.Nonap(pid))
            {
                KidHp[pid] = 1.0;
                return;
            }
            Ko(p, byTeam, byPid);
        }

        /// <summary>A kid hit one of our kids: our towers in range of both, and our toys near the attacker, go for them (2 s).</summary>
        void Aggro(ILunchBody? attacker, ILunchBody victim)
        {
            if (attacker == null || !attacker.Valid)
                return;
            int vt = Teams.Get(victim.PeerId, 0);
            for (int i = 0; i < TOWERS.Length; i++)
            {
                var tw = Towers[vt][i];
                if (tw == null)
                    continue;
                var b = E.Entity(tw.Eid);
                if (b == null)
                    continue;
                double r = TowerRange(tw, attacker);
                if (Near2(b.Position, victim.Position, r) && Near2(b.Position, attacker.Position, r))
                {
                    tw.Force = attacker;
                    tw.ForceT = Clock + 2.0;
                }
            }
            foreach (var kv in Toys)
            {
                var o = kv.Value;
                if (o.T == vt && o.B.Valid && Near2(o.B.Position, attacker.Position, 8.0))
                {
                    o.Force = attacker;
                    o.ForceT = Clock + 2.0;
                    o.Re = 0.0;
                }
            }
        }

        /// <summary>Knocked out: the KO bounty and XP (killer and assisters), K / D / A, then a nap in the tent.</summary>
        void Ko(ILunchBody p, int byTeam, int byPid)
        {
            int pid = p.PeerId;
            int t = Teams.Get(pid, 0);
            var d = Heroes!.Kid(pid);
            int lv = d.Lv;
            Vector3 pos = p.Position;
            int killer = byPid != 0 && Teams.Get(byPid, -1) == 1 - t && E.PlayerByPeer(byPid) != null ? byPid : 0;
            var hitters = new List<int>();
            double lastT = -1e9;
            foreach (var kv in d.Hitby)
            {
                int q = kv.Key;
                if (Clock - kv.Value < ASSIST_T && Teams.Get(q, -1) == 1 - t && E.PlayerByPeer(q) != null)
                {
                    hitters.Add(q);
                    if (killer == 0 && kv.Value > lastT)
                        lastT = kv.Value;
                }
            }
            if (killer == 0 && hitters.Count > 0)
                foreach (int q in hitters)
                    if (GdMath.IsEqualApprox(d.Hitby[q], lastT))
                        killer = q;
            var assists = new List<int>();
            foreach (int q in hitters)
                if (q != killer && Near2(E.PlayerByPeer(q)!.Position, pos, ASSIST_R))
                    assists.Add(q);
            bool first = killer != 0 && !FirstBlood;
            int vstreak = d.Streak;
            if (killer != 0)
            {
                double gold = 60.0 + 6.0 * lv + GdMath.Clamp(20.0 * (d.Streak - 2), 0.0, 100.0) + (!FirstBlood ? 50.0 : 0.0);
                FirstBlood = true;
                var ks = SlotOf(killer);
                if (ks != null)
                    Earn(ks, gold, pos);
                var kd = Heroes.Kid(killer);
                kd.Kills += 1;
                kd.Streak += 1;
                foreach (int a in assists)
                {
                    var s = SlotOf(a);
                    if (s != null)
                        Earn(s, 40.0 / assists.Count, pos);
                    Heroes.Kid(a).Assists += 1;
                }
                var who = new List<int> { killer };
                who.AddRange(assists);
                ShareXp(1 - t, pos, 0.0, 60.0 + 14.0 * lv, who);
            }
            else if (byTeam >= 0 && byTeam <= 1)
                ShareXp(byTeam, pos, ASSIST_R, (60.0 + 14.0 * lv) * 0.5);
            if (byTeam >= 0 && byTeam <= 1)
                TeamKos[byTeam] += 1;
            d.Deaths += 1;
            d.Streak = 0;
            d.Hitby = new GdDict<int, double>();
            d.Chan = null;
            Feed("ko", killer, pid, 1 - t);
            Callout(killer, pid, first, vstreak);
            E.Fx("poof", pos, 1.0);
            E.Release(p);
            double rx = Rng.RandfRange(-1.4, 1.4);
            double rz = Rng.RandfRange(-1.0, 1.0);
            E.Respawn(p, At(t, NAP_TENT + new Vector2((float)rx, (float)rz), 1.2));
            double nap = NAP_BASE + NAP_LV * lv + NAP_LATE * Math.Max(0.0, (Clock - 600.0) / 60.0) + (Recess ? 3.0 : 0.0);
            nap *= 1.0 + NAP_TEAM * Math.Max(0, TeamSize - 3);
            p.Knock(nap);
            NapUntil[pid] = Clock + nap;
            KidHp[pid] = MaxHp(pid);
        }

        public void KidsTick(double dt)
        {
            foreach (var p in E.Players())
            {
                int pid = p.PeerId;
                int t = Teams.Get(pid, 0);
                if (!KidHp.Has(pid))
                    KidHp[pid] = MaxHp(pid);
                KidHp[pid] = Math.Min(KidHp[pid], MaxHp(pid));
                Vector3 pos = p.Position;
                if (NapUntil.Has(pid) && Clock >= NapUntil[pid])
                {
                    NapUntil.Remove(pid);
                    E.Sfx("lw_respawn", pos + GdVec.Up, 0.9, 1.0, t, pid);
                }
                if (Near2(pos, At(t, NAP_TENT), FOUNTAIN_R))
                {
                    Heroes!.Heal(pid, MaxHp(pid) * FOUNTAIN * dt);
                    var d = Heroes.Kid(pid);
                    d.En = Math.Min(Heroes.MaxEnergy(pid), d.En + Heroes.MaxEnergy(pid) * FOUNTAIN * dt);
                }
                if (Math.Abs(pos.X) < SANDBOX.X && Math.Abs(pos.Z) < SANDBOX.Y)
                {
                    var hv = new Vector3(p.Velocity.X, 0, p.Velocity.Z);
                    p.ApplyForce(-hv * 9.0f * p.Mass);
                }
            }
        }

        /// <summary>A thrown kid counts as a hit on them (tower and toy aggro), no damage.</summary>
        public void OnSlap(ILunchBody a, ILunchBody b)
        {
            int ta = Teams.Get(a.PeerId, -1);
            int tb = Teams.Get(b.PeerId, -1);
            if (ta >= 0 && tb >= 0 && ta != tb)
                Aggro(a, b);
        }

        /// <summary>KO callouts: FIRST BLOOD, DOUBLE / TRIPLE KO (the same kid within 10 s), ON A ROLL, SHUT DOWN, KO.</summary>
        public void Callout(int killer, int victim, bool first, int victimStreak)
        {
            string word = "KO";
            if (killer != 0)
            {
                var mk = Multi.Get(killer, (0L, -100.0));
                long n = Clock - mk.T < MULTI_T ? mk.N + 1 : 1;
                Multi[killer] = (n, Clock);
                int streak = Heroes!.Kid(killer).Streak;
                if (first)
                    word = "FIRST BLOOD";
                else if (n >= 3)
                    word = "TRIPLE KO";
                else if (n == 2)
                    word = "DOUBLE KO";
                else if (victimStreak >= 3)
                    word = "SHUT DOWN";
                else if (streak >= 3)
                    word = "ON A ROLL";
            }
            Callouts.Add((word, killer, victim));
            int kt = Teams.Get(victim, 0);
            E.Callout(word, killer != 0 ? PnameOf(killer) : "", killer != 0 ? HeroOfPid(killer) : -1, PnameOf(victim), HeroOfPid(victim), 1 - kt, killer, victim);
        }
    }
}
