using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Entities;
using SmuckoDome.Modes.Deadline;
using UnityEngine;
using UnityEngine.TestTools;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// DEADLINE host-only rule labs (cards P4-DL-54 down, 55 path, 56 box / trap / egg): game.gd:8481-8601, 7895-7985,
    /// 7990-8187, ported line for line onto <see cref="DeadlineFlowLabTests.Run"/> (the session ticked by hand). Godot
    /// baselines in <see cref="Godot"/>; PCLAB lines print Unity next to Godot. LabPort +2..+12.
    /// </summary>
    public class DeadlineRulesLabTests
    {
        /// <summary>The Godot runs (VM, Godot 4.7, this branch's games/deadline, headless --fixed-fps 60, 2026-12-10).</summary>
        public static readonly Dictionary<string, string> Godot = new Dictionary<string, string>
        {
            ["deadline_down"] = "{\"back_next_round\":true,\"benched\":true,\"crawl_m\":0.84,\"crawls\":true,\"down_after_3\":true,\"fired_down\":true,\"game_over\":true,\"interrupted\":true,\"on_balcony\":true,\"result\":\"ok\",\"revive_energy_s\":2.0,\"revive_s\":4.0,\"self_revives\":3,\"solo_stays_down_4th\":true,\"up_after_2\":true}",
            ["deadline_box"] = "{\"copy_name\":\"BULLET HOSE\",\"copy_up\":true,\"copying\":true,\"early_steal_blocked\":true,\"moved_after_uses\":8,\"new_spot\":true,\"refunded\":true,\"regift_after_8\":true,\"result\":\"ok\",\"roll_worst_err\":0.01,\"tray\":true}",
            ["deadline_trap"] = "{\"blamed\":true,\"friend_down\":true,\"in_lobby\":true,\"kill_paid\":true,\"on\":true,\"paid\":true,\"result\":\"ok\",\"shaft_kill\":true}",
            ["deadline_egg"] = "{\"all_perks\":true,\"award\":true,\"cards\":3,\"cards_dropped\":3,\"dance\":true,\"golden_stapler\":true,\"promoted\":true,\"result\":\"ok\",\"safe_open\":true,\"upload_s\":45.0}",
            ["deadline_cod"] = "{\"crawlers\":7,\"drag_to\":[23.1,-4.0],\"drops_capped\":4,\"pay\":{\"gun\":50,\"head\":100,\"hit\":10,\"melee\":130},\"result\":\"ok\",\"round_sizes\":[10,12,21,29,37,78,6,8,13,18,24],\"sale_boxes\":8,\"sounds\":17,\"speeds\":{\"1\":[100,0,0],\"2\":[100,0,0],\"3\":[83,17,0],\"8\":[0,98,2],\"14\":[0,0,100]},\"tray_s\":15.0,\"window_swipes\":1}",
            ["deadline_path"] = "{\"boards_first\":true,\"closed_doors_stop_them\":true,\"map_cells\":4160,\"map_problems\":[],\"max_stuck_s\":0.5,\"misses\":[],\"result\":\"ok\",\"slowest_s\":24.0,\"tests\":22}",
            ["deadline_minimap"] = "{\"line\":\"mates=2 zeds=1 open=3 size=(140.0, 140.0)\",\"result\":\"ok\"}",
            ["deadline_spectate"] = "{\"back_to_work\":true,\"bled_out\":true,\"body_back\":true,\"body_hidden\":true,\"downed_not_watching\":true,\"downed_p9\":true,\"first\":900,\"lmb_next\":true,\"result\":\"ok\",\"rmb_back\":true,\"watching_teammate\":true}",
        };

        [TearDown]
        public void Clean()
        {
            DeadlineMode.LabOverride = "";
            DeadlineMode.LabStartHook = null;
        }

        static IEnumerator Run(string lab, double maxSecs, ushort port, Action<DeadlineMode> start, Action<DeadlineMode, double> tick)
        {
            if (Godot.TryGetValue(lab, out var g))
                DeadlineFlowLabTests.Godot[lab] = g;
            return DeadlineFlowLabTests.Run(lab, maxSecs, port, start, tick);
        }

        static void Hurt(DeadlineMode m, int pid, int n, Vec2 from)
        {
            if (m.S.Pl.Has(pid))
                m.S.Pl[pid].HitT = 99.0;
            m.R.Hurt(pid, n, from);
        }

        static void In(DeadlineMode m, int pid, Vec2 mv, Buttons b) => m.Game.Inputs[pid] = InputFrame.Of(mv, b);

        static double Snap(double v, double step) => Math.Round(v / step) * step;

        // ------------------------------------------------------------------ deadline_down

        /// <summary>game.gd:8481-8601 deadline_down: solo LAZARUS self-revives x3 and the 4th down sticks; 2 hits up, the
        /// 3rd down; crawl and fire while down; revive 4 s (2 s with LAZARUS); a hit interrupts it; bleed out to the
        /// balcony and back next hour; everyone down = game over.</summary>
        [UnityTest]
        public IEnumerator Down()
        {
            double t = 0;
            int step = 0;
            bool wasDown = false;
            Vec3 x0 = Vec3.Zero;
            double back = 0.0, xMin = double.MaxValue;
            double started = -1;
            yield return Run("deadline_down", 120, LabPort.At(2), m => m.S.Stage = "lab", (m, dt) =>
            {
                t += dt;
                var host = m.PlayerOf(1);
                if (host == null)
                    return;
                var s = m.R.PState(1);
                var L = m.LabM;
                void Next()
                {
                    step++;
                    t = 0;
                }
                switch (step)
                {
                    case 0:
                        if (t < 0.05)
                        {
                            s.Perks = new List<string> { "LAZARUS PILLS" };
                            L["self_revives"] = 0L;
                        }
                        if (s.St == DlSt.Up && wasDown)
                            L["self_revives"] = (long)L["self_revives"]! + 1;
                        if (s.St == DlSt.Up && t > 0.3)
                            for (int k = 0; k < DeadlineTables.Hits; k++)
                                Hurt(m, 1, 1, new Vec2(host.Position.X + 1, host.Position.Z));
                        wasDown = s.St == DlSt.Down;
                        if (t > 18.0)
                        {
                            L["solo_stays_down_4th"] = s.St == DlSt.Down;
                            m.R.Revive(1, 0);
                            s.Perks = new List<string>();
                            m.LabBot(900, "Helper", host.Position + new Vec3(3, 0.5f, 0), false);
                            Next();
                        }
                        break;
                    case 1:
                        if (t > 0.5 && t - dt <= 0.5)
                        {
                            // (the spot Godot's run reached after step 0's three downs: the 3rd hit throws you into the
                            // wall at z -1.74 from here; step 0's knock-downs land Unity ~0.7 m elsewhere)
                            host.Teleport(new Vec3(-10.40644f, 0.85f, -0.841305f));
                            host.Velocity = Vec3.Zero;
                            host.AngularVelocity = Vec3.Zero;
                        }
                        if (t > 1.0 && t - dt <= 1.0)
                        {
                            s.Hp = s.Max;
                            Hurt(m, 1, 1, new Vec2(0, 5));
                            Hurt(m, 1, 1, new Vec2(0, 5));
                            L["up_after_2"] = s.St == DlSt.Up;
                            s.HitT = 0.0;
                            Hurt(m, 1, 1, new Vec2(0, 5));
                            L["down_after_3"] = s.St == DlSt.Down;
                            x0 = host.Position;
                            s.DownShots = 0;
                        }
                        else if (t > 1.0)
                        {
                            In(m, 1, new Vec2(1, 0), (int)(t * 10) % 3 == 0 ? Buttons.Slap : Buttons.None);
                            back = Math.Max(back, new Vec2(host.Position.X - x0.X, host.Position.Z - x0.Z).Length());
                            xMin = Math.Min(xMin, host.Position.X);
                            if ((int)(t * 4) != (int)((t - dt) * 4))
                                Debug.Log(GdFormat.F("PCLAB deadline_down crawl t%.2f pos %s vel %s up %s knocked %.2f st %d", t, host.Position.ToString(), host.Velocity.ToString(), host.Up.ToString(), host.Knocked, (long)s.St));
                            if (t > 3.5)
                            {
                                double moved = new Vec2(host.Position.X - x0.X, host.Position.Z - x0.Z).Length();
                                L["crawl_m"] = Math.Round(moved, 2);
                                // crawl_m (Godot's gate: > 0.5) is the 3rd hit's throw back (12 m/s into the wall at z -1.74,
                                // ~1.76 m) minus the crawl forward (+x) until the toppled body comes to rest: a difference of
                                // two near-equal distances. Traced from the same spot the throw is the same to the cm in
                                // both engines and the crawl as fast (0.8-1.2 m/s), but PhysX's capsule topples slower and
                                // comes to rest ~0.45 s later, so it crawls 1.44 m back to Godot's 1.09 and ends nearer the
                                // start (0.44 m vs 0.84). The gate takes Godot's 0.5 m on the crawl itself (from the
                                // furthest point back) and checks the throw against Godot's (1.76 m, +-10%).
                                double fwd = host.Position.X - xMin;
                                L["crawl_fwd_m"] = Math.Round(fwd, 2);
                                L["thrown_m"] = Math.Round(back, 2);
                                L["crawls"] = fwd > 0.5 && moved < 5.0 && Math.Abs(back - 1.76) <= 0.18;
                                L["fired_down"] = s.DownShots > 0;
                                In(m, 1, Vec2.Zero, Buttons.None);
                                Next();
                            }
                        }
                        break;
                    case 2:
                    case 3:
                    {
                        var bot = m.PlayerOf(900)!;
                        if (t < dt * 1.5)
                        {
                            if (step == 3)
                            {
                                m.S.Pl[900].Perks = new List<string> { "LAZARUS PILLS" };
                                if (s.St == DlSt.Up)
                                {
                                    s.HitT = 0.0;
                                    for (int k = 0; k < DeadlineTables.Hits; k++)
                                        Hurt(m, 1, 1, new Vec2(0, 5));
                                }
                            }
                            m.Respawn(bot, host.Position + new Vec3(0.9f, 0.3f, 0));
                            started = -1.0;
                        }
                        var bs = m.S.Pl[900];
                        bs.Hp = bs.Max;
                        if ((bot.Position - host.Position).Length() > 1.2f)
                            m.Respawn(bot, host.Position + new Vec3(0.9f, 0.3f, 0));
                        In(m, 900, Vec2.Zero, Buttons.Use);
                        if (started < 0.0 && s.Rev > 0.0)
                            started = t;
                        if (s.St == DlSt.Up)
                        {
                            double took = t - Math.Max(started, 0.0);
                            L[step == 2 ? "revive_s" : "revive_energy_s"] = Snap(took, 0.05);
                            In(m, 900, Vec2.Zero, Buttons.None);
                            Next();
                        }
                        else if (t > 10.0)
                        {
                            L["revive_failed_" + step] = true;
                            Next();
                        }
                        break;
                    }
                    case 4:
                    {
                        var bot2 = m.PlayerOf(900)!;
                        if (t < dt * 1.5)
                        {
                            m.S.Pl[900].Perks = new List<string>();
                            s.HitT = 0.0;
                            for (int k = 0; k < DeadlineTables.Hits; k++)
                                Hurt(m, 1, 1, new Vec2(0, 5));
                            m.Respawn(bot2, host.Position + new Vec3(0.9f, 0.3f, 0));
                        }
                        In(m, 900, Vec2.Zero, t < 4.5 ? Buttons.Use : Buttons.None);
                        if ((bot2.Position - host.Position).Length() > 1.2f)
                            m.Respawn(bot2, host.Position + new Vec3(0.9f, 0.3f, 0));
                        if (t > 2.0 && t - dt <= 2.0)
                        {
                            double before = s.Rev;
                            Hurt(m, 900, 1, new Vec2(host.Position.X - 2, host.Position.Z));
                            L["interrupted"] = before > 0.3 && s.Rev == 0.0;
                        }
                        if (t > 5.0)
                        {
                            In(m, 900, Vec2.Zero, Buttons.None);
                            Next();
                        }
                        break;
                    }
                    case 5:
                        if (t > DeadlineTables.BleedT + 1.0)
                        {
                            L["benched"] = s.St == DlSt.Bench;
                            L["on_balcony"] = host.Position.Y > Floor.BalconyY - 0.5;
                            m.R.StartRound();
                            m.S.Stage = "lab";
                            m.Crowd.ClearAll();
                            m.S.Queue = 0;
                            L["back_next_round"] = s.St == DlSt.Up && host.Position.Y < 3.0f;
                            Next();
                        }
                        break;
                    case 6:
                        if (t > 0.5 && t - dt <= 0.5)
                            foreach (int pid in new[] { 1, 900 })
                            {
                                m.S.Pl[pid].HitT = 0.0;
                                for (int k = 0; k < DeadlineTables.Hits; k++)
                                    Hurt(m, pid, 1, new Vec2(0, 5));
                            }
                        if (t > 1.0)
                        {
                            L["game_over"] = L.Get("game_over", false) is bool go && go;
                            bool B(string k) => L.Get(k, false) is bool b && b;
                            double N(string k) => L.Has(k) ? Convert.ToDouble(L[k]) : 0.0;
                            bool ok = B("down_after_3") && B("up_after_2") && B("crawls") && B("fired_down")
                                && Math.Abs(N("revive_s") - DeadlineTables.ReviveT) < 0.35 && Math.Abs(N("revive_energy_s") - DeadlineTables.ReviveT * 0.5) < 0.35
                                && B("interrupted") && B("benched") && B("on_balcony") && B("back_next_round") && B("game_over")
                                && (long)N("self_revives") == 3 && B("solo_stays_down_4th");
                            L["result"] = ok ? "ok" : "FAIL";
                        }
                        break;
                }
            });
        }

        // ------------------------------------------------------------------ deadline_box

        /// <summary>game.gd:7988-8072 deadline_box: roll weights (4000 rolls, worst error &lt; 0.03); the box moves after
        /// 6-10 uses with the last spin refunded, to a new spot; nobody else takes the offer before 8 s, anyone after
        /// (the re-gift); the copier with a forced jam: 3 slaps clear it, the tray hands back the BULLET HOSE upgraded.</summary>
        [UnityTest]
        public IEnumerator Box()
        {
            double t = 0;
            int step = 0, uses = 0, spot0 = 0;
            yield return Run("deadline_box", 120, LabPort.At(3), m =>
            {
                m.S.Stage = "lab";
                m.S.Power = true;
            }, (m, dt) =>
            {
                t += dt;
                var host = m.PlayerOf(1);
                if (host == null)
                    return;
                var s = m.R.PState(1);
                var S = m.S;
                var L = m.LabM;
                switch (step)
                {
                    case 0:
                    {
                        var counts = new Dictionary<string, int>();
                        for (int k = 0; k < 4000; k++)
                        {
                            string r = m.R.Roll();
                            counts[r] = (counts.TryGetValue(r, out var c) ? c : 0) + 1;
                        }
                        int total = 0;
                        foreach (var r in DeadlineTables.Rolls)
                            total += r.Weight;
                        double worst = 0.0;
                        foreach (var r in DeadlineTables.Rolls)
                        {
                            double want = (double)r.Weight / total;
                            double got = (counts.TryGetValue(r.Name, out var c) ? c : 0) / 4000.0;
                            worst = Math.Max(worst, Math.Abs(got - want));
                        }
                        L["roll_worst_err"] = Snap(worst, 0.001);
                        m.LabBot(900, "Thief", host.Position + new Vec3(1, 0.5f, 0), false);
                        step = 1;
                        uses = 0;
                        t = 0;
                        s.Money = 99999;
                        break;
                    }
                    case 1:
                        if (S.Box.State == "idle")
                        {
                            m.LabPress(host, "box." + S.Box.Spot);
                            uses++;
                        }
                        else if (S.Box.State == "offer")
                            m.LabPress(host, "box." + S.Box.Spot);
                        else if (S.Box.State == "moving")
                        {
                            L["moved_after_uses"] = (long)(uses - 1);
                            L["refunded"] = s.Money == 99999 - (uses - 1) * DeadlineTables.BoxPrice;
                            spot0 = S.Box.Spot;
                            step = 2;
                        }
                        break;
                    case 2:
                        if (S.Box.State == "idle")
                        {
                            L["new_spot"] = S.Box.Spot != spot0;
                            step = 3;
                            m.LabPress(host, "box." + S.Box.Spot);
                            t = 0;
                        }
                        break;
                    case 3:
                    {
                        var thief = m.PlayerOf(900)!;
                        var ts = m.R.PState(900);
                        if (S.Box.State == "offer")
                        {
                            string before = DeadlineRules.CurWeapon(ts).W;
                            if (S.Box.T > 3.0 && S.Box.T < 3.0 + dt * 1.5)
                            {
                                m.LabPress(thief, "box." + S.Box.Spot, 0.8f);
                                L["early_steal_blocked"] = S.Box.State == "offer";
                            }
                            if (S.Box.T > 8.2)
                            {
                                m.LabPress(thief, "box." + S.Box.Spot, 0.8f);
                                L["regift_after_8"] = S.Box.State == "idle" && DeadlineRules.CurWeapon(ts).W != before;
                                step = 4;
                                t = 0;
                            }
                        }
                        break;
                    }
                    case 4:
                        if (t < dt * 1.5)
                        {
                            s.Slots = new List<DlWeapon> { DeadlineRules.Weapon("KR-45 SMG") };
                            s.Cur = 0;
                            m.R.ForceJam = true;
                            m.LabPress(host, "copier");
                            L["copying"] = S.Copier.State == "copy";
                        }
                        if (S.Copier.State == "jam")
                        {
                            m.Respawn(host, new Vec3(Floor.Copier.X, 1, Floor.Copier.Y + 0.6f));
                            if ((int)(t * 10) % 5 == 0)
                                host.SlapAnim = 0.25;
                        }
                        if (S.Copier.State == "ready")
                        {
                            L["tray"] = true;
                            m.LabPress(host, "copier");
                        }
                        if (t > 2.0 && S.Copier.State == "idle")
                        {
                            var w = DeadlineRules.CurWeapon(s);
                            L["copy_name"] = DeadlineWire.WName(w);
                            L["copy_up"] = w.Up;
                            bool B(string k) => L.Get(k, false) is bool b && b;
                            long mu = L.Has("moved_after_uses") ? (long)L["moved_after_uses"]! : 0;
                            bool ok = (double)L["roll_worst_err"]! < 0.03 && mu >= 6 && mu <= 10 && B("refunded") && B("new_spot") && B("early_steal_blocked")
                                && B("regift_after_8") && B("copy_up") && (string)L["copy_name"]! == "BULLET HOSE" && B("tray");
                            L["result"] = ok ? "ok" : "FAIL";
                        }
                        else if (t > 15.0)
                            L["result"] = "FAIL copier";
                        break;
                }
            });
        }

        // ------------------------------------------------------------------ deadline_trap

        /// <summary>game.gd:8075-8117 deadline_trap: SHAFT DOORS kills pay the buyer; a friend shoved in goes down, lands
        /// in the lobby, and it's blamed on the buyer.</summary>
        [UnityTest]
        public IEnumerator Trap()
        {
            double t = 0;
            int step = 0;
            long money = 0;
            yield return Run("deadline_trap", 30, LabPort.At(4), m =>
            {
                m.S.Stage = "lab";
                m.S.Power = true;
            }, (m, dt) =>
            {
                t += dt;
                var host = m.PlayerOf(1);
                if (host == null)
                    return;
                var s = m.R.PState(1);
                var L = m.LabM;
                switch (step)
                {
                    case 0:
                        m.LabBot(900, "Kevin", new Vec3(-3, 0.5f, 13), false);
                        m.Respawn(host, new Vec3(-3, 1, 11));
                        s.Money = 1000;
                        m.LabPress(host, "trap.2");
                        m.Respawn(host, new Vec3(-3, 1, 11));
                        L["paid"] = s.Money == 0;
                        L["on"] = m.S.Traps[2].State == "on";
                        m.Crowd.Spawn((int)ZKind.Intern, new DlEntry { Kind = "stairs", Pos = new Vec2(-4.0f, 15.6f) }, 9999.0, CrowdTables.Walk);
                        step = 1;
                        t = 0;
                        money = s.Money;
                        break;
                    case 1:
                        m.Crowd.Targets = new List<(int, Vec2)> { (1, new Vec2(-9.5f, 16.0f)) };
                        foreach (var d in m.Crowd.Z.Values())
                            d.Vx = -3.0;
                        if (m.Crowd.Alive() == 0 || t > 6.0)
                        {
                            L["shaft_kill"] = m.Crowd.Alive() == 0;
                            L["kill_paid"] = s.Money > money;
                            m.Respawn(m.PlayerOf(900)!, new Vec3(-7.0f, 1.0f, 15.9f));
                            step = 2;
                            t = 0;
                        }
                        break;
                    case 2:
                        if (t > 1.0)
                        {
                            var ks = m.S.Pl[900];
                            var bot2 = m.PlayerOf(900)!;
                            L["friend_down"] = ks.St == DlSt.Down;
                            L["in_lobby"] = new Vec2(bot2.Position.X - Floor.Lobby.X, bot2.Position.Z - Floor.Lobby.Z).Length() < 2.0f;
                            L["blamed"] = s.Blame == 1;
                            bool B(string k) => L.Get(k, false) is bool b && b;
                            bool ok = B("paid") && B("on") && B("shaft_kill") && B("kill_paid") && B("friend_down") && B("in_lobby") && B("blamed");
                            L["result"] = ok ? "ok" : "FAIL";
                        }
                        break;
                }
            });
        }

        // ------------------------------------------------------------------ deadline_egg

        /// <summary>game.gd:8120-8187 deadline_egg: 3 Manager keycards -> the safe -> the 45 s upload -> THE PROMOTION (every
        /// perk, the golden P9, the award); the 3 radios -> the coworkers dance.</summary>
        [UnityTest]
        public IEnumerator Egg()
        {
            double t = 0, zt = 0;
            int step = 0, zid = 0;
            Vec2? z0 = null;
            yield return Run("deadline_egg", 80, LabPort.At(5), m =>
            {
                m.S.Stage = "lab";
                m.S.Power = true;
            }, (m, dt) =>
            {
                t += dt;
                var host = m.PlayerOf(1);
                if (host == null)
                    return;
                var s = m.R.PState(1);
                var S = m.S;
                var L = m.LabM;
                switch (step)
                {
                    case 0:
                        if (t < dt * 1.5)
                        {
                            for (int k = 0; k < 3; k++)
                            {
                                int id = m.Crowd.Spawn((int)ZKind.Manager, new DlEntry { Kind = "stairs", Pos = new Vec2(-6.0f + k * 3.0f, -1.0f) }, 10.0, 1.0);
                                m.R.Hit(1, id, 999.0, Vec2.Zero, "gun");
                            }
                            L["cards_dropped"] = (long)S.Egg.Dropped;
                        }
                        else if (t > 0.5)
                        {
                            foreach (var dr in S.Drops)
                            {
                                m.Respawn(host, new Vec3(dr.Pos.X, 1.0f, dr.Pos.Y));
                                break;
                            }
                            if (S.Drops.Count == 0 || t > 6.0)
                            {
                                L["cards"] = (long)S.Egg.Cards;
                                step = 1;
                                t = 0;
                            }
                        }
                        break;
                    case 1:
                        m.Respawn(host, new Vec3(DeadlineTables.Safe.X, 1.0f, DeadlineTables.Safe.Y + 0.6f));
                        m.LabPress(host, "safe");
                        L["safe_open"] = S.Egg.Safe;
                        step = 2;
                        t = 0;
                        break;
                    case 2:
                    {
                        var up = new Vec3(DeadlineTables.Upload.X, 1.0f, DeadlineTables.Upload.Y);
                        if ((host.Position - up).Length() > 1.0f)
                            m.Respawn(host, up);
                        if (S.Egg.Done || t > DeadlineTables.UploadT + 5.0)
                        {
                            L["upload_s"] = Snap(t, 0.5);
                            L["promoted"] = S.Egg.Done;
                            L["all_perks"] = s.Perks.Count == DeadlineTables.PerkInfos.Count;
                            var cw = DeadlineRules.CurWeapon(s);
                            L["golden_stapler"] = cw.Up && cw.W == "P9 PISTOL";
                            bool got = false;
                            foreach (var a in m.Scoring.Awarded)
                                if (a.Peer == 1 && a.Title == "THE PROMOTION")
                                    got = true;
                            L["award"] = got;
                            step = 3;
                            t = 0;
                        }
                        break;
                    }
                    case 3:
                    {
                        if (t < dt * 1.5)
                        {
                            zid = m.Crowd.Spawn((int)ZKind.Intern, new DlEntry { Kind = "stairs", Pos = new Vec2(0.0f, -1.0f) }, 9999.0, CrowdTables.Walk);
                            m.Crowd.Targets = new List<(int, Vec2)> { (1, new Vec2(10.0f, -1.0f)) };
                        }
                        int k = (int)(t / 0.3);
                        if (k < DeadlineTables.Radios.Length)
                        {
                            m.Respawn(host, new Vec3(DeadlineTables.Radios[k].X, 1.0f, DeadlineTables.Radios[k].Y));
                            host.SlapAnim = 0.25;
                        }
                        else if (z0 == null && m.Crowd.DanceT > 0.0)
                        {
                            if (m.Crowd.Z.TryGetValue(zid, out var d))
                            {
                                z0 = new Vec2((float)d.X, (float)d.Z);
                                zt = t;
                            }
                        }
                        else if (z0 != null && t > zt + 2.0)
                        {
                            bool dance = m.Crowd.Z.TryGetValue(zid, out var d2) && new Vec2((float)d2.X - z0.Value.X, (float)d2.Z - z0.Value.Y).Length() < 0.3f;
                            L["dance"] = dance;
                            bool B(string kk) => L.Get(kk, false) is bool b && b;
                            bool ok = (L.Has("cards") ? (long)L["cards"]! : 0) == 3 && B("safe_open") && B("promoted")
                                && Math.Abs((L.Has("upload_s") ? (double)L["upload_s"]! : 0.0) - DeadlineTables.UploadT) < 1.5 && B("all_perks") && B("golden_stapler")
                                && B("award") && B("dance");
                            L["result"] = ok ? "ok" : "FAIL";
                        }
                        else if (t > 8.0)
                            L["result"] = "FAIL radios";
                        break;
                    }
                }
            });
        }

        // ------------------------------------------------------------------ deadline_path

        /// <summary>game.gd:7882-7893 ROOM_SPOTS: a dummy target per room.</summary>
        static readonly Dictionary<int, Vec2> RoomSpots = new Dictionary<int, Vec2>
        {
            [0] = new Vec2(0, -0.5f), [1] = new Vec2(-18, 10), [2] = new Vec2(0, 13), [3] = new Vec2(17, 11), [4] = new Vec2(4, -12),
            [5] = new Vec2(16, -12.5f), [6] = new Vec2(-6, -9.3f), [7] = new Vec2(-15, -9.3f),
            [9] = new Vec2(-30, -10), [10] = new Vec2(-30, 8), [11] = new Vec2(-28, -19), [12] = new Vec2(0, -20), [13] = new Vec2(18, -20), [14] = new Vec2(32, -20), [15] = new Vec2(32, 14),
        };

        /// <summary>game.gd:7895-7985 deadline_path: for each set of open doors and each open room, coworkers from every
        /// open entry reach a dummy in that room within 30 s (the last set: every door, sprinters, the new rooms only);
        /// closed doors keep them out; none stuck 6 s; boarded windows torn down before anyone climbs through. (The map
        /// check half, _lab_map_check, is the dotnet DeadlineDataLabTests.MapCheck.)</summary>
        [UnityTest]
        public IEnumerator Path()
        {
            var sets = new List<int[]> { new int[0], new[] { 0 }, new[] { 0, 2 }, new[] { 1, 3 }, new[] { 4 }, new[] { 5, 6 } };
            var all = new int[Floor.Doors.Length];
            for (int i = 0; i < all.Length; i++)
                all[i] = i;
            sets.Add(all);
            int si = -1, ri = 0, n = 0, tests = 0;
            var rooms = new List<int>();
            double t = 0, maxStuck = 0, spd = CrowdTables.Jog;
            bool closedOk = true, boardOk = true, closedTest = false;
            string phase = "";
            var fails = new List<string>();
            var times = new List<double>();
            var reached = new HashSet<int>();
            yield return Run("deadline_path", 1200, LabPort.At(6), m => m.S.Stage = "lab", (m, dt) =>
            {
                t += dt;
                var S = m.S;
                var L = m.LabM;
                if (rooms.Count == 0 || ri >= rooms.Count)
                {
                    si++;
                    if (si >= sets.Count)
                    {
                        L["tests"] = (long)tests;
                        L["misses"] = new List<object?>(fails);
                        L["max_stuck_s"] = Snap(maxStuck, 0.1);
                        L["closed_doors_stop_them"] = closedOk;
                        L["boards_first"] = boardOk;
                        times.Sort();
                        L["slowest_s"] = times.Count > 0 ? times[times.Count - 1] : 0.0;
                        bool ok = fails.Count == 0 && closedOk && boardOk && maxStuck < 6.0;
                        L["result"] = ok ? "ok" : "FAIL";
                        return;
                    }
                    for (int d = 0; d < Floor.Doors.Length; d++)
                    {
                        S.DoorPaid[d] = 0;
                        m.Grid.SetDoor(d, false);
                    }
                    for (int r = 0; r < S.RoomOpen.Count; r++)
                        S.RoomOpen[r] = false;
                    S.RoomOpen[(int)Room.Farm] = true;
                    foreach (int d in sets[si])
                        m.R.OpenDoor(d, 0);
                    rooms = new List<int>();
                    bool allOpen = sets[si].Length == Floor.Doors.Length;
                    for (int r = 0; r < Floor.Rooms.Length; r++)
                        if (S.RoomOpen[r] && r != (int)Room.Cab && (r >= (int)Room.Accounting || !allOpen))
                            rooms.Add(r);
                    spd = allOpen ? CrowdTables.Sprint : CrowdTables.Jog;
                    ri = 0;
                    t = 0;
                    phase = "new";
                    if (sets[si].Length == 0)
                        closedTest = true;
                    return;
                }
                int room = rooms[ri];
                var goal = RoomSpots[room];
                var host = m.PlayerOf(1);
                if (host != null && host.Position.Z < 20.0f)
                    m.Respawn(host, Floor.Security + new Vec3(0, 1, 0));
                if (phase == "new")
                {
                    m.Crowd.ClearAll();
                    for (int w = 0; w < S.Boards.Count; w++)
                        S.Boards[w] = 1;
                    foreach (var e in S.Entries)
                        if (S.RoomOpen[e.Room])
                            m.Crowd.Spawn((int)ZKind.Intern, e, 9999.0, spd);
                    n = m.Crowd.Alive();
                    t = 0;
                    phase = "run";
                    reached.Clear();
                    return;
                }
                m.Crowd.Targets = new List<(int, Vec2)> { (1, goal) };
                foreach (var d in m.Crowd.Z.Values())
                {
                    maxStuck = Math.Max(maxStuck, d.Stuck);
                    if (d.Stuck > 6.0 && d.Stuck - dt <= 6.0)
                        Debug.Log(GdFormat.F("PCLAB deadline_path STUCK %d at %.1f,%.1f st=%d entry=%s goal=%s", (long)d.Id, d.X, d.Z, (long)d.St, d.E.Pos.ToString(), goal.ToString()));
                    if (d.St == CrowdSim.SClimb && d.E.Kind == "window" && S.Boards[d.E.Win] > 0)
                        boardOk = false;
                    if (new Vec2((float)d.X - goal.X, (float)d.Z - goal.Y).Length() < 1.8f)
                        reached.Add(d.Id);
                    int cr = Floor.RoomAt(d.X, d.Z);
                    if (cr >= 0 && cr != (int)Room.Cab && !S.RoomOpen[cr])
                        closedOk = false;
                }
                if (reached.Count >= n || t > 30.0)
                {
                    tests++;
                    times.Add(Snap(t, 0.1));
                    if (reached.Count < n)
                        fails.Add(GdFormat.F("doors[%s]_room%d_%d/%d", string.Join(", ", sets[si]), (long)room, (long)reached.Count, (long)n));
                    if (closedTest)
                    {
                        closedTest = false;
                        m.Crowd.ClearAll();
                        foreach (var e in S.Entries)
                            if (S.RoomOpen[e.Room])
                                m.Crowd.Spawn((int)ZKind.Intern, e, 9999.0, CrowdTables.Jog);
                        phase = "closed";
                        t = 0;
                        return;
                    }
                    ri++;
                    phase = "new";
                }
                if (phase == "closed")
                    m.Crowd.Targets = new List<(int, Vec2)> { (1, RoomSpots[6]) };
            });
        }

        // ------------------------------------------------------------------ deadline_cod

        static string Mix(int[] c) => "[" + c[0] + ", " + c[1] + ", " + c[2] + "]";

        /// <summary>game.gd:8853-9235 deadline_cod: the CoD pass, all on the server: the clock and the FIRE DRILL schedule,
        /// the speed mix, round sizes / spawn delay / cap, 2 slots (3 with PACKHORSE, the third lost on a down; last stand
        /// holds the P9, a loaner when you have none), headshots by the camera ray, kill pay 50 / 100 / 130 (+10 a hit),
        /// the box never offers a held gun, BUDGET SURPLUS ($10, a box at every spot), at most 4 power-ups a round,
        /// filler bots, bots ride with the people; then reload timing (QUICKDRAW halves it), the empty trigger reloads,
        /// the copier's tray (15 s), a swipe through a boarded window, toner frags, crawlers from blasts (head low and
        /// in front), a manager's drag to a reachable window, and the sound pass (every event sent, and at least 2 audio
        /// variants each: the sound banks through S-AUD's AssetSync).</summary>
        [UnityTest]
        public IEnumerator Cod()
        {
            double t = 0;
            int step = 0, winZ = -1, crawlId = 0;
            bool mid = false, sawCrawl = false;
            double readyT = -1;
            var fails = new List<string>();
            yield return Run("deadline_cod", 90, LabPort.At(7), m => m.S.Stage = "lab", (m, dt) =>
            {
                t += dt;
                var host = m.PlayerOf(1);
                if (host == null)
                    return;
                var s = m.R.PState(1);
                var S = m.S;
                var R = m.R;
                var L = m.LabM;
                void Chk(bool ok, string what)
                {
                    if (!ok)
                        fails.Add(what);
                }
                switch (step)
                {
                    case 0:
                    {
                        if (t < 0.3)
                            return;
                        Chk(DeadlineRules.ClockText(1) == "9:00 AM" && DeadlineRules.ClockText(16) == "MIDNIGHT" && DeadlineRules.ClockText(17) == "1:00 AM" && DeadlineRules.ClockText(25) == "DAY 2  9:00 AM",
                            "clock " + DeadlineRules.ClockText(16) + " " + DeadlineRules.ClockText(17) + " " + DeadlineRules.ClockText(25));
                        Chk(DeadlineRules.IsDrill(5) && DeadlineRules.IsDrill(9) && DeadlineRules.IsDrill(13) && DeadlineRules.IsDrill(17) && DeadlineRules.IsDrill(21) && !DeadlineRules.IsDrill(6) && !DeadlineRules.IsDrill(4), "drill schedule");
                        var mix = new GdDict<string, object?>();
                        var mx = new Dictionary<int, int[]>();
                        foreach (int r in new[] { 1, 2, 3, 8, 14 })
                        {
                            var c = new int[3];
                            for (int k = 0; k < 100; k++)
                            {
                                double v = DeadlineRules.SpeedRoll(r, k / 100.0);
                                c[v < CrowdTables.Jog * 0.9 ? 0 : (v < CrowdTables.Sprint * 0.9 ? 1 : 2)]++;
                            }
                            mx[r] = c;
                            mix[r.ToString()] = new List<object?> { (long)c[0], (long)c[1], (long)c[2] };
                        }
                        L["speeds"] = mix;
                        Chk(Mix(mx[1]) == "[100, 0, 0]" && Mix(mx[2]) == "[100, 0, 0]" && mx[3][1] > 0 && mx[3][2] == 0 && mx[8][2] > 0 && Mix(mx[14]) == "[0, 0, 100]", "speed mix");
                        var sizes = new[] { DeadlineRules.CountFor(1, 4), DeadlineRules.CountFor(2, 4), DeadlineRules.CountFor(3, 4), DeadlineRules.CountFor(4, 4), DeadlineRules.CountFor(5, 4), DeadlineRules.CountFor(10, 4),
                            DeadlineRules.CountFor(1, 1), DeadlineRules.CountFor(2, 1), DeadlineRules.CountFor(3, 1), DeadlineRules.CountFor(4, 1), DeadlineRules.CountFor(5, 1) };
                        var sl = new List<object?>();
                        foreach (int x in sizes)
                            sl.Add((long)x);
                        L["round_sizes"] = sl;
                        Chk(string.Join(",", sizes) == "10,12,21,29,37,78,6,8,13,18,24", "round sizes " + string.Join(",", sizes));
                        Chk(Math.Abs(DeadlineRules.SpawnDelay(1) - 2.0) < 1e-9 && Math.Abs(DeadlineRules.SpawnDelay(11) - 2.0 * Math.Pow(0.95, 10)) < 0.001 && DeadlineRules.SpawnDelay(200) == DeadlineTables.SpawnMin, "spawn delay");
                        Chk(DeadlineTables.BreakT >= 10.0 && DeadlineRules.CapFor(4) == 24 && DeadlineRules.CapFor(1) == 16, "break / cap");
                        // guns: a P9 to start, 2 slots, a new gun with full hands replaces the one held
                        Chk(s.Slots.Count == 1 && s.Slots[0].W == "P9 PISTOL" && s.Slots[0].Ammo == 12 && s.Slots[0].Res == 84, "start P9");
                        R.GiveWeapon(s, "KR-45 SMG");
                        Chk(s.Slots.Count == 2 && s.Cur == 1, "second slot");
                        R.GiveWeapon(s, "12G PUMP");
                        Chk(s.Slots.Count == 2 && s.Slots[0].W == "P9 PISTOL" && s.Slots[1].W == "12G PUMP", "replace held");
                        s.Perks = new List<string> { "PACKHORSE PORTER" };
                        R.GiveWeapon(s, "FLAMETHROWER");
                        Chk(s.Slots.Count == 3, "third slot");
                        var copy = DeadlineRules.Weapon("KR-45 SMG", true);
                        Chk(DeadlineRules.MagOf(copy) == 60 && DeadlineRules.ResOf(copy) == 360, GdFormat.F("copy ammo %d/%d", DeadlineRules.MagOf(copy), DeadlineRules.ResOf(copy)));
                        // a down: perks go, the third gun goes, the P9 with a fresh mag; revived: your gun back
                        s.Cur = 1;
                        s.Slots[0].Ammo = 0;
                        s.Slots[0].Res = 0;
                        s.HitT = 99.0;
                        R.GoDown(1);
                        Chk(s.St == DlSt.Down && s.Perks.Count == 0 && s.Slots.Count == 2, "down: perks/slots " + s.Perks.Count + " " + s.Slots.Count);
                        var held = DeadlineRules.Held(s);
                        Chk(held.W == "P9 PISTOL" && s.Loaner != null && held.Ammo == 12 && held.Res == DeadlineTables.DownRes, "last stand P9 " + held.W + " " + held.Ammo + "/" + held.Res);
                        R.DropEffect(0, 1);
                        Chk(DeadlineRules.Held(s).Res == DeadlineTables.DownRes, "last stand refilled");
                        R.Revive(1, 0);
                        Chk(s.St == DlSt.Up && DeadlineRules.CurWeapon(s).W == "12G PUMP", "revived holding " + DeadlineRules.CurWeapon(s).W);
                        s.Slots = new List<DlWeapon> { DeadlineRules.Weapon("KR-45 SMG"), DeadlineRules.Weapon("12G PUMP") };
                        s.Cur = 0;
                        R.GoDown(1);
                        Chk(s.Loaner != null && DeadlineRules.Held(s).W == "P9 PISTOL", "loaner");
                        R.Revive(1, 0);
                        Chk(s.Loaner == null && DeadlineRules.CurWeapon(s).W == "KR-45 SMG", "loaner gone");
                        // headshots: the camera ray through the head; the body isn't one
                        int zid = m.Crowd.Spawn((int)ZKind.Intern, new DlEntry { Kind = "stairs", Pos = new Vec2(3.0f, -0.5f) }, 9999.0, 0.0);
                        var d = m.Crowd.Z[zid];
                        var head = DeadlineHits.HeadPos(d);
                        var hb = m.LabBody(1)!;
                        hb.Cam = head + new Vec3(-6, 2.5f, 0);
                        hb.Aim = Vec3.Normalize(head - hb.Cam.Value);
                        Chk(R.Headshot(hb, d), "headshot");
                        hb.Aim = Vec3.Normalize(new Vec3((float)d.X, 0.6f, (float)d.Z) - hb.Cam.Value);
                        Chk(!R.Headshot(hb, d), "body counted as head");
                        m.Crowd.Kill(zid, Vec2.Zero, 0, "", true);
                        // kill pay: gun 50, head 100, melee 130 (+10 a hit that doesn't kill)
                        var pays = new GdDict<string, object?>();
                        foreach (var how in new[] { "gun", "head", "melee" })
                        {
                            int id2 = m.Crowd.Spawn((int)ZKind.Intern, new DlEntry { Kind = "stairs", Pos = new Vec2(5.0f, -0.5f) }, 10.0, 0.0);
                            long m0 = s.Money;
                            R.Hit(1, id2, 999.0, Vec2.Zero, how);
                            pays[how] = s.Money - m0;
                        }
                        int id3 = m.Crowd.Spawn((int)ZKind.Intern, new DlEntry { Kind = "stairs", Pos = new Vec2(5.0f, -0.5f) }, 1000.0, 0.0);
                        long m1 = s.Money;
                        R.Hit(1, id3, 1.0, Vec2.Zero, "gun");
                        pays["hit"] = s.Money - m1;
                        m.Crowd.Kill(id3, Vec2.Zero, 0, "", true);
                        L["pay"] = pays;
                        Chk((long)pays["gun"]! == 50 && (long)pays["head"]! == 100 && (long)pays["melee"]! == 130 && (long)pays["hit"]! == 10, "kill pay " + GdJson.Stringify(pays));
                        // the box never offers what you hold
                        var heldGuns = new List<string> { "P9 PISTOL", "KR-45 SMG", "12G PUMP" };
                        int dup = 0;
                        for (int k = 0; k < 400; k++)
                            if (heldGuns.Contains(R.Roll(heldGuns)))
                                dup++;
                        Chk(dup == 0, "box offered a held gun " + dup + " times");
                        // BUDGET SURPLUS
                        Chk(R.BoxPrice() == DeadlineTables.BoxPrice, "box price");
                        R.DropEffect(5, 0);
                        Chk(R.BoxPrice() == DeadlineTables.SurplusPrice, "surplus price " + R.BoxPrice());
                        Chk(R.BoxSpots().Count == Floor.BoxSpots.Length, "surplus boxes at " + string.Join(",", R.BoxSpots()));
                        int other = (S.Box.Spot + 1) % Floor.BoxSpots.Length;
                        s.Money = 100;
                        R.UseBox(1, other);
                        Chk(R.BoxAt(other)?.State == "spin" && s.Money == 90 && S.Box.State == "idle", "sale box roll " + R.BoxAt(other)?.State + " $" + s.Money);
                        S.SurplusT = 0.0;
                        R.GambleTick(0.1);
                        Chk(R.BoxSpots().Count == 2 && R.BoxAt(other)?.State == "spin", "after the sale: rolling box stays, idle ones go " + string.Join(",", R.BoxSpots()));
                        for (int k = 0; k < 200; k++)
                            R.GambleTick(0.1);
                        Chk(R.BoxSpots().Count == 1 && R.BoxSpots()[0] == S.Box.Spot, "after the roll: only the real box " + string.Join(",", R.BoxSpots()));
                        L["sale_boxes"] = (long)Floor.BoxSpots.Length;
                        // at most 4 power-ups a round
                        S.Drops.Clear();
                        S.DropsRound = 0;
                        for (int k = 0; k < 3000; k++)
                        {
                            S.DropT = -99.0;
                            R.MaybeDrop(new DlZed { X = 0.0, Z = -0.5 });
                        }
                        L["drops_capped"] = (long)S.Drops.Count;
                        Chk(S.Drops.Count == DeadlineTables.DropsPerRound, "drops in a round: " + S.Drops.Count);
                        S.Drops.Clear();
                        // filler bots: 2 here -> 2 fillers; a third player -> one filler leaves
                        m.LabBot(900, "Kevin", Floor.Start + new Vec3(2, 0.5f, 1), false);
                        m.Seams.FillSquad(true);
                        Chk(m.Game.PlayersByPeer.Count == DeadlineTables.Squad && S.Fillers.Count == 2, "fill to 4: " + m.Game.PlayersByPeer.Count + " players, " + S.Fillers.Count + " fillers");
                        m.LabBot(901, "Jess", Floor.Start + new Vec3(-2, 0.5f, 1), false);
                        m.Seams.FillSquad(true);
                        Chk(m.Game.PlayersByPeer.Count == DeadlineTables.Squad && S.Fillers.Count == 1, "a joiner replaces a filler: " + m.Game.PlayersByPeer.Count + " players, " + S.Fillers.Count + " fillers");
                        // the elevator: bots go when the people do
                        m.Respawn(host, Floor.Start + Vec3.UnitY);
                        m.LabBody(1);
                        Chk(!R.BotRides(900), "bot rode without the person");
                        m.Respawn(host, new Vec3(0, 1.0f, 19.0f));
                        m.LabBody(1);
                        Chk(R.BotRides(900), "bot didn't ride with the person");
                        m.Respawn(host, Floor.Start + Vec3.UnitY);
                        s.Perks = new List<string>();
                        s.Slots = new List<DlWeapon> { DeadlineRules.Weapon("P9 PISTOL") };
                        s.Cur = 0;
                        s.Slots[0].Ammo = 0;
                        step = 1;
                        t = 0;
                        break;
                    }
                    case 1:
                        In(m, 1, Vec2.Zero, t < 0.1 ? Buttons.Reload : Buttons.None);
                        if (t > 0.6 && !mid)
                        {
                            mid = true;
                            Chk(s.Slots[0].Ammo == 0 && s.Rl > 0.0, "reload too fast");
                        }
                        if (t > 1.45)
                        {
                            Chk(s.Slots[0].Ammo == 12 && s.Slots[0].Res == 72, GdFormat.F("reload %d/%d", s.Slots[0].Ammo, s.Slots[0].Res));
                            s.Perks = new List<string> { "QUICKDRAW RYE" };
                            s.Slots[0].Ammo = 0;
                            step = 2;
                            t = 0;
                        }
                        break;
                    case 2:
                        In(m, 1, Vec2.Zero, t < 0.1 ? Buttons.Reload : Buttons.None);
                        if (t > 0.85)
                        {
                            Chk(s.Slots[0].Ammo == 12, "quickdraw reload " + s.Slots[0].Ammo);
                            s.Perks = new List<string>();
                            s.Slots[0].Ammo = 0;
                            s.Slots[0].Res = 5;
                            step = 3;
                            t = 0;
                        }
                        break;
                    case 3:
                    {
                        var f = InputFrame.Of(Vec2.Zero, t < 0.1 ? Buttons.Slap : Buttons.None);
                        f.Aim = new Vec3(0, 0, 1);
                        m.Game.Inputs[1] = f;
                        if (t > 1.6)
                        {
                            Chk(s.Slots[0].Ammo == 5 && s.Slots[0].Res == 0, GdFormat.F("auto reload %d/%d", s.Slots[0].Ammo, s.Slots[0].Res));
                            S.Power = true;
                            s.Money = DeadlineTables.CopierPrice;
                            s.Slots = new List<DlWeapon> { DeadlineRules.Weapon("P9 PISTOL"), DeadlineRules.Weapon("KR-45 SMG") };
                            s.Cur = 1;
                            R.UseCopier(1);
                            S.Copier.WillJam = false;
                            Chk(S.Copier.State == "copy" && s.Slots.Count == 1, "copier took the gun " + S.Copier.State);
                            step = 4;
                            t = 0;
                        }
                        break;
                    }
                    case 4:
                        if (S.Copier.State == "ready" && readyT < 0)
                            readyT = t;
                        if (readyT >= 0 && S.Copier.State == "idle")
                        {
                            L["tray_s"] = Snap(t - readyT, 0.1);
                            Chk(Math.Abs((double)L["tray_s"]! - DeadlineRules.TrayT) < 0.3 && !DeadlineRules.Owns(s, "KR-45 SMG"), "tray " + L["tray_s"]);
                            step = 5;
                            t = 0;
                        }
                        else if (t > 30.0)
                        {
                            fails.Add("copier stuck " + S.Copier.State);
                            step = 5;
                            t = 0;
                        }
                        break;
                    case 5:
                        if (winZ < 0)
                        {
                            S.Boards[0] = Floor.BoardsPerWindow;
                            var g = Floor.WindowGeo(0);
                            winZ = m.Crowd.Spawn((int)ZKind.Intern, S.Entries[0], 100.0, CrowdTables.Walk);
                            var zd = m.Crowd.Z[winZ];
                            var outp = g[0] + g[1] * 0.75f;
                            zd.X = outp.X;
                            zd.Z = outp.Y;
                            zd.St = CrowdSim.STear;
                            var inp = g[0] - g[1] * 1.3f;
                            m.Respawn(host, new Vec3(inp.X, 1.0f, inp.Y));
                            s.Hp = s.Max;
                            s.HitT = 99.0;
                            S.Swipes = 0;
                        }
                        In(m, 1, Vec2.Zero, Buttons.None);
                        if (S.Swipes > 0 || t > 4.0)
                        {
                            L["window_swipes"] = (long)S.Swipes;
                            Chk(S.Swipes > 0 && s.Hp < s.Max, GdFormat.F("no swipe through the window (hp %d/%d)", s.Hp, s.Max));
                            m.Crowd.Kill(winZ, Vec2.Zero, 0, "", true);
                            step = 6;
                        }
                        break;
                    case 6:
                    {
                        m.Respawn(host, Floor.Start + Vec3.UnitY);
                        host.Knocked = 0.0;
                        s.Hp = s.Max;
                        var ns = R.PState(950);
                        Chk(ns.Nades == DeadlineTables.NadeStart, "start toner " + ns.Nades);
                        S.Pl.Remove(950);
                        s.Nades = 3;
                        int nSlots = s.Slots.Count;
                        var hb = m.LabBody(1)!;
                        R.NadePress(hb, s);
                        Chk(s.Nades == 2 && R.Nades.Count > 0 && s.Slots.Count == nSlots, "toner throw " + s.Nades);
                        R.NadePress(hb, s);
                        Chk(s.Nades == 2, "toner cooldown");
                        s.NadeCd = 0.0;
                        s.Nades = 0;
                        int th = s.Thrown;
                        R.NadePress(hb, s);
                        Chk(s.Thrown == th && s.Nades == 0, "threw with none");
                        R.Nades.Clear();
                        s.Nades = 3;
                        s.Nades = Math.Min(DeadlineTables.NadeMax, s.Nades + 2);
                        Chk(s.Nades == 4, "round top-up");
                        int wi = -1;
                        for (int i = 0; i < Floor.WallBuys.Length; i++)
                            if (Floor.WallBuys[i].Name == "FRAG GRENADES")
                                wi = i;
                        s.Nades = 1;
                        s.Money = 1000;
                        R.BuyWall(1, wi);
                        int fragPrice = DeadlineTables.Weapons["FRAG GRENADES"].Price ?? 0;
                        Chk(s.Nades == DeadlineTables.NadeMax && s.Money == 1000 - fragPrice && !DeadlineRules.Owns(s, "FRAG GRENADES"), "toner wall " + s.Nades + " $" + s.Money);
                        R.BuyWall(1, wi);
                        Chk(s.Money == 1000 - fragPrice, "toner wall charged when full");
                        s.Nades = 0;
                        R.DropEffect(0, 1);
                        Chk(s.Nades == DeadlineTables.NadeMax, "supply order toner " + s.Nades);
                        s.HitT = 99.0;
                        R.GoDown(1);
                        s.NadeCd = 0.0;
                        R.NadePress(m.LabBody(1)!, s);
                        Chk(s.Nades == DeadlineTables.NadeMax, "threw while down");
                        R.Revive(1, 0);
                        // CRAWLERS: blasts that leave an INTERN at <= 60% sometimes take his legs; never a gun, never a TEMP
                        m.Game.Rng.Seed(5);
                        int made = 0, gunCrawl = 0;
                        bool haveCrawl = false;
                        for (int k = 0; k < 20; k++)
                        {
                            int a = m.Crowd.Spawn((int)ZKind.Intern, new DlEntry { Kind = "stairs", Pos = new Vec2(6.0f, -0.5f) }, 10000.0, CrowdTables.Jog);
                            m.Crowd.Damage(a, 5000.0, Vec2.Zero, 1, "boom", 1.0);
                            if (m.Crowd.Z.TryGetValue(a, out var za) && !(za.Legs ?? true))
                            {
                                made++;
                                if (k == 0 || !haveCrawl)
                                {
                                    crawlId = a;
                                    haveCrawl = true;
                                    continue;
                                }
                            }
                            int g2 = m.Crowd.Spawn((int)ZKind.Intern, new DlEntry { Kind = "stairs", Pos = new Vec2(6.0f, -0.5f) }, 10000.0, CrowdTables.Jog);
                            m.Crowd.Damage(g2, 5000.0, Vec2.Zero, 1, "gun", 1.0);
                            if (m.Crowd.Z.TryGetValue(g2, out var zg) && !(zg.Legs ?? true))
                                gunCrawl++;
                            int tp = m.Crowd.Spawn((int)ZKind.Temp, new DlEntry { Kind = "stairs", Pos = new Vec2(6.0f, -0.5f) }, 10000.0, CrowdTables.Jog);
                            m.Crowd.Damage(tp, 5000.0, Vec2.Zero, 1, "boom", 1.0);
                            if (m.Crowd.Z.TryGetValue(tp, out var zt) && !(zt.Legs ?? true))
                                gunCrawl++;
                            foreach (int id in new[] { a, g2, tp })
                                if (m.Crowd.Z.Has(id))
                                    m.Crowd.Kill(id, Vec2.Zero, 0, "", true);
                        }
                        L["crawlers"] = (long)made;
                        Chk(made >= 4 && made <= 16 && gunCrawl == 0, GdFormat.F("crawlers %d/20 (wrong kind %d)", made, gunCrawl));
                        step = 7;
                        t = 0;
                        break;
                    }
                    case 7:
                    {
                        In(m, 1, Vec2.Zero, Buttons.None);
                        if (m.Crowd.Z.TryGetValue(crawlId, out var cz) && cz.St == CrowdSim.SCrawl)
                            sawCrawl = true;
                        if (t > 3.0 || !m.Crowd.Z.Has(crawlId))
                        {
                            bool have = m.Crowd.Z.TryGetValue(crawlId, out var cd);
                            Chk(have && sawCrawl && m.Crowd.OnFeet(cd!) == CrowdSim.SCrawl && cd!.Spd <= CrowdTables.CrawlSpd, "crawler state " + (have ? cd!.St + " " + cd.Spd : "gone") + " " + sawCrawl);
                            if (have)
                            {
                                double yaw = cd!.Yaw ?? 0.0;
                                var head = new Vec3((float)(cd.X - Math.Sin(yaw) * 0.75), 0.45f, (float)(cd.Z - Math.Cos(yaw) * 0.75));
                                var hb = m.LabBody(1)!;
                                hb.Cam = head + new Vec3(-5, 1.5f, 0.3f);
                                hb.Aim = Vec3.Normalize(head - hb.Cam.Value);
                                bool low = R.Headshot(hb, cd);
                                hb.Aim = Vec3.Normalize(new Vec3((float)cd.X, 1.4f, (float)cd.Z) - hb.Cam.Value);
                                bool high = R.Headshot(hb, cd);
                                Chk(low && !high, "crawler head low " + low + " high " + high);
                                m.Crowd.Kill(crawlId, Vec2.Zero, 0, "", true);
                            }
                            step = 8;
                        }
                        break;
                    }
                    case 8:
                    {
                        R.OpenDoor(1, 0);
                        var hs = R.PState(1);
                        var st0 = hs.St;
                        hs.St = DlSt.Up;
                        hs.GrabbedBy = 0;
                        int mid2 = m.Crowd.Spawn((int)ZKind.Manager, new DlEntry { Kind = "stairs", Pos = new Vec2(6.0f, -13.0f) }, 9999.0, 0.0);
                        var md = m.Crowd.Z[mid2];
                        m.LabBody(1);
                        bool grabbed = R.CrowdGrabStart(md, 1);
                        var to = md.DragTo ?? Vec2.Zero;
                        int wr = Floor.RoomAt(to.X, to.Y);
                        var field = md.DragField;
                        int c0 = m.Crowd.WalkCell(new Vec2((float)md.X, (float)md.Z));
                        L["drag_to"] = new List<object?> { Snap(to.X, 0.1), Snap(to.Y, 0.1) };
                        Chk(grabbed && wr >= 0 && wr != (int)Room.Copy && S.RoomOpen[wr] && field != null && field.Length > c0 && c0 >= 0 && field[c0] < (1 << 20), "manager drag target " + to + " room " + wr);
                        hs.GrabbedBy = 0;
                        hs.St = st0;
                        m.Crowd.Kill(mid2, Vec2.Zero, 0, "", true);
                        step = 9;
                        break;
                    }
                    case 9:
                    {
                        S.SndLog.Clear();
                        m.SndSent.Clear();
                        var hs = R.PState(1);
                        hs.St = DlSt.Up;
                        hs.Hp = hs.Max;
                        var hb = m.LabBody(1)!;
                        foreach (var wn in DeadlineTables.GunSfxTable.Keys())
                        {
                            hs.Cd = 0.0;
                            R.Fire(hb, hs, DeadlineRules.Weapon(wn), 4);
                        }
                        var w2 = DeadlineRules.Weapon("P9 PISTOL");
                        w2.Ammo = 0;
                        hs.Slots = new List<DlWeapon> { w2 };
                        hs.Cur = 0;
                        R.StartReload(hb, hs, w2);
                        R.ReloadTick(hb, hs, 0, 5.0);
                        int zid = m.Crowd.Spawn((int)ZKind.Intern, new DlEntry { Kind = "stairs", Pos = new Vec2(host.Position.X + 1.0f, host.Position.Z) }, 10.0, 0.0);
                        var zd = m.Crowd.Z[zid];
                        zd.Tgt = 1;
                        R.CrowdAttack(zd);
                        m.Crowd.Damage(zid, 999.0, Vec2.Zero, 1, "gun");
                        R.GoDown(1);
                        R.DownTick(m.LabBody(1)!, hs, Vec2.Zero, 0, 0, 1.0);
                        R.Revive(1, 0);
                        hs.Hp = hs.Max;
                        S.Drops.Add(new DlDrop { K = 0, Pos = new Vec2(host.Position.X, host.Position.Z), T = 60.0 });
                        t = 0;
                        step = 10;
                        break;
                    }
                    case 10:
                    {
                        if (t < 0.5)
                            return;
                        var want = new[] { "dl_pistol", "dl_smg", "dl_rifle", "dl_shotgun", "dl_launcher", "dl_reload_done", "dl_reload_start", "dl_sniper", "dl_magnum", "dl_rocket", "dl_minigun", "dl_swipe", "dl_zdeath",
                            "dl_down", "dl_heartbeat", "dl_revive", "dl_powerup" };
                        int got = 0;
                        foreach (var ev in want)
                        {
                            if (m.SndSent.Get(ev, 0) + S.SndLog.Get(ev, 0) > 0)
                                got++;
                            else
                                fails.Add("no sound " + ev);
                        }
                        foreach (var ev in new List<string>(want) { "dl_groan", "dl_shuffle", "dl_spawn" })   // (the last three: client ambience, crowd.gd)
                            if (SmuckoDome.Game.Audio.AudioSystem.Clips(ev).Length < 2)
                                fails.Add("under 2 variants: " + ev);
                        L["sounds"] = (long)got;
                        step = 11;
                        break;
                    }
                    case 11:
                        if (fails.Count > 0)
                            L["problems"] = string.Join(" | ", fails);
                        L["result"] = fails.Count == 0 ? "ok" : "FAIL";
                        break;
                }
            });
        }

        // ------------------------------------------------------------------ deadline_minimap

        /// <summary>minimap.gd:477-594 deadline_minimap (cards 52/53/61): the radar builds, the plan matches floor.gd (a wall,
        /// a door gap, the Farm's floor, a cubicle island, no floor in the light well), you sit in the middle with the
        /// camera's forward straight up at any yaw, teammates show (a downed one marked, a benched one hidden), a
        /// coworker 4 m away shows and one behind the Corner Office wall doesn't, a locked door's room is dim until the
        /// door opens, and the icons are all there. (Godot's _process refreshes at 15 Hz; the hand-ticked session calls
        /// Refresh each tick.)</summary>
        [UnityTest]
        public IEnumerator Minimap()
        {
            double t = 0;
            int near = 0, walled = 0, phase = 0;
            var fails = new List<string>();
            yield return Run("deadline_minimap", 30, LabPort.At(8), m => m.S.Stage = "lab", (m, dt) =>
            {
                t += dt;
                var mm = m.Map;
                if (mm == null)
                {
                    m.LabM["result"] = "FAIL no minimap on the host";
                    return;
                }
                if (phase == 0 && t > 0.6)
                {
                    phase = 1;
                    m.LabBot(900, "Kevin", Floor.Start + new Vec3(4.0f, 0.5f, 0.0f), false);
                    m.LabBot(901, "Jess", Floor.Start + new Vec3(-6.0f, 0.5f, 3.0f), false);
                    m.LabBot(902, "Barb", Floor.Start + new Vec3(2.0f, 0.5f, 3.0f), false);
                    foreach (int zid in m.Crowd.Z.Keys())
                        m.Crowd.Kill(zid, Vec2.Zero, 0, "", true);
                    near = m.Crowd.Spawn(0, new DlEntry { Kind = "stairs", Pos = new Vec2(Floor.Start.X + 3.0f, Floor.Start.Z - 4.0f) }, 9999.0, 0.0);
                    walled = m.Crowd.Spawn(0, new DlEntry { Kind = "stairs", Pos = new Vec2(-18.0f, -12.0f) }, 9999.0, 0.0);
                }
                if (phase == 1 && t > 1.2)
                {
                    phase = 2;
                    m.R.GoDown(901);
                    m.R.PState(902).St = DlSt.Bench;
                }
                if (phase >= 2)
                    mm.Refresh();
                if (phase == 2 && t > 2.4)
                {
                    phase = 3;
                    MinimapChecks(m, mm, near, walled, fails);
                    m.R.OpenDoor(0, 0);
                }
                if (phase == 3 && t > 3.6)
                {
                    if (!mm.RoomsOpen[(int)Room.Conference] || mm.Doors[0] != 1)
                        fails.Add("door 0 opened but the Conference Room is still dim (doors[0]=" + mm.Doors[0] + ")");
                    if (mm.RoomsOpen[(int)Room.Corner])
                        fails.Add("the Corner Office shows open behind a locked door");
                    int open = 0;
                    foreach (bool b in mm.RoomsOpen)
                        if (b)
                            open++;
                    m.LabM["line"] = GdFormat.F("mates=%d zeds=%d open=%d size=(%.1f, %.1f)", mm.Mates.Count, mm.Zeds.Count, open, mm.Size.X, mm.Size.Y);
                    if (fails.Count > 0)
                        m.LabM["problems"] = string.Join(" ; ", fails);
                    m.LabM["result"] = fails.Count == 0 ? "ok" : "FAIL";
                }
            });
        }

        /// <summary>minimap.gd:525-594 _lab_checks.</summary>
        static void MinimapChecks(DeadlineMode m, Minimap mm, int near, int walled, List<string> f)
        {
            mm.Refresh();
            int w = Floor.W * MinimapPlan.Px;
            int Px(double x, double z) => mm.Plan[(int)((z - Floor.Z0) * MinimapPlan.Px) * w + (int)((x - Floor.X0) * MinimapPlan.Px)];
            if (mm.Plan.Length != w * Floor.H * MinimapPlan.Px)
                f.Add("no plan texture");
            if (Px(-18.0, -7.0) != 3)
                f.Add("no wall at the Farm's north wall (-18, -7)");
            if (Px(-6.0, -7.0) == 3)
                f.Add("the Conference door gap (-6, -7) is drawn as a wall");
            if (Px(0.0, -0.5) != 1)
                f.Add("no floor in the Farm");
            if (Px(-10.0, -3.0) != 2)
                f.Add("no cubicle island at (-10, -3)");
            if (Px(-30.0, 0.0) != 0)
                f.Add("the light well (-30, 0) has a floor");
            var me = m.PlayerOf(1);
            if (me == null)
                f.Add("no body for the host");
            else if (Vec2.Distance(mm.Center, new Vec2(me.Position.X, me.Position.Z)) > 0.5f)
                f.Add("centre " + mm.Center + " is not the host " + me.Position);
            if (Vec2.Distance(mm.ToMap(mm.Center), mm.Size * 0.5f) > 0.5f)
                f.Add("you are not in the middle of the radar");
            if (Math.Abs(mm.Size.X - MinimapPlan.Size) > 0.5 || mm.Position.X > 40 || mm.Position.Y > 40)
                f.Add("not a 140 px radar in the top-left (pos " + mm.Position + " size " + mm.Size + ")");
            double keep = mm.Yaw;
            foreach (double yw in new[] { 0.0, 0.7, -2.2 })
            {
                mm.Yaw = yw;
                var fwd = new Vec2((float)-Math.Sin(yw), (float)-Math.Cos(yw));
                var up = mm.ToMap(mm.Center + fwd * 5.0f) - mm.Size * 0.5f;
                var right = mm.ToMap(mm.Center + new Vec2((float)Math.Cos(yw), (float)-Math.Sin(yw)) * 5.0f) - mm.Size * 0.5f;
                if (Math.Abs(up.X) > 0.5f || up.Y > -1.0f || Math.Abs(right.Y) > 0.5f || right.X < 1.0f)
                    f.Add(GdFormat.F("yaw %.1f: forward lands at %s, right at %s", yw, up.ToString(), right.ToString()));
            }
            mm.Yaw = keep;
            var seen = new Dictionary<int, bool>();
            foreach (var e in mm.Mates)
                seen[e.Pid] = e.Down;
            if (!seen.ContainsKey(900) || seen[900])
                f.Add("Kevin (up) missing or marked down");
            if (!seen.ContainsKey(901) || !seen[901])
                f.Add("Jess (down) missing or not marked down");
            if (seen.ContainsKey(902))
                f.Add("Barb (benched) shows");
            if (seen.ContainsKey(1))
                f.Add("you are listed as a teammate");
            var np = m.Crowd.Z.TryGetValue(near, out var zn) ? new Vec2((float)zn.X, (float)zn.Z) : new Vec2(float.PositiveInfinity);
            var wp = m.Crowd.Z.TryGetValue(walled, out var zw) ? new Vec2((float)zw.X, (float)zw.Z) : new Vec2(float.PositiveInfinity);
            bool gotNear = false, gotWall = false;
            foreach (var zp in mm.Zeds)
            {
                gotNear |= Vec2.Distance(zp, np) < 0.5f;
                gotWall |= Vec2.Distance(zp, wp) < 0.5f;
            }
            if (!gotNear)
                f.Add("the coworker 4 m away isn't shown");
            if (gotWall)
                f.Add("the coworker behind the Corner Office wall is shown");
            if (!mm.RoomsOpen[(int)Room.Farm] || mm.RoomsOpen[(int)Room.Conference])
                f.Add("rooms_open wrong before any door");
            var kinds = new Dictionary<string, int>();
            foreach (var e in mm.Icons)
                kinds[e.Kind] = (kinds.TryGetValue(e.Kind, out var c) ? c : 0) + 1;
            if (!kinds.ContainsKey("box") || (kinds.TryGetValue("perk", out var np2) ? np2 : 0) != Floor.Perks.Length || !kinds.ContainsKey("power") || !kinds.ContainsKey("augmentor") || !kinds.ContainsKey("elevator"))
                f.Add("icons " + string.Join(",", kinds));
        }

        // ------------------------------------------------------------------ the wet floor (no Godot lab)

        /// <summary>game.gd:2818-2830 _set_wet (DECON SHOWERS, FIRE DRILL): the room slabs turn slippery (player.gd:445-447
        /// accel 0.8, no crisp control; friction 0.15). The host walks +x for 1 s on dry carpet, the floor goes wet as he
        /// lets go (the dry run: stays dry), and he slides: dry
        /// the shooter profile stops at once, wet it glides on. The ray under the feet reports Slippery only when wet.</summary>
        [UnityTest]
        public IEnumerator WetFloor()
        {
            double t = 0;
            int phase = 0;
            Vec3 at = Vec3.Zero;
            double dry = 0, wet = 0;
            yield return Run("deadline_wet", 30, LabPort.At(9), m => m.S.Stage = "lab", (m, dt) =>
            {
                t += dt;
                var host = m.PlayerOf(1);
                if (host == null)
                    return;
                bool isWet = phase >= 3;
                if (phase == 0 || phase == 3)
                {
                    m.R.SetWet(isWet);
                    m.LabBody(1);
                    m.Respawn(host, new Vec3(-8.0f, 1.0f, -0.5f));
                    var down = m.Game.Physics.Ray(new Vec3(-8.0f, 1.0f, -0.5f), new Vec3(-8.0f, -1.0f, -0.5f), 1u, new List<int> { host.Eid });
                    m.LabM[isWet ? "wet_ray_slippery" : "dry_ray_slippery"] = down is SmuckoDome.Game.RayHit h && h.Slippery;
                    m.R.SetWet(false);   // (both runs build their speed on the dry carpet; the wet one goes wet as you let go)
                    phase++;
                    t = 0;
                    return;
                }
                if (phase == 1 || phase == 4)
                {
                    In(m, 1, new Vec2(1, 0), Buttons.None);
                    if (t > 1.0)
                    {
                        at = host.Position;
                        m.R.SetWet(phase == 4);
                        m.LabM[phase == 4 ? "wet_release_speed" : "dry_release_speed"] = Math.Round(new Vec2(host.Velocity.X, host.Velocity.Z).Length(), 2);
                        phase++;
                        t = 0;
                    }
                    return;
                }
                In(m, 1, Vec2.Zero, Buttons.None);
                if (t > 1.0)
                {
                    double slid = new Vec2(host.Position.X - at.X, host.Position.Z - at.Z).Length();
                    if (phase == 2)
                    {
                        dry = slid;
                        m.LabM["dry_slide_m"] = Math.Round(dry, 2);
                        phase = 3;
                    }
                    else
                    {
                        wet = slid;
                        m.LabM["wet_slide_m"] = Math.Round(wet, 2);
                        m.R.SetWet(false);
                        bool ok = wet > dry * 2.0 && wet > 0.5 && m.LabM["wet_ray_slippery"] is bool ws && ws && m.LabM["dry_ray_slippery"] is bool ds && !ds;
                        m.LabM["result"] = ok ? "ok" : "FAIL";
                    }
                    t = 0;
                }
            });
        }

        // ------------------------------------------------------------------ the take volumes

        /// <summary>game.gd:3088-3129 + 3228-3242 (the server half of deadline_human's box_take_side / box_take_back /
        /// copier_take_side / copier_take_left, 9908-9920): with a gun waiting for you, a press on the box or THE
        /// AUGMENTOR from beside or behind it (behind the OPEN / START button's face) takes it; with nothing waiting the
        /// same press from there is refused ("sight": the button's face test), and a stranger can't take your box gun
        /// before 8 s.</summary>
        [UnityTest]
        public IEnumerator TakeVolumes()
        {
            int step = 0;
            var f = new List<string>();
            yield return Run("deadline_takers", 30, LabPort.At(10), m =>
            {
                m.S.Stage = "lab";
                m.S.Power = true;
            }, (m, dt) =>
            {
                var host = m.PlayerOf(1);
                if (host == null)
                    return;
                var s = m.R.PState(1);
                var S = m.S;
                var L = m.LabM;
                var wb = (SmuckoDome.Game.WorldButtons.WorldButtonsNode)m.WorldBtns;
                string PressFrom(PlayerBody p, string bid, Vec3 stand)
                {
                    m.Respawn(p, stand);
                    m.LabBody(p.PeerId);
                    wb.LabResetRate(p.PeerId);
                    return m.WorldBtns.Press(p.PeerId, "m", bid);
                }
                if (step == 0)
                {
                    s.Money = 99999;
                    var bxy = m.R.BoxPos(S.Box.Spot);
                    string bid = "box." + S.Box.Spot;
                    var side = new Vec3(bxy.X + 1.3f, 1.0f, bxy.Y - 0.1f);
                    var back = new Vec3(bxy.X - 1.0f, 1.0f, bxy.Y - 0.5f);
                    L["idle_side"] = PressFrom(host, bid, side);
                    if ((string)L["idle_side"]! == "")
                        f.Add("an idle box was pressed from beside it (no gun waits: the button's face rules)");
                    m.LabPress(host, bid);
                    S.Box.State = "offer";
                    S.Box.T = 1.0;
                    S.Box.Item = "KR-45 SMG";
                    m.LabBot(900, "Thief", side + new Vec3(0, -0.5f, 0), false);
                    L["stranger_early"] = PressFrom(m.PlayerOf(900)!, bid, side);
                    if (S.Box.State != "offer")
                        f.Add("a stranger took the box gun before 8 s");
                    L["take_side"] = PressFrom(host, bid, side);
                    if ((string)L["take_side"]! != "" || S.Box.State != "idle" || !DeadlineRules.Owns(s, "KR-45 SMG"))
                        f.Add("box take from the side: '" + L["take_side"] + "' state " + S.Box.State);
                    m.LabPress(host, bid);
                    S.Box.State = "offer";
                    S.Box.T = 1.0;
                    S.Box.Item = "12G PUMP";
                    L["take_back"] = PressFrom(host, bid, back);
                    if ((string)L["take_back"]! != "" || S.Box.State != "idle")
                        f.Add("box take from behind: '" + L["take_back"] + "' state " + S.Box.State);
                    // the copier: its tray, from either end
                    foreach (var (what, at) in new[] { ("copier_side", new Vec3(Floor.Copier.X + 1.8f, 1.0f, -15.4f)), ("copier_left", new Vec3(Floor.Copier.X - 1.8f, 1.0f, -15.5f)) })
                    {
                        S.Copier.State = "ready";
                        S.Copier.Owner = 1;
                        S.Copier.W = DeadlineRules.Weapon("KR-45 SMG", true);
                        S.Copier.T = 0.0;
                        L[what] = PressFrom(host, "copier", at);
                        if ((string)L[what]! != "" || S.Copier.State != "idle")
                            f.Add(what + ": '" + L[what] + "' state " + S.Copier.State);
                    }
                    S.Copier.State = "idle";
                    L["idle_copier_side"] = PressFrom(host, "copier", new Vec3(Floor.Copier.X + 1.8f, 1.0f, -15.4f));
                    if ((string)L["idle_copier_side"]! == "")
                        f.Add("an idle copier was pressed from its end");
                    if (f.Count > 0)
                        L["problems"] = string.Join(" | ", f);
                    L["result"] = f.Count == 0 ? "ok" : "FAIL";
                    step = 1;
                }
            });
        }

        // ------------------------------------------------------------------ deadline_spectate

        /// <summary>game.gd:10048-10106 deadline_spectate: the host goes down (crawling, not watching, the P9 with its
        /// last-stand reserve), bleeds out, then watches a teammate with his own body hidden; LMB / RMB step through the
        /// living ones; the next hour brings him back to work and the camera home. (The client frame's _watch_tick is
        /// called by the test each tick with the mouse buttons it holds: the hand-ticked host has no frame loop.)</summary>
        [UnityTest]
        public IEnumerator Spectate()
        {
            double t = 0;
            int first = 0;
            var f = new List<string>();
            yield return Run("deadline_spectate", 30, LabPort.At(11), m =>
            {
                m.S.Stage = "lab";
                m.S.Power = true;
                m.LabBot(900, "Kevin", Floor.Start + new Vec3(2.0f, 0.5f, 0.0f), false);
                m.LabBot(901, "Jess", Floor.Start + new Vec3(-2.0f, 0.5f, 0.0f), false);
            }, (m, dt) =>
            {
                double t0 = t;
                t += dt;
                bool At(double x) => t0 < x && t >= x;
                var host = m.PlayerOf(1);
                if (host == null || !m.S.Pl.Has(1))
                    return;
                var s = m.S.Pl[1];
                var L = m.LabM;
                void Chk(bool ok, string what)
                {
                    L[what] = ok;
                    if (!ok)
                        f.Add(what);
                }
                m.WatchTick(t >= 3.2 && t < 3.3, t >= 3.8 && t < 3.9);
                if (At(1.0))
                    m.R.GoDown(1);
                if (At(2.0))
                {
                    Chk(s.St == DlSt.Down && m.Watch == 0, "downed_not_watching");
                    var h = DeadlineRules.Held(s);
                    Chk(h.W == "P9 PISTOL" && h.Res == DeadlineTables.DownRes, "downed_p9");
                    s.Bleed = 0.05;
                }
                if (At(3.0))
                {
                    Chk(s.St == DlSt.Bench, "bled_out");
                    Chk(m.Watch == 900 || m.Watch == 901, "watching_teammate");
                    Chk(m.Hidden.TryGetValue(1, out var hid) && hid, "body_hidden");
                    first = m.Watch;
                    L["first"] = (long)first;
                }
                if (At(3.6))
                    Chk((m.Watch == 900 || m.Watch == 901) && m.Watch != first, "lmb_next");
                if (At(4.2))
                    Chk(m.Watch == first, "rmb_back");
                if (At(4.5))
                {
                    m.R.StartRound();
                    m.S.Stage = "lab";
                }
                if (At(5.5))
                {
                    Chk(s.St == DlSt.Up && m.Watch == 0, "back_to_work");
                    Chk(!(m.Hidden.TryGetValue(1, out var hid2) && hid2) && Vec3.Distance(host.Position, Floor.Start) < 4.0f, "body_back");
                    if (f.Count > 0)
                        L["problems"] = string.Join(",", f);
                    L["result"] = f.Count == 0 ? "ok" : "FAIL";
                }
            });
        }

        // ------------------------------------------------------------------ prompt_for

        /// <summary>game.gd:5557-5593 prompt_for over the host's mirrored state (the strings deadline_pad fills per
        /// device: "[X] revive 12%    [B] drag"): a downed friend in reach, the jammed copier, a half-empty magazine and a
        /// second gun, then down yourself (OUT COLD and the pistol), benched watching a teammate.</summary>
        [UnityTest]
        public IEnumerator Prompts()
        {
            double t = 0;
            int step = 0;
            var f = new List<string>();
            yield return Run("deadline_prompt", 30, LabPort.At(12), m =>
            {
                m.S.Stage = "lab";
                m.LabBot(900, "Kevin", Floor.Start + new Vec3(1.0f, 0.5f, 0.0f), false);
            }, (m, dt) =>
            {
                t += dt;
                var host = m.PlayerOf(1);
                if (host == null || !m.S.Pl.Has(900))
                    return;
                var s = m.R.PState(1);
                var L = m.LabM;
                void Want(string key, string got, string want)
                {
                    L[key] = got;
                    if (got != want)
                        f.Add(key + ": '" + got + "' want '" + want + "'");
                }
                switch (step)
                {
                    case 0:
                        m.Respawn(host, Floor.Start + new Vec3(0, 0.5f, 0));
                        m.Respawn(m.PlayerOf(900)!, Floor.Start + new Vec3(1.0f, 0.5f, 0));
                        m.R.GoDown(900);
                        m.S.Pl[900].Rev = 0.5;
                        m.S.Pl[900].RevBy = 1;
                        step = 1;
                        t = 0;
                        break;
                    case 1:
                        if (t < 0.6)
                            return;
                        Want("revive", m.PromptFor(host), "{use} revive " + (long)(m.View.P[900][8] is object o ? Convert.ToDouble(o) * 100.0 : 0) + "%    {crouch} drag");
                        if (!L["revive"]!.ToString()!.StartsWith("{use} revive", StringComparison.Ordinal))
                            f.Add("no revive chip");
                        m.R.Revive(900, 0);
                        m.Respawn(m.PlayerOf(900)!, Floor.Start + new Vec3(6.0f, 0.5f, 0));
                        m.S.Copier.State = "jam";
                        m.S.Copier.Slaps = 1;
                        m.Respawn(host, new Vec3(Floor.Copier.X, 1.0f, Floor.Copier.Y + 0.6f));
                        step = 2;
                        t = 0;
                        break;
                    case 2:
                        if (t < 0.6)
                            return;
                        Want("unjam", m.PromptFor(host), "{use} unjam 1/3");
                        m.S.Copier.State = "idle";
                        m.Respawn(host, Floor.Start + new Vec3(0, 0.5f, 0));
                        s.Slots = new List<DlWeapon> { DeadlineRules.Weapon("P9 PISTOL"), DeadlineRules.Weapon("KR-45 SMG") };
                        s.Cur = 0;
                        s.Slots[0].Ammo = 5;
                        step = 3;
                        t = 0;
                        break;
                    case 3:
                        if (t < 0.6)
                            return;
                        Want("reload_swap", m.PromptFor(host), "{reload} reload    {rotate|vote} swap");
                        s.HitT = 99.0;
                        m.R.GoDown(1);
                        step = 4;
                        t = 0;
                        break;
                    case 4:
                        if (t < 0.6)
                            return;
                        Want("down", m.PromptFor(host), GdFormat.F("=OUT COLD %d    {grab} pistol", (long)Math.Ceiling(Convert.ToDouble(m.View.P[1][4]))));
                        m.R.Bench(1);
                        step = 5;
                        t = 0;
                        break;
                    case 5:
                        if (t < 0.6)
                            return;
                        m.WatchTick(false, false);
                        Want("bench", m.PromptFor(host), "{grab} {slap} watch Kevin");
                        if (f.Count > 0)
                            L["problems"] = string.Join(" | ", f);
                        L["result"] = f.Count == 0 ? "ok" : "FAIL";
                        break;
                }
            });
        }
    }
}
