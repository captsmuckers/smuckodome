using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Players;
using UnityEngine.TestTools;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>THE PRIZE COUNTER (P4-CAS-34): casino_tables' prize half (casino_lab.gd:930-947) and casino_buttons' cage stage
    /// (_wb_cage :2276-2304): 5,000 chips buy the Dealer Visor and it's worn; again takes it off; a prize I can't afford is
    /// refused with my chips untouched; the mirror shop refuses a chips-only item. Fair play (Unity only): someone else
    /// (no wallet) pressing the same counter changes nothing of mine.</summary>
    public partial class CasinoLabTests
    {
        [UnityTest]
        public IEnumerator Cage() => Run("casino_tables_cage", 4, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var m = lab.M;
            var C = (CageTable)c.Tables[CageTable.Tid];
            var WN = gs.Wallets;
            if (lab.At(0.3))
            {
                var e = WN.Wallets[1];
                e.W.Owned.Remove("dealer_visor");
                e.W.Outfit.Remove("head");
                c.WalletOf(1)!.Chips = 6000;
                y.Respawn(me, CageTable.Spot(0) + new Vec3(0, 1.0f, 0));
                Dummy(gs, 973, CageTable.Spot(1) + new Vec3(0, 1.0f, 0));
                m["first_prize"] = C.Prizes.Count > 0 ? C.Prizes[0] : "";
            }
            else if (lab.At(0.6))
            {
                m["prize_press"] = Bpt(c, 1, "cage", "p0");   // BUY under the visor
                var w = WN.Wallets[1].W;
                m["prize_owned"] = w.Owned.Contains("dealer_visor");
                m["prize_worn"] = w.Outfit.Get("head", "");
                m["prize_chips"] = c.ChipsOf(1);
                m["coins_untouched"] = w.Coins > 0;
                m["_coins"] = w.Coins;
            }
            else if (lab.At(0.8))
            {
                m["other_press"] = Bpt(c, 973, "cage", "p0");   // the dummy at the same counter: no wallet, nothing happens to mine
                m["other_trade"] = C.Trade(973, C.Prizes[0]);
                var w = WN.Wallets[1].W;
                m["mine_kept"] = w.Outfit.Get("head", "") == "dealer_visor" && c.ChipsOf(1) == 1000;
            }
            else if (lab.At(1.0))
                m["off_press"] = Bpt(c, 1, "cage", "p0");   // now OFF
            else if (lab.At(1.3))
            {
                var w = WN.Wallets[1].W;
                m["prize_off"] = w.Outfit.Get("head", "") == "";
                m["poor"] = C.Trade(1, C.Prizes[1]);
                m["chips_after"] = c.ChipsOf(1);
                m["coins_same"] = w.Coins == (long)m["_coins"]!;
                m["shop_refuses"] = WalletRules.Buy(new Wallet { Coins = 999999 }, "golden_toilet", Cosmetics.Catalog);
                lab.Ok = (string)m["first_prize"]! == "dealer_visor" && (string)m["prize_press"]! == "" && (bool)m["prize_owned"]! && (string)m["prize_worn"]! == "dealer_visor"
                    && (long)m["prize_chips"]! == 1000 && (bool)m["coins_untouched"]! && (string)m["other_trade"]! == "wallet" && (bool)m["mine_kept"]!
                    && (string)m["off_press"]! == "" && (bool)m["prize_off"]! && (string)m["poor"]! == "chips" && (long)m["chips_after"]! == 1000 && (bool)m["coins_same"]!
                    && (string)m["shop_refuses"]! != "";
                lab.Done = true;
            }
        }, "prize_press \"\", prize_owned, prize_worn dealer_visor, prize_chips 1000, coins_untouched, prize_off, poor chips, chips_after 1000, "
            + "shop_refuses \"That one's only at the casino prize counter.\" (other_press / other_trade / mine_kept: Unity only)", prebuilt: true);
    }
}
