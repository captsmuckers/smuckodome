#!/usr/bin/env bash
# Frame-time probe for one mode, the way the 2026-12-05 PC run measured it:
#   a headless --server, N headless --bot clients, and one probed --bot client (scripts/perf_probe.gd).
# Usage: LAB_PORT=7820 tools/perf_mode.sh MODE OUT.json [bots=11] [warm=25] [secs=60] [extra probe/server args...]
#   MODE "casino" = --mode=lobby --casino-smoke (the bots are taken into SMUCKO'S).
#   PERF_WINDOW=1: the probed client renders (xvfb-run) so draw calls are counted; else it's headless.
#   PERF_SERVER_ARGS="--short": extra server args.
#   PERF_NAME=LateViewer with --perf-enter=S (casino): the probed client stays in the yard until S, then goes down.
# The probed client quits after writing OUT.json; everything this script started is stopped by PID.
set -u
cd "$(dirname "$0")/.."
MODE=${1:?mode}; OUT=${2:?out.json}; BOTS=${3:-11}; WARM=${4:-25}; SECS=${5:-60}
shift $(( $# < 5 ? $# : 5 ))
PORT=${LAB_PORT:?set LAB_PORT}
if (( PORT >= 9960 && PORT <= 9980 )); then echo "prod port" >&2; exit 2; fi
LOGD=$(mktemp -d /tmp/perf_mode.XXXXXX)
SMODE=$MODE; SEXTRA=()
if [[ $MODE == casino ]]; then SMODE=lobby; SEXTRA=(--casino-smoke); fi
pids=()
cleanup() { for p in "${pids[@]}"; do kill "$p" 2>/dev/null; done; }
trap cleanup EXIT
godot --headless --path . -- --server --port="$PORT" --mode="$SMODE" --no-intro "${SEXTRA[@]}" ${PERF_SERVER_ARGS:-} >"$LOGD/server.log" 2>&1 &
pids+=($!)
sleep 3
for i in $(seq 1 "$BOTS"); do
	godot --headless --path . -- --join=127.0.0.1 --port="$PORT" --name="Bot$i" --bot --bot-vote=none "${SEXTRA[@]}" >"$LOGD/bot$i.log" 2>&1 &
	pids+=($!)
	sleep 0.3
done
PROBE=(-- --join=127.0.0.1 --port="$PORT" --name="${PERF_NAME:-Viewer}" --bot --bot-vote=none "${SEXTRA[@]}" --perf="$OUT" --perf-warm="$WARM" --perf-secs="$SECS" "$@")
if [[ ${PERF_WINDOW:-0} == 1 ]]; then
	timeout $(( WARM + SECS + ${PERF_TIMEOUT:-400} )) xvfb-run -a godot --path . --resolution ${PERF_RES:-1920x1080} "${PROBE[@]}" >"$LOGD/viewer.log" 2>&1
else
	timeout $(( WARM + SECS + 400 )) godot --headless --path . "${PROBE[@]}" >"$LOGD/viewer.log" 2>&1
fi
grep -h "^PERF" "$LOGD/viewer.log" || { echo "no PERF line; logs in $LOGD" >&2; tail -5 "$LOGD/viewer.log" >&2; exit 1; }
echo "logs: $LOGD"
