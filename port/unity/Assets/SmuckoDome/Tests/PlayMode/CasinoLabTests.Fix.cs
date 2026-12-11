using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using SmuckoDome.App;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Poker;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using UnityEngine.TestTools;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using BalloonTable = SmuckoDome.App.Lobby.BalloonTable;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// The 2026-12-03 casino bug pass (scripts/lobby/casino/fix_lab.gd): casino_gone (chips of someone who leaves or drops are
    /// never lost or paid twice), casino_quiet (no screen text lines in the casino) and casino_fair (the odds can't be beaten).
    /// Step lists as fix_lab.gd's (WingRun). A player who "drops" has a real wallet (Session.Wallets + a wallet file, as
    /// fix_lab.gd _real) and goes the way a disconnect does (the wallet entry gone, the body despawned: fix_lab.gd _drop).
    /// </summary>
    public partial class CasinoLabTests
    {
        const int GoneP = 905, LateP = 906, GapP = 907, DanP = 921;

        /// <summary>The wallet files the labs' real players wrote (deleted when the lab ends).</summary>
        static readonly List<string> RealFiles = new List<string>();

        /// <summary>fix_lab.gd _real: a player with a real (server) wallet the lab can make drop: a Session.Wallets entry and a
        /// body (Casino.LabReal: not a bot, though no real connection).</summary>
        /// (Its key must not start with "lab": those are the lab-only accounts, never saved.)
        static PlayerBody RealP(GameSession gs, LobbyMode y, int pid, long chips, Vec3 at)
        {
            var w = new Wallet { Chips = chips, Earned = 10, Name = "Gone" + pid };
            string key = "realgone" + pid + "_" + DateTime.UtcNow.Ticks;
            Casino.LabReal.Add(pid);
            gs.Wallets.Wallets[pid] = (key, w);
            RealFiles.Add(Path.Combine(gs.Wallets.Platform.Root, "wallets" + gs.Wallets.Store.LabTag(), key + ".json"));
            var p = Dummy(gs, pid, at)!;
            y.Respawn(p, at);
            return p;
        }

        /// <summary>fix_lab.gd _drop: what the server does on a disconnect (the wallet entry erased, the body despawned).</summary>
        static string DropP(GameSession gs, int pid)
        {
            string key = gs.Wallets.Wallets[pid].Key;
            gs.Wallets.Wallets.Remove(pid);
            if (gs.PlayersByPeer.TryGetValue(pid, out var p) && p != null)
                gs.Despawn(p.Eid);
            gs.Inputs.Remove(pid);
            return key;
        }

        /// <summary>fix_lab.gd _file_chips: what their wallet file says now.</summary>
        static long FileChips(GameSession gs, string key) => gs.Wallets.Store.Load(key).Chips;

        /// <summary>Presses by any player (rate reset first).</summary>
        static List<object?> Presses(Casino c, int pid, string tid, params string[] bids)
        {
            var o = new List<object?>();
            foreach (var b in bids)
                o.Add(Bpt(c, pid, tid, b));
            return o;
        }

        static bool AllEmpty(object? l, int n) => l is List<object?> x && x.Count == n && x.TrueForAll(v => (v as string) == "");

        /// <summary>The real players' keys and files go when the lab ends (Store.Keys is static: a pid with a key never gets lab
        /// chips in a later lab).</summary>
        static IEnumerator WithReal(IEnumerator inner)
        {
            try
            {
                while (inner.MoveNext())
                    yield return inner.Current;
            }
            finally
            {
                foreach (var pid in Casino.LabReal)
                    Store.Keys.Remove(pid);
                Casino.LabReal.Clear();
                foreach (var f in RealFiles)
                    try { File.Delete(f); } catch (Exception) { }
                RealFiles.Clear();
            }
        }

        // ------------------------------------------------------------------ casino_gone

        /// <summary>casino_gone (fix_lab.gd:221-363): a Rec Room CROSS round cashes out its multiplier when its player drops (it
        /// gave back only the stake), so does BALLOON POP; a result that lands after the leaver refund pays only what's still
        /// owed; a refund in the gap before it lands in their file; an all-in poker player who walks off still gets the pot
        /// they win; and the lab ends with a live round (the teardown cashes it up, no error).</summary>
        [UnityTest]
        public IEnumerator Gone() => WithReal(WingRun("casino_gone", 70, (lab, c, gs, y, me) =>
        {
            var m = lab.M;
            var s = new Dictionary<string, object?>();
            var X = (CrossTable)c.Tables["cross"];
            var B = (BalloonTable)c.Tables["balloon"];
            var P = c.Poker;
            var T = P.T;
            return new List<WStep>
            {
                St("cross: play and step", () =>
                {
                    RealP(gs, y, GoneP, 1000, X.StandPos());
                    return true;
                }, 0.4),
                St("cross: drop at x1.05", () =>
                {
                    var r = Presses(c, GoneP, "cross", "kC", "k2", "k0", "play");
                    X.Force.Clear();
                    X.Force.Add(false);
                    r.Add(Bpt(c, GoneP, "cross", "step"));
                    m["cross_presses"] = r;
                    m["cross_mult"] = X.Rnd != null ? WSnap(X.Rnd.Mult, 0.0001) : 0.0;
                    m["cross_held"] = c.HeldOn("cross", GoneP);
                    s["cross_key"] = DropP(gs, GoneP);
                    return true;
                }, 1.2),
                St("cross: in the file", () =>
                {
                    m["cross_file"] = FileChips(gs, (string)s["cross_key"]!);   // 1000 - 20 + floor(20 x 1.05)
                    m["cross_escrow"] = c.HeldOn("cross", GoneP);
                    return true;
                }),
                St("balloon: bet", () =>
                {
                    RealP(gs, y, GoneP + 10, 1000, BalloonTable.StandPos(3));
                    return true;
                }, 0.4),
                St("balloon: up", () =>
                {
                    if (!s.ContainsKey("bal_presses"))
                    {
                        s["bal_presses"] = Presses(c, GoneP + 10, "balloon", "s3.kC", "s3.k4", "s3.k0", "s3.play");
                        B.S.ForcePop = 50.0;
                        B.Timer = 0.01;
                    }
                    if (B.S.Phase != "up" || BalloonRules.MultAt(B.S.TUp) < 1.5)
                        return false;
                    m["bal_presses"] = s["bal_presses"];
                    s["bal_mult"] = BalloonRules.MultAt(B.S.TUp);
                    s["bal_key"] = DropP(gs, GoneP + 10);   // drops at about x1.5: cashed out then, not just the stake back
                    return true;
                }, 1.2),
                St("balloon: in the file", () =>
                {
                    long got = FileChips(gs, (string)s["bal_key"]!);
                    m["bal_file"] = got;
                    long lo = 1000 - 40 + (long)Math.Floor(40 * (double)s["bal_mult"]!);
                    m["bal_ok"] = got >= lo && got <= lo + 2;   // (it cashes out on the next tick: a hair more)
                    B.S.ForcePop = 1.01;
                    return true;
                }),
                St("late result", () =>
                {
                    RealP(gs, y, LateP, 1000, L.At(new Vec3(-2.0f, 1.0f, 4.4f)));
                    var w = c.WalletOf(LateP)!;   // (the casino knows their wallet now)
                    w.Chips = 950;
                    if (!c.Escrow.Has("roulette"))
                        c.Escrow["roulette"] = new GdDict<long, long>();
                    c.Escrow["roulette"][LateP] = 50;
                    string key = DropP(gs, LateP);
                    c.RefundLeavers();   // (the leaver refund runs first: 50 back, file 1000)
                    m["late_refunded"] = FileChips(gs, key);
                    c.Settle("roulette", LateP, 50, 100);   // then the spin they bet on comes in: a 1:1 win
                    m["late_file"] = FileChips(gs, key);   // 950 + 100: the refund + the 50 still owed
                    c.Settle("roulette", LateP, 50, 0);   // (a second, losing bet on the same spin: owes nothing)
                    m["late_file2"] = FileChips(gs, key);
                    return true;
                }),
                St("refund in the gap", () =>
                {
                    RealP(gs, y, GapP, 1000, L.At(new Vec3(-2.0f, 1.0f, 5.4f)));
                    var w = c.WalletOf(GapP)!;
                    w.Chips = 900;
                    if (!c.Escrow.Has("pegdrop"))
                        c.Escrow["pegdrop"] = new GdDict<long, long>();
                    c.Escrow["pegdrop"][GapP] = 100;
                    string key = DropP(gs, GapP);
                    c.Refund("pegdrop", GapP);   // (pegdrop.gd: a ball that lands after its owner left the server)
                    c.RefundLeavers();
                    m["gap_file"] = FileChips(gs, key);
                    return true;
                }),
                St("poker: sit down", () =>
                {
                    y.Respawn(me, HoldemTable.SeatPos(0) + new Vec3(0, 1.0f, 0));
                    Dummy(gs, DanP, HoldemTable.SeatPos(2) + new Vec3(0, 1.0f, 0));
                    foreach (var pid in new[] { 1, DanP })
                    {
                        var w = c.WalletOf(pid)!;
                        w.Chips = 2000;
                        w.Earned = 10;
                    }
                    return true;
                }, 0.4),
                St("poker: buy in", () =>
                {
                    var r = Presses(c, 1, "poker", "s0.kC", "s0.k5", "s0.k0", "s0.k0", "s0.buyin");
                    r.AddRange(Presses(c, DanP, "poker", "s2.kC", "s2.k5", "s2.k0", "s2.k0", "s2.buyin"));
                    m["pk_buy"] = r;
                    s["pk_total"] = c.ChipsOf(1) + c.ChipsOf(DanP) + T.TableChips();
                    P.RigHoles = new GdDict<int, List<int>> { [0] = Cards.ParseList("2c 7d"), [2] = Cards.ParseList("As Ah") };
                    P.RigBoard = Cards.ParseList("Ac Kh 9h 4s 3c");
                    return true;
                }),
                St("poker: Dan all in, walks off", () =>
                {
                    if (T.Stage != "bet" || T.Actor < 0)
                        return false;
                    int who = T.Actor == 0 ? 1 : DanP;
                    if (who == DanP && !s.ContainsKey("dan_allin"))
                    {
                        s["dan_allin"] = Bpt(c, DanP, "poker", "s2.allin");
                        y.Respawn(gs.PlayersByPeer[DanP], L.At(new Vec3(-4.0f, 1.0f, 12.0f)));   // walks off, all in
                        return false;
                    }
                    if (who == 1)
                    {
                        var o = T.OptionsFor(0);
                        Bpt(c, 1, "poker", o.Call > 0 ? "s0.call" : "s0.check");
                        if (s.ContainsKey("dan_allin"))
                            return true;
                    }
                    return false;
                }),
                St("poker: the hand plays out", () =>
                {
                    if (T.Stage != "show")
                        return false;
                    m["pk_dan_allin"] = s["dan_allin"];
                    m["pk_dan_place"] = T.Occ[2] == null;
                    m["pk_dan_chips"] = c.ChipsOf(DanP);   // 2000 - 500 + the 1,000 pot
                    m["pk_away_paid"] = T.St.AwayPaid;
                    m["pk_conserved"] = c.ChipsOf(1) + c.ChipsOf(DanP) + T.TableChips() == (long)s["pk_total"]!;
                    return true;
                }, 0.5),
                St("a live round at the quit", () =>   // (the lab quits with it live: the casino's teardown cashes it up)
                {
                    if (!s.ContainsKey("quit_at"))
                    {
                        s["quit_at"] = true;
                        y.Respawn(me, X.StandPos());
                        return false;
                    }
                    if ((double)m["_since"]! < 0.4)
                        return false;
                    X.Force.Clear();
                    X.Force.Add(false);
                    if (c.ChipsOf(1) < 20)
                        c.WalletOf(1)!.Chips = 1000;
                    Presses(c, 1, "cross", "kC", "k2", "k0", "play", "step");
                    m["quit_round_live"] = X.Rnd != null;
                    return true;
                }),
            };
        }, m => AllEmpty(m["cross_presses"], 5) && Math.Abs((double)m["cross_mult"]! - 1.0555) < 0.001 && (long)m["cross_held"]! == 20
            && (long)m["cross_file"]! == 1001 && (long)m["cross_escrow"]! == 0 && AllEmpty(m["bal_presses"], 4) && (bool)m["bal_ok"]!
            && (long)m["late_refunded"]! == 1000 && (long)m["late_file"]! == 1050 && (long)m["late_file2"]! == 1050 && (long)m["gap_file"]! == 1000
            && AllEmpty(m["pk_buy"], 10) && (string)m["pk_dan_allin"]! == "" && (bool)m["pk_dan_place"]! && (long)m["pk_dan_chips"]! == 2500
            && (long)m["pk_away_paid"]! == 1000 && (bool)m["pk_conserved"]! && (bool)m["quit_round_live"]!,
            "bal_file 1020, bal_ok, bal_presses [\"\" x4], cross_escrow 0, cross_file 1001, cross_held 20, cross_mult 1.06 (1.0555), "
            + "cross_presses [\"\" x5], gap_file 1000, late_file 1050, late_file2 1050, late_refunded 1000, pk_away_paid 1000, pk_buy [\"\" x10], "
            + "pk_conserved, pk_dan_allin \"\", pk_dan_chips 2500, pk_dan_place, quit_round_live, ok"));

        // ------------------------------------------------------------------ casino_quiet

        /// <summary>casino_quiet (fix_lab.gd:368-404): no screen text lines in the casino. No casino source calls Note() /
        /// Announce() (App/Casino/*.cs, as fix_lab.gd scans casino/*.gd); the daily stack, Grandma's pity chips, TIPSY, SING!
        /// and a big-win callout pop up in the room or go on the High Rollers board; no announce reaches the screen.</summary>
        [UnityTest]
        public IEnumerator Quiet() => WingRun("casino_quiet", 15, (lab, c, gs, y, me) =>
        {
            var m = lab.M;
            var anns = new List<string>();
            return new List<WStep>
            {
                St("sources", () =>
                {
                    var bad = new List<object?>();
                    var dir = Path.Combine(UnityEngine.Application.dataPath, "SmuckoDome", "App", "Casino");
                    var re = new System.Text.RegularExpressions.Regex(@"\bNote\(|\bAnnounce(To)?\(");
                    foreach (var f in Directory.GetFiles(dir, "*.cs"))
                    {
                        var lines = File.ReadAllLines(f);
                        for (int k = 0; k < lines.Length; k++)
                        {
                            string ln = lines[k].Trim();
                            if (ln.StartsWith("//", StringComparison.Ordinal))
                                continue;
                            if (re.IsMatch(ln))
                                bad.Add(Path.GetFileName(f) + ":" + (k + 1));
                        }
                    }
                    m["text_calls"] = bad;
                    m["sources_n"] = (long)Directory.GetFiles(dir, "*.cs").Length;
                    gs.Announced += (t, big) => anns.Add(t);
                    c.PopsSent.Clear();
                    return true;
                }),
                St("daily stack and pity", () =>
                {
                    var w = c.WalletOf(1)!;
                    w.Chips = 200;
                    w.ChipsDay = "";
                    w.Earned = 10;
                    c.Welcome(1);
                    m["topped_up"] = w.Chips;
                    w.Chips = 0;
                    w.PityT = 0;
                    c.PityCheck(1);
                    m["pity"] = w.Chips;
                    c.Bar.AddBuzz(1, 25.0);   // TIPSY
                    y.Respawn(me, L.At(CasinoRoom.Stage + new Vec3(0, 1.0f, 0)));   // SING!
                    c.CalloutNow("Lab won 9,999 on the slots (50x)!");
                    return true;
                }, 1.0),
                St("popped, not printed", () =>
                {
                    m["pops"] = c.PopsSent.ConvertAll(x => (object?)x.Text);
                    m["ann"] = string.Join("|", anns);
                    m["board"] = c.BoardText;
                    m["prompt_on_stage"] = c.Prompt(me);
                    return true;
                }),
            };
        }, m =>
        {
            var said = (List<object?>)m["pops"]!;
            return ((List<object?>)m["text_calls"]!).Count == 0 && (long)m["sources_n"]! > 10 && (string)m["ann"]! == "" && (long)m["topped_up"]! == 1000
                && (long)m["pity"]! == 100 && !said.Contains("+800 CHIPS") && said.Contains("GRANDMA") && said.Contains("TIPSY") && said.Contains("SING!")
                && ((string)m["board"]!).StartsWith("JUST NOW\nLab won 9,999", StringComparison.Ordinal) && (string)m["prompt_on_stage"]! == "";
        }, "ann \"\", board \"JUST NOW\\nLab won 9,999 on the slots (50x)!\\n\\nHIGH ROLLERS...\", pity 100, pops [GRANDMA,TIPSY,SING!], prompt_on_stage \"\", "
            + "text_calls [], topped_up 1000, ok");
    }
}
