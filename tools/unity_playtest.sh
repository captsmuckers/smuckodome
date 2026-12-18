#!/usr/bin/env bash
# Unity port playtest smoke (the real multi-client path): a dedicated Linux server starting in the yard, one windowed
# --bot client under its own Xvfb, and N headless --bot clients. Every client votes the modes in MODES in order (one per
# fresh yard: --bot-vote=a,b,c), so each mode is reached through the vote, played to its results card, and everyone goes
# back to the yard. Per mode: started / results card / back in the yard, mid-match shots of the Xvfb screen, and at the
# end any exception or "dropped a bad message" in any log. Every 10 s each process's RSS goes to rss.csv and each client
# logs a perf line (--perf-log: frame ms, managed heap, GameObject / material / mesh counts) to spot leaks across modes.
# Usage: LAB_PORT=7850 tools/unity_playtest.sh MODES OUTDIR [extra server args, e.g. --casino-smoke]
#   MODES: comma list of mode ids. A shot of the yard (OUTDIR/yard_<TAG>.png) is taken before the first vote lands.
#   SHOTS="25,45": seconds after a mode loads to grab the screen (OUTDIR/<mode>_N.png).
#   BOTS=3 (headless), MODE_TIMEOUT=900 (s per mode), DISPLAY_N=78 (the Xvfb display).
# Builds: port/unity/Builds/{LinuxServer,LinuxClient}/. Uses LAB_PORT only. Stops everything it started by PID.
# Each process gets its own XDG_CONFIG_HOME under OUTDIR (no shared wallets / settings, ~/.config untouched).
set -u
REPO="$(cd "$(dirname "$0")/.." && pwd)"
B="$REPO/port/unity/Builds"
SRV="$B/LinuxServer/SmuckoDomeServer.x86_64"; CLI="$B/LinuxClient/SmuckoDome.x86_64"
MODES=${1:?usage: unity_playtest.sh MODES OUTDIR}; OUT=${2:?usage: unity_playtest.sh MODES OUTDIR}; shift 2
PORT=${LAB_PORT:?set LAB_PORT}
if (( PORT >= 9960 && PORT <= 9980 )); then echo "prod port" >&2; exit 2; fi
BOTS=${BOTS:-3}; MT=${MODE_TIMEOUT:-900}; DN=${DISPLAY_N:-78}; SHOTS=${SHOTS:-25,45}
[[ -x $SRV && -x $CLI ]] || { echo "no builds in $B" >&2; exit 1; }
mkdir -p "$OUT/logs"
L="$OUT/logs"; T=$(date +%H%M%S); TAG=${TAG:-run$T}
pids=()
cleanup() { for p in "${pids[@]}"; do kill "$p" 2>/dev/null; done; sleep 1; for p in "${pids[@]}"; do kill -9 "$p" 2>/dev/null; done; }
trap cleanup EXIT
say() { printf '[%4ds] %s\n' "$SECONDS" "$*"; }
cfg() { mkdir -p "$OUT/cfg/$1"; echo "$OUT/cfg/$1"; }

[ -e /tmp/.X11-unix/X$DN ] && { echo "display :$DN is taken" >&2; exit 1; }
Xvfb :$DN -screen 0 1280x720x24 -nolisten tcp >"$L/${TAG}_xvfb.log" 2>&1 &
pids+=($!); sleep 2
QA=$(( 100000 ))
XDG_CONFIG_HOME=$(cfg server) "$SRV" -batchmode -nographics -logFile "$L/${TAG}_server.log" -- --server --port="$PORT" --mode=lobby --quit-after=$QA "$@" &
pids+=($!); SPID=$!
sleep 3
DISPLAY=:$DN PULSE_SERVER=unix:/nonexistent XDG_CONFIG_HOME=$(cfg client) "$CLI" -screen-width 1280 -screen-height 720 -screen-fullscreen 0 \
	-logFile "$L/${TAG}_client.log" -- --join=127.0.0.1:"$PORT" --name=Smucko --bot --bot-vote="$MODES" --perf-log --mute --no-update &
pids+=($!); CPID=$!
cpids=("$CPID")
for i in $(seq 1 "$BOTS"); do
	PULSE_SERVER=unix:/nonexistent XDG_CONFIG_HOME=$(cfg bot$i) "$CLI" -batchmode -nographics -logFile "$L/${TAG}_bot$i.log" -- \
		--join=127.0.0.1:"$PORT" --name="Bot$i" --bot --bot-vote="$MODES" --perf-log --mute --no-update &
	pids+=($!); cpids+=($!)
	sleep 0.5
