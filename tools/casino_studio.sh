#!/usr/bin/env bash
# Pictures of the casino without a client build: an editor that draws (its own Xvfb, no GPU needed) builds the room and every table, and
# takes what a script asks for (its format: port/unity/Assets/SmuckoDome/Tests/PlayMode/CasinoStudioTests.cs). About two minutes.
#   LAB_PORT=7955 tools/casino_studio.sh SCRIPT        DISPLAY_N=88  TIMEOUT=1500  LOG=/path  UNITY=/path/to/Unity
# A machine's idle look, light and materials: yes. Playing it, the HUD, the player's own camera: tools/lounge_film.sh with a build.
set -uo pipefail
REPO="$(cd "$(dirname "$0")/.." && pwd)"
SCRIPT="$(realpath "${1:?usage: casino_studio.sh SCRIPT}")"
UNITY="${UNITY:-$(command -v Unity || echo "$HOME/Unity/Hub/Editor/6000.3.30f1/Editor/Unity")}"
: "${LAB_PORT:?set LAB_PORT}"
DN=${DISPLAY_N:-88}
[ -e "/tmp/.X11-unix/X$DN" ] && { echo "display :$DN is taken (DISPLAY_N=)" >&2; exit 1; }
TMP=$(mktemp -d "${TMPDIR:-/tmp}/casino_studio.XXXXXX"); LOG=${LOG:-$TMP/unity.log}
Xvfb ":$DN" -screen 0 1280x720x24 -nolisten tcp >/dev/null 2>&1 & X=$!
trap 'kill $X 2>/dev/null' EXIT
sleep 1
# (an editor with a window writes its own ideas into ProjectSettings: put back what git had, if it was clean)
CLEAN=$(git -C "$REPO" status --porcelain -- port/unity/ProjectSettings port/unity/Packages "port/unity/Assets/TextMesh Pro")
DISPLAY=:$DN CASINO_SHOTS="$SCRIPT" timeout "${TIMEOUT:-1500}" "$UNITY" -projectPath "$REPO/port/unity" -runTests -testPlatform PlayMode \
	-testFilter CasinoStudioTests -testResults "$TMP/results.xml" -logFile "$LOG" >/dev/null 2>&1
echo "exit $?  log $LOG"
grep -E "error CS" "$LOG" | sort -u | head -20
grep -h "^CasinoStudio:" "$LOG"
[ -n "$CLEAN" ] || { git -C "$REPO" checkout -q -- port/unity/ProjectSettings port/unity/Packages "port/unity/Assets/TextMesh Pro"; git -C "$REPO" clean -fq -- port/unity/ProjectSettings; }
