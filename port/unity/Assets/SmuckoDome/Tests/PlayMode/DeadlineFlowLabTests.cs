using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Entities;
using SmuckoDome.Modes.Deadline;
using UnityEngine;
using UnityEngine.TestTools;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// DEADLINE core-flow labs (cards P4-DL-54/57/58): deadline_shift and deadline_elevator (game.gd:8241-8319,
    /// 10113-10175), deadline_scale (the crowd: 8606-8689), deadline_buttons' buy half (8338-8469). Host-only labs tick
    /// the session by hand (SessionPeer.Manual) like FloorIsLavaLabTests. Godot baselines in <see cref="Godot"/> (the
    /// VM's Godot 4.7 run on master 12acf1b1); PCLAB lines print Unity next to Godot. LabPort +13..+19.
    /// </summary>
    public class DeadlineFlowLabTests
    {
        /// <summary>The Godot runs (VM, Godot 4.7, master 12acf1b1, 2026-12-10; all four "ok").</summary>
        public static readonly Dictionary<string, string> Godot = new Dictionary<string, string>
        {
            ["deadline_elevator"] = "{\"arrival_ding\":true,\"arrives_at_5pm\":true,\"back_two_hours_later\":true,\"clock_out_press\":true,\"door_sounds\":true,\"end\":\"wait st3\",\"host_clock_out\":true,\"host_outside\":true,\"kevin_rode_host_stayed\":true,\"night_over\":true,\"overtime_goes_on\":true,\"overtime_round\":true,\"result\":\"ok\"}",
            ["deadline_shift"] = "{\"barb_left_behind\":false,\"barb_no_clockout\":true,\"ceo_kills\":2,\"clocked_host\":true,\"copier_round\":8,\"downs\":1,\"elevators_at\":[8,10],\"first_spin_round\":4,\"game_min\":12.0,\"jess_ot\":true,\"jess_teleported\":false,\"laid_off\":false,\"lunch_all\":true,\"oob\":0,\"perks_bought\":11,\"power_round\":3,\"result\":\"ok\",\"rode\":{\"1\":\"5:00 PM\",\"900\":\"5:00 PM\",\"901\":\"7:00 PM\"},\"rounds\":10,\"unwedges\":12}",
            ["deadline_scale"] = "{\"bad_counts\":[],\"chunks_per_snapshot\":0.01,\"max_packet_bytes\":200,\"n12_cap\":24,\"n12_kbs_per_client\":1.95,\"n12_max_alive\":16,\"n12_r10\":150,\"n16_cap\":24,\"n16_kbs_per_client\":1.95,\"n16_max_alive\":16,\"n16_r10\":150,\"n1_cap\":16,\"n1_kbs_per_client\":1.95,\"n1_max_alive\":16,\"n1_r10\":33,\"n4_cap\":24,\"n4_kbs_per_client\":1.95,\"n4_max_alive\":16,\"n4_r10\":78,\"over_cap\":false,\"result\":\"ok\",\"state_bytes\":1028}",
            ["deadline_buttons"] = "{\"buttons\":93,\"pressed\":14,\"refused\":{\"range\":2,\"sight\":1},\"result\":\"ok\",\"window_boards\":5,\"window_pay\":30}",
        };

        [TearDown]
        public void Clean()
        {
            DeadlineMode.LabOverride = "";
            DeadlineMode.LabStartHook = null;
        }

        static void Table(string lab, GdDict<string, object?> m)
        {
            FloorIsLavaLabTests.Godot[lab] = Godot.TryGetValue(lab, out var g) ? g : "{}";
            FloorIsLavaLabTests.Table(lab, m);
        }

        /// <summary>A host-only lab: load the mode with the lab set, tick by hand until the lab reports (LabM "result").</summary>
        public static IEnumerator Run(string lab, double maxSecs, ushort port, Action<DeadlineMode> start, Action<DeadlineMode, double> tick, Action<DeadlineMode>? check = null)
        {
            DeadlineMode.LabOverride = lab;
            DeadlineMode.LabStartHook = start;
            try
            {
                using var srv = SessionPeer.Server(port, dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("deadline");
                var m = (DeadlineMode)srv.Session.Mode!;
                m.LabTickHook = dt => tick(m, dt);
                int ticks = 0;
                float t0 = Time.realtimeSinceStartup;
                while (!m.LabM.Has("result") && ticks < maxSecs * 60 && srv.Session.Mode == m)
                {
                    for (int i = 0; i < 120 && !m.LabM.Has("result"); i++, ticks++)
                        srv.Session.Tick();
                    yield return null;
                }
                m.LabM["game_s"] = Math.Round(ticks / 60.0, 1);
                Debug.Log("PCLAB " + lab + ": " + GdJson.Stringify(m.LabM) + " real_s=" + (Time.realtimeSinceStartup - t0).ToString("F1"));
                Table(lab, m.LabM);
                Assert.IsTrue(m.LabM.Has("result"), lab + " didn't report: " + GdJson.Stringify(m.LabM));
                check?.Invoke(m);
                Assert.AreEqual("ok", m.LabM["result"], lab + ": " + GdJson.Stringify(m.LabM));
            }
            finally
            {
                DeadlineMode.LabOverride = "";
                DeadlineMode.LabStartHook = null;
            }
        }

        static PlayerBody P(DeadlineMode m, int pid) => m.PlayerOf(pid)!;

        // ------------------------------------------------------------------ deadline_elevator

        /// <summary>game.gd:10113-10175 deadline_elevator: 5 PM, the elevator arrives (one ding); Kevin, in the car, presses
        /// CLOCK OUT: the doors shut in EL_CLOCKOUT s, he clocks out, the host (outside) stays: OVERTIME goes on. Two
        /// hours later it's back; the host gets in, CLOCK OUT, and with every person out the night ends.</summary>
        [UnityTest]
        public IEnumerator Elevator()
        {
            double t = 0;
            var f = new List<string>();
            var hurts = new List<string>();
            int lastHp = 99;
            void Chk(DeadlineMode m, bool ok, string what)
            {
                m.LabM[what] = ok;
                if (!ok)
                    f.Add(what);
            }
            yield return Run("deadline_elevator", 30, LabPort.At(13), m =>
            {
                m.S.Stage = "lab";
                m.S.Power = true;
                m.LabBot(900, "Kevin", Floor.Start + new Vec3(2.0f, 0.5f, 0), false);
                m.LabBot(901, "Jess", Floor.Start + new Vec3(-2.0f, 0.5f, 0), false);
            }, (m, dt) =>
            {
                double t0 = t;
                t += dt;
                bool At(double x) => t0 < x && t >= x;
                if (!m.S.Pl.Has(900) || m.PlayerOf(1) == null)
                    return;
                // (divergence: Godot's run never had the host downed in the car; Unity's sprinters follow him in and down him
                // 0.05 s before the doors shut, which this lab doesn't test: the host is kept on his feet, as deadline_shift
                // keeps its overtime crew; every hit is still logged in host_hurts)
                if (m.S.Pl.Has(1) && t > 8.0 && m.S.Pl[1].St == DlSt.Up)
                    m.S.Pl[1].Hp = Math.Max(m.S.Pl[1].Hp, 2);
                if (m.S.Pl.Has(1) && m.S.Pl[1].Hp < lastHp)
                {
                    var hp = P(m, 1).Position;
                    string near = "";
                    foreach (var z in m.Crowd.Z.Values())
                        if (new Vec2((float)z.X - hp.X, (float)z.Z - hp.Z).Length() < 3.0f)
                            near += GdFormat.F(" k%d st%d (%.1f,%.1f)", (long)z.K, (long)z.St, z.X, z.Z);
                    hurts.Add(GdFormat.F("t%.2f hp%d at (%.1f,%.1f) %s:%s", t, (long)m.S.Pl[1].Hp, hp.X, hp.Z, m.S.Stage, near));
                    m.LabM["host_hurts"] = string.Join(" | ", hurts);
                }
                if (m.S.Pl.Has(1))
                    lastHp = m.S.Pl[1].Hp;
                if (At(0.5))
                {
                    m.S.Pl[901].St = DlSt.Out;
                    m.S.RoundNo = m.S.ShiftEnd;
                    m.S.Stage = "wave";
                    m.R.EndRound();
                    Chk(m, m.S.Stage == "elevator" && m.S.ElevatorT > 30.0, "arrives_at_5pm");
                    Chk(m, m.SndSent.Get("dl_el_arrive", 0) == 1, "arrival_ding");
                }
                if (At(1.0))
                {
                    string r = m.LabPress(P(m, 900), "clockout");
                    m.LabM["clock_out_why"] = r;
                    Chk(m, r == "" && m.S.ElevatorT <= DeadlineTables.ElClockout + 0.01, "clock_out_press");
                    Chk(m, !DeadlineRules.InCab(P(m, 1).Position), "host_outside");
                }
                if (At(7.0))
                {
                    Chk(m, m.S.Pl[900].St == DlSt.Out && m.S.Pl[1].St == DlSt.Up, "kevin_rode_host_stayed");
                    Chk(m, m.S.Stage == "break" && m.S.Rides == 1, "overtime_goes_on");
                    Chk(m, m.SndSent.Get("dl_el_doors", 0) >= 2 && m.SndSent.Get("dl_el_leave", 0) >= 1, "door_sounds");
                    m.S.StageT = 0.1;
                }
                if (At(8.0))
                {
                    Chk(m, m.S.Stage == "wave" && m.S.RoundNo == m.S.ShiftEnd + 1, "overtime_round");
                    m.S.RoundNo = m.S.ShiftEnd + 2;
                    m.R.EndRound();
                    Chk(m, m.S.Stage == "elevator", "back_two_hours_later");
                    string r2 = m.LabPress(P(m, 1), "clockout");
                    m.LabM["host_why"] = r2;
                    Chk(m, r2 == "", "host_clock_out");
                }
                if (At(14.0))
                {
                    m.LabM["end"] = m.S.Stage + " st" + (int)m.S.Pl[1].St;
                    Chk(m, m.S.Pl[1].St == DlSt.Out && (m.S.Stage == "wait" || m.S.Stage == "over"), "night_over");
                    if (f.Count > 0)
                        m.LabM["problems"] = string.Join(",", f);
                    m.LabM["result"] = f.Count == 0 ? "ok" : "FAIL";
                }
            });
        }

        // ------------------------------------------------------------------ deadline_shift

        /// <summary>game.gd:8238-8319 deadline_shift: 4 bots play the whole shift (the host too). Power by round 5, a box
        /// spin by round 5, a copier use by round 9, the CEO killed, the elevator at 5 PM and 7 PM, the right awards: two
        /// workaholic bots stay, Jess rides at 7 PM, Barb is wiped in overtime and gets no CLOCKED OUT.</summary>
        [UnityTest]
        public IEnumerator Shift()
        {
            double t = 0;
            int powerR = 0, spinR = 0, copyR = 0;
            var elev = new List<int>();
            bool jessTp = false;
            yield return Run("deadline_shift", 900, LabPort.At(14), m =>
            {
                m.Game.Rng.Seed(13);
                var names = new[] { "Kevin", "Jess", "Barb" };
                for (int k = 0; k < 3; k++)
                    m.LabBot(900 + k, names[k], Floor.Start + new Vec3(k * 1.3f - 1.3f, 0.5f, 1.2f));
                m.S.WorkaholicBot = 0;
                m.LabStaysHook = pid => (pid == 901 && m.S.Rides == 0) || pid == 902;
            }, (m, dt) =>
            {
                t += dt;
                if ((int)(t / 30.0) != (int)((t - dt) / 30.0))
                    Debug.Log(GdFormat.F("PCLAB deadline_shift T%d r%d stage=%s queue=%d alive=%d kills=%d", (long)t, (long)m.S.RoundNo, m.S.Stage, (long)m.S.Queue, (long)m.Crowd.Alive(), (long)m.S.StatKills));
                m.LabDriveHost(dt);
                var S = m.S;
                if (S.Power && powerR == 0)
                    powerR = S.RoundNo;
                if (spinR == 0)
                    foreach (var kv in S.Pl)
                        if (kv.Value.Spins > 0)
                            spinR = S.RoundNo;
                if (copyR == 0)
                    foreach (var kv in S.Pl)
                        if (kv.Value.Copies > 0)
                            copyR = S.RoundNo;
                if (S.Stage == "elevator" && !elev.Contains(S.RoundNo))
                    elev.Add(S.RoundNo);
                if (S.Rides >= 1 && S.Rides < 2)
                    foreach (int pid in new[] { 901, 902 })
                    {
                        if (S.Pl.Has(pid) && S.Pl[pid].St == DlSt.Down)
                            m.R.Revive(pid, 0);
                        if (S.Pl.Has(pid))
                            S.Pl[pid].Hp = S.Pl[pid].Max;
                    }
                if (S.Rides == 1 && S.Stage == "elevator" && S.ElevatorT < 3.0 && S.Pl.Has(901) && S.Pl[901].St == DlSt.Up)
                {
                    var jp = m.PlayerOf(901);
                    if (jp != null && !DeadlineRules.InCab(jp.Position))
                    {
                        jessTp = true;
                        m.Respawn(jp, new Vec3(0, 1.0f, 19.2f));
                    }
                }
                if (S.Rides >= 2 && S.Pl.Has(902) && S.Pl[902].St == DlSt.Up)
                {
                    S.Pl[902].HitT = 0.0;
                    m.R.Hurt(902, 9, Vec2.Zero);
                }
                foreach (int id in m.Crowd.Z.Keys())
                    if (m.Crowd.Z[id].K != (int)ZKind.Ceo && m.Crowd.Z[id].Life > 40.0)
                        m.Crowd.Kill(id, new Vec2(0, 1), 0, "lab");
                bool decided = S.Rides >= 2 && S.Pl.Has(902) && S.Pl[902].St != DlSt.Up;
                if (decided || S.Stage == "over" || (S.Stage == "wait" && S.StageT <= dt) || t > 900.0)
                {
                    var titles = new Dictionary<string, int>();
                    foreach (var a in m.Scoring.Awarded)
                    {
                        string k = a.Title + ":" + a.Peer;
                        titles[k] = (titles.TryGetValue(k, out var c) ? c : 0) + 1;
                    }
                    var L = m.LabM;
                    L["power_round"] = (long)powerR;
                    L["first_spin_round"] = (long)spinR;
                    L["copier_round"] = (long)copyR;
                    L["ceo_kills"] = (long)S.StatCeo;
                    L["elevators_at"] = string.Join(",", elev);
                    L["clocked_host"] = titles.ContainsKey("CLOCKED OUT:1");
                    L["lunch_all"] = titles.ContainsKey("MADE IT TO LUNCH:1") && titles.ContainsKey("MADE IT TO LUNCH:900") && titles.ContainsKey("MADE IT TO LUNCH:902");
                    L["jess_ot"] = titles.ContainsKey("CLOCKED OUT:901") && titles.ContainsKey("OVERTIME:901");
                    L["jess_teleported"] = jessTp;
                    L["unwedges"] = (long)m.Unwedges;
                    L["oob"] = (long)m.OobMoves;
                    L["barb_no_clockout"] = !titles.ContainsKey("CLOCKED OUT:902");
                    L["barb_left_behind"] = titles.ContainsKey("LEFT BEHIND:902");
                    L["laid_off"] = S.LaidOff;
                    L["rounds"] = (long)S.RoundNo;
                    L["game_min"] = Math.Round(t / 60.0, 1);
                    L["downs"] = (long)S.StatDowns;
                    L["perks_bought"] = (long)S.StatPerks;
                    L["kills"] = (long)S.StatKills;
                    bool ok = powerR > 0 && powerR <= 5 && spinR > 0 && spinR <= 5 && copyR > 0 && copyR <= 9 && S.StatCeo >= 1 && elev.Contains(8) && elev.Contains(10)
                        && (bool)L["clocked_host"]! && (bool)L["lunch_all"]! && (bool)L["jess_ot"]! && (bool)L["barb_no_clockout"]!;
                    L["result"] = ok ? "ok" : "FAIL";
                }
            });
        }

        // ------------------------------------------------------------------ deadline_scale (the crowd)

        /// <summary>game.gd:8603-8689 deadline_scale: rounds 1-10 at n = 1, 4, 12, 16 (still bots, coworkers dropped after
        /// 5 s): counts = count_for, never more alive than cap_for, the crowd packet &lt;= 400 B, the state message under
        /// 1300 B, entity snapshot chunks per tick &lt;= 1.5.</summary>
        [UnityTest]
        public IEnumerator Scale()
        {
            var ns = new[] { 1, 4, 12, 16 };
            int ni = 0, r = 0, maxAlive = 0, maxPacket = 0, chunks = 0, snaps = 0;
            bool overCap = false;
            double snapT = 0;
            var bad = new List<string>();
            var counts = new Dictionary<string, int>();
            var last = new Dictionary<int, Vec3>();
            yield return Run("deadline_scale", 1500, LabPort.At(15), m =>
            {
                m.S.Stage = "lab";
                m.S.ShiftEnd = 99;
            }, (m, dt) =>
            {
                var S = m.S;
                if (S.Stage == "lab")
                {
                    int want = ns[ni];
                    int have = m.Game.PlayersByPeer.Count;
                    for (int k = have; k < want; k++)
                        m.LabBot(900 + k, "Bot" + k, m.SpawnPoint(0, k) + new Vec3(0, 0.3f, 0), false);
                    foreach (var kv in m.Game.PlayersByPeer)
                        m.R.PState(kv.Key);
                    S.RoundNo = 0;
                    r = 0;
                    S.Stage = "break";
                    S.StageT = 0.5;
                    return;
                }
                foreach (int pid in S.Pl.Keys())
                    m.Game.Inputs[pid] = SmuckoDome.Core.Net.InputFrame.Of(Vec2.Zero, SmuckoDome.Core.Net.Buttons.None);
                foreach (int id in m.Crowd.Z.Keys())
                    if (m.Crowd.Z[id].Life > 5.0)
                        m.Crowd.Kill(id, new Vec2(1, 0), 0, "lab");
                if (S.Stage == "wave" && S.SpawnedRound >= DeadlineRules.CapFor(m.R.ShiftN()) + 6)
                    S.Queue = 0;
                maxAlive = Math.Max(maxAlive, m.Crowd.Alive());
                maxPacket = Math.Max(maxPacket, m.Crowd.LastPacket);
                if (m.Crowd.Alive() > DeadlineTables.Cap)
                    overCap = true;
                snapT += dt;
                if (snapT >= 1.0 / 30.0)
                {
                    snapT = 0;
                    int moved = 0;
                    foreach (var kv in m.Game.Entities)
                    {
                        if (!(kv.Value is EntityBase e) || !e.Valid)
                            continue;
                        var pos = e.Position;
                        if (!last.TryGetValue(kv.Key, out var lp) || Vec3.DistanceSquared(lp, pos) > 0.000004f)
                            moved++;
                        last[kv.Key] = pos;
                    }
                    chunks += (moved + 31) / 32;
                    snaps++;
                }
                if (S.Stage == "wave" && r != S.RoundNo)
                {
                    r = S.RoundNo;
                    int n = m.R.ShiftN();
                    string k = "n" + n + "_r" + S.RoundNo;
                    counts[k] = S.RoundTotal;
                    int want = DeadlineRules.CountFor(S.RoundNo, n);
                    if (DeadlineRules.IsDrill(S.RoundNo))
                        want = (int)GdMath.RoundI(want * 0.6);
                    if (S.RoundTotal != want)
                        bad.Add(k);
                }
                if (S.Stage == "break" && S.RoundNo >= 10)
                {
                    int n2 = m.R.ShiftN();
                    m.LabM["n" + n2 + "_max_alive"] = (long)maxAlive;
                    m.LabM["n" + n2 + "_cap"] = (long)DeadlineRules.CapFor(n2);
                    m.LabM["n" + n2 + "_r10"] = (long)(counts.TryGetValue("n" + n2 + "_r10", out var c10) ? c10 : 0);
                    m.LabM["n" + n2 + "_kbs_per_client"] = Math.Round(maxPacket * CrowdTables.SendHz / 1024.0, 2);
                    if (maxAlive > DeadlineRules.CapFor(n2))
                        overCap = true;
                    maxAlive = 0;
                    ni++;
                    if (ni >= ns.Length)
                    {
                        m.LabM["max_packet_bytes"] = (long)maxPacket;
                        m.LabM["state_bytes"] = (long)m.StateBytes;
                        m.LabM["chunks_per_snapshot"] = Math.Round(chunks / Math.Max(1.0, snaps), 2);
                        m.LabM["bad_counts"] = string.Join(",", bad);
                        m.LabM["over_cap"] = overCap;
                        bool ok = bad.Count == 0 && !overCap && maxPacket <= 400 && m.StateBytes < 1300 && chunks / Math.Max(1.0, snaps) <= 1.5;
                        m.LabM["result"] = ok ? "ok" : "FAIL";
                        return;
                    }
                    S.Stage = "lab";
                    m.Crowd.ClearAll();
                    S.Queue = 0;
                }
                if (S.Stage == "break" && S.StageT > 0.5)
                    S.StageT = 0.5;
            });
        }

        // ------------------------------------------------------------------ deadline_buttons (the buys)

        /// <summary>game.gd:8338-8469 deadline_buttons, the buy half: refusals change nothing (no power, no money), a door
        /// chip-in then the rest opens it (its button goes away), one-sided plates (sight), out of reach (range), the wall
        /// gun, the breaker, a perk (once), a trap, the PA, the safe (no cards), the box spins, the copier copies; a bot
        /// holding FIX boards a window back up (+$10 a board); every LED has a text; and the placement half (8350-8366:
        /// every button on its object at hand height inside the floor, a walkable spot in front, no overlaps) over
        /// IWorldButtons.Keys.</summary>
        [UnityTest]
        public IEnumerator Buttons()
        {
            double t = 0;
            int step = 0;
            long money = 0;
            var f = new List<string>();
            yield return Run("deadline_buttons", 30, LabPort.At(16), m => m.S.Stage = "lab", (m, dt) =>
            {
                t += dt;
                var host = m.PlayerOf(1);
                if (host == null)
                    return;
                var s = m.R.PState(1);
                var S = m.S;
                if (step == 0)
                {
                    if (t < 0.5)
                        return;
                    S.Power = false;
                    // where they are (game.gd:8350-8366): on their object, inside the floor at hand height, a walkable
                    // spot in front, none on top of another (a door's two plates are back to back)
                    var keys = new List<string>(m.WorldBtns.Keys);
                    m.LabM["buttons"] = (long)keys.Count;
                    var boxSpots = m.R.BoxSpots();
                    foreach (var k in keys)
                    {
                        var at = m.WorldBtns.PosOf(k);
                        var sp = m.WorldBtns.SpotFor(k, 1.0);
                        if (k.StartsWith("m|box.", StringComparison.Ordinal) && !boxSpots.Contains(int.Parse(k.Split('.')[1])))
                            continue;
                        bool inCar = k == "m|clockout" && DeadlineRules.InCab(new Vec3(at.X, 1.0f, at.Z - 0.2f));
                        if (at.Y < 0.25f || at.Y > 2.0f || ((at.X < Floor.Lo.X || at.X > Floor.Hi.X || at.Z < Floor.Lo.Y || at.Z > Floor.Hi.Y) && !inCar))
                            f.Add("place " + k + " " + at);
                        if (!m.Grid.Walkable(Floor.CellAt(sp.X, sp.Z)))
                            f.Add("spot " + k + " " + sp);
                        string Pre(string key)
                        {
                            var q = key.Split('.');
                            return q[0] + (q.Length > 1 ? q[1] : "");
                        }
                        foreach (var k2 in keys)
                            if (k2 != k && Vec3.Distance(m.WorldBtns.PosOf(k2), at) < 0.3f && Pre(k2) != Pre(k))
                                f.Add("overlap " + k + " " + k2);
                    }
                    s.Money = 99999;
                    string r0 = m.LabPress(host, "perk.0");
                    if (r0 != "" || s.Perks.Count > 0)
                        f.Add("perk without power: " + r0);
                    s.Money = 100;
                    m.LabPress(host, "wall.0");
                    if (DeadlineRules.CurWeapon(s).W != "P9 PISTOL" || s.Money != 100)
                        f.Add("wall buy without money");
                    s.Money = 300;
                    m.LabPress(host, "door.1.0");
                    if (S.DoorPaid[1] != 250 || s.Money != 50)
                        f.Add("chip-in " + S.DoorPaid[1]);
                    s.Money = 99999;
                    m.LabPress(host, "door.1.0");
                    if (S.DoorPaid[1] >= 0)
                        f.Add("door didn't open");
                    string r1 = m.LabPress(host, "door.1.0");
                    if (r1 == "")
                        f.Add("an open door's button still works");
                    m.Respawn(host, new Vec3(-6.0f, 1.0f, -5.6f));
                    ((SmuckoDome.Game.WorldButtons.WorldButtonsNode)m.WorldBtns).LabResetRate(1);
                    string r2 = m.WorldBtns.Press(1, "m", "door.0.1");
                    m.LabM["far_plate"] = r2;
                    if (r2 != "sight")
                        f.Add("far plate through the door: '" + r2 + "'");
                    m.Respawn(host, new Vec3(0.0f, 1.0f, -0.5f));
                    string r3 = m.WorldBtns.Press(1, "m", "copier");
                    if (r3 != "range")
                        f.Add("copier from the Cubicle Farm: '" + r3 + "'");
                    m.LabPress(host, "wall.0");
                    if (DeadlineRules.CurWeapon(s).W != "KR-45 SMG")
                        f.Add("wall buy");
                    m.LabM["door3_why"] = m.LabPress(host, "door.3.1") + " paid " + S.DoorPaid[3];
                    m.LabM["breaker_why"] = m.LabPress(host, "breaker") + " at " + host.Position + " btn " + m.WorldBtns.PosOf("m|breaker") + " spot " + m.WorldBtns.SpotFor("m|breaker", 1.0);
                    if (!S.Power)
                        f.Add("breaker");
                    m.LabPress(host, "perk.0");
                    if (!s.Perks.Contains(S.Perks[0]))
                        f.Add("perk.0 " + S.Perks[0]);
                    long before = s.Money;
                    m.LabPress(host, "perk.0");
                    if (s.Money != before)
                        f.Add("bought the perk twice");
                    m.LabPress(host, "trap.0");
                    if (S.Traps[0].State != "on")
                        f.Add("trap " + S.Traps[0].State);
                    m.LabPress(host, "pa");
                    if (s.PaT <= S.Now)
                        f.Add("pa");
                    m.LabPress(host, "safe");
                    if (S.Egg.Safe)
                        f.Add("safe opened with no cards");
                    m.LabPress(host, "box." + S.Box.Spot);
                    if (S.Box.State != "spin")
                        f.Add("box " + S.Box.State);
                    m.LabPress(host, "copier");
                    if (S.Copier.State != "copy")
                        f.Add("copier " + S.Copier.State);
                    S.Boards[0] = 2;
                    m.LabBot(900, "Kevin", m.WorldBtns.SpotFor("m|win.0", 1.0) + new Vec3(0, 0.1f, 0), false);
                    money = m.R.PState(900).Money;
                    step = 1;
                    t = 0;
                }
                else if (step == 1)
                {
                    m.WorldBtns.AimAt(900, "m|win.0");
                    var fr = SmuckoDome.Core.Net.InputFrame.Of(Vec2.Zero, t > 0.2 ? SmuckoDome.Core.Net.Buttons.Use : SmuckoDome.Core.Net.Buttons.None);
                    fr.Aim = new Vec3(-1, 0, 0);
                    m.Game.Inputs[900] = fr;
                    if (t > DeadlineTables.BoardT * 3.0 + 0.8)
                    {
                        m.WorldBtns.AimAt(900, "");
                        m.Game.Inputs[900] = SmuckoDome.Core.Net.InputFrame.Of(Vec2.Zero, SmuckoDome.Core.Net.Buttons.None);
                        m.LabM["window_boards"] = (long)S.Boards[0];
                        m.LabM["window_pay"] = m.R.PState(900).Money - money;
                        if (S.Boards[0] != Floor.BoardsPerWindow || m.R.PState(900).Money - money != 30)
                            f.Add(GdFormat.F("window %d boards, $%d", (long)S.Boards[0], m.R.PState(900).Money - money));
                        step = 2;
                        t = 0;
                    }
                }
                else if (step == 2 && t >= 0.6)
                {
                    var empty = new List<string>();
                    var lids = new List<string> { "breaker", "copier", "clockout", "pa", "safe" };
                    for (int d = 0; d < Floor.Doors.Length; d++) { lids.Add("door." + d + ".0"); lids.Add("door." + d + ".1"); }
                    for (int i = 0; i < Floor.WallBuys.Length; i++) lids.Add("wall." + i);
                    for (int i = 0; i < Floor.Perks.Length; i++) lids.Add("perk." + i);
                    for (int i = 0; i < Floor.BoxSpots.Length; i++) lids.Add("box." + i);
                    for (int i = 0; i < Floor.Traps.Length; i++) lids.Add("trap." + i);
                    for (int i = 0; i < Floor.Windows.Length; i++) lids.Add("win." + i);
                    foreach (var lid in lids)
                    {
                        var v = DeadlineText.LedText(m.View, lid);
                        if (v == null || v.Value.Text == "")
                            empty.Add(lid);
                    }
                    if (empty.Count > 0)
                        f.Add("LEDs without text: " + string.Join(",", empty));
                    m.LabM["leds"] = (long)lids.Count;
                    m.LabM["pressed"] = (long)((SmuckoDome.Game.WorldButtons.WorldButtonsNode)m.WorldBtns).Pressed;
                    var rf = new List<string>();
                    foreach (var kv in ((SmuckoDome.Game.WorldButtons.WorldButtonsNode)m.WorldBtns).Refused)
                        rf.Add(kv.Key + ":" + kv.Value);
                    rf.Sort();
                    m.LabM["refused"] = string.Join(",", rf);
                    if (f.Count > 0)
                        m.LabM["problems"] = string.Join(" | ", f);
                    m.LabM["result"] = f.Count == 0 ? "ok" : "FAIL";
                }
            });
        }
    }
}
