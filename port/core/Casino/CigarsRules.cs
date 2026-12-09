using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Casino
{
    /// <summary>cigars.gd:28 one lit cigar: {"left": seconds, "seq": puffs, "auto": seconds to the next idle puff, "cd"}.</summary>
    public sealed class CigarLit
    {
        public double Left;
        public int Seq;
        public double Auto;
        public double Cd;
    }

    /// <summary>The humidor's server state (cigars.gd:28-31): the lit cigars in the order they were lit, the last
    /// synced table (pid -&gt; [ceil(left), seq]) and the slow refresh timer.</summary>
    public sealed class CigarsHumidor
    {
        public GdDict<int, CigarLit> Lit = new GdDict<int, CigarLit>();
        public GdDict<int, (long Left, long Seq)> Sent = new GdDict<int, (long Left, long Seq)>();
        public double SyncT;
    }

    /// <summary>
    /// scripts/lobby/casino/cigars.gd: the humidor, the rules only (card L1-39 cigars): buying (chips or Smuckbucks,
    /// one at a time), burning, puffs (on {use} or idle, with their random timers) and what is synced.
    /// Left out: the stand and lid geometry (stand_c, desk_n, desk_d, on_lid, spot), the "free hands here" check
    /// (_free_hands_here, L.at_exit, L.on_door: positions and seats; the caller passes the result), the smoke and
    /// cigar visuals, the LED, networking. The wallet's coin deduction and the bar tab are the caller's (casino).
    /// </summary>
    public static class CigarsRules
    {
        /// <summary>cigars.gd:15 chips.</summary>
        public const int Price = 20;
        /// <summary>cigars.gd:16 or Smuckbucks.</summary>
        public const int PriceBucks = 2;
        /// <summary>cigars.gd:17 seconds a cigar lasts.</summary>
        public const double Burn = 210.0;
        /// <summary>cigars.gd:18 a puff at most this often.</summary>
        public const double PuffGap = 2.0;
        /// <summary>cigars.gd:19 an idle puff every AutoX..AutoY seconds (Godot Vector2: float32).</summary>
        public const float AutoX = 8.0f;
        /// <summary>cigars.gd:19</summary>
        public const float AutoY = 14.0f;

        /// <summary>cigars.gd:125-146 buy: "" = lit; else why not: "one" (one at a time), "bucks" (no wallet or under
        /// PRICE_BUCKS coins), "chips" (casino.spend refused). <paramref name="hasWallet"/>/<paramref name="coins"/> =
        /// the player's wallet; <paramref name="canSpend"/> = what casino.spend(pid, PRICE) would answer. A new cigar
        /// draws its first idle-puff timer randf_range(2.0, 4.0).</summary>
        public static string Buy(CigarsHumidor h, GodotRng rng, int pid, bool bucks, bool hasWallet, long coins, bool canSpend)
        {
            if (h.Lit.Has(pid))
                return "one";
            if (bucks)
            {
                if (!hasWallet || coins < PriceBucks)
                    return "bucks";   // (the wallet's coins -= PriceBucks and casino._touch are the caller's)
            }
            else if (!canSpend)
            {
                return "chips";
            }
            h.Lit[pid] = new CigarLit { Left = Burn, Seq = 0, Auto = rng.RandfRange(2.0f, 4.0f), Cd = 0.0 };
            SyncNow(h);
            return "";
        }

        /// <summary>cigars.gd:115-121 + 155-158 the "out" button / put_out.</summary>
        public static void PutOut(CigarsHumidor h, int pid)
        {
            h.Lit.Remove(pid);
            SyncNow(h);
        }

        /// <summary>cigars.gd:161-169 puff: a puff (seq + 1), the cooldown, a new idle timer randf_range(AUTO.x, AUTO.y).</summary>
        public static void Puff(CigarsHumidor h, GodotRng rng, int pid)
        {
            if (!h.Lit.TryGetValue(pid, out var c))
                return;
            c.Seq += 1;
            c.Cd = PuffGap;
            c.Auto = rng.RandfRange(AutoX, AutoY);
            SyncNow(h);
        }

        /// <summary>cigars.gd:172-195 tick: every cigar burns; a gone player's cigar goes out; a burnt-out one goes out;
        /// a {use} press (<paramref name="wantsPuff"/>: pressed &amp; 8 with free hands, away from games, exit and door)
        /// off cooldown puffs, else an idle timer at 0 puffs. Then the 5 s refresh of the synced table.</summary>
        public static void Tick(CigarsHumidor h, GodotRng rng, double dt, Func<int, bool> present, Func<int, bool> wantsPuff)
        {
            foreach (int pid in h.Lit.Keys())
            {
                if (!present(pid))
                {
                    h.Lit.Remove(pid);
                    SyncNow(h);
                    continue;
                }
                var c = h.Lit[pid];
                c.Left -= dt;
                c.Cd = Math.Max(0.0, c.Cd - dt);
                c.Auto -= dt;
                if (c.Left <= 0.0)
                {
                    PutOut(h, pid);
                    continue;
                }
                if (wantsPuff(pid) && c.Cd <= 0.0)
                    Puff(h, rng, pid);
                else if (c.Auto <= 0.0)
                    Puff(h, rng, pid);
            }
            h.SyncT -= dt;
            if (h.SyncT <= 0.0)
            {
                h.SyncT = 5.0;
                SyncNow(h);
            }
        }

        /// <summary>cigars.gd:198-203 _sync_now: pid -&gt; [ceil(left), seq] for every lit cigar; replaces Sent only when
        /// it differs (Godot Dictionary ==: same keys and values, in any order).</summary>
        public static void SyncNow(CigarsHumidor h)
        {
            var all = new GdDict<int, (long Left, long Seq)>();
            foreach (var kv in h.Lit)
                all[kv.Key] = ((long)Math.Ceiling(kv.Value.Left), kv.Value.Seq);
            if (!SameTable(all, h.Sent))
                h.Sent = all;
        }

        /// <summary>Godot's Dictionary == (cigars.gd:202): same keys and values, in any order.</summary>
        static bool SameTable(GdDict<int, (long Left, long Seq)> a, GdDict<int, (long Left, long Seq)> b)
        {
            if (a.Count != b.Count)
                return false;
            foreach (var kv in a)
                if (!b.TryGetValue(kv.Key, out var v) || v != kv.Value)
                    return false;
            return true;
        }

        /// <summary>cigars.gd:468-471 button_enabled: "out" only with a cigar lit, everything else always.</summary>
        public static bool ButtonEnabled(CigarsHumidor h, int pid, string bid)
        {
            if (bid == "out")
                return h.Lit.Has(pid);
            return true;
        }
    }
}
