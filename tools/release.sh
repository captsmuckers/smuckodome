#!/bin/sh
# Build a release into build/release:
#   server/          Windows server folder (exe + content.pck + start/stop/firewall scripts)
#   client/windows/  SmuckoDome.exe for friends
#   client/linux/    SmuckoDome.x86_64 for friends
#   server-linux/    the server app for Linux (same as the Windows one)
# The exes carry this release's content version, so a fresh install doesn't need to update straight away.
#   tools/release.sh [version]     (default: next patch + -dev.<commit>; tools/publish.sh passes the real one)
set -e
cd "$(dirname "$0")/.."
V=${1:-$(tools/version.sh dev)$(git diff --quiet HEAD || echo ".dirty")}
OUT=build/release
rm -rf "$OUT"
mkdir -p "$OUT/server" "$OUT/client/windows" "$OUT/client/linux"
printf '%s' "$V" > version.txt
trap 'rm -f version.txt' EXIT
# Gameplay clips (scripts/clips.gd) aren't in git: the pack carries whatever clips/ holds here. A warning only.
STALE=$(godot --headless --path . -- --clip-plan 2>/dev/null | awk '$1=="CLIP" && $4=="1" {printf "%s ", $2}')
[ -f clips/manifest.json ] || echo "WARNING: no clips/ here: this release ships without gameplay clips (still pictures). tools/clips.sh records them."
[ -n "$STALE" ] && echo "Clips missing or stale (still pictures until re-recorded: tools/clips.sh --stale): $STALE"
godot --headless --path . -s tools/pack.gd -- --out="$OUT/server/content.pck" --version="$V" 2>&1 | grep -E "Packed|ERROR"
godot --headless --path . --export-release "Windows" "$OUT/server/SmuckoDome.exe" 2>&1 | grep -E "ERROR|error" || true
godot --headless --path . --export-release "Linux" "$OUT/client/linux/SmuckoDome.x86_64" 2>&1 | grep -E "ERROR|error" || true
godot --headless --path . --export-release "Windows Server" "$OUT/server/SmuckoDome Server.exe" 2>&1 | grep -E "ERROR|error" || true
mkdir -p "$OUT/server-linux"
godot --headless --path . --export-release "Linux Server" "$OUT/server-linux/SmuckoDomeServer.x86_64" 2>&1 | grep -E "ERROR|error" || true
cp "$OUT/server/content.pck" "$OUT/server-linux/content.pck"
mv "$OUT/server/SmuckoDome.exe" "$OUT/client/windows/"
rm -f "$OUT/server/SmuckoDome.console.exe"   # the server app's own console wrapper replaces it
cp server/windows/* "$OUT/server/"
for f in "$OUT/server/SmuckoDome Server.exe" "$OUT/server/SmuckoDome Server.console.exe" "$OUT/server-linux/SmuckoDomeServer.x86_64" "$OUT/client/windows/SmuckoDome.exe" "$OUT/client/linux/SmuckoDome.x86_64" "$OUT/server/content.pck"; do
  [ -f "$f" ] || { echo "MISSING $f"; exit 1; }
done
ls -la "$OUT/server" "$OUT/client/windows" "$OUT/client/linux" | grep -v "^total"
echo "Version $V"
