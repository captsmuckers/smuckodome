using System;
using System.Collections;
using System.Collections.Generic;
using SmuckoDome.App;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using UnityEngine.TestTools;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using BalloonTable = SmuckoDome.App.Lobby.BalloonTable;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// THE REC ROOM's machines (P4-CAS-43..46): casino_hilo / casino_keno / casino_climb / casino_cross / casino_balloon
    /// (scripts/lobby/casino/wing_lab.gd), the button-only parts: a full round played only with presses through the server
    /// path (keypad bet, PLAY, the game's buttons, CASH OUT) with forced outcomes pays exactly; a forced loss takes exactly
    /// the stake; walking off mid-round cashes out what you had and frees the machine; someone else's machine is hands off.
    /// Left out here: the 200k-round RTP bands (Core goldens), the camera steps (client rig: CasinoNetTests' camera lab) and
    /// casino_cross's Rec Room steps (the room's zone / UNSTUCK / flings: CasinoRoom.Wing's card).
    /// A step list runs in order as wing_lab.gd's does: each step is called every tick until it returns true, then waits.
    /// </summary>
    public partial class CasinoLabTests
    {
        sealed class WStep
        {
            public string Name = "";
            public Func<bool> F = () => true;
            public double Wait;
        }

        sealed class WRun
        {
            public List<WStep> Plan = new List<WStep>();
            public int I;
            public double Wait, T0 = -1.0;
        }

        static WStep St(string name, Func<bool> f, double wait = 0.0) => new WStep { Name = name, F = f, Wait = wait };

        /// <summary>wing_lab.gd run: the plan built once the casino is up (0.4 s in), then one step at a time; stuck 30 s = fail.</summary>
        static IEnumerator WingRun(string name, double maxSecs, Func<Lab, Casino, GameSession, LobbyMode, PlayerBody, List<WStep>> plan,
            Func<Dictionary<string, object?>, bool> check, string godot) => Run(name, maxSecs, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null || lab.T < 0.4)
                return;
            var m = lab.M;
            if (!m.ContainsKey("_w"))
            {
                m["_w"] = new WRun { Plan = plan(lab, c, gs, y, me) };
                m["steps"] = new List<object?>();
            }
            var w = (WRun)m["_w"]!;
            if (w.I >= w.Plan.Count)
            {
                lab.Ok = check(m);
                lab.Done = true;
                return;
            }
            if (w.Wait > 0.0)
            {
                w.Wait -= 1.0 / 60.0;
                return;
            }
            var st = w.Plan[w.I];
            if (w.T0 < 0.0)
                w.T0 = lab.T;
            m["_since"] = lab.T - w.T0;
            if (st.F())
            {
                ((List<object?>)m["steps"]!).Add(st.Name);
                w.I++;
                w.Wait = st.Wait;
                w.T0 = -1.0;
            }
            else if (lab.T - w.T0 > 30.0)
            {
                m["stuck"] = st.Name;
                lab.Ok = false;
                lab.Done = true;
            }
        }, godot, prebuilt: true);

        /// <summary>wing_lab.gd _keys: C, then the digits of n, on the keypad with prefix pre.</summary>
        static List<object?> WKeys(Casino c, string tid, string pre, long n)
        {
            var o = new List<object?> { Bpt(c, 1, tid, pre + "kC") };
            foreach (char ch in n.ToString())
                o.Add(Bpt(c, 1, tid, pre + "k" + ch));
            return o;
        }

        static bool WNear(object? a, double b) => Math.Abs(Convert.ToDouble(a) - b) < 0.0006;
        static double WSnap(double v, double s) => GdMath.Snapped(v, s);
        static List<object?> WL(params object?[] a) => new List<object?>(a);
        static bool WIs(object? l, params string[] want)
        {
            if (!(l is List<object?> x) || x.Count != want.Length)
                return false;
            for (int i = 0; i < want.Length; i++)
                if ((x[i] as string) != want[i])
                    return false;
            return true;
        }

        static bool WSame(object? pair) => pair is List<object?> p && p.Count == 2 && Convert.ToInt64(p[0]) == Convert.ToInt64(p[1]);

        static void WSetChips(Casino c, int pid, long n)
        {
            var w = c.WalletOf(pid);
            if (w != null)
                w.Chips = n;
        }

        /// <summary>wing_lab.gd _away: the middle of the Rec Room, out of every machine's reach.</summary>
        static void WAway(LobbyMode y, PlayerBody me) => y.Respawn(me, L.At(new Vec3(8.8f, 1.0f, 18.5f)));

        /// <summary>wing_lab.gd _others_steps: a dummy takes the machine, the host's press is refused; then the dummy walks off.</summary>
        static List<WStep> WOthers(Casino c, GameSession gs, LobbyMode y, PlayerBody me, Dictionary<string, object?> m, string tid, string bid)
        {
            var wm = (WingMachine)c.Tables[tid];
            return new List<WStep>
            {
                St("others_take", () =>
                {
                    var at = wm.StandPos();
                    c.Btn.Drop(1);   // (out of the machine I walked away from: the server's walk-off check runs 4 times a second)
                    y.Respawn(me, at);
                    var d = Dummy(gs, 907, at + new Vec3(0, 0, 0.3f))!;
                    y.Respawn(d, at + new Vec3(0, 0, 0.3f));
                    WSetChips(c, 907, 500);
                    c.Btn.LabResetRate(907);
                    m["others_dummy"] = c.Btn.Use(907, tid, bid);
                    return true;
                }, 0.1),
                St("others_refused", () =>
                {
                    string r = Bpt(c, 1, tid, bid);
                    m["others_refused"] = r == "taken" ? "disabled" : r;   // (fair play: you can't even step in beside them)
                    y.Respawn((PlayerBody)gs.PlayersByPeer[907], L.At(new Vec3(8.8f, 1.0f, 14.0f)));
                    return true;
                }, 0.3),
            };
        }

        static WStep WStart(Casino c, LobbyMode y, PlayerBody me, WingMachine wm, Dictionary<string, object?> m) => St("start", () =>
        {
            WSetChips(c, 1, 1000);
            y.Respawn(me, wm.StandPos());
            m["zone"] = wm.InZone(wm.StandPos() - new Vec3(0, 1.0f, 0));   // (casino_layout: the floor where you stand is the machine's zone)
            return true;
        }, 0.3);

        // ------------------------------------------------------------------ HI-LO

        /// <summary>casino_hilo (wing_lab.gd:156-221): 25 on a 5: HIGHER (a 10: right x1.425), HIGHER (a 10: SAME, a push),
        /// LOWER (a 3: right x1.90), CASH OUT 47; an ace: LOWER can't win (refused), HIGHER just turns the next card, LOWER on
        /// the 5 pays x2.85; a wrong guess takes the 25; walking off at x1.425 pays 35 and frees the machine; hands off.</summary>
        [UnityTest]
        public IEnumerator WingHilo() => WingRun("casino_hilo", 30, (lab, c, gs, y, me) =>
        {
            var h = (HiloTable)c.Tables["hilo"];
            var m = lab.M;
            var s = new Dictionary<string, long>();
            var plan = new List<WStep>
            {
                WStart(c, y, me, h, m),
                St("round", () =>
                {
                    var r = WKeys(c, "hilo", "", 25);
                    h.Force.AddRange(new[] { 4, 9, 22, 15 });
                    r.Add(Bpt(c, 1, "hilo", "play"));
                    r.Add(Bpt(c, 1, "hilo", "cash"));   // (nothing to cash yet: refused)
                    r.Add(Bpt(c, 1, "hilo", "hi"));
                    m["mult_1"] = WSnap(h.Rnd!.Mult, 0.0001);
                    r.Add(Bpt(c, 1, "hilo", "hi"));
                    m["same_mult"] = WSnap(h.Rnd!.Mult, 0.0001);
                    m["same_last"] = h.Rnd!.Last;
                    r.Add(Bpt(c, 1, "hilo", "lo"));
                    m["mult_2"] = WSnap(h.Rnd!.Mult, 0.0001);
                    m["held"] = c.HeldOn("hilo", 1);
                    r.Add(Bpt(c, 1, "hilo", "cash"));
                    m["round_presses"] = r;
                    m["round_chips"] = WL(c.ChipsOf(1), 1000L - 25 + 47);   // 0.95 x 12/8 x 12/9 = x1.90: 47
                    return true;
                }, 0.3),
                St("ace", () =>
                {
                    long c0 = c.ChipsOf(1);
                    WKeys(c, "hilo", "", 10);
                    h.Force.AddRange(new[] { 0, 30, 1 });   // A, a 5 (HIGHER on an ace: nothing changes), LOWER on the 5: a 2
                    var r = WL(Bpt(c, 1, "hilo", "play"), Bpt(c, 1, "hilo", "lo"), Bpt(c, 1, "hilo", "hi"));
                    m["ace_step"] = WL((long)h.Rnd!.Step, h.Rnd!.Last, WSnap(h.Rnd!.Mult, 0.001));
                    r.Add(Bpt(c, 1, "hilo", "lo"));
                    r.Add(Bpt(c, 1, "hilo", "cash"));
                    m["ace_presses"] = r;
                    m["ace_chips"] = WL(c.ChipsOf(1), c0 - 10 + 28);   // 0.95 x 12/4 = x2.85: 28
                    return true;
                }, 0.2),
                St("bust", () =>
                {
                    long c0 = c.ChipsOf(1);
                    WKeys(c, "hilo", "", 25);
                    h.Force.AddRange(new[] { 4, 1 });   // a 5, HIGHER, a 2: wrong
                    m["bust_presses"] = WL(Bpt(c, 1, "hilo", "play"), Bpt(c, 1, "hilo", "hi"));
                    m["bust_chips"] = WL(c.ChipsOf(1), c0 - 25);
                    m["bust_over"] = h.Rnd == null;
                    return true;
                }, 0.2),
                St("away", () =>
                {
                    s["c0"] = c.ChipsOf(1);
                    WKeys(c, "hilo", "", 25);
                    h.Force.AddRange(new[] { 4, 9 });
                    m["away_presses"] = WL(Bpt(c, 1, "hilo", "play"), Bpt(c, 1, "hilo", "hi"));
                    WAway(y, me);
                    return true;
                }, 0.3),
                St("away_paid", () =>
                {
                    m["away_chips"] = WL(c.ChipsOf(1), s["c0"] - 25 + 35);   // x1.425 -> 1.42: 35
                    m["away_free"] = h.Player == 0;
                    return true;
                }, 0.2),
            };
            plan.AddRange(WOthers(c, gs, y, me, m, "hilo", "play"));
            return plan;
        }, m => WIs(m["round_presses"], "", "", "", "", "disabled", "", "", "", "") && WNear(m["mult_1"], 1.425) && WNear(m["same_mult"], 1.425)
            && (string)m["same_last"]! == "same" && WNear(m["mult_2"], 1.9) && (long)m["held"]! == 25 && WSame(m["round_chips"])
            && WIs(m["ace_presses"], "", "disabled", "", "", "") && m["ace_step"] is List<object?> a && (long)a[0]! == 0 && (string)a[1]! == "next" && WNear(a[2], 1.0)
            && WSame(m["ace_chips"]) && WIs(m["bust_presses"], "", "") && WSame(m["bust_chips"]) && (bool)m["bust_over"]!
            && WSame(m["away_chips"]) && (bool)m["away_free"]! && (string)m["others_dummy"]! == "" && (string)m["others_refused"]! == "disabled" && (bool)m["zone"]!,
            "ace_chips [1040,1040], ace_presses [\"\",\"disabled\",\"\",\"\",\"\"], ace_step [0,\"next\",1.0], away_chips [1025,1025], away_free, away_presses [\"\",\"\"], "
            + "bust_chips [1015,1015], bust_over, bust_presses [\"\",\"\"], held 25, mult_1 1.43 (1.425), mult_2 1.9, others_dummy \"\", others_refused disabled, "
            + "round_chips [1022,1022], round_presses [\"\",\"\",\"\",\"\",\"disabled\",\"\",\"\",\"\",\"\"], same_last same, same_mult 1.43, ok");

        // ------------------------------------------------------------------ KENO

        /// <summary>casino_keno (wing_lab.gd:224-311): the exact return per pick count is 92-96%; picks by button (un-pick, re-pick),
        /// 20 on 5 picks, a forced draw with 4 hits pays x25 = 500 when the last ball lands (&gt;= 4 s), no picking while the balls
        /// fly; 10 picks max, QUICK PICK keeps the count, PLAY with nothing picked is refused; no hits takes the 30; walking off
        /// mid-draw pays the draw (3 of 5: x4) at once; hands off.</summary>
        [UnityTest]
        public IEnumerator WingKeno() => WingRun("casino_keno", 45, (lab, c, gs, y, me) =>
        {
            var k = (KenoTable)c.Tables["keno"];
            var m = lab.M;
            var s = new Dictionary<string, long>();
            var plan = new List<WStep>
            {
                St("exact", () =>
                {
                    var ex = KenoRules.LabExact();
                    bool ok = true;
                    var d = new GdDict<string, object?>();
                    foreach (var kv in ex)
                    {
                        ok = ok && kv.Value >= 0.92 && kv.Value <= 0.96;
                        d[kv.Key.ToString()] = kv.Value;
                    }
                    m["exact"] = d;
                    m["exact_ok"] = ok;
                    return true;
                }),
                WStart(c, y, me, k, m),
                St("picks", () =>
                {
                    var r = new List<object?>();
                    foreach (int x in new[] { 1, 2, 3, 4, 5 })
                        r.Add(Bpt(c, 1, "keno", "n" + x));
                    r.Add(Bpt(c, 1, "keno", "n1"));   // un-pick
                    m["unpicked"] = (long)k.Picks.Count;
                    r.Add(Bpt(c, 1, "keno", "n1"));
                    m["picks_presses"] = r;
                    var p = new List<object?>();
                    foreach (int x in k.Picks)
                        p.Add((long)x);
                    m["picks"] = p;
                    WKeys(c, "keno", "", 20);
                    k.Force.AddRange(new[] { 1, 2, 3, 4, 40, 39, 38, 37, 36, 35 });   // 4 of my 5: x25
                    m["play"] = Bpt(c, 1, "keno", "play");
                    m["held"] = c.HeldOn("keno", 1);
                    m["pick_while_drawing"] = Bpt(c, 1, "keno", "n9");
                    return true;
                }, 0.2),
                St("draw_paid", () =>
                {
                    if (k.Rnd != null)
                        return false;
                    m["draw_s"] = WSnap((double)m["_since"]! + 0.2, 0.1);
                    m["round_chips"] = WL(c.ChipsOf(1), 1000L - 20 + 500);
                    return true;
                }, 0.1),
                St("max_picks", () =>
                {
                    var r = WL(Bpt(c, 1, "keno", "clear"));
                    for (int x = 11; x <= 20; x++)
                        r.Add(Bpt(c, 1, "keno", "n" + x));
                    m["max_last"] = Bpt(c, 1, "keno", "n21");   // an 11th: refused
                    m["max_n"] = (long)k.Picks.Count;
                    var q = WL(Bpt(c, 1, "keno", "quick"));
                    m["quick_n"] = (long)k.Picks.Count;
                    q.Add(Bpt(c, 1, "keno", "clear"));
                    q.Add(Bpt(c, 1, "keno", "play"));   // nothing picked: refused
                    m["clear_play"] = q;
                    return true;
                }),
                St("bust", () =>
                {
                    s["c0"] = c.ChipsOf(1);
                    foreach (int x in new[] { 1, 2 })
                        Bpt(c, 1, "keno", "n" + x);
                    WKeys(c, "keno", "", 30);
                    k.Force.AddRange(new[] { 11, 12, 13, 14, 15, 16, 17, 18, 19, 20 });
                    m["bust_play"] = Bpt(c, 1, "keno", "play");
                    return true;
                }),
                St("bust_paid", () =>
                {
                    if (k.Rnd != null)
                        return false;
                    m["bust_chips"] = WL(c.ChipsOf(1), s["c0"] - 30);
                    return true;
                }, 0.1),
                St("away", () =>   // walk off mid-draw: the draw (3 of 5: x4) is paid at once
                {
                    s["c0"] = c.ChipsOf(1);
                    Bpt(c, 1, "keno", "clear");
                    foreach (int x in new[] { 1, 2, 3, 4, 5 })
                        Bpt(c, 1, "keno", "n" + x);
                    WKeys(c, "keno", "", 25);
                    k.Force.AddRange(new[] { 1, 2, 3, 30, 31, 32, 33, 34, 35, 36 });
                    m["away_play"] = Bpt(c, 1, "keno", "play");
                    return true;
                }, 0.8),
                St("away_go", () =>
                {
                    WAway(y, me);
                    return true;
                }, 0.2),
                St("away_paid", () =>
                {
                    m["away_chips"] = WL(c.ChipsOf(1), s["c0"] - 25 + 100);
                    m["away_done"] = k.Rnd == null;
                    return true;
                }, 0.2),
            };
            plan.AddRange(WOthers(c, gs, y, me, m, "keno", "n7"));
            return plan;
        }, m => (bool)m["exact_ok"]! && WIs(m["picks_presses"], "", "", "", "", "", "", "") && (long)m["unpicked"]! == 4 && ((List<object?>)m["picks"]!).Count == 5
            && (string)m["play"]! == "" && (long)m["held"]! == 20 && (string)m["pick_while_drawing"]! == "disabled" && WSame(m["round_chips"]) && (double)m["draw_s"]! >= 4.0
            && (string)m["max_last"]! == "disabled" && (long)m["max_n"]! == 10 && (long)m["quick_n"]! == 10 && WIs(m["clear_play"], "", "", "disabled")
            && (string)m["bust_play"]! == "" && WSame(m["bust_chips"]) && (string)m["away_play"]! == "" && WSame(m["away_chips"]) && (bool)m["away_done"]!
            && (string)m["others_dummy"]! == "" && (string)m["others_refused"]! == "disabled" && (bool)m["zone"]!,
            "away_chips [1525,1525], away_done, away_play \"\", bust_chips [1450,1450], bust_play \"\", clear_play [\"\",\"\",\"disabled\"], draw_s 4.7, "
            + "exact {1:0.95,2:0.9519,3:0.9398,4:0.9388,5:0.9492,6:0.9485,7:0.9327,8:0.9286,9:0.9589,10:0.945}, exact_ok, held 20, max_last disabled, max_n 10, "
            + "others_dummy \"\", others_refused disabled, pick_while_drawing disabled, picks [2,3,4,5,1], picks_presses [\"\" x7], play \"\", quick_n 10, "
            + "round_chips [1480,1480], unpicked 4, ok");

        // ------------------------------------------------------------------ TREEHOUSE CLIMB

        /// <summary>casino_climb (wing_lab.gd:314-384): MEDIUM, two good rows (x2.1375), the 4th board and a difficulty change
        /// refused mid-climb, only the rows stepped on shown, CASH OUT 53; a rotten board takes the 25; EASY all 8 rows cashes
        /// out at the top (x9.48 on 10: 94); HARD one row then walking off pays x1.90 (38); hands off.</summary>
        [UnityTest]
        public IEnumerator WingClimb() => WingRun("casino_climb", 30, (lab, c, gs, y, me) =>
        {
            var cl = (ClimbTable)c.Tables["climb"];
            var m = lab.M;
            var s = new Dictionary<string, long>();
            List<List<int>> Rows(Func<int, List<int>> f)
            {
                var o = new List<List<int>>();
                for (int i = 0; i < 8; i++)
                    o.Add(f(i));
                return o;
            }
            var plan = new List<WStep>
            {
                WStart(c, y, me, cl, m),
                St("round", () =>   // MEDIUM (3 boards, 1 rotten): two good rows, then CASH OUT at x2.13
                {
                    var r = WL(Bpt(c, 1, "climb", "d1"));
                    r.AddRange(WKeys(c, "climb", "", 25));
                    cl.ForceRot = Rows(i => new List<int> { i % 2 == 0 ? 2 : 0 });
                    r.Add(Bpt(c, 1, "climb", "play"));
                    r.Add(Bpt(c, 1, "climb", "b3"));   // MEDIUM has no 4th board
                    r.Add(Bpt(c, 1, "climb", "b0"));
                    r.Add(Bpt(c, 1, "climb", "b1"));
                    m["mult"] = WSnap(cl.Rnd!.Mult, 0.0001);
                    m["held"] = c.HeldOn("climb", 1);
                    m["secret"] = (long)((System.Collections.IList)ClimbRules.View(cl.Rnd, cl.Diff)["rot"]!).Count;   // (only the rows stepped on)
                    r.Add(Bpt(c, 1, "climb", "d2"));   // can't change difficulty mid-climb
                    r.Add(Bpt(c, 1, "climb", "cash"));
                    m["round_presses"] = r;
                    m["round_chips"] = WL(c.ChipsOf(1), 1000L - 25 + 53);
                    return true;
                }, 0.3),
                St("bust", () =>
                {
                    long c0 = c.ChipsOf(1);
                    cl.ForceRot = Rows(i => new List<int> { 0 });
                    m["bust_presses"] = WL(Bpt(c, 1, "climb", "play"), Bpt(c, 1, "climb", "b1"), Bpt(c, 1, "climb", "b0"));
                    m["bust_chips"] = WL(c.ChipsOf(1), c0 - 25);
                    return true;
                }, 0.2),
                St("top", () =>   // EASY, all 8 rows: the top cashes out for you (x9.48 on 10)
                {
                    long c0 = c.ChipsOf(1);
                    Bpt(c, 1, "climb", "d0");
                    WKeys(c, "climb", "", 10);
                    cl.ForceRot = Rows(i => new List<int> { 3 });
                    var r = WL(Bpt(c, 1, "climb", "play"));
                    for (int i = 0; i < 8; i++)
                        r.Add(Bpt(c, 1, "climb", "b" + (i % 3)));
                    m["top_presses"] = r;
                    m["top_chips"] = WL(c.ChipsOf(1), c0 - 10 + 94);
                    m["top_over"] = cl.Rnd == null;
                    return true;
                }, 0.2),
                St("away", () =>
                {
                    s["c0"] = c.ChipsOf(1);
                    Bpt(c, 1, "climb", "d2");
                    WKeys(c, "climb", "", 20);
                    cl.ForceRot = Rows(i => new List<int> { 0, 1 });
                    m["away_presses"] = WL(Bpt(c, 1, "climb", "play"), Bpt(c, 1, "climb", "b2"));   // HARD: one row, x1.90
                    WAway(y, me);
                    return true;
                }, 0.3),
                St("away_paid", () =>
                {
                    m["away_chips"] = WL(c.ChipsOf(1), s["c0"] - 20 + 38);
                    return true;
                }, 0.2),
            };
            plan.AddRange(WOthers(c, gs, y, me, m, "climb", "d0"));
            return plan;
        }, m => WIs(m["round_presses"], "", "", "", "", "", "disabled", "", "", "disabled", "") && WNear(m["mult"], 2.1375) && (long)m["held"]! == 25
            && (long)m["secret"]! == 2 && WSame(m["round_chips"]) && WIs(m["bust_presses"], "", "", "") && WSame(m["bust_chips"])
            && WIs(m["top_presses"], "", "", "", "", "", "", "", "", "") && WSame(m["top_chips"]) && (bool)m["top_over"]! && WSame(m["away_chips"])
            && WIs(m["away_presses"], "", "") && (string)m["others_dummy"]! == "" && (string)m["others_refused"]! == "disabled" && (bool)m["zone"]!,
            "away_chips [1105,1105], away_presses [\"\",\"\"], bust_chips [1003,1003], bust_presses [\"\",\"\",\"\"], held 25, mult 2.14 (2.1375), others_dummy \"\", "
            + "others_refused disabled, round_chips [1028,1028], round_presses [\"\",\"\",\"\",\"\",\"\",\"disabled\",\"\",\"\",\"disabled\",\"\"], secret 2, "
            + "top_chips [1087,1087], top_over, top_presses [\"\" x9], ok");

        // ------------------------------------------------------------------ CROSS THE STREET

        /// <summary>casino_cross (wing_lab.gd:387-442, the machine part): 25, CASH OUT refused before a lane, 3 lanes (x1.4112),
        /// CASH OUT 35; hit on lane 2 takes the 25; all 8 lanes cash out on the far curb (10 x 6.3 = 63); one lane then walking
        /// off pays x1.05 (21); hands off.</summary>
        [UnityTest]
        public IEnumerator WingCross() => WingRun("casino_cross", 30, (lab, c, gs, y, me) =>
        {
            var x = (CrossTable)c.Tables["cross"];
            var m = lab.M;
            var s = new Dictionary<string, long>();
            void Force(params bool[] f) => x.Force.AddRange(f);
            var plan = new List<WStep>
            {
                WStart(c, y, me, x, m),
                St("round", () =>   // 3 lanes, then CASH OUT (x1.41 on 25)
                {
                    var r = WKeys(c, "cross", "", 25);
                    Force(false, false, false);
                    r.Add(Bpt(c, 1, "cross", "play"));
                    r.Add(Bpt(c, 1, "cross", "cash"));   // (nothing crossed yet)
                    for (int i = 0; i < 3; i++)
                        r.Add(Bpt(c, 1, "cross", "step"));
                    m["mult"] = WSnap(x.Rnd!.Mult, 0.0001);
                    m["held"] = c.HeldOn("cross", 1);
                    r.Add(Bpt(c, 1, "cross", "cash"));
                    m["round_presses"] = r;
                    m["round_chips"] = WL(c.ChipsOf(1), 1000L - 25 + 35);
                    return true;
                }, 0.3),
                St("bust", () =>
                {
                    long c0 = c.ChipsOf(1);
                    Force(false, true);
                    m["bust_presses"] = WL(Bpt(c, 1, "cross", "play"), Bpt(c, 1, "cross", "step"), Bpt(c, 1, "cross", "step"));
                    m["bust_chips"] = WL(c.ChipsOf(1), c0 - 25);
                    return true;
                }, 0.2),
                St("made", () =>   // all 8 lanes: the far curb cashes out for you
                {
                    long c0 = c.ChipsOf(1);
                    WKeys(c, "cross", "", 10);
                    Force(false, false, false, false, false, false, false, false);
                    var r = WL(Bpt(c, 1, "cross", "play"));
                    for (int i = 0; i < 8; i++)
                        r.Add(Bpt(c, 1, "cross", "step"));
                    m["made_presses"] = r;
                    m["made_mult"] = WSnap(CrossRules.MultAt(8), 0.01);
                    m["made_chips"] = WL(c.ChipsOf(1), c0 - 10 + (long)Math.Floor(10 * Math.Floor(CrossRules.MultAt(8) * 100.0 + 0.0001) / 100.0 + 0.0001));
                    return true;
                }, 0.2),
                St("away", () =>
                {
                    s["c0"] = c.ChipsOf(1);
                    WKeys(c, "cross", "", 20);
                    Force(false);
                    m["away_presses"] = WL(Bpt(c, 1, "cross", "play"), Bpt(c, 1, "cross", "step"));
                    WAway(y, me);
                    return true;
                }, 0.3),
                St("away_paid", () =>
                {
                    m["away_chips"] = WL(c.ChipsOf(1), s["c0"] - 20 + 21);   // x1.0555 -> 1.05: 21
                    return true;
                }, 0.2),
            };
            plan.AddRange(WOthers(c, gs, y, me, m, "cross", "play"));
            return plan;
        }, m => WIs(m["round_presses"], "", "", "", "", "disabled", "", "", "", "") && WNear(m["mult"], 1.4112) && (long)m["held"]! == 25 && WSame(m["round_chips"])
            && WIs(m["bust_presses"], "", "", "") && WSame(m["bust_chips"]) && ((List<object?>)m["made_presses"]!).TrueForAll(v => (string)v! == "")
            && ((List<object?>)m["made_presses"]!).Count == 9 && WSame(m["made_chips"]) && WSame(m["away_chips"]) && (string)m["others_dummy"]! == ""
            && (string)m["others_refused"]! == "disabled" && (bool)m["zone"]!,
            "away_chips [1039,1039], away_presses [\"\",\"\"], bust_chips [985,985], bust_presses [\"\",\"\",\"\"], held 25, made_chips [1038,1038], made_mult 6.3, "
            + "made_presses [\"\" x9], mult 1.41 (1.4112), others_dummy \"\", others_refused disabled, round_chips [1010,1010], "
            + "round_presses [\"\",\"\",\"\",\"\",\"disabled\",\"\",\"\",\"\",\"\"], ok");

        // ------------------------------------------------------------------ BALLOON POP

        /// <summary>casino_balloon (wing_lab.gd:482-585): 50 from station 1 (one bet a round; CASH OUT not before it's up), a
        /// cousin's 25 from station 2 (he can't press mine: taken); the state never carries the pop point; I cash out at x1.5
        /// (75), not twice; the cousin at x2.0; it pops at x3.00 and my chips don't move; in and never cashed: the pop takes the
        /// 50; walking off while it rises cashes me out at that moment and frees the station.</summary>
        [UnityTest]
        public IEnumerator WingBalloon() => WingRun("casino_balloon", 60, (lab, c, gs, y, me) =>
        {
            var b = (BalloonTable)c.Tables["balloon"];
            var m = lab.M;
            var s = new Dictionary<string, double>();
            double Mu() => BalloonRules.MultAt(b.S.TUp);
            return new List<WStep>
            {
                St("start", () =>
                {
                    WSetChips(c, 1, 1000);
                    y.Respawn(me, BalloonTable.StandPos(1));
                    var d = Dummy(gs, 908, BalloonTable.StandPos(2))!;   // a cousin at station 2 plays the same round
                    y.Respawn(d, BalloonTable.StandPos(2));
                    WSetChips(c, 908, 500);
                    m["zone"] = BalloonTable.AtStation(BalloonTable.StandPos(1) - new Vec3(0, 1.0f, 0));
                    return true;
                }, 0.3),
                St("bets", () =>
                {
                    var r = WKeys(c, "balloon", "s1.", 50);
                    r.Add(Bpt(c, 1, "balloon", "s1.play"));
                    r.Add(Bpt(c, 1, "balloon", "s1.play"));   // one bet a round
                    r.Add(Bpt(c, 1, "balloon", "s1.cash"));   // not up yet
                    c.Btn.LabResetRate(908);
                    r.Add(c.Btn.Use(908, "balloon", "s2.play"));   // the cousin: 25 (the keypad's start)
                    c.Btn.LabResetRate(908);
                    r.Add(c.Btn.Use(908, "balloon", "s1.k5"));     // not his station
                    m["bets_presses"] = r;
                    m["phase_bets"] = b.S.Phase;
                    m["held"] = WL(c.HeldOn("balloon", 1), c.HeldOn("balloon", 908));
                    b.S.ForcePop = 3.0;
                    b.Timer = 0.01;
                    return true;
                }),
                St("up", () =>
                {
                    if (b.S.Phase != "up")
                        return false;
                    var st = b.State();
                    m["no_leak"] = !st.ContainsKey("pop") && !st.ContainsKey("pop_at");
                    var keys = new List<object?>();
                    foreach (var kk in st.Keys())
                        keys.Add(kk);
                    m["state_keys"] = keys;
                    return true;
                }),
                St("cash", () =>
                {
                    if (Mu() < 1.5)
                        return false;
                    double mm = Mu();
                    m["cash_at"] = mm;
                    m["cash"] = Bpt(c, 1, "balloon", "s1.cash");
                    m["cash_again"] = Bpt(c, 1, "balloon", "s1.cash");
                    m["round_chips"] = WL(c.ChipsOf(1), 1000L - 50 + (long)Math.Floor(50 * mm + 0.0001));
                    return true;
                }),
                St("cousin_cash", () =>
                {
                    if (Mu() < 2.0)
                        return false;
                    c.Btn.LabResetRate(908);
                    m["cousin_cash"] = c.Btn.Use(908, "balloon", "s2.cash");
                    m["cousin_out"] = b.S.Bets[908].Out;
                    return true;
                }),
                St("pop", () =>
                {
                    if (b.S.Phase != "pop")
                        return false;
                    m["popped_at"] = WSnap(Mu(), 0.01);
                    m["after_pop_chips"] = c.ChipsOf(1);
                    return true;
                }),
                St("bust", () =>   // in, never cashed: the pop takes the stake
                {
                    if (b.S.Phase != "idle")
                        return false;
                    s["c0"] = c.ChipsOf(1);
                    m["bust_play"] = Bpt(c, 1, "balloon", "s1.play");   // (50 again)
                    b.S.ForcePop = 1.2;
                    b.Timer = 0.01;
                    return true;
                }),
                St("bust_pop", () =>
                {
                    if (b.S.Phase != "pop")
                        return false;
                    m["bust_chips"] = WL(c.ChipsOf(1), (long)s["c0"] - 50);
                    return true;
                }),
                St("away", () =>   // walking off while it's up cashes you out at that moment
                {
                    if (b.S.Phase != "idle")
                        return false;
                    s["c0"] = c.ChipsOf(1);
                    m["away_play"] = Bpt(c, 1, "balloon", "s1.play");
                    b.S.ForcePop = 50.0;
                    b.Timer = 0.01;
                    return true;
                }),
                St("away_go", () =>
                {
                    if (b.S.Phase != "up" || Mu() < 1.3)
                        return false;
                    s["m_away"] = Mu();
                    WAway(y, me);
                    return true;
                }, 0.1),
                St("away_paid", () =>
                {
                    long pay = c.ChipsOf(1) - ((long)s["c0"] - 50);
                    m["away_pay"] = pay;
                    m["away_ok"] = Math.Abs(pay - (long)Math.Floor(50 * s["m_away"])) <= 1 && b.S.Bets.Has(1) && b.S.Bets[1].Out > 0.0;
                    m["away_free"] = b.S.SeatOf[1] == 0;
                    return true;
                }, 0.2),
            };
        }, m => WIs(m["bets_presses"], "", "", "", "", "disabled", "disabled", "", "taken") && (string)m["phase_bets"]! == "bets"
            && m["held"] is List<object?> h && (long)h[0]! == 50 && (long)h[1]! == 25 && (bool)m["no_leak"]! && !((List<object?>)m["state_keys"]!).Contains("pop_at")
            && (string)m["cash"]! == "" && (string)m["cash_again"]! == "disabled" && WSame(m["round_chips"]) && (string)m["cousin_cash"]! == ""
            && (double)m["cousin_out"]! >= 2.0 && (double)m["popped_at"]! >= 3.0 && (long)m["after_pop_chips"]! == Convert.ToInt64(((List<object?>)m["round_chips"]!)[1])
            && (string)m["bust_play"]! == "" && WSame(m["bust_chips"]) && (string)m["away_play"]! == "" && (bool)m["away_ok"]! && (bool)m["away_free"]! && (bool)m["zone"]!,
            "after_pop_chips 1025, away_free, away_ok, away_pay 65, away_play \"\", bets_presses [\"\",\"\",\"\",\"\",\"disabled\",\"disabled\",\"\",\"taken\"], "
            + "bust_chips [975,975], bust_play \"\", cash \"\", cash_again disabled, cash_at 1.5, cousin_cash \"\", cousin_out 2.0, held [50,25], no_leak, "
            + "phase_bets bets, popped_at 3.0, round_chips [1025,1025], state_keys [ph,left,t,who,seats], ok");
    }
}
