#!/usr/bin/env bash
# Unity port, the room manager for real (port/PHASE4.md P4-S-RM-01..05, two processes instead of in-process fakes):
#   1. the Linux server and client release zips (BuildScripts.LinuxServerZip / LinuxClientZip),
#   2. the real port/roommanager (dotnet publish) with --content= that server zip,
#   3. a room created over the manager's UDP protocol ({"op":"create"}) shows up in its list ({"op":"list"}) with 0 players,
#   4. a headless Linux client (from the client zip) joins it with --bot: the list and /status.json say 1 player,
#   5. the manager's Close (POST /close?port=N) shuts it down: the room process exits and leaves the list,
#   6. a second manager with --idle-exit=IDLE: its room quits by itself once it has been empty IDLE seconds,
#   7. everything this script started is stopped by PID (rooms: only ones under this run's unpacked build folder).
# Usage: LAB_PORT=7860 tools/unity_rooms.sh          (uses LAB_PORT .. LAB_PORT+5: inside the VM's Unity range
#        7850-7869, or the PC's 7800-7849)
#   BUILD=0: reuse port/unity/Builds/Release/*.zip (default builds both first; UNITY=path to the editor).
#   IDLE=12: the idle exit for step 6.
# Pass: last line ROOMS OK (exit 0), else ROOMS FAIL with the step that failed.
set -u
REPO="$(cd "$(dirname "$0")/.." && pwd)"
PROJ="$REPO/port/unity"
PORT=${LAB_PORT:?set LAB_PORT}
if ! (( (PORT >= 7850 && PORT + 5 <= 7869) || (PORT >= 7800 && PORT + 5 <= 7849) )); then
	echo "LAB_PORT must be 7850-7864 (the VM's Unity range) or 7800-7844 (the PC's)" >&2; exit 2
fi
MPORT=$PORT; RLO=$((PORT + 1)); RHI=$((PORT + 3)); HPORT=$((PORT + 5))
IDLE=${IDLE:-12}
UNITY=${UNITY:-$(command -v Unity || echo ~/Unity/Hub/Editor/6000.3.30f1/Editor/Unity)}
DOTNET=${DOTNET:-$HOME/.dotnet/dotnet}
SRVZIP="$PROJ/Builds/Release/SmuckoDomeServer-linux-x64.zip"
CLIZIP="$PROJ/Builds/Release/SmuckoDome-linux-x64.zip"
WORK=$(mktemp -d /tmp/unity_rooms.XXXXXX)
pids=()
fails=0
say() { printf '[%3ds] %s\n' "$SECONDS" "$*"; }
ok() { say "ok    $*"; }
bad() { say "FAIL  $*"; fails=$((fails + 1)); }
die() { bad "$*"; finish; }
# rooms are the manager's children; only ever touch the ones running from this run's own unpacked build
room_pids() { pgrep -f "^$WORK/content/run/build-[^ ]*/SmuckoDomeServer.x86_64 .*--port=$1( |$)"; }
cleanup() {
	for p in "${pids[@]}"; do kill "$p" 2>/dev/null; done
	sleep 1
	for p in $(pgrep -f "^$WORK/content/run/build-" 2>/dev/null); do kill "$p" 2>/dev/null; done
}
finish() {
	cleanup
	trap - EXIT
	left=$(pgrep -f "^$WORK/" | wc -l)
	(( left > 0 )) && bad "$left process(es) from this run still running"
	echo "logs: $WORK"
	if (( fails == 0 )); then echo "ROOMS OK"; exit 0; fi
	echo "ROOMS FAIL ($fails)"; exit 1
}
trap cleanup EXIT

# --- 1. builds -------------------------------------------------------------------------------------------------------
if [[ ${BUILD:-1} == 1 ]]; then
	if [ -e "$PROJ/Temp/UnityLockfile" ] && pgrep -f "Editor/Unity .*-projectPath" >/dev/null; then die "another Unity has port/unity open"; fi
	for m in LinuxServerZip LinuxClientZip; do
		say "building $m"
		"$UNITY" -batchmode -nographics -quit -projectPath "$PROJ" -executeMethod SmuckoDome.Editor.BuildScripts.$m -logFile "$WORK/build_$m.log" \
			|| die "build $m (log $WORK/build_$m.log)"
	done
