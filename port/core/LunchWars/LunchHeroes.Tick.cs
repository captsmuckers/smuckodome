using System;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.LunchWars
{
    /// <summary>lunch_heroes.gd 437-562 + 694-748 + 1020-1046 (P4-LW-04): the per-frame tick (energy, regen, heals,
    /// speed, the Q / E / R keys and the held attack), aiming, cast() (the checks around _cast), channels.</summary>
    public sealed partial class LunchHeroes
    {
        static readonly (long Bit, int Slot)[] KeySlots = { (64, 0), (8, 1), (128, 2) };

        public void Tick(double dt)
        {
            double now = M.Clock;
            foreach (var p in M.Players())
            {
                int pid = p.PeerId;
                int t = M.TeamOf(pid, -1);
                if (t < 0)
                    continue;
                var d = Kid(pid);
                if (d.Hero < 0)
                {
                    p.SetSpeedMod(1.0);
                    continue;
                }
                var h = HeroOf(pid);
                double emx = MaxEnergy(pid);
                double regen = h.Reg + ItemStat(pid, "enreg");
                double hpreg = REGEN_HP + ItemStat(pid, "hpreg");
                if (now < d.Buffs.Get("lemon", 0.0))
                {
                    regen += 3.0;
                    hpreg += 3.0;
                }
                d.En = Math.Min(emx, d.En + regen * dt);
                double? nap = M.NapUntil(pid);
                if (p.Knocked <= 0.0 || nap == null || now >= nap.Value)
                    Heal(pid, hpreg * dt);
                var hs = d.Hots;
                for (int i = hs.Count - 1; i >= 0; i--)
                {
                    if (now >= hs[i].Until)
                        hs.RemoveAt(i);
                    else
                        Heal(pid, hs[i].Rate * dt);
                }
                p.SetSpeedMod(Speed(pid) * (M.CarryingLunch(p) ? M.CarryMul(p) : 1.0));
                p.ButtonMask = p.Grabbing ? -1 : ~4L;
                LunchItems.Tick(this, p, d, dt);
                ChanTick(p, d);
                long b = M.InputButtons(pid);
                long pressed = b & ~d.Pb;
                long released = d.Pb & ~b;
                d.Pb = b;
                if (p.Knocked > 0.0 || p.Grabbing || now < d.FloatT || now < d.TimeoutT)
                {
                    d.WindT = 0.0;
                    SetSkip(d, (d.HasSkip ? d.Skip : 0) | (b & (64 | 8 | 128)));
                    continue;
                }
                if (d.WindT > 0.0 && now >= d.WindT)
                    Release(p);
                var tq = Taunter(pid);
                if (tq != null)
                {
                    SetSkip(d, (d.HasSkip ? d.Skip : 0) | (b & (64 | 8 | 128)));
                    Vector3 tto = tq.Position - p.Position;
                    tto.Y = 0f;
                    if (d.WindT <= 0.0 && now >= d.Atk && tto.LengthGd() <= AttackRange(pid) + 0.6)
                        Attack(p, tq);
                    continue;
                }
                if ((b & 4) != 0 && now >= d.Atk && d.WindT <= 0.0)
                    Attack(p);
                if (pressed == 0 && released == 0)
                    continue;
                bool learn = (b & 256) != 0;
                foreach (var (bit, slot) in KeySlots)
                {
                    if ((pressed & bit) != 0 && learn)
                    {
                        RankUp(pid, slot);
                        SetSkip(d, (d.HasSkip ? d.Skip : 0) | bit);
                    }
                    else if ((released & bit) != 0)
                    {
                        if (((d.HasSkip ? d.Skip : 0) & bit) != 0)
                            SetSkip(d, d.Skip & ~bit);
                        else
                            Cast(p, slot);
                    }
                }
            }
        }

        static void SetSkip(LunchKid d, long v)
        {
            d.HasSkip = true;
            d.Skip = v;
        }

        // ------------------------------------------------------------------ aiming

        /// <summary>The aim of a kid: its unit vector (camera ray).</summary>
        public Vector3 AimOf(ILunchBody p)
        {
            Vector3 a = M.InputAim(p.PeerId) ?? p.Facing;
            return a.LengthGd() > 0.1 ? a.Normalized() : new Vector3(p.Facing.X, 0, p.Facing.Z).Normalized();
        }

        public Vector3 FlatAim(ILunchBody p)
        {
            var a = AimOf(p);
            var f = new Vector3(a.X, 0, a.Z);
            return f.LengthGd() > 0.05 ? f.Normalized() : new Vector3(p.Facing.X, 0, p.Facing.Z).Normalized();
        }

        public Vector3 GroundSpot(ILunchBody p, double r)
        {
            Vector3 pos = p.Position;
            var a = AimOf(p);
            Vector3 o = M.InputOrigin(p.PeerId) ?? pos + GdVec.Up * 0.6f;
            if (!o.IsFinite() || o.DistanceTo(pos) > 12.0)
                o = pos + GdVec.Up * 0.6f;
            var spot = pos + FlatAim(p) * (float)r;
            if (a.Y < -0.03)
            {
                double tt = (0.0 - o.Y) / a.Y;
                spot = o + a * (float)tt;
            }
            var off = new Vector3(spot.X - pos.X, 0, spot.Z - pos.Z);
            if (off.LengthGd() > r)
                off = off.Normalized() * (float)r;
            return new Vector3(pos.X + off.X, 0.0f, pos.Z + off.Z);
        }

        /// <summary>The kid of `team` nearest the crosshair: within r of p and inside `deg` of the aim.</summary>
        public ILunchBody? KidAtAim(ILunchBody p, int team, double r, double deg, bool includeSelf = false)
        {
            Vector3 pos = p.Position;
            var fa = FlatAim(p);
            ILunchBody? best = null;
            double ba = deg;
            foreach (var q in M.Players())
            {
                if (M.TeamOf(q.PeerId, -1) != team || M.Napping(q.PeerId))
                    continue;
                if (q == p && !includeSelf)
                    continue;
                if (team != M.TeamOf(p.PeerId, -1) && (!M.CanSee(M.TeamOf(p.PeerId, 0), q) || M.InTent(q)))
                    continue;
                Vector3 to = q.Position - pos;
                to.Y = 0f;
                if (to.LengthGd() > r + 0.4)
                    continue;
                double ang = to.LengthGd() < 0.8 ? 0.0 : GdMath.RadToDeg(fa.AngleTo(to.Normalized()));
                if (ang < ba)
                {
                    ba = ang;
                    best = q;
                }
            }
            return best;
        }

        // ------------------------------------------------------------------ abilities

        /// <summary>"" = cast, else why not.</summary>
        public string Cast(ILunchBody p, int slot, Vector3? spotIn = null, ILunchBody? target = null)
        {
            int pid = p.PeerId;
            var d = Kid(pid);
            if (d.Hero < 0)
                return "no hero";
            int rank = d.Ranks[slot];
            if (rank <= 0)
                return "not learned";
            if (M.Clock < d.Ready[slot])
            {
                if (slot == 0 && HeroOf(pid).Id == "wes")
                {
                    M.PetHeel(pid);
                    return "";
                }
                return "cooldown";
            }
            var h = HeroOf(pid);
            var ab = AbOf(h, slot);
            if (d.En < ab.En)
                return "energy";
            if (p.Knocked > 0.0 || p.Grabbing || M.CarryingLunch(p) || TimedOut(pid))
                return "busy";
            if (Taunter(pid) != null)
                return "taunted";
            int r = rank - 1;
            double pw = ab.Pow[r];
            int t = M.TeamOf(pid, 0);
            Vector3 pos = p.Position;
            var fa = FlatAim(p);
            Vector3 spot;
            if (spotIn == null)
                spot = GroundSpot(p, ab.R);
            else
            {
                var off = new Vector3(spotIn.Value.X - pos.X, 0, spotIn.Value.Z - pos.Z);
                if (off.LengthGd() > ab.R)
                    off = off.Normalized() * (float)ab.R;
                spot = new Vector3(pos.X + off.X, 0, pos.Z + off.Z);
            }
            if (target == null && ab.Aim == "enemy")
            {
                target = KidAtAim(p, 1 - t, ab.R, 25.0);
                if (target == null)
                    return "no target";
            }
            if (target == null && ab.Aim == "ally")
            {
                target = KidAtAim(p, t, ab.R, 35.0);
                if (target == null)
                    target = p;
            }
            double am = AbilityMul(pid);
            M.HitFlags = HF_ABIL | (slot == 3 ? HF_BIG : 0);
            string ok = CastOne(p, pid, t, h.Id, SLOTS[slot], r, pw, am, pos, fa, spot, target);
            M.HitFlags = 0;
            if (ok != "")
                return ok;
            d.En -= ab.En;
            d.Ready[slot] = M.Clock + ab.Cd[r] * CdMul(pid);
            d.SneakT = !(h.Id == "pip" && slot == 1) ? 0.0 : d.SneakT;
            Stats.Casts += 1;
            M.OnCast(pid, slot);
            return "";
        }

        /// <summary>An ability projectile landed: damage a kid or a toy.</summary>
        void AbilityHit(int pid, int t, ILunchBody? tgt, double dmg, Vector3 from)
        {
            if (tgt == null || !tgt.Valid)
                return;
            if (tgt.IsPlayer)
                M.HitKid(tgt, dmg, t, pid);
            else if (M.HasToy(tgt.Eid))
                M.HitToy(tgt.Eid, dmg, t, pid, from, false);
        }

        /// <summary>Channels (WALKIE-TALKIE, recall): cancelled by moving or a kid's hit.</summary>
        void ChanTick(ILunchBody p, LunchKid d)
        {
            var c = d.Chan;
            if (c == null)
                return;
            double hv = new Vector2(p.Velocity.X, p.Velocity.Z).LengthGd();
            bool hitSince = false;
            foreach (var kv in d.Hitby)
                if (kv.Value > c.Start)
                    hitSince = true;
            if (hv > 1.6 || hitSince || p.Knocked > 0.0)
            {
                d.Chan = null;
                return;
            }
            if (c.Kind == "recall")
            {
                long k = (long)(M.Clock - c.Start);
                if (k > (c.Tk ?? 0) && M.Clock < c.At)
                {
                    c.Tk = k;
                    M.Sfx("lw_recall_tick", p.Position + GdVec.Up, 0.7, 1.0 + 0.12 * k, M.TeamOf(p.PeerId, 0), p.PeerId);
                }
            }
            if (M.Clock >= c.At)
            {
                d.Chan = null;
                M.ChannelDone(p, c);
            }
        }

        public void Channel(int pid, string kind, double secs, Vector3? to = null)
        {
            var d = Kid(pid);
            d.Chan = new LunchChan { Kind = kind, Start = M.Clock, At = M.Clock + secs, Secs = secs, To = to };
        }
    }
}
