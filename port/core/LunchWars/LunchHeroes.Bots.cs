using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.LunchWars
{
    /// <summary>What the bot brain passes bot_cast / bot_items (lunch_wars.gd's br Dictionary): the keys they read.</summary>
    public sealed class LunchBotBrain
    {
        public bool Sieging;
        public string Do = "";
        public bool Healing;
    }

    /// <summary>lunch_heroes.gd 1051-1239 (P4-LW-08): the bots' abilities and item actives, summary().</summary>
    public sealed partial class LunchHeroes
    {
        /// <summary>A bot's abilities this think: cast what fits the situation. foe: the enemy it's fighting (or null).</summary>
        public void BotCast(ILunchBody p, ILunchBody? foe, LunchBotBrain br)
        {
            int pid = p.PeerId;
            var d = Kid(pid);
            if (d.Hero < 0 || p.Knocked > 0.0 || p.Grabbing)
                return;
            int t = M.TeamOf(pid, 0);
            var h = HeroOf(pid);
            Vector3 pos = p.Position;
            var foes = M.EnemiesIn(t, pos, GdVec.Forward, 7.0, 180.0);
            int kids = 0;
            foreach (var e in foes)
                if (e.IsPlayer)
                    kids += 1;
            double myHp = M.KidHp.Get(pid, 1.0) / Math.Max(1.0, MaxHp(pid));
            ILunchBody? hurtMate = null;
            double worst = 0.6;
            foreach (var q in M.Players())
            {
                if (M.TeamOf(q.PeerId, -1) == t && q.Position.DistanceTo(pos) < 8.0 && q.Knocked <= 0.0)
                {
                    double f = M.KidHp.Get(q.PeerId, 1.0) / Math.Max(1.0, MaxHp(q.PeerId));
                    if (f < worst)
                    {
                        worst = f;
                        hurtMate = q;
                    }
                }
            }
            bool foeOk = foe != null && foe.Valid;
            Vector3 fpos = foeOk ? foe!.Position : pos;
            var to = new Vector3(fpos.X - pos.X, 0, fpos.Z - pos.Z);
            double fdist = to.LengthGd();
            var face = fdist > 0.1 ? to.Normalized() : FlatAim(p);
            bool foeKid = foeOk && foe!.IsPlayer;
            var order = new List<int> { 3, 0, 1, 2 };
            Rng.Shuffle(order);
            foreach (int slot in order)
            {
                if (!ReadyFor(pid, slot))
                    continue;
                var ab = AbOf(h, slot);
                bool want = false;
                Vector3? spot = null;
                ILunchBody? tg = null;
                switch (h.Id + "." + SLOTS[slot])
                {
                    case "kev.q": case "finn.q": case "sadie.q":
                        want = foe != null && fdist < ab.R - 0.5 && (foeKid || foes.Count >= 3);
                        break;
                    case "kev.e":
                    {
                        int close = 0;
                        foreach (var e in M.EnemiesIn(t, pos, face, TAUNT_R - 0.4, 180.0))
                            close += e.IsPlayer ? 1 : 0;
                        want = close >= 2 || (close >= 1 && (myHp > 0.4 || foes.Count >= 3));
                        break;
                    }
                    case "kev.r":
                        want = M.EnemiesIn(t, pos, face, 2.8, 180.0).Count >= (kids >= 1 ? 1 : 3);
                        break;
                    case "kev.f": case "finn.f": case "bo.f":
                        want = kids >= 2 || (foeKid && fdist < ab.R && M.KidHp.Get(foe!.PeerId, 999.0) < 160.0);
                        spot = fpos;
                        break;
                    case "bri.q":
                        want = (hurtMate != null && hurtMate.Position.DistanceTo(pos) < 4.5) || myHp < 0.55;
                        break;
                    case "bri.e": case "bo.e":
                        tg = hurtMate ?? (myHp < 0.5 && kids >= 1 ? p : null);
                        if (tg == null && h.Id == "bo" && foeKid && fdist < 4.0)
                            tg = p;
                        want = tg != null;
                        break;
                    case "bri.r":
                        want = hurtMate != null || (foeKid && fdist < 8.0);
                        spot = hurtMate != null ? hurtMate.Position : fpos;
                        break;
                    case "bri.f":
                        want = hurtMate != null && worst < 0.35 && kids >= 1;
                        break;
                    case "sadie.e":
                        want = foeKid && fdist < 9.0 && fdist > 4.0;
                        break;
                    case "sadie.r": case "bo.r": case "finn.e":
                        want = foe != null && fdist < ab.R && (foeKid || foes.Count >= 3);
                        spot = fpos;
                        break;
                    case "sadie.f": case "bo.q":
                        want = foeKid && fdist < ab.R - 1.0;
                        break;
                    case "pip.q":
                        want = foe != null && fdist < 2.5;
                        break;
                    case "pip.e":
                        want = foeKid && fdist > 4.0 && fdist < 10.0;
                        break;
                    case "pip.r": case "pip.f":
                        want = foeKid && fdist < ab.R - 0.5;
                        tg = foe;
                        break;
                    case "finn.r":
                        want = foes.Count >= 2 || (foeKid && fdist < 5.0);
                        break;
                    case "bea.q":
                        want = foe != null && fdist < 5.0 && fdist > 2.0;
                        break;
                    case "bea.e":
                        want = (foe != null && fdist < 9.0) || br.Sieging;
                        spot = pos + face * 3.0f;
                        break;
                    case "bea.r":
                        want = M.ToysNear(t, pos, 8.0) >= 3 && foes.Count >= 2;
                        break;
                    case "bea.f":
                        want = kids >= 1 || br.Sieging || foes.Count >= 5;
                        break;
                    case "wes.q":
                        want = foe != null && fdist < 11.0;
                        tg = foe;
                        break;
                    case "wes.e":
                    {
                        var card = M.PetCard(pid);
                        want = card[0] == 255 || (card[0] < 60 || foes.Count >= 2);
                        break;
                    }
                    case "wes.r":
                        want = M.WrecksNear(pos, 8.0) >= 2 || kids >= 1;
                        break;
                    case "wes.f":
                        want = kids >= 2 || (foeKid && fdist < 10.0 && M.KidHp.Get(foe!.PeerId, 999.0) < 200.0);
                        tg = foeKid ? foe : null;
                        break;
                }
                if (!want)
                    continue;
                var aim = face;
                if (spot != null)
                {
                    var s2 = new Vector3(spot.Value.X - pos.X, 0, spot.Value.Z - pos.Z);
                    if (s2.LengthGd() > 0.2)
                        aim = s2.Normalized();
                }
                p.Facing = aim;
                M.SetInputAim(pid, aim);
                if (Cast(p, slot, spot, tg) == "")
                    return;
            }
        }

        /// <summary>Bots use their item actives (one a check).</summary>
        public void BotItems(ILunchBody p, ILunchBody? foe, LunchBotBrain br)
        {
            int pid = p.PeerId;
            var d = Kid(pid);
            if (d.Hero < 0 || p.Knocked > 0.0 || p.Grabbing)
                return;
            int t = M.TeamOf(pid, 0);
            Vector3 pos = p.Position;
            double myHp = M.KidHp.Get(pid, 1.0) / Math.Max(1.0, MaxHp(pid));
            bool foeKid = foe != null && foe.Valid && foe.IsPlayer;
            double fdist = foeKid ? new Vector2(foe!.Position.X - pos.X, foe.Position.Z - pos.Z).LengthGd() : 99.0;
            bool fighting = foeKid && fdist < 9.0;
            for (int i = 0; i < LunchItems.Slots; i++)
            {
                var sl = d.Items[i];
                if (sl == null || LunchItems.Items[sl.K].Active == null || M.Clock < sl.Cd)
                    continue;
                bool want = false;
                Vector3? aim = null;
                switch (sl.K)
                {
                    case "bandaids":
                        want = myHp < 0.55 && !fighting && d.Hots.Count == 0;
                        break;
                    case "timeout":
                        want = foeKid && fdist < 7.0 && myHp < 0.25;
                        break;
                    case "pads":
                        want = fighting && myHp < 0.5;
                        break;
                    case "squirt":
                        want = foeKid && fdist < 5.5;
                        aim = want ? foe!.Position : aim;
                        break;
                    case "skates":
                        if (foeKid && fdist > 3.0 && fdist < 9.0 && myHp > 0.5 && br.Do == "fight")
                        {
                            want = true;
                            aim = foe!.Position;
                        }
                        else if (br.Healing && foeKid && fdist < 6.0)
                        {
                            want = true;
                            aim = pos + (pos - foe!.Position);
                        }
                        break;
                    case "firstaid":
                    {
                        ILunchBody? q = null;
                        double worst = 0.5;
                        foreach (var k2 in M.Players())
                        {
                            if (M.TeamOf(k2.PeerId, -1) == t && k2 != p && k2.Knocked <= 0.0 && k2.Position.DistanceTo(pos) < 7.5)
                            {
                                double f = M.KidHp.Get(k2.PeerId, 1.0) / Math.Max(1.0, MaxHp(k2.PeerId));
                                if (f < worst)
                                {
                                    worst = f;
                                    q = k2;
                                }
                            }
                        }
                        if (q != null)
                        {
                            want = true;
                            aim = q.Position;
                        }
                        else if (myHp < 0.45 && fighting)
                        {
                            want = true;
                            aim = pos - new Vector3(0, 0, 50);
                        }
                        break;
                    }
                }
                if (!want)
                    continue;
                if (aim != null)
                {
                    var a2 = new Vector3(aim.Value.X - pos.X, 0, aim.Value.Z - pos.Z);
                    if (a2.LengthGd() > 0.2)
                    {
                        p.Facing = a2.Normalized();
                        M.SetInputAim(pid, a2.Normalized());
                    }
                }
                if (LunchItems.Use(this, p, i) == "")
                    return;
            }
        }

        /// <summary>_ready(pid, slot): learned, off cooldown, energy for it.</summary>
        public bool ReadyFor(int pid, int slot)
        {
            var d = Kid(pid);
            return d.Ranks[slot] > 0 && M.Clock >= d.Ready[slot] && d.En >= AbOf(HeroOf(pid), slot).En;
        }

        /// <summary>The lab summary: casts, learned, attacks, every kid's level (sorted).</summary>
        public (long Casts, long Learned, long Attacks, List<long> Levels) Summary()
        {
            var lvs = new List<long>();
            foreach (var kv in K)
                lvs.Add(kv.Value.Lv);
            GdSort.Natural(lvs);
            return (Stats.Casts, Stats.Learned, Stats.Attacks, lvs);
        }
    }
}
