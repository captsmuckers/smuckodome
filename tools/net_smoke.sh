#!/bin/sh
# Network smoke test: a headless server plus bot clients play each mode for a while over real ENet,
# and every SCRIPT ERROR from the server or any client is reported. Catches client-side bugs the
# single-process labs miss (prompts, HUD, puppets, RPCs).
#   LAB_PORT=7799 [BOTS=3] tools/net_smoke.sh [seconds] [mode ...]   (no modes = every built-in mode and add-on game)
# Extra server args (e.g. SERVER_ARGS=--pb-map=mall) go in SERVER_ARGS.
cd "$(dirname "$0")/.."
SECS="${1:-50}"; shift 2>/dev/null
PORT="${LAB_PORT:-7799}"
OUT="${NET_SMOKE_DIR:-/tmp/net_smoke_$$}"
mkdir -p "$OUT"
BOTS="${BOTS:-3}"
MODES="${@:-lobby moving elevator fire bridge hottub tug siege kart paintball lunch ltw tltw $(ls games | grep -v "^_")}"
fail=0
for m in $MODES; do
  timeout $((SECS + 15)) godot --headless --path . -- --server --port="$PORT" --mode="$m" --short $SERVER_ARGS > "$OUT/$m.server.txt" 2>&1 &
  sp=$!
  sleep 3
  for k in $(seq 1 "$BOTS"); do
    timeout "$SECS" godot --headless --path . -- --join=127.0.0.1 --port="$PORT" --name="Bot$k" --bot > "$OUT/$m.bot$k.txt" 2>&1 &
  done
  wait
  errs=$(cat "$OUT/$m".*.txt | grep -E "SCRIPT ERROR|Parse Error" | sort | uniq -c | sort -rn | head -5)
  joined=$(grep -c "joined (peer" "$OUT/$m.server.txt")
  if [ -n "$errs" ]; then echo "FAIL $m (joined $joined):"; echo "$errs" | sed 's/^/      /'; fail=1
  else echo "ok   $m (joined $joined)"; fi
done
echo "logs: $OUT"
exit $fail
