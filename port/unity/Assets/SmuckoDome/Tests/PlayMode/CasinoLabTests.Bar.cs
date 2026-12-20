using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using UnityEngine;
using UnityEngine.TestTools;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>EARL'S (P4-CAS-38 / 39): drunk (casino_lab.gd:594-688) and casino_bar's rail half (lounge_lab.gd:390-470).</summary>
    public partial class CasinoLabTests
    {
        static void DrinkAll(BarTable bar, PlayerBody me, int i)
        {
            var e = bar.LabMug(me, i);
            for (int k = 0; k < 3; k++)
                bar.Sip(me, e);
            me.Release();
            bar.LabDrop(e.Eid);
        }

        static bool ModsAre(PlayerBody me, GdDict<string, double> want)
        {
            if (me.Mods.Count != want.Count)
                return false;
            foreach (var kv in want)
                if (!me.Mods.TryGetValue(kv.Key, out var v) || v != kv.Value)
                    return false;
            return true;
        }

        /// <summary>drunk: a SUDS ordered on the rail (10 chips), Earl slides it down to you, three sips = 18 buzz; the levels,
        /// voices and PlayerBody.Mods at each buzz; 1 per 4 s wears off; water -20 over 10 s (and cures hiccups); coffee -40
        /// over 15 s with the jitters' voice; LEGLESS passes you out 8 s, you wake at 60, cut off: a beer refused, water fine.
        /// (Godot's screen-effects and hangover parts are the vision card's and the next match's: not here.)</summary>
        [UnityTest]
        public IEnumerator Drunk() => Run("drunk", 53, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var bar = c.Bar;
            var m = lab.M;
            if (lab.At(0.3))
            {
                c.WalletOf(1)!.Chips = 5000;
                bar.LabSeed(5);
                y.Respawn(me, BarTable.DrinkSpot(0) + new Vec3(0, 1.0f, 0));
                me.Facing = Vec3.UnitX;
                bar.WildChance = 0f;
            }
            else if (lab.At(0.6))
                m["order_press"] = Bpt(c, 1, "bar", "d0");
            else if (lab.At(0.7))
                m["chips_after_order"] = c.ChipsOf(1);
            else if (lab.At(3.0))
                m["making_not_yet"] = bar.MakingNow != null && bar.MakingNow.Pid == 1 && bar.Served == 0;   // (Lilith is still making it)
            else if (lab.At(6.0))
            {
                IEntity? best = null;
                foreach (var id in bar.Mugs.Keys())
                    if (gs.Entities.TryGetValue(id, out var e) && e != null && e.Valid)
                        best = e;
                m["served"] = (long)bar.Served;
                m["mug_near"] = best != null && Math.Abs(best.Position.Z - me.Position.Z) < 1.5f && best.Position.Y > L.C.Y + CasinoRoom.BarH - 0.2f;
                if (best != null)
                {
                    me.Grab(best);
                    m["_mug"] = best;
                }
            }
            else if (lab.At(6.2) || lab.At(6.4) || lab.At(6.6))
                gs.Inputs[1] = new SmuckoDome.Core.Net.InputFrame { Held = SmuckoDome.Core.Net.Buttons.Use, Aim = me.Aim, CamOrigin = GdVec.Inf };   // a sip ({use})
            else if (lab.At(6.8))
            {
                m["buzz_one_mug"] = Math.Round(bar.BuzzOf(1), 2);
                m["mug_empty"] = m.TryGetValue("_mug", out var mo) && mo is IEntity me0 && bar.Mugs.TryGetValue(me0.Eid, out var mg) && mg.Sips == 0;
                me.Release();
                var lv = new List<object?>();
                var vf = new List<object?>();
                bool modsOk = true;
                foreach (var b in new[] { 10.0, 19.0, 20.0, 44.0, 45.0, 70.0, 89.0 })
                {
                    bar.Buzz[1] = b;
                    bar.LabTickPlayer(me, 0.0);
                    lv.Add((long)bar.LevelOf(1));
                    vf.Add(c.VoiceFx(1));
                    modsOk = modsOk && ModsAre(me, BarTable.ModsFor(bar.LevelOf(1)));
                }
                m["levels"] = lv;
                m["voices"] = vf;
                m["mods_ok"] = modsOk;
                bar.Buzz[1] = 50.0;
            }
            else if (lab.At(12.8))
            {
                m["decay_6s"] = Math.Round(50.0 - bar.BuzzOf(1), 2);   // expect 1.5
                bar.Buzz[1] = 50.0;
                DrinkAll(bar, me, 7);   // water: -20 over 10 s
            }
            else if (lab.At(22.9))
            {
                m["water_10s"] = Math.Round(50.0 - bar.BuzzOf(1), 2);   // expect 20 + 2.5
                m["water_cures"] = bar.NoHic.ContainsKey(1);
                bar.Buzz[1] = 70.0;
                DrinkAll(bar, me, 8);   // coffee: -40 over 15 s, jitters
                m["coffee_voice"] = c.VoiceFx(1);
            }
            else if (lab.At(38.0))
            {
                m["coffee_15s"] = Math.Round(70.0 - bar.BuzzOf(1), 2);   // expect 40 + 3.75
                bar.Buzz[1] = 88.0;
                DrinkAll(bar, me, 0);
                bar.LabTickPlayer(me, 0.0);
                m["asleep"] = bar.Asleep.ContainsKey(1);
            }
            else if (lab.At(38.5))
            {
                m["knocked"] = Math.Round(me.Knocked, 2);
                m["asleep_voice"] = c.VoiceFx(1);
            }
            else if (lab.At(47.0))
            {
                m["awake"] = !bar.Asleep.ContainsKey(1);
                m["wake_buzz"] = Math.Round(bar.BuzzOf(1), 2);
                m["cut"] = bar.O.Cut.Has(1);
                m["refused"] = bar.Order(1, 0);
                m["water_ok"] = bar.Order(1, 7);
                var lvs = (List<object?>)m["levels"]!;
                var vfs = (List<object?>)m["voices"]!;
                lab.Ok = (long)m["chips_after_order"]! == 4990 && (bool)m["making_not_yet"]! && (long)m["served"]! >= 1 && (bool)m["mug_near"]! && Math.Abs((double)m["buzz_one_mug"]! - 18.0) < 0.4
                    && (bool)m["mug_empty"]! && GdJson.Stringify(lvs) == "[0,0,1,1,2,3,3]" && GdJson.Stringify(vfs) == "[\"\",\"\",\"tipsy\",\"tipsy\",\"drunk\",\"wasted\",\"wasted\"]"
                    && (bool)m["mods_ok"]! && Math.Abs((double)m["decay_6s"]! - 1.5) < 0.3 && Math.Abs((double)m["water_10s"]! - 22.5) < 0.8 && (bool)m["water_cures"]!
                    && (string)m["coffee_voice"]! == "panic" && Math.Abs((double)m["coffee_15s"]! - 43.75) < 1.0 && (bool)m["asleep"]! && (double)m["knocked"]! > 7.0
                    && (string)m["asleep_voice"]! == "" && (bool)m["awake"]! && Math.Abs((double)m["wake_buzz"]! - 60.0) < 1.0 && (bool)m["cut"]!
                    && (string)m["refused"]! == "cut" && (string)m["water_ok"]! == "";
                lab.Done = true;
            }
        }, "chips_after_order 4990, making_not_yet (port: Lilith's 4-6 s routine), served 1, mug_near, buzz_one_mug 18, mug_empty, levels [0,0,1,1,2,3,3], voices [\"\",\"\",tipsy,tipsy,drunk,wasted,wasted], mods_ok, decay_6s 1.5, water_10s 22.5, water_cures, coffee_voice panic, coffee_15s 43.75, asleep, knocked > 7, awake, wake_buzz 60, cut, refused cut, water_ok \"\", ok", prebuilt: true);

        /// <summary>casino_bar, the rail half (the stools are the lounge's, CAS-40): the counter's shape, every drink on the rail
        /// orders from in front of its button and Earl serves it, the bell rings a round; Earl stands in the aisle in nothing
        /// solid.</summary>
        [UnityTest]
        public IEnumerator BarRail() => Run("casino_bar", 120, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var bar = c.Bar;
            var m = lab.M;
            if (lab.At(0.3))
            {
                c.WalletOf(1)!.Chips = 5000;
                m["counter_len"] = Math.Round((double)(CasinoRoom.BarZ1 - CasinoRoom.BarZ0), 2);
                m["return_len"] = Math.Round((double)(CasinoRoom.RetX1 - CasinoRoom.BarX), 2);
                bool on = true;
                for (int k = 0; k < BarTable.RailCount; k++)
                    on = on && BarTable.RailZ(k) > CasinoRoom.BarZ0 + 0.2f && BarTable.RailZ(k) < CasinoRoom.BarZ1 - 0.2f;
                m["rail_on_counter"] = on && BarTable.RailGap >= 0.42f;
                var earl = L.At(new Vec3(CasinoRoom.EarlX, 0.85f, BarTable.EarlZ));
                bool aisle = CasinoRoom.EarlX > CasinoRoom.BarX + CasinoRoom.BarD * 0.5f + 0.3f && CasinoRoom.EarlX < CasinoRoom.ShelfX - 0.35f - 0.3f
                    && BarTable.EarlZ > CasinoRoom.BackZ0 && BarTable.EarlZ < CasinoRoom.BackZ1;
                _scene = me.gameObject.scene.GetPhysicsScene();
                m["earl"] = new List<object?> { aisle, Solid(earl.ToUnity(), true) ? 1L : 0L };
                m["_k"] = 0;
                m["_t0"] = lab.T;
                bar.WildChance = 0f;
            }
            else if (lab.T > 0.3 && !m.ContainsKey("drinks_done"))
            {
                int i = (int)m["_k"]!;
                double since = lab.T - (double)m["_t0"]!;
                if (!m.ContainsKey("_ph"))
                {
                    y.Respawn(me, BarTable.DrinkSpot(i) + new Vec3(0, 1.0f, 0));
                    bar.O.Cut.Remove(1);
                    bar.Buzz[1] = 0.0;
                    m["_served0"] = bar.Served;
                    m["_ph"] = 1;
                    m["_t0"] = lab.T;
                }
                else if ((int)m["_ph"]! == 1 && since > 0.3)
                {
                    string r = Bpt(c, 1, "bar", "d" + i);
                    if (r != "")
                        m["fail_order" + i] = r;
                    m["_ph"] = 2;
                    m["_t0"] = lab.T;
                }
                else if ((int)m["_ph"]! == 2 && (since > 7.0 || (bar.Served > (int)m["_served0"]! && bar.MakingNow == null)))   // (Lilith's 4-6 s routine)
                {
                    if (bar.Served <= (int)m["_served0"]!)
                        m["fail_served" + i] = bar.Served;
                    c.Btn.Drop(1);
                    foreach (var id in bar.Mugs.Keys())
                        bar.LabDrop(id);
                    m.Remove("_ph");
                    m["_k"] = i + 1;
                    if (i + 1 >= BarRules.Drinks.Length)
                    {
                        m["drinks_done"] = (long)(i + 1);
                        y.Respawn(me, BarTable.BellSpot() + new Vec3(0, 1.0f, 0));
                        m["_t0"] = lab.T;
                    }
                }
            }
            else if (m.ContainsKey("drinks_done") && !m.ContainsKey("bell") && lab.T - (double)m["_t0"]! > 0.3)
            {
                bar.WildChance = 0.08f;
                m["bell"] = Bpt(c, 1, "bar", "bell");
                bool fails = false;
                foreach (var k in m.Keys)
                    fails |= k.StartsWith("fail", StringComparison.Ordinal);
                var earl = (List<object?>)m["earl"]!;
                lab.Ok = !fails && (double)m["counter_len"]! <= 9.0 && (double)m["return_len"]! <= 3.5 && (bool)m["rail_on_counter"]!
                    && (long)m["drinks_done"]! == BarRules.Drinks.Length && (string)m["bell"]! == "" && (bool)earl[0]! && (long)earl[1]! == 0;
                lab.Done = true;
            }
        }, "counter_len 8.2, return_len 2.8, rail_on_counter, drinks_done 11, bell \"\", earl [true, 0], ok", prebuilt: true);

        /// <summary>bar.gd:634-637: shouting at the counter orders the nearest drink, to the front of the queue, once
        /// per 4 s (the voice level is faked: no mic in a test).</summary>
        [UnityTest]
        public IEnumerator BarShout() => Run("casino_bar", 20, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var bar = c.Bar;
            var m = lab.M;
            if (lab.At(0.3))
            {
                c.WalletOf(1)!.Chips = 5000;
                bar.O.Cut.Remove(1);
                bar.Buzz[1] = 0.0;
                y.Respawn(me, BarTable.DrinkSpot(2) + new Vec3(0, 1.0f, 0));
                m["_t0"] = lab.T;
                m["_served0"] = bar.Served;
                m["near"] = (long)BarTable.DrinkNear(BarTable.DrinkSpot(2), BarRules.Drinks.Length);
                bar.VoiceLevel = pid => pid == 1 && lab.T - (double)m["_t0"]! > 0.5 && lab.T - (double)m["_t0"]! < 2.5 ? BarTable.Shout * 2.0 : 0.0;   // (one shout's worth: the 4 s cooldown holds)
            }
            else if (m.ContainsKey("_t0") && lab.T - (double)m["_t0"]! > 7.0 && !lab.Done)   // (shouted at 0.5 s; Lilith's routine takes 4-6 s)
            {
                m["at_counter"] = BarTable.AtCounter(me.Position);
                m["shouts"] = bar.Shouts;
                m["served"] = bar.Served - (int)m["_served0"]!;
                lab.Ok = (long)m["near"]! == 2 && (bool)m["at_counter"]! && bar.Shouts == 1 && bar.Served > (int)m["_served0"]!;
                lab.Done = true;
            }
        }, "near 2, at_counter, shouts 1 (the 4 s cooldown), served, ok", prebuilt: true);

        /// <summary>Lilith's realistic serving (port, the owner 2026-12-19): one order at a time in queue order, a shout
        /// jumps the queue, each takes 4-6 s (Core BarRules.ServePlan), the drink comes out at the release and slides to its
        /// buyer; the host's own client hears one _c_make per order with the server's legs; the buyer's rail state says
        /// how many are ahead.</summary>
        [UnityTest]
        public IEnumerator BarServeRoutine() => Run("bar_serve_routine", 40, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var bar = c.Bar;
            var m = lab.M;
            if (lab.At(0.3))
            {
                c.WalletOf(1)!.Chips = 5000;
                y.Respawn(me, BarTable.DrinkSpot(0) + new Vec3(0, 1.0f, 0));
                Dummy(gs, 950, BarTable.DrinkSpot(5) + new Vec3(0, 1.0f, 0));
                Dummy(gs, 951, BarTable.DrinkSpot(2) + new Vec3(0, 1.0f, 0));
                c.WalletOf(950)!.Chips = 1000;
                c.WalletOf(951)!.Chips = 1000;
                bar.LabSeed(11);
                bar.WildChance = 0f;   // (no wild slide: its free re-pour would add a fourth serve)
                m["_order"] = new List<object?>();
                m["_starts"] = new List<object?>();
                m["_seen0"] = bar.MakesSeen;
            }
            else if (lab.At(0.6))
            {
                m["order_me"] = bar.Order(1, 0);          // SUDS (the taps): she starts on it at the next tick
            }
            else if (lab.At(0.7))
            {
                m["order_950"] = bar.Order(950, 4);       // HOT SAUCE SHOT (the shelf)
                m["order_951"] = bar.Order(951, 7, true); // WATER, shouted: ahead of 950
                m["me_making"] = bar.MakingNow != null && bar.MakingNow.Pid == 1;
                var (d950, a950) = bar.OrderOf(950);
                var (d951, a951) = bar.OrderOf(951);
                m["ahead"] = new List<object?> { (long)a951, (long)a950 };
                m["drinks"] = new List<object?> { (long)d951, (long)d950 };
                m["again_ok"] = bar.Order(1, 1);          // she's making mine: a second one may queue (not "queued")
                bar.O.Queue.RemoveAll(q => q.Pid == 1);   // (just the three for the timing below)
            }
            else if (lab.T > 0.7 && !lab.Done)
            {
                var mk = bar.MakingNow;
                var starts = (List<object?>)m["_starts"]!;
                if (mk != null && (starts.Count == 0 || !ReferenceEquals(m["_mk"], mk)))
                {
                    m["_mk"] = mk;
                    starts.Add(lab.T);
                    ((List<object?>)m["_order"]!).Add((long)mk.Pid);
                    m["_total" + starts.Count] = mk.Legs.Total;
                    var cm = bar.ClientMaking;   // (the host's own client got the same order and worked out the same legs)
                    if (cm == null || cm.Pid != mk.Pid || Math.Abs(cm.Legs.Total - mk.Legs.Total) > 1e-9 || Math.Abs(cm.Legs.Release - mk.Legs.Release) > 1e-9)
                        m["fail_client_legs" + starts.Count] = true;
                }
                if (lab.T > 1.2 && lab.T < 1.3 && !m.ContainsKey("my_ord"))
                    m["my_ord"] = bar.MyBar.ContainsKey("ord") ? (long)SmuckoDome.Core.Gd.GdVar.Int(bar.MyBar["ord"]) : -1L;   // (the rail's order light)
                if (bar.Served >= 1 && !m.ContainsKey("first_served_at"))
                {
                    m["first_served_at"] = Math.Round(lab.T - 0.6, 2);
                    m["_first_served_t"] = lab.T;
                }
                if (m.ContainsKey("_first_served_t") && !m.ContainsKey("mug_near") && lab.T - (double)m["_first_served_t"]! > 0.8)
                {
                    IEntity? best = null;
                    foreach (var kv in bar.Mugs)
                        if (kv.Value.By == 1 && gs.Entities.TryGetValue(kv.Key, out var e) && e != null && e.Valid)
                            best = e;
                    m["mug_near"] = best != null && Math.Abs(best.Position.Z - me.Position.Z) < 1.5f && best.Position.Y > L.C.Y + CasinoRoom.BarH - 0.2f;
                }
                if (bar.Served >= 3 && bar.MakingNow == null)
                {
                    m["served_all_at"] = Math.Round(lab.T - 0.6, 2);
                    m["order"] = m["_order"];
                    m["client_makes"] = (long)(bar.MakesSeen - (int)m["_seen0"]!);
                    bool totals = true;
                    for (int k = 1; k <= 3; k++)
                        totals &= m.TryGetValue("_total" + k, out var tt) && (double)tt! >= BarRules.ServeMin - 1e-6 && (double)tt! <= BarRules.ServeMax + 1e-6;
                    m["totals_4_6"] = totals;
                    bool fails = false;
                    foreach (var k in m.Keys)
                        fails |= k.StartsWith("fail", StringComparison.Ordinal);
                    double first = (double)m["first_served_at"]!, all = (double)m["served_all_at"]!;
                    lab.Ok = !fails && (string)m["order_me"]! == "" && (string)m["order_950"]! == "" && (string)m["order_951"]! == "" && (bool)m["me_making"]!
                        && GdJson.Stringify(m["ahead"]) == "[1,2]" && GdJson.Stringify(m["drinks"]) == "[7,4]" && (string)m["again_ok"]! == ""
                        && GdJson.Stringify(m["order"]) == "[1,951,950]" && (long)m["client_makes"]! == 3 && totals
                        && (long)m["my_ord"]! == 0 && first >= BarRules.ServeMin - BarRules.ServeSlide && first <= BarRules.ServeMax
                        && all >= 3 * BarRules.ServeMin - 0.1 && all <= 3 * BarRules.ServeMax + 0.2 && m.TryGetValue("mug_near", out var mn) && (bool)mn!;
                    lab.Done = true;
                }
            }
        }, "port only: order [1,951,950] (a shout jumps the queue), ahead [1,2], each serve 4-6 s, the first drink out after 3.2-6 s, 3 _c_make on the host's client with the server's legs, my_ord 0, mug_near, ok", prebuilt: true);
    }
}
