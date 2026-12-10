// games/sentai/game.gd groups A0-A4 (constants, roles, match flow, kaiju, hits / city) -> port/core/Modes/Sentai/SentaiRules*.cs,
// against golden/sentai_rules (tools/port_export/sentai_rules.gd).
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.Modes.Sentai;
using static SmuckoDome.Core.Tests.Modes.Sentai.SentaiDump;

namespace SmuckoDome.Core.Tests.Modes.Sentai
{
    public partial class SentaiRulesATests
    {
        // ------------------------------------------------------------------ A0 (P4-SEN-02)
        [Test]
        public void Consts() => Golden.Run("sentai_rules", "consts", item => new
        {
            match_t = SentaiRules.MatchT, burn_every = SentaiRules.BurnEvery, hard_cap = SentaiRules.HardCap,
            city_target = SentaiRules.CityTarget, grow_time = SentaiRules.GrowTime, grow_per_city = SentaiRules.GrowPerCity,
            grow_anim = SentaiRules.GrowAnim, rise_t = SentaiRules.RiseT, giant_y = SentaiRules.GiantY,
            giant_scale = SentaiRules.GiantScale, final_scale = SentaiRules.FinalScale, final_y = SentaiRules.FinalY,
            small_hp = SentaiRules.SmallHp, giant_hp = SentaiRules.GiantHp, final_hp = SentaiRules.FinalHp,
            person_w = SentaiRules.PersonW, tire = SentaiRules.Tire, punch = SentaiRules.Punch, launch_dmg = SentaiRules.LaunchDmg,
            launch_up = SentaiRules.LaunchUp, juggle_dmg = SentaiRules.JuggleDmg, chain_t = SentaiRules.ChainT,
            air_t = SentaiRules.AirT, punch_cd = SentaiRules.PunchCd, pose_cd = SentaiRules.PoseCd,
            pose_freeze = SentaiRules.PoseFreeze, special_arm = SentaiRules.SpecialArm, max_after = SentaiRules.MaxAfter,
            sp_dmg = SentaiRules.SpDmg, sp_max = SentaiRules.SpMax, team_t = SentaiRules.TeamT, sp_team_t = SentaiRules.SpTeamT,
            team_cd = SentaiRules.TeamCd, team_dmg = SentaiRules.TeamDmg, team_pose_dmg = SentaiRules.TeamPoseDmg,
            swipe_cd = SentaiRules.SwipeCd, sweep_cd = SentaiRules.SweepCd, sweep_wind = SentaiRules.SweepWind,
            specials = SentaiRules.SpecialNames, heavy_t = SentaiRules.HeavyT, heavy_full = SentaiRules.HeavyFull,
            heavy_dmg = SentaiRules.HeavyDmg, heavy_cd = SentaiRules.HeavyCd, blast_cd = SentaiRules.BlastCd,
            blast_dmg = SentaiRules.BlastDmg, blast_r = SentaiRules.BlastR, roll_t = SentaiRules.RollT,
            roll_speed = SentaiRules.RollSpeed, roll_cd = SentaiRules.RollCd, roll_inv = SentaiRules.RollInv,
            dive_t = SentaiRules.DiveT, dive_dmg = SentaiRules.DiveDmg, tech_after = SentaiRules.TechAfter,
            tech_inv = SentaiRules.TechInv, wake_inv = SentaiRules.WakeInv, foot_mask = SentaiRules.FootMask,
            mv_anim = SentaiRules.MvAnim.Select(kv => new object[] { kv.Key, new object[] { kv.Value.Anim, kv.Value.T } }).ToList(),
            beat = SentaiRules.Beat, sync_win = SentaiRules.SyncWin, sync_win_late = SentaiRules.SyncWinLate,
            sync_loosen = SentaiRules.SyncLoosen, sync_force = SentaiRules.SyncForce, assemble_t = SentaiRules.AssembleT,
            super_t = SentaiRules.SuperT, combine_cd = SentaiRules.CombineCd, robot_hp = SentaiRules.RobotHp,
            robot_speed = SentaiRules.RobotSpeed, robot_accel = SentaiRules.RobotAccel, robot_turn = SentaiRules.RobotTurn,
            robot_turn_acc = SentaiRules.RobotTurnAcc, trip_t = SentaiRules.TripT, trip_stagger = SentaiRules.TripStagger,
            arm_cd = SentaiRules.ArmCd, arm_wind = SentaiRules.ArmWind, arm_land = SentaiRules.ArmLand,
            arm_lunge = SentaiRules.ArmLunge, arm_reach = SentaiRules.ArmReach, arm_dmg = SentaiRules.ArmDmg,
            parry_t = SentaiRules.ParryT, block_cut = SentaiRules.BlockCut, gauge_per_dmg = SentaiRules.GaugePerDmg,
            bust_wind = SentaiRules.BustWind, bust_t = SentaiRules.BustT, bust_dmg = SentaiRules.BustDmg,
            bust_r = SentaiRules.BustR, double_t = SentaiRules.DoubleT, double_dmg = SentaiRules.DoubleDmg,
            beam_cd = SentaiRules.BeamCd, beam_dmg = SentaiRules.BeamDmg, cannon_cd = SentaiRules.CannonCd,
            cannon_dmg = SentaiRules.CannonDmg, super_cannon = SentaiRules.SuperCannon, super_pow = SentaiRules.SuperPow,
            burst_t = SentaiRules.BurstT, burst_cd = SentaiRules.BurstCd, burst_dmg = SentaiRules.BurstDmg,
            giant_speed = SentaiRules.GiantSpeed, wade_t = SentaiRules.WadeT, claw_cd = SentaiRules.ClawCd,
            claw_wind = SentaiRules.ClawWind, claw_dmg = SentaiRules.ClawDmg, sneeze_cd = SentaiRules.SneezeCd,
            sneeze_wind = SentaiRules.SneezeWind, sneeze_dmg = SentaiRules.SneezeDmg, slam_cd = SentaiRules.SlamCd,
            slam_wind = SentaiRules.SlamWind, slam_dmg = SentaiRules.SlamDmg, final_pow = SentaiRules.FinalPow,
            beam_sweep_cd = SentaiRules.BeamSweepCd, beam_sweep_wind = SentaiRules.BeamSweepWind,
            beam_sweep_t = SentaiRules.BeamSweepT, beam_sweep_arc = SentaiRules.BeamSweepArc,
            beam_sweep_r = SentaiRules.BeamSweepR, beam_sweep_dps = SentaiRules.BeamSweepDps, down_t = SentaiRules.DownT,
            finish_majority_at = SentaiRules.FinishMajorityAt, finish_anim = SentaiRules.FinishAnim,
            fill_to = SentaiRules.FillTo, filler_names = SentaiRules.FillerNames, slots = SentaiRules.Slots,
            slot_names = Pairs(SentaiRules.SlotNames), pal = SentaiRules.Pal.Select(r => r.Select(C).ToList()).ToList(),
            color_names = SentaiRules.ColorNames, voice = SentaiRules.Voice, roll_call_p = SentaiRules.RollCallP,
            kaiju = SentaiRules.Kaiju.Select(k => new object[] { k.Name, C(k.Skin), C(k.Belly), C(k.Spikes) }).ToList(),
            floor_half = SentaiRules.FloorHalf, city_half = SentaiRules.CityHalf, block = SentaiRules.Block,
            kaiju_spawn = V(SentaiRules.KaijuSpawn), alley = SentaiRules.Alley, plaza = V(SentaiRules.Plaza),
            seed_prefix = SentaiRules.SeedPrefix, procgen_labs = SentaiRules.ProcgenLabs, crush = SentaiRules.Crush,
            streets = SentaiRules.Streets, route_r = SentaiRules.RouteR, route_every = SentaiRules.RouteEvery,
            round_time = SentaiRules.RoundTime, cam_dist = SentaiRules.CamDist, cam_pitch = SentaiRules.CamPitch,
            spawn_center = V(SentaiRules.SpawnCenter), countdown_freeze = SentaiRules.CountdownFreeze,
            quiet_go = SentaiRules.QuietGo, match_decided = SentaiRules.MatchDecided(), banner = SentaiRules.RoundBanner(),
            new_hero = HD(0, SentaiRules.NewHero(1, 3)), new_squad = SD(SentaiRules.NewSquad()),
        }, Tol.Exact);

