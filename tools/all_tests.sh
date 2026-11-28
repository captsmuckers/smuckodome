#!/bin/sh
# Everything: the built-in lab scenarios (./lab.sh) plus every add-on game's own labs (META.labs) and
# smoke match. Prints only problems and a summary. Use your own LAB_PORT.
#   LAB_PORT=7799 tools/all_tests.sh
cd "$(dirname "$0")/.."
PORT="${LAB_PORT:-7799}"
out=$(LAB_PORT="$PORT" ./lab.sh 2>&1)
n=$(echo "$out" | grep -c "^LAB")
bad=$(echo "$out" | grep -E "SCRIPT ERROR|FAIL|\"ok\":false|\"pass\":false")
echo "built-in labs: $n ran"
[ -n "$bad" ] && echo "$bad" | cut -c1-200 | sed 's/^/  PROBLEM /'
for d in games/*/; do
  g=$(basename "$d")
  case "$g" in _*) continue ;; esac
  r=$(LAB_PORT="$PORT" tools/check_game.sh "$g" --no-shot 2>&1)
  echo "$r" | grep -E "FAIL" | grep -v "files outside" | cut -c1-200 | sed "s/^/  $g /"
  echo "$r" | tail -1 | sed "s/^/  $g: /"
done
