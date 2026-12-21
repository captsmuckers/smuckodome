using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game.Entities;
using UnityEngine.TestTools;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using KP = SmuckoDome.Core.Casino.PachinkoRules;
using PP = SmuckoDome.Core.Casino.PegdropRules;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>The ball games (P4-CAS-31 / 32): casino_pachinko (casino_lab.gd:1653-1740) with casino_buttons' pachinko stage
    /// (_wb_pach: someone else can't take my cabinet, holding FIRE keeps firing, 3 nudges tilt, no FIRE while tilted) and
    /// casino_pegdrop (casino_lab.gd:1743-1932) with its _wb_peg stage (DROP AT 5 goes in on the right). The host's own client
    /// copy stands in for a client (the loopback delivers "_c_balls" / "_c_drop"; its sims must end where the server said).</summary>
    public partial class CasinoLabTests
    {
        /// <summary>Godot casino_pachinko's per_bin (seed 31, 80 launches a knob bin): out / tulip / start.</summary>
        static readonly int[][] GodotPachBins =
        {
            new[] { 73, 7, 0 }, new[] { 56, 22, 2 }, new[] { 62, 8, 10 }, new[] { 59, 16, 5 }, new[] { 59, 13, 8 },
            new[] { 52, 15, 13 }, new[] { 54, 18, 8 }, new[] { 63, 12, 5 }, new[] { 69, 9, 2 }, new[] { 72, 6, 2 },
        };

        /// <summary>casino_pachinko: the ball sim is deterministic and never sticks, every knob bin reaches the tulips and the out
        /// hole, the middle bins reach START (the same counts as Godot's from the same seed); a packed ball survives the trip;
        /// then cabinet 2 for real by buttons: 12 balls a FIRE, a ball pays when it LANDS, every client sim ends where the server
        /// said, the chips add up; the dummy can't take my cabinet; holding {use} on FIRE keeps firing; 3 nudges tilt it, FIRE
        /// refused while tilted; the camera frames the cabinet and lets go when I walk away, which frees it.</summary>
        [UnityTest]
        public IEnumerator Pachinko() => Run("casino_pachinko", 30, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var K = Tbl<PachinkoTable>(c, PachinkoTable.Tid);
            var m = lab.M;
            if (lab.At(0.3))
            {
                c.WalletOf(1)!.Chips = 1000;
                var r = new GodotRng(31);
                double maxT = 0.0;
                bool same = true;
                var perBin = new List<object?>();
                for (int b = 0; b < KP.Bins; b++)
                {
                    var cnt = new GdDict<string, object?> { ["out"] = 0L, ["tulip"] = 0L, ["start"] = 0L };
                    for (int k = 0; k < 80; k++)
                    {
                        int lu = (int)Math.Clamp((long)((b + r.Randf()) / (double)KP.Bins * 1023.0), 0, 1023);
                        int lv = (int)(r.Randi() % 256);
                        int sd = (int)(r.Randi() % 65536);
                        var res = KP.Sim(lu, lv, sd, false);
                        cnt[res.Pocket] = (long)cnt[res.Pocket]! + 1;
                        maxT = Math.Max(maxT, res.T);
                    }
                    same = same && (long)cnt["out"]! == GodotPachBins[b][0] && (long)cnt["tulip"]! == GodotPachBins[b][1] && (long)cnt["start"]! == GodotPachBins[b][2];
                    perBin.Add(cnt);
                }
                m["per_bin"] = perBin;
                m["per_bin_as_godot"] = same;
                m["max_t"] = maxT;
                var a1 = KP.Sim(300, 100, 1234);
                var a2 = KP.Sim(300, 100, 1234);
                bool det = a1.Pocket == a2.Pocket && a1.Path.Count == a2.Path.Count;
                for (int i = 0; det && i < a1.Path.Count; i++)
                    det = a1.Path[i] == a2.Path[i];
                m["deterministic"] = det;
                var u = KP.Unpack(KP.Pack(2, 1, 1023, 255, 65535, 1.2));
                m["pack_ok"] = (long)u[0] == 2 && (long)u[1] == 1 && (long)u[2] == 1023 && (long)u[3] == 255 && (long)u[4] == 65535 && (double)u[5] == 1.2;
                bool reach = true;
                foreach (GdDict<string, object?> cb in perBin)
                    reach = reach && (long)cb["tulip"]! > 0 && (long)cb["out"]! > 0;
                m["reach"] = reach;
                m["start_reach"] = (long)((GdDict<string, object?>)perBin[5]!)["start"]! + (long)((GdDict<string, object?>)perBin[6]!)["start"]! + (long)((GdDict<string, object?>)perBin[7]!)["start"]! > 0;
                y.Respawn(me, PachinkoTable.Spot(1) + new Vec3(0, 1.0f, 0));
                m["_tt"] = 0.0;
                return;
            }
            if (lab.T < 0.4 || !m.ContainsKey("_tt"))
                return;
            double tt = (double)m["_tt"]! + 1.0 / 60.0;
            m["_tt"] = tt;
            const string fireKey = "pachinko|c1.fire";
            if (tt < 0.02)
            {
                foreach (var b in new[] { "c1.kC", "c1.k1", "c1.k2" })   // 12 balls a FIRE (its first press takes the cabinet)
                    Bpt(c, 1, PachinkoTable.Tid, b);
            }
            else if (tt > 0.3 && tt < 0.32)
            {
                m["seated"] = K.Cabs[1].Pid == 1;
                var dm = Dummy(gs, 904, PachinkoTable.Spot(1) + new Vec3(0.3f, 1.0f, 0.8f));
                m["other"] = dm != null ? Bpt(c, 904, PachinkoTable.Tid, "c1.fire") : "?";   // my cabinet: nobody else's
                m["_k0"] = new[] { K.St.Balls, K.St.Landed };
                m["fire"] = Bpt(c, 1, PachinkoTable.Tid, "c1.fire");
            }
            else if (tt > 0.32 && tt < 6.4)
            {
                var k0 = (int[])m["_k0"]!;
                if (K.St.Balls > k0[0] && !m.ContainsKey("pay_waits"))
                    m["pay_waits"] = c.ChipsOf(1) == 999 && K.Flying.Count >= 1 && K.St.Landed == k0[1];
                if (tt > 3.0 && !m.ContainsKey("zoomed"))
                {
                    m["zoomed"] = CamOf(c, me);
                    bool uvsOk = K.Balls.Count > 0;
                    foreach (var bl in K.Balls)
                    {
                        var uv = PachinkoTable.BallAt(bl.Path, bl.T);
                        uvsOk = uvsOk && Math.Abs(uv.X) <= KP.WallU && uv.Y >= KP.OutV - 0.1 && uv.Y <= KP.EntryV + 0.2;
                    }
                    m["balls_on_board"] = uvsOk;
                }
            }
            else if (tt > 6.4 && !m.ContainsKey("fired"))
                m["fired"] = (long)(K.St.Balls - ((int[])m["_k0"]!)[0]);
            else if (tt > 11.0 && !m.ContainsKey("landed"))
            {
                var k0 = (int[])m["_k0"]!;
                m["landed"] = (long)(K.St.Landed - k0[1]);
                m["flying_left"] = (long)K.Flying.Count;
                m["chips_ok"] = c.ChipsOf(1) == 1000 - K.St.Balls + KP.TulipPay * K.St.Tulips + KP.FeverPay * K.St.FeverCatches;
                m["drawn_max"] = (long)K.DrawnMax;
                m["client_misfits"] = (long)K.ClientMisfits;
                long resim = 0;
                foreach (var code in K.SentCodes)   // (every ball sent, re-run as a client would: it ends where the server said)
                {
                    var r = KP.Sim((int)((code >> 4) & 1023), (int)((code >> 14) & 255), (int)((code >> 22) & 65535), false);
                    if (r.Pocket != new[] { "out", "tulip", "start", "out" }[(int)((code >> 2) & 3)])
                        resim++;
                }
                m["resim_misfits"] = resim;
                m["server_misfits"] = (long)K.St.Misfit;
                m["cache"] = K.Cache[5]["tulip"].Count + "/" + K.Cache[5]["start"].Count + "/" + K.Cache[5]["out"].Count;
                var sl = K.LaunchFor(6, "start");
                m["start_launch_ok"] = sl != null && KP.Sim(sl.Value.Lu, sl.Value.Lv, sl.Value.Sd, false).Pocket == "start";
                m["_hold0"] = K.St.Balls;
            }
            else if (m.ContainsKey("landed") && tt < 13.0)
            {
                c.Btn.SetHover(1, fireKey);   // hold {use} on FIRE
                gs.Inputs[1] = new InputFrame { Held = Buttons.Use, Aim = me.Aim, CamOrigin = GdVec.Inf };
            }
            else if (m.ContainsKey("landed") && !m.ContainsKey("held"))
            {
                c.Btn.SetHover(1, "");
                m["held"] = (long)(K.St.Balls - (int)m["_hold0"]!);   // ~4 balls in 2 s
                var n = new List<object?>();
                for (int k = 0; k < 3; k++)
                    n.Add(Bpt(c, 1, PachinkoTable.Tid, "c1.nudge"));
                m["nudges"] = n;
                m["tilt"] = K.Cabs[1].Tilt > 0.0;
                m["fire_tilted"] = Bpt(c, 1, PachinkoTable.Tid, "c1.fire");
            }
            else if (m.ContainsKey("held") && K.Flying.Count == 0 && !m.ContainsKey("_away"))
            {
                m["_away"] = tt;
                y.Respawn(me, L.At(new Vec3(-8.0f, 1.0f, -3.0f)));   // walk away
            }
            else if (m.ContainsKey("_away") && tt > (double)m["_away"]! + 0.4)
            {
                m["unzoomed"] = CamOf(c, me);
                m["stood"] = K.Cabs[1].Pid == 0;
                var nz = (List<object?>)m["nudges"]!;
                lab.Ok = (bool)m["deterministic"]! && (bool)m["pack_ok"]! && (bool)m["reach"]! && (bool)m["start_reach"]! && (bool)m["per_bin_as_godot"]!
                    && (double)m["max_t"]! < KP.MaxT && (bool)m["seated"]! && (string)m["other"]! == "taken" && (string)m["fire"]! == "" && (bool)m["pay_waits"]!
                    && (bool)m["balls_on_board"]! && (long)m["fired"]! >= 10 && (long)m["landed"]! == (long)m["fired"]! && (long)m["flying_left"]! == 0 && (bool)m["chips_ok"]!
                    && (long)m["client_misfits"]! == 0 && (long)m["resim_misfits"]! == 0 && (long)m["server_misfits"]! == 0 && (bool)m["start_launch_ok"]!
                    && (string)m["zoomed"]! == "pachinko/look" && (string)m["unzoomed"]! == "" && (bool)m["stood"]!
                    && (long)m["held"]! >= 3 && nz.TrueForAll(x => (string)x! == "") && (bool)m["tilt"]! && (string)m["fire_tilted"]! == "disabled";
                lab.Done = true;
            }
        }, "per_bin [73/7/0, 56/22/2, 62/8/10, 59/16/5, 59/13/8, 52/15/13, 54/18/8, 63/12/5, 69/9/2, 72/6/2], max_t 6.48, deterministic, pack_ok, reach, start_reach, "
            + "seated, pay_waits, balls_on_board, fired 12, landed 12, flying_left 0, chips_ok, drawn_max 8, client_misfits 0, server_misfits 0, cache [6,2,10], start_launch_ok, "
            + "zoomed, unzoomed, stood, ok; _wb_pach: other taken, fired 3, held >= 3, nudges [\"\"x3], tilt, fire_tilted disabled, freed", prebuilt: true);

        /// <summary>Godot casino_pegdrop's natural spread (seed 77, 150 launches a start bin), per slot.</summary>
        static readonly long[] GodotPegNatural = { 486, 153, 190, 179, 178, 182, 432 };

        /// <summary>casino_pegdrop: the ball sim is deterministic and never sticks, every start bin reaches every slot (the same
        /// spread as Godot's from the same seed), a packed ball survives the trip; 3000 full drops (roll, a cached launch from a
        /// random spot, the sim) all land where the server said. Then for real by buttons: a drop at the default bet in at DROP AT
        /// 2 (held, the camera follows the ball, it lands, pays stake x slot, the camera goes back to the stand's vantage); 100 on
        /// a forced 10x in at DROP AT 5 (it goes in on the right) pays 1000; two players drop at once and both are paid; walking
        /// off mid-drop gives the camera back. (The 200k-roll odds are Core's golden: PegdropRules.LabRtp.)</summary>
        [UnityTest]
        public IEnumerator Pegdrop() => Run("casino_pegdrop", 60, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var P = Tbl<PegdropTable>(c, PegdropTable.Tid);
            var m = lab.M;
            var w = c.WalletOf(1)!;
            if (lab.At(0.3))
            {
                var r = new GodotRng(77);
                double maxT = 0.0;
                long stuck = 0;
                var natural = new long[7];
                bool reach = true;
                for (int b = 0; b < PP.Bins; b++)
                {
                    var cnt = new int[7];
                    for (int k = 0; k < 150; k++)
                    {
                        int lu = (int)Math.Clamp((long)((b + r.Randf()) / (double)PP.Bins * 1024.0), 0, 1023);
                        int lv = (int)(r.Randi() % 256);
                        int sd = (int)(r.Randi() % 65536);
                        var res = PP.Sim(lu, lv, sd, false);
                        cnt[res.Slot]++;
                        natural[res.Slot]++;
                        maxT = Math.Max(maxT, res.T);
                        if (res.T >= PP.MaxT - 0.01)
                            stuck++;
                    }
                    foreach (var x in cnt)
                        reach = reach && x > 0;
                }
                bool asGodot = true;
                var nl = new List<object?>();
                for (int k = 0; k < 7; k++)
                {
                    nl.Add(natural[k]);
                    asGodot = asGodot && natural[k] == GodotPegNatural[k];
                }
                m["natural"] = nl;
                m["natural_as_godot"] = asGodot;
                m["max_t"] = maxT;
                m["stuck"] = stuck;
                m["reach"] = reach;
                var a1 = PP.Sim(300, 100, 1234);
                var a2 = PP.Sim(300, 100, 1234);
                bool det = a1.Slot == a2.Slot && a1.Path.Count == a2.Path.Count && a1.Hits.Count == a2.Hits.Count;
                for (int i = 0; det && i < a1.Path.Count; i++)
                    det = a1.Path[i] == a2.Path[i];
                for (int i = 0; det && i < a1.Hits.Count; i++)
                    det = a1.Hits[i] == a2.Hits[i];
                m["deterministic"] = det;
                var u = PP.Unpack(PP.Pack(6, 3, 1023, 255, 65535, 1.5));
                m["pack_ok"] = (long)u[0] == 6 && (long)u[1] == 3 && (long)u[2] == 1023 && (long)u[3] == 255 && (long)u[4] == 65535 && (double)u[5] == 1.5;
                // Full drops through the server path: roll, a cached launch from a random spot, the real sim
                P.LabSeed(99);
                for (int bb = 0; bb < PP.Bins; bb++)   // (the server warms its cache a few sims a tick; the lab needs all of it now)
                    for (int g = 0; !P.CacheReady(bb) && g < 20000; g++)
                        P.WarmOne(bb);
                long landOk = 0, back = 0, shifted = 0;
                double ride = 0.0;
                var dist = new long[7];
                for (int k = 0; k < 3000; k++)
                {
                    int lu = (int)(r.Randi() % 1024);
                    int s = P.RollSlot();
                    var ln = P.LaunchFor(PP.BinOf(lu), s);
                    if (ln == null)
                        continue;
                    var res = PP.Sim(ln.Value.Lu, ln.Value.Lv, ln.Value.Sd, false);
                    if (res.Slot == s)
                        landOk++;
                    if (PP.BinOf(ln.Value.Lu) != PP.BinOf(lu))
                        shifted++;
                    dist[s]++;
                    back += PP.Pays[s];
                    ride += res.T;
                }
                m["drops_landed_right"] = landOk;
                m["drops_dist"] = new List<object?>(Array.ConvertAll(dist, x => (object?)x));
                m["drops_rtp"] = Math.Round(back / 3000.0, 3);
                m["drops_shifted_bin"] = shifted;
                m["avg_ride_s"] = Math.Round(ride / 3000.0 + PP.DropT, 2);
                w.Chips = 1000;
                w.Earned = 10;
                y.Respawn(me, PegdropTable.StandSpot() + new Vec3(0, 1.0f, 0));
                m["_st"] = "drop";
                m["_tt"] = 0.0;
                return;
            }
            if (lab.T < 0.4 || !m.ContainsKey("_st"))
                return;
            P.ClientTick(1.0 / 60.0);   // (the lab ticks 60 times a frame: keep my client's balls in step with the server's)
            double tt = (double)m["_tt"]! + 1.0 / 60.0;
            m["_tt"] = tt;
            void Stage(string s) { m["_st"] = s; m["_tt"] = 0.0; }
            switch ((string)m["_st"]!)
            {
                case "drop":   // a real drop at the default bet, in at the left (DROP AT 2)
                    if (tt < 0.02)
                    {
                        m["at_press"] = Bpt(c, 1, PegdropTable.Tid, "at1");
                        m["drop_press"] = Bpt(c, 1, PegdropTable.Tid, "drop");
                    }
                    else if (tt > 0.2 && !m.ContainsKey("held"))
                    {
                        m["held"] = c.HeldOn(PegdropTable.Tid, 1);
                        m["chips_after_bet"] = c.ChipsOf(1);
                        m["flying"] = (long)P.Flying.Count;
                        m["_slot"] = P.Flying.Count > 0 ? P.Flying[0].Slot : -1;
                    }
                    else if (tt > 1.0 && !m.ContainsKey("cam_falling"))
                    {
                        m["cam_falling"] = CamOf(c, me);
                        var b = P.MyBall();
                        m["ball_on_board"] = b != null && PegdropTable.BallAt(b.Path, b.T).Y < PP.EntryV + 0.3;
                    }
                    else if (m.ContainsKey("cam_falling") && P.Flying.Count == 0 && !m.ContainsKey("_landed"))
                    {
                        m["_landed"] = tt;
                        int s = (int)m["_slot"]!;
                        m["slot"] = (long)s;
                        m["ride_s"] = Math.Round(tt, 2);
                        m["paid_right"] = s >= 0 && c.ChipsOf(1) == 1000 - PP.Cost + PP.Cost * PP.Pays[s];
                    }
                    else if (m.ContainsKey("_landed") && tt > (double)m["_landed"]! + 0.25)
                    {
                        m["cam_after_land"] = CamOf(c, me);   // (back to the stand's vantage: you look round yourself)
                        Stage("force");
                    }
                    else if (tt > 20.0)
                    {
                        m["drop_stuck"] = true;
                        lab.Done = true;
                    }
                    break;
                case "force":   // keypad 1 0 0, DROP AT 5, a forced 10x
                    if (tt < 0.02)
                    {
                        w.Chips = 1000;
                        foreach (var b in new[] { "kC", "k1", "k0", "k0", "at4" })
                            Bpt(c, 1, PegdropTable.Tid, b);
                    }
                    else if (tt > 0.2 && !m.ContainsKey("bet_now"))
                    {
                        m["bet_now"] = P.BetFor(1);
                        m["pos"] = (long)P.PosOf.Get(1, -1);
                        P.ForceSlot = 3;
                        m["force_press"] = Bpt(c, 1, PegdropTable.Tid, "drop");
                    }
                    else if (tt > 0.4 && !m.ContainsKey("force_held"))
                        m["force_held"] = c.HeldOn(PegdropTable.Tid, 1);
                    else if (tt > 1.0 && !m.ContainsKey("right_side"))
                    {
                        var b = P.MyBall();
                        m["right_side"] = b != null && b.Path.Count > 0 && b.Path[0].X > PP.W * 0.5;
                    }
                    else if (m.ContainsKey("right_side") && P.Flying.Count == 0 && !m.ContainsKey("force_paid"))
                    {
                        m["force_paid"] = c.ChipsOf(1);
                        Stage("two");
                    }
                    else if (tt > 20.0)
                    {
                        m["force_stuck"] = true;
                        lab.Done = true;
                    }
                    break;
                case "two":   // two players at once, then walk off mid-drop
                    if (tt < 0.02)
                    {
                        w.Chips = 1000;
                        foreach (var b in new[] { "kC", "k5", "k0" })
                            Bpt(c, 1, PegdropTable.Tid, b);
                        Dummy(gs, 904, PegdropTable.StandSpot() + new Vec3(0.7f, 1.0f, 0));
                    }
                    else if (tt > 0.3 && tt < 0.32)
                    {
                        c.WalletOf(904)!.Chips = 1000;
                        m["two_press"] = Bpt(c, 1, PegdropTable.Tid, "drop") + "|" + Bpt(c, 904, PegdropTable.Tid, "drop");
                    }
                    else if (tt > 0.5 && !m.ContainsKey("two_flying"))
                    {
                        var s2 = new List<(int Pid, int Slot)>();
                        foreach (var f in P.Flying)
                            s2.Add((f.Pid, f.Slot));
                        m["_s2"] = s2;
                        m["two_flying"] = (long)s2.Count;
                    }
                    else if (tt > 1.2 && !m.ContainsKey("cam_two"))
                    {
                        m["cam_two"] = CamOf(c, me);
                        y.Respawn(me, L.At(new Vec3(-8.0f, 1.0f, -3.0f)));   // walk off
                    }
                    else if (tt > 1.5 && !m.ContainsKey("cam_walked_off"))
                    {
                        m["cam_walked_off"] = CamOf(c, me);
                        m["still_flying"] = (long)P.Flying.Count;
                    }
                    else if (m.ContainsKey("cam_walked_off") && P.Flying.Count == 0)
                    {
                        var want = new Dictionary<int, long> { [1] = 1000, [904] = 1000 };
                        foreach (var e in (List<(int Pid, int Slot)>)m["_s2"]!)
                            want[e.Pid] = 1000 - PP.Cost + PP.Cost * PP.Pays[e.Slot];
                        m["two_paid"] = c.ChipsOf(1) == want[1] && c.ChipsOf(904) == want[904];
                        m["client_misfits"] = (long)P.ClientMisfits;
                        m["server_misfits"] = (long)P.St.Misfit;
                        m["max_shift_m"] = P.St.MaxShift;
                        m["drawn_max"] = (long)P.DrawnMax;
                        lab.Ok = (bool)m["deterministic"]! && (bool)m["pack_ok"]! && (bool)m["reach"]! && (long)m["stuck"]! == 0 && (bool)m["natural_as_godot"]!
                            && (long)m["drops_landed_right"]! == 3000 && Math.Abs((double)m["drops_rtp"]! - 0.94) < 0.1
                            && (string)m["at_press"]! == "" && (string)m["drop_press"]! == ""
                            && (long)m["held"]! == PP.Cost && (long)m["chips_after_bet"]! == 1000 - PP.Cost && (long)m["flying"]! == 1
                            && (string)m["cam_falling"]! == PegdropTable.Tid && (bool)m["ball_on_board"]! && (bool)m["paid_right"]! && (string)m["cam_after_land"]! == "pegdrop/look"
                            && (long)m["bet_now"]! == 100 && (long)m["pos"]! == 4 && (string)m["force_press"]! == "" && (long)m["force_held"]! == 100 && (bool)m["right_side"]!
                            && (long)m["force_paid"]! == 1000 - 100 + 100 * 10
                            && (string)m["two_press"]! == "|" && (long)m["two_flying"]! == 2 && (string)m["cam_two"]! == PegdropTable.Tid && (string)m["cam_walked_off"]! == ""
                            && (long)m["still_flying"]! > 0 && (bool)m["two_paid"]! && (long)m["client_misfits"]! == 0 && (long)m["server_misfits"]! == 0 && (long)m["drawn_max"]! >= 2;
                        lab.Done = true;
                    }
                    else if (tt > 25.0)
                    {
                        m["two_stuck"] = true;
                        lab.Done = true;
                    }
                    break;
            }
        }, "natural [486,153,190,179,178,182,432], max_t 9.48, stuck 0, reach, deterministic, pack_ok, drops_landed_right 3000, drops_dist [852,446,154,93,171,419,865], drops_rtp 0.92, "
            + "drops_shifted_bin 24, avg_ride_s 5.02, held 50, chips_after_bet 950, flying 1, cam_falling pegdrop, ball_on_board, slot 6, ride_s 3.82, paid_right, cam_after_land pegdrop/look, "
            + "bet_now 100, force_held 100, force_paid 1900, two_flying 2, cam_two pegdrop, cam_walked_off \"\", still_flying 2, two_paid, client_misfits 0, server_misfits 0, max_shift_m 0.25, "
            + "drawn_max 3, ok; _wb_peg: pos 4, right_side", prebuilt: true);
    }
}
