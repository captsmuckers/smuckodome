#!/bin/sh
# Publish an update: build everything, push the code, and make a GitHub release vX.Y.Z
# (content.pck + Windows/Linux/server zips) marked as latest.
#   tools/publish.sh [patch|minor|major] ["release notes"]
#     patch (default): fixes        0.3.0 -> 0.3.1
#     minor:           new stuff    0.3.0 -> 0.4.0
#     major:           big changes  0.3.0 -> 1.0.0
#   notes default to the commit list since the last release
#   tools/publish.sh --deploy SSH_HOST [DIR] [patch|minor|major] ["notes"]   also copy content.pck over SSH
# The server installs it by itself the next time it starts.
set -e
cd "$(dirname "$0")/.."
DEPLOY_HOST=""
DEPLOY_DIR=""
if [ "$1" = "--deploy" ]; then
  DEPLOY_HOST=${2:?--deploy needs an SSH host}
  shift 2
  case "$1" in [A-Za-z]:/*|/*) DEPLOY_DIR=$1; shift ;; esac
fi
BUMP=patch
case "$1" in patch|minor|major) BUMP=$1; shift ;; esac
NOTES_IN=$1

if ! git diff --quiet HEAD || [ -n "$(git status --porcelain)" ]; then
  echo "Commit your changes first (the release is built from the committed code)."; exit 1
fi
command -v gh >/dev/null || { echo "Needs the GitHub CLI (gh)."; exit 1; }

V=$(tools/version.sh next "$BUMP")
TAG="v$V"
PREV="v$(tools/version.sh latest)"
git rev-parse -q --verify "refs/tags/$PREV" >/dev/null || PREV=""
git rev-parse -q --verify "refs/tags/$TAG" >/dev/null && { echo "Tag $TAG already exists."; exit 1; }

if [ -n "$NOTES_IN" ]; then
  CHANGES=$NOTES_IN
elif [ -n "$PREV" ]; then
  CHANGES=$(git log "$PREV"..HEAD --format='- %s')
else
  CHANGES=$(git log -10 --format='- %s')
fi
# The main menu's WHAT'S NEW card reads these from the game (changes.txt, packed like version.txt).
printf '%s' "$CHANGES" > changes.txt
trap 'rm -f changes.txt' EXIT
tools/release.sh "$V" | grep -E "Version|MISSING"

python3 - <<'PY'
import zipfile, os
os.chdir("build")
for f in os.listdir("."):
    if f.startswith("SmuckoDome-") and f.endswith(".zip"):
        os.remove(f)
def z(src, out):
    with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED) as zf:
        for root, _, files in os.walk(src):
            for f in files:
                p = os.path.join(root, f)
                zf.write(p, os.path.relpath(p, os.path.dirname(src)))
z("release/server", "SmuckoDome-server-windows.zip")
z("release/client/windows", "SmuckoDome-windows.zip")
z("release/client/linux", "SmuckoDome-linux.zip")
PY
cp build/release/server/content.pck build/content.pck

NOTES="$CHANGES

**Players:** already have the game? It updates itself, nothing to do. New players: download the zip for your system, unzip, run, type the server address, Refresh.

**Server:** restart \`start-server.bat\`; it installs this release by itself. Fresh install: \`SmuckoDome-server-windows.zip\`.

Content version \`$V\`"

git push -q origin HEAD
git tag "$TAG"
git push -q origin "$TAG"
gh release create "$TAG" --verify-tag --latest --title "SmuckoDome $TAG" --notes "$NOTES" \
  build/content.pck build/SmuckoDome-windows.zip build/SmuckoDome-linux.zip build/SmuckoDome-server-windows.zip

if [ -n "$DEPLOY_HOST" ]; then
  tools/deploy.sh "$DEPLOY_HOST" ${DEPLOY_DIR:+"$DEPLOY_DIR"}
fi
echo "Published $TAG (content $V)."
echo "Next: restart start-server.bat on the server; it pulls $TAG from GitHub."
