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
    /// <summary>THE HUMIDOR (P4-CAS-40; since 2026-12-21 one click on the chest and on the house, the owner's lounge notes): a cigar for a
    /// player with nothing, lit at once, no entity spawned, no chips or money taken; {use} with empty hands on the Back Room floor
    /// puffs; at a machine {use} is the machine's, never a puff; the idle puff; the same click puts it out; it burns out. Then
    /// casino_lounge's cigar step (lounge_lab.gd:317-345): {use} in a club chair puffs and keeps you seated. How it looks, and the
    /// click by aiming, are CasinoLabTests.LoungeClick's.</summary>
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
                c.WalletOf(1)!.Chips = 0;
                c.WalletOf(1)!.Coins = 0;
                y.Respawn(me, CigarsTable.Spot() + new Vec3(0, 1.0f, 0));
                me.Facing = new Vec3(1, 0, 0);
                m["_ents0"] = (long)gs.Entities.Count;
            }
            else if (lab.At(0.6))
            {
                c.Btn.LabResetRate(1);
                m["click"] = c.Btn.Enter(1, "cigar", CigarsTable.Place, true);
            }
            else if (lab.At(0.8))
            {
                m["lit"] = CG.H.Lit.Has(1);
                m["let_go"] = c.Btn.InOf(1) == null;
                m["tab"] = c.Bar.O.Tab.Get(1, 0);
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
                c.Btn.LabResetRate(1);
                m["out"] = c.Btn.Enter(1, "cigar", CigarsTable.Place, true);
            }
            else if (lab.At(3.5))
            {
                m["out_gone"] = !CG.H.Lit.Has(1);
                m["another"] = CG.Use(1);
                m["money"] = c.ChipsOf(1) + c.WalletOf(1)!.Coins;
                CG.H.Lit[1].Left = 0.3;
            }
            else if (lab.At(4.1))
                m["burnt_out"] = !CG.H.Lit.Has(1);
            else if (lab.At(4.3))
            {
                m["shown_gone"] = !CG.Shown.ContainsKey(1);
                // casino_lounge's cigar: bought at the humidor, then {use} in a club chair puffs it
                m["cigar_buy"] = CG.Use(1);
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
                lab.Ok = (string)m["click"]! == "" && (bool)m["lit"]! && (bool)m["let_go"]! && (long)m["tab"]! == 0
                    && (long)m["ents"]! == 0 && (bool)m["shown"]! && (bool)m["puffed"]! && (string)m["enter_slot"]! == "" && (bool)m["no_puff_at_machine"]!
                    && (bool)m["idle_puff"]! && (string)m["out"]! == "" && (bool)m["out_gone"]! && (string)m["another"]! == "lit" && (long)m["money"]! == 0
                    && (bool)m["burnt_out"]! && (bool)m["shown_gone"]! && (string)m["cigar_buy"]! == "lit" && (string)m["chair_sit"]! == "" && (bool)m["chair_puffed"]!;
                lab.Done = true;
            }
        }, "port only (Godot sold it for 20 chips or $2): click \"\", lit, let_go, tab 0, ents 0, shown, puffed, no_puff_at_machine, idle_puff, out \"\", out_gone, "
            + "another lit, money 0, burnt_out, shown_gone; casino_lounge: chair_sit \"\", chair_puffed", prebuilt: true);
    }
}
