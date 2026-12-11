using System;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.LunchWars
{
    /// <summary>lunch_items.gd 129-245 (P4-LW-07): buy / sell / use (the actives) / tick, which drive the hero module.</summary>
    public static partial class LunchItems
    {
        /// <summary>"" = bought, else why not. h: the hero module; s: the kid's wallet.</summary>
        public static string Buy(LunchHeroes h, int pid, LunchWallet s, string key)
        {
            if (!Items.Has(key))
                return "no such item";
            var d = h.Kid(pid);
            var it = Items[key];
            var pr = Price(d.Items, key);
            long cost = pr.Cost;
            var used = pr.Used;
            if (it.Stack != 0)
            {
                int j = Has(d.Items, key);
                if (j >= 0)
                {
                    if (d.Items[j]!.N + it.Stack > BandaidMax)
                        return "full stack";
                    if (s.Wallet < cost)
                        return "not enough money";
                    h.M.Pay(s, cost);
                    d.Items[j]!.N += it.Stack;
                    return "";
                }
            }
            if (Count(d.Items) - used.Count >= Slots)
                return "slots full";
            if (s.Wallet < cost)
                return "not enough money";
            double hp0 = h.MaxHp(pid);
            h.M.Pay(s, cost);
            foreach (int i in used)
                d.Items[i] = null;
            int slot = -1;
            for (int i = 0; i < Slots; i++)
            {
                if (d.Items[i] == null)
                {
                    slot = i;
                    break;
                }
            }
            d.Items[slot] = new ItemSlot { K = key, N = it.Stack != 0 ? it.Stack : 1, Cd = 0.0 };
            // New max HP: the gain is added to your HP too (like levelling).
            h.M.KidHp[pid] = h.M.KidHp.Get(pid, 0.0) + Math.Max(0.0, h.MaxHp(pid) - hp0);
            return "";
        }

        public static bool Sell(LunchHeroes h, int pid, LunchWallet s, int slot)
        {
            var d = h.Kid(pid);
            if (slot < 0 || slot >= Slots || d.Items[slot] == null)
                return false;
            string key = d.Items[slot]!.K;
            double back = Math.Floor(Total(key) * SellBack);
            if (Items[key].Stack != 0)
                back = Math.Floor(Total(key) * SellBack * d.Items[slot]!.N / (double)Items[key].Stack);
            d.Items[slot] = null;
            s.Wallet += back;
            h.M.KidHp[pid] = Math.Min(h.M.KidHp.Get(pid, 0.0), h.MaxHp(pid));
            return true;
        }

        /// <summary>Use a slot's active. "" = used, else why not. walkieTo: the spot a bot picked.</summary>
        public static string Use(LunchHeroes h, ILunchBody p, int slot, Vector3? walkieTo = null)
        {
            int pid = p.PeerId;
            var d = h.Kid(pid);
            if (slot < 0 || slot >= Slots || d.Items[slot] == null)
                return "empty";
            var sl = d.Items[slot]!;
            var it = Items[sl.K];
            if (it.Active == null)
                return "no active";
            if (h.M.Clock < sl.Cd)
                return "cooldown";
            if (p.Knocked > 0.0 || h.M.CarryingLunch(p) || h.TimedOut(pid))
                return "busy";
            var m = h.M;
            int t = m.TeamOf(pid, 0);
            Vector3 pos = p.Position;
            Vector3 fa = h.FlatAim(p);
            var up = GdVec.Up;
            switch (sl.K)
            {
                case "squirt":
                    foreach (var e in m.EnemiesIn(t, pos, fa, 6.0, 30.0))
                    {
                        if (e.IsPlayer)
                        {
                            m.HitKid(e, 60.0, t, pid);
                            h.Slow(e.PeerId, 0.7, 2.0);
                        }
                        else
                            m.HitToy(e.Eid, 60.0, t, pid, pos, true);
                    }
                    m.Fx("splash", pos + fa * 2.5f + up * 0.6f, 1.5);
                    break;
                case "timeout":
                    d.TimeoutT = m.Clock + 1.5;
                    d.WindT = 0.0;
                    d.Chan = null;
                    p.Velocity = Vector3.Zero;
                    m.ZoneFx(pos + up * 0.2f, 0.9, 1.5, "timeout");
                    m.Fx("tape", pos + up, 1.2);
                    break;
                case "pads":
                    d.BraceT = m.Clock + 3.0;
                    m.Fx("tape", pos + up, 1.2);
                    break;
                case "skates":
                    p.ApplyImpulse((fa * 11.0f + up * 1.5f) * p.Mass);
                    m.Fx("poof", pos, 0.8);
                    break;
                case "walkie":
                {
                    var to = walkieTo ?? m.WalkieTarget(t, p);
                    if (to == null)
                        return "no target";
                    h.Channel(pid, "walkie", 3.0, to);
                    break;
                }
                case "firstaid":
                {
                    var q = h.KidAtAim(p, t, 8.0, 35.0) ?? p;
                    h.HealOver(q.PeerId, 150.0, 5.0);
                    m.Fx("tape", q.Position + up, 1.0);
                    break;
                }
                case "bandaids":
                    h.HealOver(pid, 100.0, 6.0, true);
                    sl.N -= 1;
                    if (sl.N <= 0)
                        d.Items[slot] = null;
                    break;
            }
            if (d.Items[slot] != null)
                sl.Cd = m.Clock + it.Active.Cd;
            return "";
        }

        public static void Tick(LunchHeroes h, ILunchBody p, LunchKid d, double dt)
        {
        }
    }
}
