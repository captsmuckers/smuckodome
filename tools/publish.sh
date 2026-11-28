#!/bin/sh
# Publish an update: build everything, push the code, and make a GitHub release
# (content.pck + Windows/Linux/server zips) marked as latest.
#   tools/publish.sh ["release notes"]          notes default to the commit list since the last release
#   tools/publish.sh --deploy SSH_HOST [DIR] ["notes"]   also copy content.pck to the server over SSH
# Server update afterwards: replace content.pck in the server folder with the one from the release.
set -e
cd "$(dirname "$0")/.."
DEPLOY_HOST=""
DEPLOY_DIR=""
if [ "$1" = "--deploy" ]; then
  DEPLOY_HOST=${2:?--deploy needs an SSH host}
  shift 2
  case "$1" in [A-Za-z]:/*|/*) DEPLOY_DIR=$1; shift ;; esac
fi
NOTES_IN=$1

if ! git diff --quiet HEAD || [ -n "$(git status --porcelain)" ]; then
  echo "Commit your changes first (the release is built from the committed code)."; exit 1
fi
command -v gh >/dev/null || { echo "Needs the GitHub CLI (gh)."; exit 1; }

V="$(date +%Y.%m.%d-%H%M)-$(git rev-parse --short HEAD)"
TAG="v$(date +%Y.%m.%d-%H%M)"
PREV=$(git describe --tags --abbrev=0 2>/dev/null || true)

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

if [ -n "$NOTES_IN" ]; then
  CHANGES=$NOTES_IN
elif [ -n "$PREV" ]; then
  CHANGES=$(git log "$PREV"..HEAD --format='- %s')
else
  CHANGES=$(git log -10 --format='- %s')
fi
NOTES="$CHANGES

**Players:** already have the game? It updates itself, nothing to do. New players: download the zip for your system, unzip, run, type the server address, Refresh.

**Server:** replace \`content.pck\` in the server folder with the one attached here (picked up within ~5 s, no restart). Fresh install: \`SmuckoDome-server-windows.zip\`.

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
echo "Next: put build/content.pck (or the release's content.pck) into the server folder."
