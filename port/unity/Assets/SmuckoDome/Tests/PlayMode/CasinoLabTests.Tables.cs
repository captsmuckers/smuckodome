using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Casino;
using SmuckoDome.Game.Entities;
using UnityEngine.TestTools;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>The tables' own labs (P4-CAS-26..34): casino_tables (casino_lab.gd:852-948) and casino_buttons' table parts.</summary>
    public partial class CasinoLabTests
    {
        static string Bpt(Casino c, int pid, string tid, string bid)
        {
            c.Btn.LabResetRate(pid);
            return c.Btn.Use(pid, tid, bid);
        }

        /// <summary>casino_tables, the slots and roulette halves (the prize counter comes with the cage, CAS-34): SPIN takes the
        /// machine, a second pull while it spins is refused, it pays what it rolled; a forced jackpot (pot 10,000, bet 25) pays
        /// 2,000 straight, sprays 500 in 16 piles the winner banks by walking over them, the pot drops to 7,500; walking away
        /// frees the machine. Roulette: 25 on RED and 25 on 5 from console 1, the clock cut short, the ball in 3: net +50.</summary>
        [UnityTest]
        public IEnumerator Tables() => Run("casino_tables", 18, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var m = lab.M;
            var S = c.Slots;
            var R = c.Roulette;
            var w = c.WalletOf(1)!;
            if (lab.At(0.3))
            {
                w.Chips = 2000;
                y.Respawn(me, L.SlotPos(0) + new Vec3(1.6f, 1.0f, 0));
            }
            else if (lab.At(0.62))
                m["spin_press"] = Bpt(c, 1, "slots", "m0.spin");
            else if (lab.At(0.7))
                m["claimed"] = S.Machines[0].Pid == 1;
            else if (lab.At(0.82))
                m["second_pull"] = Bpt(c, 1, "slots", "m0.lever");
            else if (lab.At(0.9))
            {
                m["spinning"] = S.Machines[0].Spin;
                m["after_pull"] = c.ChipsOf(1);
                m["_x"] = new List<string>(S.Machines[0].Syms);
            }
            else if (lab.At(3.3))
            {
                var x = (List<string>)m["_x"]!;
                m["resolved"] = !S.Machines[0].Spin;
                int mult = SlotsRules.Pays(x);
                m["pays_right"] = mult < 0 || c.ChipsOf(1) == 1975 + 25 * mult;
                w.Chips = 2000;
            }
            else if (lab.At(3.42))
                Bpt(c, 1, "slots", "m0.lever");
            else if (lab.At(3.5))
            {
                S.Machines[0].Syms = new List<string> { SlotsRules.Syms[SlotsRules.Toilet], SlotsRules.Syms[SlotsRules.Toilet], SlotsRules.Syms[SlotsRules.Toilet] };
                S.Jackpot = 10000;
            }
            else if (lab.At(5.8))
            {
                m["jackpot_direct"] = c.ChipsOf(1) - (2000 - 25);
                m["spray"] = (long)S.Spray.Count;
                long tot = 0;
                foreach (var ch in S.Spray)
                    tot += ch.Chips;
                m["spray_total"] = tot;
                m["jackpot_reset"] = S.Jackpot;
            }
            else if (lab.At(6.1))
            {
                foreach (var ch in new List<(float X, float Z, long Chips, int Owner)>(S.Spray))
                {
                    me.Position = L.At(new Vec3(ch.X, 0.9f, ch.Z));   // walk over every sprayed chip
                    S.TickSpray();
                }
                m["banked"] = c.ChipsOf(1) - (2000 - 25 + 2000);
                w.Chips = 1000;
                y.Respawn(me, RouletteTable.ConSpot(1) + new Vec3(0, 1.0f, 0));
            }
            else if (lab.At(6.5))
            {
                var r = new List<object?>();
                foreach (var b in new[] { "c1.k2", "c1.k5", "c1.red", "c1.n5" })
                    r.Add(Bpt(c, 1, "roulette", b));
                m["presses"] = r;
                m["square"] = R.Bets.Count > 0 ? R.Bets[0].Sq : "";
            }
            else if (lab.At(7.0))
            {
                m["tokens"] = (long)R.Bets.Count;
                m["after_tokens"] = c.ChipsOf(1);
                y.Respawn(me, L.At(new Vec3(-4, 1.0f, 5.5f)));
                R.Timer = 0.01;
            }
            else if (lab.At(7.2))
            {
                m["phase_spin"] = R.Phase;
                R.Pocket = 3;   // red, odd, 1-9
            }
            else if (lab.At(15.5))
            {
                m["phase_after"] = R.Phase;
                m["released"] = S.Machines[0].Pid == 0;   // walked away: the machine is free again
                m["roulette_net"] = c.ChipsOf(1) - (long)m["after_tokens"]!;
                lab.Ok = (string)m["spin_press"]! == "" && (string)m["second_pull"]! == "disabled" && (bool)m["claimed"]! && (bool)m["spinning"]!
                    && (long)m["after_pull"]! == 1975 && (bool)m["resolved"]! && (bool)m["pays_right"]!
                    && (long)m["jackpot_direct"]! == 2000 && (long)m["spray"]! == SlotsRules.SprayN && (long)m["spray_total"]! == 500 && (long)m["jackpot_reset"]! == 7500
                    && (long)m["banked"]! == 500 && (bool)m["released"]! && (string)m["square"]! == "red" && (long)m["tokens"]! == 2 && (long)m["after_tokens"]! == 950
                    && (string)m["phase_spin"]! == "spin" && (string)m["phase_after"]! != "spin" && (long)m["roulette_net"]! == 50;
                lab.Done = true;
            }
        }, "spin_press \"\", claimed, second_pull disabled, spinning, after_pull 1975, resolved, pays_right, jackpot_direct 2000, spray 16, spray_total 500, jackpot_reset 7500, banked 500, released, square red, tokens 2, after_tokens 950, phase_spin spin, phase_after show, roulette_net 50, ok", prebuilt: true);

        /// <summary>casino_buttons' roulette part (casino_lab.gd:2508-2537): 10 on 18 from console 0 by buttons only; someone
        /// else can't take my console; SPIN NOW (only with a bet down) cuts the clock to 3 s, twice is refused; no bets while it
        /// spins; 18 comes in and pays 170 net.</summary>
        [UnityTest]
        public IEnumerator RouletteButtons() => Run("casino_buttons_rou", 20, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var m = lab.M;
            var R = c.Roulette;
            if (lab.At(0.2))
            {
                c.WalletOf(1)!.Chips = 1000;
                y.Respawn(me, RouletteTable.ConSpot(0) + new Vec3(0, 1.0f, 0));
            }
            else if (lab.At(0.5))
            {
                var p = new List<object?>();
                foreach (var b in new[] { "c0.kC", "c0.k1", "c0.k0", "c0.n18" })
                    p.Add(Bpt(c, 1, "roulette", b));
                m["presses"] = p;
                m["held"] = c.HeldOn("roulette", 1);
                Dummy(gs, 904, RouletteTable.ConSpot(0) + new Vec3(0.5f, 1.0f, 0.2f));
                c.Btn.LabResetRate(904);
                m["other_spin"] = c.Btn.Use(904, "roulette", "c0.spin");   // no bet of theirs (and my console): no
                m["spin_now"] = Bpt(c, 1, "roulette", "c0.spin");
                m["timer"] = System.Math.Round(R.Timer, 1);
                m["spin_twice"] = Bpt(c, 1, "roulette", "c0.spin");
            }
            else if (lab.T > 0.5 && R.Phase == "spin" && !m.ContainsKey("late"))
            {
                R.Pocket = 18;
                m["late"] = Bpt(c, 1, "roulette", "c0.red");
            }
            else if (R.Phase == "show" && m.ContainsKey("late"))
            {
                m["paid"] = c.ChipsOf(1) - 1000;
                var pr = (List<object?>)m["presses"]!;
                lab.Ok = pr.TrueForAll(x => (string)x! == "") && (long)m["held"]! == 10 && (string)m["other_spin"]! == "taken" && (string)m["spin_now"]! == ""
                    && (double)m["timer"]! <= 3.0 && (string)m["spin_twice"]! == "disabled" && (string)m["late"]! == "disabled" && (long)m["paid"]! == 170;
                lab.Done = true;
            }
        }, "presses [\"\",\"\",\"\",\"\"], held 10, other_spin taken, spin_now \"\", timer 3.0, spin_twice disabled, late disabled, paid 170", prebuilt: true);
    }
}
