#!/usr/bin/env bash
# Pictures of the minigames in their sets without a client build: an editor that draws (its own Xvfb, no GPU needed) loads each game a script
# names and takes the pictures it asks for (its format: port/unity/Assets/SmuckoDome/Tests/PlayMode/SetStudioTests.cs). About two minutes.
#   LAB_PORT=7955 tools/set_studio.sh SCRIPT        DISPLAY_N=88  TIMEOUT=1500  LOG=/path  UNITY=/path/to/Unity
# The players' own camera and the HUD: a client build and --shot.
set -uo pipefail
REPO="$(cd "$(dirname "$0")/.." && pwd)"
SCRIPT="$(realpath "${1:?usage: set_studio.sh SCRIPT}")"
UNITY="${UNITY:-$(command -v Unity || echo "$HOME/Unity/Hub/Editor/6000.3.30f1/Editor/Unity")}"
: "${LAB_PORT:?set LAB_PORT}"
DN=${DISPLAY_N:-88}
[ -e "/tmp/.X11-unix/X$DN" ] && { echo "display :$DN is taken (DISPLAY_N=)" >&2; exit 1; }
TMP=$(mktemp -d "${TMPDIR:-/tmp}/set_studio.XXXXXX"); LOG=${LOG:-$TMP/unity.log}
Xvfb ":$DN" -screen 0 1280x720x24 -nolisten tcp >/dev/null 2>&1 & X=$!
trap 'kill $X 2>/dev/null' EXIT
sleep 1
# (an editor with a window writes its own ideas into ProjectSettings: put back what git had, if it was clean)
CLEAN=$(git -C "$REPO" status --porcelain -- port/unity/ProjectSettings port/unity/Packages "port/unity/Assets/TextMesh Pro")
DISPLAY=:$DN SET_SHOTS="$SCRIPT" timeout "${TIMEOUT:-1500}" "$UNITY" -projectPath "$REPO/port/unity" -runTests -testPlatform PlayMode \
	-testFilter SetStudioTests -testResults "$TMP/results.xml" -logFile "$LOG" >/dev/null 2>&1
echo "exit $?  log $LOG"
grep -E "error CS" "$LOG" | sort -u | head -20
grep -h "^SetStudio:" "$LOG"
[ -n "$CLEAN" ] || { git -C "$REPO" checkout -q -- port/unity/ProjectSettings port/unity/Packages "port/unity/Assets/TextMesh Pro"; git -C "$REPO" clean -fq -- port/unity/ProjectSettings; }