fi
[[ -f $SRVZIP && -f $CLIZIP ]] || die "no release zips in $PROJ/Builds/Release (run with BUILD=1)"
ok "zips: $(basename "$SRVZIP") $(du -h "$SRVZIP" | cut -f1), $(basename "$CLIZIP") $(du -h "$CLIZIP" | cut -f1)"
mkdir -p "$WORK/content" "$WORK/client"
cp "$SRVZIP" "$WORK/content/"
( cd "$WORK/client" && unzip -q "$CLIZIP" ) || die "unzip client"
CLI="$WORK/client/SmuckoDome/SmuckoDome.x86_64"
[[ -x $CLI ]] || die "client zip layout: no SmuckoDome/SmuckoDome.x86_64"

# --- 2. the room manager -----------------------------------------------------------------------------------------------
say "publishing port/roommanager"
"$DOTNET" publish "$REPO/port/roommanager" -c Release -r linux-x64 -o "$WORK/mgr" >"$WORK/publish.log" 2>&1 || die "dotnet publish (log $WORK/publish.log)"
MGR="$WORK/mgr/SmuckoDomeRoomManager"

start_manager() {   # $1 idle-exit, $2 log name
	"$MGR" --directory --port="$MPORT" --rooms="$RLO-$RHI" --max-rooms=3 --idle-exit="$1" --content="$WORK/content/$(basename "$SRVZIP")" \
		--http-port="$HPORT" --status=local --log-file="$WORK/$2.log" --bug-file="$WORK/bugs.jsonl" --room-logs="$WORK/rooms-$2" \
		>"$WORK/$2.out" 2>&1 &
	MGR_PID=$!
	pids+=("$MGR_PID")
	for _ in $(seq 1 40); do
		curl -sf "http://127.0.0.1:$HPORT/version" >/dev/null && return 0
		kill -0 "$MGR_PID" 2>/dev/null || return 1
		sleep 0.5
	done
	return 1
}
stop_manager() {
	kill "$MGR_PID" 2>/dev/null
	for _ in $(seq 1 20); do kill -0 "$MGR_PID" 2>/dev/null || return 0; sleep 0.5; done
	return 1
}
# one UDP request/reply with the manager (the game's server list protocol); prints the replies, one JSON per line
udp() {   # $1 json, $2 seconds to collect replies
	python3 -I - "$MPORT" "$1" "${2:-1}" <<'EOF'
import socket, sys, time
port, body, secs = int(sys.argv[1]), sys.argv[2], float(sys.argv[3])
s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
s.sendto(body.encode(), ("127.0.0.1", port))
end = time.time() + secs
while time.time() < end:
    s.settimeout(max(0.05, end - time.time()))
    try:
        print(s.recvfrom(65536)[0].decode())
    except socket.timeout:
        break
EOF
}
# the list entry for room port $1 as "players|mode|name" ("" = not listed)
listed() {
	udp '{"op":"list"}' 1 | python3 -I -c '
import json, sys
port = int(sys.argv[1])
for line in sys.stdin:
    d = json.loads(line)
    if d.get("op") == "rooms":
        for r in d["rooms"]:
            if int(r["port"]) == port:
                print("%d|%s|%s" % (int(r["players"]), r["mode"], r["name"]))
' "$1"
}
status_players() {   # /status.json players for room $1
	curl -sf "http://127.0.0.1:$HPORT/status.json" | python3 -I -c '
import json, sys
port = int(sys.argv[1])
for r in json.load(sys.stdin)["rooms"]:
    if int(r["port"]) == port: print(int(r["players"]))' "$1"
}
create_room() {   # $1 name -> prints the port (waits for "created")
	local nonce=$RANDOM$RANDOM
	udp "{\"op\":\"create\",\"name\":\"$1\",\"pass\":\"\",\"nonce\":\"$nonce\"}" 1 >"$WORK/create_$1.txt"
	grep -q '"op":"error"' "$WORK/create_$1.txt" && { cat "$WORK/create_$1.txt" >&2; return 1; }
	for _ in $(seq 1 60); do   # the game polls with the same nonce until the room's first heartbeat says it is up
		udp "{\"op\":\"create\",\"name\":\"$1\",\"pass\":\"\",\"nonce\":\"$nonce\"}" 1 >>"$WORK/create_$1.txt"
		local p
		p=$(grep -o '"op":"created"[^}]*' "$WORK/create_$1.txt" | grep -o '"port":[0-9]*' | head -1 | cut -d: -f2)
		[[ -z $p ]] && p=$(grep '"created"' "$WORK/create_$1.txt" | grep -o '"port":[0-9]*' | head -1 | cut -d: -f2)
		[[ -n $p ]] && { echo "$p"; return 0; }
		sleep 1
	done
	return 1
}
wait_until() {   # $1 secs, rest: command; true when the command succeeds in time
	local t=$1; shift
	for _ in $(seq 1 $((t * 2))); do "$@" && return 0; sleep 0.5; done
	return 1
}
players_is() { [[ "$(listed "$1" | cut -d'|' -f1)" == "$2" ]]; }
not_listed() { [[ -z "$(listed "$1")" ]]; }
room_gone() { [[ -z "$(room_pids "$1")" ]]; }

