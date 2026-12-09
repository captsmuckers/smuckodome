#!/bin/sh
# SmuckoDome room manager on Linux (and the Docker image's entry point). Same flags as windows/start-server.bat.
# Exit code 3 = "restart me on the new build" (auto-update or a new zip copied in); 0 = stopped on purpose.
#   UPDATE_REPO=owner/repo  (empty = no auto-update)   DATA=folder for the build zip, logs and bug reports
#   PORT, ROOMS, MAX_ROOMS, HTTP_PORT, IDLE_EXIT, CONTENT_URL, STATUS (lan|local|off)
# Extra arguments are passed to the manager.
cd "$(dirname "$0")" || exit 1
DATA="${DATA:-.}"
BUILD="$DATA/SmuckoDomeServer-linux-x64.zip"
mkdir -p "$DATA/logs"

run() {
	./SmuckoDomeRoomManager --directory --port="${PORT:-9960}" --rooms="${ROOMS:-9961-9979}" --max-rooms="${MAX_ROOMS:-19}" \
		--idle-exit="${IDLE_EXIT:-300}" --content="$BUILD" --http-port="${HTTP_PORT:-9980}" --watch="$BUILD" \
		--log-file="$DATA/server.log" --bug-file="$DATA/bug_reports.jsonl" --room-logs="$DATA/logs" \
		--status="${STATUS:-lan}" ${UPDATE_REPO:+--update-from=$UPDATE_REPO} ${CONTENT_URL:+--content-url=$CONTENT_URL} "$@"
}

while true; do
	run "$@"
	code=$?
	[ "$code" = 0 ] && exit 0
	echo "Manager stopped (exit $code). Restarting in 3 s."
	sleep 3
done
