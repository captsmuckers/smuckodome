#!/bin/sh
# Watch bots play: a headless server + N headless --bot clients + ONE spectator window (yours).
# Close the window and everything stops.
#   tools/watch.sh                 lobby: the bots vote, play, come back, vote again...
#   tools/watch.sh hose_down 8     straight into a game (after it the bots vote for it again)
#   tools/watch.sh random 4        a random game
# Options: --port=N (default: a free one in 27900-27999), --short (15 s rounds), --name=X, --resolution=WxH,
#          --free-cam (start in the free camera); --screenshot=FILE --shot-delay=S pass through (tests).
# In the window: Q/E or Left/Right next player, 1-9 jump to one, F free camera (WASD, mouse,
# Space/Ctrl up/down, Shift fast), mouse orbits, wheel zooms, Esc menu.
cd "$(dirname "$0")/.."
MODE=lobby; BOTS=6; PORT=""; SRV_EXTRA=""; SPEC_EXTRA=""; NAME=Spectator; ENGINE=""
for a in "$@"; do
  case "$a" in
    --port=*) PORT="${a#--port=}" ;;
    --short) SRV_EXTRA="$SRV_EXTRA --short" ;;
    --name=*) NAME="${a#--name=}" ;;
    --resolution=*) ENGINE="--resolution ${a#--resolution=}" ;;
    --free-cam|--screenshot=*|--shot-delay=*|--cam=*) SPEC_EXTRA="$SPEC_EXTRA $a" ;;
    [0-9]*) BOTS="$a" ;;
    -*) echo "unknown option $a"; exit 2 ;;
    *) MODE="$a" ;;
  esac
done
[ "$BOTS" -lt 1 ] && BOTS=1
[ "$BOTS" -gt 12 ] && BOTS=12
VOTE="$MODE"
if [ "$MODE" = random ]; then
  VOTE=random
  MODE=$( (echo moving elevator fire bridge hottub tug siege kart paintball lunch ltw tltw | tr ' ' '\n'; ls games | grep -v '^_') | shuf -n 1)
fi
[ "$MODE" = lobby ] && VOTE=random
if [ -z "$PORT" ]; then
  for p in $(shuf -i 27900-27999 -n 30); do
    if [ -z "$(ss -Huln "sport = :$p" 2>/dev/null)" ]; then PORT=$p; break; fi
  done
fi
LOG="${WATCH_LOG_DIR:-${TMPDIR:-/tmp}/smuckodome_watch_$$}"
mkdir -p "$LOG"
echo "watch: mode=$MODE bots=$BOTS port=$PORT (logs: $LOG)"
PIDS=""
cleanup() { [ -n "$PIDS" ] && kill $PIDS 2>/dev/null; }
trap cleanup EXIT INT TERM
godot --headless --path . -- --server --port="$PORT" --mode="$MODE" --close-when-unwatched $SRV_EXTRA > "$LOG/server.txt" 2>&1 &
PIDS="$!"
i=0
while ! grep -q "listening" "$LOG/server.txt" 2>/dev/null; do
  i=$((i + 1)); [ $i -gt 100 ] && { echo "server did not start:"; tail -5 "$LOG/server.txt"; exit 1; }
  sleep 0.1
done
NAMES="Barb Chuck Doreen Gus Marge Rusty Tammy Vern Wanda Earl Lou Peg"
for k in $(seq 1 "$BOTS"); do
  n=$(echo $NAMES | cut -d' ' -f"$k")
  godot --headless --path . -- --join=127.0.0.1 --port="$PORT" --name="Bot $n" --bot --bot-vote="$VOTE" > "$LOG/bot$k.txt" 2>&1 &
  PIDS="$PIDS $!"
done
# The spectator: a normal window (it is yours). Runs in the foreground; closing it ends everything.
godot $ENGINE --path . -- --join=127.0.0.1 --port="$PORT" --name="$NAME" --spectate $SPEC_EXTRA > "$LOG/spectator.txt" 2>&1
grep -hE "SCRIPT ERROR" "$LOG"/*.txt | sort | uniq -c | sort -rn | head -5
