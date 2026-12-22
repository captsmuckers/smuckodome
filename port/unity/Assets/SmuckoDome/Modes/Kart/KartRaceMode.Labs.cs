using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Procgen;
using SmuckoDome.Game.Entities;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.Kart
{
    /// <summary>
    /// P4-KART-29..33, the lab branches inside the mode (kart_race.gd:2663-3240, kept as the GDScript keeps them, gated on
    /// the lab name): the host on CPU autopilot, the track labs (half the karts take every shortcut), kart_grid16,
    /// kart_rules, kart_drift, kart_jump, kart_items, kart_feel (KartFeelLab), the finish report, kart_procgen and the cup
    /// report. Each ends with <see cref="LabReport"/>: <see cref="LabM"/> (Core's lab_m) and <see cref="LabDone"/> for the
    /// PlayMode tests (Tests/PlayMode/KartLabTests.cs). kart_net's client half is the test's own (a real FishNet client).
    /// </summary>
    public sealed partial class KartRaceMode
    {
        public GdDict<string, object?> LabM => Race != null ? Race.LabM : _labM0;
        readonly GdDict<string, object?> _labM0 = new GdDict<string, object?>();
        public bool LabDone;
        double _klabT;
        KartFeelLab? _feel;
        /// <summary>kart_net (the test's client): the client's report.</summary>
        public GdDict<string, object?>? LabNet;

        /// <summary>mode.gd lab_report: the LAB line (and the tests' flag).</summary>
        public void LabReport()
        {
            if (LabDone)
                return;
            LabDone = true;
            Debug.Log(GdFormat.F("LAB %s %s", Lab, GdJson.Stringify(LabM)));
        }

        long L(string k) => LabM.TryGetValue(k, out var v) && v != null ? Convert.ToInt64(v) : 0L;
        double Dbl(string k, double d = 0.0) => LabM.TryGetValue(k, out var v) && v != null ? Convert.ToDouble(v) : d;

        /// <summary>kart_race.gd:2722-2786 _lab_tick.</summary>
        void LabTick(double dt)
        {
            if (!Lab.StartsWith("kart", StringComparison.Ordinal) || LabDone)
                return;
            var R = Race!;
            _klabT += dt;
            if (!ByPid.TryGetValue(1, out var me))
                return;
            if (!me.LabAuto && Lab != "kart_drift" && Lab != "kart_feel" && Lab != "kart_net")
                me.LabAuto = true;   // the host's kart is on CPU autopilot (_bot_drive): _human_drive leaves its controls alone
            if (TrackLab() && me.R.LabSc == null)
                for (int k = 0; k < Racers.Count; k++)
                {
                    Racers[k].R.LabSc = k % 2 == 1;
                    R.Reroll(Racers[k].R, Game.Rng);
                }
            switch (Lab)
            {
                case "kart_drift": LabDrift(me); return;
                case "kart_jump": LabJump(dt); return;
                case "kart_items": LabItems(dt); return;
                case "kart_grid16": LabGrid(); return;
                case "kart_rules": LabRules(); return;
                case "kart_offtrack": LabOffTrack(dt); return;
                case "kart_net":
                    me.LabHoldH = true;
                    if (_klabT > 90.0)
                    {
                        LabM["timeout"] = true;
                        LabM["ok"] = false;
                        LabReport();
                    }
                    return;
                case "kart_feel":
                    _feel ??= new KartFeelLab(this);
                    me.LabGas = 0.7;   // floor it with 0.7 s of the countdown left: a rocket start
                    var res = _feel.Tick(dt);
                    if (res != null)
                    {
                        foreach (var kv in res)
                            LabM[kv.Key] = kv.Value;
                        LabM["rocket"] = me.R.Rocket;
                        LabM["ok"] = KartFeelLab.Passed(LabM);
                        LabReport();
                    }
                    if (_klabT > 200.0)
                    {
                        Debug.Log("LAB kart_feel timeout " + GdJson.Stringify(_feel.Out));
                        LabReport();
                    }
                    return;
            }
            // The host races on CPU autopilot like everyone else.
            if (R.State == "race")   // (home too: with nobody at the wheel it kept its last controls and went off into the sea)
                BotDrive(me, dt);
            if (_klabT > 300.0)
            {
                Debug.Log(GdFormat.F("LAB %s timeout", Lab));
                R.State = "done";
            }
        }

        /// <summary>kart_race.gd:2791-2823 _lab_grid: 16 karts, four columns, every slot on the road, none overlapping, all
        /// within 22 m of the line; after GO everyone gets away.</summary>
        void LabGrid()
        {
            var R = Race!;
            if (R.State == "grid" && !LabM.Has("slots"))
            {
                var pts = new List<Vec3>();
                int offRoad = 0;
                double maxBack = 0.0;
                for (int i = 0; i < Racers.Count; i++)
                {
                    var g = T!.GridPos(i);
                    pts.Add(g);
                    if (T.RoadDist(new Vec2(g.X, g.Z)).D > T.W * 0.5 - 0.6)
                        offRoad += 1;
                    maxBack = Math.Max(maxBack, g.Z);
                }
                double minGap = 99.0;
                for (int a = 0; a < pts.Count; a++)
                    for (int b = a + 1; b < pts.Count; b++)
                        minGap = Math.Min(minGap, pts[a].DistanceTo(pts[b]));
                LabM["slots"] = (long)pts.Count;
                LabM["cols"] = (long)T!.GridCols;
                LabM["off_road"] = (long)offRoad;
                LabM["min_gap"] = GdMath.Snapped(minGap, 0.01);
                LabM["max_back"] = GdMath.Snapped(maxBack, 0.1);
            }
            if (R.State == "race")
            {
                if (ByPid.TryGetValue(1, out var me))
                    BotDrive(me, 1.0 / 60.0);
                if (R.RaceT > 6.0)
                {
                    LabM["respawns_6s"] = L("respawns");
                    long moved = 0;
                    foreach (var r in Racers)
                        if (r.R.Prog > 20.0)
                            moved += 1;
                    LabM["got_away"] = moved;
                    LabM["ok"] = L("slots") == 16 && L("cols") == 4 && L("off_road") == 0 && Dbl("min_gap") > 2.2 && Dbl("max_back") < 22.0
                        && L("respawns_6s") == 0 && moved >= 14;
                    LabReport();
                }
            }
        }

        /// <summary>kart_race.gd:2829-2889 _lab_rules: the race rules (a CPU crossing first doesn't start the window; a lone
        /// human 2nd doesn't win; finished karts can't be spun; a slip and a slowing aren't hits; time out = the furthest
        /// human wins) and the sounds.</summary>
        void LabRules()
        {
            var R = Race!;
            if (R.State != "race" || LabM.Has("ok"))
                return;
            ByPid.TryGetValue(1, out var me);
            Racer? cpu = null, other = null;
            foreach (var r in Racers)
            {
                if (r.R.Cpu && cpu == null)
                    cpu = r;
                else if (r.R.Cpu && other == null)
                    other = r;
            }
            if (me == null || cpu == null || other == null || R.RaceT < 1.0)
                return;
            me.R.Laps = 0;
            R.LapDone(me.R);
            R.LapDone(me.R);
            me.R.Laps = 0;
            cpu.R.Laps = RaceLaps - 1;
            R.LapDone(cpu.R);
            var snd = new GdDict<string, object?>();
            foreach (var kv in R.SndLog)
                snd[kv.Key] = kv.Value;
            LabM["sounds"] = snd;
            LabM["cpu_first_starts_window"] = R.FirstFinT >= 0.0;
            LabM["finished_spun"] = R.Spin(cpu.R, 1.0, me.R, "test");
            long hits0 = me.R.Hits;
            long spun0 = other.R.Spun;
            R.Put("oil", me.R, other.Kart.Position, t => t.Uses = 3);
            other.R.HazT = 0.0;
            R.ItemsTick(1.0 / 60.0, Game.Rng);
            LabM["slipped"] = other.R.SlickT > 0.0;
            other.R.HazT = 0.0;
            LabM["slowed"] = R.Slow(other.R, 1.0, 0.7);
            LabM["hits_from_slip_and_slow"] = me.R.Hits - hits0;
            LabM["spun_from_slip"] = other.R.Spun - spun0;
            var card = Core.Modes.Intros.Card("kart", _ => null);
            string cardTxt = (card.Goal ?? "") + " " + string.Join(" ", card.How ?? Array.Empty<string>()) + " " + (card.Tip ?? "") + " " + (card.Score ?? "");
            LabM["card_numbers"] = (cardTxt.Contains(GdFormat.F("%d laps", (long)Laps)) || cardTxt.Contains("{laps}")) && cardTxt.Contains(GdFormat.F("%d s", (long)FinishWindow));
            // S1 + overtime: the clock runs out with the lone human behind a CPU -> no human win; then ahead -> wins
            TimeLeft = 0.0;
            R.TimeLeft = 0.0;
            R.TimedOut = true;
            R.State = "done";
            string txt = R.ResultsText();
            LabM["solo_behind_wins"] = R.WinnerPid != 0;
            foreach (var r in Racers)
                if (r != me)
                    r.R.Fin = false;
            me.R.Prog = 1e6;   // furthest along now
            R.WinnerPid = 0;
            R.Awarded.Clear();
            R.ResultsText();
            LabM["solo_ahead_wins"] = R.WinnerPid == 1;
            long Snd(string k) => snd.TryGetValue(k, out var v) ? Convert.ToInt64(v) : 0L;
            LabM["ok"] = !(bool)LabM["cpu_first_starts_window"]! && !(bool)LabM["finished_spun"]! && (bool)LabM["slipped"]!
                && L("hits_from_slip_and_slow") == 0 && L("spun_from_slip") == 0 && !(bool)LabM["solo_behind_wins"]!
                && (bool)LabM["solo_ahead_wins"]! && txt != "" && (bool)LabM["slowed"]! && (bool)LabM["card_numbers"]!
                && (RaceLaps < 3 || Snd("kart_lap") == 1) && Snd("kart_final") == 1 && Snd("kart_finish") == 1;
            LabReport();
        }

        /// <summary>Gas up the straight, drift right, hold the stick hard the other way, let go, measure the boost.</summary>
        void LabDrift(Racer me)
        {
            T!.Pads.Clear();   // (the drift's boost alone)
            var v = me.Kart;
            double t = _klabT - 4.6;   // after the countdown (and past the gate's posts)
            double steer = 0.0;
            int b = 0;
            if (t > 2.0 && t < 4.1)
            {
                steer = t < 2.2 ? 0.6 : -1.0;   // (held right out: it runs on, and never swaps sides)
                b = 16;
            }
            else if (t >= 4.1 && t < 4.6)
                steer = 0.5;
            var f = InputFrame.Of(Vec2.Zero, (Buttons)b);
            f.Raw = new Vec2((float)steer, -1.0f);
            f.Aim = new Vec3(0, 0, -1);
            Game.Inputs[1] = f;
            double spd = v.Velocity.LengthGd();
            if (t > 1.5 && t < 2.0)
                LabM["speed_before"] = spd;
            if (t > 2.6 && t < 4.0)
            {
                LabM["drifting"] = me.R.C.Drift;
                LabM["charge"] = me.R.C.Charge;
            }
            if (t > 4.1 && t < 5.1)
                LabM["speed_after"] = Math.Max(Dbl("speed_after"), spd);
            if (t > 5.5)
            {
                LabM["prog"] = me.R.Prog;
                LabM["ok"] = L("drift_level") >= 2 && L("drift_starts") == 1 && L("flicks") == 0 && Dbl("speed_after") > Dbl("speed_before", 99.0) + 4.0;
                LabReport();
            }
        }

        static readonly Vec2 JumpDirLab = ParkTrack.JumpDir;
        bool _jumpGo;

        /// <summary>kart_race.gd:2920-2965 _lab_jump: the host goes over the duck pond ramp with a boost, a CPU without one;
        /// the boosted kart lands on the far bank, the other gets wet.</summary>
        void LabJump(double dt)
        {
            var R = Race!;
            if (R.State != "race")
                return;
            int jump = -1;
            for (int k = 0; k < T!.Shortcuts.Count; k++)
                if (T.Shortcuts[k].Name == "jump")
                    jump = k;
            var sc = T.Shortcuts[jump];
            var start = T.Wp[sc.From] - (T.Wp[sc.From] - T.Wp[sc.From - 1]).Normalized() * 18.0f;
            if (!_jumpGo)
            {
                _jumpGo = true;
                for (int k = 0; k < 2; k++)
                {
                    var r = Racers[k];
                    var f = (sc.Pts[0] - start).Normalized();
                    var at = start + new Vec2(-f.Y, f.X) * (k * 2.0f - 1.0f) * 1.5f - f * (k * 8.0f);   // one behind the other: no bumping
                    ResetBody(r.Kart, T.G3(at, 0.9));
                    r.Kart.Rotation = Quat.CreateFromAxisAngle(GdVec.Up, (float)KartTrack.YawOf(f));
                    var route = new List<Vec2> { start };
                    route.AddRange(sc.Pts);
                    route.Add(T.Wp[sc.To]);
                    route.Add(T.Wp[sc.To + 1]);
                    r.R.Route = route;
                    r.R.Narrow = new List<bool>();
                    for (int q = 0; q < route.Count; q++)
                        r.R.Narrow.Add(true);
                    r.R.RouteI = 0;
                    r.LabT = 0.0;
                }
                LabM["boosted_fell"] = 0L;
                LabM["plain_fell"] = 0L;
            }
            var top = sc.Pts[1];
            for (int k = 0; k < 2; k++)
            {
                var r = Racers[k];
                if (r.LabDone)
                    continue;
                r.LabT += dt;
                r.R.Draft = 0.0;   // (one behind the other: no slipstream into the question)
                var pos = Xz(r.Kart.Position);
                BotDrive(r, dt);   // override the bot's own shortcut decisions: stay on the jump line
                r.R.RouteI = Math.Clamp(r.R.RouteI, 0, r.R.Route.Count - 2);
                if (k == 0 && pos.DistanceTo(top) < 14.0f && !r.LabBoosted)
                {
                    r.LabBoosted = true;
                    KartRace.GiveBoost(r.R, 1.6, KartRace.HufferPow);
                }
                if (r.R.Respawns > 0)
                {
                    LabM[k == 0 ? "boosted_fell" : "plain_fell"] = 1L;
                    r.LabDone = true;
                }
                else if ((pos - top).Dot(JumpDirLab) > 22.0f && r.Kart.Position.Y > T.FallY + 0.3)
                {
                    LabM[k == 0 ? "boosted_land" : "plain_land"] = GdMath.Snapped((pos - top).Dot(JumpDirLab), 0.1);
                    r.LabDone = true;
                }
                else if (r.LabT > 12.0)
                {
                    LabM[GdFormat.F("timeout_%d", (long)k)] = GdMath.Snapped(pos.DistanceTo(top), 0.1);
                    r.LabDone = true;
                }
            }
            if (Racers[0].LabDone && Racers[1].LabDone)
            {
                LabM["ok"] = L("boosted_fell") == 0 && LabM.Has("boosted_land") && L("plain_fell") == 1;
                LabReport();
            }
        }

        /// <summary>(port) kart_items: the items' stage (Tests/PlayMode/KartItemsTests.cs sets the scenes): the host and three CPUs
        /// stand where they're put on the first straight, drive only where they're told (R.LabMv) and use nothing by
        /// themselves.</summary>
        void LabItems(double dt)
        {
            Race!.BotWants = (_, __) => (false, false);
            T!.Pads.Clear();   // (nor are they thrown about by the road)
            foreach (var r in Racers)
            {
                r.R.LabMv ??= Vec2.Zero;
                r.StuckT = 0.0;
            }
            BotDrive(ByPid[1], dt);
        }

        double _oT = -1.0, _oWait;

        /// <summary>(port) kart_offtrack: the host races up the speedway's start straight on autopilot, then (94 m up, past the pit wall and the waypoint it goes back to, in the
        /// first checkpoint's stretch) turns hard right and drives straight across the infield. It must be rescued within
        /// a few seconds, back on the road at or behind where it left it; the CPUs racing round are never rescued.</summary>
        void LabOffTrack(double dt)
        {
            var R = Race!;
            if (R.State != "race" || LabM.Has("ok"))
                return;
            var me = ByPid[1];
            T!.Pads.Clear();   // (nobody turns off the road in mid air)
            BotDrive(me, dt);
            var pos = Xz(me.Kart.Position);
            if (_oT < 0.0)
            {
                if (me.R.Laps == 0 && me.R.LastCp == 0 && me.R.S > 50.0)
                    me.R.LabMv = pos.X < 3.5f ? new Vec2(0.3f, -1f) : new Vec2(0f, -1f);   // (over to the right side first, so what's timed is leaving the road, not crossing it)
                if (me.R.Laps == 0 && me.R.LastCp == 0 && me.R.S > 94.0)
                {
                    _oT = 0.0;
                    me.R.LabMv = new Vec2(1, 0);   // due east, across the infield, north of the pits
                    LabM["left_s"] = GdMath.Snapped(me.R.S, 0.1);
                    LabM["left_at"] = GdFormat.Str(new Vec2((float)Math.Round(pos.X), (float)Math.Round(pos.Y)));
                }
                return;
            }
            _oT += dt;
            if (me.R.Rescues == 0)
            {
                LabM["max_x"] = Math.Max(Dbl("max_x", -99.0), Math.Round((double)pos.X, 1));
                if (_oT > 8.0)
                {
                    LabM["ok"] = false;
                    LabM["why"] = "never rescued";
                    LabReport();
                }
                return;
            }
            if (!LabM.Has("rescue_t"))
            {
                LabM["rescue_t"] = GdMath.Snapped(_oT, 0.01);
                me.R.LabMv = null;   // back to racing
            }
            _oWait += dt;
            if (_oWait < 0.1)
                return;   // (the next ticks' progress: where round the lap it is now)
            if (!LabM.Has("rescued_s"))
            {
                LabM["rescued_s"] = GdMath.Snapped(me.R.S, 0.1);
                LabM["rescued_road"] = GdMath.Snapped(T!.RoadDist(pos).D, 0.1);
                LabM["rescued_at"] = GdFormat.Str(new Vec2((float)Math.Round(pos.X), (float)Math.Round(pos.Y)));
                LabM["cue_sent"] = Me != null && Me.Off;
            }
            if (_oWait < 4.0)
                return;   // (race on a while: back on the road, no second rescue)
            LabM["rescues"] = (long)me.R.Rescues;
            LabM["offtrack"] = L("offtrack");
            LabM["offtrack_ai"] = L("offtrack_ai");
            LabM["ok"] = Dbl("rescue_t") < 3.0 && Dbl("rescued_s") <= Dbl("left_s") + 0.5 && Dbl("rescued_road") < T!.W * 0.5
                && me.R.Rescues == 1 && L("offtrack") == 1 && L("offtrack_ai") == 0 && LabM["cue_sent"] is bool cs && cs;
            LabReport();
        }

        /// <summary>kart_race.gd:3100-3123 _lab_finish: the race report (track labs: every kart finished, unstuck &lt;= 4).</summary>
        void LabFinish()
        {
            var R = Race!;
            var order = new List<Racer>(Racers);
            GdSort.Custom(order, (x, y) => x.R.Rank < y.R.Rank);
            long fin = 0;
            var times = new List<object?>();
            double best = 1e9;
            foreach (var r in order)
            {
                if (r.R.Fin)
                {
                    fin += 1;
                    times.Add(GdMath.Snapped(r.R.FinT, 0.1));
                }
                if (r.R.BestLap > 0.0)
                    best = Math.Min(best, r.R.BestLap);
            }
            LabM["track"] = TrackId;
            LabM["racers"] = (long)order.Count;
            LabM["finished"] = fin;
            LabM["times"] = times;
            LabM["best_lap"] = best;
            LabM["lap_len"] = T!.LapLen;
            LabM["race_t"] = R.RaceT;
            // the off-track rescues (KartOffTrack.cs): how many, whose
            LabM["offtrack"] = L("offtrack");
            LabM["offtrack_ai"] = L("offtrack_ai");
            var offBy = new List<object?>();
            foreach (var r in order)
                if (r.R.Rescues > 0)
                    offBy.Add(GdFormat.F("%s x%d", r.R.Name, (long)r.R.Rescues));
            LabM["offtrack_by"] = offBy;
            // the items: hits, drops, how long karts were out of control, by whom
            double outT = 0.0, outMax = 0.0, raced = 0.0;
            long laps = 0, spun = 0;
            foreach (var r in order)
            {
                outT += r.R.OutT;
                outMax = Math.Max(outMax, r.R.OutMax);
                raced += r.R.Fin ? r.R.FinT : R.RaceT;
                laps += r.R.LapTimes.Count;
                spun += r.R.Spun;
            }
            LabM["laps_done"] = laps;
            LabM["spun_per_lap"] = GdMath.Snapped((double)(spun + L("slips")) / Math.Max(laps, 1), 0.01);
            LabM["out_share"] = GdMath.Snapped(outT / Math.Max(raced, 1.0), 0.001);
            LabM["out_max"] = GdMath.Snapped(outMax, 0.01);
            if (TrackLab())
            {
                var scT = new List<object?>();
                var mainT = new List<object?>();
                foreach (var r in Racers)
                {
                    if (r.R.LapTimes.Count == 0)
                        continue;
                    (r.R.LabSc == true ? scT : mainT).Add(r.R.LapTimes[0]);
                }
                LabM["lap_shortcuts"] = scT;
                LabM["lap_main"] = mainT;
                LabM["ok"] = fin == order.Count && L("unstuck") <= 4;
            }
            if (ByPid.TryGetValue(1, out var host))
            {
                LabM["host_place"] = (long)(host.R.Rank + 1);
                LabM["host_max_v"] = host.MaxV;
            }
            LabReport();
        }

        /// <summary>kart_race.gd:2552-2568 (in _cup_results_text): the kart_cup report.</summary>
        void LabCupReport()
        {
            var R = Race!;
            var rows = R.Standings(new GdDict<string, long>()).Rows;
            LabM["cup"] = CupState!.Id;
            var st = new List<object?>();
            long total = 0;
            bool fours = true;
            foreach (var r in rows)
            {
                var pl = new List<object?>();
                foreach (var x in r.Places) pl.Add(x);
                st.Add(new List<object?> { r.Name, r.Pts, pl });
                total += r.Pts;
                fours = fours && r.Places.Count == 4;
            }
            long want = 0;
            for (int i = 0; i < rows.Count; i++)
                want += i < KartRace.CupPoints.Length ? KartRace.CupPoints[i] : 0;
            double hostPlay = Scoring.PlayTime.Get(1, 0.0);
            LabM["standings"] = st;
            LabM["points_total"] = total;
            LabM["host_play_s"] = hostPlay;
            LabM["ok"] = L("cup_races") == 4 && total == want * 4 && fours && hostPlay > 120.0 && (R.WinnerPid == 0 || R.WinnerPid == 1);
            LabReport();
        }

        /// <summary>kart_race.gd:3169-3240 _lab_procgen: 200 box seeds x every track through gen_rows + check_rows, each twice
        /// (determinism), the pads' arrows, no checkpoint inside a shortcut. Nothing is built.</summary>
        void LabProcgen()
        {
            int nSeeds = 200;
            var fails = new List<string>();
            var outT = new GdDict<string, object?>();
            foreach (var id in KartRace.TrackIds)
            {
                var tr = KartTracks.Make(id)!;
                var classic = new List<BoxRow>(tr.BoxRows);
                tr.ApplyRows(0);
                if (tr.BoxRows.Count != classic.Count || tr.CurbFlip.Count != 0)
                    fails.Add(GdFormat.F("%s: seed 0 isn't the classic rows", id));
                long falls = 0, nondet = 0, bad = 0;
                var seen = new HashSet<string>();
                for (int s = 1; s <= nSeeds; s++)
                {
                    var g1 = tr.GenRows(s);
                    var g2 = tr.GenRows(s);
                    if (g1.Fallback)
                    {
                        falls += 1;
                        continue;
                    }
                    string h1 = Key(g1), h2 = Key(g2);
                    if (h1 != h2)
                        nondet += 1;
                    seen.Add(h1);
                    if (tr.CheckRows(g1.Rows, g1.Flip) != "")
                        bad += 1;
                }
                string arrows = tr.CheckPadArrows();
                if (arrows != "")
                    fails.Add(GdFormat.F("%s: %s", id, arrows));
                if (tr.Pads.Count == 0)
                    fails.Add(GdFormat.F("%s: no boost pads", id));
                foreach (var sc in tr.Shortcuts)
                    foreach (int ci in tr.Cps)
                        if (ci > sc.From && ci < sc.To)
                            fails.Add(GdFormat.F("%s: checkpoint %d is inside shortcut %s", id, (long)ci, sc.Name));
                if (nondet > 0)
                    fails.Add(GdFormat.F("%s: %d layouts differ between two runs", id, nondet));
                if (bad > 0)
                    fails.Add(GdFormat.F("%s: %d accepted layouts fail the validator", id, bad));
                if (falls > nSeeds / 10)
                    fails.Add(GdFormat.F("%s: %d of %d seeds fell back to classic", id, falls, (long)nSeeds));
                outT[id] = new GdDict<string, object?> { ["fallbacks"] = falls, ["nondeterministic"] = nondet, ["failed_validator"] = bad,
                    ["distinct"] = (long)seen.Count, ["pads"] = (long)tr.Pads.Count };
            }
            LabM["seeds"] = (long)nSeeds;
            LabM["tracks"] = outT;
            if (fails.Count > 0)
                LabM["FAIL"] = string.Join("; ", fails);
            LabM["ok"] = fails.Count == 0;
            LabReport();
        }

        static string Key(RowsResult g)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var r in g.Rows)
                sb.Append(GdFormat.F("%d,%d,%s,%s,%d;", (long)r.A, (long)r.B, GdFormat.Str(r.T), r.Pat ?? "", (long)r.Side));
            foreach (var f in g.Flip)
                sb.Append(f ? '1' : '0');
            return sb.ToString();
        }

        /// <summary>kart_race.gd:2675-2710 _shot_tick (--kart-shot screenshots): not in the port's command line yet.</summary>
        void ShotTick(double dt) { }

        /// <summary>net_lab.gd client_frame: the PlayMode test drives the client itself (Tests/PlayMode/KartNetLabTests).</summary>
        void NetLabFrame(double dt) { }

        /// <summary>(kart_net) the client's per-tick hook after a predicted step: the test reads <see cref="Own"/> itself.</summary>
        void PredLabFrame(VehicleBody v) { }

        /// <summary>kart_race.gd:2715-2719 _s_lab_net: the client's report.</summary>
        void LabNetReport(GdDict<string, object?> d)
        {
            if (Lab != "kart_net")
                return;
            LabNet = d;
        }
    }
}
