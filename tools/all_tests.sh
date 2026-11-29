#!/bin/sh
# Everything: the built-in lab scenarios (./lab.sh) plus every add-on game's own labs (META.labs) and
# smoke match. Prints only problems and a summary. Use your own LAB_PORT.
#   LAB_PORT=7799 tools/all_tests.sh
cd "$(dirname "$0")/.."
PORT="${LAB_PORT:-7799}"
out=$(LAB_PORT="$PORT" ./lab.sh 2>&1)
n=$(echo "$out" | grep -c "^LAB")
bad=$(echo "$out" | grep -E "SCRIPT ERROR|FAIL|\"ok\":false|\"pass\":false|Couldn't create an ENet host")
# Every scenario in lab.sh's list must print a LAB line; a silent one (crash, port clash) is a failure too.
want=$(sed -n 's/^for s in \${@:-\(.*\)}; do$/\1/p' lab.sh)
missing=""
for s in $want; do
  echo "$out" | grep -q "^LAB $s " || missing="$missing $s"
done
echo "built-in labs: $n ran of $(echo $want | wc -w)"
[ -n "$bad" ] && echo "$bad" | cut -c1-200 | sed 's/^/  PROBLEM /'
[ -n "$missing" ] && echo "  PROBLEM no result from:$missing"
for d in games/*/; do
  g=$(basename "$d")
  case "$g" in _*) continue ;; esac
  r=$(LAB_PORT="$PORT" tools/check_game.sh "$g" --no-shot 2>&1)
  echo "$r" | grep -E "FAIL" | grep -v "files outside" | cut -c1-200 | sed "s/^/  $g /"
  echo "$r" | tail -1 | sed "s/^/  $g: /"
done