done
logs=("$L/${TAG}_client.log"); for i in $(seq 1 "$BOTS"); do logs+=("$L/${TAG}_bot$i.log"); done
echo "t,server,client$(for i in $(seq 1 "$BOTS"); do printf ',bot%d' "$i"; done)" >"$L/${TAG}_rss.csv"
rss() { awk '/VmRSS/{print int($2/1024)}' "/proc/$1/status" 2>/dev/null || echo 0; }
sample() { local row="$SECONDS,$(rss "$SPID")"; for p in "${cpids[@]}"; do row+=",$(rss "$p")"; done; echo "$row" >>"$L/${TAG}_rss.csv"; }
next_sample=0
# wait until COND (a command) holds, sampling RSS; false after LIMIT s
wait_for() {
	local limit=$1; shift; local until=$((SECONDS + limit))
	while (( SECONDS < until )); do
		(( SECONDS >= next_sample )) && { sample; next_sample=$((SECONDS + 10)); }
		"$@" && return 0
		kill -0 "$SPID" 2>/dev/null || { say "server died"; return 1; }
		sleep 1
	done
	return 1
}
cnt() { local c; c=$(grep -c "$1" "$2" 2>/dev/null); echo "${c:-0}"; }
all_have() { local pat=$1 n=$2; for f in "${logs[@]}"; do (( $(cnt "$pat" "$f") >= n )) || return 1; done; return 0; }
joined() { (( $(cnt "joined (peer" "$L/${TAG}_server.log") >= BOTS + 1 )); }
wait_for 60 joined || say "not everyone joined"
say "joined: $(cnt "joined (peer" "$L/${TAG}_server.log")"
sleep 2; import -display :$DN -window root "$OUT/yard_${TAG}.png" 2>/dev/null
RES="$OUT/results.tsv"
[ -f "$RES" ] || printf 'run\tmode\tstarted\tcard\tback_in_yard\tsecs\n' >"$RES"
n_lobby=1   # every client logs "Mode loaded: lobby" on the first yard
n_card=0
IFS=, read -r -a ML <<<"$MODES"
IFS=, read -r -a SL <<<"$SHOTS"
for m in "${ML[@]}"; do
	t0=$SECONDS
	started=no; card=no; back=no
	if wait_for 120 all_have "Mode loaded: $m" 1; then started=yes; fi
	say "$m started: $started"
	if [[ $started == yes ]]; then
		ts=$SECONDS; k=1
		for s in "${SL[@]}"; do
			wait_for $(( ts + s - SECONDS > 0 ? ts + s - SECONDS : 0 )) false
			all_have "Results card:" $((n_card + 1)) && break
			f="$OUT/${m}_$k.png"; [[ -e $f ]] && f="$OUT/${m}_${TAG}_$k.png"
			import -display :$DN -window root "$f" 2>/dev/null && say "shot $f"
			k=$((k + 1))
		done
		if wait_for "$MT" all_have "Results card:" $((n_card + 1)); then card=yes; fi
		n_card=$(cnt "Results card:" "$L/${TAG}_client.log")
		say "$m card: $card ($(grep "Results card:" "$L/${TAG}_client.log" | tail -1 | sed 's/^.*Results card: //'))"
		if wait_for 120 all_have "Mode loaded: lobby" $((n_lobby + 1)); then back=yes; n_lobby=$((n_lobby + 1)); fi
		say "$m back in the yard: $back"
	fi
	printf '%s\t%s\t%s\t%s\t%s\t%d\n' "$TAG" "$m" "$started" "$card" "$back" $((SECONDS - t0)) >>"$RES"
	[[ $back == yes ]] || { say "stopping: $m did not come back to the yard"; break; }
done
sample
say "errors:"
grep -hcE "Exception|NullReference|dropped a bad message" "$L/${TAG}"_*.log | paste -sd' '
grep -hE "Exception|NullReference|dropped a bad message" "$L/${TAG}"_*.log | sed 's/^\[[0-9:]*\] //' | sort | uniq -c | sort -rn | head -12
say "perf (first / last per client):"
for f in "${logs[@]}"; do echo "$(basename "$f"): $(grep -m1 'perf:' "$f" | sed 's/^.*perf: //')  ->  $(grep 'perf:' "$f" | tail -1 | sed 's/^.*perf: //')"; done
say "rss MB first/last: $(sed -n 2p "$L/${TAG}_rss.csv")  ->  $(tail -1 "$L/${TAG}_rss.csv")"
echo "logs: $L/${TAG}_*"
