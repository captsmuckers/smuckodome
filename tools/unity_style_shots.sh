#!/usr/bin/env bash
# The art style test's screenshots (Game/World/ArtLook.cs): one scene, one look, under its own Xvfb. A dedicated server
# in MODE, one windowed --bot client with --art=LOOK (0 = the normal look with the props corner) taking --shot pictures,
# and BOTS headless --bot clients (so there are characters about). Builds: port/unity/Builds/{LinuxServer,LinuxClient}.
# Usage: LAB_PORT=7850 tools/unity_style_shots.sh LOOK MODE OUTPREFIX SHOT_AT[,..] [--shot-cam=..] [extra server args]
#   e.g. tools/unity_style_shots.sh A lobby ~/shots/A_yard 14,20 "--shot-cam=17:6,3,-3,6.5,0.6,-9"
#   CLIENT_ARGS="--chat-demo": extra args for the windowed client.
#   MODE lobby + server arg --casino-smoke: the bots (and this window) are taken into the casino.
# Writes OUTPREFIX_N.png (N = 1..) and OUTPREFIX_client.log (with the --perf-log frame times). Stops what it started.
set -u
REPO="$(cd "$(dirname "$0")/.." && pwd)"
B="$REPO/port/unity/Builds"
SRV="$B/LinuxServer/SmuckoDomeServer.x86_64"; CLI="$B/LinuxClient/SmuckoDome.x86_64"
LOOK=${1:?look}; MODE=${2:?mode}; OUT=${3:?outprefix}; AT=${4:?shot times}; shift 4
CAM=(); if [[ ${1:-} == --shot-cam=* ]]; then CAM=("$1"); shift; fi
PORT=${LAB_PORT:?set LAB_PORT}
if (( PORT < 7850 || PORT > 7869 )); then echo "LAB_PORT must be 7850-7869" >&2; exit 2; fi
BOTS=${BOTS:-2}; DN=${DISPLAY_N:-79}
[[ -x $SRV && -x $CLI ]] || { echo "no builds in $B" >&2; exit 1; }
mkdir -p "$(dirname "$OUT")"
TMP=$(mktemp -d /tmp/style_shots.XXXXXX)
pids=()
cleanup() { for p in "${pids[@]}"; do kill "$p" 2>/dev/null; done; sleep 1; for p in "${pids[@]}"; do kill -9 "$p" 2>/dev/null; done; rm -rf "$TMP"; }
trap cleanup EXIT
[ -e /tmp/.X11-unix/X$DN ] && { echo "display :$DN is taken" >&2; exit 1; }
Xvfb :$DN -screen 0 1280x720x24 -nolisten tcp >/dev/null 2>&1 &
pids+=($!); sleep 2
IFS=, read -ra ts <<<"$AT"
last=${ts[-1]}; paths=""
for i in "${!ts[@]}"; do paths+="${paths:+,}${OUT}_$((i + 1)).png"; done
QA=$((last + 8))
mkdir -p "$TMP/srv" "$TMP/cli"
XDG_CONFIG_HOME="$TMP/srv" "$SRV" -batchmode -nographics -logFile "$TMP/server.log" -- --server --port="$PORT" --mode="$MODE" --no-intro --quit-after=$((QA + 5)) "$@" >/dev/null 2>&1 &
pids+=($!); sleep 3
DISPLAY=:$DN PULSE_SERVER=unix:/nonexistent XDG_CONFIG_HOME="$TMP/cli" "$CLI" -screen-width 1280 -screen-height 720 -screen-fullscreen 0 \
	-logFile "${OUT}_client.log" -- --join=127.0.0.1:"$PORT" --name=Smucko --bot --bot-vote=none --mute --no-update --no-intro --perf-log \
	--art="$LOOK" --shot="$paths" --shot-at="$AT" --quit-after=$QA "${CAM[@]}" ${CLIENT_ARGS:-} >/dev/null 2>&1 &
pids+=($!); CPID=$!
for i in $(seq 1 "$BOTS"); do
	mkdir -p "$TMP/b$i"
	PULSE_SERVER=unix:/nonexistent XDG_CONFIG_HOME="$TMP/b$i" "$CLI" -batchmode -nographics -logFile "$TMP/bot$i.log" -- \
		--join=127.0.0.1:"$PORT" --name="Bot$i" --bot --bot-vote=none --mute --no-update --quit-after=$QA >/dev/null 2>&1 &
	pids+=($!); sleep 0.3
done
wait "$CPID"
n=0; for p in ${paths//,/ }; do [[ -s $p ]] && n=$((n + 1)); done
exc=$(grep -hE "Exception|NullReference" "${OUT}_client.log" "$TMP"/*.log | sort | uniq -c | sort -rn | head -5)
echo "shots: $n/${#ts[@]}  $(grep -m1 -h "ArtLook:" "${OUT}_client.log" | sed 's/^.*ArtLook/ArtLook/')"
[[ -n $exc ]] && { echo "exceptions:"; echo "$exc"; }
exit 0
