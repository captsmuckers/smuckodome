using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.LunchWars
{
    /// <summary>lunch_wars.gd 6188-6592 (P4-LW-21): WOOF WES's pets. BISCUIT (back after a nap, BIG BISCUIT for the ult),
    /// summons (raised wrecks, ALLEY CATS, the neighbourhood dogs; 6 units at most), their AI (orders, whoever hit WES,
    /// what WES hit, toys near him, follow), the abilities lunch_heroes.gd calls (FETCH! / HEEL / GOOD BOY! / GOOD AS NEW /
    /// THE WHOLE STREET'S DOGS), the HUD card and wrecks.</summary>
    public sealed partial class LunchRules
    {
        public static readonly LunchUnit PET_BISCUIT = new LunchUnit { Name = "BISCUIT", Hp = 220, Dmg = 14, Atk = "bonk", Arm = "soft", Spd = 6.2, Rng = 1.3, Cd = 0.8, Mass = 14,
            Size = new Vector3(0.5f, 0.45f, 0.85f), Sup = 0, Gold = 25, Xp = 40, Kind = "biscuit" };
        public static readonly LunchUnit PET_BIG = new LunchUnit { Name = "BIG BISCUIT", Hp = 440, Dmg = 22, Atk = "bonk", Arm = "soft", Spd = 6.2, Rng = 1.8, Cd = 0.8, Mass = 40,
            Size = new Vector3(1.0f, 0.9f, 1.7f), Sup = 0, Gold = 25, Xp = 40, Kind = "big" };
        public static readonly LunchUnit PET_DOG = new LunchUnit { Name = "Neighbour Dog", Hp = 220, Dmg = 22, Atk = "bonk", Arm = "soft", Spd = 6.0, Rng = 1.3, Cd = 0.8, Mass = 14,
            Size = new Vector3(0.45f, 0.42f, 0.8f), Sup = 0, Gold = 20, Xp = 20, Kind = "dog" };
        public static readonly LunchUnit PET_CAT = new LunchUnit { Name = "Alley Cat", Hp = 80, Dmg = 10, Atk = "bonk", Arm = "soft", Spd = 6.0, Rng = 1.1, Cd = 0.8, Mass = 6,
            Size = new Vector3(0.32f, 0.3f, 0.6f), Sup = 0, Gold = 10, Xp = 10, Kind = "cat" };
        public const int PET_MAX = 6;

        LunchPets PetsOf(int pid)
        {
            if (!Pets.TryGetValue(pid, out var pt))
            {
                pt = new LunchPets();
                Pets[pid] = pt;
            }
            return pt;
        }

        /// <summary>Every WES gets BISCUIT back at his side when his nap clock runs out; BIG BISCUIT shrinks back.</summary>
        public void PetsTick()
        {
            for (int i = Wrecks.Count - 1; i >= 0; i--)
                if (Clock - Wrecks[i].T > 8.0)
                    Wrecks.RemoveAt(i);
            foreach (int pid in Pets.Keys())
            {
                if (!IsWes(pid) || E.PlayerByPeer(pid) == null)
                {
                    var ids = new List<int>(Pets[pid].Units) { Pets[pid].Bis };
                    foreach (int id in ids)
                        if (Toys.Has(id))
                            KillToy(id, -1, 0, false);
                    Pets.Remove(pid);
                }
            }
            foreach (var p in E.Players())
            {
                int pid = p.PeerId;
                if (!IsWes(pid))
                    continue;
                var pt = PetsOf(pid);
                if (pt.Bis != 0 && !Toys.Has(pt.Bis))
                    pt.Bis = 0;
                if (pt.BigUntil > 0.0 && Clock >= pt.BigUntil)
                {
                    pt.BigUntil = 0.0;
                    if (Toys.Has(pt.Bis))
                        SwapBiscuit(pid, false);
                }
                if (pt.Bis == 0 && Clock >= pt.BisAt && !Napping(pid))
                    SpawnBiscuit(pid, false);
            }
        }

        (double Hp, double Bite) BiscuitStats(int pid, bool big)
        {
            int lv = Heroes!.Kid(pid).Lv;
            double hp = 220.0 + 18.0 * (lv - 1) + 0.3 * Heroes.ItemStat(pid, "hp");
            double bite = 14.0 + 1.5 * (lv - 1) + 0.3 * Heroes.ItemStat(pid, "dmg");
            if (big)
            {
                hp *= 2.0;
                bite *= 1.6;
            }
            return (hp, bite);
        }

        void SpawnBiscuit(int pid, bool big, double hpFrac = 1.0)
        {
            var p = E.PlayerByPeer(pid);
            if (p == null)
                return;
            int t = Teams.Get(pid, 0);
            var st = BiscuitStats(pid, big);
            double rx = Rng.RandfRange(-1, 1);
            double rz = Rng.RandfRange(-1, 1);
            Vector3 at = p.Position + new Vector3((float)rx, 0, (float)rz);
            int id = SpawnToy(t, 4, big ? PET_BIG : PET_BISCUIT, at, pid, -1, new LunchToyExtra { Hp = st.Hp, Dmg = st.Bite, Force = true });
            if (Toys.TryGetValue(id, out var d))
            {
                d.Pet = true;
                d.Hp = st.Hp * hpFrac;
                PetsOf(pid).Bis = id;
                E.Fx("poof", at, 0.8);
            }
        }

        /// <summary>The ultimate: BISCUIT grows (same HP share), or shrinks back.</summary>
        void SwapBiscuit(int pid, bool big)
        {
            var pt = PetsOf(pid);
            double frac = 1.0;
            Vector3? at = null;
            if (Toys.TryGetValue(pt.Bis, out var d))
            {
                frac = GdMath.Clamp(d.Hp / Math.Max(1.0, d.Max), 0.1, 1.0);
                at = d.B.Position;
                Toys.Remove(pt.Bis);
                Supply[d.T] = Math.Max(0, Supply[d.T] - 1);
                E.Despawn(d.B.Eid);
            }
            pt.Bis = 0;
            SpawnBiscuit(pid, big, frac);
            if (at != null && Toys.TryGetValue(pt.Bis, out var nd))
                nd.B.Position = at.Value + GdVec.Up * (big ? 0.4f : 0.0f);
        }

        /// <summary>A pet broke: BISCUIT naps (20 s, -1 s every 2 WES levels), summons just go.</summary>
        partial void PetGone(LunchToy d)
        {
            int pid = d.Owner;
            if (!Pets.TryGetValue(pid, out var pt))
                return;
            int eid = d.B.Valid ? d.B.Eid : -1;
            pt.Units.Remove(eid);
            if (pt.Bis == eid && eid != -1)
            {
                pt.Bis = 0;
                pt.BigUntil = 0.0;
                pt.BisAt = Clock + Math.Max(8.0, 20.0 - Math.Floor(Heroes!.Kid(pid).Lv / 2.0));
            }
        }

        /// <summary>A summon: past the cap of 6 units the oldest summon goes (never BISCUIT).</summary>
        int Summon(int pid, int look, LunchUnit u, Vector3 at, double secs, double? hp = null, double? dmg = null)
        {
            var pt = PetsOf(pid);
            var units = pt.Units;
            for (int i = units.Count - 1; i >= 0; i--)
                if (!Toys.Has(units[i]))
                    units.RemoveAt(i);
            while (units.Count >= PET_MAX - 1)
            {
                int old = units[0];
                units.RemoveAt(0);
                if (Toys.Has(old))
                    KillToy(old, -1, 0, false);
            }
            var x = new LunchToyExtra { Hp = hp, Dmg = dmg, Until = Clock + secs, Force = true };
            int id = SpawnToy(Teams.Get(pid, 0), look, u, at, pid, -1, x);
            if (Toys.TryGetValue(id, out var d))
            {
                d.Pet = true;
                units.Add(id);
            }
            return id;
        }

        List<int> PetIds(int pid)
        {
            var pt = PetsOf(pid);
            var o = new List<int>();
            if (Toys.Has(pt.Bis))
                o.Add(pt.Bis);
            foreach (int id in pt.Units)
                if (Toys.Has(id))
                    o.Add(id);
            return o;
        }

        partial void PetTick(int id, LunchToy d, double dt)
        {
            var e = d.B;
            var wes = E.PlayerByPeer(d.Owner);
            if (wes == null || !wes.Valid)
            {
                KillToy(id, -1, 0, false);
                return;
            }
            int t = d.T;
            var u = d.U;
            Vector3 pos = e.Position;
            Vector3 wpos = wes.Position;
            var pt = PetsOf(d.Owner);
            var o = pt.Order;
            ILunchBody? tgt = null;
            Vector3 goal = pos;
            double spd = u.Spd;
            bool frenzy = Clock < (d.FrenzyT ?? 0.0);
            d.Cd -= dt;
            string okind = o != null && Clock < o.Until ? o.Kind : "";
            if (!Near2(pos, wpos, 18.0) || okind == "heel")
            {
                goal = wpos;
                spd *= 1.5;
            }
            else if (okind == "fetch" && o!.Tgt != null && ValidTarget(d, o.Tgt))
                tgt = o.Tgt;
            else if (okind == "guard")
            {
                tgt = PetNear(t, o!.Spot!.Value, 5.0);
                if (tgt == null)
                    goal = o.Spot.Value;
            }
            else
            {
                var wd = Heroes!.Kid(d.Owner);
                foreach (var kv in wd.Hitby)
                {
                    if (Clock - kv.Value < 3.0)
                    {
                        var q = E.PlayerByPeer(kv.Key);
                        if (q != null && ValidTarget(d, q) && Near2(q.Position, wpos, 12.0))
                            tgt = q;
                    }
                }
                var lt = wd.HasLastTgt ? wd.LastTgt : null;
                if (tgt == null && lt != null && Clock - (wd.HasLastTgt ? wd.LastT : -9.0) < 2.0 && ValidTarget(d, lt))
                    tgt = lt;
                if (tgt == null)
                    tgt = PetNear(t, wpos, 6.0, true);
                if (tgt == null)
                {
                    Vector3 behind = wpos - new Vector3(wes.Facing.X, 0, wes.Facing.Z).Normalized() * 2.5f;
                    goal = !Near2(pos, behind, 1.5) ? behind : pos;
                }
            }
            if (tgt != null && InBox(tgt.Position, 1 - t))
            {
                tgt = null;
                goal = wpos;
            }
            bool stop = false;
            if (tgt != null)
            {
                goal = tgt.Position;
                double reach = u.Rng + (tgt.IsPlayer ? 0.5 : RadiusOf(tgt));
                if (Near2(pos, goal, reach))
                {
                    stop = true;
                    if (d.Cd <= 0.0)
                    {
                        d.Cd = u.Cd / (frenzy ? 1.0 + (d.Frenzy ?? 0.0) : 1.0);
                        if (u.Kind == "big" && tgt.IsPlayer)
                            tgt.Knock(0.5);
                        ToyAttack(id, d, tgt);
                        if (!Toys.Has(id))
                            return;
                    }
                }
            }
            var to = new Vector3(goal.X - pos.X, 0, goal.Z - pos.Z);
            var hv = new Vector3(e.Velocity.X, 0, e.Velocity.Z);
            Vector3 want = stop || to.LengthGd() < 0.4 ? Vector3.Zero : to.Normalized() * (float)spd;
            e.ApplyForce((want - hv) * 8.0f * e.Mass);
            Vector3 fwd = E.EntityForward(e.Eid);
            fwd.Y = 0f;
            if (to.LengthGd() > 0.2 && fwd.LengthGd() > 0.1)
                E.SetYawRate(e.Eid, GdMath.Clamp(fwd.Normalized().SignedAngleTo(to.Normalized(), GdVec.Up) * 5.0, -6.0, 6.0));
            if (!stop && want.LengthGd() > 1.0 && hv.LengthGd() < 0.4)
            {
                d.Stuck += dt;
                if (d.Stuck > 1.0)
                {
                    d.Stuck = 0.0;
                    e.ApplyImpulse((GdVec.Up * 3.5f + new Vector3(-to.Z, 0, to.X).Normalized() * 2.0f) * e.Mass);
                }
            }
            else
                d.Stuck = Math.Max(0.0, d.Stuck - dt);
        }

        /// <summary>The nearest enemy (a toy; kids too unless toysOnly) within r of at that a pet may bite.</summary>
        ILunchBody? PetNear(int t, Vector3 at, double r, bool toysOnly = false)
        {
            ILunchBody? best = null;
            double bd = r;
            foreach (var kv in Toys)
            {
                var o = kv.Value;
                if (o.T == t || !o.B.Valid || (o.U.Fly ?? 0.0) >= 2.0)
                    continue;
                double dd = o.B.Position.DistanceTo(at);
                if (dd < bd)
                {
                    bd = dd;
                    best = o.B;
                }
            }
            if (!toysOnly)
            {
                foreach (var q in E.Players())
                {
                    if (Teams.Get(q.PeerId, -1) == 1 - t && q.Knocked <= 0.0 && CanSee(t, q) && !InTent(q))
                    {
                        double dd = q.Position.DistanceTo(at);
                        if (dd < bd)
                        {
                            bd = dd;
                            best = q;
                        }
                    }
                }
            }
            return best;
        }

        // ------------------------------------------------------------------ WOOF WES's abilities (the heroes call these)

        /// <summary>FETCH!: BISCUIT charges the enemy nearest the crosshair (a knockdown and the bite), then keeps at it 5 s;
        /// nothing there: he guards the spot 8 s.</summary>
        public string PetFetch(int pid, ILunchBody? tgt, Vector3 spot, double pw)
        {
            var pt = PetsOf(pid);
            if (!Toys.TryGetValue(pt.Bis, out var bd))
                return "no biscuit";
            var b = bd.B;
            if (tgt != null)
            {
                pt.Order = new LunchPetOrder { Kind = "fetch", HasTgt = true, Tgt = tgt, Until = Clock + 5.0 };
                Vector3 to = tgt.Position - b.Position;
                to.Y = 0f;
                b.ApplyImpulse((to.Normalized() * (float)GdMath.Clamp(to.LengthGd() * 1.6, 4.0, 14.0) + GdVec.Up * 2.0f) * b.Mass);
                int t = Teams.Get(pid, 0);
                int bis = pt.Bis;
                var tg = tgt;
                Later(GdMath.Clamp(to.LengthGd() / 12.0, 0.15, 0.9), () =>
                {
                    if (tg.Valid && Toys.TryGetValue(bis, out var bb))
                    {
                        Deal(tg, pw, t, pid, bb.B.Position, null);
                        if (tg.IsPlayer)
                            tg.Knock(0.6);
                    }
                });
            }
            else
                pt.Order = new LunchPetOrder { Kind = "guard", Spot = spot, Until = Clock + 8.0 };
            E.Fx("poof", b.Position, 0.5);
            return "";
        }

        /// <summary>HEEL (FETCH! again while it's on cooldown): every pet runs back to WES fast. Free.</summary>
        public void PetHeel(int pid) => PetsOf(pid).Order = new LunchPetOrder { Kind = "heel", Until = Clock + 2.5 };

        /// <summary>GOOD BOY!: a treat for BISCUIT and every summon within 8 m (heal, faster bites 4 s); BISCUIT napping:
        /// the WHISTLE takes 8 s off his nap.</summary>
        public string PetTreat(int pid, double pw, double frenzy)
        {
            var pt = PetsOf(pid);
            if (!Toys.Has(pt.Bis))
            {
                pt.BisAt -= 8.0;
                return "";
            }
            var p = E.PlayerByPeer(pid);
            foreach (int id in PetIds(pid))
            {
                var d = Toys[id];
                if (id == pt.Bis || (p != null && d.B.Position.DistanceTo(p.Position) < 8.0))
                {
                    d.Hp = Math.Min(d.Max, d.Hp + pw);
                    d.Frenzy = frenzy;
                    d.FrenzyT = Clock + 4.0;
                    E.Fx("tape", d.B.Position + GdVec.Up * 0.5f, 0.6);
                }
            }
            return "";
        }

        /// <summary>GOOD AS NEW: broken toys within 8 m in the last 8 s get up on WES's side for 15 s at half HP and damage;
        /// no wreckage: 2 ALLEY CATS.</summary>
        public string PetRaise(int pid, int n, Vector3 pos)
        {
            int got = 0;
            for (int i = Wrecks.Count - 1; i >= 0; i--)
            {
                if (got >= n)
                    break;
                var w = Wrecks[i];
                if (!Near2(w.Pos, pos, 8.0))
                    continue;
                var u = w.U;
                Summon(pid, w.Look, u, w.Pos, 15.0, u.Hp * 0.5, u.Dmg * 0.5);
                E.Fx("tape", w.Pos + GdVec.Up * 0.5f, 0.9);
                Wrecks.RemoveAt(i);
                got += 1;
            }
            if (got == 0)
            {
                for (int k = 0; k < 2; k++)
                {
                    double rx = Rng.RandfRange(-1.5, 1.5);
                    double rz = Rng.RandfRange(-1.5, 1.5);
                    Summon(pid, 5, PET_CAT, pos + new Vector3((float)rx, 0, (float)rz), 15.0);
                }
            }
            return "";
        }

        /// <summary>THE WHOLE STREET'S DOGS: BIG BISCUIT for secs and n neighbourhood dogs, all on the target if there is one.</summary>
        public string PetUlt(int pid, double secs, int n, ILunchBody? tgt)
        {
            var pt = PetsOf(pid);
            var p = E.PlayerByPeer(pid);
            if (p == null)
                return "no kid";
            if (Toys.Has(pt.Bis))
            {
                SwapBiscuit(pid, true);
                pt.BigUntil = Clock + secs;
            }
            for (int k = 0; k < n; k++)
            {
                double a = 2.0 * Math.PI * k / Math.Max(1.0, n);
                Summon(pid, 6, PET_DOG, p.Position + new Vector3((float)Math.Cos(a), 0, (float)Math.Sin(a)) * 2.0f, secs);
            }
            if (tgt != null)
                pt.Order = new LunchPetOrder { Kind = "fetch", HasTgt = true, Tgt = tgt, Until = Clock + secs };
            E.Fx("boom", p.Position, 1.2);
            return "";
        }

        /// <summary>WES's HUD card: [BISCUIT HP %, 255 = none; nap seconds; summons].</summary>
        public IReadOnlyList<long> PetCard(int pid)
        {
            if (Heroes == null || !IsWes(pid))
                return new long[] { 255, 0, 0 };
            var pt = PetsOf(pid);
            long hp = 255;
            if (Toys.TryGetValue(pt.Bis, out var b))
                hp = GdMath.ClampI((long)Math.Ceiling(100.0 * b.Hp / Math.Max(1.0, b.Max)), 0, 100);
            long nap = hp == 255 ? Math.Max(0, (long)Math.Ceiling(pt.BisAt - Clock)) : 0;
            return new long[] { hp, Math.Min(255, nap), Math.Min(255, PetIds(pid).Count - (hp == 255 ? 0 : 1)) };
        }

        public int WrecksNear(Vector3 pos, double r)
        {
            int n = 0;
            foreach (var w in Wrecks)
                if (Near2(w.Pos, pos, r))
                    n += 1;
            return n;
        }
    }
}
