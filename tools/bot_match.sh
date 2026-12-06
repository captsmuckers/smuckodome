#!/bin/sh
# Bots-only match over real ENet: a headless server + N headless --bot clients play MODE until the match
# ends ("Round over" in the server log) or LIMIT seconds pass. Prints the results block and any script
# errors. Used for the bot audit (docs/designs/bots.md) and to eyeball bot quality per mode.
#   LAB_PORT=7860 tools/bot_match.sh MODE [BOTS=4] [LIMIT=600] [extra server args...]
cd "$(dirname "$0")/.."
MODE="$1"; BOTS="${2:-4}"; LIMIT="${3:-600}"; shift 3 2>/dev/null
PORT="${LAB_PORT:-7860}"
case "$PORT" in 99[6-8][0-9]) echo "refusing prod port $PORT"; exit 2 ;; esac
OUT="${BOT_MATCH_DIR:-${TMPDIR:-/tmp}/bot_match_$$}"
mkdir -p "$OUT"
PIDS=""
cleanup() { [ -n "$PIDS" ] && kill $PIDS 2>/dev/null; }
trap cleanup EXIT INT TERM
timeout $((LIMIT + 20)) godot --headless --path . -- --server --port="$PORT" --mode="$MODE" "$@" > "$OUT/server.txt" 2>&1 &
PIDS="$!"
i=0
while ! grep -q "listening" "$OUT/server.txt" 2>/dev/null; do
  i=$((i + 1)); [ $i -gt 300 ] && { echo "server did not start"; tail -5 "$OUT/server.txt"; exit 1; }
  sleep 0.1
done
for k in $(seq 1 "$BOTS"); do
  timeout $((LIMIT + 15)) godot --headless --path . -- --join=127.0.0.1 --port="$PORT" --name="Bot$k" --bot --bot-vote=none > "$OUT/bot$k.txt" 2>&1 &
  PIDS="$PIDS $!"
done
t0=$(date +%s)
while [ $(( $(date +%s) - t0 )) -lt "$LIMIT" ]; do
  grep -q "Round over" "$OUT/server.txt" && break
  sleep 2
done
el=$(( $(date +%s) - t0 ))
if grep -q "Round over" "$OUT/server.txt"; then
  echo "BOTMATCH $MODE bots=$BOTS ended after ~${el}s"
  sed -n '/Round over/,$p' "$OUT/server.txt" | head -30
else
  echo "BOTMATCH $MODE bots=$BOTS NO END after ${LIMIT}s"
  tail -15 "$OUT/server.txt"
fi
grep -hE "SCRIPT ERROR|Parse Error" "$OUT"/*.txt | sort | uniq -c | sort -rn | head -5
echo "logs: $OUT"
