#!/bin/sh
# Add a music track: converts it the way the shipped tracks were (Ogg Vorbis ~80 kbps, loudness-normalised
# to -16 LUFS, trimmed to 150 s with a 5 s fade if longer), puts it in audio/music/ and adds its line to
# the manifest audio/music.txt. Details: docs/HANDOFF.md "Music".
#
#   tools/add_music.sh <file-or-url> <set[,set]> "<title> | <author> | <source URL> | <licence> | <licence URL>" [--max=SEC] [--force]
#
#   e.g. tools/add_music.sh ~/Downloads/song.mp3 lobby,casino \
#          "Song Title | Some Artist | https://opengameart.org/content/... | CC BY 4.0 | https://creativecommons.org/licenses/by/4.0/"
#
# Sets: places (menu lobby casino lounge results), shared sets (party racing tense sporty sneaky) or a game's own id
# (e.g. siege, prop_hunt: that game then plays this track). Only CC0 / CC BY tracks (no NC, ND, SA).
# Afterwards: godot --headless --path . --import   then   LAB_PORT=78xx ./lab.sh music_pick
set -e
cd "$(dirname "$0")/.."
SRC="$1"; SETS="$2"; CREDIT="$3"
[ -n "$SRC" ] && [ -n "$SETS" ] && [ -n "$CREDIT" ] || { sed -n '2,14p' "$0"; exit 1; }
shift 3
MAX=150; FORCE=0
for a in "$@"; do
  case "$a" in
    --max=*) MAX="${a#--max=}" ;;
    --force) FORCE=1 ;;
    *) echo "unknown option $a"; exit 1 ;;
  esac
done
for s in $(echo "$SETS" | tr ',' ' '); do
  case "$s" in
    menu|lobby|casino|lounge|party|racing|tense|sporty|sneaky|results) ;;
    *) [ -d "games/$s" ] || grep -q "^	\"$s\": preload" scripts/game.gd || { echo "unknown set or game id: $s"; exit 1; } ;;
  esac
done
NF=$(echo "$CREDIT" | awk -F'|' '{print NF}')
[ "$NF" = 5 ] || { echo "credit needs 5 fields: title | author | source URL | licence | licence URL"; exit 1; }
field() { echo "$CREDIT" | awk -F'|' -v i="$1" '{gsub(/^[ \t]+|[ \t]+$/, "", $i); print $i}'; }
TITLE=$(field 1); LIC=$(field 4)
case "$(echo "$LIC" | tr 'a-z' 'A-Z')" in
  *NC*|*ND*|*PERSONAL*) echo "licence '$LIC' is not allowed (no NC / ND / personal use)"; exit 1 ;;
  *SA*) echo "licence '$LIC' is share-alike: skip it unless the owner said it's fine"; exit 1 ;;
  *CC0*|*"CC BY"*|*PUBLIC\ DOMAIN*) ;;
  *) echo "licence '$LIC' unknown: only CC0 and CC BY 3.0/4.0"; exit 1 ;;
esac
command -v ffmpeg >/dev/null || { echo "needs ffmpeg"; exit 1; }
TMP=$(mktemp -d "${TMPDIR:-/tmp}/add_music.XXXXXX")
trap 'rm -rf "$TMP"' EXIT
case "$SRC" in
  http://*|https://*) curl -sfL -A "Mozilla/5.0 (X11; Linux x86_64)" -o "$TMP/in" "$SRC" ;;
  *) cp "$SRC" "$TMP/in" ;;
esac
KIND=$(file -b "$TMP/in")
case "$KIND" in
  *[Aa]udio*|*Ogg*|*MPEG*|*WAVE*|*FLAC*) ;;
  *) echo "not audio: $KIND"; exit 1 ;;
esac
NAME=$(echo "$TITLE" | sed 's/[^A-Za-z0-9]\{1,\}/_/g; s/^_//; s/_$//').ogg
OUT="audio/music/$NAME"
if [ -e "$OUT" ] && [ "$FORCE" = 0 ]; then echo "$OUT exists (--force to replace)"; exit 1; fi
DUR=$(ffprobe -v error -show_entries format=duration -of csv=p=0 "$TMP/in")
AF="loudnorm=I=-16:TP=-1.5:LRA=11"
TRIM=""
if [ "$(awk -v d="$DUR" -v m="$MAX" 'BEGIN{print (d > m + 10) ? 1 : 0}')" = 1 ]; then
  AF="afade=t=out:st=$(awk -v m="$MAX" 'BEGIN{print m - 5}'):d=5,$AF"
  TRIM="-t $MAX"
fi
# shellcheck disable=SC2086
ffmpeg -y -hide_banner -loglevel error -i "$TMP/in" $TRIM -map_metadata -1 -vn -af "$AF" -ar 44100 -ac 2 \
  -c:a libvorbis -q:a 1 "$TMP/out.ogg"
mkdir -p audio/music
mv "$TMP/out.ogg" "$OUT"
grep -v "^$NAME |" audio/music.txt > "$TMP/manifest" || true
echo "$NAME | $SETS | $CREDIT" | sed 's/ *| */ | /g' >> "$TMP/manifest"
cp "$TMP/manifest" audio/music.txt
echo "added $OUT ($(du -k "$OUT" | cut -f1) KB, $(printf '%.0f' "$DUR") s source) to: $SETS"
echo "next: godot --headless --path . --import && LAB_PORT=78xx ./lab.sh music_pick"
