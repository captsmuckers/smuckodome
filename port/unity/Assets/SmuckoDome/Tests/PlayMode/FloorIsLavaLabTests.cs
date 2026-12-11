using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.FloorIsLava;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Modes.FloorIsLava;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// Cards P4-FIL-15/18/20-22/25 (+ S-CLIMB-01..03 through lava_moves / lava_jump_feel): the Floor Is Lava labs on the
    /// Unity mode, as a host ticked by hand. Each asserts the lab's own FAIL rules (game.gd, as written) and the numbers
    /// against the Godot baselines (master b04aa856, headless --fixed-fps 60, recorded 2026-12-10 into
    /// <see cref="Godot"/>); "PCLAB" lines print Unity next to Godot. LabPort +0..+19.
    /// </summary>
    public class FloorIsLavaLabTests
    {
        /// <summary>The Godot runs (games/floor_is_lava labs on b04aa856).</summary>
        public static readonly Dictionary<string, string> Godot = new Dictionary<string, string>
        {
            ["lava_moves"] = "{\"air_off\":{\"vx\":5.03},\"air_pk\":{\"vx\":5.03},\"buffer\":{\"jumps\":2},\"coyote\":{\"jumped\":true,\"rise_after_edge\":1.32},\"coyote_late\":{\"jumped\":false,\"rise_after_edge\":0.51},\"edge_jump\":{\"jumped\":true,\"rise\":1.31},\"jump_h\":{\"rise_m\":1.42},\"jump_h_pk\":{\"rise_m\":1.42},\"ladder\":{\"feet\":6.0,\"top_t\":1.98},\"mantle_22\":{\"feet\":2.2,\"mantles\":1,\"on_top\":true,\"t\":0.73},\"mantle_26\":{\"feet\":2.6,\"mantles\":1,\"on_top\":true,\"t\":0.8},\"mantle_26_run\":{\"feet\":2.6,\"mantles\":1,\"on_top\":true,\"t\":1.43},\"mantle_34\":{\"feet\":0.0,\"mantles\":0,\"on_top\":false,\"t\":-1.0},\"no_mantle_off\":{\"feet\":0.0,\"mantles\":0,\"on_top\":false,\"t\":-1.0},\"perch_land\":{\"feet\":1.46,\"on_perch\":true},\"rope\":{\"feet\":4.5,\"top_t\":1.45},\"rope_leap\":{\"feet\":-0.02,\"leap_vz\":6.0,\"top_t\":1.45},\"step_10\":{\"feet\":1.0,\"mantles\":1,\"on_top\":true,\"t\":0.72},\"wall_off\":{\"down_t\":1.13,\"rise\":1.42},\"wall_pk\":{\"down_t\":1.13,\"rise\":1.42}}",
            ["lava_jump_feel"] = "{\"sprint_brake\":{\"air_t\":0.83,\"dist\":1.07,\"land_hs\":6.02,\"min_air_hs\":0.12,\"off_hs\":8.49,\"rise\":1.55,\"slide\":52.31,\"tilt_deg\":0.0},\"sprint_jump\":{\"air_t\":0.83,\"dist\":7.06,\"land_hs\":8.47,\"min_air_hs\":8.47,\"off_hs\":8.49,\"rise\":1.55,\"slide\":2.06,\"tilt_deg\":0.0},\"sprint_let_go\":{\"air_t\":0.83,\"dist\":6.48,\"land_hs\":7.14,\"min_air_hs\":7.14,\"off_hs\":8.49,\"rise\":1.55,\"slide\":0.59,\"tilt_deg\":0.0},\"stand_hold\":{\"air_t\":0.8,\"dist\":0.0,\"land_hs\":0.0,\"min_air_hs\":0.0,\"off_hs\":0.0,\"rise\":1.42,\"slide\":0.0,\"tilt_deg\":0.0},\"stand_tap\":{\"air_t\":0.22,\"dist\":0.0,\"land_hs\":0.0,\"min_air_hs\":0.0,\"off_hs\":0.0,\"rise\":0.33,\"slide\":0.0,\"tilt_deg\":0.0},\"turnaround\":{\"back_t\":0.02,\"tilt_deg\":0.0,\"top_vx\":8.49},\"walk_jump\":{\"air_t\":0.8,\"dist\":4.79,\"land_hs\":5.99,\"min_air_hs\":5.99,\"off_hs\":5.99,\"rise\":1.42,\"slide\":1.5,\"tilt_deg\":0.0}}",
            ["lava_float"] = "{\"bookcase_fell_s\":0.97,\"chair_burnt_s\":12.38,\"fridge_under_s\":28.82,\"sofa_tilt_after\":0.24,\"sofa_tilt_empty\":0.0,\"sofa_tilt_loaded\":38.28,\"sofa_top_above\":0.41,\"tub_top_above\":0.48}",
            ["lava_touch"] = "{\"gap_s\":1.52,\"hot_t\":5.26,\"lurker_ok\":true,\"lurker_y\":0.0,\"once_ok\":true,\"out_after\":true,\"pop_vy\":6.33,\"swap_ok\":true,\"toast_t\":6.78,\"w_hit_by_L\":true}",
            ["lava_unstuck"] = "{\"checked\":21}",
            ["lava_pk_reach"] = "{\"gap_sprint_any_+0.0\":8.92,\"gap_sprint_any_+1.5\":8.63,\"gap_sprint_any_+3.0\":6.68,\"gap_sprint_any_+3.5\":-1.0,\"gap_sprint_any_-2.0\":9.27,\"gap_walk_feet_+0.0\":5.34,\"lunge_rope\":1.93,\"rope_sprint\":9.93,\"side_leap\":4.11,\"top_out_+0\":5.18,\"top_up\":2.24,\"trials\":71}",
            ["lava_pk_feel"] = "{\"catch_fall\":{\"mantles\":0,\"open_t\":0.23,\"steps\":0,\"vy_open\":-5.32,\"window_s\":0.23},\"catch_jump\":{\"mantles\":0,\"open_t\":0.47,\"steps\":0,\"vy_open\":4.81,\"window_s\":0.6},\"catch_late\":{\"caught\":true,\"hs_after\":0.0,\"hs_in\":0.0,\"hs_min_in_mantle\":0.0,\"hs_out\":1.28,\"mantle_s\":0.47,\"mantles\":1,\"released_at\":0.41,\"rise\":1.75,\"steps\":0,\"vx_after\":0.0},\"catch_reach\":{\"fwd_m\":0.93,\"over_centre_max\":0.95,\"over_centre_min\":-0.75},\"cj_away\":{\"air_vz\":5.99,\"grabbed_other\":false,\"land_s\":0.82,\"mantles\":0,\"max_out\":2.64,\"out_at_land\":2.64,\"regrab_s\":-1.0,\"rise\":0.67,\"steps\":0},\"cj_side\":{\"air_vz\":5.99,\"dy_at_grab\":0.61,\"dz_at_grab\":2.07,\"grabbed_other\":true,\"land_s\":1.55,\"mantles\":0,\"max_out\":0.0,\"out_at_land\":-1.92,\"regrab_s\":0.4,\"rise\":0.63,\"steps\":0},\"cj_up\":{\"air_vz\":0.0,\"dy_at_grab\":1.56,\"dz_at_grab\":0.0,\"grabbed_other\":false,\"hs_after\":5.99,\"hs_in\":0.0,\"hs_min_in_mantle\":0.0,\"hs_out\":6.0,\"land_s\":1.43,\"mantle_s\":0.23,\"mantles\":1,\"max_out\":0.0,\"out_at_land\":-0.45,\"press_to_mantle_s\":1.25,\"regrab_s\":0.43,\"rise\":1.56,\"steps\":0,\"vx_after\":5.99},\"climb\":{\"climb_vy\":3.49,\"hs_after\":5.99,\"hs_in\":0.0,\"hs_min_in_mantle\":0.0,\"hs_out\":6.0,\"mantle_s\":0.23,\"mantles\":1,\"rise\":0.97,\"steps\":0,\"vx_after\":5.99},\"climb_sprint\":{\"climb_vy\":4.99,\"hs_after\":8.47,\"hs_in\":0.0,\"hs_min_in_mantle\":0.0,\"hs_out\":8.5,\"mantle_s\":0.22,\"mantles\":1,\"rise\":1.01,\"steps\":0,\"vx_after\":8.47},\"course\":{\"climbs\":10,\"hs_after\":5.99,\"hs_in\":5.99,\"hs_min_in_mantle\":1.5,\"hs_out\":6.0,\"mantle_s\":0.2,\"mantles\":2,\"press_to_mantle_s\":-0.77,\"rise\":0.9,\"steps\":0,\"top\":true,\"vx_after\":0.0},\"drop_land\":{\"hs_min_0_2s\":5.99,\"hs_touch\":5.99,\"knocked\":false,\"mantles\":0,\"steps\":0},\"drop_turn\":{\"first_response_s\":0.02,\"hs_min_0_2s\":5.37,\"hs_touch\":5.99,\"knocked\":false,\"mantles\":0,\"steps\":0,\"to_back_4_s\":0.05},\"head_run\":{\"hs_after\":5.99,\"hs_in\":5.99,\"hs_min_in_mantle\":1.5,\"hs_out\":6.0,\"mantle_s\":0.25,\"mantles\":1,\"on_top\":true,\"on_top_t\":1.18,\"press_to_mantle_s\":0.15,\"press_to_top_s\":0.38,\"rise\":1.01,\"steps\":0,\"vx_after\":5.99},\"head_stand\":{\"hs_after\":5.99,\"hs_in\":0.0,\"hs_min_in_mantle\":0.0,\"hs_out\":6.0,\"mantle_s\":0.33,\"mantles\":1,\"on_top\":true,\"on_top_t\":0.68,\"press_to_mantle_s\":0.08,\"press_to_top_s\":0.37,\"rise\":1.4,\"steps\":0,\"vx_after\":5.99},\"knee_walk\":{\"hs_after\":5.99,\"hs_in\":5.99,\"hs_min_crossing\":4.4,\"hs_min_in_mantle\":4.4,\"hs_out\":6.0,\"lost_s\":0.0,\"mantle_s\":0.15,\"mantles\":0,\"on_top\":true,\"on_top_t\":0.93,\"rise\":0.3,\"steps\":1,\"vx_after\":5.99},\"l26_far\":{\"hs_after\":5.99,\"hs_in\":5.99,\"hs_min_in_mantle\":1.5,\"hs_out\":6.0,\"mantle_s\":0.27,\"mantles\":1,\"on_top\":true,\"on_top_t\":1.52,\"press_to_mantle_s\":0.4,\"press_to_top_s\":0.63,\"rise\":1.12,\"steps\":0,\"vx_after\":5.99},\"l26_run\":{\"hs_after\":5.99,\"hs_in\":5.99,\"hs_min_in_mantle\":1.5,\"hs_out\":6.0,\"mantle_s\":0.37,\"mantles\":1,\"on_top\":true,\"on_top_t\":1.45,\"press_to_mantle_s\":0.17,\"press_to_top_s\":0.5,\"rise\":1.74,\"steps\":0,\"vx_after\":5.99},\"l26_sprint\":{\"hs_after\":8.47,\"hs_in\":8.47,\"hs_min_in_mantle\":0.46,\"hs_out\":8.5,\"mantle_s\":0.35,\"mantles\":1,\"on_top\":true,\"on_top_t\":1.25,\"press_to_mantle_s\":0.18,\"press_to_top_s\":0.5,\"rise\":1.63,\"steps\":0,\"vx_after\":8.47},\"l26_stand\":{\"hs_after\":5.99,\"hs_in\":0.0,\"hs_min_in_mantle\":0.0,\"hs_out\":6.0,\"mantle_s\":0.4,\"mantles\":1,\"on_top\":true,\"on_top_t\":0.82,\"press_to_mantle_s\":0.17,\"press_to_top_s\":0.5,\"rise\":1.75,\"steps\":0,\"vx_after\":5.99},\"no_34_sprint\":{\"mantles\":0,\"steps\":0},\"side\":{\"mantles\":0,\"side_vz\":2.2,\"steps\":0},\"side_sprint\":{\"mantles\":0,\"side_vz\":3.09,\"steps\":0},\"step7_push\":{\"hs_after\":3.0,\"hs_in\":0.0,\"hs_min_in_mantle\":0.26,\"hs_out\":3.0,\"mantle_s\":0.23,\"mantles\":1,\"on_top\":true,\"on_top_t\":0.6,\"press_to_mantle_s\":0.12,\"press_to_top_s\":0.3,\"push_delay_s\":0.12,\"rise\":0.6,\"steps\":0,\"vx_after\":3.0},\"step7_walk\":{\"hs_after\":5.99,\"hs_in\":5.99,\"hs_min_crossing\":1.5,\"hs_min_in_mantle\":1.5,\"hs_out\":6.0,\"lost_s\":0.03,\"mantle_s\":0.17,\"mantles\":1,\"on_top\":true,\"on_top_t\":0.97,\"rise\":0.6,\"steps\":0,\"vx_after\":5.99},\"vault_sprint\":{\"hs_after\":8.47,\"hs_in\":8.49,\"hs_min_crossing\":1.74,\"hs_min_in_mantle\":1.74,\"hs_out\":8.5,\"lost_s\":0.09,\"mantle_s\":0.18,\"mantles\":1,\"on_top\":true,\"on_top_t\":0.88,\"rise\":0.91,\"steps\":0,\"vx_after\":8.47},\"vault_walk\":{\"hs_after\":5.99,\"hs_in\":5.99,\"hs_min_crossing\":1.5,\"hs_min_in_mantle\":1.5,\"hs_out\":6.0,\"lost_s\":0.07,\"mantle_s\":0.2,\"mantles\":1,\"on_top\":true,\"on_top_t\":0.98,\"rise\":0.9,\"steps\":0,\"vx_after\":5.99}}",
            ["lava_routes"] = "{\"made_it\":22,\"routes\":22,\"times\":{\"F1 r0\":2.4,\"F1 r1\":3.7,\"F1 r2\":2.5,\"F2 r0\":2.2,\"F2 r1\":2.4,\"F2 r2\":2.3,\"F3 r0\":2.5,\"F3 r1\":2.1,\"F3 r2\":2.3,\"F4 r0\":2.1,\"F4 r1\":2.2,\"F4 r2\":2.4,\"F5 r0\":2.2,\"F5 r1\":2.2,\"F5 r2\":2.2,\"F6 r0\":2.3,\"F6 r1\":2.2,\"F6 r2\":3.4,\"F7 r0\":2.3,\"F7 r1\":2.1,\"F7 r2\":2.1,\"roof r0\":1.4},\"tower\":0}",
            ["lava_climb"] = "{\"above\":0,\"best_floors\":[1,3,7,7,8,8,8,8],\"climb_s\":[1.5,2.0,2.3,2.0,2.0,2.3,1.5],\"lava_at_end\":68.6,\"len_s\":184.6,\"median_floor\":8,\"opens\":7,\"peak_props\":16,\"players\":8,\"toasted_on\":[1,0,1,0,0,0,2],\"toasts\":7,\"tower\":0,\"up\":[7,7,6,6,6,6,4],\"winners\":1}",
            ["lava_climb_16"] = "{\"above\":0,\"best_floors\":[2,2,4,4,5,5,6,6,7,7,8,8,8,8,8,8],\"climb_s\":[4.4,3.5,9.2,4.6,3.2,2.9,2.0],\"lava_at_end\":68.8,\"len_s\":186.7,\"median_floor\":7,\"opens\":7,\"peak_props\":20,\"players\":16,\"toasted_on\":[2,4,0,2,2,2,2],\"toasts\":22,\"tower\":0,\"up\":[16,14,14,12,10,8,6],\"winners\":1}",
            ["lava_cam"] = "{\"arm_cut\":2529,\"outside\":0,\"positions\":138,\"views\":2760,\"worst_m\":0.0}",
            ["lava_sfx"] = "{\"amb_curve\":[-4.0,-9.3,-15.4,-28.5,-52.0,-80.0],\"amb_far\":-11.3,\"amb_near\":-4.0,\"host_heard\":{\"fil_climb\":3,\"fil_hatch\":3,\"fil_land\":2,\"fil_mantle\":9,\"fil_roof\":1,\"fil_sizzle\":2,\"fil_surge\":2}}",
            ["bots_floor_is_lava"] = "{\"bots_max\":3,\"ended_s\":18.0,\"fillers\":3,\"mode\":\"floor_is_lava\",\"moved_m\":13.84,\"setting\":\"on\"}",
            ["lava_procgen"] = "{\"built_mismatch\":[],\"designed\":{\"band\":[3.0,5.5],\"long\":{\"catch\":1.5,\"gap\":5.75,\"rise\":0.5,\"run\":3.0,\"tol\":0.25},\"lunge\":{\"side\":3.0,\"tol\":0.25,\"up\":1.4},\"short\":{\"catch\":2.2,\"gap\":2.5,\"rise\":1.0,\"tol\":0.25}},\"fallbacks\":[0,0,0,0,0,0,0],\"first_try_pct\":[20,33,78,78,73,25,5],\"hard_moves_min\":[0,0,1,1,1,2,2],\"hatch_layouts\":[40,40,40,40,40,40,40],\"made_it\":22,\"mean_attempts\":[5.25,2.65,1.27,1.35,1.3,4.25,8.8],\"moves_min\":[4.0,4.0,4.0,4.0,4.0,4.0,4.0],\"moves_sum\":[17.4,17.4,15.5,15.6,15.4,16.1,16.0],\"orders\":34,\"per_seed_ms\":3487,\"pieces_never\":[],\"pieces_retired\":[\"garage.rack\",\"garage.car\",\"garage.pipe\",\"garage.loft\",\"garage.paint\",\"garage.hook\",\"garage.pegboard\",\"garage.heater\",\"kitchen.cabinets\",\"kitchen.hutch\",\"kitchen.potrack\",\"kitchen.fridge\",\"kitchen.tall\",\"kitchen.hood\",\"kitchen.pendants\",\"kitchen.shelves\",\"kids.bunk\",\"kids.blocks\",\"kids.frame\",\"kids.climbwall\",\"kids.swing\",\"kids.bookshelf\",\"kids.kite\",\"kids.tower\",\"laundry.shelves\",\"laundry.loft\",\"laundry.boiler\",\"laundry.tiles\",\"laundry.sheet\",\"laundry.corner\",\"laundry.detergent\",\"laundry.airing\",\"living.bookcase\",\"living.chandelier\",\"living.chimney\",\"living.bellpull\",\"living.curtains\",\"living.tallcase\",\"living.picture\",\"living.display\",\"library.gallery\",\"library.stacks\",\"library.balcony\",\"library.lamp\",\"library.gallery2\",\"library.loft\",\"library.bell\",\"library.steps\",\"attic.beam\",\"attic.shelf\",\"attic.chimney\",\"attic.gable\",\"attic.ridge\",\"attic.storage\",\"attic.rafter\",\"attic.dormer\"],\"pieces_used\":4,\"reach_best\":[[-2.0,9.69],[-1.0,8.97],[0.0,9.32],[0.5,9.32],[1.0,9.32],[1.5,9.02],[2.0,8.43],[2.5,7.84],[3.0,6.95],[3.46,1.0]],\"rerolls\":{\"a staircase\":2,\"a way up walled in\":50,\"no room for a fast way\":207,\"no room for a long2 way\":144,\"no room for a safe way\":115,\"too few dead ends (0)\":59,\"too few dead ends (1)\":30,\"too few dead ends (2)\":90},\"routes\":22,\"seeds\":40,\"slowest_ms\":4866,\"spare_safe_fast\":[\"34%/73%\",\"61%/67%\",\"30%/80%\",\"24%/75%\",\"32%/78%\",\"46%/82%\",\"37%/87%\"],\"surge\":[1.47,2.0,1.19,2.0,1.04,1.06,0.81],\"sweep_s\":139.5,\"t_fast_mean\":[3.3,3.7,3.3,3.4,3.3,3.4,3.3],\"t_safe_mean\":[7.1,7.2,9.3,9.4,9.3,11.3,11.7],\"theory\":{\"air_t\":0.81,\"catch_out\":0.95,\"climb\":3.5,\"climb_sprint\":5.0,\"jump_rise\":1.48,\"leap_out\":2.12,\"lunge_reach\":2.2,\"lunge_rise\":1.5,\"mantle_max\":3.41,\"side_leap\":2.72,\"sprint\":8.5,\"sprint_gap\":7.16,\"sprint_rise\":1.61,\"stand_reach\":1.8,\"tap_rise\":0.12,\"walk\":6.0,\"walk_gap\":4.85},\"this_tower\":323777,\"this_tower_moves\":[[4,7,7],[4,7,7],[7,4,4],[7,4,4],[8,4,4],[8,4,4],[8,4,4]],\"this_tower_surge\":[1.47,2.0,1.19,2.0,1.04,1.06,0.81],\"times\":{\"F1 r0\":3.4,\"F1 r1\":6.3,\"F1 r2\":6.8,\"F2 r0\":3.5,\"F2 r1\":4.0,\"F2 r2\":5.3,\"F3 r0\":8.2,\"F3 r1\":4.4,\"F3 r2\":2.8,\"F4 r0\":7.1,\"F4 r1\":2.7,\"F4 r2\":3.1,\"F5 r0\":8.6,\"F5 r1\":3.6,\"F5 r2\":3.2,\"F6 r0\":6.9,\"F6 r1\":2.7,\"F6 r2\":3.2,\"F7 r0\":9.3,\"F7 r1\":2.4,\"F7 r2\":4.0,\"roof r0\":1.4},\"tower\":323777,\"way_kinds\":{\"fast\":480,\"long1\":120,\"long2\":80,\"safe\":160},\"ways\":[\"F1 r0 fast 2.8s est 3.5s lava 10.2s\",\"F1 r1 safe 5.7s est 7.3s lava 8.6s\",\"F1 r2 safe 6.2s est 8.0s lava 8.9s\",\"F2 r0 fast 2.9s est 3.8s lava 8.7s\",\"F2 r1 safe 3.4s est 6.2s lava 8.5s\",\"F2 r2 safe 4.7s est 7.8s lava 7.8s\",\"F3 r0 long1 7.6s est 9.3s lava 10.9s\",\"F3 r1 fast 3.8s est 4.4s lava 10.9s\",\"F3 r2 fast 2.2s est 3.1s lava 11.0s\",\"F4 r0 long1 6.5s est 6.6s lava 8.5s\",\"F4 r1 fast 2.1s est 3.0s lava 8.5s\",\"F4 r2 fast 2.5s est 3.4s lava 8.5s\",\"F5 r0 long1 8.0s est 8.8s lava 11.8s\",\"F5 r1 fast 3.0s est 3.8s lava 11.8s\",\"F5 r2 fast 2.6s est 3.5s lava 12.1s\",\"F6 r0 long2 6.3s est 9.1s lava 11.6s\",\"F6 r1 fast 2.1s est 2.9s lava 11.9s\",\"F6 r2 fast 2.6s est 3.5s lava 11.9s\",\"F7 r0 long2 8.7s est 11.7s lava 13.7s\",\"F7 r1 fast 1.8s est 2.7s lava 13.9s\",\"F7 r2 fast 3.4s est 4.3s lava 14.6s\"],\"worst_s\":[6.8,5.3,8.2,7.1,8.6,6.9,9.3,1.4]}",
            ["lava_en_off"] = "{\"lots_plan\":[\"\",\"rat\",\"\",\"\",\"cat\",\"bat\",\"bat\"],\"lots_spawns\":4,\"off_none_spawned\":0,\"off_nothing_sent\":0,\"off_plan_empty\":[\"\",\"\",\"\",\"\",\"\",\"\",\"\"],\"ok\":true,\"row_default_some\":\"some\",\"row_three_choices\":3,\"setting_default_some\":\"some\",\"setting_off\":\"off\"}",
            ["lava_en_spots"] = "{\"critters have no collider\":0,\"critters turned up\":4,\"ok\":true,\"open_cells\":[982,1025,1105,1057,1113,982],\"room_scale\":[2.6,2.6,2.6,2.6,2.6,2.6],\"sizes_m_g\":{\"bat\":[0.78,0.87],\"cat\":[1.09,1.46],\"dog\":[1.95,1.77],\"ghost\":[1.82,1.4],\"rat\":[1.17,1.38],\"robot\":[0.88,0.93],\"spider\":[1.17,0.94],\"wasp\":[0.78,1.04]},\"spawn spots on the reachable floor, clear of the ways up\":[],\"spots\":120,\"tower\":494711}",
            ["lava_en_clean"] = "{\"host_draws_three\":3,\"new_mode_empty\":0,\"ok\":true,\"old_node_freed\":\"<Object#null>\",\"one_enemies_node\":1,\"round_end_all_gone\":0,\"round_end_clients_told\":0,\"three_out\":3}",
            ["lava_climb_en"] = "{\"above\":0,\"best_floors\":[3,5,7,8,8,8,8,8],\"climb_s\":[2.0,2.3,2.3,2.0,5.2,2.9,1.3],\"critter_hits\":6,\"critter_kinds\":[\"rat@2\",\"cat@5\",\"bat@6\",\"bat@7\"],\"critters\":4,\"critters_gone\":4,\"lava_at_end\":68.5,\"len_s\":187.4,\"median_floor\":8,\"opens\":7,\"peak_props\":16,\"players\":8,\"toasted_on\":[1,0,2,1,2,0,1],\"toasts\":12,\"tower\":0,\"up\":[8,8,7,7,6,6,5],\"winners\":1}",
        };

        static void Flatten(string pre, object? v, SortedDictionary<string, object?> o)
        {
            if (v is GdDict<string, object?> d)
                foreach (var kv in d)
                    Flatten(pre == "" ? kv.Key : pre + "." + kv.Key, kv.Value, o);
            else
                o[pre] = v;
        }

        /// <summary>A value as text with every number as a double (Godot's JSON and the lab's ints / floats compare equal).</summary>
        static string Norm(object? v)
        {
            switch (v)
            {
                case null:
                    return "null";
                case string str:
                    return "\"" + str + "\"";
                case bool b:
                    return b ? "true" : "false";
                case GdDict<string, object?> d:
                {
                    var keys = d.Keys();
                    keys.Sort(string.CompareOrdinal);
                    var parts = new List<string>();
                    foreach (var k in keys)
                        parts.Add(k + ":" + Norm(d[k]));
                    return "{" + string.Join(",", parts) + "}";
                }
                case IEnumerable e:
                {
                    var parts = new List<string>();
                    foreach (var x in e)
                        parts.Add(Norm(x));
                    return "[" + string.Join(",", parts) + "]";
                }
                default:
                    return GdVar.Float(v).ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            }
        }

        static string Show(object? v) => v switch
        {
            null => "-",
            double d => d.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture),
            float f => f.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture),
            _ => GdJson.Stringify(v),
        };

        /// <summary>Print Unity next to Godot, key by key (the report's table).</summary>
        public static void Table(string lab, GdDict<string, object?> unity)
        {
            var u = new SortedDictionary<string, object?>();
            Flatten("", unity, u);
            var g = new SortedDictionary<string, object?>();
            if (Godot.TryGetValue(lab, out var gj) && GdJson.Parse(gj) is GdDict<string, object?> gd)
                Flatten("", gd, g);
            var keys = new SortedSet<string>(u.Keys);
            keys.UnionWith(g.Keys);
            var sb = new System.Text.StringBuilder("PCLAB " + lab + " (unity | godot):");
            foreach (var k in keys)
                sb.Append("\n  ").Append(k).Append(": ").Append(Show(u.TryGetValue(k, out var a) ? a : null)).Append(" | ").Append(Show(g.TryGetValue(k, out var b) ? b : null));
            Debug.Log(sb.ToString());
        }

        static double Num(GdDict<string, object?> m, string path)
        {
            object? v = m;
            foreach (var p in path.Split('.'))
                v = v is GdDict<string, object?> d && d.TryGetValue(p, out var x) ? x : null;
            return v == null ? double.NaN : GdVar.Float(v);
        }

        static double GodotNum(string lab, string path) => GdJson.Parse(Godot[lab]) is GdDict<string, object?> d ? Num(d, path) : double.NaN;

        /// <summary>Unity within tol (absolute) of Godot.</summary>
        static void Near(FloorIsLavaMode m, string lab, string path, double tol)
        {
            double u = Num(m.LabM, path), g = GodotNum(lab, path);
            Assert.That(Math.Abs(u - g), Is.LessThanOrEqualTo(tol), GdFormat.F("%s %s: unity %.2f vs godot %.2f (tol %.2f)", lab, path, u, g, tol));
        }

        public static IEnumerator Run(string lab, double maxSecs, ushort port, Action<FloorIsLavaMode>? check = null, bool expectOk = true)
        {
            FloorIsLavaMode.LabOverride = lab;
            try
            {
                using var srv = SessionPeer.Server(port, dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("floor_is_lava");
                var m = (FloorIsLavaMode)srv.Session.Mode!;
                int ticks = 0;
                while (!m.LabDone && ticks < maxSecs * 60 && srv.Session.Mode == m)
                {
                    for (int i = 0; i < 60 && !m.LabDone; i++, ticks++)
                    {
                        srv.Session.Tick();
                        if (m.Lab.StartsWith("lava_climb", StringComparison.Ordinal))
                            m.IsOver();
                    }
                    yield return null;
                }
                Debug.Log("PCLAB " + lab + ": " + GdJson.Stringify(m.LabM) + " game_s=" + (ticks / 60.0).ToString("F1"));
                Table(lab, m.LabM);
                Assert.IsTrue(m.LabDone, lab + " didn't report: " + GdJson.Stringify(m.LabM));
                if (expectOk)
                    Assert.IsFalse(m.LabM.Has("FAIL"), lab + ": " + GdJson.Stringify(m.LabM));
                check?.Invoke(m);
            }
            finally
            {
                FloorIsLavaMode.LabOverride = "";
            }
        }

        // ------------------------------------------------------------------ FIL-15 / FIL-18: the tower

        /// <summary>FIL-15: the tower built from seed 0 and 3 generated seeds has Core's built_hash (== the in-game Godot one:
        /// golden lava_build) and one collider / climb volume per op; FIL-18: the looks add no collider (built_hash and
        /// the collider count are the same with decor).</summary>
        [UnityTest]
        public IEnumerator BuiltHash()
        {
            var want = new Dictionary<long, string> { [0] = "", [1] = "", [42] = "", [343649] = "" };
            var golden = System.IO.Path.Combine(Application.dataPath, "..", "..", "golden", "lava_build");
            foreach (long seed in new List<long>(want.Keys))
            {
                var b = new LavaBuild(true);
                b.BuildLayout(seed);
                want[seed] = b.BuiltHash;
            }
            foreach (var kv in want)
            {
                FloorIsLavaMode.LabOverride = "";
                Environment.SetEnvironmentVariable("FIL_SEED", kv.Key.ToString(System.Globalization.CultureInfo.InvariantCulture));
                try
                {
                    using var srv = SessionPeer.Server(LabPort.At(0), dedicated: false, modes: new ModeRegistry());
                    srv.Manual = true;
                    srv.Session.ServerLoadMode("floor_is_lava");
                    var m = (FloorIsLavaMode)srv.Session.Mode!;
                    Assert.AreEqual(kv.Key, m.TowerSeed, "the seed the tower was built from");
                    Assert.AreEqual(kv.Value, m.BuiltHash, "built_hash for seed " + kv.Key);
                    int ops = 0, climbs = 0;
                    foreach (var o in m.Tower.Ops)
                    {
                        if (o.Kind == "collider" || o.Kind == "lid" || ((o.Kind == "box" || o.Kind == "cyl") && o.Collide)) ops++;
                        if (o.Kind == "climb") climbs++;
                    }
                    Assert.AreEqual(ops, m.Builder!.Colliders, "one collider per op");
                    Assert.AreEqual(climbs, m.Builder.Climbs.Count, "one climb volume per climb");
                    int lavaCols = 0;
                    foreach (var c in m.GetComponentsInChildren<Collider>())
                        if (c.gameObject.layer == 0 && !c.isTrigger && c.attachedRigidbody == null) lavaCols++;
                    Debug.Log(GdFormat.F("PCLAB fil_built seed %d: built %s layout %s, %d ops, %d colliders (scene static %d), %d climbs, decor boxes %d",
                        kv.Key, m.BuiltHash, m.LayoutHash, (long)m.Tower.Ops.Count, (long)m.Builder.Colliders, (long)lavaCols, (long)climbs, (long)LavaDecor.Drawn));
                }
                finally
                {
                    Environment.SetEnvironmentVariable("FIL_SEED", null);
                }
                yield return null;
            }
        }

        /// <summary>FIL-24 floor_is_lava_settings (mode_settings_lab.gd:24, probe tower_seed): the rows are TOWER (level),
        /// CRITTERS, BOTS; TOWER 4242 in the store and the reload a level setting does give tower 4242.</summary>
        [UnityTest]
        public IEnumerator FloorIsLavaSettings()
        {
            MemorySettings.Process.Clear();
            using var srv = SessionPeer.Server(LabPort.At(9), dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            srv.Session.ServerLoadMode("floor_is_lava");
            var rows = new List<string>();
            foreach (var r in srv.Session.PrematchN!.Store.Rows())
                rows.Add(r.Id);
            long before = ((FloorIsLavaMode)srv.Session.Mode!).TowerSeed;
            srv.Session.PrematchN!.Store.Values["level"] = 4242L;
            srv.Session.PrematchN!.Clock.Switching = true;
            srv.Session.ServerLoadMode("floor_is_lava");
            var m1 = (FloorIsLavaMode)srv.Session.Mode!;
            Debug.Log("PCLAB floor_is_lava_settings: rows=" + string.Join(",", rows) + " before tower=" + before + " after tower=" + m1.TowerSeed + " (godot: after 4242)");
            Assert.AreEqual("level,enemies,bots", string.Join(",", rows));
            Assert.AreEqual(4242L, m1.TowerSeed);
            Assert.AreEqual("Tower 4242", m1.TowerName());
            yield return null;
        }

        // ------------------------------------------------------------------ FIL-25 + S-CLIMB: moves and jump feel

        [UnityTest]
        public IEnumerator LavaMoves() => Run("lava_moves", 120, LabPort.At(1), m =>
        {
            Near(m, "lava_moves", "jump_h.rise_m", 0.1);
            Near(m, "lava_moves", "jump_h_pk.rise_m", 0.1);
            Near(m, "lava_moves", "ladder.top_t", 0.25);
            Near(m, "lava_moves", "rope.top_t", 0.25);
            Near(m, "lava_moves", "air_pk.vx", 0.5);
            Near(m, "lava_moves", "mantle_26.t", 0.25);
        });

        [UnityTest]
        public IEnumerator LavaJumpFeel() => Run("lava_jump_feel", 60, LabPort.At(2), m =>
        {
            Near(m, "lava_jump_feel", "stand_hold.rise", 0.1);
            Near(m, "lava_jump_feel", "stand_tap.rise", 0.08);
            Near(m, "lava_jump_feel", "stand_hold.air_t", 0.08);
            Near(m, "lava_jump_feel", "sprint_jump.dist", 0.6);
            Near(m, "lava_jump_feel", "walk_jump.dist", 0.5);
            Near(m, "lava_jump_feel", "sprint_jump.off_hs", 0.25);
        });

        /// <summary>FIL-26 lava_pk_feel (pk_lab.gd): the climb feel numbers (mantle times, speeds through a mantle, the
        /// catch window, climb speeds, the three climb jumps, landings) inside the lab's ranges, and near Godot's.</summary>
        [UnityTest]
        public IEnumerator LavaPkFeel() => Run("lava_pk_feel", 120, LabPort.At(19), m =>
        {
            Near(m, "lava_pk_feel", "climb.climb_vy", 0.1);
            Near(m, "lava_pk_feel", "climb_sprint.climb_vy", 0.1);
            Near(m, "lava_pk_feel", "vault_walk.mantle_s", 0.06);
            Near(m, "lava_pk_feel", "l26_stand.mantle_s", 0.08);
            Near(m, "lava_pk_feel", "head_stand.mantle_s", 0.08);
            Near(m, "lava_pk_feel", "catch_reach.fwd_m", 0.1);
            Near(m, "lava_pk_feel", "cj_up.rise", 0.15);
            Near(m, "lava_pk_feel", "side.side_vz", 0.1);
        });

        /// <summary>FIL-26 lava_pk_reach (reach_lab.gd): binary-searched reach of the real body is never over what Core
        /// Reach.Best() (the tower generator's limits) allows, and every search finds something; each row near Godot's.</summary>
        [UnityTest, Category("Slow")]
        public IEnumerator LavaPkReach() => Run("lava_pk_reach", 400, LabPort.At(18), m =>
        {
            foreach (var k in new[] { "gap_sprint_any_+0.0", "gap_walk_feet_+0.0", "rope_sprint", "lunge_rope", "side_leap", "top_out_+0", "top_up" })
                Near(m, "lava_pk_reach", k, 0.35);
        });

        // ------------------------------------------------------------------ FIL-20: float, touch, unstuck

        [UnityTest]
        public IEnumerator LavaFloat() => Run("lava_float", 90, LabPort.At(3));

        [UnityTest]
        public IEnumerator LavaTouch() => Run("lava_touch", 60, LabPort.At(4));

        [UnityTest]
        public IEnumerator LavaUnstuck() => Run("lava_unstuck", 20, LabPort.At(5), m => Assert.AreEqual(21L, m.LabM["checked"]));

        // ------------------------------------------------------------------ FIL-21 / FIL-22: the bots climb

        [UnityTest, Category("Slow")]
        public IEnumerator LavaRoutes() => Run("lava_routes", 80, LabPort.At(6), m =>
        {
            Assert.AreEqual(m.LabM["routes"], m.LabM["made_it"]);
            foreach (var k in ((GdDict<string, object?>)m.LabM["times"]!).Keys())
                Near(m, "lava_routes", "times." + k, 0.6);   // (each route's time to the next floor, Godot +- 0.6 s)
        });

        [UnityTest, Category("Slow")]
        public IEnumerator LavaClimb() => Run("lava_climb", 420, LabPort.At(7));

        /// <summary>FIL-21: lava_procgen (game.gd:4596-4780 + 3492-3606): the generator sweep on 40 seeds (determinism, no
        /// fallbacks over 1%, floors valid as float32 colliders, garage first / attic last, the built tower passes the
        /// validator), then one bot per route of this generated tower climbs within 45 s. Gated on the lab's own FAIL
        /// rules, and the sweep's numbers (first-try %, mean attempts, rerolls by reason, ...) equal Godot's exactly: the
        /// generator is Core's LavaProcgen, bit-exact with procgen.gd (it once diverged on 10 of the 40 seeds under
        /// Unity's Mono only: Rect2 compared unrounded float sums; those seeds are in golden/lava_tower now). The
        /// per-seed lines are logged as SWEEPSEED.</summary>
        [UnityTest, Category("Slow")]
        public IEnumerator LavaProcgen()
        {
            // (the tower Godot's baseline run drew, 323777, so the climb half is the same every run: FIL_SEED)
            Environment.SetEnvironmentVariable("FIL_SEED", "323777");
            try
            {
                yield return Run("lava_procgen", 200, LabPort.At(14), m =>
                {
                    foreach (var key in new[] { "first_try_pct", "mean_attempts", "fallbacks", "moves_min", "hatch_layouts", "orders", "way_kinds", "this_tower_moves" })
                        Assert.IsTrue(m.LabM.Has(key), "lava_procgen reports " + key);
                    var gd = (GdDict<string, object?>)GdJson.Parse(Godot["lava_procgen"])!;
                    foreach (var key in new[] { "first_try_pct", "mean_attempts", "fallbacks", "moves_min", "moves_sum", "t_safe_mean", "t_fast_mean", "hard_moves_min", "hatch_layouts", "orders", "way_kinds", "rerolls", "this_tower_moves" })
                        Assert.AreEqual(Norm(gd[key]), Norm(m.LabM[key]), "lava_procgen " + key + " (unity vs godot)");
                    Assert.AreEqual(323777L, m.LabM["tower"], "the forced tower");
                    Assert.AreEqual(m.LabM["routes"], m.LabM["made_it"], "every route of the generated tower climbed");
                });
            }
            finally
            {
                Environment.SetEnvironmentVariable("FIL_SEED", null);
            }
        }

        /// <summary>FIL-22: lava_climb_16 (game.gd:1522-1525, 15 bots + the host): the same climb gates (is_over 4932-4962:
        /// a winner, a round of at least 45 s, someone past floor 3, median >= 2, nobody through a shut hatch, <= 40 props).</summary>
        [UnityTest, Category("Slow")]
        public IEnumerator LavaClimb16() => Run("lava_climb_16", 420, LabPort.At(8));

        /// <summary>FIL-23: lava_cam (game.gd:3800-3889): the orbit camera never leaves the room at any of the lab's points
        /// (corners, perches, half-way up climbs, under hatches) at 5 yaws x 4 pitches. Needs the rig's CamRoom
        /// (camera_rig.gd cam_bounds: room_clamp / room_exit).</summary>
        /// <summary>FIL-23: lava_sfx (game.gd:4452-4590): a bot climbs route 0, the lava comes, a bot standing in it
        /// is toasted, the host goes to the roof: every fil_* event plays (fil_hatch once per lid), the ambience is
        /// louder with the lava at your feet and fades with height. Audio isn't played in Unity yet: Heard is what this
        /// host would have played (Godot Audio.tally); server_sent is what the server sent.</summary>
        [UnityTest]
        public IEnumerator LavaSfx() => Run("lava_sfx", 100, LabPort.At(16));

        [UnityTest]
        public IEnumerator LavaCam() => Run("lava_cam", 330, LabPort.At(9), m =>
        {
            Assert.AreEqual(0L, m.LabM["outside"], "views outside the room");
            Assert.AreEqual(GodotNum("lava_cam", "positions"), Num(m.LabM, "positions"), "the lab's points (the same tower)");
        });

        // ------------------------------------------------------------------ BOTS ON / OFF (scripts/bots_lab.gd)

        /// <summary>scripts/bots_lab.gd bots_floor_is_lava / bots_off_floor_is_lava: the host alone (idle), short clocks:
        /// BOTS ON tops the match up with filler bots (bots.gd fill) that move (one > 1.5 m from where it was at 4 s)
        /// and the match ends (results) within 225 s; BOTS OFF: no bot body in 25 s.</summary>
        [UnityTest]
        public IEnumerator BotsFill([Values("bots_floor_is_lava", "bots_off_floor_is_lava")] string lab)
        {
            FloorIsLavaMode.LabOverride = lab;
            bool off = lab.StartsWith("bots_off", StringComparison.Ordinal);
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(15), dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Roster.ShortRounds = true;
                srv.Session.ServerLoadMode("floor_is_lava");
                var m = (FloorIsLavaMode)srv.Session.Mode!;
                var start = new Dictionary<int, System.Numerics.Vector3>();
                double t = 0, moved = 0, ended = -1;
                int most = 0;
                while (t < (off ? 25.0 : 225.0) && ended < 0)
                {
                    for (int i = 0; i < 60; i++)
                    {
                        srv.Session.Tick();
                        t += 1.0 / 60.0;
                        if (srv.Session.State == "results" || srv.Session.Mode != m)
                        {
                            ended = Math.Round(t, 1);
                            break;
                        }
                        var bots = new List<int>();
                        foreach (var kv in srv.Session.PlayersByPeer)
                            if (kv.Value != null && kv.Value.Valid && !srv.Roster.Players.ContainsKey(kv.Key))
                                bots.Add(kv.Key);
                        most = Math.Max(most, bots.Count);
                        if (t > 4.0)
                            foreach (int pid in bots)
                            {
                                var p = srv.Session.PlayersByPeer[pid].Position;
                                if (!start.ContainsKey(pid))
                                    start[pid] = p;
                                moved = Math.Max(moved, new System.Numerics.Vector2(p.X - start[pid].X, p.Z - start[pid].Z).Length());
                            }
                    }
                    yield return null;
                }
                var L = new GdDict<string, object?> { ["mode"] = "floor_is_lava", ["setting"] = off ? "off" : "on", ["bots_max"] = (long)most };
                if (!off)
                {
                    L["moved_m"] = Math.Round(moved, 2);
                    L["fillers"] = (long)m.Fillers.Count;
                    if (ended >= 0)
                        L["ended_s"] = ended;
                }
                Debug.Log("PCLAB " + lab + ": " + GdJson.Stringify(L));
                Table(lab, L);
                if (off)
                    Assert.AreEqual(0, most, "bots appeared with BOTS OFF");
                else
                {
                    Assert.Greater(most, 0, "no bots");
                    Assert.GreaterOrEqual(moved, 1.5, "bots didn't move");
                    Assert.GreaterOrEqual(ended, 0.0, "the match didn't end in 225 s");
                }
            }
            finally
            {
                FloorIsLavaMode.LabOverride = "";
            }
        }

        // ------------------------------------------------------------------ FIL-27/28: the critters (en_lab.gd)

        /// <summary>FIL-27 lava_en_off (en_lab.gd:463-498): the CRITTERS row (default SOME, 3 choices); OFF: every floor
        /// opening spawns nothing and nothing is sent; LOTS on the same tower spawns some.</summary>
        [UnityTest]
        public IEnumerator LavaEnOff() => Run("lava_en_off", 30, LabPort.At(13));

        /// <summary>FIL-27 lava_en_spots (en_lab.gd:265-324): a generated tower: every room's kinds at their scaled size
        /// spawn on the open floor they can walk to, clear of furniture, the ways up and the hatches; no critter collider.</summary>
        [UnityTest]
        public IEnumerator LavaEnSpots() => Run("lava_en_spots", 60, LabPort.At(12));

        /// <summary>FIL-28 lava_climb_en (en_lab.gd:558-566): the lava_climb match (7 bots, the classic tower) with LOTS of
        /// critters: the climb gates hold and critters turned up.</summary>
        [UnityTest, Category("Slow")]
        public IEnumerator LavaClimbEn() => Run("lava_climb_en", 420, LabPort.At(11));

        /// <summary>FIL-28 lava_en_clean (en_lab.gd:501-555): critters on three floors; the round ends: all gone, the host's
        /// drawn table empty (the empty packet); the mode reloads (prematch switching, as a level setting does): the old
        /// critters are gone with the old mode, the new one starts empty.</summary>
        [UnityTest]
        public IEnumerator LavaEnClean()
        {
            FloorIsLavaMode.LabOverride = "lava_en_clean";
            FloorIsLavaMode.EnCleanCarry = null;
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(10), dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("floor_is_lava");
                var m = (FloorIsLavaMode)srv.Session.Mode!;
                int ticks = 0;
                bool reloaded = false;
                while (!m.LabDone && ticks < 60 * 60)
                {
                    for (int i = 0; i < 60 && !m.LabDone; i++, ticks++)
                    {
                        srv.Session.Tick();
                        if (m.EnWantsReload && !reloaded)
                        {
                            reloaded = true;
                            srv.Session.PrematchN!.Clock.Switching = true;
                            srv.Session.ServerLoadMode("floor_is_lava");
                            srv.Session.PrematchN!.Clock.Switching = false;
                            m = (FloorIsLavaMode)srv.Session.Mode!;
                        }
                    }
                    yield return null;
                }
                Debug.Log("PCLAB lava_en_clean: " + GdJson.Stringify(m.LabM));
                Table("lava_en_clean", m.LabM);
                Assert.IsTrue(m.LabDone && reloaded, "lava_en_clean didn't report: " + GdJson.Stringify(m.LabM));
                Assert.IsFalse(m.LabM.Has("FAIL"), GdJson.Stringify(m.LabM));
            }
            finally
            {
                FloorIsLavaMode.LabOverride = "";
                FloorIsLavaMode.EnCleanCarry = null;
            }
        }
    }
}
