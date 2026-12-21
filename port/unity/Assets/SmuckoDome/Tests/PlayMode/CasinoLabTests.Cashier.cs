using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;
using UnityEngine.TestTools;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>THE CASHIER (P4-CAS-34): casino_cashier (casino_lab.gd:388-528) step for step: buy 50 (saved, signed, a tampered
    /// copy refused), the daily buying cap, too few coins, junk (odd amounts, kinds, no wallet, too fast), cashing out above
    /// the free 1,000 only and its daily cap (file and signed copy), then the real window by buttons (CONFIRM disabled with
    /// nothing picked, pick, confirm, the backup has it, a new pick, walk away = forgotten) and the wallet restored from the
    /// signed backup when the server loses the file. The host's own real wallet (Session.Wallets[1]).</summary>
    public partial class CasinoLabTests
    {
        static string CwSnap(Wallet w, int n = 7)
        {
            var a = new[] { w.Coins.ToString(), w.Chips.ToString(), w.ChipsBought.ToString(), w.ChipsBoughtDay, w.ChipsCashed.ToString(), w.ChipsCashedDay, w.Rev.ToString() };
            return string.Join("|", a, 0, n);
        }

        [UnityTest]
        public IEnumerator Cashier() => Run("casino_cashier", 6, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var m = lab.M;
            var cs = (CashierTable)c.Tables[CashierTable.Tid];
            var WN = gs.Wallets;
            var St = WN.Store;
            string day = ChipsRules.DayId(DateTimeOffset.UtcNow.ToUnixTimeSeconds(), 0);
            if (lab.At(0.3))
                y.Respawn(me, CashierTable.Spot() + new Vec3(0, 1.0f, 0));
            else if (lab.At(0.5))
            {
                if (!WN.Wallets.TryGetValue(1, out var e))
                {
                    m["no_wallet"] = true;
                    lab.Done = true;
                    return;
                }
                var w = e.W;
                bool ok = true;
                w.Coins = 1000;
                w.Chips = 0;
                w.ChipsBought = 0;
                w.ChipsBoughtDay = "";
                w.ChipsCashed = 0;
                w.ChipsCashedDay = "";
                // Buy 50 Smuckbucks: 500 chips, 50 coins gone, saved and signed.
                m["buy50"] = cs.TryBuy(1, 50);
                m["after50"] = Ls(w.Coins, w.Chips);
                var file = St.Load(e.Key);
                m["file50"] = Ls(file.Coins, file.Chips, file.ChipsBought, file.ChipsBoughtDay == day);
                var back = St.CheckCopy(St.SignedCopy(e.Key, w), e.Key);
                m["signed50"] = Ls(back?.ChipsBought ?? -1, back?.ChipsBoughtDay == day);
                var cp = St.SignedCopy(e.Key, w);
                cp.Data = cp.Data.Replace("\"chips_bought\":50", "\"chips_bought\":0");
                m["tampered"] = St.CheckCopy(cp, e.Key) == null && cp.Data.Contains("\"chips_bought\":0");
                ok = ok && (string)m["buy50"]! == "" && w.Coins == 950 && w.Chips == 500 && file.Coins == 950 && file.Chips == 500 && file.ChipsBought == 50
                    && file.ChipsBoughtDay == day && back != null && back.ChipsBought == 50 && back.ChipsBoughtDay == day && (bool)m["tampered"]!;
                // The daily cap: 50 + 4 x 100 = 450; another 100 is refused and changes nothing; 50 fills it to 500.
                var r = new List<object?>();
                for (int i = 0; i < 4; i++)
                {
                    cs.Last.Clear();
                    r.Add(cs.TryBuy(1, 100));
                }
                cs.Last.Clear();
                string snap = CwSnap(w);
                long revFile = St.Load(e.Key).Rev;
                r.Add(cs.TryBuy(1, 100));
                m["cap_unchanged"] = CwSnap(w) == snap && St.Load(e.Key).Rev == revFile;
                cs.Last.Clear();
                r.Add(cs.TryBuy(1, 50));
                cs.Last.Clear();
                r.Add(cs.TryBuy(1, 10));
                m["cap"] = r;
                m["after_cap"] = Ls(w.Coins, w.Chips, w.ChipsBought);
                ok = ok && string.Join(",", r) == ",,,,cap,,cap" && (bool)m["cap_unchanged"]! && w.Coins == 500 && w.Chips == 5000 && w.ChipsBought == 500;
                // Too few coins (a new day, so the cap is fresh): refused, nothing changes; a cheaper one works.
                w.ChipsBoughtDay = "1999-01-01";
                w.Coins = 20;
                cs.Last.Clear();
                snap = CwSnap(w);
                m["poor"] = cs.TryBuy(1, 25);
                m["poor_unchanged"] = CwSnap(w) == snap;
                cs.Last.Clear();
                m["poor10"] = cs.TryBuy(1, 10);
                m["after_poor"] = Ls(w.Coins, w.Chips, w.ChipsBought);
                ok = ok && (string)m["poor"]! == "coins" && (bool)m["poor_unchanged"]! && (string)m["poor10"]! == "" && w.Coins == 10 && w.Chips == 5100 && w.ChipsBought == 10;
                // Junk: odd amounts, unknown kinds, no wallet (bots), too fast.
                cs.Last.Clear();
                var junk = new GdDict<string, object?>
                {
                    ["odd"] = cs.TryBuy(1, 7), ["neg"] = cs.TryBuy(1, -50), ["zero"] = cs.TryBuy(1, 0), ["kind"] = cs.Exchange(1, "gift", 10),
                    ["odd_out"] = cs.TryCashOut(1, 7), ["nowallet"] = cs.TryBuy(4242, 10),
                };
                w.Coins = 500;
                cs.Last.Clear();
                junk["first"] = cs.TryBuy(1, 10);
                junk["rate"] = cs.TryBuy(1, 10);
                m["junk"] = junk;
                ok = ok && (string)junk["odd"]! == "amount" && (string)junk["neg"]! == "amount" && (string)junk["zero"]! == "amount" && (string)junk["kind"]! == "amount"
                    && (string)junk["odd_out"]! == "amount" && (string)junk["nowallet"]! == "wallet" && (string)junk["first"]! == "" && (string)junk["rate"]! == "rate";
                // Cashing out: the free 1,000 can't go; above it goes at 20:1; the daily cap holds.
                w.Coins = 100;
                w.Chips = 1000;
                cs.Last.Clear();
                snap = CwSnap(w);
                m["out_floor"] = cs.TryCashOut(1, 5);
                m["floor_unchanged"] = CwSnap(w) == snap;
                w.Chips = 1100;
                cs.Last.Clear();
                m["out5"] = cs.TryCashOut(1, 5);
                m["after_out5"] = Ls(w.Coins, w.Chips);
                bool out5ok = w.Coins == 105 && w.Chips == 1000;
                cs.Last.Clear();
                m["out5_again"] = cs.TryCashOut(1, 5);
                ok = ok && (string)m["out_floor"]! == "chips" && (bool)m["floor_unchanged"]! && (string)m["out5"]! == "" && out5ok && (string)m["out5_again"]! == "chips";
                w.Chips = 5000;
                var ro = new List<object?>();
                foreach (long a in new long[] { 50, 25, 10, 10 })
                {
                    cs.Last.Clear();
                    ro.Add(cs.TryCashOut(1, a));
                }
                cs.Last.Clear();
                snap = CwSnap(w);
                ro.Add(cs.TryCashOut(1, 5));
                m["out_cap_unchanged"] = CwSnap(w) == snap;
                m["out_cap"] = ro;
                m["after_out"] = Ls(w.Coins, w.Chips, w.ChipsCashed);
                ok = ok && string.Join(",", ro) == ",,,,cap" && (bool)m["out_cap_unchanged"]! && w.Coins == 105 + 95 && w.Chips == 5000 - 95 * 20 && w.ChipsCashed == 100;
                file = St.Load(e.Key);
                back = St.CheckCopy(St.SignedCopy(e.Key, w), e.Key);
                m["out_file"] = Ls(file.Coins, file.Chips, file.ChipsCashed, file.ChipsCashedDay == day);
                m["out_signed"] = Ls(back?.ChipsCashed ?? -1, back?.ChipsCashedDay == day);
                ok = ok && file.Coins == 200 && file.Chips == 3100 && file.ChipsCashed == 100 && file.ChipsCashedDay == day && back != null && back.ChipsCashed == 100
                    && back.ChipsCashedDay == day;
                m["direct_ok"] = ok;
                // Ready for the real window: a fresh buying day, 200 coins.
                w.ChipsBoughtDay = "";
                w.ChipsBought = 0;
                w.Coins = 200;
                cs.Last.Clear();
                m["_before"] = Ls(w.Coins, w.Chips);
            }
            else if (lab.At(0.85))
            {
                m["confirm_first"] = Bpt(c, 1, "cashier", "confirm");   // nothing picked yet: CONFIRM isn't enabled
                m["picked"] = Bpt(c, 1, "cashier", "buy10");            // the counter's BUY $10 button
            }
            else if (lab.At(1.1))
            {
                var w = WN.Wallets[1].W;
                var b = (List<object?>)m["_before"]!;
                m["seated"] = cs.Sel.Get(1, -1) == 0;
                m["armed_nothing_spent"] = w.Coins == (long)b[0]! && w.Chips == (long)b[1]!;
            }
            else if (lab.At(1.6))
                m["confirmed"] = Bpt(c, 1, "cashier", "confirm");       // CONFIRM: buy it
            else if (lab.At(1.9))
            {
                var w = WN.Wallets[1].W;
                var b = (List<object?>)m["_before"]!;
                m["window_buy"] = Ls(w.Coins - (long)b[0]!, w.Chips - (long)b[1]!);
                var mine = WN.MyCopies().Get(St.ServerId(), null!);
                m["backup_has_it"] = mine != null && mine.Data.Contains("\"chips_bought\":10");
                m["armed"] = !cs.Sel.ContainsKey(1);   // (the pick is used up)
            }
            else if (lab.At(2.05))
                Bpt(c, 1, "cashier", "out5");   // another pick
            else if (lab.At(2.15))
            {
                m["moved_sel"] = cs.Sel.Get(1, -1) == 4;
                y.Respawn(me, L.At(new Vec3(-8.0f, 1.0f, -3.0f)));   // walk away
            }
            else if (lab.At(2.5))
            {
                m["stood"] = !cs.Sel.ContainsKey(1);
                // The server loses the wallet file: the signed backup brings it back, day counters and all.
                var e = WN.Wallets[1];
                string want = CwSnap(e.W, 6);
                File.Delete(Path.Combine(WN.Platform.Root, "wallets" + St.LabTag(), e.Key + ".json"));
                WN.Wallets.Remove(1);
                WN.Open(1, WN.LocalToken(), WN.MyCopies());
                m["restored"] = WN.Wallets.ContainsKey(1) && CwSnap(WN.Wallets[1].W, 6) == want;
                var wb = (List<object?>)m["window_buy"]!;
                lab.Ok = (bool)m["direct_ok"]! && (string)m["confirm_first"]! == "disabled" && (string)m["picked"]! == "" && (string)m["confirmed"]! == ""
                    && (bool)m["seated"]! && (bool)m["armed"]! && (bool)m["armed_nothing_spent"]! && (long)wb[0]! == -10 && (long)wb[1]! == 100
                    && (bool)m["backup_has_it"]! && (bool)m["moved_sel"]! && (bool)m["stood"]! && (bool)m["restored"]!;
                lab.Done = true;
            }
        }, "buy50 \"\", after50 [950,500], file50 [950,500,50,true], signed50 [50,true], tampered, cap [\"\",\"\",\"\",\"\",cap,\"\",cap], cap_unchanged, "
            + "after_cap [500,5000,500], poor coins, poor_unchanged, poor10 \"\", after_poor [10,5100,10], junk {odd/neg/zero/kind/odd_out amount, nowallet wallet, "
            + "first \"\", rate rate}, out_floor chips, floor_unchanged, out5 \"\", after_out5 [105,1000], out5_again chips, out_cap [\"\",\"\",\"\",\"\",cap], "
            + "out_cap_unchanged, after_out [200,3100,100], out_file [200,3100,100,true], out_signed [100,true], direct_ok, confirm_first disabled, picked \"\", "
            + "seated, armed_nothing_spent, confirmed \"\", window_buy [-10,100], backup_has_it, armed, moved_sel, stood, restored, ok", prebuilt: true);
    }
}
