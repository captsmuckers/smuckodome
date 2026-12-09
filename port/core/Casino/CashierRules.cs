using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Casino
{
    /// <summary>cashier.gd:45 one picker row: [kind ("buy" / "out"), Smuckbucks].</summary>
    public sealed record CashierOption(string Kind, long Coins);

    /// <summary>
    /// scripts/lobby/casino/cashier.gd: the cashier's pure rules (tunables, picker rows, rates, daily limits,
    /// the cash-out floor). The exchange itself (cashier.gd:233 exchange, _check) needs the wallet store and
    /// the casino: phase 5.
    /// </summary>
    public static class CashierRules
    {
        /// <summary>cashier.gd:15 buying: chips per Smuckbuck.</summary>
        public const long Rate = 10;
        /// <summary>cashier.gd:16 buying: Smuckbucks per player per server day.</summary>
        public const long DailyCap = 500;
        /// <summary>cashier.gd:17 buying: Smuckbucks per purchase.</summary>
        public static readonly long[] Amounts = { 10, 25, 50, 100 };
        /// <summary>cashier.gd:18 cashing out: chips per Smuckbuck.</summary>
        public const long CashoutRate = 20;
        /// <summary>cashier.gd:19 cashing out: Smuckbucks per player per server day.</summary>
        public const long CashoutDailyCap = 100;
        /// <summary>cashier.gd:20 cashing out: only chips above this (the free daily top-up) can go.</summary>
        public const long CashoutFloor = 1000;
        /// <summary>cashier.gd:21 cashing out: Smuckbucks per exchange.</summary>
        public static readonly long[] CashoutAmounts = { 5, 10, 25, 50 };
        /// <summary>cashier.gd:22 seconds between two exchanges, at least.</summary>
        public const double BuyGap = 0.3;

        /// <summary>cashier.gd:45-50 options(): the buy rows (AMOUNTS) then the cash-out rows (CASHOUT_AMOUNTS).</summary>
        public static List<CashierOption> Options()
        {
            var rows = new List<CashierOption>();
            foreach (var a in Amounts)
                rows.Add(new CashierOption("buy", a));
            foreach (var a in CashoutAmounts)
                rows.Add(new CashierOption("out", a));
            return rows;
        }

        /// <summary>cashier.gd:88-89 bid_of(o): "%s%d" % [kind, coins] ("buy10", "out5").</summary>
        public static string BidOf(CashierOption o) => GdFormat.F("%s%d", o.Kind, o.Coins);

        /// <summary>cashier.gd:92-93 chips_for(kind, coins): RATE for "buy", CASHOUT_RATE for anything else.</summary>
        public static long ChipsFor(string kind, long coins) => coins * (kind == "buy" ? Rate : CashoutRate);

        /// <summary>cashier.gd:101-104 left_today(w, day): Smuckbucks this wallet can still spend on chips today.</summary>
        public static long LeftToday(GdDict<string, object?> w, string day)
        {
            long spent = GdVar.Str(w.Get("chips_bought_day", "")) == day ? GdVar.Int(w.Get("chips_bought", 0L)) : 0;
            return Math.Max(0, DailyCap - spent);
        }

        /// <summary>cashier.gd:107-110 cashout_left_today(w, day): Smuckbucks this wallet can still cash out today.</summary>
        public static long CashoutLeftToday(GdDict<string, object?> w, string day)
        {
            long done = GdVar.Str(w.Get("chips_cashed_day", "")) == day ? GdVar.Int(w.Get("chips_cashed", 0L)) : 0;
            return Math.Max(0, CashoutDailyCap - done);
        }

        /// <summary>cashier.gd:113-114 cashable(chips): chips above the floor.</summary>
        public static long Cashable(long chips) => Math.Max(0, chips - CashoutFloor);
    }
}
