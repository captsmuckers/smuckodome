#!/bin/sh
# Build a release into build/release: the content pack, the Windows server folder and the client launcher folder.
#   tools/release.sh [version]
set -e
cd "$(dirname "$0")/.."
V=${1:-$(date +%Y.%m.%d-%H%M)-$(git rev-parse --short HEAD)}
OUT=build/release
mkdir -p "$OUT/server" "$OUT/client"
godot --headless --path . -s tools/pack.gd -- --out="$OUT/server/content.pck" --version="$V" 2>&1 | grep -E "Packed|ERROR"
cp "$OUT/server/content.pck" "$OUT/client/content.pck"
cp server/windows/* "$OUT/server/"
cp server/client/* "$OUT/client/"
if command -v zip >/dev/null; then
  (cd "$OUT" && rm -f ../sd-server-*.zip ../sd-client-*.zip && zip -qr "../sd-server-$V.zip" server && zip -qr "../sd-client-$V.zip" client)
  echo "Built build/sd-server-$V.zip and build/sd-client-$V.zip"
fi
echo "Version $V"
