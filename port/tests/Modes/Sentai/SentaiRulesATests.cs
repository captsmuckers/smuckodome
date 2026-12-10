// games/sentai/game.gd groups A0-A4 (constants, roles, match flow, kaiju, hits / city) -> port/core/Modes/Sentai/SentaiRules*.cs,
// against golden/sentai_rules (tools/port_export/sentai_rules.gd).
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Modes.Sentai;
using SmuckoDome.Core.Tests.Harness;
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
    }
}
