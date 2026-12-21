using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Poker;
using SmuckoDome.Game.Entities;
using UnityEngine.TestTools;
using CrapsTable = SmuckoDome.App.Lobby.CrapsTable;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>casino_pay (casino_lab.gd:2650-2849): real bets placed the way players place them (the machine buttons,
    /// pressed by id), then a win, in every game that takes bets: the server wallet goes up by stake x payout, and what the
    /// host's client copy shows follows (Casino.Me, the casino's _c_me; Session.Wallets.Mine, the wallet the server sends;
    /// the wallet file, except pachinko's, which saves on the 5 s debounce). Roulette: I bet and walk away, a second player
    /// slaps and grabs round the table and bets at my console: my bets don't change. The same player slapping my pachinko
    /// cabinet doesn't tilt it. Differences from Godot: the derby isn't decided by hand (its Resolve is private) but runs its
    /// race with a chip on every snail, so whichever snail wins pays at its posted odds; the craps PASS win is settled
    /// through the bank with Core's CrapsRules.Pay(Decide(0, 7)) (CrapsTable.Rolled is private); the Big Spin's "label under
    /// the flapper" is the host copy's resting wheel (WheelRules.SegAt at the client's stop angle). The Rec Room half
    /// (wing_lab.gd pay_tick: hilo, keno, climb, cross, balloon) is CasinoLabTests.Wing's: each of those already plays a
    /// winning round by buttons and checks it pays exactly.</summary>
    public partial class CasinoLabTests
    {
        const int Cousin = 903, Cuz = 913;

        [UnityTest]
        public IEnumerator Pay()
        {
            string st = "derby";
            double tt = 0.0, released = 0.0;
            int i = 0;
            string? ckGame = null;
            double ckWait = 0.0;
            long c0 = 0;
            int k0Balls = 0, k0Tulips = 0, k0Fever = 0;
            var mine = new List<(string Sq, int Amt)>();
            bool spinPhaseSeen = false;
            void Stage(string s) { st = s; tt = 0.0; i = 0; }
            return Run("casino_pay", 150, (lab, gs, y, me) =>
            {
                var c = y.Casino;
                if (c == null)
                    return;
                var m = lab.M;
                var w = c.WalletOf(1)!;
                var R = c.Roulette;
                var W = c.Spin;
                var D = c.Derby;
                var C = c.Craps;
                var P = c.PegDrop;
                var B = c.Blackjack;
                var K = c.Pachinko;
                var PK = c.Poker;
                if (lab.At(0.3))
                    w.Earned = 10;
                if (lab.T < 0.4)
                    return;
                // A game's result: server chips vs want now; the client's copies a moment later
                void Got(string g, long want, double wait = 0.6)
                {
                    m[g] = new GdDict<string, object?> { ["want"] = want, ["got"] = c.ChipsOf(1) };
                    ckGame = g;
                    ckWait = wait;
                }
                if (ckGame != null)   // (the next stage waits)
                {
                    ckWait -= 1.0 / 60.0;
                    if (ckWait <= 0.0)
                    {
                        var r = (GdDict<string, object?>)m[ckGame]!;
                        r["hud"] = c.Me.Chips;
                        r["wallet_copy"] = gs.Wallets.Mine != null ? gs.Wallets.Mine.Chips : -1L;
                        r["file"] = gs.Wallets.Wallets.TryGetValue(1, out var we) ? gs.Wallets.Store.Load(we.Key).Chips : -1L;
                        ckGame = null;
                    }
                    return;
                }
                tt += 1.0 / 60.0;
                int tick = (int)Math.Round(tt * 60.0);
                switch (st)
                {
                    case "derby":   // a chip on every snail; whichever wins pays at its posted odds
                    {
                        int n = D.Odds.Count;
                        if (i == 0)
                        {
                            w.Chips = 1000;
                            D.Phase = "bets";
                            D.Timer = 60.0;
                            y.Respawn(me, DerbyTable.ConSpot() + new Vec3(0, 1.0f, 0));
                            i = 1;
                        }
                        else if (i == 1 && tt > 0.3)
                        {
                            foreach (var b in new[] { "kC", "k2", "k5" })
                                Bpt(c, 1, DerbyTable.Tid, b);
                            for (int s = 0; s < n; s++)
                                Bpt(c, 1, DerbyTable.Tid, "s" + s);
                            m["derby_held"] = c.HeldOn(DerbyTable.Tid, 1);
                            D.Timer = 0.01;   // (they're off)
                            i = 2;
                        }
                        else if (i == 2 && D.Phase == "show")
                        {
                            m["derby_winner"] = (long)D.Winner;
                            Got("derby", 1000 - 25 * n + 25 * (D.Odds[D.Winner] + 1));
                            Stage("craps");
                        }
                        else if (tt > 60.0)
                        {
                            m["derby_stuck"] = D.Phase;
                            lab.Done = true;
                        }
                        break;
                    }
                    case "craps":   // PASS on the come-out roll (console 1's buttons), then a 7
                        if (i == 0)
                        {
                            w.Chips = 1000;
                            C.T.Point = 0;
                            y.Respawn(me, CrapsTable.ConSpot(1) + new Vec3(0, 1.0f, 0));
                            i = 1;
                        }
                        else if (i == 1 && tt > 0.4)
                        {
                            var pr = new List<object?>();
                            foreach (var b in new[] { "c1.kC", "c1.k2", "c1.k5", "c1.pass" })
                                pr.Add(Bpt(c, 1, CrapsTable.Tid, b));
                            m["craps_presses"] = pr;
                            i = 2;
                        }
                        else if (i == 2 && tt > 0.6)
                        {
                            m["craps_held"] = c.HeldOn(CrapsTable.Tid, 1);
                            foreach (var (pid, amt, pay, _) in CrapsRules.Pay(C.T.Bets, CrapsRules.Decide(0, 7)))
                                c.Settle(CrapsTable.Tid, pid, amt, pay, true);
                            Got("craps", 1000 + 25);
                            Stage("roulette");
                        }
                        break;
                    case "roulette":   // RED, then 5, from console 1; I walk away; a second player slaps, grabs and bets round the table
                        if (i == 0)
                        {
                            w.Chips = 1000;
                            y.Respawn(me, RouletteTable.ConSpot(1) + new Vec3(0, 1.0f, 0));
                            i = 1;
                        }
                        else if (i == 1 && tt > 0.4)
                        {
                            foreach (var b in new[] { "c1.kC", "c1.k2", "c1.k5", "c1.red", "c1.n5" })
                                Bpt(c, 1, RouletteTable.Tid, b);
                            mine.Clear();
                            foreach (var b in R.Bets)
                                if (b.Pid == 1)
                                    mine.Add((b.Sq, b.Amt));
                            i = 2;
                        }
                        else if (i == 2 && tt > 0.6)
                        {
                            y.Respawn(me, L.At(new Vec3(-4.0f, 1.0f, 4.4f)));   // walk away: my bets stay
                            Dummy(gs, Cousin, RouletteTable.ConSpot(1) + new Vec3(0.3f, 1.0f, 0));
                            c.WalletOf(Cousin)!.Chips = 100;
                            i = 3;
                        }
                        else if (i == 3 && tt > 0.9 && tt < 2.5)
                        {
                            gs.Inputs[Cousin] = InputFrame.Of(Vec2.Zero, tick % 2 == 0 ? Buttons.Slap : Buttons.Grab);   // slap, grab, slap, grab...
                            if (tt > 1.5 && !m.ContainsKey("roulette_other_press"))
                                m["roulette_other_press"] = Bpt(c, Cousin, RouletteTable.Tid, "c1.n7");   // and a chip of their own, at the console I used
                        }
                        else if (i == 3 && tt >= 2.5)
                        {
                            gs.Inputs[Cousin] = InputFrame.Of(Vec2.Zero, Buttons.None);
                            var sq = new List<object?>();
                            double moved = 0.0;
                            long theirs = 0;
                            foreach (var b in R.Bets)
                            {
                                if (b.Pid == 1)
                                {
                                    sq.Add(b.Sq);
                                    var was = mine.FindAll(x => x.Sq == b.Sq);
                                    moved = Math.Max(moved, was.Count == 1 && was[0].Amt == b.Amt ? 0.0 : 1.0);
                                }
                                else if (b.Pid == Cousin)
                                    theirs++;
                            }
                            m["roulette_squares"] = sq;
                            m["roulette_moved_by_other"] = moved;
                            m["roulette_other_tokens"] = theirs;
                            m["roulette_walked_off"] = RouletteTable.AtConsole(me.Position) == -1 && c.HeldOn(RouletteTable.Tid, 1) == 50;
                            R.Timer = 0.01;
                            i = 4;
                        }
                        else if (i == 4 && R.Phase == "spin")
                        {
                            R.Pocket = 5;   // red, odd, 1-9
                            i = 5;
                        }
                        else if (i == 5 && R.Phase == "show")
                        {
                            Got("roulette", 1000 - 50 + 25 * 18 + 25 * 2);
                            if (gs.PlayersByPeer.TryGetValue(Cousin, out var cz))
                                y.Respawn(cz, L.At(new Vec3(-2.0f, 1.0f, 4.4f)));   // (out of the way)
                            Stage("spin");
                        }
                        else if (tt > 20.0)
                        {
                            m["roulette_stuck"] = R.Phase;
                            lab.Done = true;
                        }
                        break;
                    case "spin":   // 25 on every segment (one of them has to win) from the stand's buttons, then its SPIN
                    {
                        int pads = WheelRules.SegNames.Length;
                        if (i == 0)
                        {
                            w.Chips = 1000;
                            spinPhaseSeen = false;
                            y.Respawn(me, SpinTable.StandPos() + new Vec3(1.2f, 0.1f, 0));
                            i = 1;
                        }
                        else if (i == 1 && tt > 0.3)
                        {
                            foreach (var b in new[] { "kC", "k2", "k5" })
                                Bpt(c, 1, SpinTable.Tid, b);
                            for (int s = 0; s < pads; s++)
                                Bpt(c, 1, SpinTable.Tid, "seg" + s);
                            m["spin_held"] = c.HeldOn(SpinTable.Tid, 1);
                            i = 2;
                        }
                        else if (i == 2 && tt > 0.6)
                        {
                            m["spin_press"] = Bpt(c, 1, SpinTable.Tid, "spin");
                            released = tt;
                            i = 3;
                        }
                        else if (i == 3)
                        {
                            if (!spinPhaseSeen)
                            {
                                spinPhaseSeen = true;
                                m["spin_phase"] = W.Phase;   // (the tick after pressing)
                            }
                            if (W.Phase == "show")
                            {
                                m["spin_s"] = tt - released;
                                m["spin_seg"] = WheelRules.SegNames[W.Result];
                                // (where the host copy's wheel comes to rest: the 1D sim from the _c_spin it got)
                                int top = WheelRules.SegAt(W.Layout, WheelRules.StopAngle(W.SpinA0, W.SpinW0));
                                m["spin_top_label"] = WheelRules.SegNames[top];
                                m["spin_top_ok"] = top == W.Result;
                                Got("spin", 1000 - 25 * pads + WheelRules.WinOf(W.Result, 25));
                                Stage("pegdrop");
                            }
                            else if (tt > 15.0)
                            {
                                m["spin_stuck"] = W.Phase;
                                lab.Done = true;
                            }
                        }
                        break;
                    }
                    case "pegdrop":   // drop a ball the server sends into the 10x slot; it pays when it lands
                        if (i == 0)
                        {
                            w.Chips = 1000;
                            y.Respawn(me, PegdropTable.StandSpot() + new Vec3(0, 1.0f, 0));
                            i = 1;
                        }
                        else if (i == 1 && tt > 0.4)
                        {
                            P.ForceSlot = 3;
                            foreach (var b in new[] { "kC", "k5", "k0", "drop" })
                                Bpt(c, 1, PegdropTable.Tid, b);
                            i = 2;
                        }
                        else if (i == 2 && tt > 0.7)
                        {
                            m["peg_riding"] = P.Flying.Count == 1 && P.Flying[0].Slot == 3 && c.HeldOn(PegdropTable.Tid, 1) == PegdropRules.Cost;
                            i = 3;
                        }
                        else if (i == 3 && P.Flying.Count == 0)
                        {
                            Got("pegdrop", 1000 - PegdropRules.Cost + PegdropRules.Cost * PegdropRules.Pays[3]);
                            Stage("blackjack");
                        }
                        else if (tt > 15.0)
                        {
                            m["peg_stuck"] = true;
                            lab.Done = true;
                        }
                        break;
                    case "blackjack":   // sit, lock in 25, a 19 against Grandma's 17
                        if (tt < 0.02 && i == 0)
                        {
                            w.Chips = 1000;
                            y.Respawn(me, BjSeats.SeatPos(2) + new Vec3(0, 1.0f, 0));
                        }
                        else if (tt > 0.5 && i == 0 && B.T.Phase == "bets" && !B.T.Hands.Has(2))
                        {
                            if (tick % 12 == 0)
                                Bpt(c, 1, "blackjack", "s2.play");   // PLAY: the keypad's 25 (pressed until it takes)
                        }
                        else if (tt > 0.7 && i == 0 && B.T.Phase == "play")
                        {
                            i = 1;
                            tt = 0.7;
                            c0 = c.ChipsOf(1);   // (the 25 is on the felt; an earlier hand may have been a real loss)
                            B.T.Hands[2].Cards = new List<int> { 9, 8 };   // ten + nine
                            B.T.Dealer = new List<int> { 9, 6 };           // ten + seven
                            B.T.Pay();
                            Got("blackjack", c0 + 50);
                        }
                        else if (i == 1 && tt > 1.0 && tt < 1.02)
                            y.Respawn(me, L.At(new Vec3(-8.0f, 1.0f, -3.0f)));   // walk away
                        else if (i == 1 && tt > 1.2)
                            Stage("poker");
                        else if (tt > 20.0)
                        {
                            m["bj_stuck"] = B.T.Phase;
                            lab.Done = true;
                        }
                        break;
                    case "poker":   // buy in for 500 against a lab player, kings beat queens heads-up, CASH OUT: 520 back
                        if (i == 0)
                        {
                            w.Chips = 1000;
                            y.Respawn(me, HoldemTable.SeatPos(0) + new Vec3(0, 1.0f, 0));
                            Dummy(gs, Cuz, HoldemTable.SeatPos(2) + new Vec3(0, 1.0f, 0));
                            c.WalletOf(Cuz)!.Chips = 1000;
                            PK.RigHoles = new GdDict<int, List<int>> { [0] = Cards.ParseList("Ks Kh"), [2] = Cards.ParseList("Qs Qh") };
                            PK.RigBoard = Cards.ParseList("2c 7d 9h Jc 3s");
                            i = 1;
                        }
                        else if (i == 1 && tt > 0.3)
                        {
                            foreach (var b in new[] { "s0.kC", "s0.k5", "s0.k0", "s0.k0", "s0.buyin" })
                                Pp(c, 1, b);
                            foreach (var b in new[] { "s2.kC", "s2.k5", "s2.k0", "s2.k0", "s2.buyin" })
                                Pp(c, Cuz, b);
                            m["poker_held"] = c.HeldOn("poker", 1);
                            i = 2;
                        }
                        else if (i == 2 && PK.T.Stage == "bet" && PK.T.Actor >= 0 && tick % 6 == 0)
                        {
                            int pid = PK.T.Actor == 0 ? 1 : Cuz;
                            string kind = PK.T.OptionsFor(PK.T.Actor).Call > 0 ? "call" : "check";
                            Pp(c, pid, "s" + PK.T.Actor + "." + kind);
                        }
                        else if (i == 2 && PK.T.Stage == "show")
                        {
                            m["poker_cashout"] = Pp(c, 1, "s0.cashout");
                            Got("poker", 1000 + 20);
                            if (gs.PlayersByPeer.TryGetValue(Cuz, out var cu))
                                y.Respawn(cu, L.At(new Vec3(-6.0f, 1.0f, -1.0f)));
                            i = 3;
                        }
                        else if (i == 3)
                        {
                            y.Respawn(me, L.At(new Vec3(-8.0f, 1.0f, -3.0f)));
                            Stage("pachinko");
                        }
                        else if (tt > 30.0)
                        {
                            m["poker_stuck"] = new List<object?> { PK.T.Stage, (long)PK.T.Actor, (long)PK.T.HandNo };
                            lab.Done = true;
                        }
                        break;
                    case "pachinko":   // fire until a ball pays
                        if (i == 0 && tt < 0.02)
                        {
                            w.Chips = 1000;
                            k0Balls = K.St.Balls;
                            k0Tulips = K.St.Tulips;
                            k0Fever = K.St.FeverCatches;
                            y.Respawn(me, PachinkoTable.Spot(0) + new Vec3(0, 1.0f, 0));
                        }
                        else if (i == 0 && tt > 0.3 && tt < 0.32)
                        {
                            foreach (var b in new[] { "c0.kC", "c0.k4", "c0.k0" })   // 40 balls a FIRE
                                Bpt(c, 1, PachinkoTable.Tid, b);
                        }
                        else if (i == 0 && tt > 0.4 && tt < 0.42)
                        {
                            for (int k = 0; k < 4; k++)
                                K.Nudge(Cousin, 0);   // the cousin slaps my cabinet: no tilt, nothing scattered
                            m["pachinko_other_slaps"] = new List<object?> { K.Cabs[0].Tilt, (long)K.Cabs[0].Scatter, (long)K.Cabs[0].Slaps.Count };
                        }
                        else if (i == 0 && tt > 0.5)
                        {
                            if (K.Cabs[0].Queue == 0)
                                Bpt(c, 1, PachinkoTable.Tid, "c0.fire");
                            if (K.St.Tulips + K.St.FeverCatches > k0Tulips + k0Fever || tt > 40.0)
                            {
                                K.Cabs[0].Queue = 0;
                                i = 2;   // stop firing; the balls still in the air land first
                            }
                        }
                        else if (i == 2 && K.Flying.Count == 0)
                        {
                            i = 1;
                            long won = PachinkoRules.TulipPay * (K.St.Tulips - k0Tulips) + PachinkoRules.FeverPay * (K.St.FeverCatches - k0Fever);
                            long balls = K.St.Balls - k0Balls;
                            m["pachinko_balls"] = balls;
                            m["pachinko_won"] = won;
                            Got("pachinko", 1000 - balls + won, 5.5);
                        }
                        else if (i == 1)
                        {
                            bool ok = true;
                            foreach (var g in new[] { "derby", "craps", "roulette", "spin", "pegdrop", "blackjack", "poker", "pachinko" })
                            {
                                if (!(m.TryGetValue(g, out var rv) && rv is GdDict<string, object?> r))
                                {
                                    ok = false;
                                    continue;
                                }
                                long want = Convert.ToInt64(r["want"]);
                                bool good = Convert.ToInt64(r["got"]) == want && Convert.ToInt64(r.Get("hud", -1L)) == want
                                    && Convert.ToInt64(r.Get("wallet_copy", -1L)) == want && (Convert.ToInt64(r.Get("file", -1L)) == want || g == "pachinko");
                                r["ok"] = good;
                                ok = ok && good;
                            }
                            var sqs = m.TryGetValue("roulette_squares", out var sv) ? (List<object?>)sv! : new List<object?>();
                            var slaps = (List<object?>)m["pachinko_other_slaps"]!;
                            double spinS = Convert.ToDouble(m.TryGetValue("spin_s", out var ss) ? ss : 0.0);
                            lab.Ok = ok && Convert.ToInt64(m["pachinko_won"]) > 0 && Convert.ToInt64(m["derby_held"]) == 25 * D.Odds.Count
                                && Convert.ToInt64(m["craps_held"]) == 25 && Convert.ToInt64(m.TryGetValue("poker_held", out var ph) ? ph : 0L) == 500
                                && sqs.Count == 2 && (string)sqs[0]! == "red" && (string)sqs[1]! == "n5" && (bool)m["roulette_walked_off"]!
                                && (double)m["roulette_moved_by_other"]! == 0.0 && (long)m["roulette_other_tokens"]! == 1
                                && Convert.ToDouble(slaps[0]) == 0.0 && Convert.ToInt64(slaps[1]) == 0 && Convert.ToInt64(slaps[2]) == 0
                                && Convert.ToInt64(m["spin_held"]) == 25 * WheelRules.SegNames.Length && (string)m["spin_phase"]! == "spin"
                                && (bool)m["peg_riding"]! && (bool)m["spin_top_ok"]! && spinS >= 3.9 && spinS <= 5.6;
                            lab.Done = true;
                        }
                        break;
                }
            }, "derby {950/950 x4 copies} (snail 2 by hand), derby_held 150, craps 1025, craps_held 25, roulette 1450, roulette_squares [red, n5], roulette_walked_off, roulette_moved_by_other 0.0, roulette_other_tokens 1, spin 925, spin_held 125, spin_phase spin, spin_s 5.25, spin_seg 2x = spin_top_label, pegdrop 1450, peg_riding, blackjack 1025, poker 1020, poker_held 500, pachinko 1002 (13 balls, won 15), pachinko_other_slaps [0.0, 0, 0]; every game: got = hud = wallet_copy = file (pachinko: file not checked), ok", prebuilt: true);
        }
    }
}
