#!/bin/sh
# Run control-feel scenarios headless and print metrics. Usage: ./lab.sh [scenario ...]
cd "$(dirname "$0")"
# Control scenarios run in the lab mode; mode scenarios run inside their own mode.
mode_of() {
  case "$1" in
    hose|hose_up) echo fire ;;
    bridge|bridge_cantilever|bridge_idle) echo bridge ;;
    tub|tub_crew) echo hottub ;;
    tug) echo tug ;;
    vote) echo lobby ;;
    movers|movers_ride) echo moving ;;
    siege|siege_solo|siege_ride) echo siege ;;
    paintball|paintball_1v1|paintball_3v3|paintball_bighead) echo paintball ;;
    *) echo lab ;;
  esac
}
for s in ${@:-turn carry_box carry_cake carry_couch slap throw drive tape hose hose_up bridge bridge_cantilever bridge_idle tub tub_crew tug siege siege_solo siege_ride movers movers_ride paintball_1v1 paintball_3v3 paintball paintball_bighead}; do
  timeout 90 godot --headless --path . --fixed-fps 60 -- --host --port="${LAB_PORT:-7799}" --name=Lab --mode="$(mode_of "$s")" --lab="$s" 2>&1 | grep -E "^LAB|SCRIPT ERROR|ERROR:" | grep -v "Jolt"
done
