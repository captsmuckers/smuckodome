using System;
using System.Collections;
using System.Collections.Generic;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Blackjack;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using UnityEngine.TestTools;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// The casino polish and bug pass, round 2 (scripts/lobby/casino/pass_lab.gd): casino_ride (quitting can't beat the
    /// house) and casino_net's busy roulette felt (its late joiner's Big Spin wheel is CasinoLabTests.Spin's SpinLateJoiner).
    /// Real-wallet players who drop as in CasinoLabTests.Fix (RealP / DropP).
    /// </summary>
    public partial class CasinoLabTests
    {
        const int RaP = 941, RbP = 942, BcP = 943, BdP = 944, DeP = 945, PfP = 946;

        /// <summary>pass_lab.gd _saved: their wallet file holds what they have now (as the 5 s save would), so a drop with
        /// nothing to refund leaves the file at its post-bet balance.</summary>
        static void SavedP(Casino c, GameSession gs, int pid)
        {
            var e = gs.Wallets.Wallets[pid];
            gs.Wallets.Store.Save(e.Key, e.W);
            c.Bank.Dirty.Remove(pid);
        }

        // ------------------------------------------------------------------ casino_ride

        /// <summary>casino_ride (pass_lab.gd:84-232): a bet that's already riding (the ball away, cards dealt, the snails off, a
        /// Peg Drop ball in the air) settles as usual when its owner drops, into their wallet file; only a bet nothing has
        /// decided yet (before the spin / the deal) comes back. A dropped derby bettor back under a new peer id still holds
        /// the 60 riding. (Where pass_lab.gd calls a table's private start (_whistle, _start_race) this cuts its clock to
        /// 0.01 and the drop waits for the next phase.)</summary>
        [UnityTest]
        public IEnumerator Ride() => WithReal(WingRun("casino_ride", 120, (lab, c, gs, y, me) =>
        {
            var m = lab.M;
            var s = new Dictionary<string, object?>();
            var R = c.Roulette;
            var BJ = c.Blackjack;
            var T = BJ.T;
            var D = Tbl<DerbyTable>(c, DerbyTable.Tid);
            var P = c.PegDrop;
            long File(string k) => FileChips(gs, (string)s[k]!);
            return new List<WStep>
            {
                St("roulette: two bettors", () =>
                {
                    if (R.Phase != "bets")
                        return false;
                    if (D.Phase == "bets")
                        D.Timer = 600.0;   // (the derby waits for its step: a race under way could outlast a step's 30 s)
                    RealP(gs, y, RaP, 1000, RouletteTable.ConC(0) + new Vec3(0, 0.2f, 0.6f));
                    RealP(gs, y, RbP, 1000, RouletteTable.ConC(1) + new Vec3(0, 0.2f, 0.6f));
                    m["rou_bets"] = WL(c.TryBet(RaP, "roulette", "red", 50), c.TryBet(RaP, "roulette", "n5", 20), c.TryBet(RbP, "roulette", "red", 50));
                    SavedP(c, gs, RaP);
                    SavedP(c, gs, RbP);
                    return true;
                }),
                St("roulette: one drops before the spin", () =>
                {
                    s["rb_key"] = DropP(gs, RbP);
                    c.RefundLeavers();
                    m["rb_refunded"] = File("rb_key");   // 1000: nothing was riding yet
                    m["rb_rows"] = (long)R.Bets.FindAll(b => b.Pid == RbP).Count;   // 0: off the felt
                    R.RigPocket = 3;   // red, not 5: RED wins 100, the 5 loses
                    R.Timer = 0.01;
                    return true;
                }),
                St("roulette: the other drops with the ball away", () =>
                {
                    if (R.Phase != "spin")
                        return false;
                    m["pocket"] = (long)R.Pocket;
                    s["ra_key"] = DropP(gs, RaP);
                    c.RefundLeavers();
                    m["ra_riding"] = c.HeldOn("roulette", RaP);   // 70: still on the spin
                    m["ra_mid"] = File("ra_key");   // 930
                    R.Timer = 0.01;
                    return true;
                }),
                St("roulette: the spin pays", () =>
                {
                    if (R.Phase != "show")
                        return false;
                    m["ra_file"] = File("ra_key");   // 1000 - 70 + 100 (the bug: 1050, the 5's 20 back too)
                    m["rb_file"] = File("rb_key");   // still 1000 (the bug: 1050, a refund and a win)
                    m["ra_left"] = c.HeldOn("roulette", RaP);
                    return true;
                }),
                St("blackjack: two places", () =>
                {
                    if (T.Phase != "bets" || !T.Hands.IsEmpty)
                        return false;
                    RealP(gs, y, BcP, 1000, BjSeats.SeatPos(4) + new Vec3(0, 1.0f, 0));
                    RealP(gs, y, BdP, 1000, BjSeats.SeatPos(5) + new Vec3(0, 1.0f, 0));
                    var r = WL(Bpt(c, BcP, "blackjack", "s4.kC"));   // (BC takes the place, no bet yet: no deal)
                    r.Add(Bpt(c, BdP, "blackjack", "s5.play"));
                    m["bj_play"] = r;
                    SavedP(c, gs, BdP);
                    return true;
                }),
                St("blackjack: one drops before the deal, the other with cards out", () =>
                {
                    m["bj_phase_bd"] = T.Phase;   // bets
                    s["bd_key"] = DropP(gs, BdP);
                    c.RefundLeavers();
                    m["bd_file"] = File("bd_key");   // 1000
                    bool still = false;
                    foreach (var kv in T.Hands)
                        still |= kv.Value.Pid == BdP;
                    m["bd_hand"] = still;   // false: no hand dealt to someone who's gone
                    ((List<object?>)m["bj_play"]!).AddRange(Presses(c, BcP, "blackjack", "s4.k5", "s4.k0", "s4.play"));
                    m["bj_bet"] = c.HeldOn("blackjack", BcP);
                    SavedP(c, gs, BcP);
                    T.Deal();
                    s["bc_key"] = DropP(gs, BcP);
                    c.RefundLeavers();
                    m["bc_riding"] = c.HeldOn("blackjack", BcP);   // the bet: the hand plays out
                    m["bc_mid"] = File("bc_key");
                    foreach (var kv in T.Hands)
                        kv.Value.T = 0.01;   // (stands at once)
                    return true;
                }),
                St("blackjack: the hand pays", () =>
                {
                    if (T.Phase != "show")
                        return false;
                    long want = -1;
                    foreach (var kv in T.Hands)
                        if (kv.Value.Pid == BcP)
                            want = 1000 - kv.Value.Bet + BlackjackRules.Payout(kv.Value.Cards, false, (int)kv.Value.Bet, T.Dealer);
                    m["bc_want"] = want;
                    m["bc_file"] = File("bc_key");
                    m["bc_left"] = c.HeldOn("blackjack", BcP);
                    return true;
                }),
                St("derby: a ticket on every snail, the bell", () =>
                {
                    if (D.Phase != "bets")
                        return false;
                    RealP(gs, y, DeP, 1000, DerbyTable.ConC() + new Vec3(-0.6f, 0.2f, 0));
                    var r = new List<object?>();
                    for (int i = 0; i < 6; i++)
                        r.Add(c.TryBet(DeP, "derby", i.ToString(), 10));
                    m["derby_bets"] = r;
                    SavedP(c, gs, DeP);
                    D.Timer = 0.01;
                    return true;
                }),
                St("derby: a drop mid-race", () =>
                {
                    if (D.Phase != "race")
                        return false;
                    string key = DropP(gs, DeP);
                    s["de_key"] = key;
                    c.RefundLeavers();
                    m["de_riding"] = c.HeldOn("derby", DeP);   // 60
                    // back under a new peer id before the race ends: the 60 riding still counts as theirs (no pity stack, no
                    // daily top-up on top of chips that are on the track); then they drop again
                    int back = DeP + 100;
                    Casino.LabReal.Add(back);
                    gs.Wallets.Wallets[back] = (key, gs.Wallets.Store.Load(key));
                    c.WalletOf(back);
                    m["de_back_held"] = c.HeldTotal(back);   // 60
                    gs.Wallets.Wallets.Remove(back);
                    c.Bank.Left.Remove(back);
                    D.RaceT = 99.0;   // (the finish: next tick)
                    return true;
                }),
                St("derby: the race pays", () =>
                {
                    if (D.Phase != "show")
                        return false;
                    m["de_want"] = 1000L - 60 + 10L * (D.Odds[D.Winner] + 1);
                    m["de_file"] = File("de_key");
                    return true;
                }),
                St("peg drop: a ball, a drop", () =>
                {
                    RealP(gs, y, PfP, 1000, PegdropTable.StandSpot() + new Vec3(0, 1.0f, 0));
                    m["peg_drop"] = P.Drop(PfP, 50);
                    SavedP(c, gs, PfP);
                    s["peg_slot"] = P.Flying.Count > 0 ? P.Flying[P.Flying.Count - 1].Slot : -1;
                    s["pf_key"] = DropP(gs, PfP);
                    c.RefundLeavers();
                    m["pf_riding"] = c.HeldOn("pegdrop", PfP);   // 50: it's in the air
                    return true;
                }),
                St("peg drop: it lands", () =>
                {
                    foreach (var f in P.Flying)
                        if (f.Pid == PfP)
                            return false;
                    int slot = (int)s["peg_slot"]!;
                    m["pf_want"] = slot >= 0 ? 1000L - 50 + 50L * PegdropRules.Pays[slot] : -1L;
                    m["pf_file"] = File("pf_key");
                    return true;
                }),
            };
        }, m => WIs(m["rou_bets"], "", "", "") && (long)m["rb_refunded"]! == 1000 && (long)m["rb_rows"]! == 0 && (long)m["ra_riding"]! == 70
            && (long)m["ra_mid"]! == 930 && (long)m["ra_file"]! == 1030 && (long)m["rb_file"]! == 1000 && (long)m["ra_left"]! == 0
            && AllEmpty(m["bj_play"], 5) && (long)m["bj_bet"]! == 50 && (string)m["bj_phase_bd"]! == "bets" && (long)m["bd_file"]! == 1000 && !(bool)m["bd_hand"]!
            && (long)m["bc_riding"]! == (long)m["bj_bet"]! && (long)m["bc_mid"]! == 1000 - (long)m["bj_bet"]! && (long)m["bc_want"]! > 0
            && (long)m["bc_file"]! == (long)m["bc_want"]! && (long)m["bc_left"]! == 0
            && AllEmpty(m["derby_bets"], 6) && (long)m["de_riding"]! == 60 && (long)m["de_back_held"]! == 60 && (long)m["de_file"]! == (long)m["de_want"]!
            && (string)m["peg_drop"]! == "" && (long)m["pf_riding"]! == 50 && (long)m["pf_want"]! >= 950 && (long)m["pf_file"]! == (long)m["pf_want"]!,
            "bc_file 1050, bc_left 0, bc_mid 950, bc_riding 50, bc_want 1050, bd_file 1000, bd_hand false, bj_bet 50, bj_phase_bd bets, bj_play [\"\" x5], "
            + "de_back_held 60, de_file 980, de_riding 60, de_want 980, derby_bets [\"\" x6], peg_drop \"\", pf_file 1100, pf_riding 50, pf_want 1100, "
            + "ra_file 1030, ra_left 0, ra_mid 930, ra_riding 70, rb_file 1000, rb_refunded 1000, rb_rows 0, rou_bets [\"\",\"\",\"\"], ok (cards / winner / slot by the run)"));

        // ------------------------------------------------------------------ casino_net

        static int TableMsgBytes(string tid, string op, object? arg)
        {
            var w = new NetWriter();
            new CasinoTableMsg { Tid = tid, Op = op, Args = new List<object?> { arg } }.Write(w);
            return w.ToSegment().Count;
        }

        /// <summary>casino_net's busy roulette felt (pass_lab.gd:239-262): 60 stacks; the state message stays small (the stacks
        /// aren't in it) and the packed stacks too; they arrive intact (square, amount, pid); a state message doesn't wipe
        /// them; an empty felt clears them. (Unity sends both reliably; the sizes are the encoded CasinoTableMsg bodies.)</summary>
        [UnityTest]
        public IEnumerator NetFelt() => WingRun("casino_net_felt", 6, (lab, c, gs, y, me) =>
        {
            var m = lab.M;
            var R = c.Roulette;
            var state = typeof(RouletteTable).GetMethod("State", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            List<object?> Wire() => RouletteRules.PackedBets(R.Bets).ConvertAll(x => (object?)(long)x);
            return new List<WStep>
            {
                St("roulette: a busy felt", () =>
                {
                    var sqs = new[] { "red", "black", "n7", "n18", "high" };
                    R.Bets.Clear();
                    for (int k = 0; k < 12; k++)
                        foreach (var q in sqs)
                            R.Bets.Add(new RouletteBet { Pid = 2000 + k, Sq = q, Amt = 100 });
                    var st = state.Invoke(R, null);
                    m["rou_state_bytes"] = (long)TableMsgBytes(R.Id, "_c_state", st);
                    m["rou_bets_bytes"] = (long)TableMsgBytes(R.Id, "_c_bets", Wire());
                    R.OnMsg("_c_bets", new List<object?> { Wire() });
                    bool ok = R.BetRows.Count == 60;
                    for (int i = 0; i < Math.Min(60, R.BetRows.Count); i++)
                    {
                        var row = R.BetRows[i];
                        var b = R.Bets[i];
                        ok = ok && row.Sq == b.Sq && row.Amt == b.Amt && row.Pid == b.Pid;
                    }
                    m["rou_rows_ok"] = ok;
                    R.OnMsg("_c_state", new List<object?> { state.Invoke(R, null) });
                    m["rou_rows_kept"] = (long)R.BetRows.Count;   // 60: a state message doesn't wipe them
                    R.Bets.Clear();
                    R.OnMsg("_c_bets", new List<object?> { Wire() });
                    m["rou_rows_cleared"] = (long)R.BetRows.Count;
                    return true;
                }),
            };
        }, m => (long)m["rou_state_bytes"]! < 400 && (long)m["rou_bets_bytes"]! < 1300 && (bool)m["rou_rows_ok"]! && (long)m["rou_rows_kept"]! == 60
            && (long)m["rou_rows_cleared"]! == 0,
            "rou_state_bytes 100, rou_bets_bytes 736 (var_to_bytes), rou_rows_ok, rou_rows_kept 60, rou_rows_cleared 0 (wheel_rest / wheel_join_t: SpinLateJoiner), ok");
    }
}
