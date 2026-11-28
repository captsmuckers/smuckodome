#!/bin/sh
# Run control-feel scenarios headless and print metrics. Usage: ./lab.sh [scenario ...]
cd "$(dirname "$0")"
# Control scenarios run in the lab mode; mode scenarios run inside their own mode.
mode_of() {
  case "$1" in
    hose|hose_up) echo fire ;;
    bridge|bridge_cantilever|bridge_idle|bridge_place|bridge_1v1|bridge_3v3) echo bridge ;;
    hose|hose_up|molotov|fire_1v1|fire_3v3) echo fire ;;
    tub|tub_crew) echo hottub ;;
    kart|kart_solo|kart_drift) echo kart ;;
    tug) echo tug ;;
    vote|vote_random) echo lobby ;;
    elev_tilt|elev_tiles|elev_run) echo elevator ;;
    tug|tug_1v1|tug_2v3|tug_even|tug_balloon|tug_tape) echo tug ;;
    movers|movers_ride) echo moving ;;
    siege|siege_solo|siege_ride) echo siege ;;
    bombs|bombs_guests|bombs_crowd|bombs_solo) echo bombs ;;
    *) echo lab ;;
  esac
}
for s in ${@:-turn carry_box carry_cake carry_couch slap throw drive tape hose hose_up bridge bridge_cantilever bridge_idle tub tub_crew tug siege siege_solo siege_ride movers movers_ride vote vote_random bombs bombs_guests bombs_solo bombs_crowd elev_tilt elev_tiles elev_run tug_1v1 tug_2v3 tug_even tug_balloon tug_tape bridge_place bridge_1v1 bridge_3v3 siege_aim siege_bags siege_toilet siege_robot siege_1v1 siege_3v3 molotov fire_1v1 fire_3v3 derby derby_duel derby_abilities derby_crumble kart kart_solo kart_drift paintball_1v1 paintball_3v3 paintball paintball_bighead}; do
  timeout 90 godot --headless --path . --fixed-fps 60 -- --host --port="${LAB_PORT:-7799}" --name=Lab --mode="$(mode_of "$s")" --lab="$s" 2>&1 | grep -E "^LAB|SCRIPT ERROR|ERROR:" | grep -v "Jolt"
done
