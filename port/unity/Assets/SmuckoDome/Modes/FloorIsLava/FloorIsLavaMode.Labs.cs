using System;
using System.Collections.Generic;
using SmuckoDome.Core.FloorIsLava;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.World;
using UnityEngine;
using LB = SmuckoDome.Core.FloorIsLava.LavaBuild;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.FloorIsLava
{
    /// <summary>
    /// The Floor Is Lava labs (game.gd:3203-4930, pk_lab.gd), as written, on the mode (cards P4-FIL-20..26): the set-ups
    /// in setup_round (1517-1576), the round_tick dispatch (1797-1858), the climb gates in is_over (4932-4962).
    /// Tests/PlayMode/FloorIsLavaLabTests runs them and asserts the same FAIL rules plus the Godot baselines.
    /// </summary>
    public sealed partial class FloorIsLavaMode
    {
        public readonly GdDict<string, object?> LabM = new GdDict<string, object?>();
        public bool LabDone;
        /// <summary>Per-tick lab hook (tests: traces).</summary>
        public Action<FloorIsLavaMode>? LabTick;
        static readonly string[] BotNames = { "Ada", "Bo", "Cy", "Di", "Ed", "Flo", "Gus", "Hal", "Ivy", "Jo", "Kai", "Lu", "Mo", "Ned", "Ola", "Pip" };
        public static readonly Vec3 Rig = new Vec3(60, 0, 0);

        void Report()
        {
            foreach (var k in LabM.Keys())
                if (k.StartsWith("_", StringComparison.Ordinal))
                    LabM.Remove(k);
            Debug.Log("LAB " + Lab + " " + GdJson.Stringify(LabM));
            LabDone = true;
        }

        PlayerBody? Host => PlayerOf(1);
        void Inp(int pid, Vec2 m, int b, Vec3? aim = null) =>
            Game.Inputs[pid] = new InputFrame { Move = m, Held = (Buttons)b, Aim = aim ?? Vec3.Zero, CamOrigin = GdVec.Inf };

        bool OnGround(PlayerBody p) => p.Mover != null && p.Mover.Ground(p.Position, out _);

        /// <summary>mode respawn + _parkour_off (game.gd:1510).</summary>
        void LabRespawn(PlayerBody p, Vec3 at)
        {
            Respawn(p, at);
            p.Mover?.ParkourOff();
        }

        // ------------------------------------------------------------------ set-up

        static readonly string[] RigLabs = { "lava_moves", "lava_jump_feel", "lava_jump_net", "lava_jump_client", "lava_climbshot" };
        bool PkLab => Lab.StartsWith("lava_pk", StringComparison.Ordinal);

        /// <summary>game.gd:411-414 the moves rig (_build_moves_rig 3923) + pk_lab.gd build (47).</summary>
        void BuildLabRigs()
        {
            if (Array.IndexOf(RigLabs, Lab) < 0 && !PkLab)
                return;
            var W = White;
            Build.Box(transform, new Vec3(90, 1, 40), Rig + new Vec3(15, -0.5f, 0), new Rgba(0.5f, 0.6f, 0.45f));
            Build.Box(transform, new Vec3(3, 2.2f, 1), Rig + new Vec3(0, 1.1f, -3), W);
            Build.Box(transform, new Vec3(3, 2.6f, 1), Rig + new Vec3(5, 1.3f, -3), W);
            Build.Box(transform, new Vec3(3, 3.4f, 1), Rig + new Vec3(10, 1.7f, -3), W);
            Build.Box(transform, new Vec3(2, 1.0f, 2), Rig + new Vec3(15, 0.5f, -3), Wood);
            Build.Box(transform, new Vec3(2, 1.0f, 4), Rig + new Vec3(20, 0.5f, 0), Wood);
            Build.Box(transform, new Vec3(3, 6.0f, 1), Rig + new Vec3(25, 3.0f, -3), W);
            RigClimb(Rig + new Vec3(25, 3.15f, -2.38f), new Vec3(0.8f, 6.3f, 0.45f), new Vec3(0, 0, 1), 6.3);
            Build.Box(transform, new Vec3(2, 4.5f, 2), Rig + new Vec3(30, 2.25f, -3), W);
            RigClimb(Rig + new Vec3(30, 2.6f, -1.3f), new Vec3(0.3f, 2.8f, 0.3f), Vec3.Zero, 4.8);
            Build.Box(transform, new Vec3(3, 6.0f, 1), Rig + new Vec3(35, 3.0f, -3), W);
            Build.Box(transform, new Vec3(0.6f, 0.12f, 0.6f), Rig + new Vec3(40, 1.4f, -1.6f), Wood);
            if (PkLab)
                PkBuild();
        }

        /// <summary>game.gd:3253-3264 _spawn_my_bots.</summary>
        public void SpawnMyBots(int n)
        {
            for (int k = 0; k < n; k++)
            {
                int pid = 950 + k;
                var d = new GdDict<string, object?>();
                foreach (var kv in SpawnData(pid).Values)
                    d[kv.Key] = kv.Value;
                var col = Rgba.FromHsv((k * 0.14 + 0.05) % 1.0, 0.65, 0.95);
                d["peer"] = (long)pid;
                d["name"] = BotNames[k % BotNames.Length] + (k < BotNames.Length ? "" : k.ToString(System.Globalization.CultureInfo.InvariantCulture));
                d["color"] = L(col.R, col.G, col.B);
                Gs.SpawnAt("player", R.RoundSpawn(pid, k + 1), Quat.Identity, d);
                MyBots.Add(pid);
                if (PlayerOf(pid) is PlayerBody b)
                    b.Parkour = Lab != "lava_moves";
            }
            int i = 0;
            foreach (var p in Players())
            {
                Respawn(p, R.RoundSpawn(p.PeerId, i) + new Vec3(0, 0.5f, 0));
                i++;
            }
        }

        void LabSetupBots(int n)
        {
            if (n != 1 || MyBots.Count > 0)
                return;
            switch (Lab)
            {
                case "lava_float": case "lava_touch": SpawnMyBots(3); break;
                case "lava_sfx": case "lava_sfx_net": SpawnMyBots(2); break;
                case "lava_climb": case "lava_climb_en": SpawnMyBots(7); break;
                case "lava_climb_16": SpawnMyBots(15); break;
                case "lava_routes": case "lava_procgen":
                {
                    int nr = 0;
                    foreach (var rs in Tower.Routes) nr += rs.Count;
                    SpawnMyBots(nr);
                    break;
                }
            }
            SyncIn();
        }

        static readonly string[] Long999 = { "lava_float", "lava_touch", "lava_moves", "lava_climbshot", "lava_unstuck", "lava_pace", "lava_decoys", "lava_cam", "lava_seed_net" };

        /// <summary>game.gd:1563-1576: the labs' round set-ups (after the play path's reset).</summary>
        void LabSetupRound(int n)
        {
            if (Array.IndexOf(Long999, Lab) >= 0 || Lab.StartsWith("lava_sfx", StringComparison.Ordinal) || Lab.StartsWith("lava_jump", StringComparison.Ordinal) || PkLab)
            {
                RoundTime = 999.0;
                RoundLeft = 999.0;
                R.ClearPieces();   // (the play path spawned floor 0's furniture: the labs run without it)
                R.FurnDone.Clear();
                if (Lab == "lava_float")
                    LabFloatSetup();
            }
            else if (Lab == "lava_routes" || Lab == "lava_procgen")
            {
                RoundTime = 999.0;
                RoundLeft = 999.0;
                R.ClearPieces();
                R.FurnDone.Clear();
                if (Lab == "lava_procgen")
                    Sweep();   // (game.gd:3494: part 1 first, then the bots on this tower)
                LabRoutesSetup();
            }
        }

        /// <summary>game.gd:1686-1690: the labs' bots (and the host in lava_climb) get bot_input; the rest stand still.</summary>
        bool LabBotInputs()
        {
            if (MyBots.Count == 0 && !Lab.StartsWith("lava_climb", StringComparison.Ordinal))
                return false;
            bool drive = Lab.StartsWith("lava_climb", StringComparison.Ordinal) || Lab == "lava_routes" || Lab == "lava_procgen" || Lab.StartsWith("lava_sfx", StringComparison.Ordinal);
            foreach (int pid in MyBots)
            {
                if (drive && BotInput(pid, Bt) is InputFrame f)
                    Game.Inputs[pid] = f;
                else
                    Inp(pid, Vec2.Zero, 0);
            }
            if (Lab.StartsWith("lava_climb", StringComparison.Ordinal) && BotInput(1, Bt) is InputFrame h)
                Game.Inputs[1] = h;
            return true;
        }

        /// <summary>game.gd:1801-1858 the round_tick dispatch. True = the lab ran instead of the real tick.</summary>
        bool LabRoundTick(double dt)
        {
            if (Lab == "" || LabDone)
                return Lab != "" && LabDone && !Lab.StartsWith("lava_climb", StringComparison.Ordinal);
            if (EnWants(Lab) && EnLabTick(dt))   // (game.gd:1801: the critter labs first)
            {
                LabTick?.Invoke(this);
                return true;
            }
            Action? run = Lab switch
            {
                "lava_float" => LabFloatTick,
                "lava_moves" => () => LabMovesTick(dt),
                "lava_jump_feel" => () => LabFeelTick(dt),
                "lava_jump_net" => () => LabJnetTick(dt),
                "lava_routes" => () => LabRoutesTick(dt),
                "lava_procgen" => () => LabRoutesTick(dt),
                "lava_unstuck" => LabUnstuck,
                "lava_cam" => () => LabCamTick(dt),
                "lava_sfx" => () => LabSfxTick(dt),
                "lava_sfx_net" => () => LabSfxTick(dt),
                "lava_seed_net" => SeedNetTick,
                _ => PkLab ? () => PkTick(dt) : (Action?)null,
            };
            if (run == null && Lab != "lava_touch")
                return false;
            R.Clock += dt;
            R.FellNow.Clear();
            R.FellY.Clear();
            if (run != null)
            {
                run();
                LabTick?.Invoke(this);
                return true;
            }
            LabTouchTick();   // lava_touch: then lurk / touch / floor (no lava tick, no bounds, no end)
            R.LurkTick(dt);
            R.TouchTick(dt);
            R.FloorTick();
            LabTick?.Invoke(this);
            return true;
        }

        void LabAfterTick(double dt) { }

        /// <summary>game.gd:4932-4962 is_over: the climb gates.</summary>
        public override bool IsOver()
        {
            bool over = base.IsOver();
            if (over && Lab.StartsWith("lava_climb", StringComparison.Ordinal) && !LabM.Has("_done"))
            {
                var bf = new List<int>();
                foreach (var pid in R.Best.Keys())
                    bf.Add(R.Best[pid] + 1);
                bf.Sort();
                int med = bf.Count > 0 ? bf[bf.Count / 2] : 0;
                int winners = Rounds.MatchWinners().Count;
                LabM.Clear();
                LabM["_done"] = true;
                LabM["len_s"] = Math.Round(R.RoundLen, 1);
                LabM["best_floors"] = new List<object?>(bf.ConvertAll(x => (object?)(long)x));
                LabM["median_floor"] = (long)med;
                LabM["winners"] = (long)winners;
                LabM["toasts"] = (long)R.ToastsTotal;
                LabM["players"] = (long)Players().Count;
                LabM["opens"] = (long)R.OpenT.Count;
                LabM["peak_props"] = (long)R.PeakPieces;
                LabM["above"] = (long)R.WallBad;
                LabM["lava_at_end"] = Math.Round(R.LavaY, 1);
                LabM["tower"] = TowerSeed;
                ClimbStats();
                var fails = new List<string>();
                if (winners == 0) fails.Add("no winner");
                if (R.RoundLen < 45.0) fails.Add(GdFormat.F("over in %.0f s", R.RoundLen));
                if (bf.Count == 0 || bf[bf.Count - 1] < 4) fails.Add("nobody got past floor 3");
                if (med < 2) fails.Add("most bots never left the garage");
                if (R.WallBad > 0) fails.Add("someone got through a shut hatch");
                if (R.PeakPieces > 40) fails.Add(GdFormat.F("%d props at once", (long)R.PeakPieces));
                if (Lab == "lava_climb_en")
                    ClimbReport(LabM, fails);   // (en_lab.gd climb_report)
                if (fails.Count > 0) LabM["FAIL"] = string.Join("; ", fails);
                Report();
            }
            return over;
        }

        /// <summary>game.gd:4737-4752 _climb_stats.</summary>
        void ClimbStats()
        {
            var cs = new List<object?>();
            var up = new List<object?>();
            var tn = new List<object?>();
            for (int k = 0; k < LB.NF; k++)
            {
                var a = new List<double>(R.Arr.Get(k + 1, new List<double>()));
                a.Sort();
                up.Add((long)a.Count);
                tn.Add((long)R.ToastOn.Get(k, 0));
                if (a.Count == 0 || !R.OpenT.Has(k))
                    cs.Add(-1L);
                else
                    cs.Add(Math.Round(a[a.Count / 2] - R.OpenT[k], 1));
            }
            LabM["climb_s"] = cs;
            LabM["up"] = up;
            LabM["toasted_on"] = tn;
        }

        // ------------------------------------------------------------------ lava_float (game.gd:3273-3341)

        readonly Dictionary<string, LavaPiece> _lf = new Dictionary<string, LavaPiece>();

        void LabFloatSetup()
        {
            _lf["sofa"] = R.SpawnPiece("sofa", new Vec3(2.5f, 0, -1.5f), 0.0);
            _lf["fridge"] = R.SpawnPiece("fridge", new Vec3(5.5f, 0, 1.0f), 0.0);
            _lf["chair"] = R.SpawnPiece("armchair", new Vec3(1.0f, 0, 2.5f), 0.0);
            _lf["bookcase"] = R.SpawnPiece("bookcase", new Vec3(-6.0f, 0, 3.0f), 0.0);
            _lf["tub"] = R.SpawnPiece("tub", new Vec3(5.0f, 0, 3.2f), 0.0);
        }

        static double Tilt(LavaBody e) => GdMath.RadToDeg(Math.Acos(GdMath.Clamp(Vec3.Dot(e.BY, Vec3.UnitY), -1.0, 1.0)));
        double Num(string k, double d = 0.0) => LabM.TryGetValue(k, out var v) && v != null ? GdVar.Float(v) : d;

        void LabFloatTick()
        {
            double c = R.Clock;
            R.LavaY = Math.Min(0.6, 0.05 + c * 0.3);
            var host = Host;
            if (host != null && c < 0.1 && _lp.TryGetValue(1, out var hl))
                R.ToBench(hl);
            var sofa = _lf["sofa"].E;
            double st = !sofa.Dead ? Tilt(sofa) : 99.0;
            if (c > 3.0 && c < 4.0)
            {
                LabM["sofa_tilt_empty"] = Math.Max(Num("sofa_tilt_empty"), st);
                LabM["sofa_top_above"] = LavaRules.TopOfPiece(_lf["sofa"]) - R.LavaY;
            }
            if (c >= 4.0 && !LabM.Has("_dummies"))
            {
                LabM["_dummies"] = true;
                int k = 0;
                foreach (int pid in MyBots)
                {
                    if (PlayerOf(pid) is PlayerBody b)
                        LabRespawn(b, sofa.Pos + sofa.BX * (0.75f - k * 0.15f) + new Vec3(0, 1.4f + k * 0.05f, (k - 1) * 0.3f));
                    k++;
                }
            }
            if (c > 4.5 && c < 9.0)
                LabM["sofa_tilt_loaded"] = Math.Max(Num("sofa_tilt_loaded"), st);
            if (c >= 9.0 && !LabM.Has("_off"))
            {
                LabM["_off"] = true;
                foreach (int pid in MyBots)
                    if (_lp.TryGetValue(pid, out var lb))
                        R.ToBench(lb);
            }
            if (c > 12.0 && c < 13.0)
                LabM["sofa_tilt_after"] = st;
            if (!_lf["tub"].E.Dead && c > 3.0 && c < 4.0)
                LabM["tub_top_above"] = LavaRules.TopOfPiece(_lf["tub"]) - R.LavaY;
            if (_lf["fridge"].E.Dead && !LabM.Has("fridge_under_s"))
                LabM["fridge_under_s"] = c - _lf["fridge"].WetT;
            if (_lf["chair"].E.Dead && !LabM.Has("chair_burnt_s"))
                LabM["chair_burnt_s"] = c - _lf["chair"].WetT;
            if (_lf["bookcase"].Tipped && !LabM.Has("bookcase_fell_s"))
                LabM["bookcase_fell_s"] = c - _lf["bookcase"].WetT;
            bool done = LabM.Has("fridge_under_s") && LabM.Has("chair_burnt_s") && LabM.Has("bookcase_fell_s") && LabM.Has("sofa_tilt_after");
            if (done || c > 60.0)
            {
                var f = new List<string>();
                if (Num("sofa_tilt_empty", 99.0) > 8.0) f.Add("the empty sofa doesn't float level");
                if (Num("sofa_top_above", -1.0) < 0.15) f.Add("the sofa doesn't float");
                if (Num("tub_top_above", -1.0) < 0.15) f.Add("the tub doesn't float");
                if (Num("sofa_tilt_loaded") < 15.0) f.Add("three people on one end didn't tip the sofa");
                if (!LabM.Has("fridge_under_s") || Num("fridge_under_s") < 18.0 || Num("fridge_under_s") > 36.0) f.Add("fridge sink time out of range");
                if (!LabM.Has("chair_burnt_s") || Num("chair_burnt_s") < 9.0 || Num("chair_burnt_s") > 15.0) f.Add("armchair burn time out of range");
                if (!LabM.Has("bookcase_fell_s") || Num("bookcase_fell_s") > 5.0) f.Add("the bookcase didn't fall over");
                if (f.Count > 0) LabM["FAIL"] = string.Join("; ", f);
                Report();
            }
        }

        // ------------------------------------------------------------------ lava_touch (game.gd:3344-3436)

        void LabTouchTick()
        {
            var host = Host;
            if (host == null || MyBots.Count < 3 || !_lp.TryGetValue(1, out var H))
                return;
            var Lp = _lp[MyBots[0]];
            var Vp = _lp[MyBots[1]];
            var Wp = _lp[MyBots[2]];
            if (!LabM.Has("_placed"))
            {
                LabM["_placed"] = true;
                R.Respawn(H, new Vec3(3.0f, 1.0f, 2.5f));
                foreach (var q in new[] { Lp, Vp, Wp })
                {
                    R.ToBench(q);
                    R.LabSafe[q.PeerId] = true;
                }
            }
            R.LavaY = 0.05;
            R.Clock = Math.Max(R.Clock, LavaRules.Grace + 0.01);
            double t = R.Clock;
            if (R.Fire.Has(1) && !LabM.Has("hot_t"))
            {
                LabM["hot_t"] = t;
                LabM["pop_vy"] = (double)H.LinearVelocity.Y;
            }
            if (R.Toast.Has(1) && !LabM.Has("toast_t"))
            {
                LabM["toast_t"] = t;
                LabM["gap_s"] = t - Num("hot_t", t);
                LabM["out_after"] = !R.AliveIds().Contains(1);
            }
            if (!LabM.Has("toast_t"))
            {
                if (t > 30.0)
                {
                    LabM["FAIL"] = "no toast";
                    Report();
                }
                return;
            }
            double t0 = Num("toast_t");
            if (t > t0 + 0.6 && !LabM.Has("lurker_ok"))
            {
                LabM["lurker_y"] = (double)H.Pos.Y - (R.LavaY - LavaRules.LurkDepth);
                LabM["lurker_ok"] = H.GravityScale == 0.0 && H.CollisionLayer == LavaRules.LurkLayer && Math.Abs(Num("lurker_y")) < 0.2;
            }
            Vec2 lm = Vec2.Zero;
            int lb = 0;
            Vec3? la = null;
            if (t > t0 + 1.0 && !LabM.Has("_b"))
            {
                LabM["_b"] = t;
                R.LabSafe.Remove(Lp.PeerId);
                R.LabSafe.Remove(Vp.PeerId);
                R.ToastPlayer(Lp, "lab");
                R.ToLurker(Lp, new Vec3(0.0f, 0, 2.5f));
                R.Respawn(Vp, new Vec3(3.0f, 1.0f, 2.5f));
                R.Fire[Vp.PeerId] = true;
                R.ImmuneT[Vp.PeerId] = 1.3;
            }
            if (LabM.Has("_b") && !LabM.Has("swap_ok"))
            {
                double tb = Num("_b");
                if (t > tb + 0.25 && t < tb + 0.35)
                {
                    la = Vec3.Normalize(Vp.Pos - Lp.Pos);
                    lb = 4;
                }
                if (R.Toast.Has(Vp.PeerId))
                {
                    LabM["swap_ok"] = !R.Toast.Has(Lp.PeerId) && R.Fire.Has(Lp.PeerId);
                    LabM["_c_wait"] = t;
                }
                else if (t > tb + 5.0)
                    LabM["swap_ok"] = false;
            }
            if (LabM.Has("_c_wait") && !R.Toast.Has(Lp.PeerId) && t > Num("_c_wait") + 0.5)
                R.ToastPlayer(Lp, "lab");
            if (LabM.Has("_c_wait") && R.Toast.Has(Lp.PeerId) && !LabM.Has("_c"))
            {
                LabM["_c"] = t;
                R.LabSafe.Remove(Wp.PeerId);
                R.ToLurker(Lp, new Vec3(0.0f, 0, 3.5f));
                R.Respawn(Wp, new Vec3(3.0f, 1.0f, 3.5f));
                R.Fire[Wp.PeerId] = true;
                R.ImmuneT[Wp.PeerId] = 3.8;
            }
            if (LabM.Has("_c") && !LabM.Has("once_ok"))
            {
                double tc = Num("_c");
                if (t > tc + 2.75 && t < tc + 2.85)
                {
                    la = Vec3.Normalize(Wp.Pos - Lp.Pos);
                    lb = 4;
                }
                if (R.Toast.Has(Wp.PeerId))
                {
                    LabM["once_ok"] = R.Toast.Has(Lp.PeerId) && R.Swaps.Get(Lp.PeerId, 0) == 1;
                    LabM["w_hit_by_L"] = R.LastHit.Has(Wp.PeerId) && R.LastHit[Wp.PeerId].By == Lp.PeerId;
                }
            }
            Inp(Lp.PeerId, lm, lb, la);
            R.Inputs[Lp.PeerId] = new LavaInput { M = lm, B = lb, A = la };
            foreach (var q in new[] { Vp, Wp })
            {
                Inp(q.PeerId, Vec2.Zero, 0);
                R.Inputs[q.PeerId] = new LavaInput();
            }
            if (LabM.Has("once_ok") || t > t0 + 20.0)
            {
                var f = new List<string>();
                if (!LabM.Has("hot_t")) f.Add("no hot-foot");
                if (Num("pop_vy") < 4.0) f.Add("the hot-foot didn't pop you up");
                if (Num("gap_s") < LavaRules.Immune - 0.05) f.Add("toasted before the hot-foot immunity ran out");
                if (!(LabM.Get("out_after", false) is bool oa && oa)) f.Add("toasted but still counted as dry");
                if (!(LabM.Get("lurker_ok", false) is bool lo && lo)) f.Add("a toasted player isn't swimming in the lava as a lurker");
                if (!(LabM.Get("swap_ok", false) is bool so && so)) f.Add("a lurker splash right before a toast didn't swap them");
                if (!(LabM.Get("once_ok", false) is bool oo && oo)) f.Add("a lurker swapped twice (or the second victim wasn't toasted)");
                if (!(LabM.Get("w_hit_by_L", false) is bool wh && wh)) f.Add("the second splash didn't hit");
                if (f.Count > 0) LabM["FAIL"] = string.Join("; ", f);
                Report();
            }
        }

        // ------------------------------------------------------------------ lava_unstuck (game.gd:3892-3912)

        void LabUnstuck()
        {
            if (!_lp.TryGetValue(1, out var H))
                return;
            var fails = new List<string>();
            int n = 0;
            for (int k = 0; k < LB.NF; k++)
            {
                R.LavaY = k * LB.FH + 0.5;
                foreach (var pt in new[] { new Vec3(0, (float)(k * LB.FH + 0.95), 0), new Vec3(-6.0f, (float)(k * LB.FH + 0.95), -3.0f), new Vec3(6.0f, (float)(k * LB.FH + 0.95), 3.0f) })
                {
                    R.Respawn(H, pt);
                    R.LastPerch.Remove(1);
                    var at = R.UnstuckPoint(H);
                    n++;
                    if (LB.FloorOf(at.Y - 0.85) > k)
                        fails.Add(GdFormat.F("floor %d -> %.1f", (long)(k + 1), (double)at.Y));
                    else if (at.Y - 0.85 < R.LavaY + 0.1)
                        fails.Add(GdFormat.F("floor %d: into the lava", (long)(k + 1)));
                }
            }
            R.LavaY = LavaRules.Lava0;
            LabM.Clear();
            LabM["checked"] = (long)n;
            if (fails.Count > 0) LabM["FAIL"] = string.Join("; ", fails);
            Report();
        }

        // ------------------------------------------------------------------ lava_routes (game.gd:3492-3612)

        sealed class RouteRun { public int K, R; public double Done = -1.0; public string Way = ""; }
        readonly GdDict<int, RouteRun> _lr = new GdDict<int, RouteRun>();

        void LabRoutesSetup()
        {
            for (int f = 0; f < LB.NF; f++)
                R.Lk[f] = 1;
            R.ApplyLids();
            R.LavaY = -20.0;
            var bots = new List<int>(MyBots);
            if (_lp.TryGetValue(1, out var H))
            {
                R.ToBench(H);
                R.LabSafe[1] = true;
            }
            int i = 0;
            for (int k = 0; k <= LB.NF; k++)
                for (int r = 0; r < Tower.Routes[k].Count; r++)
                {
                    if (i >= bots.Count)
                        break;
                    int pid = bots[i];
                    var w0 = Tower.Routes[k][r][0];
                    var at = w0.P + new Vec3(0, 0.95f, 0);
                    string way = w0.Way ?? "";
                    if (way != "" && k < LB.NF)
                    {
                        var ar = LavaProcgen.Arrivals(k, k > 0 ? Tower.Holes[k - 1] : new List<List<double>>());
                        var a = ar[r % ar.Count];
                        if (k == 0)
                            a += new Vec2((r - 1) * 1.2f, 0.0f);
                        at = new Vec3(a.X, (float)(LB.B(k) + 0.95), a.Y);
                    }
                    if (_lp.TryGetValue(pid, out var bl))
                        R.Respawn(bl, at);
                    R.BotPlan[pid] = new LavaBotPlan { K = k, R = r, I = 0, T = 0.0, Wait = 0.6, Tries = 0 };
                    _lr[pid] = new RouteRun { K = k, R = r, Way = way };
                    R.LabSafe[pid] = true;
                    i++;
                }
        }

        void LabRoutesTick(double dt)
        {
            R.LavaY = -20.0;
            int left = 0;
            foreach (var pid in _lr.Keys())
            {
                var e = _lr[pid];
                var p = PlayerOf(pid);
                if (p == null)
                    continue;
                if (e.Done >= 0.0)
                {
                    Inp(pid, Vec2.Zero, 0);
                    continue;
                }
                int k = e.K;
                double feet = p.Position.Y - 0.85;
                if (Environment.GetEnvironmentVariable("LAVA_TRACE") == GdFormat.F("F%dr%d", (long)(k + 1), (long)e.R) && GdMath.FMod(R.Clock, 0.1) < dt)
                {
                    var pl0 = R.BotPlan.Get(pid, null!);
                    var mv = p.Mover!;
                    var inp = Game.Inputs.Get(pid, default);
                    Debug.Log(GdFormat.F("TRACE t%.2f pos(%.2f,%.2f,%.2f) v(%.1f,%.1f,%.1f) clb%s mant%s g%s air%.2f plan i%d t%.1f in(%.2f,%.2f b%d)", R.Clock, (double)p.Position.X,
                        feet - k * LB.FH, (double)p.Position.Z, (double)mv.S.Vel.X, (double)mv.S.Vel.Y, (double)mv.S.Vel.Z, mv.Climbing ? "Y" : "n", mv.Mantling ? "Y" : "n",
                        OnGround(p) ? "Y" : "n", mv.S.AirT, (long)(pl0?.I ?? -1), pl0?.T ?? 0.0, (double)inp.Move.X, (double)inp.Move.Y, (long)(int)inp.Held));
                }
                double goal = k >= LB.NF ? LB.TankTop - 0.1 : (k + 1) * LB.FH - 0.1;
                if (feet >= goal && (OnGround(p) || (p.Mover != null && p.Mover.FeetGround(p.Position))))
                {
                    e.Done = R.Clock;
                    R.BotPlan[pid] = new LavaBotPlan { K = 99, Wait = 999.0 };
                }
                else
                {
                    int fk = LB.FloorOf(feet);
                    var pl = R.BotPlan.Get(pid, null!);
                    if (pl == null || pl.K != fk)
                        R.BotPlan[pid] = pl = new LavaBotPlan { K = fk, R = fk == k ? e.R : 0 };
                    if (fk == k)
                    {
                        pl.R = e.R;
                        pl.Tries = 0;
                    }
                    left++;
                }
            }
            if (left == 0 || R.Clock > 45.0)
            {
                var fails = new List<string>();
                var times = new GdDict<string, object?>();
                foreach (var pid in _lr.Keys())
                {
                    var e = _lr[pid];
                    string key = GdFormat.F("%s r%d", e.K >= LB.NF ? "roof" : GdFormat.F("F%d", (long)(e.K + 1)), (long)e.R);
                    if (e.Done < 0.0)
                    {
                        fails.Add(key);
                        times[key] = -1L;
                    }
                    else
                        times[key] = Math.Round(e.Done, 1);
                }
                LabM.Clear();
                LabM["routes"] = (long)_lr.Count;
                LabM["made_it"] = (long)(_lr.Count - fails.Count);
                LabM["times"] = times;
                LabM["tower"] = TowerSeed;
                if (fails.Count > 0)
                    LabM["FAIL"] = "a bot couldn't climb: " + string.Join(", ", fails);
                if (Lab == "lava_procgen")
                {
                    // game.gd:3597-3606: the sweep's numbers with the climb's, both FAILs in one
                    foreach (var kv in SweepM)
                        if (kv.Key != "SWEEP_FAIL")
                            LabM[kv.Key] = kv.Value;
                    var sf = new List<string>();
                    if (LabM.Has("FAIL"))
                        sf.Add((string)LabM["FAIL"]!);
                    if (SweepM.Has("SWEEP_FAIL"))
                        sf.Add((string)SweepM["SWEEP_FAIL"]!);
                    if (sf.Count > 0)
                        LabM["FAIL"] = string.Join("; ", sf);
                }
                Report();
            }
        }
    }
}