start_manager 600 manager1 || die "manager did not start (see $WORK/manager1.out)"
ver=$(curl -sf "http://127.0.0.1:$HPORT/version")
ok "manager up: UDP $MPORT, rooms $RLO-$RHI, http $HPORT, /version $ver"

# --- 3. a room in the list --------------------------------------------------------------------------------------------
RP=$(create_room "RoomsCheck") || die "create: no \"created\" reply ($(tr '\n' ' ' <"$WORK/create_RoomsCheck.txt"))"
ok "created room 'RoomsCheck' on port $RP (pid $(room_pids "$RP" | head -1))"
wait_until 20 players_is "$RP" 0 || die "room not listed with 0 players: '$(listed "$RP")'"
ok "listed: $(listed "$RP")   (players|mode|name)"
grep -m1 -h "Rooms run" "$WORK/manager1.log" | cut -c1-160 | sed 's/^/      manager: /'

# --- 4. a client joins: the count goes up ------------------------------------------------------------------------------
"$CLI" -batchmode -nographics -logFile "$WORK/client.log" -- --join=127.0.0.1:"$RP" --name=RoomsBot --bot --bot-vote=none --quit-after=120 &
CPID=$!
pids+=("$CPID")
if wait_until 40 players_is "$RP" 1; then
	ok "client joined: listed $(listed "$RP"), /status.json players $(status_players "$RP")"
else
	bad "count did not go to 1 (listed '$(listed "$RP")')"
fi
grep -m1 -h "joined (peer" "$WORK/rooms-manager1/room-$RP.log" 2>/dev/null | cut -c1-160 | sed 's/^/      room: /'

# --- 5. the manager's Close --------------------------------------------------------------------------------------------
code=$(curl -s -o /dev/null -w '%{http_code}' -X POST "http://127.0.0.1:$HPORT/close?port=$RP")
[[ $code == 303 ]] && ok "POST /close?port=$RP -> $code" || bad "POST /close -> $code"
if wait_until 15 room_gone "$RP"; then ok "room process exited"; else bad "room process still running after close"; fi
if wait_until 10 not_listed "$RP"; then ok "room left the list"; else bad "room still listed: $(listed "$RP")"; fi
grep -h "Closed by the server admin" "$WORK/rooms-manager1/room-$RP.log" >/dev/null && ok "room log: Closed by the server admin." \
	|| say "note  no 'Closed by the server admin' in the room log (killed by the 4 s timer?)"
kill "$CPID" 2>/dev/null
stop_manager || bad "manager 1 did not stop on SIGTERM"
ok "manager 1 stopped (rc $(wait "$MGR_PID"; echo $?))"

# --- 6. --idle-exit ----------------------------------------------------------------------------------------------------
start_manager "$IDLE" manager2 || die "manager 2 did not start"
ok "manager 2 up with --idle-exit=$IDLE"
RP2=$(create_room "IdleCheck") || die "create IdleCheck failed"
t0=$SECONDS
ok "created room 'IdleCheck' on port $RP2"
wait_until 20 players_is "$RP2" 0 || bad "IdleCheck not listed"
if wait_until $((IDLE + 30)) room_gone "$RP2"; then
	ok "room exited by itself after ~$((SECONDS - t0)) s empty (idle exit $IDLE s)"
else
	bad "room still running $((SECONDS - t0)) s after start"
fi
grep -h "Nobody here for" "$WORK/rooms-manager2/room-$RP2.log" | head -1 | cut -c1-160 | sed 's/^/      room: /'
if wait_until 10 not_listed "$RP2"; then ok "manager dropped it from the list"; else bad "IdleCheck still listed"; fi
stop_manager || bad "manager 2 did not stop"

exc=$(grep -hE "Exception|NullReference" "$WORK"/rooms-*/*.log "$WORK/client.log" "$WORK"/manager*.log 2>/dev/null | sort | uniq -c | sort -rn | head -5)
[[ -n $exc ]] && { bad "exceptions in the logs:"; echo "$exc"; }
finish
