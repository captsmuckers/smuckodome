#!/bin/sh
# Checks an add-on mini-game in games/<id>/ the way the maintainer will before merging it.
#   LAB_PORT=7899 tools/check_game.sh <id> [--no-shot]
# 1. Only files inside games/<id>/ changed (compared with master).
# 2. META is valid and the game registers (shows up in the vote menu).
# 3. Smoke test: 4 bots play the whole best-of-3 match headless; it must end with a result.
# 4. Every extra test in META.labs prints its LAB line.
# 5. The lobby vote tests still pass.
# 6. No SCRIPT ERROR anywhere.
# 7. Takes the vote-menu picture games/<id>/level.png (muted window, closes by itself; skip with --no-shot).
# Exit code 0 = ready for review.
cd "$(dirname "$0")/.."
id="$1"; shot=1; [ "$2" = "--no-shot" ] && shot=0
[ -z "$id" ] && { sed -n '2,3p' "$0"; exit 2; }
PORT="${LAB_PORT:-7899}"
fail=0
ok() { echo "  ok    $1"; }
bad() { echo "  FAIL  $1"; fail=1; }
log="$(mktemp)"
trap 'rm -f "$log"' EXIT

echo "Checking games/$id"
[ -f "games/$id/game.gd" ] || { bad "games/$id/game.gd is missing (tools/new_game.sh makes one)"; exit 1; }

# 0. Not just the template
if grep -q "KIDDIE POOL" "games/$id/game.gd"; then bad "games/$id/game.gd is still the template's kiddie-pool game: replace it with yours"; fi

# 1. Scope
if git rev-parse --verify -q master >/dev/null; then
  base=$(git merge-base master HEAD)
  outside=$( (git diff --name-only "$base"; git diff --name-only; git ls-files --others --exclude-standard) | sort -u | grep -v "^games/$id/" )
  if [ -n "$outside" ]; then bad "files outside games/$id/ changed (ask the maintainer about these):"; echo "$outside" | sed 's/^/          /'
  else ok "only games/$id/ changed"; fi
fi

run() {  # run <lab> : headless host on our port, output to $log
  # (800 s wall, was 400: critter_balance (112 fights) took 411 s with the machine loaded ~2x by a parallel run, and
  # printed no LAB line. That's CPU load, not a hang: every lab ends itself on game time.)
  timeout 800 godot --headless --path . --fixed-fps 60 -- --host --port="$PORT" --name=Check --mode="$id" --lab="$1" >"$log" 2>&1
}
errors() { grep -E "SCRIPT ERROR|Parse Error|Compile Error|skipped:" "$log" | grep -v Jolt | sort | uniq -c | head -8; }

# 2 + 3. Registers, and the smoke match ends
run smoke
if grep -q "skipped:" "$log"; then bad "META problem: $(grep -o 'skipped: .*' "$log" | head -1)"; fi
if grep -qE "Mode: (LOBBY|THE YARD)" "$log" && ! grep -q "^LAB smoke" "$log"; then bad "the game didn't load (the server fell back to the lobby)"; fi
line=$(grep "^LAB smoke" "$log" | head -1)
case "$line" in
  "") bad "smoke test printed nothing" ;;
  *FAIL*) bad "$line" ;;
  *) ok "smoke match: ${line#LAB smoke }" ;;
esac
e=$(errors); [ -n "$e" ] && { bad "script errors in the smoke test:"; echo "$e" | sed 's/^/          /'; }

# 4. The game's own labs
labs=$(sed -n 's/.*"labs": *\[\(.*\)\].*/\1/p' "games/$id/game.gd" | tr -d '" ' | tr ',' ' ')
for l in $labs; do
  run "$l"
  line=$(grep "^LAB $l" "$log" | head -1)
  if [ -z "$line" ]; then bad "lab $l printed no LAB line"
  elif echo "$line" | grep -qi fail; then bad "$line"
  else ok "lab $line"; fi
  e=$(errors); [ -n "$e" ] && { bad "script errors in lab $l:"; echo "$e" | sed 's/^/          /'; }
done

# 5. Lobby still fine with this game in it
out=$(LAB_PORT="$PORT" ./lab.sh vote vote_random 2>&1)
if [ "$(echo "$out" | grep -c '^LAB vote')" -ge 2 ] && ! echo "$out" | grep -qE "SCRIPT ERROR|FAIL"; then ok "lobby vote tests"
else bad "lobby vote tests:"; echo "$out" | head -5 | sed 's/^/          /'; fi

# 7. Picture
if [ "$shot" = 1 ]; then
  if [ -z "$DISPLAY$WAYLAND_DISPLAY" ]; then echo "  skip  level picture (no display; run with a display or ask the maintainer)"
  else
    cam=$(sed -n 's/.*"shot_cam": *"\([^"]*\)".*/\1/p' "games/$id/game.gd" | head -1)
    ca=""; [ -n "$cam" ] && ca="--cam=$cam"
    timeout 40 godot --path . --resolution 960x540 -- --host --port="$PORT" --name=Shots --mode="$id" --no-intro --no-hud $ca \
      --screenshot="$PWD/games/$id/level.png" --shot-delay=4 >/dev/null 2>&1
    [ -f "games/$id/level.png" ] && ok "picture games/$id/level.png" || bad "couldn't take the level picture"
  fi
fi
[ -f "games/$id/level.png" ] || echo "  note  no games/$id/level.png yet: the vote card shows a plain colour"

echo
if [ "$fail" = 0 ]; then echo "READY FOR REVIEW: games/$id"; else echo "NOT READY: fix the FAIL lines above"; fi
exit $fail