        // ------------------------------------------------------------------ A1 roles / round (P4-SEN-03)
        [Test]
        public void Roles()
        {
            foreach (var item in Golden.Items("sentai_rules", "roles"))
            {
                var s = SentaiFixture.Setup(item.In);
                s.Phase = item.In.Str("phase");
                var steps = item.Out.List("steps");
                for (int si = 0; si < steps.Count; si++)
                {
                    var st = steps[si];
                    var op = st.Get("op");
                    switch (op[0].GetString())
                    {
                        case "setup":
                            if (op.GetArrayLength() > 2)
                            {
                                s.Phase = op[2].GetString()!;
                                s.QuietSetup = op[3].GetBoolean();
                            }
                            SentaiRules.SetupRound(s, op[1].GetInt32());
                            s.QuietSetup = false;
                            break;
                        case "late":
                        {
                            int pid = op[1].GetInt32();
                            SentaiFixture.AddBody(s, pid, "Late" + pid, SentaiFixture.Vec(op[3]));
                            if (op[2].GetBoolean())
                                s.NetPlayers[pid] = new SentaiNetPlayer { Name = "Late" + pid };
                            SentaiRules.AssignLate(s);
                            break;
                        }
                        case "left":
                        {
                            int pid = op[1].GetInt32();
                            s.Phase = op[2].GetString()!;
                            s.RoundN = op[3].GetInt32();
                            s.Bodies.Remove(pid);
                            s.Inputs.Remove(pid);
                            s.NetPlayers.Remove(pid);
                            SentaiRules.OnPlayerLeft(s, pid);
                            break;
                        }
                        case "spawn":
                            Golden.Check(item, op[1].EnumerateArray().Select(e => new object[] { e[0].GetInt32(), e[1].GetInt32(),
                                V(SentaiRules.RoundSpawn(s, e[0].GetInt32(), e[1].GetInt32())) }).ToList(), $"steps[{si}].op[1]", Tol.Exact);
                            break;
                        case "repick":
                            s.Phase = op[1].GetString()!;
                            s.RoundN = op[2].GetInt32();
                            s.Away = new HashSet<int>(op[3].IntList());
                            s.PickedFrom = op[4].IntList();
                            SentaiRules.RepickKaiju(s);
                            break;
                        case "set":
                            SentaiFixture.Set(s, op);
                            break;
                        case "multi":
                            foreach (var o in op[1].EnumerateArray())
                                SentaiFixture.Set(s, o);
                            break;
                        case "query":
                        {
                            s.LastWinners = op[1].IntList();
                            s.Phase = op[2].GetString()!;
                            s.Now = op[3].GetDouble();
                            s.PhaseT = op[4].GetDouble();
                            var at = SentaiFixture.Vec(op[5]);
                            var ids = s.Bodies.Keys().Concat(new[] { 12345 }).ToList();
                            var hud = SentaiRules.Hud(s);
                            var hudPairs = new List<object?[]> { new object?[] { "lines", hud.Lines } };
                            if (hud.Timer.HasValue)
                                hudPairs.Add(new object?[] { "timer", hud.Timer.Value });
                            if (hud.Center != null)
                                hudPairs.Add(new object?[] { "center", hud.Center });
                            Golden.Check(item, new
                            {
                                names = ids.Select(p => new object[] { p, SentaiRules.PNameOf(s, p) }).ToList(),
                                pilots = ids.Select(p => new object[] { p, SentaiRules.PilotSq(s, p) }).ToList(),
                                kphase = s.K.Select(kv => new object[] { kv.Key, SentaiRules.KPhase(kv.Value) }).ToList(),
                                timeout = SentaiRules.TimeoutWinners(s).ToList(),
                                result = SentaiRules.RoundResultText(s),
                                hud = hudPairs,
                                bdist = SentaiRules.Bdist(s, op[6].GetInt32(), at),
                                bhp = SentaiRules.Bhp(op[7].GetDouble()),
                            }, $"steps[{si}].out", Tol.Exact);
                            break;
                        }
                        default:
                            Assert.Fail("op " + op[0]);
                            break;
                    }
                    SentaiFixture.Check(item, si, st, s);
                }
            }
        }

