#!/bin/sh
# Everything: the built-in lab scenarios (./lab.sh) plus every add-on game's own labs (META.labs) and
# smoke match. Prints only problems and a summary. Runs in parallel (tools/lab_parallel.sh: one worker per
# CPU, each on its own port from LAB_PORT, in 7800-7899; timing-sensitive labs alone at the end; failures
# rerun alone and shown as FLAKY if they pass then). JOBS=1 runs one at a time like the old suite.
#   LAB_PORT=7800 [JOBS=12] tools/all_tests.sh [--dry-run]
cd "$(dirname "$0")/.."
labs=$(sed -n 's/^for s in \${@:-\(.*\)}; do$/\1/p' lab.sh)
games=""
for d in games/*/; do
  g=$(basename "$d")
  case "$g" in _*) continue ;; esac
  games="$games game:$g"
done
exec tools/lab_parallel.sh "$@" $labs $games
