using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Net;
using UnityEngine.TestTools;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>THE HUMIDOR (P4-CAS-40): casino_cigar (casino_lab.gd:3298-3363), the engine-free half: a cigar for 20 chips (on
    /// the bar tab, no entity spawned), one at a time; {use} with empty hands on the Back Room floor puffs; at a machine {use} is
    /// the machine's, never a puff; the idle puff; OUT; a cigar for $2; it burns out; broke = refused. The drawing asserts
    /// (on the head bone, the smoke layer, the close camera's cull mask) are the PC's view card; here the host's own client copy
    /// must have it (Shown). Then casino_lounge's cigar step (lounge_lab.gd:317-345): {use} in a club chair puffs and keeps you
    /// seated.</summary>
    public partial class CasinoLabTests
    {
        [UnityTest]
        public IEnumerator Cigar() => Run("casino_cigar", 9, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var m = lab.M;
            var CG = (CigarsTable)c.Tables[CigarsTable.Tid];
            if (lab.At(0.3))
            {
                c.WalletOf(1)!.Chips = 500;
                c.WalletOf(1)!.Coins = 10;
                y.Respawn(me, CigarsTable.Spot() + new Vec3(0, 1.0f, 0));
                me.Facing = new Vec3(1, 0, 0);
                m["_ents0"] = (long)gs.Entities.Count;
            }
            else if (lab.At(0.6))
            {
                m["buy"] = Bpt(c, 1, "cigar", "buy");
                m["chips_after"] = c.ChipsOf(1);
                m["lit"] = CG.H.Lit.Has(1);
                m["tab"] = c.Bar.O.Tab.Get(1, 0);
                m["second"] = CG.Buy(1);
                m["ents"] = gs.Entities.Count - (long)m["_ents0"]!;
            }
            else if (lab.At(1.2))
            {
                m["shown"] = CG.Shown.ContainsKey(1);   // (the host's own client copy: the PC's view draws from it)
                m["view"] = CG.Views.ContainsKey(1);    // (made on a rendered frame: informative)
                m["seq0"] = (long)CG.H.Lit[1].Seq;
                y.Respawn(me, L.At(new Vec3(-9.0f, 1.0f, 21.2f)));   // out on the Back Room floor, empty hands, no game in front
            }
            else if (lab.T > 1.5 && lab.T < 1.6)
                Press(gs, me, Buttons.Use);
            else if (lab.At(1.8))
            {
                m["puffed"] = CG.H.Lit[1].Seq > (long)m["seq0"]!;
                m["seq1"] = (long)CG.H.Lit[1].Seq;
                CG.H.Lit[1].Cd = 0.0;
                CG.H.Lit[1].Auto = 99.0;
                y.Respawn(me, L.StoolPos(0) + new Vec3(0, 1.0f, 0));   // at a machine: {use} is the machine's, never a puff
            }
            else if (lab.At(2.0))
                m["enter_slot"] = c.Btn.Enter(1, "slots", "?");
            else if (lab.T > 2.2 && lab.T < 2.3)
                Press(gs, me, Buttons.Use);
            else if (lab.At(2.5))
            {
                m["no_puff_at_machine"] = CG.H.Lit[1].Seq == (long)m["seq1"]!;
                c.Btn.Drop(1);
                CG.H.Lit[1].Auto = 0.0;
            }
            else if (lab.At(2.7))
            {
                m["idle_puff"] = CG.H.Lit[1].Seq > (long)m["seq1"]!;
                y.Respawn(me, CigarsTable.Spot() + new Vec3(0, 1.0f, 0));
            }
            else if (lab.At(3.2))
            {
                m["out"] = Bpt(c, 1, "cigar", "out");
                m["out_gone"] = !CG.H.Lit.Has(1);
                m["bucks"] = Bpt(c, 1, "cigar", "bucks");
                m["coins_after"] = c.WalletOf(1)!.Coins;
                CG.H.Lit[1].Left = 0.3;
            }
            else if (lab.At(3.8))
            {
                m["burnt_out"] = !CG.H.Lit.Has(1);
                c.WalletOf(1)!.Chips = 5;
                c.WalletOf(1)!.Coins = 1;
                m["broke_chips"] = CG.Buy(1, false);
                m["broke_bucks"] = CG.Buy(1, true);
            }
            else if (lab.At(4.3))
            {
                m["shown_gone"] = !CG.Shown.ContainsKey(1);
                // casino_lounge's cigar: bought at the humidor, then {use} in a club chair puffs it
                c.WalletOf(1)!.Chips = 500;
                m["cigar_buy"] = Bpt(c, 1, "cigar", "buy");
                c.Btn.Drop(1);
                y.Respawn(me, c.Lounge.StandSpot(12)!.Value);
            }
            else if (lab.At(4.6))
            {
                m["chair_sit"] = c.Lounge.SitDown(me, 12);
                m["_puffs0"] = (long)CG.Puffs;
                CG.H.Lit[1].Auto = 99.0;   // (no idle puff in between: the {use} is what counts)
            }
            else if (lab.T > 6.8 && lab.T < 6.9)
                Press(gs, me, Buttons.Use);
            else if (lab.At(7.1))
            {
                m["chair_puffed"] = CG.Puffs > (long)m["_puffs0"]! && SeatOf(c, 1) == "lounge,12";
                CG.PutOut(1);
                c.Stand(me);
                lab.Ok = (string)m["buy"]! == "" && (long)m["chips_after"]! == 480 && (bool)m["lit"]! && (long)m["tab"]! == 20 && (string)m["second"]! == "one"
                    && (long)m["ents"]! == 0 && (bool)m["shown"]! && (bool)m["puffed"]! && (string)m["enter_slot"]! == "" && (bool)m["no_puff_at_machine"]!
                    && (bool)m["idle_puff"]! && (string)m["out"]! == "" && (bool)m["out_gone"]! && (string)m["bucks"]! == "" && (long)m["coins_after"]! == 8
                    && (bool)m["burnt_out"]! && (string)m["broke_chips"]! == "chips" && (string)m["broke_bucks"]! == "bucks" && (bool)m["shown_gone"]!
                    && (string)m["cigar_buy"]! == "" && (string)m["chair_sit"]! == "" && (bool)m["chair_puffed"]!;
                lab.Done = true;
            }
        }, "buy \"\", chips_after 480, lit, tab 20, second one, ents 0, drawn/on_head/smoke_layer (PC), puffed, seq0 0, seq1 1, enter_slot \"\", no_puff_at_machine, "
            + "idle_puff, out \"\", out_gone, bucks \"\", coins_after 8, burnt_out, broke_chips chips, broke_bucks bucks, vis_gone; casino_lounge: cigar_buy \"\", "
            + "chair_sit \"\", chair_puffed", prebuilt: true);
    }
}