        // ------------------------------------------------------------------ A2 match flow (P4-SEN-04)
        [Test]
        public void Flow()
        {
            foreach (var item in Golden.Items("sentai_rules", "flow"))
            {
                var s = SentaiFixture.Setup(item.In);
                var steps = item.Out.List("steps");
                for (int si = 0; si < steps.Count; si++)
                {
                    var st = steps[si];
                    var op = st.Get("op");
                    bool popWind = false;
                    switch (op[0].GetString())
                    {
                        case "setup":
                            SentaiRules.SetupRound(s, op[1].GetInt32());
                            break;
                        case "set":
                            SentaiFixture.Set(s, op);
                            break;
                        case "check_end":
                            s.Phase = "play";
                            if (op.GetArrayLength() > 2)
                                s.Flat = op[2].GetDouble();
                            SentaiRules.CheckEnd(s, op[1].GetDouble());
                            break;
                        case "end_in":
                            SentaiRules.EndIn(s, op[1].GetDouble(), op[2].IntList());
                            break;
                        case "pend":
                            foreach (var e in op[1].EnumerateArray())
                                s.Pend.Add(new SentaiPend { T = e[0].GetDouble(), Id = e[1].GetInt32(), What = e[2].GetString()! });
                            SentaiRules.PendTick(s, op[2].GetDouble());
                            break;
                        case "wind":
                            SentaiRules.Wind(s, op[1].GetInt32(), op[2].GetInt32(), op[3].GetDouble(), op[4].GetString()!);
                            popWind = true;
                            break;
                        case "later":
                            SentaiRules.SndLater(s, op[1].GetDouble(), op[2].GetString()!, SentaiFixture.VecOrNull(op[3]),
                                op[4].GetDouble(), op[5].GetDouble());
                            break;
                        case "later_tick":
                            SentaiRules.LaterTick(s, op[1].GetDouble());
                            break;
                        case "send":
                            s.Now = op[1].GetDouble();
                            SentaiRules.SendState(s);
                            break;
                        case "bench":
                            s.Phase = op[1].GetString()!;
                            SentaiRules.BenchTick(s);
                            break;
                        case "park":
                            SentaiRules.Park(s.Bodies[op[1].GetInt32()], op[2].GetBoolean());
                            break;
                        case "release":
                            SentaiRules.ReleaseAll(s);
                            break;
                        case "misc":
                            Assert.AreEqual(op[2].GetString(), SentaiRules.UnstuckAllowed(s.Bodies[op[1].GetInt32()]), item.Where);
                            Assert.AreEqual(0, SentaiRules.RoundLines().Count);
                            break;
                        case "end":
                            s.Phase = op[1].GetString()!;
                            SentaiRules.EndRound(s, op[2].IntList());
                            break;
                        default:
                            Assert.Fail("op " + op[0]);
                            break;
                    }
                    SentaiFixture.Check(item, si, st, s);
                    if (popWind)
                        s.Pend.RemoveAt(s.Pend.Count - 1);
                }
            }
        }

