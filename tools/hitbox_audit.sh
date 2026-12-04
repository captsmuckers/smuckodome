#!/bin/sh
# Collider vs mesh audit (scripts/hitbox_audit.gd) in every mode: colliders that stick out of what you see
# (invisible blockers) and solid-looking things paint/balls pass through. Report only (FAIL lines are listed,
# nothing is fixed). The paintball maps have their own labs in lab.sh (hitbox_paintball_<map>).
#   LAB_PORT=7870 tools/hitbox_audit.sh [mode ...]     (3 at a time on LAB_PORT+1, +3, +5)
#   SUMMARY=1: one line per mode (counts + the 3 worst of each kind)
cd "$(dirname "$0")/.."
base="${LAB_PORT:-7870}"
modes="$*"
if [ -z "$modes" ]; then
  modes="lobby $(sed -n 's/^\t"\([a-z_]*\)": preload("res:\/\/scripts\/modes.*/\1/p' scripts/game.gd | grep -vx 'lobby\|lab\|paintball' | tr '\n' ' ')"
  for d in games/*/; do
    d=${d%/}; d=${d#games/}
    case "$d" in _*) ;; *) modes="$modes $d" ;; esac
  done
fi
out="$(mktemp -d)"
i=0
for m in $modes; do
  port=$((base + 1 + 2 * (i % 3)))
  (
    timeout 300 godot --headless --path . --fixed-fps 60 -- --host --port="$port" --name=Lab --mode="$m" --lab="hitbox_$m" 2>&1 \
      | grep -E "^LAB|SCRIPT ERROR" | grep -v Jolt > "$out/$m"
    grep -q "^LAB" "$out/$m" || echo "LAB hitbox_$m FAIL no result" >> "$out/$m"
  ) &
  i=$((i + 1))
  [ $((i % 3)) -eq 0 ] && wait
done
wait
for m in $modes; do
  if [ "${SUMMARY:-0}" = 1 ]; then
    python3 - "$out/$m" <<'EOF'
import json, sys
for l in open(sys.argv[1]):
    if not l.startswith("LAB") or "{" not in l:
        print(l.rstrip()); continue
    d = json.loads(l[l.index("{"):])
    def top(k):
        return "; ".join("%s @%s %s %.1fm2 %.2fm" % (r["name"][:24], r["at"], r["size"], r["area"], r["max"]) for r in d[k][:3])
    print("%-20s phantom %3d  thru %3d | phantom: %s | thru: %s" % (d["mode"], len(d["phantom"]), len(d["thru"]), top("phantom"), top("thru")))
EOF
  else
    cat "$out/$m"
  fi
done
rm -rf "$out"
