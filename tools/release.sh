#!/bin/sh
# Build a release into build/release:
#   server/          Windows server folder (exe + content.pck + start/stop/firewall scripts)
#   client/windows/  SuburbanDisaster.exe for friends
#   client/linux/    SuburbanDisaster.x86_64 for friends
# The exes carry this release's content version, so a fresh install doesn't need to update straight away.
#   tools/release.sh [version]
set -e
cd "$(dirname "$0")/.."
V=${1:-$(date +%Y.%m.%d-%H%M)-$(git rev-parse --short HEAD)$(git diff --quiet HEAD || echo "-dirty")}
OUT=build/release
rm -rf "$OUT"
mkdir -p "$OUT/server" "$OUT/client/windows" "$OUT/client/linux"
printf '%s' "$V" > version.txt
trap 'rm -f version.txt' EXIT
godot --headless --path . -s tools/pack.gd -- --out="$OUT/server/content.pck" --version="$V" 2>&1 | grep -E "Packed|ERROR"
godot --headless --path . --export-release "Windows" "$OUT/server/SuburbanDisaster.exe" 2>&1 | grep -E "ERROR|error" || true
godot --headless --path . --export-release "Linux" "$OUT/client/linux/SuburbanDisaster.x86_64" 2>&1 | grep -E "ERROR|error" || true
cp "$OUT/server/SuburbanDisaster.exe" "$OUT/client/windows/"
cp server/windows/* "$OUT/server/"
for f in "$OUT/server/SuburbanDisaster.exe" "$OUT/server/SuburbanDisaster.console.exe" "$OUT/client/linux/SuburbanDisaster.x86_64" "$OUT/server/content.pck"; do
  [ -f "$f" ] || { echo "MISSING $f"; exit 1; }
done
ls -la "$OUT/server" "$OUT/client/windows" "$OUT/client/linux" | grep -v "^total"
echo "Version $V"