        /// <summary>The kaiju / hits scenarios: after setup_round the kaiju's K.pos is its body's spot (hits only).</summary>
        static SentaiState FightSetup(GoldenItem item, bool kaijuPos)
        {
            var s = SentaiFixture.Setup(item.In);
            SentaiRules.SetupRound(s, 1);
            if (kaijuPos)
                foreach (var kv in s.K)
                {
                    var kb = s.Bodies[kv.Key].Pos;
                    kv.Value.Pos = new System.Numerics.Vector3(kb.X, 0, kb.Z);
                }
            return s;
        }

        // ------------------------------------------------------------------ A4 hits / city (P4-SEN-06)
        [Test]
        public void Hits()
        {
            foreach (var item in Golden.Items("sentai_rules", "hits"))
            {
                var s = FightSetup(item, true);
                var steps = item.Out.List("steps");
                for (int si = 0; si < steps.Count; si++)
                {
                    var st = steps[si];
                    var op = st.Get("op");
                    if (st.Has("now"))
                        s.Now = st.Get("now").GetDouble();
                    switch (op[0].GetString())
                    {
                        case "setup":
                            break;
                        case "set":
                            SentaiFixture.Set(s, op);
                            break;
                        case "land":
                            SentaiRules.Land(s, op[2].GetInt32(), op[3].GetString()!);
                            break;
                        case "area":
                        {
                            double yaw = op[4].GetDouble();
                            var fwd = new System.Numerics.Vector3((float)-System.Math.Sin(yaw), 0, (float)-System.Math.Cos(yaw));
                            SentaiRules.Area(s, op[2].GetInt32(), SentaiFixture.Vec(op[3]), fwd, op[5].GetDouble(), op[6].GetDouble(),
                                op[7].GetDouble(), op[8].GetDouble(), op[9].GetInt32(), op[10].GetInt32());
                            break;
                        }
                        case "fling":
                            SentaiRules.Fling(s, s.Bodies[op[2].GetInt32()], SentaiFixture.Vec(op[3]), op[4].GetDouble(), op[5].GetInt32(), op[6].GetDouble());
                            break;
                        case "knock":
                            SentaiRules.Knock(s, s.Bodies[op[2].GetInt32()], SentaiFixture.Vec(op[3]), op[4].GetDouble(), op[6].GetDouble());
                            break;
                        case "hit":
                            SentaiRules.HitBuilding(s, op[2].GetInt32(), op[4].GetInt32(), op[3].GetInt32());
                            break;
                        case "crush":
                            Assert.AreEqual(op[5].GetBoolean(), SentaiRules.CrushBuilding(s, op[2].GetInt32(), op[3].GetInt32()), item.Where + " step " + si);
                            break;
                        case "flatten":
                            SentaiRules.Flatten(s, op[2].GetInt32(), op[3].GetInt32());
                            break;
                        case "damage":
                            SentaiRules.DamageKaiju(s, op[2].GetInt32(), op[3].GetDouble(), op[4].GetInt32());
                            break;
                        case "pend":
                            foreach (var e in op[2].EnumerateArray())
                                s.Pend.Add(new SentaiPend { T = e[0].GetDouble(), Id = e[1].GetInt32(), What = e[2].GetString()! });
                            SentaiRules.PendTick(s, op[3].GetDouble());
                            break;
                        case "burn":
                            s.Now = op[1].GetDouble();
                            s.Ending = -1.0;
                            SentaiRules.CheckEnd(s, op[2].GetDouble());
                            s.Phase = "play";
                            break;
                        case "query":
                        {
                            int pid = op[2].GetInt32();
                            var at = SentaiFixture.Vec(op[3]);
                            var f = SentaiFixture.Vec(op[4]);
                            double md = op[5].GetDouble();
                            var cp = SentaiFixture.Vec(op[6]);
                            Golden.Check(item, new
                            {
                                small = SentaiRules.SmallHeroes(s),
                                invuln = SentaiRules.Invuln(s, pid),
                                front = SentaiRules.Front(at, f, cp, md),
                                clamp = V(SentaiRules.ClampCity(cp * 1.5f, md + 2.0)),
                            }, $"steps[{si}].out", Tol.Exact);
                            break;
                        }
                        default:
                            Assert.Fail("op " + op[0]);
                            break;
                    }
                    SentaiFixture.Check(item, si, st, s);
                }
            }
        }

