#!/bin/sh
# Pictures of every level for the lobby vote cards: ui/levels/<mode>.png (muted, closes by itself).
#   tools/level_shots.sh [mode ...]
cd "$(dirname "$0")/.."
PORT=${LAB_PORT:-7795}
cam() {
  case "$1" in
    moving) echo "-16,18,0,2,1,0" ;;
    elevator) echo "9,9,10,0,1,-4" ;;
    bombs) echo "0,12,26,0,-1,0" ;;
    fire) echo "-24,22,3,2,1,0" ;;
    bridge) echo "0,18,26,0,0,0" ;;
    hottub) echo "9,27,11,0,18,-16" ;;
    tug) echo "0,16,24,0,0,0" ;;
    siege) echo "0,26,30,0,0,0" ;;
    derby) echo "0,30,36,0,-10,0" ;;
    kart) echo "6,16,24,0,0,-24" ;;
    lunch) echo "0,58,26,0,0,2" ;;
    paintball) echo "0,22,30,0,0,0" ;;
    tltw) echo "-6,17,20,-22,0,-3" ;;
    ltw) echo "-10.5,15,17,-10.5,0,-3" ;;
    *) echo "" ;;
  esac
}
# Extra args per mode (the kart and hot tub cards always show the classic track)
extra() {
  case "$1" in
    kart) echo "--track=court" ;;
    hottub) echo "--track=hill" ;;
    tltw) echo "--tltw-demo" ;;
    ltw) echo "--ltw-demo" ;;
    *) echo "" ;;
  esac
}
for m in ${@:-moving elevator bombs fire bridge hottub tug siege derby kart paintball lunch tltw ltw}; do
  c=$(cam "$m"); ca=""; [ -n "$c" ] && ca="--cam=$c"
  timeout 30 godot --path . --resolution 960x540 -- --host --port=$PORT --name=Shots --mode="$m" --no-intro --no-hud $ca $(extra "$m") \
    --screenshot="$PWD/ui/levels/$m.png" --shot-delay=4 2>&1 | grep -E "Saved|SCRIPT ERROR" | sed "s/^/$m: /"
done
# Re-import so the game uses the new pictures (it caches imported textures).
timeout 120 godot --headless --path . --import >/dev/null 2>&1
