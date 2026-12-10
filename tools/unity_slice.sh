#!/usr/bin/env bash
# Unity port, the slice (port/PHASE2.md step 12): the dedicated Linux server build in the yard + 2 Linux client builds
# as --bot players (server-driven, like Godot's --bot clients) behind --fake-lag=60,10,1. They vote Sprinkler Jump,
# are READY on the pre-match screen (bots always are), play the whole match (best of 3), get the results card and end
# back in the yard. Pass: both clients log the same results card, both load the lobby again after it, the server
# ran Sprinkler Jump, zero exceptions in any log.
# Usage: LAB_PORT=7821 tools/unity_slice.sh [max_secs=420]      BUILD=1: build both first (as tools/unity_smoke.sh).
set -u
cd "$(dirname "$0")/../port/unity"
MAX=${1:-420}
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
LOGD=$(mktemp -d /tmp/unity_slice.XXXXXX)
pids=()
cleanup() { for p in "${pids[@]}"; do kill "$p" 2>/dev/null; done; }
trap cleanup EXIT
"$SRV" -batchmode -nographics -logFile "$LOGD/server.log" -- --server --port="$PORT" --mode=lobby --quit-after=$((MAX + 20)) &
pids+=($!)
sleep 2
for i in 1 2; do
	"$CLI" -batchmode -nographics -logFile "$LOGD/client$i.log" -- --join=127.0.0.1:"$PORT" --name="Slice$i" --bot \
		--bot-vote=sprinkler_jump --fake-lag=60,10,1 --quit-after="$MAX" &
	pids+=($!)
	sleep 0.5
done
t0=$(date +%s)
# done when both clients have seen a results card and then the lobby again
done_both() {
	for i in 1 2; do
		awk '/Results card:/{c=1} c && /Mode loaded: lobby/{ok=1} END{exit !ok}' "$LOGD/client$i.log" 2>/dev/null || return 1
	done
}
until done_both; do
	(( $(date +%s) - t0 > MAX )) && break
	sleep 2
done
el=$(( $(date +%s) - t0 ))
sleep 1
c1=$(grep -h "Results card:" "$LOGD/client1.log" | tail -1 | sed 's/^.*Results card: //')
c2=$(grep -h "Results card:" "$LOGD/client2.log" | tail -1 | sed 's/^.*Results card: //')
sj=$(grep -c "Mode: SPRINKLER JUMP" "$LOGD/server.log")
exc=$(grep -hE "Exception|NullReference" "$LOGD"/*.log | sort | uniq -c | sort -rn | head -5)
echo "elapsed: ${el}s   server ran Sprinkler Jump: $sj   joined: $(grep -c 'joined (peer' "$LOGD/server.log")"
grep -hE "Vote:|Round starts|Results card:|Fake lag" "$LOGD/server.log" "$LOGD/client1.log" | cut -c1-220 | head -12
echo "client1 card: $c1"
echo "client2 card: $c2"
[[ -n $exc ]] && { echo "exceptions:"; echo "$exc"; }
echo "logs: $LOGD"
if done_both && [[ -n $c1 && "$c1" == "$c2" && $sj -ge 1 && -z $exc ]]; then echo "SLICE OK"; exit 0; fi
echo "SLICE FAIL"; exit 1
