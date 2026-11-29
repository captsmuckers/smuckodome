#!/bin/sh
# Wall audit (scripts/wall_audit.gd) in every mode: can a flung player leave the map?
#   LAB_PORT=7880 tools/wall_audit.sh [mode ...]     (4 at a time on LAB_PORT+1..+4)
# Extra godot args (e.g. --walls-stage=2) go in WALLS_ARGS.
cd "$(dirname "$0")/.."
base="${LAB_PORT:-7880}"
modes="$*"
if [ -z "$modes" ]; then
  modes="lobby $(sed -n 's/^\t"\([a-z_]*\)": preload("res:\/\/scripts\/modes.*/\1/p' scripts/game.gd | grep -vx 'lobby\|lab' | tr '\n' ' ')"
  for d in games/*/; do
    d=${d%/}; d=${d#games/}
    case "$d" in _*) ;; *) modes="$modes $d" ;; esac
  done
fi
out="$(mktemp -d)"
i=0
for m in $modes; do
  port=$((base + 1 + i % 4))
  (
    timeout 300 godot --headless --path . --fixed-fps 60 -- --host --port="$port" --name=Lab --mode="$m" --lab=walls $WALLS_ARGS 2>&1 \
      | grep -E "^LAB|SCRIPT ERROR" | grep -v Jolt > "$out/$m"
    grep -q "^LAB" "$out/$m" || echo "LAB walls FAIL no result ($m)" >> "$out/$m"
  ) &
  i=$((i + 1))
  [ $((i % 4)) -eq 0 ] && wait
done
wait
for m in $modes; do cat "$out/$m"; done
rm -rf "$out"
