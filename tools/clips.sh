#!/bin/sh
# Gameplay clips for the pre-match screen ("how it plays"): records each mode's bots-only match in-process
# (scripts/clip_lab.gd) and packs it into clips/<mode>.sdclip + clips/manifest.json (tools/clip_pack.py).
# What each mode records (players, warm-up, map/seed, rev): scripts/clips.gd. Player: scripts/ui/level_clip.gd.
#
#   tools/clips.sh                   the stale ones (missing, or the mode's clip rev is ahead of the manifest)
#   tools/clips.sh --all             every votable mode
#   tools/clips.sh --mode=kart,paintball   (or just: tools/clips.sh kart paintball)
#   tools/clips.sh --sheet           only (re)build the contact sheet: build/clips/sheet.jpg (4 frames a clip)
#   options: --gpu          a real GPU on this desktop: record in a window (it opens and closes itself, muted)
#                           at --render=1280x720 and --quality=high; without it: xvfb + software GL (~2.5 min a clip)
#            --format=theora (default: clips/<mode>.ogv) or --format=webp (clips/<mode>.sdclip, a WebP flipbook:
#                           about twice the bytes for the same picture; see scripts/clips.gd)
#            --size=640x360 --budget-kb=550 (per clip) --render=WxH --quality=low|medium|high --keep-frames --dry-run
# Safe on a clean clone: imports first if needed, writes only clips/ (gitignored), build/clips/ and
# ~/.cache/smuckodome/clips (frames). Ports: LAB_PORT (default 7829); never the prod range 9960-9980.
cd "$(dirname "$0")/.." || exit 1
PORT=${LAB_PORT:-7829}
if [ "$PORT" -ge 9960 ] && [ "$PORT" -le 9980 ]; then echo "LAB_PORT $PORT is prod's range; use 7800-7899"; exit 1; fi
SEL=stale; MODES=""; SHEET_ONLY=0; GPU=0; SIZE=640x360; BUDGET=550; FORMAT=theora; RENDER=""; QUALITY=""; KEEP=0; DRY=0
for a in "$@"; do
  case "$a" in
    --all) SEL=all ;;
    --stale) SEL=stale ;;
    --mode=*) SEL=list; MODES="$MODES $(echo "${a#--mode=}" | tr ',' ' ')" ;;
    --sheet) SHEET_ONLY=1 ;;
    --gpu) GPU=1 ;;
    --format=*) FORMAT=${a#--format=}; case $FORMAT in theora|webp) ;; *) echo "--format=theora|webp"; exit 1 ;; esac ;;
    --size=*) SIZE=${a#--size=} ;;
    --budget-kb=*) BUDGET=${a#--budget-kb=} ;;
    --render=*) RENDER=${a#--render=} ;;
    --quality=*) QUALITY=${a#--quality=} ;;
    --keep-frames) KEEP=1 ;;
    --dry-run) DRY=1 ;;
    -h|--help) sed -n '2,16p' "$0"; exit 0 ;;
    --*) echo "unknown option $a"; exit 1 ;;
    *) SEL=list; MODES="$MODES $a" ;;
  esac
done
for t in godot python3 ffmpeg; do command -v $t >/dev/null || { echo "needs $t"; exit 1; }; done
CACHE=${XDG_CACHE_HOME:-$HOME/.cache}/smuckodome/clips
mkdir -p clips build/clips "$CACHE/home"

sheet() {
  command -v montage >/dev/null || { echo "(no ImageMagick: no contact sheet)"; return; }
  set -- build/clips/strip_*.jpg
  [ -f "$1" ] || { echo "(no strips yet)"; return; }
  montage "$@" -tile 1x -geometry +0+3 -background '#222' build/clips/sheet.jpg && echo "Contact sheet: $PWD/build/clips/sheet.jpg"
}
[ $SHEET_ONLY = 1 ] && [ -z "$MODES" ] && [ $SEL = stale ] && { sheet; exit 0; }

# A clean clone has no imported assets yet.
[ -d .godot/imported ] || { echo "Importing assets (first run)..."; timeout 1800 godot --headless --path . --import >/dev/null 2>&1; }

