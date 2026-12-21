using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using UnityEngine.TestTools;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>The Snail Derby (P4-CAS-30): the derby half of casino_games (casino_lab.gd:1084-1140) with casino_buttons'
    /// derby stage (_wb_derby: no bets once they're off), and the server half of casino_derby_net (client_lab.gd:486-620:
    /// a late joiner gets the race where it is now; a bet from DERBY 3 ("c2.") by buttons; the race camera; paid at the
    /// posted odds). The host's own client copy stands in for the remote client (the loopback delivers the table RPCs).</summary>
    public partial class CasinoLabTests
    {
        /// <summary>A ported table by id (the lead registers them in Casino.Build; until then a lab adds its own).</summary>
        static T Tbl<T>(Casino c, string id) where T : CasinoTable, new()
        {
            if (c.Tables.TryGetValue(id, out var t))
                return (T)t;
            var n = new T();
            c.AddTable(n);
            n.ServerStart();
            return n;
        }

        /// <summary>Which table has my camera now (casino.gd focus_now; "/look" = a vantage you look round from), "" = none.</summary>
        static string CamOf(Casino c, PlayerBody me)
        {
            foreach (var t in c.Tables.Values())
                if (t.FocusXf(me) is CasinoFocus f)
                    return t.Id + (f.Look ? "/look" : "");
            return "";
        }

        static string CurvesStr(DerbyTable d)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var cv in d.Curves)
            {
                foreach (var (t, x) in cv)
                    sb.Append(t.ToString("R")).Append(':').Append(x.ToString("R")).Append(',');
                sb.Append(';');
            }
            return sb.ToString();
        }

        /// <summary>casino_games, the derby half: 25 on snail 3 by buttons; post time; a slap next to the planned winner touches
        /// no snail (the curves stay as drawn); a late bet once they're off is refused; the right ticket is paid at the posted
        /// odds; 20,000 simulated race cards return about 90%.</summary>
        [UnityTest]
        public IEnumerator Derby() => Run("casino_games_derby", 40, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var D = Tbl<DerbyTable>(c, DerbyTable.Tid);
            var m = lab.M;
            if (lab.At(0.3))
            {
                var w = c.WalletOf(1)!;
                w.Chips = 1000;
                w.Earned = 10;
                D.Phase = "bets";
                D.Timer = 60.0;
                y.Respawn(me, DerbyTable.ConSpot() + new Vec3(0, 1.0f, 0));
            }
            else if (lab.At(0.6))
            {
                var p = new List<object?>();
                foreach (var b in new[] { "kC", "k2", "k5", "s2" })   // 25 on snail 3
                    p.Add(Bpt(c, 1, DerbyTable.Tid, b));
                m["presses"] = p;
            }
            else if (lab.At(0.8))
            {
                m["derby_bet"] = c.HeldOn(DerbyTable.Tid, 1);
                D.Timer = 0.01;
            }
            else if (lab.At(1.1))
            {
                m["racing"] = D.Phase;
                m["_y"] = D.Winner;
                m["late"] = Bpt(c, 1, DerbyTable.Tid, "s1");   // (no bets once they're off)
                var sp = DerbyTable.SnailPos(D.Winner, DerbySnailNow(D));
                y.Respawn(me, L.At(new Vec3(CasinoRoom.PatronX, 1.0f, sp.Z - L.C.Z)));
                m["_curves"] = CurvesStr(D);
            }
            else if (lab.At(2.8))
                SlapAt(me, DerbyTable.SnailPos(D.Winner, DerbySnailNow(D)));
            else if (lab.At(3.0))
                m["meddled"] = CurvesStr(D) != (string)m["_curves"]!;   // (fair play: a slap touches no snail)
            else if (lab.At(30.8))
            {
                m["derby_done"] = D.Phase != "race";
                int first = D.Winner;
                long want = 1000 - 25 + (first == 2 ? 25 * (D.Odds[first] + 1) : 0);
                m["derby_paid_right"] = c.ChipsOf(1) == want;
                m["derby_winner"] = (long)first;
                m["planned_winner_won"] = first == (int)m["_y"]!;
                D.LabSeed(2024);   // (Godot's runs from the table's random seed; a fixed one keeps the band check repeatable)
                var rt = D.LabRtp(20000);
                m["derby_rtp"] = rt.Rtp;
                var pr = (List<object?>)m["presses"]!;
                lab.Ok = pr.TrueForAll(x => (string)x! == "") && (long)m["derby_bet"]! == 25 && (string)m["racing"]! == "race" && (string)m["late"]! == "disabled"
                    && !(bool)m["meddled"]! && (bool)m["derby_done"]! && (bool)m["derby_paid_right"]! && (bool)m["planned_winner_won"]! && rt.Ok;
                lab.Done = true;
            }
        }, "derby_bet 25, racing race, meddled false, derby_done, derby_paid_right, derby_winner 2 (seeded by the run), derby_rtp {ok, 0.877}, ok; _wb_derby late disabled", prebuilt: true);

        static double DerbySnailNow(DerbyTable d) => d.Curves.Count > d.Winner && d.Winner >= 0 ? DerbyRules.AtTime(d.Curves[d.Winner], d.RaceT) : 0.0;

        /// <summary>casino_derby_net, the server half: a race already running when "the client" joins (OnJoin mid-race) gets the
        /// snails where they are now, not the gate; between races, 25 on snail 4 from DERBY 3 ("c2.s3") by buttons (the console
        /// remembered for its LED); the race camera is the derby's while they run; the ticket is paid at the posted odds.</summary>
        [UnityTest]
        public IEnumerator DerbyNet() => Run("casino_derby_net", 90, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var D = Tbl<DerbyTable>(c, DerbyTable.Tid);
            var m = lab.M;
            if (lab.At(0.3))
            {
                c.WalletOf(1)!.Chips = 500;
                D.Timer = 0.01;
                m["_step"] = 1;
                m["_t"] = 0.0;
                return;
            }
            if (!m.ContainsKey("_step"))
                return;
            int step = (int)m["_step"]!;
            double t = (double)m["_t"]! + 1.0 / 60.0;
            m["_t"] = t;
            void Next(int s) { m["_step"] = s; m["_t"] = 0.0; }
            switch (step)
            {
                case 1:
                    if (D.Phase == "race" && t > 3.0)
                    {
                        m["_races0"] = D.RacesSeen;
                        D.OnJoin(1);   // a late joiner: the board, and the race from where it is now
                        m["server_race_t"] = Math.Round(D.RaceT, 1);
                        Next(5);
                    }
                    break;
                case 5:
                    if (t > 0.05)   // (the loopback has delivered it: what does "the client" show?)
                    {
                        m["client_late_t"] = Math.Round(D.CT, 1);
                        m["client_races"] = (long)(D.RacesSeen - (int)m["_races0"]!);
                        Next(2);
                    }
                    break;
                case 2:
                    if (D.Phase == "bets" || t > 40.0)
                    {
                        D.Timer = 60.0;
                        c.WalletOf(1)!.Chips = 500;
                        y.Respawn(me, DerbyTable.ConSpot(2) + new Vec3(0, 1.0f, 0));
                        Next(3);
                    }
                    break;
                case 3:
                    if (t > 0.3)
                    {
                        m["bet_press"] = Bpt(c, 1, DerbyTable.Tid, "c2.s3");   // (the keypad starts at 25)
                        m["bet_held"] = c.HeldOn(DerbyTable.Tid, 1);
                        m["bet_on"] = D.Bets.Count > 0 ? (long)D.Bets[0].Snail : -1L;
                        m["console_of"] = (long)D.ConOf.Get(1, -1);
                        m["_chips0"] = c.ChipsOf(1);
                        D.Timer = 0.01;
                        Next(4);
                    }
                    break;
                case 4:
                    if (D.Phase == "race" && t > 6.0 && !m.ContainsKey("client_cam"))
                    {
                        string cam = CamOf(c, me);
                        m["client_cam"] = cam;
                    }
                    if (D.Phase == "show")
                    {
                        int w = D.Winner;
                        long want = (long)m["_chips0"]! + (w == 3 ? 25 * (D.Odds[w] + 1) : 0);
                        m["winner"] = (long)w;
                        m["paid_right"] = c.ChipsOf(1) == want;
                        lab.Ok = Math.Abs((double)m["client_late_t"]! - (double)m["server_race_t"]!) < 1.0 && (long)m["client_races"]! >= 1
                            && (string)m["bet_press"]! == "" && (long)m["bet_held"]! == 25 && (long)m["bet_on"]! == 3 && (long)m["console_of"]! == 2
                            && (string)m["client_cam"]! == DerbyTable.Tid && (bool)m["paid_right"]!;
                        lab.Done = true;
                    }
                    else if (t > 40.0)
                        lab.Done = true;
                    break;
            }
        }, "bet_held 25, bet_on 3, console_of 2, client_cam derby, paid_right, server_race_t 11.8 vs client_late_t 10.5 (Godot fails here: its client lags the race by 1.3 s, twice)", prebuilt: true);
    }
}
