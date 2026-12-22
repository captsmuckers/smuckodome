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
        /// over 15 s with the jitters' voice; LEGLESS passes you out 8 s, you wake at 60, and a beer is served (no cut-off, the owner 2026-12-20): her brain is told
        /// you just woke up and passed out once tonight.
        /// (Godot's screen-effects and hangover parts are the vision card's and the next match's: not here.)</summary>
        [UnityTest]
        public IEnumerator Drunk() => Run("drunk", 72, (lab, gs, y, me) =>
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
            }
            else if (lab.At(0.6))
                gs.Chat.Say(1, "A SUDS, please", false);   // (ordered by talking to her: no drink buttons, 2026-12-20)
            else if (lab.At(1.5))
                m["chips_after_order"] = c.ChipsOf(1);
            else if (lab.At(3))
                m["making_not_yet"] = bar.MakingNow != null && bar.MakingNow.Pid == 1 && bar.Served == 0;   // (Lilith is still making it)
            else if (lab.At(24))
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
            else if (lab.At(24.2) || lab.At(24.4) || lab.At(24.6))
                gs.Inputs[1] = new SmuckoDome.Core.Net.InputFrame { Held = SmuckoDome.Core.Net.Buttons.Use, Aim = me.Aim, CamOrigin = GdVec.Inf };   // a sip ({use})
            else if (lab.At(24.8))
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
            else if (lab.At(30.8))
            {
                m["decay_6s"] = Math.Round(50.0 - bar.BuzzOf(1), 2);   // expect 1.5
                bar.Buzz[1] = 50.0;
                DrinkAll(bar, me, 7);   // water: -20 over 10 s
            }
            else if (lab.At(40.9))
            {
                m["water_10s"] = Math.Round(50.0 - bar.BuzzOf(1), 2);   // expect 20 + 2.5
                m["water_cures"] = bar.NoHic.ContainsKey(1);
                bar.Buzz[1] = 70.0;
                DrinkAll(bar, me, 8);   // coffee: -40 over 15 s, jitters
                m["coffee_voice"] = c.VoiceFx(1);
            }
            else if (lab.At(56))
            {
                m["coffee_15s"] = Math.Round(70.0 - bar.BuzzOf(1), 2);   // expect 40 + 3.75
                bar.Buzz[1] = 88.0;
                DrinkAll(bar, me, 0);
                bar.LabTickPlayer(me, 0.0);
                m["asleep"] = bar.Asleep.ContainsKey(1);
            }
            else if (lab.At(56.5))
            {
                m["knocked"] = Math.Round(me.Knocked, 2);
                m["asleep_voice"] = c.VoiceFx(1);
            }
            else if (lab.At(65))
            {
                m["awake"] = !bar.Asleep.ContainsKey(1);
                m["wake_buzz"] = Math.Round(bar.BuzzOf(1), 2);
                var st = bar.Talk.StateFor(1);
                m["woke"] = st.JustWokeUp;
                m["knocked_out"] = (long)st.KnockedOut;
                m["beer_ok"] = bar.Order(1, 0);
                var lvs = (List<object?>)m["levels"]!;
                var vfs = (List<object?>)m["voices"]!;
                lab.Ok = (long)m["chips_after_order"]! == 4990 && (bool)m["making_not_yet"]! && (long)m["served"]! >= 1 && (bool)m["mug_near"]! && Math.Abs((double)m["buzz_one_mug"]! - 18.0) < 0.4
                    && (bool)m["mug_empty"]! && GdJson.Stringify(lvs) == "[0,0,1,1,2,3,3]" && GdJson.Stringify(vfs) == "[\"\",\"\",\"tipsy\",\"tipsy\",\"drunk\",\"wasted\",\"wasted\"]"
                    && (bool)m["mods_ok"]! && Math.Abs((double)m["decay_6s"]! - 1.5) < 0.3 && Math.Abs((double)m["water_10s"]! - 22.5) < 0.8 && (bool)m["water_cures"]!
                    && (string)m["coffee_voice"]! == "panic" && Math.Abs((double)m["coffee_15s"]! - 43.75) < 1.0 && (bool)m["asleep"]! && (double)m["knocked"]! > 7.0
                    && (string)m["asleep_voice"]! == "" && (bool)m["awake"]! && Math.Abs((double)m["wake_buzz"]! - 60.0) < 1.0 && (bool)m["woke"]!
                    && (long)m["knocked_out"]! == 1 && (string)m["beer_ok"]! == "";
                lab.Done = true;
            }
        }, "chips_after_order 4990, making_not_yet (port: Lilith's slow routine, ordered by talking), served 1, mug_near, buzz_one_mug 18, mug_empty, levels [0,0,1,1,2,3,3], voices [\"\",\"\",tipsy,tipsy,drunk,wasted,wasted], mods_ok, decay_6s 1.5, water_10s 22.5, water_cures, coffee_voice panic, coffee_15s 43.75, asleep, knocked > 7, awake, wake_buzz 60, woke, knocked_out 1, beer_ok \"\" (no cut-off), ok", prebuilt: true);

        /// <summary>casino_bar, the rail half (the stools are the lounge's, CAS-40), the port's way (2026-12-20: no drink buttons):
        /// the counter's shape; the rail has only its LEDs and the bell; every drink on the menu is ordered by saying its name
        /// at the counter (with the AI off: the scripted brain), charged at its price and taken into her routine; the bell rings
        /// a round; Lilith stands in the aisle in nothing solid.</summary>
        [UnityTest]
        public IEnumerator BarRail() => Run("casino_bar", 90, (lab, gs, y, me) =>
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
                bool on = true;
                for (int k = 0; k < BarTable.RailCount; k++)
                    on = on && BarTable.RailZ(k) > CasinoRoom.BarZ0 + 0.2f && BarTable.RailZ(k) < CasinoRoom.BarZ1 - 0.2f;
                m["rail_on_counter"] = on && BarTable.RailGap >= 0.36f;   // (LILITH'S smaller counter: its 11 drink places and the bell, 0.38 m apart)
                var earl = L.At(new Vec3(CasinoRoom.LilithX, 0.85f, BarTable.HomeZ));
                bool aisle = BarTable.InAisle(CasinoRoom.LilithX, BarTable.HomeZ);
                _scene = me.gameObject.scene.GetPhysicsScene();
                m["earl"] = new List<object?> { aisle, Solid(earl.ToUnity(), true) ? 1L : 0L };
                int drinkButtons = 0;
                foreach (var key in c.Btn.All.Keys())
                    if (key.StartsWith("bar|d", StringComparison.Ordinal) || key.StartsWith("bar|k0.r", StringComparison.Ordinal))
                        drinkButtons++;
                m["drink_buttons"] = (long)drinkButtons;
                m["_k"] = 0;
                m["_t0"] = lab.T;
            }
            else if (lab.T > 0.3 && !m.ContainsKey("drinks_done"))
            {
                int i = (int)m["_k"]!;
                double since = lab.T - (double)m["_t0"]!;
                if (!m.ContainsKey("_ph"))
                {
                    y.Respawn(me, BarTable.DrinkSpot(i) + new Vec3(0, 1.0f, 0));
                    bar.LabClearOrders();
                    bar.Woke.Remove(1);
                    bar.O.Cheats.Remove(1);
                    bar.Buzz[1] = 0.0;
                    m["_chips0"] = c.ChipsOf(1);
                    m["_orders0"] = bar.Talk.Orders;
                    m["_ph"] = 1;
                    m["_t0"] = lab.T;
                }
                else if ((int)m["_ph"]! == 1 && since > 1.0)   // (chat allows 5 lines in 4 s)
                {
                    bar.Talk.OnChat(1, "Evening. " + BarRules.Drinks[i].Name + ", please.", false);   // (the chat's hook straight: 11 lines outrun its spam limit)
                    m["_ph"] = 2;
                    m["_t0"] = lab.T;
                }
                else if ((int)m["_ph"]! == 2 && (bar.Talk.Orders > (int)m["_orders0"]! || since > 4.0))
                {
                    var (od, _) = bar.OrderOf(1);
                    if (od != i)
                        m["fail_order" + i] = od + " heard " + bar.Talk.HeardText + " said " + bar.Talk.Said + " dropped " + bar.Talk.Router.Dropped
                            + " last " + (bar.Talk.LastReply?.Action ?? "-") + "/" + (bar.Talk.LastReply?.Heard ?? "-") + " drink " + bar.Talk.LastOrderDrink + " chatlog " + gs.Chat.Log.Count;
                    if (c.ChipsOf(1) != (long)m["_chips0"]! - BarRules.Drinks[i].Price)
                        m["fail_paid" + i] = c.ChipsOf(1);
                    if (bar.Talk.LastOrderResult != "")
                        m["fail_result" + i] = bar.Talk.LastOrderResult;
                    bar.LabClearOrders();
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
                int barks = bar.Talk.Barks;
                m["bell"] = Bpt(c, 1, "bar", "bell");
                m["bell_say"] = bar.Talk.LastReply?.Say ?? "";
                if (bar.Talk.Barks != barks + 1 || !((string)m["bell_say"]!).StartsWith("A round for the whole bar, and it's just you", StringComparison.Ordinal))
                    m["fail_bell_say"] = m["bell_say"];   // (LILITH says it: nobody else is here)
                bool fails = false;
                foreach (var k in m.Keys)
                    fails |= k.StartsWith("fail", StringComparison.Ordinal);
                var earl = (List<object?>)m["earl"]!;
                lab.Ok = !fails && (double)m["counter_len"]! <= 5.0 && (bool)m["rail_on_counter"]!
                    && (long)m["drinks_done"]! == BarRules.Drinks.Length && (string)m["bell"]! == "" && (bool)earl[0]! && (long)earl[1]! == 0
                    && (long)m["drink_buttons"]! == 0;
                lab.Done = true;
            }
        }, "port: counter_len 5.0 (LILITH'S in the lounge, smaller: no return), rail_on_counter, no drink buttons, all 11 drinks ordered by name (paid, in her routine), bell \"\", Lilith in the aisle in nothing solid, ok", prebuilt: true);

        /// <summary>A brain for the shout lab: push-to-talk "heard" as a PACIFICO order (the live tier's speech-to-text).</summary>
        sealed class HeardBrain : IBarBrain
        {
            public string Tier => "full";
            public string Heard = "A PACIFICO. Now.";
            public SmuckoDome.Core.Bartender.TalkReply Refused(string reason, string heard) => new SmuckoDome.Core.Bartender.TalkReply { Say = "Refused: " + reason + ".", Mood = "smirk", Action = "refuse", Refusal = reason, Heard = heard };
            public System.Threading.Tasks.Task<SmuckoDome.Core.Bartender.TalkReply> TalkAsync(SmuckoDome.Core.Bartender.TalkRequest req, System.Threading.CancellationToken ct)
                => System.Threading.Tasks.Task.FromResult(new SmuckoDome.Core.Bartender.TalkReply { Say = "Fine.", Mood = "annoyed", Action = "pour", Heard = req.Text != "" ? req.Text : Heard });
        }

        /// <summary>bar.gd:634-637 shouting at the bartender, the port's way (no buttons to pick a drink by): a loud
        /// push-to-talk order at the counter jumps the queue, once per 4 s (the voice level is faked: no mic in a test).</summary>
        [UnityTest]
        public IEnumerator BarShout() => Run("casino_bar", 25, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var bar = c.Bar;
            var m = lab.M;
            if (lab.At(0.3))
            {
                c.WalletOf(1)!.Chips = 5000;
                bar.Woke.Remove(1);
                bar.Buzz[1] = 0.0;
                bar.LabClearOrders();
                y.Respawn(me, BarTable.DrinkSpot(2) + new Vec3(0, 1.0f, 0));
                Dummy(gs, 950, BarTable.DrinkSpot(5) + new Vec3(0, 1.0f, 0));
                Dummy(gs, 951, BarTable.DrinkSpot(7) + new Vec3(0, 1.0f, 0));
                c.WalletOf(950)!.Chips = 1000;
                c.WalletOf(951)!.Chips = 1000;
                m["o950"] = bar.Order(950, 7);   // (she starts on 950's water)
                m["o951"] = bar.Order(951, 0);   // (951's SUDS waits)
                bar.Talk.Brain = new HeardBrain();
                m["_t0"] = lab.T;
                m["_chips0"] = c.ChipsOf(1);
                bar.VoiceLevel = pid => pid == 1 && lab.T - (double)m["_t0"]! > 0.3 && lab.T - (double)m["_t0"]! < 1.6 ? BarTable.Shout * 2.0 : 0.0;
            }
            else if (m.ContainsKey("_t0") && lab.T - (double)m["_t0"]! > 0.4 && lab.T - (double)m["_t0"]! < 1.4)
                bar.Talk.OnVoice(1, new SmuckoDome.Core.Net.VoiceCodec().Encode(SmuckoDome.Core.Net.VoiceCodec.Tone(0, SmuckoDome.Core.Net.VoiceCodec.Frame, 0.5)));   // (a second of push-to-talk, shouted)
            else if (m.ContainsKey("_t0") && lab.T - (double)m["_t0"]! > 4.0 && !lab.Done)
            {
                var (d, ahead) = bar.OrderOf(1);
                var (_, a951) = bar.OrderOf(951);
                m["at_counter"] = BarTable.AtCounter(me.Position);
                m["shouts"] = bar.Shouts;
                m["drink"] = (long)d;
                m["ahead"] = (long)ahead;
                m["ahead_951"] = (long)a951;
                m["paid"] = (long)m["_chips0"]! - c.ChipsOf(1);
                lab.Ok = (string)m["o950"]! == "" && (string)m["o951"]! == "" && (bool)m["at_counter"]! && bar.Shouts == 1 && d == 1 && ahead == 1 && a951 == 2
                    && (long)m["paid"]! == BarRules.Drinks[1].Price;
                lab.Done = true;
            }
        }, "port: a shouted push-to-talk PACIFICO jumps 951's queued SUDS (ahead 1, 951 now 2), shouts 1, paid 10, ok", prebuilt: true);

        /// <summary>Lilith's serving (port, the owner 2026-12-19 / 20): one order at a time in queue order, a shout jumps the
        /// queue, each as long as her walks and work take (Core BarRules.WalkTime / ServePlan: no time target), the drink comes
        /// out at the release, right in front of its buyer; the host's own client hears one _c_make per order and works out the same
        /// walks and legs; her paths stay in the aisle; the buyer's rail state says how many are ahead. Checks consistency, not
        /// a short maximum.</summary>
        [UnityTest]
        public IEnumerator BarServeRoutine() => Run("bar_serve_routine", 150, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var bar = c.Bar;
            var m = lab.M;
            if (lab.At(0.3))
            {
                c.WalletOf(1)!.Chips = 5000;
                bar.LabClearOrders();
                y.Respawn(me, BarTable.DrinkSpot(0) + new Vec3(0, 1.0f, 0));
                Dummy(gs, 950, BarTable.DrinkSpot(5) + new Vec3(0, 1.0f, 0));
                Dummy(gs, 951, BarTable.DrinkSpot(2) + new Vec3(0, 1.0f, 0));
                c.WalletOf(950)!.Chips = 1000;
                c.WalletOf(951)!.Chips = 1000;
                bar.LabSeed(11);
                m["_order"] = new List<object?>();
                m["_starts"] = new List<object?>();
                m["_seen0"] = bar.MakesSeen;
                m["_sum"] = 0.0;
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
                    m["_sum"] = (double)m["_sum"]! + mk.Legs.Total;
                    int n = starts.Count;
                    // the legs are exactly her walks and work (no padding, no hurrying)
                    double want = mk.Go!.Time + BarRules.ServeWorkFor(mk.Drink) + mk.Carry!.Time + BarRules.ServeFinish(mk.Drink);
                    if (Math.Abs(mk.Legs.Total - want) > 1e-9 || Math.Abs(mk.Go.Time - BarRules.WalkTime(mk.Go.Len, mk.Go.TurnIn, mk.Go.TurnOut)) > 1e-9)
                        m["fail_legs" + n] = mk.Legs.Total;
                    // her paths stay in the aisle
                    foreach (var w in new[] { mk.Go, mk.Carry, mk.Home! })
                        for (int k = 1; k < w.Path.Count; k++)
                            for (int j = 0; j <= 20; j++)
                            {
                                var p = System.Numerics.Vector2.Lerp(w.Path[k - 1], w.Path[k], j / 20f);
                                if (!BarTable.InAisle(p.X, p.Y))
                                    m["fail_aisle" + n] = p.X + "," + p.Y;
                            }
                    var cm = bar.ClientMaking;   // (the host's own client got the same order and worked out the same walks and legs)
                    if (cm == null || cm.Pid != mk.Pid || Math.Abs(cm.Legs.Total - mk.Legs.Total) > 1e-9 || Math.Abs(cm.Legs.Release - mk.Legs.Release) > 1e-9
                        || cm.Go == null || cm.Go.Path.Count != mk.Go.Path.Count || Math.Abs(cm.Carry!.Len - mk.Carry.Len) > 1e-6)
                        m["fail_client_legs" + n] = true;
                }
                if (lab.T > 1.2 && lab.T < 1.3 && !m.ContainsKey("my_ord"))
                    m["my_ord"] = bar.MyBar.ContainsKey("ord") ? (long)SmuckoDome.Core.Gd.GdVar.Int(bar.MyBar["ord"]) : -1L;   // (the rail's LEDs)
                if (bar.Served >= 1 && !m.ContainsKey("first_served_at"))
                {
                    m["first_served_at"] = Math.Round(lab.T - (double)starts[0]!, 2);
                    m["_first_release"] = ((BarTable.Making)m["_mk"]!).Legs.Release;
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
                    m["served_all_at"] = Math.Round(lab.T - (double)starts[0]!, 2);
                    m["order"] = m["_order"];
                    m["client_makes"] = (long)(bar.MakesSeen - (int)m["_seen0"]!);
                    bool fails = false;
                    foreach (var k in m.Keys)
                        fails |= k.StartsWith("fail", StringComparison.Ordinal);
                    double first = (double)m["first_served_at"]!, all = (double)m["served_all_at"]!, sum = (double)m["_sum"]!;
                    // (served on the server's own clock: the first at its release, all three back to back, a tick or two late at most)
                    bool timing = Math.Abs(first - (double)m["_first_release"]!) < 0.25 && Math.Abs(all - sum) < 0.4;
                    m["timing"] = timing;
                    lab.Ok = !fails && (string)m["order_me"]! == "" && (string)m["order_950"]! == "" && (string)m["order_951"]! == "" && (bool)m["me_making"]!
                        && GdJson.Stringify(m["ahead"]) == "[1,2]" && GdJson.Stringify(m["drinks"]) == "[7,4]" && (string)m["again_ok"]! == ""
                        && GdJson.Stringify(m["order"]) == "[1,951,950]" && (long)m["client_makes"]! == 3 && timing
                        && (long)m["my_ord"]! == 0 && m.TryGetValue("mug_near", out var mn) && (bool)mn!;
                    lab.Done = true;
                }
            }
        }, "port only: order [1,951,950] (a shout jumps the queue), ahead [1,2], each serve exactly its walks + work + finish, paths in the aisle, served at the release and back to back on the server's clock, 3 _c_make on the host's client with the same walks and legs, my_ord 0, mug_near, ok", prebuilt: true);

        /// <summary>Two drinks served in a row to one stool both end upright (2026-12-20 PC take 3: the second, THE GRANDMA, slid
        /// into the first, a BUBBLY flute still standing there, and ended upside down): the second is set down on its own free mark
        /// (<see cref="BarTable.FreeMark"/>) beside the first; both stand where they were put, tilt-locked until picked up; picking
        /// one up frees it.</summary>
        [UnityTest]
        public IEnumerator BarTwoDrinksOneStoolStayUpright() => Run("bar_two_drinks", 90, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var bar = c.Bar;
            var m = lab.M;
            int bubbly = BarMenu.ById("bubbly"), grandma = BarMenu.ById("grandma");
            IEntity? MugOf(int d)
            {
                foreach (var kv in bar.Mugs)
                    if (kv.Value.By == 1 && kv.Value.D == d && gs.Entities.TryGetValue(kv.Key, out var e) && e != null && e.Valid)
                        return e;
                return null;
            }
            float Tilt(IEntity e) => Vector3.Angle(((Component)e).transform.up, Vector3.up);
            if (lab.At(0.3))
            {
                c.WalletOf(1)!.Chips = 5000;
                bar.Woke.Remove(1);
                bar.O.Cheats.Remove(1);
                bar.LabClearOrders();
                y.Respawn(me, BarTable.DrinkSpot(3) + new Vec3(0, 1.0f, 0));
            }
            else if (lab.At(0.6))
                m["order1"] = bar.Order(1, bubbly);
            else if (lab.T > 0.6 && !m.ContainsKey("order2") && bar.Served >= 1 && bar.MakingNow == null && MugOf(bubbly) is IEntity f
                && f.Velocity.Length() < 0.05f && lab.T > 1.5)
            {
                m["flute_z"] = Math.Round((double)(f.Position.Z - L.C.Z), 3);
                m["order2"] = bar.Order(1, grandma);
            }
            else if (m.ContainsKey("order2") && !m.ContainsKey("_settled") && bar.Served >= 2 && bar.MakingNow == null && MugOf(grandma) is IEntity g
                && g.Velocity.Length() < 0.02f)
            {
                m["_settled"] = lab.T;
            }
            else if (m.TryGetValue("_settled", out var st) && st is double t0 && lab.T - t0 > 1.5 && !m.ContainsKey("tilt_cocktail"))
            {
                var f2 = MugOf(bubbly);
                var g2 = MugOf(grandma);
                m["both_alive"] = f2 != null && g2 != null;
                if (f2 == null || g2 == null)
                {
                    lab.Done = true;
                    return;
                }
                m["tilt_flute"] = Math.Round((double)Tilt(f2), 1);
                m["tilt_cocktail"] = Math.Round((double)Tilt(g2), 1);
                m["apart"] = Math.Round((double)Vec3.Distance(f2.Position, g2.Position), 3);
                m["flute_moved"] = Math.Round(Math.Abs((double)(f2.Position.Z - L.C.Z) - (double)m["flute_z"]!), 3);
                m["on_top"] = f2.Position.Y > L.C.Y + CasinoRoom.BarH - 0.1f && g2.Position.Y > L.C.Y + CasinoRoom.BarH - 0.1f;
                m["locked"] = g2 is PropBody gp && gp.TiltLocked && f2 is PropBody fp && fp.TiltLocked;
                me.Grab(g2);   // (picked up: free to tip from now on)
                m["_grab_t"] = lab.T;
            }
            else if (m.TryGetValue("_grab_t", out var gt) && gt is double t1 && lab.T - t1 > 0.3 && !lab.Done)
            {
                var g3 = MugOf(grandma);
                m["unlocked_in_hand"] = g3 is PropBody gp3 && !gp3.TiltLocked;
                me.Release();
                lab.Ok = (string)m["order1"]! == "" && (string)m["order2"]! == "" && (bool)m["both_alive"]! && (double)m["tilt_flute"]! < 10.0
                    && (double)m["tilt_cocktail"]! < 10.0 && (double)m["apart"]! >= BarTable.GlassGap - 0.02 && (double)m["apart"]! <= 2 * BarTable.GlassGap + 0.05 && (double)m["flute_moved"]! < 0.05
                    && (bool)m["on_top"]! && (bool)m["locked"]! && (bool)m["unlocked_in_hand"]!;
                lab.Done = true;
            }
        }, "port only: BUBBLY then THE GRANDMA to one stool: both upright (< 10 degrees), 0.22-0.57 m apart, the flute not pushed (< 5 cm), both on the counter, tilt-locked until picked up, ok", prebuilt: true);

        /// <summary>The free mark (pure): nothing there, the buyer's own; a glass on it, the next one beside it; always a glass's room from
        /// every other, within 4 marks of the buyer; and from every mark she can stand where her take's hand comes down on it.</summary>
        [Test]
        public void FreeMarkKeepsAGlassApart()
        {
            float lo = BarTable.MarkZ0, hi = BarTable.MarkZ1;
            Assert.AreEqual(2.0f, BarTable.FreeMark(2.0f, new List<float>(), lo, hi), 1e-4f, "nothing there: right in front of the buyer");
            Assert.AreEqual(BarTable.GlassGap, Math.Abs(BarTable.FreeMark(2.0f, new List<float> { 2.0f }, lo, hi) - 2.0f), 1e-4f, "a glass there: beside it");
            for (float want = lo; want <= hi; want += 0.17f)
            {
                foreach (var taken in new[] { new List<float> { want }, new List<float> { want, want - 0.26f }, new List<float> { want - 0.3f, want + 0.3f, want + 0.6f } })
                {
                    float z = BarTable.FreeMark(want, taken, lo, hi);
                    Assert.That(z, Is.InRange(lo - 1e-4f, hi + 1e-4f));
                    foreach (var g in taken)
                        Assert.GreaterOrEqual(Math.Abs(g - z), BarTable.GlassGap - 1e-3f, "want " + want + ": " + z + " by the glass at " + g);
                    Assert.LessOrEqual(Math.Abs(z - want), 4 * BarTable.GlassGap + 1e-3f, "near the buyer");
                }
                foreach (var take in new[] { "pour", "shake", "set", "setleft", "clear" })
                    Assert.That(want + Lilith.TakeOf(take)!.MarkRight, Is.InRange(BarTable.SpotZ0, BarTable.SpotZ1), take + ": she reaches " + want + " from her aisle");
            }
        }

        /// <summary>The takes' clocks are the server's (Core BarRules): the drink is on its mark when the server puts the real one there,
        /// before her hand opens, and every take fits its leg.</summary>
        [Test]
        public void TakesKeepTheServersTime()
        {
            foreach (var (take, len, down) in new[] { ("pour", BarRules.PourTake, BarRules.PourDown),
                ("shake", BarRules.PourTake + BarRules.ShakeTake, BarRules.PourDown + BarRules.ShakeTake), ("set", BarRules.SetTake, BarRules.SetDown),
                ("setleft", BarRules.SetLeftTake, BarRules.SetLeftDown) })
            {
                var t = Lilith.TakeOf(take)!;
                Assert.AreEqual(BarRules.TakePace, t.Pace, 1e-6, take);
                Assert.AreEqual(len, t.Length, 1e-4, take);
                float on = -1f, open = -1f;
                foreach (var k in t.Keys)
                    if (k.Do == Lilith.Touch.Mark)
                    {
                        if (k.Open) open = t.At(k.T); else on = t.At(k.T);
                    }
                Assert.That(down, Is.InRange((double)on, (double)open), take + ": on the mark, still in her hand");
                Assert.AreEqual(t.MarkAt, on, 1e-4, take);
            }
            Assert.AreEqual(BarRules.StowTake, Lilith.TakeOf("stow")!.Length, 1e-4);
            foreach (var (take, len) in new[] { ("fetch", BarRules.FetchTake), ("reach", BarRules.ReachTake), ("low", BarRules.LowTake), ("pull", BarRules.PullTake), ("clear", BarRules.ClearTake) })
                Assert.AreEqual(len, Lilith.TakeOf(take)!.Length, 1e-4, take);
            Assert.AreEqual(BarRules.ClearPick, Lilith.TakeOf("clear")!.At(13.65f), 0.15, "her hand is on the glass when the server takes it off the counter");
        }

        /// <summary>The owner, 2026-12-21: she sets a drink down right in front of the customer and it stays exactly there. Every drink and
        /// the scratcher: from its first tick it stands on its mark, on the counter, straight in front of the buyer, still; it hasn't
        /// moved a centimetre two seconds later.</summary>
        [UnityTest]
        public IEnumerator EveryDrinkStaysWhereSheSetsIt() => Run("bar_stays", 330, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var bar = c.Bar;
            var m = lab.M;
            if (lab.At(0.3))
            {
                c.WalletOf(1)!.Chips = 50000;
                bar.O.Cheats.Remove(1);
                bar.LabClearOrders();
                y.Respawn(me, BarTable.DrinkSpot(3) + new Vec3(0, 1.0f, 0));
                m["_k"] = 0;
                m["_ph"] = 0;
                m["_t"] = lab.T;
            }
            else if (lab.T > 0.6 && !lab.Done)
            {
                int k = (int)m["_k"]!, ph = (int)m["_ph"]!;
                double since = lab.T - (double)m["_t"]!;
                IEntity? real = null;
                foreach (var kv in bar.Mugs)
                    if (gs.Entities.TryGetValue(kv.Key, out var e) && e != null && e.Valid)
                        real = e;
                if (ph == 0)
                {
                    foreach (var id in new List<int>(bar.Mugs.Keys()))
                        bar.LabDrop(id);
                    bar.LabClearOrders();
                    bar.DemoOrder(1, k);
                    m["_ph"] = 1;
                    m["_t"] = lab.T;
                }
                else if (ph == 1 && real != null && since > 0.5)
                {
                    m["_at"] = real.Position;
                    m["_ph"] = 2;
                    m["_t"] = lab.T;
                    if (Math.Abs(real.Position.X - L.C.X - BarTable.LaneX) > 0.01f || Math.Abs(real.Position.Z - me.Position.Z) > 0.05f)
                        m["fail_place" + k] = real.Position.ToString();
                    if (real.Velocity.Length() > 0.3f)
                        m["fail_moving" + k] = Math.Round((double)real.Velocity.Length(), 3);
                }
                else if (ph == 2 && since > 2.0)
                {
                    double d = real == null ? 9.0 : Vec3.Distance(real.Position, (Vec3)m["_at"]!);
                    m["moved" + k] = Math.Round(d, 4);
                    if (d > 0.01)
                        m["fail_moved" + k] = d;
                    m["_k"] = k + 1;
                    m["_ph"] = 0;
                    m["_t"] = lab.T;
                    if (k + 1 >= BarRules.Drinks.Length)
                    {
                        bool fails = false;
                        foreach (var key in m.Keys)
                            fails |= key.StartsWith("fail", StringComparison.Ordinal);
                        lab.Ok = !fails;
                        lab.Done = true;
                    }
                }
                else if (since > 40.0)
                {
                    m["fail_never" + k] = ph;
                    lab.Done = true;
                }
            }
        }, "port only: all 11, each put on its mark in front of the buyer, still, and not a centimetre away 2 s later", prebuilt: true);

        /// <summary>Her paths keep clear of the bar (2026-12-20: she clipped into the counter and the back wall): every walk
        /// between her stations and spots (sampled every 5 cm) keeps a 0.25 m body (0.18 m where she stands facing the counter; feet to 1.7 m) out of the counter, its
        /// return, the tops and the back cabinet, and at least <see cref="Clear"/> m from their boxes.</summary>
        [UnityTest]
        public IEnumerator BarAisleClearance() => Run("bar_aisle", 10, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null || !lab.At(0.3))
                return;
            var m = lab.M;
            _scene = me.gameObject.scene.GetPhysicsScene();
            var pts = new List<System.Numerics.Vector2>();
            foreach (var st in BarTable.Stations)
                pts.Add(new System.Numerics.Vector2(st.X, st.Z));
            for (float z = BarTable.SpotZ0; z <= BarTable.SpotZ1 + 1e-3f; z += 0.4f)
                pts.Add(new System.Numerics.Vector2(BarTable.SpotX, z));
            for (float x = BarTable.AisleX0 + 0.25f; x <= BarTable.AisleX1 + 1e-3f; x += 0.35f)
                pts.Add(new System.Numerics.Vector2(x, BarTable.SpotZ0));
            var cols = new Collider[16];
            int samples = 0, hits = 0;
            float worst = 9f;
            var names = new SortedSet<string>();
            foreach (var a in pts)
                foreach (var b in pts)
                {
                    var path = BarTable.PathBetween(a, b);
                    for (int k = 1; k < path.Count; k++)
                    {
                        float len = System.Numerics.Vector2.Distance(path[k - 1], path[k]);
                        int n = Math.Max(1, (int)(len / 0.05f));
                        for (int j = 0; j <= n; j++)
                        {
                            var p = System.Numerics.Vector2.Lerp(path[k - 1], path[k], j / (float)n);
                            samples++;
                            var lo = L.At(new Vec3(p.X, 0.3f, p.Y)).ToUnity();
                            var hi = L.At(new Vec3(p.X, 1.45f, p.Y)).ToUnity();
                            int h = _scene.OverlapCapsule(lo, hi, p.X < BarTable.StandX ? Standing : 0.25f, cols, 1 << 0, QueryTriggerInteraction.Ignore);
                            for (int q = 0; q < h; q++)
                                if (cols[q] != null && cols[q].attachedRigidbody == null)
                                {
                                    hits++;
                                    names.Add(cols[q].name + "@" + p.X.ToString("0.00") + "," + p.Y.ToString("0.00"));
                                }
                            // the distance to the bar's boxes (room space): the counter's back (its top's edge), the alcove's end
                            // walls (LILITH'S in the lounge: no return), the cabinets
                            float dc = p.X - (CasinoRoom.BarX + CasinoRoom.BarD * 0.5f + 0.1f) + (p.X < BarTable.StandX ? Clear - Standing : 0f);
                            float dr = Math.Min(p.Y - CasinoRoom.AlcoveZ0, CasinoRoom.AlcoveZ1 - p.Y);
                            float db = CasinoRoom.ShelfX - 0.35f - p.X;
                            worst = Math.Min(worst, Math.Min(dc, Math.Min(dr, db)));
                        }
                    }
                }
            m["samples"] = (long)samples;
            m["hits"] = (long)hits;
            m["worst_clear"] = Math.Round((double)worst, 3);
            if (names.Count > 0)
                m["hit_at"] = string.Join(" ", new List<string>(names).GetRange(0, Math.Min(12, names.Count)));
            lab.Ok = samples > 1000 && hits == 0 && worst >= Clear;
            lab.Done = true;
        }, "port: every path between her stations and spots (samples > 1000) hits none of the bar's colliders with a 0.25 m body, and keeps >= 0.25 m from the counter's back, the alcove's end walls and the cabinets, ok", prebuilt: true);

        /// <summary>Standing at the counter, facing it (2026-12-21: she stands where the performer's hands come down on it): half her depth.</summary>
        const float Standing = 0.18f;
        /// <summary>The clearance her feet keep from the bar's boxes (m): her body's half-width.</summary>
        const float Clear = 0.25f;

        /// <summary>Ordering by talking (2026-12-20: no drink buttons), with the AI off (the scripted brain, as in every test and
        /// headless run): typing a drink at the counter orders it and charges for it, she answers in text; a drink not on the
        /// menu orders nothing (she points at the board); "another" re-orders the last; too few chips is refused with nothing
        /// charged; the same words from across the room reach nobody.</summary>
        [UnityTest]
        public IEnumerator BarTalkOrders() => Run("bar_talk_orders", 40, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var bar = c.Bar;
            bar.Talk.LabAwaitReply();   // (60 ticks a frame: under load the worker was later than 2.5 s of them)
            var m = lab.M;
            void Ask(string key, string text)
            {
                bar.LabClearOrders();
                m["_n" + key] = bar.Talk.Said;
                m["_c" + key] = c.ChipsOf(1);
                gs.Chat.Say(1, text, false);
            }
            void Got(string key)
            {
                var (d, _) = bar.OrderOf(1);
                m[key] = new List<object?> { (long)d, (long)m["_c" + key]! - c.ChipsOf(1), bar.Talk.Said > (int)m["_n" + key]!, bar.Talk.LastReply?.Action ?? "" };
            }
            if (lab.At(0.3))
            {
                c.WalletOf(1)!.Chips = 500;
                bar.Woke.Remove(1);
                bar.Talk.Brain = HostBrain.For(false);
                y.Respawn(me, BarTable.DrinkSpot(3) + new Vec3(0, 1.0f, 0));
            }
            else if (lab.At(0.6)) Ask("suds", "Evening. A SUDS, please.");
            else if (lab.At(3.0)) Got("suds");
            else if (lab.At(3.2)) Ask("sour", "Can I get a whiskey sour?");
            else if (lab.At(5.6)) Got("sour");
            else if (lab.At(5.8)) { bar.Talk.LastOrder[1] = "moon milk"; Ask("again", "Same again, darling."); }
            else if (lab.At(8.2)) Got("again");
            else if (lab.At(8.4)) { c.WalletOf(1)!.Chips = 20; Ask("poor", "The Grandma. Make it strong."); }
            else if (lab.At(10.8)) Got("poor");
            else if (lab.At(11.0)) { c.WalletOf(1)!.Chips = 500; y.Respawn(me, BarTable.DrinkSpot(3) + new Vec3(-7.0f, 1.0f, 0)); }
            else if (lab.At(11.4)) Ask("far", "A SUDS, please.");
            else if (lab.At(13.8))
            {
                Got("far");
                string J(string k) => GdJson.Stringify(m[k]);
                lab.Ok = J("suds") == "[0,10,true,\"pour\"]" && J("sour") == "[-1,0,true,\"ask_menu\"]" && J("again") == "[5,30,true,\"slide_drink\"]"
                    && J("poor") == "[-1,0,true,\"refuse\"]" && ((List<object?>)m["far"]!)[0] is long fd && fd == -1 && !(bool)((List<object?>)m["far"]!)[2]!;
                lab.Done = true;
            }
        }, "port: suds [0,10,true,pour], sour [-1,0,true,ask_menu], again [5,30,true,slide_drink], poor [-1,0,true,refuse], far: nothing heard, ok", prebuilt: true);

        /// <summary>"A beer and a shot" (2026-12-22): one order, both drinks charged, made one after the other in the order they were
        /// said, and both stand in front of the player; with chips for the beer only, just the beer.</summary>
        [UnityTest]
        public IEnumerator BarTalkTwoDrinksInOneOrder() => Run("bar_talk_two_drinks", 110, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var bar = c.Bar;
            bar.Talk.LabAwaitReply();   // (60 ticks a frame: under load the worker was later than 2.5 s of them)
            var m = lab.M;
            int beer = BarMenu.ById("suds"), shot = BarMenu.ById("hot");
            int Standing(int d)
            {
                int n = 0;
                foreach (var kv in bar.Mugs)
                    if (kv.Value.By == 1 && kv.Value.D == d && gs.Entities.TryGetValue(kv.Key, out var e) && e != null && e.Valid)
                        n++;
                return n;
            }
            if (lab.At(0.3))
            {
                c.WalletOf(1)!.Chips = 30;
                bar.Woke.Remove(1);
                bar.O.Cheats.Remove(1);
                bar.LabClearOrders();
                bar.Talk.Brain = HostBrain.For(false);
                y.Respawn(me, BarTable.DrinkSpot(3) + new Vec3(0, 1.0f, 0));
            }
            else if (lab.At(0.6))
                bar.Talk.OnChat(1, "A beer and a shot, please.", false);   // (30 chips: the beer is 10, the shot 25)
            else if (lab.At(3.0))
            {
                m["short_orders"] = (long)bar.Talk.Orders;
                m["short_paid"] = 30L - c.ChipsOf(1);
                bar.LabClearOrders();
                c.WalletOf(1)!.Chips = 500;
                m["_served0"] = bar.Served;
                m["_orders0"] = bar.Talk.Orders;
                bar.Talk.OnChat(1, "A beer and a shot, please.", false);
            }
            else if (lab.At(5.0))
            {
                m["orders"] = (long)(bar.Talk.Orders - (int)m["_orders0"]!);
                m["paid"] = 500L - c.ChipsOf(1);
            }
            else if (lab.T > 5.0 && !lab.Done)
            {
                if (!m.ContainsKey("first") && Standing(beer) + Standing(shot) == 1)
                    m["first"] = Standing(beer) == 1 ? "suds" : "hot";
                if (bar.Served - (int)m["_served0"]! >= 2 && Standing(beer) == 1 && Standing(shot) == 1)
                {
                    m["both"] = true;
                    lab.Ok = (long)m["short_orders"]! == 1 && (long)m["short_paid"]! == 10 && (long)m["orders"]! == 2 && (long)m["paid"]! == 35
                        && m.TryGetValue("first", out var f) && f is string fs && fs == "suds";
                    lab.Done = true;
                }
            }
        }, "port only: short_orders 1, short_paid 10, orders 2, paid 35, first suds, both true, ok", prebuilt: true);

        /// <summary>A brain that always says it pours (a stale plan: the server's order check is the last word); its refusals
        /// are the real scripted ones (HostBrain, AI off).</summary>
        sealed class PourBrain : IBarBrain
        {
            public string Tier => "full";
            public System.Threading.Tasks.Task<SmuckoDome.Core.Bartender.TalkReply> TalkAsync(SmuckoDome.Core.Bartender.TalkRequest req, System.Threading.CancellationToken ct)
                => System.Threading.Tasks.Task.FromResult(new SmuckoDome.Core.Bartender.TalkReply { Say = "The Grandma, coming up.", Mood = "sultry", Action = "pour", Drink = "grandma", Heard = req.Text });
            public SmuckoDome.Core.Bartender.TalkReply Refused(string reason, string heard) => HostBrain.For(false).Refused(reason, heard);
        }

        /// <summary>The refusal cases, in order: why, what they say, and the state that refuses it (wallet, a cheat,
        /// an order of theirs already waiting behind 950's).</summary>
        static readonly (string Why, string Text)[] RefusalCases =
        {
            ("chips", "The Grandma, please."), ("cheat", "The Grandma, please."),
            ("queued", "The Grandma, please."), ("credit", "Put a Grandma on my tab, I'm good for it."),
        };

        /// <summary>Sets up one refusal case for player 1 (and clears the last one's state).</summary>
        static void SetUpRefusal(Casino c, SmuckoDome.Game.GameSession gs, string why)
        {
            var bar = c.Bar;
            bar.LabClearOrders();
            bar.Woke.Remove(1);
            bar.O.Cheats.Remove(1);
            c.WalletOf(1)!.Chips = why == "chips" ? 20 : 500;
            if (why == "cheat")
                bar.O.Cheats[1] = true;
            if (why == "queued")
            {
                Dummy(gs, 950, BarTable.DrinkSpot(6) + new Vec3(0, 1.0f, 0));
                c.WalletOf(950)!.Chips = 1000;
                bar.Order(950, BarMenu.ById("water"));   // (she's making 950's: mine waits in the queue)
                bar.Order(1, BarMenu.ById("suds"));
            }
        }

        /// <summary>No silent refusals, the server's path (2026-12-20 PC take 2: two orders were refused for chips with no line
        /// from her; take 3: the path never ran live): for every reason the server's order can fail on (chips, a
        /// cheat, one already queued; no cut-off since 2026-12-20), an order her brain said it would pour fails, her line is replaced by the scripted
        /// refusal for that reason, and nothing is charged.</summary>
        [UnityTest]
        public IEnumerator BarTalkFailedOrderIsSpoken() => Run("bar_talk_refused", 30, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var bar = c.Bar;
            bar.Talk.LabAwaitReply();   // (60 ticks a frame: under load the worker was later than 2.5 s of them)
            var m = lab.M;
            const double Step = 3.0;
            string[] whys = { "chips", "cheat", "queued" };
            if (lab.At(0.3))
            {
                bar.Talk.Brain = new PourBrain();
                y.Respawn(me, BarTable.DrinkSpot(3) + new Vec3(0, 1.0f, 0));
                m["results"] = new List<object?>();
            }
            for (int k = 0; k < whys.Length; k++)
            {
                double t0 = 0.6 + k * Step;
                if (lab.At(t0))
                {
                    SetUpRefusal(c, gs, whys[k]);
                    m["_said0"] = bar.Talk.Said;
                    m["_ref0"] = bar.Talk.Refusals;
                    m["_chips0"] = c.ChipsOf(1);
                    bar.Talk.OnChat(1, "The Grandma, please.", false);   // (the chat's hook straight: no spam limit)
                }
                else if (lab.At(t0 + 2.5))
                {
                    var r = bar.Talk.LastReply;
                    bool lineOk = r != null && LoadPersona().Scripted["refuse_" + whys[k]].Lines.Contains(r.Say);
                    var got = new List<object?> { whys[k], (long)(bar.Talk.Said - (int)m["_said0"]!), (long)(bar.Talk.Refusals - (int)m["_ref0"]!),
                        bar.Talk.LastOrderResult, r?.Action ?? "", r?.Refusal ?? "", lineOk, (long)m["_chips0"]! - c.ChipsOf(1) };
                    ((List<object?>)m["results"]!).Add(GdJson.Stringify(got));
                    m["ok_" + whys[k]] = GdJson.Stringify(got) == GdJson.Stringify(new List<object?> { whys[k], 1L, 1L, whys[k], "refuse", whys[k], true, 0L });
                }
            }
            if (lab.At(0.6 + whys.Length * Step))
            {
                bar.LabClearOrders();
                bool ok = true;
                foreach (var w in whys)
                    ok &= m.TryGetValue("ok_" + w, out var v) && v is bool b && b;
                lab.Ok = ok;
                lab.Done = true;
            }
        }, "port: chips / cheat / queued each: said 1, refusals 1, the server's result = the reason, action refuse, its scripted refuse_<reason> line, nothing charged, ok", prebuilt: true);

        /// <summary>A fake LLM (deterministic, no sidecar): the action call always wants to pour THE GRANDMA (or refuses a credit
        /// ask), the line call says the next of <see cref="Lines"/>.</summary>
        sealed class GrandmaLlm : SmuckoDome.Core.Bartender.ILlm
        {
            /// <summary>Her lines, one per call (a line said again would be retried, as it should); the last one is for a tab, which
            /// needs a no that says to what (take 8).</summary>
            public static readonly string[] Lines =
            {
                "Not tonight. Ask me again when the stars agree.", "No, and that's my final answer for the evening.",
                "The answer is still no. Sit and look pretty.", "Mm, not that, not now, not for you.",
                "Nice try. My bar has rules older than your family.",
                "No tab tonight. Chips on the bar, then you may look at me like that.",
            };
            int _n;
            public System.Threading.Tasks.Task<SmuckoDome.Core.Bartender.LlmResult> ChatAsync(string bodyJson, bool stream, System.Threading.CancellationToken ct)
            {
                if (!stream)
                {
                    string a = bodyJson.Contains("on my tab") ? "{\"action\":\"refuse\",\"drink\":\"grandma\"}" : "{\"action\":\"pour\",\"drink\":\"grandma\"}";
                    return System.Threading.Tasks.Task.FromResult(new SmuckoDome.Core.Bartender.LlmResult(a, 0.01, 0.01));
                }
                string say = bodyJson.Contains("on my tab") ? Lines[Lines.Length - 1] : Lines[_n++ % (Lines.Length - 1)];
                return System.Threading.Tasks.Task.FromResult(new SmuckoDome.Core.Bartender.LlmResult("{\"say\":\"" + say + "\",\"mood\":\"annoyed\"}", 0.01, 0.02));
            }
        }

        /// <summary>The live brain, deterministic: Core's BartenderService + BartenderBrain over <see cref="GrandmaLlm"/> (the full
        /// tier's code path, no sidecar, no voice).</summary>
        sealed class FakeLlmBrain : IBarBrain
        {
            readonly SmuckoDome.Core.Bartender.BartenderService _svc;
            public FakeLlmBrain()
            {
                var p = LoadPersona();
                var rng = new SmuckoDome.Core.Rng.GodotRng(7);
                var plan = new SmuckoDome.Core.Bartender.BartenderPlan
                {
                    Tier = SmuckoDome.Core.Bartender.Tier.Full, Rung = SmuckoDome.Core.Bartender.Rung.Full, LiveChat = true,
                };
                _svc = new SmuckoDome.Core.Bartender.BartenderService(plan, new SmuckoDome.Core.Bartender.BartenderBrain(new GrandmaLlm(), p, rng),
                    new SmuckoDome.Core.Bartender.ScriptedBartender(p, rng), null, null, null, null, Application.temporaryCachePath);
            }
            public string Tier => "full";
            public System.Threading.Tasks.Task<SmuckoDome.Core.Bartender.TalkReply> TalkAsync(SmuckoDome.Core.Bartender.TalkRequest req, System.Threading.CancellationToken ct)
                => _svc.TalkAsync(req with { Voice = false }, ct);
            public SmuckoDome.Core.Bartender.TalkReply Refused(string reason, string heard) => _svc.Refused(reason, heard);
        }

        /// <summary>No silent refusals, the brain's path (2026-12-20 PC take 3: her brain refused every broke order itself): with
        /// the live brain's code over a fake LLM that wants to pour THE GRANDMA every time, every reason (chips, a
        /// cheat, one already queued, a credit ask; no cut-off) is refused in her own line before any order is placed: the reply is a
        /// refusal for that reason, no order goes in (the server's refusal path doesn't fire), nothing is charged.</summary>
        [UnityTest]
        public IEnumerator BarTalkBrainRefusesEveryReason() => Run("bar_talk_brain_refusals", 30, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var bar = c.Bar;
            bar.Talk.LabAwaitReply();   // (60 ticks a frame: under load the worker was later than 2.5 s of them)
            var m = lab.M;
            const double Step = 3.0;
            if (lab.At(0.3))
            {
                bar.Talk.Brain = new FakeLlmBrain();
                y.Respawn(me, BarTable.DrinkSpot(3) + new Vec3(0, 1.0f, 0));
            }
            for (int k = 0; k < RefusalCases.Length; k++)
            {
                var (why, text) = RefusalCases[k];
                double t0 = 0.6 + k * Step;
                if (lab.At(t0))
                {
                    SetUpRefusal(c, gs, why);
                    m["_said0"] = bar.Talk.Said;
                    m["_ref0"] = bar.Talk.Refusals;
                    m["_orders0"] = bar.Talk.Orders;
                    m["_chips0"] = c.ChipsOf(1);
                    bar.Talk.OnChat(1, text, false);   // (the chat's hook straight: no spam limit)
                }
                else if (lab.At(t0 + 2.5))
                {
                    var r = bar.Talk.LastReply;
                    var got = new List<object?> { why, (long)(bar.Talk.Said - (int)m["_said0"]!), (long)(bar.Talk.Refusals - (int)m["_ref0"]!),
                        (long)(bar.Talk.Orders - (int)m["_orders0"]!), r?.Action ?? "", r?.Refusal ?? "", r != null && Array.IndexOf(GrandmaLlm.Lines, r.Say) >= 0,
                        r?.Fallback ?? "-", (long)m["_chips0"]! - c.ChipsOf(1) };
                    m["got_" + why] = GdJson.Stringify(got);
                    m["ok_" + why] = GdJson.Stringify(got) == GdJson.Stringify(new List<object?> { why, 1L, 0L, 0L, "refuse", why, true, "", 0L });
                }
            }
            if (lab.At(0.6 + RefusalCases.Length * Step))
            {
                bar.LabClearOrders();
                bool ok = true;
                foreach (var (why, _) in RefusalCases)
                    ok &= m.TryGetValue("ok_" + why, out var v) && v is bool b && b;
                lab.Ok = ok;
                lab.Done = true;
            }
        }, "port: chips / cheat / queued / credit each: said 1 (her LLM line), refusals 0, orders 0, action refuse, the reason, nothing charged, ok", prebuilt: true);

        static SmuckoDome.Core.Bartender.Persona LoadPersona() =>
            SmuckoDome.Core.Bartender.Persona.FromJson(System.IO.File.ReadAllText(System.IO.Path.Combine(HostBrain.ShippedDir(), "persona.json")));

        /// <summary>The casino's music (2026-12-20: the Unity build kept the yard's set downstairs): the client asks for the
        /// "casino" set (Kevin MacLeod's "Arroz Con Pollo", audio/music.txt) while the viewer is inside, the yard's set out of
        /// it (ClientUi.MusicInCasino: the casino area's zones, as casino.gd's Audio.music("casino" if inside else "lobby")).</summary>
        [UnityTest]
        public IEnumerator CasinoMusic() => Run("casino_music", 12, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var m = lab.M;
            if (lab.At(0.3))
                y.Respawn(me, BarTable.DrinkSpot(3) + new Vec3(0, 1.0f, 0));
            else if (lab.At(1.5))
            {
                m["inside"] = SmuckoDome.App.ClientUi.MusicInCasino(gs);
                m["set_inside"] = SmuckoDome.Core.Audio.MusicPlan.Place((bool)m["inside"]!);
                var tracks = SmuckoDome.Core.Audio.MusicPlan.Tracks("casino", SmuckoDome.Game.Audio.AudioSystem.MusicTracks());
                m["casino_tracks"] = string.Join(",", tracks);
                y.Respawn(me, new Vec3(0, 1.0f, 0));   // (back up in the yard)
            }
            else if (lab.At(4.0))
            {
                m["outside"] = SmuckoDome.App.ClientUi.MusicInCasino(gs);
                lab.Ok = (bool)m["inside"]! && (string)m["set_inside"]! == "casino" && ((string)m["casino_tracks"]!).Contains("Arroz_Con_Pollo") && !(bool)m["outside"]!;
                lab.Done = true;
            }
        }, "port: inside -> the casino set (Arroz Con Pollo), back in the yard -> not, ok", prebuilt: true);
    }
}