PLAN=$(timeout 300 godot --headless --path . -- --clip-plan 2>/dev/null | grep '^CLIP ')
[ -n "$PLAN" ] || { echo "no clip plan (godot --clip-plan failed)"; exit 1; }
case $SEL in
  all) MODES=$(echo "$PLAN" | awk '{print $2}') ;;
  stale) MODES=$(echo "$PLAN" | awk '$4=="1" {print $2}') ;;
  list) for m in $MODES; do echo "$PLAN" | awk -v m="$m" '$2==m {f=1} END {exit !f}' || { echo "not a votable mode: $m"; exit 1; }; done ;;
esac
[ -n "$(echo $MODES)" ] || { echo "Every clip is up to date."; exit 0; }

if [ $GPU = 1 ]; then
  RENDER=${RENDER:-1280x720}; QUALITY=${QUALITY:-high}
else
  RENDER=${RENDER:-$SIZE}; QUALITY=${QUALITY:-medium}
fi
COMMIT=$(git rev-parse --short HEAD 2>/dev/null || echo "?")
echo "Clips: $(echo $MODES) | $FORMAT ${SIZE} (drawn at $RENDER, quality $QUALITY) | budget ${BUDGET} KB | port $PORT"
[ $DRY = 1 ] && exit 0

FAIL=""
for m in $MODES; do
  FPS=$(echo "$PLAN" | awk -v m="$m" '$2==m {print $5}')
  ARGS=$(echo "$PLAN" | awk -v m="$m" '$2==m {for (i=6;i<=NF;i++) printf "%s ", $i}')
  out="$CACHE/frames/$m"
  rm -rf "$out"; mkdir -p "$out"
  t0=$(date +%s)
  # XDG_DATA_HOME: a private user:// (settings, wallets, "recently played"), so the run never touches yours.
  # shellcheck disable=SC2086
  if [ $GPU = 1 ]; then
    XDG_DATA_HOME="$CACHE/home" timeout 3600 godot --path . --fixed-fps $FPS -- --host --port=$PORT --name=Clip --mode=$m \
      --no-intro --no-hud --mute --quality=$QUALITY --clip-rec="$out" --clip-size=$SIZE --clip-render=$RENDER $ARGS > "$out.log" 2>&1
  elif command -v xvfb-run >/dev/null; then
    XDG_DATA_HOME="$CACHE/home" timeout 3600 xvfb-run -a -s "-screen 0 1920x1080x24" godot --path . --fixed-fps $FPS -- --host --port=$PORT --name=Clip --mode=$m \
      --no-intro --no-hud --mute --quality=$QUALITY --clip-rec="$out" --clip-size=$SIZE --clip-render=$RENDER $ARGS > "$out.log" 2>&1
  else
    XDG_DATA_HOME="$CACHE/home" timeout 3600 godot --path . --fixed-fps $FPS -- --host --port=$PORT --name=Clip --mode=$m \
      --no-intro --no-hud --mute --quality=$QUALITY --clip-rec="$out" --clip-size=$SIZE --clip-render=$RENDER $ARGS > "$out.log" 2>&1
  fi
  if [ ! -f "$out/info.json" ]; then
    echo "$m: FAILED (no frames; log: $out.log)"; grep -m3 "SCRIPT ERROR" "$out.log"; FAIL="$FAIL $m"; continue
  fi
  if [ $FORMAT = theora ]; then
    rm -f "clips/$m.sdclip"
    python3 tools/clip_pack.py theora "$out" "clips/$m.ogv" --budget-kb "$BUDGET" --manifest clips/manifest.json --mode "$m" --commit "$COMMIT" | sed "s/^/$m: /"
  else
    rm -f "clips/$m.ogv"
    python3 tools/clip_pack.py sdclip "$out" "clips/$m.sdclip" --budget-kb "$BUDGET" --manifest clips/manifest.json --mode "$m" --commit "$COMMIT" | sed "s/^/$m: /"
  fi
  command -v montage >/dev/null && python3 tools/clip_pack.py sheet "$out" "build/clips/strip_$m.jpg" --n 4 >/dev/null
  echo "$m: $(( $(date +%s) - t0 )) s"
  [ $KEEP = 1 ] || rm -rf "$out"
done
sheet
[ -n "$FAIL" ] && { echo "FAILED:$FAIL"; exit 1; }
exit 0
