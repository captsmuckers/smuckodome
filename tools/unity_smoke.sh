#!/usr/bin/env bash
# Unity port smoke (port/PHASE2.md step 6, port/PHASE4.md P4-S-RUN-02 / S-SMOKE): the dedicated Linux server build in a
# mode + N --bot Linux client builds for SECS seconds on LAB_PORT. Pass: no exceptions in any log and the server logged
# "joined (peer" N times. A results card, when the match ended in time, is printed (and must be on every client).
# Usage: LAB_PORT=7850 tools/unity_smoke.sh [--mode=ID] [--bots=N] [--secs=S] [extra server args, e.g. --short]
#        LAB_PORT=7850 tools/unity_smoke.sh [secs]         (the step 6 form: the lobby, 3 bots)
#   --card: also FAIL unless every client logged the same results card (a whole match in SECS).
#   BUILD=1: build both first (Unity -batchmode ... BuildScripts.LinuxServer / LinuxClient; UNITY=path to the editor).
# Builds live in port/unity/Builds/{LinuxServer,LinuxClient}/ (git-ignored). Everything started is stopped by PID.
set -u
cd "$(dirname "$0")/../port/unity"
MODE=lobby; BOTS=3; SECS=50; CARD=0; extra=()
for a in "$@"; do
	case "$a" in
		--mode=*) MODE=${a#--mode=} ;;
		--bots=*) BOTS=${a#--bots=} ;;
		--secs=*) SECS=${a#--secs=} ;;
		--card) CARD=1 ;;
		[0-9]*) SECS=$a ;;
		*) extra+=("$a") ;;
	esac
done
PORT=${LAB_PORT:?set LAB_PORT}
if (( PORT >= 9960 && PORT <= 9980 )); then echo "prod port" >&2; exit 2; fi
UNITY=${UNITY:-$(command -v Unity || echo ~/Unity/Hub/Editor/6000.3.30f1/Editor/Unity)}
if [[ ${BUILD:-0} == 1 ]]; then
	for m in LinuxServer LinuxClient; do
		"$UNITY" -batchmode -nographics -quit -projectPath . -executeMethod SmuckoDome.Editor.BuildScripts.$m -logFile "/tmp/unity_build_$m.log" \
			|| { echo "build $m failed (log /tmp/unity_build_$m.log)"; exit 1; }
	done
fi
SRV=Builds/LinuxServer/SmuckoDomeServer.x86_64; CLI=Builds/LinuxClient/SmuckoDome.x86_64
[[ -x $SRV && -x $CLI ]] || { echo "no builds (run with BUILD=1)"; exit 1; }
LOGD=$(mktemp -d /tmp/unity_smoke.XXXXXX)
pids=()
cleanup() { for p in "${pids[@]}"; do kill "$p" 2>/dev/null; done; }
trap cleanup EXIT
"$SRV" -batchmode -nographics -logFile "$LOGD/server.log" -- --server --port="$PORT" --mode="$MODE" --quit-after=$((SECS + 10)) "${extra[@]}" &
pids+=($!)
for i in $(seq 1 "$BOTS"); do
	"$CLI" -batchmode -nographics -logFile "$LOGD/bot$i.log" -- --join=127.0.0.1:"$PORT" --name="Bot$i" --bot --bot-vote=none --quit-after="$SECS" &
	pids+=($!)
	sleep 0.5
done
sleep "$SECS"
sleep 3
joined=$(grep -c "joined (peer" "$LOGD/server.log")
exc=$(grep -hE "Exception|NullReference|error CS" "$LOGD"/*.log | sort | uniq -c | sort -rn | head -5)
mode_line=$(grep -m1 -hE "\] Mode: " "$LOGD/server.log" | sed "s/^.*\] Mode: /Mode: /")
card=$(grep -h "Results card:" "$LOGD/server.log" | head -1 | sed 's/^.*Results card: //')
cards_ok=1
# a card the server wrote only after every client had left (the match ended because they quit: Deadline's wipe)
# reached nobody: nothing to compare
card_n=$(grep -n "Results card:" "$LOGD/server.log" | head -1 | cut -d: -f1)
left_n=$(grep -n " left\.$" "$LOGD/server.log" | tail -1 | cut -d: -f1)
left_c=$(grep -c " left\.$" "$LOGD/server.log")
late=0
[[ -n $card && -n $left_n && $left_c -ge $BOTS && $card_n -gt $left_n ]] && late=1
for i in $(seq 1 "$BOTS"); do
	[[ $late == 1 ]] && break
	c=$(grep -h "Results card:" "$LOGD/bot$i.log" | head -1 | sed 's/^.*Results card: //')
	[[ "$c" == "$card" ]] || cards_ok=0
done
echo "$mode_line   joined: $joined (want $BOTS)"
[[ -n $card && $late == 1 ]] && echo "results card: $card (after every client left: not compared)"
[[ -n $card && $late == 0 ]] && echo "results card: $card (every client: $([[ $cards_ok == 1 ]] && echo same || echo DIFFERENT))"
[[ -n $exc ]] && { echo "exceptions:"; echo "$exc"; }
echo "logs: $LOGD"
ok=1
[[ $joined -ge $BOTS && -z $exc ]] || ok=0
[[ -n $card && $cards_ok == 0 ]] && ok=0
[[ $CARD == 1 && ( -z $card || $late == 1 ) ]] && { echo "no results card within ${SECS}s"; ok=0; }
[[ $ok == 1 ]] && { echo "SMOKE OK"; exit 0; }
echo "SMOKE FAIL"; exit 1
