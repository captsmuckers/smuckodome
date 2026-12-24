#!/usr/bin/env bash
# RAT RACE's button pictures, drawn from the game's own models (Modes/TowerWars/RatRigs*.cs, RatVermin.cs, RatIcons.cs): an editor that draws
# (its own Xvfb, no GPU needed) takes them; icons.png and crews.png go to Modes/TowerWars/Resources/RatRace, contact sheets stay in OUT.
#   LAB_PORT=8095 tools/rat_icons.sh OUT        KEEP=1: only the sheets, the game's files stay as they are   DISPLAY_N=89  TIMEOUT=1500  UNITY=/path
set -uo pipefail
REPO="$(cd "$(dirname "$0")/.." && pwd)"
OUT="${1:?usage: rat_icons.sh OUT}"; mkdir -p "$OUT"; OUT="$(realpath "$OUT")"
UNITY="${UNITY:-$(command -v Unity || echo "$HOME/Unity/Hub/Editor/6000.3.30f1/Editor/Unity")}"
: "${LAB_PORT:?set LAB_PORT}"
DN=${DISPLAY_N:-89}
[ -e "/tmp/.X11-unix/X$DN" ] && { echo "display :$DN is taken (DISPLAY_N=)" >&2; exit 1; }
Xvfb ":$DN" -screen 0 1280x720x24 -nolisten tcp >/dev/null 2>&1 & X=$!
trap 'kill $X 2>/dev/null' EXIT
sleep 1
CLEAN=$(git -C "$REPO" status --porcelain -- port/unity/ProjectSettings port/unity/Packages "port/unity/Assets/TextMesh Pro")
rm -f "$OUT/icons.png" "$OUT/crews.png"
DISPLAY=:$DN RAT_STUDIO="$OUT" timeout "${TIMEOUT:-1500}" "$UNITY" -projectPath "$REPO/port/unity" -runTests -testPlatform PlayMode \
	-testFilter RatStudioTests -testResults "$OUT/results.xml" -logFile "$OUT/unity.log" >/dev/null 2>&1
echo "exit $?  log $OUT/unity.log"
grep -E "error CS|Shader error" "$OUT/unity.log" | sort -u | head -20
grep -h "^RatStudio:" "$OUT/unity.log"
[ -n "$CLEAN" ] || { git -C "$REPO" checkout -q -- port/unity/ProjectSettings port/unity/Packages "port/unity/Assets/TextMesh Pro"; git -C "$REPO" clean -fq -- port/unity/ProjectSettings; }
[ -s "$OUT/crews.png" ] || exit 1
[ -n "${KEEP:-}" ] || cp "$OUT/icons.png" "$OUT/crews.png" "$REPO/port/unity/Assets/SmuckoDome/Modes/TowerWars/Resources/RatRace/"
