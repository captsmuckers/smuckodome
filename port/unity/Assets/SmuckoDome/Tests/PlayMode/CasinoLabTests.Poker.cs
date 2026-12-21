using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Poker;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using UnityEngine.TestTools;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec3 = System.Numerics.Vector3;
using Pk = SmuckoDome.Core.Casino.PokerTable;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>casino_poker (scripts/lobby/casino/poker_lab.gd, P4-CAS-37): the drop-in poker table played only with its
    /// buttons by the host and two lab-only players, with rigged cards so every result is known: buy-ins (alone = WAITING
    /// FOR PLAYERS, under the minimum refused, MIN, someone else's place refused), hand 1 (blinds, legal buttons, a raise
    /// under the minimum refused, raise to 60, calls and checks to a THREE OF A KIND showdown), hand 2 (a short all-in: a
    /// side pot), hand 3 (time outs, then a player walks away mid-hand: folded, stack back), hand 4 (two time outs sit you
    /// out), hand 5 (CASH OUT mid-hand); every chip accounted for, no hole card in a public message, each player's hole
    /// cards to them only. Godot headless --fixed-fps 60 numbers in the PCLAB line. The machine camera's asserts
    /// (h1_cam, cam_released) are the PC's CasinoNetTests.Camera.</summary>
    public partial class CasinoLabTests
    {
        const int D1 = 911, D2 = 912;

        static string Pp(Casino c, int pid, string bid)
        {
            c.Btn.LabResetRate(pid);
            return c.Btn.Use(pid, "poker", bid);
        }

        static List<object?> Ls(params object?[] a) => new List<object?>(a);

        [UnityTest]
        public IEnumerator Poker()
        {
            int k = 0;
            double tt = 0, clock = 0;
            long total0 = 0;
            var owners = new Dictionary<string, long>();
            var x = new Dictionary<string, long>();
            List<(string Name, Func<bool> F)>? steps = null;
            return Run("casino_poker", 90, (lab, gs, y, me) =>
            {
                var c = y.Casino;
                if (c == null || lab.T < 0.2)
                    return;
                var P = c.Poker;
                var T = P.T;
                var m = lab.M;
                long Wallet(int pid) => c.ChipsOf(pid);
                long Total() => Wallet(1) + Wallet(D1) + Wallet(D2) + T.TableChips();
                List<object?> Stacks() => Ls(T.Occ[0]?.Stack ?? -1, T.Occ[2]?.Stack ?? -1, T.Occ[4]?.Stack ?? -1);
                List<object?> Presses(int pid, params string[] bids)
                {
                    var o = new List<object?>();
                    foreach (var b in bids)
                        o.Add(Pp(c, pid, b));
                    return o;
                }
                string ActFor(string kind)
                {
                    int who = T.Actor switch { 0 => 1, 2 => D1, 4 => D2, _ => 0 };
                    return who == 0 ? "nobody" : Pp(c, who, "s" + T.Actor + "." + kind);
                }
                string Led(int i) => P.Kps[i].Status;
                List<object?> Won() { var o = new List<object?>(); if (T.Result != null) foreach (var w in T.Result.Won) o.Add(Ls((long)w.Place, w.Net)); return o; }
                steps ??= new List<(string, Func<bool>)>
                {
                    ("setup", () =>
                    {
                        foreach (var (pid, i) in new[] { (1, 0), (D1, 2), (D2, 4) })
                        {
                            var at = HoldemTable.SeatPos(i) + new Vec3(0, 1.0f, 0);
                            if (pid == 1)
                                y.Respawn(me, at);
                            else
                                Dummy(gs, pid, at);
                            var w = c.WalletOf(pid)!;
                            w.Chips = 2000;
                            w.Earned = 10;
                        }
                        P.Audit = new List<(int, SmuckoDome.Core.Net.INetMessage, int)>();
                        return true;
                    }),
                    ("settle", () =>
                    {
                        if (tt < 0.4)
                            return false;
                        total0 = Total();
                        m["total_before"] = total0;
                        return true;
                    }),
                    ("buy in alone", () =>
                    {
                        m["early_call"] = Pp(c, 1, "s0.call");
                        m["buy_presses"] = Presses(1, "s0.kC", "s0.k5", "s0.k0", "s0.k0", "s0.buyin");
                        m["buy_alone"] = Ls(T.Occ[0]?.Stack ?? 0, c.HeldOn("poker", 1), Wallet(1));
                        return true;
                    }),
                    ("waiting", () =>
                    {
                        if (tt < 0.3)
                            return false;
                        m["waiting"] = Ls(T.Stage, Led(0), P.ButtonLit("s0.buyin"), P.ButtonLit("s0.cashout"));
                        return true;
                    }),
                    ("others buy in", () =>
                    {
                        m["d1_buy"] = Pp(c, D1, "s2.buyin");
                        Presses(D2, "s4.kC", "s4.k5", "s4.k0");
                        m["d2_low"] = Ls(Pp(c, D2, "s4.buyin"), T.Occ[4] == null);
                        m["d2_min"] = Presses(D2, "s4.xmin", "s4.buyin");
                        m["d2_other_place"] = Ls(Pp(c, D2, "s2.cashout"), Pp(c, D1, "s0.cashout"));
                        m["stacks_in"] = Stacks();
                        P.RigHoles = new GdDict<int, List<int>> { [0] = Cards.ParseList("As Ah"), [2] = Cards.ParseList("Ks Kd"), [4] = Cards.ParseList("2c 7d") };
                        P.RigBoard = Cards.ParseList("Ac Kh 7h 2s 9c");
                        return true;
                    }),
                    ("hand 1 dealt", () =>
                    {
                        if (T.Stage != "bet" || T.HandNo != 1)
                            return false;
                        m["h1_deal"] = Ls((long)T.Dealer, (long)T.Actor, T.Hs[2].Bet, T.Hs[4].Bet);
                        m["h1_enabled"] = Ls(T.ButtonEnabled(1, "s0.fold"), T.ButtonEnabled(1, "s0.check"), T.ButtonEnabled(1, "s0.call"), T.ButtonEnabled(1, "s0.raise"), T.ButtonEnabled(1, "s0.allin"));
                        m["h1_not_your_turn"] = Pp(c, D1, "s2.call");
                        return true;
                    }),
                    ("hand 1 raise", () =>
                    {
                        if (tt < 0.1)
                            return false;
                        m["h1_lit"] = Ls(P.ButtonLit("s0.fold"), P.ButtonLit("s0.check"), P.ButtonLit("s0.call"), P.ButtonLit("s0.raise"), P.ButtonLit("s0.allin"), P.ButtonLit("s0.buyin"));
                        m["h1_led"] = Led(0);
                        Presses(1, "s0.k3", "s0.k0");
                        m["h1_small_raise"] = Ls(Pp(c, 1, "s0.raise"), (long)T.Actor, T.CurBet);
                        Presses(1, "s0.kC", "s0.k6", "s0.k0");
                        Pp(c, 1, "s0.raise");
                        m["h1_raised"] = Ls(T.CurBet, T.MinRaise, (long)T.Actor);
                        return true;
                    }),
                    ("hand 1 calls and checks", () =>
                    {
                        if (T.Stage == "show")
                            return true;
                        if (T.Stage == "bet" && T.Actor >= 0)
                        {
                            if (T.Board.Count == 3 && !m.ContainsKey("h1_flop"))
                                m["h1_flop"] = Ls((long)T.Actor, T.ButtonEnabled(D1, "s2.check"), T.ButtonEnabled(D1, "s2.call"), T.PotTotal());
                            ActFor(T.OptionsFor(T.Actor).Call > 0 ? "call" : "check");
                        }
                        return false;
                    }),
                    ("hand 1 showdown", () =>
                    {
                        if (tt < 0.1)
                            return false;
                        var shown = new List<object?>();
                        foreach (var row in (List<object?>)T.State()["s"]!)
                            shown.Add((Convert.ToInt64(((List<object?>)row!)[4]) & Pk.FShown) != 0);
                        m["h1"] = new GdDict<string, object?> { ["name"] = T.Result?.Name ?? "", ["won"] = Won(), ["stacks"] = Stacks(), ["shown"] = shown, ["plaque"] = P.Plaque, ["led"] = Led(0) };
                        m["h1_conserved"] = Total() == total0;
                        T.StageT = Math.Min(T.StageT, 0.3);
                        P.RigHoles = new GdDict<int, List<int>> { [0] = Cards.ParseList("Js Jh"), [2] = Cards.ParseList("3c 4d"), [4] = Cards.ParseList("Qs Qh") };
                        P.RigBoard = Cards.ParseList("Qd Jd 8c 5s 2h");
                        return true;
                    }),
                    ("hand 2: a side pot", () =>
                    {
                        if (T.Stage == "show" && T.HandNo == 2)
                            return true;
                        if (T.Stage != "bet" || T.HandNo != 2 || T.Actor < 0)
                            return false;
                        if (!m.ContainsKey("h2_deal"))
                            m["h2_deal"] = Ls((long)T.Dealer, (long)T.Actor);
                        if (T.Board.Count == 0)
                        {
                            switch (T.Actor)
                            {
                                case 2:
                                    Presses(D1, "s2.kC", "s2.k4", "s2.k0", "s2.k0");
                                    m["h2_raise"] = Pp(c, D1, "s2.raise");
                                    break;
                                case 4:
                                    m["h2_short_raise_lit"] = T.ButtonEnabled(D2, "s4.raise");
                                    m["h2_allin"] = Pp(c, D2, "s4.allin");
                                    break;
                                case 0:
                                    m["h2_call"] = Pp(c, 1, "s0.call");
                                    var pots = Cards.BuildPots(new GdDict<int, long> { [0] = T.Hs[0].Tot, [2] = T.Hs[2].Tot, [4] = T.Hs[4].Tot }, new List<int>());
                                    m["h2_pots"] = (long)pots.Count;
                                    break;
                            }
                        }
                        else
                            ActFor("check");
                        return false;
                    }),
                    ("hand 2 showdown", () =>
                    {
                        m["h2"] = new GdDict<string, object?> { ["name"] = T.Result?.Name ?? "", ["won"] = Won(), ["stacks"] = Stacks(), ["side_pots"] = T.St.SidePots };
                        m["h2_conserved"] = Total() == total0;
                        T.StageT = Math.Min(T.StageT, 0.3);
                        return true;
                    }),
                    ("hand 3: time outs", () =>
                    {
                        if (T.Stage != "bet" || T.HandNo != 3 || T.Actor < 0)
                            return false;
                        if (!m.ContainsKey("h3_deal"))
                            m["h3_deal"] = Ls((long)T.Dealer, (long)T.Actor);
                        if (T.Board.Count == 0)
                        {
                            if (T.Actor == 4 || T.Actor == 2)
                                T.ActT = Math.Min(T.ActT, 0.05);   // (the clock runs out)
                            else if (T.Actor == 0)
                                Pp(c, 1, "s0.call");
                            return false;
                        }
                        m["h3_timeouts"] = Ls(T.Hs[4].Fold, T.Occ[4]!.To, T.Occ[2]!.To, T.Hs[2].Fold, T.St.Timeouts);
                        x["d1_stack"] = T.Occ[2]!.Stack;
                        x["d1_wallet"] = Wallet(D1);
                        gs.PlayersByPeer[D1].Position = L.At(new Vec3(-7.0f, 1.0f, -3.0f));   // walks away mid-hand
                        return true;
                    }),
                    ("walked away", () =>
                    {
                        if (tt < 0.2)
                            return false;
                        m["walk_away"] = new GdDict<string, object?> { ["seat_free"] = T.Occ[2] == null, ["folded"] = T.Hs[2].Fold || T.Stage != "bet",
                            ["paid_back"] = Wallet(D1) - x["d1_wallet"], ["stack"] = x["d1_stack"], ["escrow"] = c.HeldOn("poker", D1), ["stage"] = T.Stage };
                        m["h3_conserved"] = Total() == total0;
                        T.StageT = Math.Min(T.StageT, 0.3);
                        return true;
                    }),
                    ("hand 4: sitting out", () =>
                    {
                        if (T.HandNo == 4 && T.Stage == "wait")
                            return true;
                        if (T.Stage != "bet" || T.HandNo != 4 || T.Actor < 0)
                        {
                            if (T.Stage == "show")
                                T.StageT = Math.Min(T.StageT, 0.3);
                            return false;
                        }
                        if (T.Actor == 4)
                            T.ActT = Math.Min(T.ActT, 0.05);
                        else
                            ActFor(T.OptionsFor(T.Actor).Call > 0 ? "call" : "check");
                        return false;
                    }),
                    ("waiting again", () =>
                    {
                        if (tt < 0.2)
                            return false;
                        m["sat_out"] = new GdDict<string, object?> { ["out"] = T.Occ[4]?.Out ?? false, ["stage"] = T.Stage, ["my_led"] = Led(0), ["their_led"] = Led(4) };
                        m["back_press"] = Pp(c, D2, "s4.k1");
                        return true;
                    }),
                    ("hand 5: cash out mid-hand", () =>
                    {
                        if (T.Stage != "bet" || T.HandNo != 5)
                            return false;
                        x["p1_stack"] = T.Occ[0]!.Stack;
                        x["p1_wallet"] = Wallet(1);
                        m["cashout_press"] = Pp(c, 1, "s0.cashout");
                        m["cashout"] = new GdDict<string, object?> { ["seat_free"] = T.Occ[0] == null, ["paid_back"] = Wallet(1) - x["p1_wallet"], ["stack"] = x["p1_stack"], ["stage"] = T.Stage };
                        return true;
                    }),
                    ("last one leaves", () =>
                    {
                        if (tt < 0.3)
                            return false;
                        gs.PlayersByPeer[D2].Position = L.At(new Vec3(-7.0f, 1.0f, -1.5f));
                        y.Respawn(me, L.At(new Vec3(-5.0f, 1.0f, 0.0f)));
                        return true;
                    }),
                    ("final", () =>
                    {
                        if (tt < 0.6)
                            return false;
                        Final();
                        return true;
                    }),
                };

                void Final()
                {
                    long leaks = 0, shownEarly = 0, holeMsgs = 0, bc = 0, nb = 0;
                    bool holesOk = true;
                    var mine = new Dictionary<int, long>();
                    foreach (var (to, msg, n) in P.Audit!)
                    {
                        if (to == -1)
                        {
                            bc += n;
                            nb++;
                        }
                        else
                            mine[to] = mine.GetValueOrDefault(to) + n;
                        if (msg is PkStateWire sw)
                        {
                            var s = Pk.Unpack(sw.A);
                            foreach (var rowo in (List<object?>)s["s"]!)
                            {
                                var row = (List<object?>)rowo!;
                                long fl = Convert.ToInt64(row[4]);
                                if ((fl & Pk.FShown) != 0)
                                {
                                    if ((string)s["ph"]! != "show" && (string)s["ph"]! != "runout")
                                        shownEarly++;
                                }
                                else
                                    foreach (var cd in (List<int>)row[6]!)
                                        if (cd != -1)
                                            leaks++;
                            }
                        }
                        else if (msg is PkHoleMsg hm)
                        {
                            holeMsgs++;
                            if (to == -1 || owners.GetValueOrDefault(hm.H + "/" + hm.I, -2) != to)
                                holesOk = false;
                        }
                    }
                    long top = 0;
                    foreach (var v in mine.Values)
                        top = Math.Max(top, v);
                    m["noleak"] = new GdDict<string, object?> { ["messages"] = (long)P.Audit.Count, ["leaks"] = leaks, ["shown_early"] = shownEarly, ["hole_msgs"] = holeMsgs, ["holes_to_owner_only"] = holesOk };
                    m["bytes_per_s"] = Math.Round((bc + top) / Math.Max(clock, 0.1), 1);
                    m["bytes"] = new GdDict<string, object?> { ["broadcast"] = bc, ["messages"] = nb, ["per_message"] = bc / Math.Max(1, nb), ["most_to_one"] = top, ["secs"] = Math.Round(clock, 1), ["hands"] = T.HandNo };
                    m["total_after"] = Total();
                    m["table_empty"] = Ls(T.TableChips(), c.HeldOn("poker", 1), c.HeldOn("poker", D1), c.HeldOn("poker", D2));
                    m["stats"] = new GdDict<string, object?> { ["buyins"] = T.St.Buyins, ["cashouts"] = T.St.Cashouts, ["hands"] = T.St.Hands, ["showdowns"] = T.St.Showdowns, ["side_pots"] = T.St.SidePots, ["timeouts"] = T.St.Timeouts };
                    var why = new List<object?>();
                    void Chk(bool ok, string w) { if (!ok) why.Add(w); }
                    string J(object? o) => GdJson.Stringify(o);
                    Chk((string)m["early_call"]! == "disabled" && J(m["buy_presses"]) == "[\"\",\"\",\"\",\"\",\"\"]" && J(m["buy_alone"]) == "[500,500,1500]", "buy in");
                    Chk(J(m["waiting"]) == J(Ls("wait", "WAITING FOR\nPLAYERS", false, true)), "waiting");
                    Chk((string)m["d1_buy"]! == "" && J(m["d2_low"]) == "[\"\",true]" && J(m["d2_min"]) == "[\"\",\"\"]" && !((List<object?>)m["d2_other_place"]!).Contains(""), "others buy in");
                    Chk(J(m["stacks_in"]) == "[500,1000,200]", "stacks in");
                    Chk(J(m["h1_deal"]) == "[0,0,10,20]" && J(m["h1_enabled"]) == "[true,false,true,true,true]" && (string)m["h1_not_your_turn"]! == "disabled", "hand 1 deal");
                    Chk(J(m["h1_lit"]) == "[true,false,true,true,true,false]" && ((string)m["h1_led"]!).StartsWith("YOUR TURN", StringComparison.Ordinal) && ((string)m["h1_led"]!).EndsWith("RAISE TO 40", StringComparison.Ordinal), "hand 1 lit / led");
                    Chk(J(m["h1_small_raise"]) == "[\"\",0,20]" && J(m["h1_raised"]) == "[60,40,2]", "hand 1 raise");
                    Chk(m.ContainsKey("h1_flop") && J(((List<object?>)m["h1_flop"]!).GetRange(0, 3)) == "[2,true,false]", "hand 1 flop");
                    var h1 = (GdDict<string, object?>)m["h1"]!;
                    Chk((string)h1["name"]! == "THREE OF A KIND" && J(h1["won"]) == "[[0,120]]" && J(h1["stacks"]) == "[620,940,140]"
                        && J(h1["shown"]) == "[true,false,true,false,true,false]" && (string)h1["plaque"]! == "THREE OF A KIND" && ((string)h1["led"]!).StartsWith("WIN +120", StringComparison.Ordinal) && (bool)m["h1_conserved"]!, "hand 1 showdown");
                    var h2 = (GdDict<string, object?>)m["h2"]!;
                    Chk(J(m.GetValueOrDefault("h2_deal")) == "[2,2]" && (string?)m.GetValueOrDefault("h2_raise") == "" && m.GetValueOrDefault("h2_short_raise_lit") is false && (string?)m.GetValueOrDefault("h2_allin") == ""
                        && (string?)m.GetValueOrDefault("h2_call") == "" && m.GetValueOrDefault("h2_pots") is long np && np == 2 && J(h2["stacks"]) == "[740,540,420]" && Convert.ToInt64(h2["side_pots"]) >= 1 && (bool)m["h2_conserved"]!, "hand 2 side pot");
                    Chk(J(m.GetValueOrDefault("h3_deal")) == "[4,4]" && J(m.GetValueOrDefault("h3_timeouts")) == "[true,1,1,false,2]", "hand 3 time outs");
                    var wa = (GdDict<string, object?>)m["walk_away"]!;
                    Chk((bool)wa["seat_free"]! && (bool)wa["folded"]! && Convert.ToInt64(wa["paid_back"]) == Convert.ToInt64(wa["stack"]) && Convert.ToInt64(wa["stack"]) == 520 && Convert.ToInt64(wa["escrow"]) == 0 && (bool)m["h3_conserved"]!, "walk away");
                    var so = (GdDict<string, object?>)m["sat_out"]!;
                    Chk((bool)so["out"]! && (string)so["stage"]! == "wait" && (string)so["my_led"]! == "WAITING FOR\nPLAYERS" && ((string)so["their_led"]!).EndsWith("AWAY", StringComparison.Ordinal) && (string)m["back_press"]! == "", "sitting out");
                    var co = (GdDict<string, object?>)m["cashout"]!;
                    Chk((string)m["cashout_press"]! == "" && (bool)co["seat_free"]! && Convert.ToInt64(co["paid_back"]) == Convert.ToInt64(co["stack"]) && Convert.ToInt64(co["stack"]) > 0, "cash out");
                    Chk(leaks == 0 && shownEarly == 0 && holesOk && holeMsgs >= 13, "no leak");
                    Chk((long)m["total_after"]! == total0 && J(m["table_empty"]) == "[0,0,0,0]", "chips conserved");
                    m["failed"] = why;
                    lab.Ok = why.Count == 0;
                    lab.Done = true;
                }

                double dt = 1.0 / 60.0;
                clock += dt;
                tt += dt;
                if (T.Stage == "bet" || T.Stage == "show")
                    for (int i = 0; i < Pk.Seats; i++)
                        if (T.Hs[i].Live)
                            owners[T.HandNo + "/" + i] = T.Hs[i].Pid;
                if (k >= steps.Count)
                    return;
                var st = steps[k];
                if (st.F())
                {
                    k++;
                    tt = 0;
                }
                else if (tt > 40.0)
                {
                    m["stuck"] = Ls(st.Name, T.Stage, (long)T.Actor, T.HandNo, Stacks());
                    lab.Done = true;
                }
            }, "buy_alone [500,500,1500]; waiting [wait, WAITING FOR\\nPLAYERS, false, true]; stacks_in [500,1000,200]; h1_deal [0,0,10,20]; "
               + "h1_enabled [t,f,t,t,t]; h1_small_raise [\"\",0,20]; h1_raised [60,40,2]; h1_flop [2,true,false,180]; h1 THREE OF A KIND won [[0,120]] stacks [620,940,140]; "
               + "h2 won [[4,280],[0,120]] stacks [740,540,420] side_pots 1; h3_deal [4,4]; h3_timeouts [true,1,1,false,2]; walk_away 520 back; sat_out THEIR LED LAB4\\n400 · AWAY; "
               + "cashout 760 back; noleak hole_msgs 13 leaks 0; bytes 23192 broadcast / 98 msgs (236 per msg), most_to_one 628, 919.7 B/s over 25.9 s, 5 hands; "
               + "stats buyins 3 cashouts 3 hands 5 showdowns 3 side_pots 1 timeouts 6; total 6000 = 6000", prebuilt: true);
        }
    }
}
