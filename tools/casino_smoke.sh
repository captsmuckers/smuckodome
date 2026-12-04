#!/bin/sh
# Casino network smoke test: a headless lobby server with --casino-smoke (bot clients are taken into
# SMOKE'S, given lab-only chips and moved round the tables pressing use), plus bot clients over real
# ENet. The bots never vote (--bot-vote=none), so the lobby stays up for the whole run (they voted a match in
# after ~15 s before 2026-12-03). Reports every SCRIPT ERROR from the server or any client.
#   LAB_PORT=7830 [BOTS=6] tools/casino_smoke.sh [seconds]
cd "$(dirname "$0")/.."
SECS="${1:-40}"
PORT="${LAB_PORT:-7799}"
OUT="${NET_SMOKE_DIR:-/tmp/casino_smoke_$$}"
mkdir -p "$OUT"
BOTS="${BOTS:-6}"
timeout $((SECS + 15)) godot --headless --path . -- --server --port="$PORT" --mode=lobby --casino-smoke > "$OUT/server.txt" 2>&1 &
sleep 3
for k in $(seq 1 "$BOTS"); do
  timeout "$SECS" godot --headless --path . -- --join=127.0.0.1 --port="$PORT" --name="Bot$k" --bot --bot-vote=none > "$OUT/bot$k.txt" 2>&1 &
done
wait
errs=$(cat "$OUT"/*.txt | grep -E "SCRIPT ERROR|Parse Error" | sort | uniq -c | sort -rn | head -8)
joined=$(grep -c "joined (peer" "$OUT/server.txt")
if [ -n "$errs" ]; then echo "FAIL casino (joined $joined):"; echo "$errs" | sed 's/^/      /'; echo "logs: $OUT"; exit 1; fi
echo "ok   casino (joined $joined)"
echo "logs: $OUT"
