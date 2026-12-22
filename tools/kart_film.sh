#!/usr/bin/env bash
# Kart pictures and clips at moments of the race clock (App/KartFilm.cs has the script's format): a muted --host client of
# port/unity/Builds/LinuxClient under its own Xvfb, races on CPU autopilot, no GPU needed (slow without one).
# Usage: LAB_PORT=7850 tools/kart_film.sh SCRIPT [TRACK=volcano] [extra client args]
#   SOUND=1: not muted, so a clip's sound.wav has the game in it (nothing is played: no sound device needed)
#   SIZE=1280x720  DISPLAY_N=77  TIMEOUT=3600  LOG=/path
set -u
REPO="$(cd "$(dirname "$0")/.." && pwd)"
CLI="${CLI:-$REPO/port/unity/Builds/LinuxClient/SmuckoDome.x86_64}"
SCRIPT=${1:?usage: kart_film.sh SCRIPT [TRACK]}; TRACK=${2:-volcano}; shift; [ $# -gt 0 ] && shift
PORT=${LAB_PORT:?set LAB_PORT}
if (( PORT < 7800 || PORT > 7899 )); then echo "LAB_PORT must be 7800-7899" >&2; exit 2; fi
SIZE=${SIZE:-1280x720}; DN=${DISPLAY_N:-77}
[ -x "$CLI" ] || { echo "no client at $CLI" >&2; exit 1; }
[ -e /tmp/.X11-unix/X$DN ] && { echo "display :$DN is taken" >&2; exit 1; }
TMP=$(mktemp -d /tmp/kart_film.XXXXXX); LOG=${LOG:-$TMP/client.log}
Xvfb :$DN -screen 0 "${SIZE}x24" -nolisten tcp >/dev/null 2>&1 & X=$!
trap 'kill $X 2>/dev/null; rm -rf "$TMP/cfg"' EXIT
sleep 2
DISPLAY=:$DN PULSE_SERVER=unix:/nonexistent XDG_CONFIG_HOME="$TMP/cfg" timeout "${TIMEOUT:-3600}" "$CLI" -screen-width "${SIZE%x*}" -screen-height "${SIZE#*x}" -screen-fullscreen 0 \
	-logFile "$LOG" -- --host --port="$PORT" --name=Smucko --mode=kart --track="$TRACK" --no-intro $([ "${SOUND:-0}" = 1 ] || echo --mute) --no-update --kart-film="$SCRIPT" "$@" >/dev/null 2>&1
echo "exit $?  log $LOG"
grep -h "KartFilm:" "$LOG" | sort | uniq -c | tail -40
grep -hE "Exception|error" "$LOG" | sort | uniq -c | sort -rn | head -5
