#!/usr/bin/env bash
# Regenerate the Unity-port golden data (port/golden/<area>/*.json) from the real GDScript code.
#   tools/port_export.sh              all areas (tools/port_export/*.gd)
#   tools/port_export.sh rng blackjack
# Headless, no display, no network, no ports. Deterministic: run it twice, `git diff port/golden` stays empty.
# Exit code 0 only if every area wrote its cases and Godot printed no script error.
set -uo pipefail
cd "$(dirname "$0")/.."
GODOT="${GODOT:-godot}"
t0=$(date +%s)
out="$("$GODOT" --headless --path . --script res://tools/port_export.gd -- --no-patch "$@" 2>&1)"
rc=$?
printf '%s\n' "$out" | grep -v -e '^Godot Engine v' -e '^$'
if printf '%s\n' "$out" | grep -qE 'SCRIPT ERROR|^ERROR:|Parse Error'; then
	echo "port_export: Godot reported errors above: the golden data may be incomplete"
	[ "$rc" = 0 ] && rc=1
fi
echo "port_export: done in $(( $(date +%s) - t0 ))s (exit $rc)"
exit "$rc"