        // ------------------------------------------------------------------ A3 kaiju (P4-SEN-05)
        [Test]
        public void Kaiju()
        {
            foreach (var item in Golden.Items("sentai_rules", "kaiju"))
            {
                var s = FightSetup(item, false);
                var prev = new Dictionary<int, int>();
                var steps = item.Out.List("steps");
                for (int si = 0; si < steps.Count; si++)
                {
                    var st = steps[si];
                    var op = st.Get("op");
                    switch (op[0].GetString())
                    {
                        case "setup":
                            break;
                        case "set":
                            SentaiFixture.Set(s, op);
                            break;
                        case "drop_pend":
                            s.Pend.Clear();
                            break;
                        case "tick":
                        {
                            double dt = op[1].GetDouble();
                            SentaiFixture.World(s, op[2]);
                            var prs = new List<int>();
                            foreach (var e in op[3].EnumerateArray())
                            {
                                var inp = SentaiFixture.Input(s, e);
                                int pid = e[0].GetInt32();
                                prs.Add(inp.B & ~(prev.TryGetValue(pid, out int pb) ? pb : 0));
                                prev[pid] = inp.B;
                            }
                            s.Now += dt;
                            int i = 0;
                            foreach (int pid in s.K.Keys())
                                SentaiRules.KaijuTick(s, pid, dt, prs[i++]);
                            break;
                        }
                        default:
                            Assert.Fail("op " + op[0]);
                            break;
                    }
                    SentaiFixture.Check(item, si, st, s);
                }
            }
        }
    }
}
