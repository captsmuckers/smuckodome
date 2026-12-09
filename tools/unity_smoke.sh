#!/usr/bin/env bash
# Unity port smoke (port/PHASE2.md step 6): the dedicated Linux server build + 3 --bot Linux client builds for SECS
# seconds on LAB_PORT, then: no exceptions in any log and the server logged "joined (peer" 3 times.
# Usage: LAB_PORT=7820 tools/unity_smoke.sh [secs=50] [extra server args, e.g. --short]
#   BUILD=1: build both first (Unity -batchmode ... BuildScripts.LinuxServer / LinuxClient; UNITY=path to the editor).
# Builds live in port/unity/Builds/{LinuxServer,LinuxClient}/ (git-ignored). Everything started is stopped by PID.
set -u
cd "$(dirname "$0")/../port/unity"
SECS=${1:-50}; shift $(( $# > 0 ? 1 : 0 ))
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
"$SRV" -batchmode -nographics -logFile "$LOGD/server.log" -- --server --port="$PORT" --mode=lobby --quit-after=$((SECS + 10)) "$@" &
pids+=($!)
for i in 1 2 3; do
	"$CLI" -batchmode -nographics -logFile "$LOGD/bot$i.log" -- --join=127.0.0.1:"$PORT" --name="Bot$i" --bot --quit-after="$SECS" &
	pids+=($!)
	sleep 0.5
done
sleep "$SECS"
sleep 3
joined=$(grep -c "joined (peer" "$LOGD/server.log")
exc=$(grep -hE "Exception|NullReference|error CS" "$LOGD"/*.log | sort | uniq -c | sort -rn | head -5)
echo "joined: $joined (want 3)"
[[ -n $exc ]] && { echo "exceptions:"; echo "$exc"; }
echo "logs: $LOGD"
[[ $joined -ge 3 && -z $exc ]] && { echo "SMOKE OK"; exit 0; }
echo "SMOKE FAIL"; exit 1
