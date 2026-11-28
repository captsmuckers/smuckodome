#!/bin/sh
# Copy the latest content pack to the Windows server over SSH. The room manager picks it up within 5 s.
#   tools/deploy.sh SSH_HOST [REMOTE_DIR]      e.g. tools/deploy.sh gamebox C:/SuburbanDisaster
set -e
cd "$(dirname "$0")/.."
HOST=${1:?usage: tools/deploy.sh SSH_HOST [REMOTE_DIR]}
DIR=${2:-C:/SuburbanDisaster}
PCK=build/release/server/content.pck
[ -f "$PCK" ] || tools/release.sh
scp "$PCK" "$HOST:$DIR/content.pck.new"
ssh "$HOST" "cmd /c move /y \"$DIR/content.pck.new\" \"$DIR/content.pck\""
echo "Deployed $(cat build/release/server/content.pck | wc -c) bytes to $HOST:$DIR"
