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
# Paintball: one tile per map (from each map's cam_shot), montaged 3x2 with a caption tile; each tile is also
# the map's card in the pre-game map vote (ui/levels/paintball_<id>.png).
pb_cam() {
  c=$(sed -n 's/^	cam_shot = "\(.*\)"/\1/p' "scripts/modes/paintball/maps/$1.gd")
  echo "${c:-0,22,30,0,0,0}"
}
paintball_card() {
  tmp="$(mktemp -d)"
  for id in backyard culdesac park site mall; do
    timeout 150 godot --path . --resolution 640x360 -- --host --port=$PORT --name=Shots --mode=paintball --no-intro --no-hud \
      --pb-map=$id --cam="$(pb_cam $id)" --screenshot="$tmp/$id.png" --shot-delay=4 2>&1 | grep -E "Saved|SCRIPT ERROR" | sed "s/^/paintball $id: /"
  done
  # one card per map for the pre-game's map vote (scripts/map_vote.gd): ui/levels/paintball_<id>.png
  for id in backyard culdesac park site mall; do
    [ -f "$tmp/$id.png" ] && magick "$tmp/$id.png" -resize 320x180 "$PWD/ui/levels/paintball_$id.png"
  done
  magick -size 640x360 xc:'#2a2140' -fill '#ffe9a0' -font DejaVu-Sans-Bold -pointsize 50 -gravity center \
    -annotate +0+0 "5 MAPS
PICK ONE" "$tmp/zz.png"
  montage "$tmp/backyard.png" "$tmp/culdesac.png" "$tmp/park.png" "$tmp/site.png" "$tmp/mall.png" "$tmp/zz.png" \
    -tile 3x2 -geometry 320x180+0+0 "$PWD/ui/levels/paintball.png"
  rm -rf "$tmp"
}
# Cul-de-sac Cup: one card per track for the pre-game's map vote (ui/levels/kart_<id>.png): a high side view of
# the whole loop, haze pushed back for the shot (--clear-air, scripts/lighting.gd).
kart_tracks() {
  tmp="$(mktemp -d)"
  for spec in "court:170,135,-36,66,0,-36" "park:154,128,-40,18,0,-40" "alley:158,120,-26,52,0,-26"; do
    t=${spec%%:*}
    timeout 150 godot --path . --resolution 640x360 -- --host --port=$PORT --name=Shots --mode=kart --no-intro --no-hud --clear-air \
      --track=$t --cam="${spec#*:}" --screenshot="$tmp/$t.png" --shot-delay=4 2>&1 | grep -E "Saved|SCRIPT ERROR" | sed "s/^/kart $t: /"
    [ -f "$tmp/$t.png" ] && magick "$tmp/$t.png" -resize 320x180 "$PWD/ui/levels/kart_$t.png"
  done
  rm -rf "$tmp"
}
for m in ${@:-moving elevator bombs fire bridge hottub tug siege derby kart paintball lunch tltw ltw}; do
  if [ "$m" = paintball ] && command -v montage >/dev/null; then paintball_card; continue; fi
  [ "$m" = kart ] && command -v magick >/dev/null && kart_tracks
  c=$(cam "$m"); ca=""; [ -n "$c" ] && ca="--cam=$c"
  timeout 30 godot --path . --resolution 960x540 -- --host --port=$PORT --name=Shots --mode="$m" --no-intro --no-hud $ca $(extra "$m") \
    --screenshot="$PWD/ui/levels/$m.png" --shot-delay=4 2>&1 | grep -E "Saved|SCRIPT ERROR" | sed "s/^/$m: /"
done
# Re-import so the game uses the new pictures (it caches imported textures).
timeout 120 godot --headless --path . --import >/dev/null 2>&1
