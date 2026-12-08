#!/bin/sh
# Run control-feel scenarios headless and print metrics. Usage: ./lab.sh [scenario ...]
cd "$(dirname "$0")"
# Control scenarios run in the lab mode; mode scenarios run inside their own mode.
mode_of() {
  case "$1" in
    bots_box) echo lobby ;;   # the yard's BOTS box: the host turns bots off / on, a guest can't (scripts/bots_lab.gd)
    bots_off_*) echo "${1#bots_off_}" ;;   # BOTS OFF: no bot appears (scripts/bots_lab.gd)
    bots_*) echo "${1#bots_}" ;;   # BOTS ON: a solo player's match fills with bots that move, and ends (scripts/bots_lab.gd)
    hose|hose_up|molotov|fire_*) echo fire ;;
    bridge|bridge_*) echo bridge ;;
    tub|tub_crew) echo hottub ;;
    tug|tug_*|endmatch|endvote) echo tug ;;
    tub|tub_*) echo hottub ;;
    tug|tug_*) echo tug ;;
    vote|vote_*|shop|yard_*|mirror_looks) echo lobby ;;
    kick|votekick|crown|crown_show|team_mix) echo lobby ;;
    casino_*|drunk) echo lobby ;;
    perf_*) echo lobby ;;   # perf labs: the yard's _process + nodes, the return-to-yard freeze (scripts/perf_probe.gd)
    music_*) echo lobby ;;
    clip_present) echo lobby ;;   # every votable mode has a gameplay clip or a still picture (scripts/clips.gd)
    elev_*) echo elevator ;;
    movers|movers_*) echo moving ;;
    siege|siege_*) echo siege ;;
    wbtn_paintball) echo paintball ;;
    wbtn_*) echo lab ;;
    lunch|lunch_*) echo lunch ;;
    bombs|bombs_*) echo bombs ;;
    prematch_settings_*) echo paintball ;;   # the pre-match settings store (scripts/prematch_settings_lab.gd)
    prematch_sentai_*) echo lobby ;;   # SENTAI practice -> the screen -> the real match with real --join clients (games/sentai/practice_lab.gd)
    prematch_replay) echo kart ;;
    prematch_map_kart) echo kart ;;
    prematch_map_*) echo paintball ;;   # the pre-match map vote (scripts/map_vote.gd, scripts/map_vote_lab.gd)
    pad_vehicles) echo lobby ;;
    pad_derby) echo derby ;;
    pad_vote) echo lobby ;;
    prematch_practice_rounds) echo lawn_chairs ;;   # practice outlives a best-of-3's rounds (scripts/practice_lab.gd)
    prematch_practice_keys) echo deadline ;;   # practice's V / Y (back to the pre-match) in a mode that uses V / Y itself
    prematch_away) echo tug ;;   # AWAY players left out of the team balance (scripts/prematch_lab.gd)
    prematch_*) echo bombs ;;   # the pre-match screen: ready-up, practice, host start, pad (scripts/prematch.gd, scripts/prematch_lab.gd)
    derby|derby_*) echo derby ;;
    kart|kart_*) echo kart ;;
    paintball|paintball_*) echo paintball ;;
    bumper_*) echo bumper ;;
    tltw|tltw_*) echo tltw ;;
    ltw|ltw_*) echo ltw ;;
    chat_*|voice_*) echo lobby ;;
    spectate|spectate_cycle) echo lobby ;;
    spectate_teams) echo tug ;;
    spectate_rounds) echo hose_down ;;
    bugreport_*|unstuck_lobby|unstuck_casino|unstuck_all|netswitch) echo lobby ;;
    unstuck_tltw) echo tltw ;;
    unstuck_fuse_box) echo fuse_box ;;
    unstuck_siege) echo siege ;;
    unstuck_lunch) echo lunch ;;
    unstuck_kart) echo kart ;;
    unstuck_patio) echo patio_panic ;;
    unstuck_paintball_*) echo paintball ;;
    walls_paintball_*) echo paintball ;;   # one paintball map (maps.gd reads the id from the lab name)
    hitbox_paintball_*) echo paintball ;;   # collider vs mesh audit on one paintball map (scripts/hitbox_audit.gd)
    hitbox_trees_lobby) echo lobby ;;   # the yard trees are solid on every peer (scripts/hitbox_audit.gd _trees)
    hitbox_fit_kart_*) echo kart ;;   # (one per track: kart_race.gd reads it from the lab name)
    hitbox_fit_hottub_*) echo hottub ;;   # (one per course, like the tub_*_<course> labs)
    hitbox_fit_*) echo "${1#hitbox_fit_}" ;;   # the other modes' fitted colliders: air under a budget (scripts/hitbox_audit.gd FIT_BUDGET)
    hitbox_*) echo "${1#hitbox_}" ;;   # the same audit in any mode (tools/hitbox_audit.sh)
    records) echo paintball ;;   # the records store: bests, server tables, last MVP, restart, reconnect (scripts/records_lab.gd)
    payout|payout_*) echo lobby ;;   # scripts/payout_lab.gd
    results_card_rounds|results_card_early) echo lawn_chairs ;;   # scripts/results_lab.gd (a best-of-3; the lobby has no end-match)
    results_card|results_card_*) echo lobby ;;   # scripts/results_lab.gd
    team_id_*) echo "${1#team_id_}" ;;   # team identity in that mode (scripts/payout_lab.gd)
    profile_net_*) echo "${1#profile_net_}" ;;   # a real lagged --join client in a shooter mode sees its body reach speed (scripts/feel/profile_lab.gd)
    profile_*) echo "${1#profile_}" ;;   # movement profile numbers in that mode: party unchanged, shooter / platformer crisp (scripts/feel/profile_lab.gd)
    feel_*) echo "${1#feel_}" ;;   # the platformer feel in that mode (scripts/feel_lab.gd)
    walls_*) echo "${1#walls_}" ;;   # wall audit (scripts/wall_audit.gd) in that mode; all modes: tools/wall_audit.sh
    round_tie|round_share|round_freeze|round_join|knock_immune) echo lawn_chairs ;;   # round machine (scripts/modes/round_lab.gd)
    round_teams) echo bucket_brigade ;;
    round_leave) echo grandmas_nap ;;
    round_points) echo driveway_avalanche ;;
    sentai_*) echo sentai ;;   # SENTAI vs KAIJU (games/sentai)
    lava_sfx|lava_sfx_net) echo floor_is_lava ;;   # THE FLOOR IS LAVA sounds (games/floor_is_lava; also in its META.labs)
    lava_procgen|lava_seed_net) echo floor_is_lava ;;   # FIL procedural towers: generator + validator sweep + bots; host and late joiners build the same tower
    ph_procgen) echo prop_hunt ;;   # JUST A LAMP procedural scenery: generator + validator on 200 seeds (also in its META.labs)
    gn_procgen|gn_seed_net) echo grandmas_nap ;;   # GRANDMA'S NAP procedural house: validator on 200 seeds; host and late joiner build the same house
    deadline_box_start|deadline_perk_shuffle|deadline_perk_fixed) echo deadline ;;   # Deadline seeded layout: box start spot + perk shuffle (on by default; _fixed = --deadline-perks=fixed); validator over 200 seeds, client + late joiner agree
    mow_procgen) echo mow_your_stripes ;;
    cc_procgen|cc_seed_net) echo critter_court ;;   # CRITTER COURT mirrored procedural cover: validator over 200 seeds x 3 courts x 3 rounds; client + late joiner see the same cover   # Mow Your Stripes: the gnomes are mirrored across the team axis (games/mow_your_stripes)
    elevator_settings|bridge_settings|fire_settings|tug_settings|siege_settings|kart_settings|paintball_settings|lunch_settings|ltw_settings|tltw_settings|deadline_settings|floor_is_lava_settings|sentai_settings|artillery_settings) echo "${1%_settings}" ;;   # a pre-match setting changes the game (scripts/mode_settings_lab.gd)
    *) echo lab ;;
  esac
}
for s in ${@:-turn carry_box carry_cake carry_couch slap throw drive tape hose hose_up bridge bridge_cantilever bridge_idle tub tub_crew tug siege siege_solo siege_ride movers movers_ride movers_rules vote vote_random elev_tilt elev_tiles elev_run tug_1v1 tug_2v3 tug_even tug_balloon tug_tape tug_clock tug_8v8 bridge_place bridge_1v1 bridge_3v3 siege_aim siege_toilet siege_robot siege_1v1 siege_3v3 molotov fire_1v1 fire_3v3 fire_8v8 fire_cat kart kart_solo kart_drift paintball_1v1 paintball_3v3 paintball paintball_bighead paintball_dog paintball_bots paintball_net paintball_spread paintball_aim paintball_lag paintball_reload paintball_elim shop endmatch endvote vote_window vote_start vote_hoststart vote_override bridge_wall bridge_wall_open bridge_wall_home bridge_rules movers_leave kart_court kart_park kart_alley kart_jump kart_items lunch lunch_pick lunch_heist lunch_repair lunch_siege lunch_bots lunch_6v6 elev_mid elev_crowd elev_demo elev_events elev_heckle elev_ot elev_ffa tub_reboard tub_speed tub_creek tub_golf tub_crew_creek tub_crew_golf tub_reboard_creek tub_reboard_golf tub_speed_creek tub_speed_golf tub_finish_hill tub_finish_creek tub_finish_golf tub_rotate bumper_knock bumper_pies bumper_pool bumper_tramp bumper_deck grab_tap place_stack place_wall throw_tap throw_full grab_pick catch grab_player carry_party fire_wall derby derby_duel derby_abilities derby_crumble derby_rounds siege_load siege_fort siege_hut siege_catch tltw_path tltw_build tltw_towers tltw_send tltw_3v3 tltw_6v6 ltw_path ltw_kill ltw_send ltw_ghost ltw_tips ltw_bots ltw_load chat_relay chat_block voice_codec voice_relay spectate spectate_teams spectate_rounds spectate_cycle voice_fx voice_level voice_ron yard_kart yard_balloon yard_rpg yard_paint yard_hoop yard_bowl yard_cornhole yard_cans yard_cleanup grab_lag_0 grab_lag_60 grab_lag_120 red_tap throw_lag carry_size aim_origin bug_teleport bug_cocarry bug_fence bug_sprint bug_lob bug_windup bug_grip bug_player casino_wallet casino_door drunk casino_odds casino_slots casino_tables casino_dice casino_games casino_spectacle casino_cards casino_load casino_cashier casino_pay siege_home siege_tower siege_upgrade aim_reach bugreport_send bugreport_forward unstuck_lobby unstuck_casino unstuck_tltw unstuck_fuse_box unstuck_siege unstuck_lunch unstuck_kart unstuck_patio unstuck_all bumper_stages vote_towers casino_leave walls_lobby walls_siege walls_bumper kick votekick crown team_mix vote_order casino_pachinko casino_layout casino_pacifico casino_camera casino_ui casino_buttons lunch_tower lunch_net lunch_pot lunch_combat walls_lunch tltw_net tltw_keys tltw_ghost tltw_tips ltw_net ltw_keys casino_pegdrop casino_hilo casino_balloon casino_keno casino_climb casino_cross casino_poker lunch_steal casino_hints paintball_map_backyard paintball_map_culdesac paintball_map_park paintball_map_site paintball_map_mall paintball_map_park_6v6 paintball_map_mall_6v6 walls_paintball_backyard walls_paintball_culdesac walls_paintball_park walls_paintball_site walls_paintball_mall unstuck_paintball_backyard unstuck_paintball_culdesac unstuck_paintball_park unstuck_paintball_site unstuck_paintball_mall payout team_id_siege team_id_moving team_id_fire team_id_bridge team_id_tug team_id_driveway_hockey wbtn_basic wbtn_paintball siege_buttons round_tie round_share round_teams round_leave round_points round_freeze round_join knock_immune casino_enter casino_fair casino_gone casino_quiet paintball_tramp_backyard paintball_tramp_culdesac paintball_storm paintball_bucket paintball_overtime paintball_map_park_8v8 team_id_paintball paintball_fill kart_grid16 kart_rules music_pick lunch_sends lunch_lane lunch_jungle ltw_econ tltw_econ ltw_branch tltw_branch prematch_timer prematch_ready prematch_force prematch_practice prematch_replay prematch_off ltw_tiers ltw_bots8 pad_coverage pad_vehicles pad_derby pad_menu pad_vote netswitch smooth_motion results_card results_card_teams results_card_16 results_card_coop results_card_rounds results_card_early casino_fair_touch casino_fair_dice casino_fair_places casino_fair_shared casino_fair_poker casino_fair_view casino_ride casino_net ltw_build tltw_work carry_class cam_block lunch_ping lunch_walkie ltw_races ltw_race_pick tltw_races tltw_race_pick casino_pinball casino_pinball_net casino_drinks casino_cigar casino_cigar_net casino_derby_net prematch_map_keys prematch_map_host prematch_map_random prematch_map_default prematch_map_6v6 prematch_map_net prematch_map_kart prematch_map_nopreview lunch_feel lunch_sound kart_feel kart_net sentai_city sentai_foot sentai_grow sentai_combine sentai_robot sentai_finish sentai_scale sentai_match sentai_net prematch_practice_rounds prematch_practice_cap prematch_net prematch_practice_keys paintball_hitbox_culdesac hitbox_paintball_backyard hitbox_paintball_culdesac hitbox_paintball_park hitbox_paintball_site hitbox_paintball_mall ltw_sfx tltw_sfx sentai_voices sentai_hits sentai_final sentai_super casino_lounge casino_bar casino_sign casino_selftag feel_lobby feel_deadline feel_tltw paintball_sfx paintball_sfx_net paintball_gunfeel lava_sfx lava_sfx_net hitbox_fit_kart_court hitbox_fit_kart_park hitbox_fit_kart_alley hitbox_fit_hottub_hill hitbox_fit_hottub_creek hitbox_fit_hottub_golf hitbox_fit_ltw hitbox_fit_derby hitbox_fit_driveway_avalanche hitbox_fit_prop_hunt hitbox_fit_fire hitbox_fit_moving hitbox_trees_lobby lava_procgen lava_seed_net procgen_helpers bumper_procgen bumper_settings movers_procgen kart_procgen mow_procgen ph_procgen gn_procgen gn_seed_net deadline_box_start deadline_perk_shuffle deadline_perk_fixed sentai_procgen sentai_seed_net cc_procgen cc_seed_net tug_bots bridge_bots fire_bots siege_bots elev_bots sentai_mech prematch_practice_yard prematch_practice_yardvote kart_track_beach kart_track_jungle kart_track_factory kart_track_harbour kart_track_snow kart_track_neon kart_track_haunted kart_track_volcano kart_track_space kart_cup bots_box bots_elevator bots_fire bots_bridge bots_tug bots_siege bots_kart bots_paintball bots_lunch bots_ltw bots_tltw bots_big_rick bots_bucket_brigade bots_bumper bots_cookout_line bots_critter_court bots_deadline bots_driveway_avalanche bots_driveway_hockey bots_floor_is_lava bots_fuse_box bots_grandmas_nap bots_lawn_chairs bots_mow_your_stripes bots_patio_panic bots_prop_hunt bots_sentai bots_sprinkler_jump bots_yard_sale bots_off_elevator bots_off_kart bots_off_paintball bots_off_lunch bots_off_ltw bots_off_tltw bots_off_bucket_brigade bots_off_critter_court bots_off_driveway_hockey bots_off_mow_your_stripes bots_off_deadline bots_off_sentai bots_off_grandmas_nap perf_yard perf_return perf_hud casino_area casino_area_net casino_area_batch mirror_looks sentai_face prematch_sentai_2 prematch_sentai_4 prematch_sentai_2_off prematch_sentai_4_off prematch_sentai_leave prematch_settings_sync prematch_settings_reject prematch_settings_remember prematch_settings_fit prematch_most_ready prematch_practice_host prematch_practice_vote prematch_practice_return prematch_join prematch_afk prematch_pad prematch_repeat prematch_hold prematch_away prematch_restart prematch_cap prematch_pv_settle records clip_present elevator_settings bridge_settings fire_settings tug_settings siege_settings kart_settings paintball_settings lunch_settings ltw_settings tltw_settings deadline_settings floor_is_lava_settings sentai_settings artillery_settings profile_lobby profile_deadline profile_paintball profile_floor_is_lava profile_net_deadline}; do
  t=240; case "$s" in tug_bots|bridge_bots|fire_bots|siege_bots|elev_bots|tltw_3v3|tltw_6v6|casino_dice|casino_load|ys_big|ltw_bots|ltw_bots8|casino_pinball|casino_pinball_net|sentai_match) t=420 ;; sentai_net|sentai_grow) t=300 ;; esac   # (long sims: 3v3/6v6 Team LTW ran 208-240 s alone, so a fixed 240 s cut them off)
  timeout "$t" godot --headless --path . --fixed-fps 60 -- --host --port="${LAB_PORT:-7799}" --name=Lab --mode="$(mode_of "$s")" --lab="$s" 2>&1 | grep -E "^LAB|SCRIPT ERROR|ERROR:" | grep -v "Jolt"
done
