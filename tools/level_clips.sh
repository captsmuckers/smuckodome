#!/bin/sh
# Animated preview clips for the map / track / cup pickers (scripts/ui/level_clip.gd): one JPG sheet of 24
# fly-over frames per level, ui/clips/<mode>_<level>.jpg (scripts/clip_render.gd). Muted, closes by itself.
# No GPU here, so it runs under xvfb (software GL): ~1-2 min a level. Run them one at a time.
#   LAB_PORT=7846 tools/level_clips.sh [kart|paintball|kart:<track>|paintball:<map>] ...
cd "$(dirname "$0")/.."
PORT=${LAB_PORT:-7795}
mkdir -p ui/clips
RUN="godot"
command -v xvfb-run >/dev/null && [ -z "$DISPLAY" ] && RUN="xvfb-run -a godot"
KART_TRACKS=$(sed -n 's/^const TRACK_IDS := \[\(.*\)\]/\1/p' scripts/modes/kart_race.gd | tr -d '",')
PB_MAPS="backyard culdesac park site mall"
one() {   # mode level extra-args...
  m=$1; l=$2; shift 2
  out="$PWD/ui/clips/${m}_${l}.jpg"
  timeout 400 $RUN --path . --resolution 768x432 -- --host --port=$PORT --name=Clip --mode=$m --no-intro --no-hud --clear-air --mute \
    "$@" --clip="$out" --clip-delay=6 --screenshot=/dev/null --shot-delay=600 2>&1 | grep -E "Saved clip|SCRIPT ERROR" | sed "s/^/$m $l: /"
}
for job in ${@:-kart paintball}; do
  case "$job" in
    kart) for t in $KART_TRACKS; do one kart "$t" --track="$t"; done ;;
    kart:*) one kart "${job#kart:}" --track="${job#kart:}" ;;
    paintball) for p in $PB_MAPS; do one paintball "$p" --pb-map="$p"; done ;;
    paintball:*) one paintball "${job#paintball:}" --pb-map="${job#paintball:}" ;;
  esac
done
# Card pictures from the clips: a kart track without its own card gets frame 0 (ui/levels/kart_<track>.png);
# every cup's card is its four tracks' first frames, 2 x 2 (ui/levels/kart_<cup>.png).
if command -v magick >/dev/null; then
  for t in $KART_TRACKS; do
    [ -f "ui/clips/kart_$t.jpg" ] && [ ! -f "ui/levels/kart_$t.png" ] && magick "ui/clips/kart_$t.jpg" -crop 256x144+0+0 +repage -resize 320x180 "ui/levels/kart_$t.png"
  done
  sed -n 's/.*"id": "\(cup_[a-z]*\)".*"tracks": \[\(.*\)\]}.*/\1 \2/p' scripts/modes/kart_race.gd | tr -d '",' | while read cid a b c d; do
    tmp="$(mktemp -d)"
    for t in $a $b $c $d; do magick "ui/levels/kart_$t.png" -resize 160x90^ -gravity center -extent 160x90 "$tmp/$t.png"; done
    montage "$tmp/$a.png" "$tmp/$b.png" "$tmp/$c.png" "$tmp/$d.png" -tile 2x2 -geometry 160x90+0+0 "ui/levels/kart_$cid.png"
    rm -rf "$tmp"
  done
fi
# Import them (lossy: ui/clips/*.jpg.import) so the game picks them up.
for f in ui/clips/*.jpg; do
  [ -f "$f.import" ] || cat > "$f.import" <<EOF
[remap]

importer="texture"
type="CompressedTexture2D"

[params]

compress/mode=1
compress/lossy_quality=0.75
mipmaps/generate=false
EOF
done
timeout 300 godot --headless --path . --import >/dev/null 2>&1
